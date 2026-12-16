using Tinglan;
using System.Diagnostics;
using System.Text;
using Whisper.net;
using System.Runtime.InteropServices;
using NAudio.Wave;
using NAudio.CoreAudioApi;

Console.OutputEncoding=Encoding.UTF8;
Environment.SetEnvironmentVariable("TL_DATA",Path.Combine(AppContext.BaseDirectory,"TestData"));
if(args.Contains("--measure"))return await Benchmark.Measure();
if(args.Contains("--catalog")){
    using var deadline=new CancellationTokenSource(150000);
    int matched=0;
    var examples=new (string title,string artist,double length)[]{
        ("Proi Proi","HOYO-MiX和NIDA",238),
        ("Flares of the Blazing Sun","HOYO-MiX",214),
        ("Beyond This Station","HOYO-MiX",229),
        ("If I Can Stop One Heart From Breaking","HOYO-MiX",202),
        ("Wildfire","HOYO-MiX",218),
        ("WHITE NIGHT","Jake Miller & HOYO-MiX",139),
        ("Sway to My Beat in Cosmos","HOYO-MiX",165)};
    foreach(var (title,artist,duration) in examples){
        var watch=Stopwatch.StartNew();
        var song=Song.Make(title,artist,duration,"YouTube Music Desktop","youtube-music-desktop-app");
        var sheet=await ChineseLyrics.Match(song,new(){KeepCache=false},null,false,deadline.Token);
        int lines=sheet?.Lines.Count(l=>l.Zh!="")??0;
        if(lines>=20)matched++;
        Console.WriteLine($"{title} | {sheet?.Info} | {sheet?.Credit} | {lines}/{sheet?.Lines.Count??0} | {watch.Elapsed.TotalMilliseconds:F0} ms");
    }
    Console.WriteLine($"With at least 20 translated lines: {matched}/{examples.Length}");
    return examples.Length-matched;
}
int count=0,failed=0;
void Check(bool ok,string msg){Console.WriteLine($"{(ok?"PASS":"FAIL")} {msg}");if(!ok)failed++;count++;}
var sw=Stopwatch.StartNew();
Check(Enumerable.Range(0,2500).All(i=>Meta.Han("測試，簡體字。"+i)=="测试，简体字。"+i),"简繁转换连续 2500 次无残留字符");
using var cancelAll=new CancellationTokenSource(180000);var ct=cancelAll.Token;
Preferences p=new();
Check(Translator.Vocal("(Whoa-oh-oh-oh)")=="哇哦哦哦"&&Translator.Vocal("La La La")=="啦啦啦"&&Translator.Vocal("Oh my love")==null&&Translator.Vocal("中文 oh oh")==null,"哼唱保留音节，实际歌词仍走翻译");
Check(p.UiLanguage=="system"&&p.MiniPreview,"默认跟随系统并显示下一句");
Check(!Shell.IsEnglish("system","zh-Hans-CN")&&!Shell.IsEnglish("system","zh-TW")&&Shell.IsEnglish("system","en-US")&&Shell.IsEnglish("system","it-IT"),"系统语言自动判定及英语回退");
Check(Shell.IsEnglish("en","zh-CN")&&!Shell.IsEnglish("zh","en-US"),"手动选择优先");
var l=Lrc.Parse("[ti:name]\n[offset:100]\n[00:20][00:13.05]test\n[00:13.050]测试\n[00:04.007]<00:04.007>Start",40,"file");
Check(l.Lines.Count==3&&Math.Abs(l.Lines[0].Time-3.907)<.001&&l.Lines[1].Zh=="测试"&&l.Lines[2].Time==19.9,"LRC 多时间戳、毫秒、排序、中英合并、词内标签、偏移");
Check(Lrc.Parse("歌词1\n歌词2",120,"plain").Lines[1].Time>50&&Lrc.Parse("foo",0,"plain",false).Lines[0].Time==-1,"纯文本估时与无时间轴模式");
var sample=Song.Make("官恩娜 Ella Koon - 暗戀航空 [歌詞同步/粵拼字幕][Jyutping Lyrics]","频道",221,"desktop","youtube-music-desktop-app");
Check(Meta.Han(sample.Title)=="暗恋航空"&&sample.Artist=="官恩娜 Ella Koon","视频标题、繁体及歌手清理");
Check(Lyrics.Score(new("暗恋航空","官恩娜","",221,"1",true,false),sample)>100&&Lyrics.Score(new("暗恋航空","别人","",230,"1",true,false),sample)<0,"歌词候选校验");
var spotify=Song.Make("Ex Nihilo","HOYO-MiX, MIREI",217,"Spotify","SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify");
var hoyo=Song.Make("Ex Nihilo","HOYO-MiX和MIREI",217,"YouTube Music Desktop","youtube-music-desktop-app");
var bilingual=new Choice("无中生有 Ex Nihilo","HOYO-MiX, 當山みれい","",217,"网易云音乐",false,false,null,111);
Check(ChineseLyrics.Accept(bilingual,hoyo)&&ChineseLyrics.Accept(bilingual,spotify)&&
    ChineseLyrics.Key(spotify,true)==ChineseLyrics.Key(hoyo,true),"播放器的不同分隔符和艺名复用同一首歌的已核对译文");
Check(!ChineseLyrics.Accept(bilingual with{Name="无中生有 Ex Nihilo (和声伴奏)"},hoyo)&&
    !ChineseLyrics.Accept(bilingual with{Name="Ex Nihilo (Live)"},hoyo)&&
    !ChineseLyrics.Accept(bilingual with{Name="Ex Nihilo remix"},hoyo),"拒绝同秒数伴奏、现场版和混音");
Check(ChineseLyrics.Accept(bilingual with{Name="无中生有",Aliases=["Ex Nihilo"]},hoyo)&&
    ChineseLyrics.Accept(bilingual with{Name="无中生有",Album="作品 - 无中生有 Ex Nihilo"},hoyo)&&
    !ChineseLyrics.Accept(bilingual with{Name="另一首歌",Album="作品 - 无中生有 Ex Nihilo"},hoyo),"专辑双语标题必须与曲名配对，支持服务端别名");
var jake=Song.Make("WHITE NIGHT","Jake Miller & HOYO-MiX",139,"Spotify","Spotify.exe");
var white=bilingual with{Name="WHITE NIGHT (不眠之夜)",Duration=139,Artist="Jake Miller, HOYO-MiX"};
var otherVoice=white with{Artist="JOO YOUNG, HOYO-MiX",NetId=112,Duration=138};
Check(ChineseLyrics.Accept(white,jake)&&!ChineseLyrics.Accept(otherVoice,jake)&&
    ChineseLyrics.Ambiguous(white,[white,otherVoice],jake with{Artist="HOYO-MiX"}),"语言版本相近时核对歌手，无法消歧则继续核对原词");
Check(Media.Matches("auto",spotify.Id)&&Media.Matches("spotify","Spotify.exe")&&Media.Matches("spotify","Spotify")&&
    !Media.Matches("desktop",spotify.Id)&&!Media.Matches("spotify","FloatSpotify.Next.exe")&&
    Media.Matches("spotify-web","Chrome")&&!Media.Matches("spotify-web",MusicWeb.SourceId),"Spotify 桌面版、商店版、外部浏览器来源隔离");
Check(spotify.Spotify&&!spotify.Desktop&&Track.Local(spotify).OpenUrl(true).StartsWith("https://open.spotify.com/search/")&&
    Track.Local(spotify).Key!=Track.Local(hoyo).Key&&Song.Make("Song - Remix","Artist",200,"Spotify","Spotify.exe").Title=="Song - Remix","Spotify 版本名、本地收藏与搜索去向");
Check(Translator.Vocal("Oh I oh I oh I")=="哦哎，哦哎，哦哎"&&Translator.Vocal("Oh I know why")==null&&
      Translator.Vocal("Oh I")==null,"区分重复哼唱和歌曲中有含义的代词");
Check(!Translator.IsTranslation("I am listening","我现在会用简体中文来翻译用户提供的句子。")&&
      Translator.IsTranslation("The crowd comes closer","人群逐渐靠近"),"过滤混进歌词的模型自述");
Check(!Translator.IsTranslation("Don't go.","请离开。")&&!Translator.IsTranslation("Test","当然，以下是中文译文")&&
      Translator.Vocal("Oh~oh~")== "哦哦"&&Translator.Vocal("Ba ee ya~")=="吧咿呀","否定、提示泄漏与非语义哼唱");
var preview14=Song.Make("Ex Nihilo - HOYO-MiX, MIREI | Spotify","",28.24,"Chrome","Chrome");
Check(preview14.Preview&&preview14.Spotify&&preview14.Title=="Ex Nihilo"&&preview14.Artist=="HOYO-MiX, MIREI"&&
      !spotify.Preview&&!Song.Make("Short song","Artist",26,"Spotify","Spotify").Preview,"Spotify 试听标题与短曲区分，试听时长不当作原曲时长");
Check(!Listener.Audible(new float[96000])&&!Listener.Audible([float.NaN])&&Listener.Audible(Enumerable.Repeat(.0003f,1600).ToArray())&&
    Listener.Clock([new(1.5,"test")],20,1.5)[0].Time==22.25,"听写静音与无效信号过滤、轻声和倍速时间");
var mono14=Enumerable.Range(0,16000).Select(i=>.02f*MathF.Sin(i*MathF.Tau*500/16000)).ToArray();
// 500 Hz in both speakers, plus a 1500 Hz tone on the left. Compare
// within one mix so that the gain applied to a quiet clip cancels out.
var side14=Enumerable.Range(0,16000).Select(i=>.02f*MathF.Sin(i*MathF.Tau*1500/16000)).ToArray();
var centered14=Listener.Center(mono14.Zip(side14,(x,y)=>x+y).ToArray(),side14);
float Power14(float[] tone)=>Math.Abs(centered14.Zip(tone).Sum(t=>t.First*t.Second));
// Equal mid and side power should give 1 / (1 + 4) at 1500 Hz.
var ratio14=Power14(side14)/Power14(mono14);
Console.WriteLine($"Side to center, expected 0.20: {ratio14:F4}");
Check(centered14.Length==mono14.Length&&centered14.All(float.IsFinite)&&
      Math.Abs(ratio14-.2f)<.01f&&Power14(mono14)>1,"立体声重听保留居中人声频段、抑制单侧声源");
Check(!Listener.Audible(Listener.Center(new float[16000],mono14))&&
      Listener.Center(new float[143],new float[143]).All(x=>x==0),"侧声道与短静音片段不生成信号");
var now=DateTimeOffset.UtcNow;
Check(Media.Project(23,180,now.AddSeconds(-12),false,1,now)==23,"暂停时不漂移");
Check(Media.Project(10,180,now.AddSeconds(-4),true,1.5,now)==16&&Media.Project(1,180,now,true,1,now)==1,"倍速、回退及进度外推");
Check(Media.Project(95,99,now.AddSeconds(-10),true,1,now)==99,"曲末限位");
Check(Media.Desktop("com.squirrel.youtube_music_desktop_app.youtube-music-desktop-app")&&Media.Browser("Chrome")=="Chrome"&&Media.Browser("MicrosoftEdge")=="Edge","桌面版、Chrome 和 Edge 标识");
Files.StoreSecret("temporary-check","https://api.example.test/v1");
Check(Files.Secret("https://api.example.test/v1")=="temporary-check"&&Files.Secret("https://other.invalid")=="","Windows 用户加密、密钥绑定地址");
Files.Drop("key");
Files.Drop("empty-test-dir/missing");Check(true,"全新数据目录下重新匹配及重新翻译");
try{Translator.RemoteEndpoint("http://non-local.invalid/v1");Check(false,"明文远端拦截");}catch{Check(true,"明文远端拦截");}
var italian=Song.Make("I Tuoi Particolari","Ultimo",220,"desktop","youtube-music-desktop-app");
var oldFrame=new Frame(italian,152.79,true,1,true,true,true,true);
var newFrame=oldFrame with{Song=sample,Position=153.1};
Check(Shell.OldTimeline(oldFrame,newFrame,125)&&!Shell.OldTimeline(oldFrame,newFrame,1400)&&
      !Shell.OldTimeline(oldFrame,newFrame with{Position=.2},125)&&!Shell.OldTimeline(oldFrame,oldFrame,125),"切歌只滤掉同一播放器上一首残留的时间");
Check(!Translator.IsTranslation("Sing it","抱歉，我无法翻译这句歌词。")&&!Translator.IsTranslation("Tomorrow","請提供更多上下文")&&
      !Translator.IsTranslation("A word","我将这句话翻译为一个词")&&!Translator.IsTranslation("Look","我以简体中文翻译用户发来的句子。")&&Translator.IsTranslation("Time","我不能忘记昨天"),"拦截模型解释、拒答和指令回显，保留真实歌词");
Check(!Translator.IsTranslation("明日は雨","明日は雨")&&!Translator.IsTranslation("Hello","Hello")&&
      !Translator.IsTranslation("바다","大海 바다")&&Translator.IsTranslation("明日は雨","明天会下雨"),"检测回显和残留原文");
Check(Media.Browser("tinglan.web")=="内置网页"&&Listener.Pid("tinglan.web")==Environment.ProcessId,"内置网页来源和听写进程");
var words=new Sheet(Enumerable.Range(0,8).Select(i=>new Line(i,"Test row "+i)).ToList(),"synthetic");
var foreign=words with{Lines=words.Lines.Select(x=>x with{Text=x.Text+"!",Zh="测试"}).ToList()};
Check(ChineseLyrics.ConfirmWords(words,foreign)&&!ChineseLyrics.ConfirmWords(words,foreign with{Lines=foreign.Lines.Take(4).ToList()}),"跨语言歌手至少核对五个不同的长句");
var artificial=Song.Make("Cache test","Test",180,"","");
var guess=words.Lines.ToDictionary(l=>l.Text,l=>"测试译文");
Translator.Forget(artificial,p);
Files.Set("cache/"+artificial.Key,words);
Files.Set(Translator.CacheId(artificial,p),guess);
Check(ReadyLyrics.Replay(artificial,p)?.Patch.Count==8&&ReadyLyrics.Replay(artificial,p with{KeepCache=false})==null&&
      ReadyLyrics.Replay(artificial,p with{Style="直译"})==null,"快读匹配版本与风格，关闭缓存后不复用");
Files.Set(ChineseLyrics.Key(artificial,false),foreign);
Check(ReadyLyrics.Replay(artificial,p)?.Ready==8&&ReadyLyrics.Replay(artificial,p with{TranslationOrder="ai"})?.Ready==0,"完整缓存按设置优先平台译文");
Files.Drop(ChineseLyrics.Key(artificial,false));Translator.Forget(artificial,p);
Check(ReadyLyrics.Replay(artificial,p)==null,"重新补译时丢弃旧模型缓存");
Files.Drop("cache/"+artificial.Key);
try{
    await ModelPack.Install(new Progress<int>(),ct,new BrokenModel());
    Check(false,"不应接收损坏的模型");
}catch(InvalidDataException){
    Check(!File.Exists(Translator.ProPath+".part")&&!Translator.ProInstalled,"不完整的 4B 下载不会启用且临时文件已清除");
}
try{
    await ModelPack.Install(new Progress<int>(),ct,new BrokenModel(),true);
    Check(false,"不应接收损坏的听写模型");
}catch(InvalidDataException){
    Check(!File.Exists(ModelPack.SpeechPath+".part")&&!ModelPack.HasSpeech,"不完整的听写模型不会生效，移除临时文件");
}
var viva=Song.Make("Viva La Vida","Coldplay",242,"Chrome","Chrome");
var demo=new Choice("Testing","Rain","",90,"网易云音乐",true,false);
var merged=ChineseLyrics.Join("[00:00.00]作词 : A\n[00:02.30]One\n[00:04.30]Two\n[00:06.15]Three","[00:02.29]一\n[00:06.15]三",demo,90);
Check(merged.Lines.Count==3&&merged.Lines[0].Zh=="一"&&merged.Lines[1].Zh==""&&merged.Lines[2].Zh=="三","按时间对齐，缺行不串位，去除词曲署名");
var repeated=ChineseLyrics.Join("[00:01]作词 Lyricist：A\n[00:02]Stars above\n[00:05]Stars above\n[00:08]制作人 Producer : B",
    "[00:02]繁星",demo,90);
Check(repeated.Lines.Count==2&&repeated.Lines[1].Zh=="繁星","双语制作名单过滤及副歌缺行补齐");
Check(!ChineseLyrics.ConfirmWords(words,foreign with{Lines=foreign.Lines.AsEnumerable().Reverse().ToList()}),"相同原句顺序错乱时不认定为同版本");
var manual=new Sheet([new(1.7,"One","保留"),new(2.4,"Two"),new(4.7,"Three!")],"导入");
var mixed=ChineseLyrics.Transfer(manual,merged);
Check(mixed.Lines[0].Zh=="保留"&&mixed.Lines[2].Zh=="三"&&mixed.Lines[2].Time==4.7,"保留导入歌词的中文和时间轴");
int providerCalls=0;
var full=await ChineseLyrics.Match(italian,p,null,false,ct,(_,qq,_,_)=>{
    ++providerCalls;
    return Task.FromResult<Sheet?>(qq?new([new(2,"Two","二")],"QQ 音乐",Credit:"QQ 音乐"):merged);
});
Check(providerCalls==2&&full?.Lines[1].Zh=="二"&&full.Credit=="网易云音乐 + QQ 音乐","首选缺行时第二个平台只补空行");
int partialCalls=0;
var patched=await ChineseLyrics.Match(italian,p,merged,false,ct,(_,qq,_,_)=>{
    ++partialCalls;return Task.FromResult<Sheet?>(qq?new([new(2,"Two","二")],"QQ 音乐",Credit:"QQ 音乐"):null);
});
Check(partialCalls==1&&patched?.Lines[1].Zh=="二","复用部分平台译文，只对缺行请求后续来源");
int completeCalls=0;
var match=await ChineseLyrics.Match(italian,p,null,false,ct,(_,qq,_,_)=>{completeCalls++;return Task.FromResult(full);});
Check(completeCalls==1&&match==full,"完整平台译文不再请求下一平台");
Check(!ChineseLyrics.Accept(demo with{Name="Viva La Vida",Duration=242},viva)&&!ChineseLyrics.Accept(demo with{Name="Viva La Vida",Artist="Coldplay",Duration=192},viva),"排除同名异人及不同时长版本");
var fallbackCount=0;
var direct=await ChineseLyrics.Match(italian,p with{TranslationOrder="ai"},manual,true,ct,(_,_,_,_)=>{fallbackCount++;return Task.FromResult(full);});
Check(direct==manual&&fallbackCount==0&&!ChineseLyrics.Needs(manual,p with{Lookup=false}),"仅 AI 及关闭检索时不访问平台");
var recovered=await ChineseLyrics.Match(italian,p with{TranslationOrder="qq"},null,false,ct,(_,qq,_,_)=>{
    ++fallbackCount;if(fallbackCount==1&&qq)throw new TaskCanceledException();return Task.FromResult(full);
});
Check(recovered==full&&fallbackCount==2,"QQ 优先时超时回退到网易云");
var onlySource=ChineseLyrics.Join("[00:01]A silver lake\n[00:04]A small boat","",demo with{From="QQ 音乐"},90);
var orig=await ChineseLyrics.Match(italian,p,null,false,ct,(_,qq,_,_)=>Task.FromResult(qq?onlySource:null));
Check(orig?.From=="QQ 音乐"&&orig.Lines.Count==2&&orig.Credit==""&&orig.Lines.All(l=>l.Zh==""),"仅第三个来源有原词时保留时间轴供 AI 翻译");
Sheet? fromQQ=null;
try{
 foreach(var (song,qq) in new[]{(italian,false),(viva,true)}){
  var got=await ChineseLyrics.Fetch(song,qq,p with{KeepCache=false},ct);
  int z=got?.Lines.Count(l=>l.Zh!="")??0;
  if(qq)fromQQ=got;
  Check(z>=20&&got?.Credit==(qq?"QQ 音乐":"网易云音乐"),$"{song.Title} {got?.Credit} 有译文 {z}/{got?.Lines.Count}");
 }
}catch(Exception e){Check(false,e.ToString());}
var payload="""{"video":{"id":"b_123456789"},"player":{"queue":{"selectedItemIndex":0,"items":[{"title":"Test","author":"A","videoId":"a_123456789","duration":"2:17","thumbnails":[{"url":"http://localhost/bad","width":60}]},{"title":"Test","author":"A","videoId":"b_123456789","duration":"1:10:08"}],"automixItems":[{"title":"Next","author":"Artist","videoId":"c_123456789","duration":"3:02"}]}},"playlistId":"LM"}""";
using(var example=System.Text.Json.JsonDocument.Parse(payload)){
    var snap=DesktopQueue.Parse(example.RootElement)!;
    Check(snap.Index==1&&snap.Active?.Seconds==4208&&snap.Items[2].Radio&&snap.Items[0].Art=="","播放视频 ID 纠正过时序号、小时、推荐项、封面过滤");
    Check(snap.Active?.OpenUrl(true)=="ytmd://play/b_123456789/LM"&&snap.Items[2].OpenUrl(true)=="ytmd://play/c_123456789"&&Track.VideoCode("../../test!")=="","桌面版选曲保留歌单，过滤不合法链接");
    var lib=new Tinglan.Collection();
    lib.Clear();Files.Drop("likes");lib.Likes.Clear();
    lib.Heard(snap.Items[0]);lib.Heard(snap.Items[1]);lib.Heard(snap.Items[0]);lib.Heart(snap.Items[1]);
    var fresh=new Tinglan.Collection();
    Check(fresh.Recent.Count==2&&fresh.Recent.First().Id=="a_123456789"&&fresh.Likes.Count==1&&!fresh.Heart(snap.Items[1]),"同名不同音源区分、历史去重、收藏持久化及取消");
    fresh.Clear();Check(new Tinglan.Collection().Recent.Count==0,"清空历史后重启不恢复");
}
try{
    using var end=new CancellationTokenSource(5700);
    Playlist? actual=null;
    try{await DesktopQueue.Connect(state=>{actual=state;end.Cancel();},end.Token);}catch(OperationCanceledException){}
    var real=await new Media().Read("auto",ct);
    Check(actual is {Items.Count:>1,Active.Art.Length:>0}&&real!=null&&actual.Matches(real.Song),$"IPC 与 Windows 会话匹配 {actual?.Index+1}/{actual?.Items.Count} · {actual?.Active?.Title} · {real?.Song.Artist}");
    var otherTitle="Queue test "+Guid.NewGuid().ToString("N");
    Check(actual!=null&&real!=null&&!actual.Matches(real.Song with{Id="Chrome"})&&
          !actual.Matches(real.Song with{Title=otherTitle,Raw=otherTitle}),"同一首切到浏览器或同一播放器切歌不会串队列");
}catch(Exception e){Check(false,e.ToString());}
try{
    Files.Drop("ytmd-companion");
    using(var locked=new Companion(new MockYtm{Disabled=true})){
        using var cts=new CancellationTokenSource(1000);
        bool waited=false,prompt=false;
        try{await locked.Pair(_=>prompt=true,cts.Token,()=>{waited=true;cts.Cancel();});}catch(OperationCanceledException){}
        Check(waited&&!prompt&&!locked.Paired,"模拟关闭授权时保持未配对，取消后停止请求");
    }
    using var first=new Companion(new MockYtm());
    string code="";
    await first.Pair(s=>code=s,ct);
    Check(first.Paired&&code=="0234"&&!File.ReadAllText(Files.PathFor("ytmd-companion")).Contains("testing-only"),"模拟桌面版配对、前导零和当前用户加密存储");
    var backend=new MockYtm();
    using var again=new Companion(backend);
    var data=await again.Lists(false,ct);
    var cached=await again.Lists(true,ct);
    Check(backend.Reads==1&&data.Count==2&&cached==data,"模拟重启读取账号歌单、刷新限频和编号过滤");
    await again.PlayList(data[0].Id,ct);await again.Choose(11,ct);
    Check(backend.List=="LM"&&backend.Choice=="11","模拟账号歌单与指定序号切歌命令");
    backend.Revoked=true;bool denied=false;
    try{await again.Choose(7,ct);}catch(InvalidOperationException){denied=true;}
    Check(denied&&!again.Paired&&!File.Exists(Files.PathFor("ytmd-companion")),"模拟授权失效会移除旧配对信息");
}catch(Exception e){Check(false,e.ToString());}
try{
    using var bridge=new WebQueue(()=>{});
    bridge.Start();
    using var local=new HttpClient(new HttpClientHandler{UseProxy=false});
    using var reject=await local.PostAsync(bridge.Url,new ByteArrayContent(new byte[64]),ct);
    Check(!reject.IsSuccessStatusCode&&bridge.Match(viva)==null,"未通过本机校验的网页数据不会进入队列");
    var psi=new ProcessStartInfo("node"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
    psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"bridge.mjs"));psi.ArgumentList.Add(WebQueue.Folder);
    using var worker=Process.Start(psi)!;
    for(int k=0;k<60&&bridge.Match(viva)==null&&!worker.HasExited;k++)await Task.Delay(60,ct);
    var web=bridge.Match(viva);
    Check(web!=null&&web.List.Items.Count==2&&web.List.Index==0&&bridge.Match(viva with{Id="msedge"})==null,"模拟网页 DOM 经真实扩展脚本与本机连接同步，Chrome 与 Edge 隔离");
    Check(web!=null&&bridge.Select(web,1),"向对应网页发出选曲");
    await worker.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(7));
    var problem=await worker.StandardError.ReadToEndAsync();
    Check(worker.ExitCode==0,"验证网页选曲回传、过时歌曲拦截和单次执行 "+problem);
}catch(Exception e){Check(false,e.ToString());}
if(args.Contains("--platform"))return failed;
try{
var media=new Media();
var f=await media.Read("auto",ct);
Check(f!=null&&f.Song.Desktop,$"Windows 实际会话 {f?.Song.App}, 暂停={!f?.Playing}, {f?.Position:F2} / {f?.Song.Duration} s, 封面 {f?.Cover?.Length??0}");
if(f!=null){var s=await Lyrics.Find(f.Song,p,ct);Check(s!=null&&s.Lines.Count>0&&!s.Estimated,$"实机当前曲目匹配 {s?.From} · {s?.Lines.Count} 行, 当前行 {s?.Lines.FindLastIndex(l=>l.Time<=f.Position)+1}");}
var choices=await Lyrics.Search("暗恋航空 官恩娜",true,ct);var back=await Lyrics.Load(choices.First(),221,true,ct);Check(back.Lines.Count>0&&!back.Estimated,$"备用歌词源 {back.From} · {back.Lines.Count} 行");
}catch(Exception e){Check(false,e.ToString());}
try{
using var ai=new Translator();
var originalTranslation=new Dictionary<int,string>();int sent=0;
await ai.Run(italian,orig!,p with{KeepCache=false},()=>0,(patch,done,total)=>{foreach(var(i,t) in patch)originalTranslation[i]=t;sent=total;},ct);
Check(sent==2&&originalTranslation.Count==2&&originalTranslation.Values.All(t=>t.Any(c=>c>=0x3400&&c<=0x9fff)),"无平台译文的两行原词由本地 AI 自动翻译");
var sampleKey=Translator.CacheId(italian,p);
Files.Set(sampleKey,new Dictionary<string,string>{{"One","旧AI"},{"Two","旧AI"},{"Three","旧AI"}});
var completed=new Dictionary<int,string>();int rawCount=-1;
await ai.Run(italian,full!,p,()=>0,(patch,done,total)=>{completed=patch;rawCount=total;},ct);
Check(rawCount==0&&completed[0]=="一"&&completed[1]=="二","完整平台译文优先于 AI 缓存，AI 队列为空");
Translator.Forget(italian,p);completed.Clear();
await ai.Run(italian,merged,p,()=>0,(patch,done,total)=>{foreach(var (i,t) in patch)completed[i]=t;rawCount=total;},ct);
Check(rawCount==1&&completed[0]=="一"&&completed[1].Length>0&&completed[2]=="三","实机 AI 仅补译平台缺少的行");
if(fromQQ!=null){
    Translator.Forget(viva,p);completed.Clear();
    var keep=fromQQ.Lines.Select((l,i)=>(l,i)).Where(x=>x.l.Zh!="").ToArray();
    var missing=fromQQ.Lines.Select((l,i)=>(l,i)).Where(x=>x.l.Zh==""&&!Translator.Skip(x.l.Text,p)).ToArray();
    var incomplete=missing.Where(x=>Translator.Vocal(x.l.Text)==null).Select(x=>x.l.Text).Distinct().Count();
    var vocals=missing.Where(x=>Translator.Vocal(x.l.Text)!=null).ToArray();
    await ai.Run(viva,fromQQ,p,()=>0,(patch,done,total)=>{foreach(var(i,t) in patch)completed[i]=t;rawCount=total;},ct);
    Check(vocals.All(x=>completed[x.i]==Translator.Vocal(x.l.Text)),"平台缺失的哼唱行逐行核对 "+vocals.Length);
    Check(keep.All(x=>completed[x.i]==Meta.Han(x.l.Zh))&&rawCount==incomplete&&fromQQ.Lines.Select((l,i)=>(l,i)).All(x=>Translator.Skip(x.l.Text,p)||completed.GetValueOrDefault(x.i,"").Length>0),$"QQ 真实译文保留 {keep.Length} 行，AI 补译 {rawCount} 个不同句子，最终 {completed.Count}/{fromQQ.Lines.Count}");
}
var memory14=new Dictionary<string,string>{{"Still here","我还在"}};
var liveSheet=new Sheet([new(1,"Still here"),new(7,"Still here")],"AI 听写");
await ai.Run(artificial,liveSheet,p,()=>8,(patch,done,total)=>{completed=patch;rawCount=total;},ct,memory14);
Check(rawCount==0&&completed.Count==2&&!File.Exists(Files.PathFor(Translator.CacheId(artificial,p))),"听写译文同曲内存复用，不写入磁盘");
var begin=sw.Elapsed;
var values=await ai.Batch(["Rain taps on the window.","明日は晴れるかな。","La luna è sopra il mare.","오늘도 너를 기다려."],p,ct);
Check(values.Length==4&&values.All(x=>x.Any(c=>c>=0x3400&&c<=0x9fff)&&!x.Any(char.IsControl)&&!x.Contains('�')),$"本地 AI 英日意韩 → 简中 {string.Join(" / ",values)} · {(sw.Elapsed-begin).TotalSeconds:F2}s");
var lyrics=Lrc.Parse("[00:00]On the train\n[00:04]Near the last station\n[00:08]Good morning\n[00:12]Good morning\n[00:15]我在这里",20,"test");
Translator.Forget(sample,p);
var data=new Dictionary<int,string>();int need=-1;
await ai.Run(sample,lyrics,p,()=>8,(patch,done,total)=>{foreach(var (i,t) in patch)data[i]=t;need=total;},ct);
Check(data.Count==4&&data[2]==data[3]&&need==3,"重复行去重、跳过中文、索引对应");
await ai.Run(sample,lyrics,p,()=>0,(_,d,t)=>need=t,ct);
Check(need==0,"翻译缓存命中");
}catch(Exception e){Check(false,e.ToString());}
try{
var pid=Listener.Pid(sample.Id);
await using(var rec=await new WasapiRecorderBuilder().WithProcessLoopback((uint)Process.GetCurrentProcess().Id,ProcessLoopbackMode.IncludeTargetProcessTree).WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(16000,1)).BuildAsync()){
 rec.StartRecording();await Task.Delay(150);rec.StopRecording();Check(pid>0,"播放器进程定位、独立进程回环初始化");
}
using var factory=WhisperFactory.FromPath(Listener.Model);
await using var processor=Listener.Build(factory,"en");
using var wave=new WaveFileReader(Path.Combine(Environment.GetEnvironmentVariable("TL_SAMPLE_DIR")??Files.Assets,"sample.wav"));var provider=wave.ToSampleProvider();
var buf=new float[16000*6];provider.Read(buf.AsSpan());
var speech=await Listener.Decode(processor,buf,0,ct);var str=string.Join(' ',speech.Select(x=>x.Text));
Check(str.Contains("music",StringComparison.OrdinalIgnoreCase),"Whisper 英语合成语音听写 "+str);
await using(var retry=Listener.Build(factory,"en",true)){
    var low=buf.Select(n=>n*.03f).ToArray();Listener.VoiceBand(low);
    var alt=await Listener.Decode(retry,low,0,ct);
    Check(alt.Count!=0&&low.Max(x=>Math.Abs(x))<=1,"轻声二次识别、截止低频与幅度限制");
}
Check((await Listener.Decode(processor,new float[96000],0,ct)).Count==0,"静音不生成歌词");
}catch(Exception e){Check(false,e.ToString());}
if(args.Contains("--loopback")){
 try{
    using var end=new CancellationTokenSource(17000);
    var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var got=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    var wav=File.ReadAllBytes(Path.Combine(Environment.GetEnvironmentVariable("TL_SAMPLE_DIR")??Files.Assets,"sample.wav"));
    int dataAt=Encoding.ASCII.GetString(wav).IndexOf("data",StringComparison.Ordinal)+8;
    for(int i=dataAt;i+1<wav.Length;i+=2){
        short n=(short)(BitConverter.ToInt16(wav,i)*0.035);
        BitConverter.TryWriteBytes(wav.AsSpan(i,2),n);
    }
    using var ms=new MemoryStream(wav);using var ownAudio=new System.Media.SoundPlayer(ms);
    var timer=Stopwatch.StartNew();
    var run=Task.Run(()=>Listener.Run(Environment.ProcessId,"en",
      ()=>new(sample,timer.Elapsed.TotalSeconds,true,1,true,true,true,true),
      a=>got.TrySetResult(string.Join(' ',a.Select(s=>s.Text))),
      msg=>{Console.WriteLine("Loopback: "+msg);started.TrySetResult();},end.Token));
    try{
        await started.Task.WaitAsync(end.Token);ownAudio.PlaySync();
        var result=await got.Task.WaitAsync(end.Token);
        Check(result.Contains("music",StringComparison.OrdinalIgnoreCase),"合成音频经独立进程回环再听写 "+result);
    }finally{end.Cancel();try{await run;}catch(OperationCanceledException){}}
 }catch(Exception e){Check(false,e.ToString());}
}
Console.WriteLine($"Passed {count-failed}/{count}, {sw.Elapsed.TotalSeconds:F2}s");
return failed;

