using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Reflection;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Tinglan;
static class Program
{
    [STAThread] static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        Application.ThreadException+=(s,e)=>Files.Log(e.Exception);
        Directory.CreateDirectory(Files.Root);
        if(args.Contains("--self-check")){
            Environment.ExitCode=Task.Run(EngineTest).GetAwaiter().GetResult();
            return;
        }
        var name="Local\\Tinglan."+Files.Hash(Files.Root);
        using var single=new Mutex(true,name,out var created);
        using var bring=new EventWaitHandle(false,EventResetMode.AutoReset,name+".show");
        if(!created){bring.Set();return;}
        using var form=new Shell();
        var reg=ThreadPool.RegisterWaitForSingleObject(bring,(_,_)=>form.OnUi(form.Restore),null,-1,false);
        Application.Run(form);reg.Unregister(null);
    }
    static async Task<int> EngineTest(){
        var report=new List<string>();
        try{
            using var timeout=new CancellationTokenSource(90000);
            var ct=timeout.Token;
            var web=CoreWebView2Environment.GetAvailableBrowserVersionString();
            report.Add("WebView2 "+web);
            using(var t=new Translator()){
                var res=await t.Batch(["A new day begins.","海の風が吹く。"],new(),ct);
                if(res.Any(s=>!s.Any(ch=>ch is >= '\u3400' and <= '\u9fff')))throw new InvalidDataException("Translation check failed");
                report.Add("Qwen3  "+string.Join(" / ",res));
            }
            using var factory=Listener.OpenModel();
            await using var processor=Listener.Build(factory,"en");
            float[] data=new float[32000];
            for(int i=0;i<3200;i++)data[i]=.02f*MathF.Sin(i*.17f);
            await Listener.Decode(processor,data,0,ct);
            report.Add("Whisper  OK");
            var control=new Media();
            var frame=await control.Read("auto",ct);
            report.Add("Media  "+(frame?.Song.App??"waiting"));
            Files.Set("self-check",report);return 0;
        }catch(Exception e){
            report.Add(e.ToString());Files.Set("self-check",report);return 1;
        }
    }
}
sealed partial class Shell:Form
{
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern nint SendMessage(nint hwnd,int message,nint w,nint l);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(nint hwnd,int attr,ref int value,int size);
    WebView2? web;
    bool webReady;
    readonly Playback surface;
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
    static extern bool ReadSystemSetting(uint action,uint arg,out int result,uint flags);
    static bool ReaderActive()=>ReadSystemSetting(0x46,0,out var enabled,0)&&enabled!=0;
    readonly NotifyIcon tray=new();
    readonly CancellationTokenSource life=new();
    readonly Translator ai=new();
    readonly Media media=new();
    static readonly bool Qa=Environment.GetEnvironmentVariable("TL_QA")=="1";
    void Audit(JsonElement d){
        var line=JsonSerializer.Serialize(new{t=Environment.TickCount64,title=current?.Song.Title,src=current?.Song.App,d},Files.Json);
        File.AppendAllText(Path.Combine(Files.Root,"test-frames.jsonl"),line+Environment.NewLine);
    }
    Preferences prefs=Files.Get<Preferences>("preferences")??new();
    bool mini,quitting,expanded;
    Rectangle beforeMini,beforeExpand;
    bool wasExpanded;
    Rectangle startBounds;
    int sizingEdge;
    int Units(int n)=>(int)Math.Round(n*DeviceDpi/96d);
    Size Scaled(int w,int h)=>new(Units(w),Units(h));
    public Shell(){
        FormBorderStyle=FormBorderStyle.None;Text="听澜 · 实时歌词";BackColor=Color.FromArgb(21,21,25);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        surface=new Playback(this);
        VisibleChanged+=(_,_)=>UpdateVisibility();
        SizeChanged+=(_,_)=>{if(Hidden||background)UpdateVisibility();};
        tray.Icon=Icon;tray.Text="听澜 · 实时歌词";
        tray.DoubleClick+=(_,_)=>Restore();
        var menu=new ContextMenuStrip();
        menu.Items.Add("显示听澜",null,(_,_)=>Restore());
        menu.Items.Add("迷你歌词",null,(_,_)=>{Restore();ToggleMini();});
        menu.Items.Add("退出",null,(_,_)=>{quitting=true;Close();});
        tray.ContextMenuStrip=menu;
        pollTimer.Tick+=(_,_)=>WakePlayer();
        media.Changed=()=>OnUi(WakePlayer);
        Shown+=async(_,_)=>await Init();
        FormClosing+=(_,e)=>{
            if(prefs.Tray&&!quitting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();tray.Visible=true;return;}
            var rect=mini?beforeMini:expanded?beforeExpand:WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            if(rect.Width>=700&&rect.Height>=480)Files.Set("bounds",new[]{rect.X,rect.Y,rect.Width,rect.Height});
            quitting=true;pollTimer.Dispose();waitingPoll?.TrySetCanceled();media.Detach();life.Cancel();prepCancel.Cancel();artCancel.Cancel();CancelSong();tray.Visible=false;tray.Dispose();ai.Dispose();account.Dispose();bridge?.Dispose();online?.Close();
        };
    }
    public void OnUi(Action act){
        if(!IsDisposed&&IsHandleCreated&&!quitting)try{BeginInvoke((Action)(()=>{if(!quitting)act();}));}catch(InvalidOperationException){}
    }
    public void Restore(){
        if(!Visible)Show();
        WindowState=FormWindowState.Normal;
        Activate();web?.Focus();
    }
    static string Read(string name){
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Tinglan.ui."+name)??throw new InvalidDataException(name);
        using var reader=new StreamReader(stream);return reader.ReadToEnd();
    }
    async Task Init(){
        try{
            var screen=Screen.FromControl(this).WorkingArea;
            MinimumSize=Scaled(780,520);
            var sz=Scaled(1110,724);
            sz.Width=Math.Min(sz.Width,screen.Width-24);sz.Height=Math.Min(sz.Height,screen.Height-24);
            Bounds=new(screen.Left+(screen.Width-sz.Width)/2,screen.Top+(screen.Height-sz.Height)/2,sz.Width,sz.Height);
            if(Files.Get<int[]>("bounds") is {Length:4} r){
                Rectangle rect=new(r[0],r[1],r[2],r[3]);
                if(Screen.AllScreens.Any(x=>x.WorkingArea.Contains(rect)))Bounds=rect;
            }
            int round=2, dark=1;
            DwmSetWindowAttribute(Handle,33,ref round,4);DwmSetWindowAttribute(Handle,20,ref dark,4);
            Apply();AccountState();media.Sources=items=>Post("sources",items);BeginQueue();_=Poll();
            if(Qa&&Environment.GetEnvironmentVariable("TL_QA_VIDEO")!=null)OpenWeb();
            shownOnce=true;
            await OpenView();
        }catch(Exception e){Files.Log(e);Toast("操作失败，请重试");}
    }
    async Task OpenView(){
        if(quitting||web!=null)return;
        background=false;
        try{
            var browser=web=new WebView2{Dock=DockStyle.Fill,Visible=false,DefaultBackgroundColor=BackColor,AllowExternalDrop=false};
            Controls.Add(browser);
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Files.Root,"view"));
            if(quitting||web!=browser)return;
            await browser.EnsureCoreWebView2Async(env);
            if(quitting||web!=browser)return;
            var core=browser.CoreWebView2;
            try{core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Low;}catch(NotImplementedException){}
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsZoomControlEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.Settings.IsSwipeNavigationEnabled=false;
            core.Settings.IsPinchZoomEnabled=false;
            core.NewWindowRequested+=(_,e)=>e.Handled=true;
            core.NavigationStarting+=(_,e)=>{if(e.Uri!="about:blank"&&!e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase))e.Cancel=true;};
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.WebMessageReceived+=async(_,e)=>{
                if(quitting||web!=browser)return;
                try{using var doc=JsonDocument.Parse(e.WebMessageAsJson);await Command(doc.RootElement);}
                catch(OperationCanceledException){}
                catch(Exception ex){Files.Log(ex);Toast(ex is InvalidOperationException or InvalidDataException?ex.Message:"操作失败，请重试");}
            };
            var script=string.Join("\n",Read("i18n.js"),Read("app.js"),Read("queue.js"),Read("settings.js"),Read("input.js"));
            browser.NavigateToString(Read("index.html").Replace("/*style*/",Read("style.css")+"\n"+Read("queue.css")).Replace("/*script*/",script));
        }catch(Exception e){
            if(quitting)return;
            Files.Log(e);MessageBox.Show((English?"Could not start. Check that Microsoft Edge WebView2 Runtime is installed.\n":"启动失败，请确认 Microsoft Edge WebView2 运行时已安装。\n")+e.Message,English?"Tinglan":"听澜");
            ReleaseView();
        }
    }
    void ReleaseView(){
        var old=web;web=null;webReady=false;
        if(old!=null){Controls.Remove(old);old.Dispose();}
    }
    void SendView(string type,object? data){
        if(!webReady||quitting||background)return;
        web?.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new{type,data},Files.Json));
    }
    void Post(string type,object? data=null){
        if(quitting||IsDisposed)return;
        if(InvokeRequired){OnUi(()=>Post(type,data));return;}
        surface.Push(type,data);
        SendView(type,data);
    }
    void Toast(string message)=>Post("toast",message);
    internal static bool IsEnglish(string choice,string system)=>choice switch{
        "zh"=>false,"en"=>true,_=>!system.Equals("zh",StringComparison.OrdinalIgnoreCase)&&!system.StartsWith("zh-",StringComparison.OrdinalIgnoreCase)};
    bool English=>IsEnglish(prefs.UiLanguage,System.Globalization.CultureInfo.CurrentUICulture.Name);
    void LocalizeWindow(){
        var en=English;
        Text=tray.Text=en?"Tinglan · Live lyrics":"听澜 · 实时歌词";
        if(tray.ContextMenuStrip is {} m){
            m.Items[0].Text=en?"Show Tinglan":"显示听澜";
            m.Items[1].Text=en?"Mini lyrics":"迷你歌词";
            m.Items[2].Text=en?"Quit":"退出";
        }
        if(online is {IsDisposed:false})online.Text=en?"YouTube Music · Tinglan":"YouTube Music 网页版 · 听澜";
    }
    void Apply(){
        LocalizeWindow();
        tray.Visible=prefs.Tray;
        TopMost=prefs.Pin||mini;
        Opacity=mini?Math.Clamp(prefs.MiniOpacity/100d,.45,1):1;
        Post("config",new{prefs,mini,expanded,hasKey=Files.Secret(prefs.Endpoint)!="",installed=Translator.Installed,qa=Qa,
            language=English?"en":"zh",pro=Translator.ProInstalled,speechPro=ModelPack.HasSpeech,speechDownload,installing=installer!=null,modelPercent});
    }
    void Expand(){
        if(mini)return;
        if(expanded){Bounds=beforeExpand;expanded=false;}
        else{beforeExpand=Bounds;Bounds=Screen.FromControl(this).WorkingArea;expanded=true;}
        Apply();
    }
    void ToggleMini(){
        if(!mini){
            wasExpanded=expanded;if(expanded)Expand();
            beforeMini=Bounds;mini=true;MinimumSize=Scaled(370,104);
            var sz=Scaled(632,prefs.MiniPreview?162:136);
            Bounds=new(Location.X+(Width-sz.Width)/2,Location.Y+Height-sz.Height,sz.Width,sz.Height);
        }else{
            mini=false;MinimumSize=Scaled(780,520);Bounds=beforeMini;if(wasExpanded)Expand();
        }
        Apply();
    }
    void Save(Preferences value){
        var old=prefs;
        if(old.Startup!=value.Startup){
            using var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if(value.Startup)k.SetValue("Tinglan","\""+Application.ExecutablePath+"\"");else k.DeleteValue("Tinglan",false);
        }
        prefs=value;Files.Set("preferences",prefs);Apply();
        if(!Reusable(old,prefs)||old.PrepareNext!=prefs.PrepareNext||old.Source!=prefs.Source){ResetPreview();Preload();}
        if(old.WebQueue!=prefs.WebQueue)ConfigureBridge(prefs.WebQueue);
        if(old.History!=prefs.History||old.QueueArt!=prefs.QueueArt||old.QueuePreview!=prefs.QueuePreview)UpdateQueue();
        if(current!=null&&(old.Lookup!=prefs.Lookup||old.Second!=prefs.Second||old.AlbumArt!=prefs.AlbumArt))RefreshArtwork(current.Song);
        if(old.Source!=prefs.Source){temporaryWeb=false;Reset();media.Refresh();}
        else if(old.Lookup!=prefs.Lookup||old.Second!=prefs.Second||old.Estimate!=prefs.Estimate||old.Listen!=prefs.Listen||old.BrowserListen!=prefs.BrowserListen||old.SpeechQuality!=prefs.SpeechQuality||old.SpeechLanguage!=prefs.SpeechLanguage||old.TranslationOrder!=prefs.TranslationOrder||old.SmartSkip!=prefs.SmartSkip)Reload();
        else if(old.SkipAiWithPlatform!=prefs.SkipAiWithPlatform||old.Engine!=prefs.Engine||old.Quality!=prefs.Quality||old.Model!=prefs.Model||old.Endpoint!=prefs.Endpoint||old.Style!=prefs.Style||
            old.Script!=prefs.Script||old.SmartSkip!=prefs.SmartSkip||old.Cpu!=prefs.Cpu||old.KeepCache!=prefs.KeepCache)Translate();
    }
    void Window(string action,JsonElement d){
        switch(action){
            case "resize":
                if(expanded||sizingEdge<10||sizingEdge>17)break;
                var r=startBounds;
                int dx=d.GetProperty("dx").GetInt32(),dy=d.GetProperty("dy").GetInt32();
                int l=r.Left,t=r.Top,b=r.Bottom,right=r.Right;
                if(sizingEdge is 10 or 13 or 16)l=Math.Min(l+dx,right-MinimumSize.Width);
                if(sizingEdge is 11 or 14 or 17)right=Math.Max(l+MinimumSize.Width,right+dx);
                if(sizingEdge is 12 or 13 or 14)t=Math.Min(t+dy,b-MinimumSize.Height);
                if(sizingEdge is 15 or 16 or 17)b=Math.Max(t+MinimumSize.Height,b+dy);
                Bounds=Rectangle.FromLTRB(l,t,right,b);break;
            case "move":
                if(expanded)break;
                int hit=d.TryGetProperty("hit",out var a)?a.GetInt32():2;
                if(hit!=2&&(hit<10||hit>17))break;
                if(hit!=2){
                    startBounds=Bounds;sizingEdge=hit;break;
                }
                ReleaseCapture();SendMessage(Handle,0xA1,hit,0);break;
            case "mini":ToggleMini();break;
            case "expand":Expand();break;
            case "minimize":WindowState=FormWindowState.Minimized;break;
            case "close":Close();break;
            case "spotify":
                Process.Start(new ProcessStartInfo("https://open.spotify.com/"){UseShellExecute=true});break;
            case "open":
                var exe=Process.GetProcessesByName("youtube-music-desktop-app").FirstOrDefault()?.MainModule?.FileName;
                var updater=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"youtube_music_desktop_app","Update.exe");
                if(d.TryGetProperty("browser",out var br)&&br.GetBoolean())exe=null;
                else if(exe==null&&File.Exists(updater)){Process.Start(new ProcessStartInfo(updater,"--processStart youtube-music-desktop-app.exe"){UseShellExecute=true});break;}
                Process.Start(new ProcessStartInfo(exe??"https://music.youtube.com/"){UseShellExecute=true});break;
        }
    }
}
