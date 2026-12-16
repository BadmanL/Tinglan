using System.Text.Json;
using System.Diagnostics;
namespace Tinglan;
internal record TranslationState(Dictionary<int,string> Patch,string Engine,string Credit="",int Ready=0,bool NeedAi=false,int Done=0,int Total=0);
sealed partial class Shell
{
    volatile Frame? current;
    Sheet? lyrics;
    CancellationTokenSource songCancel=new(),translationCancel=new(),queryCancel=new();
    readonly List<Finder.Hit> choices=[];
    CancellationTokenSource pickCancel=new();
    int searchId=-1,previewIndex=-1;
    Sheet? previewSheet;
    void CloseSearch(){
        Renew(ref queryCancel);Renew(ref pickCancel);
        choices.Clear();searchId=previewIndex=-1;previewSheet=null;
    }
    bool reading;
    // Live captions are transient. Only the UI thread updates this per-song memo.
    string liveCacheKey="";
    readonly Dictionary<string,string> liveTranslations=new();
    volatile bool live,lookingUp;
    int missing,frameNo;
    Frame? priorSong;
    long transitioned;
    internal static bool OldTimeline(Frame? previous,Frame incoming,long elapsedMs)=>previous!=null&&
        previous.Song.Id==incoming.Song.Id&&previous.Song.Key!=incoming.Song.Key&&previous.Position>3&&
        elapsedMs>=0&&elapsedMs<1100&&Math.Abs(incoming.Position-previous.Position)<1.9;
    string? customStatus;
    string? playerCover,albumCover;
    CancellationTokenSource artCancel=new();
    async void RefreshArtwork(Song s){
        Renew(ref artCancel);var token=artCancel.Token;
        albumCover=null;
        Post("cover",playerCover);
        if(!prefs.AlbumArt||!prefs.Lookup||!prefs.Second||s.Title==s.Raw&&playerCover is {Length:>48000})return;
        try{
            await Task.Delay(750,token);
            var cover=await Lyrics.Artwork(s,prefs,token);
            if(cover!=null&&!token.IsCancellationRequested){albumCover=cover;Post("cover",cover);}
        }catch(Exception){}
    }
    async Task Poll(){
        if(reading)return;reading=true;
        bool waiting=false;
        while(!life.IsCancellationRequested){
            try{
                var src=prefs.Source;
                var frame=src==MusicWeb.SourceId?null:await media.Read(src,life.Token);
                if((temporaryWeb||src is "auto" or "browser" or MusicWeb.SourceId)&&online?.Current is {} webFrame&&
                    (frame==null||webFrame.Playing||!frame.Playing&&UseWeb))frame=webFrame;
                if(src!=prefs.Source||quitting)continue;
                bool intermission=online?.Intermission==true&&(frame==null||frame.Song.Id==MusicWeb.SourceId);
                if(intermission!=waiting){
                    waiting=intermission;
                    if(waiting)Toast("网页正在播放广告，音乐开始后会继续同步");
                }
                if(frame==null){
                    if(missing++==3||frameNo==0)Reset();
                }else{
                    missing=0;var old=current;
                    bool changed=old==null||old.Song.Key!=frame.Song.Key||old.Song.Id!=frame.Song.Id||
                        old.Song.Duration>0&&frame.Song.Duration>0&&Math.Abs(old.Song.Duration-frame.Song.Duration)>3;
                    // Windows sometimes changes the title before the playback timestamp.
                    if(old==null||old.Song.Key!=frame.Song.Key||old.Song.Id!=frame.Song.Id){priorSong=old;transitioned=Environment.TickCount64;}
                    if(OldTimeline(priorSong,frame,Environment.TickCount64-transitioned))frame=frame with{Position=0};
                    else priorSong=null;
                    current=frame;
                    if(changed){
                        CancelSong();
                        Post("song",new{song=frame.Song,shift=Files.Get<int>("offset/"+frame.Song.Key)});
                        playerCover=frame.Cover;
                        RefreshArtwork(frame.Song);
                    }else if(frame.Cover!=null&&frame.Cover!=playerCover){
                        playerCover=frame.Cover;
                        if(albumCover==null)Post("cover",playerCover);
                    }
                    if(changed||frame.Playing||old!.Playing||old.CanPlay!=frame.CanPlay||old.Position!=frame.Position||old.Song.Duration!=frame.Song.Duration||frameNo%8==0)
                        Post("time",new{frame.Position,frame.Song.Duration,frame.Playing,frame.Rate,frame.CanSeek,frame.CanSkipNext,frame.CanSkipBack,frame.CanPlay});
                    if(changed||old!.Song.Duration!=frame.Song.Duration||frame.Playing!=old.Playing||UseWeb&&online?.List!=lastWebList)UpdateQueue();
                    if(changed||old!.Song.Duration==0&&frame.Song.Duration>0)Reload();
                }
                if(frameNo++%10==0)ai.Idle();
            }catch(OperationCanceledException)when(life.IsCancellationRequested){break;}
            catch(Exception e){if(missing++==3){Reset();media.Refresh();Files.Log(e);Toast("等待 Windows 媒体会话恢复");}}
            try{await NextPoll(UseWeb?350:current?.Playing==true?220:350);}catch{break;}
        }
    }
    void Reset(){
        current=null;Renew(ref artCancel);CancelSong();Post("idle");lastHistory="";UpdateQueue();
    }
    static void Renew(ref CancellationTokenSource cts){
        var old=cts;cts=new();old.Cancel();old.Dispose();
    }
    void CancelSong(){
        Renew(ref songCancel);Renew(ref translationCancel);CloseSearch();
        liveTranslations.Clear();liveCacheKey="";
        rawLive=null;lyrics=null;live=false;lookingUp=false;customStatus=null;
    }
    void Reload(bool force=false,bool speech=false){
        if(current is not {Song:var song})return;
        CancelSong();
        var token=songCancel.Token;
        Post("loading");
        _=Resolve(song,prefs,token,force,speech);
    }
    async Task Resolve(Song song,Preferences options,CancellationToken cancel,bool force,bool speech){
        // A web preview has a clip clock, not the length of the recording.
        // Match the recording by title and artist. The listener can anchor a line.
        if(song.Preview)song=song with{Duration=0};
        try{
            if(!speech){
                string key="cache/"+song.Key;string pin="manual/"+song.Key;
                if(force){Files.Drop(key);Files.Drop(pin);Files.Drop(ChineseLyrics.Key(song,true));Files.Drop(ChineseLyrics.Key(song,false));Files.Drop(ChineseLyrics.LastKey(song,options));}
                var found=Files.Get<Sheet>(pin);
                var pinned=found!=null;
                if(!force&&!pinned&&options.PrepareNext&&prepared is {} view&&Reusable(view.Settings,options)&&view.Track.Matches(song)){
                    prepared=null;Display(view.Render,false);return;
                }
                if(!force&&!pinned&&ChineseLyrics.Last(song,options) is Sheet previous){
                    if(ReadyLyrics.From(song,options,previous) is {} viewNow)Display(viewNow,false);else ShowSheet(previous);
                    return;
                }
                bool preferQQ=options.TranslationOrder=="qq";
                if(!pinned&&options.Lookup&&options.TranslationOrder!="ai"&&
                    ChineseLyrics.Cached(song,preferQQ,options) is Sheet cached){
                    if(!ChineseLyrics.Needs(cached,options)){
                        if(ReadyLyrics.From(song,options,cached) is {} fast)Display(fast,false);else ShowSheet(cached);
                        return;
                    }
                    if(cached.Lines.Count(l=>l.Zh!="")>=cached.Lines.Count*.55)found=cached;
                }
                if(found==null&&options.KeepCache&&File.Exists(Files.PathFor(key))&&
                    DateTime.UtcNow-File.GetLastWriteTimeUtc(Files.PathFor(key))<TimeSpan.FromDays(45))found=Files.Get<Sheet>(key);
                if(found?.Estimated==true&&found.Lines.Count>0&&(found.Lines[0].Time<0)==options.Estimate)
                    found=Lrc.Parse(string.Join("\n",found.Lines.Select(x=>x.Text)),song.Duration,found.From,options.Estimate);
                Task<Sheet?>? first=null;
                using var background=CancellationTokenSource.CreateLinkedTokenSource(cancel);
                var lookup=background.Token;
                if(found==null&&options.Lookup){
                    await Task.Delay(110,cancel);
                    // A complete bilingual match can arrive before the stand-alone lyric search.
                    using var original=CancellationTokenSource.CreateLinkedTokenSource(cancel);
                    var sourceToken=original.Token;
                    var plain=Task.Run(()=>Lyrics.Find(song,options,sourceToken),sourceToken);
                    if(options.TranslationOrder!="ai"&&!Translator.Skip(song.Title,options))
                        first=Task.Run(()=>ChineseLyrics.First(song,options,lookup,plain),lookup);
                    try{
                        if(first!=null&&await Task.WhenAny(first,plain)==first&&await first is {Lines.Count:>=4,Credit.Length:>0} direct&&!ChineseLyrics.Needs(direct,options)){
                            cancel.ThrowIfCancellationRequested();
                            original.Cancel();
                            _=plain.ContinueWith(t=>{_=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                            if(ReadyLyrics.From(song,options,direct) is {} ready)Display(ready,false);else ShowSheet(direct);
                            return;
                        }
                        found=await plain;
                        cancel.ThrowIfCancellationRequested();
                        if(found!=null&&options.KeepCache)Files.Set(key,found);
                    }catch(Exception e)when(!cancel.IsCancellationRequested){Files.Log(e);customStatus="歌词服务暂时无法访问";}
                }
                if(cancel.IsCancellationRequested)return;
                if(ChineseLyrics.Needs(found,options)){
                    lookingUp=true;
                    var initial=found;
                    var known=options.SkipAiWithPlatform&&found!=null&&!LyricPolicy.HasPlatform(found)?null:ReadyLyrics.From(song,options,found);
                    if(known!=null)Display(known,pinned,true);
                    else if(found!=null){
                        lyrics=found;
                        Post("sheet",new{item=found,live=false,manual=pinned});
                    }
                    if(known==null)Post("platformCheck");
                    Task<Sheet?> Fetch(Song s,bool qq,Preferences p,CancellationToken ct)=>
                        first!=null&&qq==preferQQ?first.WaitAsync(ct):ChineseLyrics.Fetch(s,qq,p,ct,Task.FromResult(initial));
                    found=await Task.Run(()=>ChineseLyrics.Match(song,options,found,pinned,cancel,Fetch),cancel);
                    cancel.ThrowIfCancellationRequested();
                    if(!pinned&&found is {Credit.Length:0,Lines.Count:>0}&&options.KeepCache&&found.From=="QQ 音乐")Files.Set(key,found);
                    lookingUp=false;
                    if(known!=null&&ReferenceEquals(initial,found)&&Reusable(options,prefs)){
                        Post("checked");return;
                    }
                }
                background.Cancel();
                if(found!=null){ShowSheet(found);return;}
            }
            if(speech||(options.Listen&&(song.Desktop||Media.Spotify(song.Id))&&Media.Browser(song.Id)=="")||(options.BrowserListen&&Media.Browser(song.Id)!="")){
                int pid=Listener.Pid(song.Id);
                if(pid>0){
                    live=true;LiveInfo("正在启动本机听写");
                    var cfg=options;
                    await Task.Run(()=>Listener.Run(pid,cfg.SpeechLanguage,()=>current,
                        lines=>OnUi(()=>{if(!cancel.IsCancellationRequested)Heard(lines);}),
                        msg=>OnUi(()=>{if(!cancel.IsCancellationRequested)LiveInfo(msg);}),cancel,cfg.SpeechQuality),cancel);
                    return;
                }
            }
            Post("none",new{message=customStatus??(options.Lookup?"暂时没有匹配的歌词":"已关闭自动检索"),listen=Listener.Pid(song.Id)>0});
        }catch(Exception e)when(cancel.IsCancellationRequested||e is OperationCanceledException&&quitting){}
        catch(Exception e){
            Files.Log(e);live=false;lookingUp=false;
            Post("none",new{message="暂时无法获取歌词，请尝试搜索或导入",listen=Listener.Pid(song.Id)>0});
        }
    }
    void LiveInfo(string message)=>Post("listening",message);
    List<Line>? rawLive;
    void Heard(List<Line> lines){
        var rows=rawLive??[];
        foreach(var line in lines){
            if(!rows.Any(x=>Math.Abs(x.Time-line.Time)<1.4))rows.Add(line);
        }
        rawLive=rows.OrderBy(x=>x.Time).TakeLast(600).ToList();
        ShowSheet(new(rawLive,"AI 听写"));
    }
    void ShowSheet(Sheet item){
        item=LyricPolicy.View(item);
        lyrics=item;
        Post("sheet",new{item,live,manual=current!=null&&File.Exists(Files.PathFor("manual/"+current.Song.Key))});
        Translate();
    }
    void Translate(){
        Renew(ref translationCancel);
        var token=translationCancel.Token;
        if(current==null||lyrics==null||lyrics.Lines.Count==0||lookingUp)return;
        var song=current.Song;var sheet=lyrics;var p=LyricPolicy.For(sheet,prefs);
        // A live transcript must stay local, even with an external translator configured.
        if(live&&p.Engine!="off")p=p with{Engine="local",KeepCache=false};
        var patchLive=new Dictionary<int,string>();
        Dictionary<string,string>? transient=null;
        if(live&&p.Engine!="off"){
            var key=Translator.CacheId(song,p);
            if(liveCacheKey!=key){liveTranslations.Clear();liveCacheKey=key;}
            for(int i=0;i<sheet.Lines.Count;i++)if(liveTranslations.TryGetValue(sheet.Lines[i].Text,out string? value))patchLive[i]=value;
            transient=new(liveTranslations);
        }
        int ready=sheet.Lines.Count(l=>l.Zh.Length>0);
        bool needAi=p.Engine!="off"&&sheet.Lines.Any(l=>l.Zh==""&&!Translator.Skip(l.Text,p));
        Post("clearTranslation",new TranslationState(patchLive,p.Engine,sheet.Credit,ready,needAi));
        if(p.Engine=="off"){
            var patch=sheet.Lines.Select((l,i)=>(l,i)).Where(x=>x.l.Zh!="").ToDictionary(x=>x.i,x=>Meta.Han(x.l.Zh,p.Script=="繁體中文"));
            Post("patch",new TranslationState(patch,p.Engine));return;
        }
        _=Task.Run(async()=>{
            try{
                await ai.Run(song,sheet,p,()=>current?.Position??0,(patch,done,total)=>OnUi(()=>{
                    if(token.IsCancellationRequested)return;
                    if(transient!=null)foreach(var (i,value) in patch){
                        if(liveTranslations.Count>=650)liveTranslations.Remove(liveTranslations.Keys.First());
                        liveTranslations[sheet.Lines[i].Text]=value;
                    }
                    Post("patch",new TranslationState(patch,p.Engine,Done:done,Total:total));
                }),token,transient);
            }catch(Exception e)when(!token.IsCancellationRequested){
                Files.Log(e);
                OnUi(()=>{if(!token.IsCancellationRequested)Post("aiError",e is HttpRequestException&&e.Message.StartsWith("翻译接口")?e.Message:"翻译未完成，点击重试");});
            }catch(Exception)when(token.IsCancellationRequested){}
        },token);
    }
    async Task Search(JsonElement d){
        CloseSearch();
        if(current is not {Song:var song})return;
        if(song.Preview)song=song with{Duration=0};
        var token=queryCancel.Token;
        int id=searchId=d.GetProperty("id").GetInt32();
        var q=d.GetProperty("q").GetString()?.Trim()??"";
        if(q.Length is 0 or >160)return;
        var filter=d.GetProperty("source").GetString();
        string[] sources=filter switch{"net"=>["网易云音乐"],"qq"=>["QQ 音乐"],"lrc"=>["LRCLIB"],_=>["网易云音乐","QQ 音乐","LRCLIB"]};
        int remaining=sources.Length,failed=0;
        async Task Collect(string service){
            try{
                var hits=await Task.Run(()=>Finder.Find(song,q,service,token),token);
                if(token.IsCancellationRequested)return;
                choices.AddRange(hits);
            }catch(Exception)when(token.IsCancellationRequested){return;}
            catch(Exception){failed++;}
            if(token.IsCancellationRequested)return;
            remaining--;
            var items=choices.Select((hit,index)=>(hit.Item,index,score:Finder.Rank(hit.Item,song,q)+Finder.CommonLength(hit.Item,choices,q),hit.Order))
                .OrderByDescending(x=>x.score).ThenBy(x=>x.Order).ThenBy(x=>x.Item.From).Select(x=>new{
                    x.index,x.Item.Name,x.Item.Artist,x.Item.Album,x.Item.From,x.Item.Duration,x.Item.Timed,x.Item.Instrumental,
                    matched=Identity.Score(x.Item,song)>=0&&Identity.ArtistRank(x.Item,song)>0&&!x.Item.Instrumental,
                    delta=song.Duration>0&&x.Item.Duration>0?(int?)Math.Round(x.Item.Duration-song.Duration):null
                }).ToArray();
            Post("results",new{id,items,remaining,failed});
        }
        await Task.WhenAll(sources.Select(Collect));
    }
    async Task SelectResult(JsonElement d,bool use){
        int index=d.GetProperty("index").GetInt32(),id=d.GetProperty("id").GetInt32();
        if(current==null||id!=searchId||index<0||index>=choices.Count)return;
        Renew(ref pickCancel);var token=pickCancel.Token;
        var hit=choices[index];
        try{
            var item=previewIndex==index&&previewSheet!=null?previewSheet:
                await Finder.Load(hit,current.Song.Preview?hit.Item.Duration:current.Song.Duration,prefs.Estimate,token);
            if(token.IsCancellationRequested)return;
            if(item.Lines.Count==0&&!item.Instrumental){
                Post("peek",new{id,index,error="没有可用的歌词行"});return;
            }
            if(use){PinSheet(item);return;}
            previewIndex=index;previewSheet=item;
            var view=LyricPolicy.View(item);
            var rows=Finder.Preview(view,hit.Item);
            Post("peek",new{id,index,rows,view.Estimated,view.Instrumental,view.SingleChinese,
                total=view.Lines.Count,zh=view.Lines.Count(row=>row.Zh!="")});
        }catch(Exception){
            if(!token.IsCancellationRequested)Post("peek",new{id,index,error="暂时无法获取歌词，请尝试搜索或导入"});
        }
    }
    void PinSheet(Sheet sheet){
        if(sheet.Lines.Count==0&&!sheet.Instrumental){Toast("没有可用的歌词行");return;}
        if(current==null)return;
        CancelSong();Files.Set("manual/"+current.Song.Key,sheet);
        Reload();Post("picked");
    }
    internal static int? ReadAnchor(JsonElement d)=>d.TryGetProperty("anchor",out var a)&&
        a.ValueKind==JsonValueKind.Number&&a.TryGetInt32(out int ms)?ms:null;
    async Task Command(JsonElement d){
        string action=d.GetProperty("action").GetString()??"";
        var token=songCancel.Token;
        switch(action){
            case "ready":
                webReady=true;Apply();surface.Replay();
                SendView("panel",new{action="",anchor=surface.Clip});break;
            case "present":
                if(web!=null){web.Visible=true;web.BringToFront();if(!Hidden)web.Focus();else UpdateVisibility();}
                break;
            case "busy":editing=true;break;
            case "rest":
                if(current?.Song.Preview==true&&d.TryGetProperty("key",out var keySong)&&keySong.GetString()==current.Song.Key)
                    surface.Clip=ReadAnchor(d);
                editing=false;if(Hidden)UpdateVisibility();break;
            case "insideWeb":OpenWeb();break;
            case "installSpeech":await DownloadPro(true);break;
            case "installModel":await DownloadPro();break;
            case "cancelModel":installer?.Cancel();break;
            case "audit":if(Qa)Audit(d);break;
            case "pair":case "forget":case "cancelPair":case "playlists":case "refreshLists":case "playPlaylist":
                await UserLists(action,d);break;
            case "heart":case "choose":await QueueAction(d,action=="heart");break;
            case "clearRecent":library.Clear();UpdateQueue();Toast("已清空最近播放");break;
            case "helperFolder":
                if(bridge!=null&&prefs.WebQueue&&Directory.Exists(WebQueue.Folder))
                    Process.Start(new ProcessStartInfo(WebQueue.Folder){UseShellExecute=true});
                else Toast("请先在播放列表设置中开启网页版队列助手");
                break;
            case "prefs":
                var newPrefs=d.GetProperty("value").Deserialize<Preferences>(Files.Json)!;
                if(newPrefs.Engine=="remote")try{Translator.RemoteEndpoint(newPrefs.Endpoint);}catch{Apply();throw;}
                if(d.TryGetProperty("key",out var key))Files.StoreSecret(key.GetString()??"",newPrefs.Endpoint);
                bool changedKey=d.TryGetProperty("key",out _)&&prefs==newPrefs;
                Save(newPrefs);if(changedKey)Translate();break;
            case "test":
                var p=prefs;
                try{
                    var sw=Stopwatch.StartNew();
                    var result=await Task.Run(()=>ai.Batch(["The moon is rising over the sea."],p,life.Token));
                    Post("tested",new{ok=true,text=$"{result[0]}  ·  {sw.Elapsed.TotalSeconds:F1} {(English?"s":"秒")}"});
                }catch(Exception e){Files.Log(e);Post("tested",new{ok=false,text=e.Message.StartsWith("翻译接口")?e.Message:"连接失败，请核对引擎、模型和地址"});}
                break;
            case "retry":Translate();break;
            case "retranslate":if(lyrics!=null&&LyricPolicy.Block(lyrics,prefs)){Toast(lyrics.SingleChinese?"本曲只显示简体中文":"平台已有译文，已跳过 AI 补译");break;}if(current!=null){Renew(ref translationCancel);liveTranslations.Clear();Translator.Forget(current.Song,prefs);Translate();}break;
            case "clear":ResetPreview();Files.ClearCache();Toast("已清除自动匹配和译文缓存，保留手动歌词");break;
            case "play":case "next":case "prev":case "seek":
                double seconds=d.TryGetProperty("time",out var t)?t.GetDouble():0;
                if(current==null||!await SendPlayer(action,seconds))Toast("当前播放器未接受这项操作");break;
            case "offset":
                if(current==null)break;
                var shift=Math.Clamp(d.GetProperty("ms").GetInt32(),-60000,60000);
                Files.Set("offset/"+current.Song.Key,shift);Post("shift",shift);break;
            case "search":await Search(d);break;
            case "closeSearch":CloseSearch();break;
            case "peek":case "pick":await SelectResult(d,action=="pick");break;
            case "file":
                if(current==null)break;
                using(var dialog=new OpenFileDialog{Title=English?"Import lyrics for this song":"为当前歌曲导入歌词",Filter=English?"Lyrics|*.lrc;*.txt|All files|*.*":"歌词文件|*.lrc;*.txt|所有文件|*.*"}){
                    if(dialog.ShowDialog(this)==DialogResult.OK&&!token.IsCancellationRequested)PinSheet(Lrc.Parse(Lrc.ReadLocal(dialog.FileName),current.Song.Duration,"本地导入",prefs.Estimate));
                }break;
            case "paste":
                if(current!=null)PinSheet(Lrc.Parse(d.GetProperty("text").GetString(),current.Song.Duration,"手动输入",prefs.Estimate));break;
            case "reload":Reload(true);break;
            case "listen":Reload(speech:true);break;
            case "stopListen":
                CancelSong();Post("none",new{message="本机听写已停止",listen=true});break;
            case "refresh":media.Refresh();missing=0;frameNo=0;break;
            default:Window(action,d);break;
        }
    }
}
