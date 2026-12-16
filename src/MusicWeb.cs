using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Tinglan;

// The optional web player lives in its own WebView2 profile. Only music.youtube.com
// is allowed to supply a frame. Main commands and all local files stay in the app.
sealed class MusicWeb:Form
{
    internal const string SourceId="tinglan.web";
    readonly WebView2 player=new(){Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(19,19,21)};
    readonly Action<string> toast;
    readonly Action signal;
    readonly bool quiet=Environment.GetEnvironmentVariable("TL_QA")=="1";
    long stamp;
    Frame? frame;
    string thumbnail="";
    public bool Intermission {get;private set;}
    public Playlist? List {get;private set;}
    public Frame? Current {
        get{
            if(frame==null)return null;
            var age=(Environment.TickCount64-stamp)/1000d;
            if(age>10&&frame.Playing)return null;
            return frame.Playing?frame with{Position=Math.Min(frame.Song.Duration,frame.Position+age*frame.Rate)}:frame;
        }
    }
    static bool IsPlayer(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="music.youtube.com"&&u.IsDefaultPort;
    public MusicWeb(Action<string> notify,Action changed){
        toast=notify;signal=changed;
        Text="YouTube Music 网页版 · 听澜";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        Size=new Size(1190,779);MinimumSize=new Size(680,460);BackColor=Color.FromArgb(19,19,21);
        Controls.Add(player);
        Shown+=async(_,_)=>await LoadPage();
        FormClosed+=(_,_)=>{frame=null;List=null;signal();};
    }
    static string ReadPart(string name){
        using var s=typeof(MusicWeb).Assembly.GetManifestResourceStream("Tinglan.bridge."+name)!;
        using var reader=new StreamReader(s);return reader.ReadToEnd();
    }
    async Task LoadPage(){
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Files.Root,"player-view"));
            if(IsDisposed)return;
            await player.EnsureCoreWebView2Async(env);
            var core=player.CoreWebView2;
            if(quiet)core.IsMuted=true;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(IsPlayer(e.Uri))core.Navigate(e.Uri);};
            core.NavigationStarting+=(_,e)=>{
                if(!IsPlayer(e.Uri)){
                    if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out var uri)||uri.Scheme!="https"||
                       uri.Host is not ("consent.youtube.com" or "accounts.google.com" or "consent.google.com" or "www.youtube.com")){
                        e.Cancel=true;return;
                    }
                }
                List=null;frame=null;Intermission=false;signal();
            };
            core.NavigationCompleted+=(_,e)=>{if(!e.IsSuccess&&e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)toast("网页加载失败，请检查网络再刷新");};
            core.WebMessageReceived+=(_,e)=>{
                if(IsDisposed||!IsPlayer(e.Source)||!IsPlayer(core.Source))return;
                try{
                    var raw=e.WebMessageAsJson;
                    if(raw.Length>3500000)return;
                    using var data=JsonDocument.Parse(raw);
                    Receive(data.RootElement);
                }catch(Exception e2){Files.Log(e2);}
            };
            string common=ReadPart("content.js");
            var injection=ReadPart("player.js").Replace("/*queue-reader*/",common[..common.IndexOf("function runBridge(",StringComparison.Ordinal)]);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(injection);
            string start="https://music.youtube.com/";
            if(quiet&&Environment.GetEnvironmentVariable("TL_QA_VIDEO") is string id&&Track.VideoCode(id)!="")
                start+="watch?v="+id+"&list=RDAMVM"+id;
            core.Navigate(start);
        }catch(Exception ex){if(!IsDisposed){Files.Log(ex);toast("内置网页初始化失败");Close();}}
    }
    void Receive(JsonElement row){
        if(row.GetProperty("type").GetString()=="error"){toast("网页未接受操作，请在播放页重试");return;}
        if(row.GetProperty("ad").GetBoolean()){
            if(!Intermission){
                Intermission=true;
                if(frame!=null)frame=frame with{Playing=false,CanSkipNext=false,CanSkipBack=false,CanPlay=false,CanSeek=false};
                signal();
            }
            return;
        }
        var title=row.GetProperty("title").GetString()??"";
        var author=row.GetProperty("artist").GetString()??"";
        var seconds=row.GetProperty("duration").GetDouble();
        if(title.Length is 0 or >500||author.Length>500||!double.IsFinite(seconds)||seconds<=0||seconds>86400)return;
        Intermission=false;
        var song=Song.Make(title,author,seconds,"YouTube Music 网页版",SourceId);
        bool changed=frame?.Song.Key!=song.Key,play=row.GetProperty("playing").GetBoolean();
        var img=Track.Thumbnail(row.GetProperty("art").GetString()??"");
        if(changed){List=null;thumbnail="";}
        if(row.TryGetProperty("queueData",out var state)&&state.ValueKind==JsonValueKind.Object){
            var list=DesktopQueue.Parse(state);
            if(list?.Active?.Matches(song)==true)List=list;
            else if(list!=null){
                var candidates=list.Items.Select((t,i)=>(t,i)).Where(x=>x.t.Matches(song)).ToArray();
                if(candidates.Length==1)List=list with{Index=candidates[0].i};
            }
        }
        if(img!="")thumbnail=img;
        var rate=Math.Clamp(row.GetProperty("rate").GetDouble(),0.05,8);
        var pos=Math.Clamp(row.GetProperty("position").GetDouble(),0,seconds);
        stamp=Environment.TickCount64;
        frame=new(song,pos,play,rate,true,true,true,true,thumbnail==""?List?.Active?.Art:thumbnail);
        signal();
    }
    public bool Control(string cmd,double seconds=0,Track? item=null){
        if(Intermission||IsDisposed||player.CoreWebView2 is not {} core||!IsPlayer(core.Source)||frame==null)return false;
        core.PostWebMessageAsJson(JsonSerializer.Serialize(new{cmd,seconds,order=item?.Order,title=item?.Raw,author=item?.OriginalAuthor},Files.Json));return true;
    }
}
sealed partial class Shell
{
    MusicWeb? online;
    bool temporaryWeb;
    readonly System.Windows.Forms.Timer pollTimer=new();
    TaskCompletionSource? waitingPoll;
    bool wakePending;
    void WakePlayer(){
        if(quitting)return;
        if(waitingPoll==null){wakePending=true;return;}
        pollTimer.Stop();
        var pending=waitingPoll;waitingPoll=null;pending.TrySetResult();
    }
    Task NextPoll(int ms){
        if(wakePending){wakePending=false;return Task.CompletedTask;}
        if(quitting)return Task.CompletedTask;
        waitingPoll=new TaskCompletionSource();
        pollTimer.Interval=ms;pollTimer.Start();
        return waitingPoll.Task;
    }
    void OpenWeb(){
        temporaryWeb=prefs.Source is not ("auto" or "browser" or MusicWeb.SourceId);
        if(temporaryWeb)Toast("内置网页播放时临时跟随，关闭网页后恢复原来源");
        if(online==null||online.IsDisposed){
            online=new MusicWeb(Toast,WakePlayer);
            LocalizeWindow();
            online.FormClosed+=(_,_)=>{temporaryWeb=false;WakePlayer();};
            online.Show();
        }else{online.WindowState=FormWindowState.Normal;online.Activate();}
    }
    bool UseWeb=>current?.Song.Id==MusicWeb.SourceId;
    Task<bool> SendPlayer(string action,double seconds=0)=>UseWeb?
        Task.FromResult(online?.Control(action,seconds)==true):media.Send(action,seconds);
}
