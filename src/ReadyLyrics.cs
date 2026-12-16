using System.Text.Json;
namespace Tinglan;

// The stored Sheet never contains generated replacements. A ready view is valid only
// for the exact rows and settings from which it was built.
public record ReadyLyrics(Sheet Item,Dictionary<int,string> Patch,int Ready,bool NeedAi,string Engine)
{
    public static ReadyLyrics? From(Song song,Preferences p,Sheet? basis){
        if(basis==null||basis.Instrumental||basis.Lines.Count==0)return null;
        basis=LyricPolicy.View(basis);
        p=LyricPolicy.For(basis,p);
        var patch=new Dictionary<int,string>();Dictionary<string,string>? cache=null;
        bool converted=false,traditional=p.Script=="繁體中文";
        int provided=0;
        var lang=Translator.Language(basis,p);
        for(int i=0;i<basis.Lines.Count;i++){
            var row=basis.Lines[i];
            if(row.Zh.Length>0){provided++;patch[i]=Meta.Han(row.Zh,traditional);continue;}
            if(p.Engine=="off")continue;
            if(Translator.Skip(row.Text,lang)){
                var han=Meta.Han(row.Text,traditional);
                if(han!=row.Text)patch[i]=han;
                continue;
            }
            if(Translator.Vocal(row.Text) is {} vocal){converted=true;patch[i]=vocal;continue;}
            cache??=Translator.Memory(song,p);
            if(!cache.TryGetValue(row.Text,out var text)||!Translator.IsTranslation(row.Text,text))return null;
            converted=true;patch[i]=text;
        }
        return new(basis,patch,provided,converted,p.Engine);
    }
    public static ReadyLyrics? Replay(Song song,Preferences p){
        var manual=Files.Get<Sheet>("manual/"+song.Key);
        if(manual!=null)return From(song,p,manual);
        if(!p.KeepCache)return null;
        if(p.Lookup&&p.TranslationOrder!="ai"){
            var primary=ChineseLyrics.Last(song,p)??ChineseLyrics.Cached(song,p.TranslationOrder=="qq",p);
            if(primary!=null&&From(song,p,primary) is {} result)return result;
        }
        var k="cache/"+song.Key;
        return DateTime.UtcNow-File.GetLastWriteTimeUtc(Files.PathFor(k))<TimeSpan.FromDays(45)?From(song,p,Files.Get<Sheet>(k)):null;
    }
}

sealed partial class Shell
{
    CancellationTokenSource prepCancel=new();
    string prepareKey="";
    record Preview(Track Track,Preferences Settings,ReadyLyrics Render);
    Preview? prepared;
    static bool Reusable(Preferences a,Preferences b)=>a.Engine==b.Engine&&a.Lookup==b.Lookup&&a.Second==b.Second&&
        a.SkipAiWithPlatform==b.SkipAiWithPlatform&&a.KeepCache==b.KeepCache&&a.Estimate==b.Estimate&&a.SmartSkip==b.SmartSkip&&a.TranslationOrder==b.TranslationOrder&&
        a.Script==b.Script&&a.Style==b.Style&&a.Quality==b.Quality&&a.Model==b.Model&&a.Endpoint==b.Endpoint;
    void Display(ReadyLyrics candidate,bool manual,bool checking=false){
        lyrics=candidate.Item;
        Post("sheet",new{candidate.Item,live=false,manual});
        Post("clearTranslation",new TranslationState(candidate.Patch,candidate.Engine,candidate.Item.Credit,candidate.Ready,candidate.NeedAi));
        if(checking)Post("platformCheck");
    }
    void ResetPreview(){
        Renew(ref prepCancel);prepareKey="";prepared=null;
    }
    void Preload(){
        var p=prefs;
        if(!p.PrepareNext||!p.Lookup||!p.KeepCache||current?.Playing!=true||visibleQueue is not {Index:>=0} list||list.Index+1>=list.Items.Count||
            list.Repeat==2||list.Shuffle){
            if(!p.PrepareNext||!p.Lookup||!p.KeepCache||visibleQueue is {Shuffle:true} or {Repeat:2})prepared=null;
            if(prepareKey!=""){Renew(ref prepCancel);prepareKey="";}
            return;
        }
        var next=list.Items[list.Index+1];
        string key=next.Id+"|"+next.Seconds;
        if(prepareKey==key)return;
        Renew(ref prepCancel);prepareKey=key;var ct=prepCancel.Token;
        if(prepared is {} cached&&Track.Same(next,cached.Track)&&Reusable(p,cached.Settings))return;
        _=Task.Run(async()=>{
            try{
                await Task.Delay(3200,ct);
                var song=Song.Make(next.Raw!=""?next.Raw:next.Title,next.OriginalAuthor!=""?next.OriginalAuthor:next.Artist,next.Seconds,"","");
                if(song.Title==""||song.Duration<15||File.Exists(Files.PathFor("manual/"+song.Key)))return;
                var sheet=p.TranslationOrder=="ai"?null:ChineseLyrics.Last(song,p)??ChineseLyrics.Cached(song,p.TranslationOrder=="qq",p);
                if(sheet==null||ChineseLyrics.Needs(sheet,p)){
                    var basis=Files.Get<Sheet>("cache/"+song.Key);
                    if(basis==null||DateTime.UtcNow-File.GetLastWriteTimeUtc(Files.PathFor("cache/"+song.Key))>TimeSpan.FromDays(45)){
                        try{basis=await Lyrics.Find(song,p,ct);}catch(Exception)when(!ct.IsCancellationRequested){basis=null;}
                        ct.ThrowIfCancellationRequested();
                        if(basis!=null)Files.Set("cache/"+song.Key,basis);
                    }
                    sheet=await ChineseLyrics.Match(song,p,basis,false,ct);
                }
                if(sheet==null||sheet.Instrumental||sheet.Lines.Count==0)return;
                var candidate=ReadyLyrics.From(song,p,sheet);
                if(candidate==null&&p.Engine=="local"){
                    await Task.Delay(1600,ct);
                    if(lookingUp||live)return;
                    await ai.Run(song,sheet,p,()=>0,(_,_,_)=>{},ct);
                    ct.ThrowIfCancellationRequested();
                    candidate=ReadyLyrics.From(song,p,sheet);
                }
                if(candidate!=null)OnUi(()=>{
                    if(!ct.IsCancellationRequested&&prefs.PrepareNext&&Reusable(p,prefs)){
                        prepared=new(next,p,candidate);Post("previewReady",next.Id);
                    }
                });
            }catch(OperationCanceledException){}
            catch(Exception e){Files.Log(e);}
        },ct);
    }
}
