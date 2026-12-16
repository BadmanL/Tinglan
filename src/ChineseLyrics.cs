using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tinglan;

// Each service supplies its own original and translation. Pair those clocks first,
// then use the original text to transfer translations to a different edition.
public static class ChineseLyrics
{
    const string Net="网易云音乐", QQ="QQ 音乐";
    static readonly HttpClient Client=new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All,UseCookies=false}){
        Timeout=TimeSpan.FromSeconds(5),MaxResponseContentBufferSize=4_000_000};
    static readonly Regex Metadata=new(@"^(作[词詞曲]|[编編]曲|製作人|制作人|演唱|混音|作曲者|作词者|[译譯]者|歌曲|歌手|词|曲|歌词翻译|作詞家|lyrics? by|compos(?:er|ed by)|written by|arrang(?:er|ed by)|翻译|翻譯|[罗羅]马音|[专專][辑輯])\s*[:：]",RegexOptions.IgnoreCase);
    static string Norm(string text)=>Meta.Norm(text);
    static bool IsZh(string s)=>Regex.IsMatch(s,@"[\u3400-\u9FFF]")&&!Regex.IsMatch(s,@"[ぁ-ヿ가-힣]");
    static bool Valid(Line l)=>l.Time>=0&&IsZh(l.Text)&&!Metadata.IsMatch(l.Text)&&
        !Regex.IsMatch(l.Text,@"(纯音乐|纯音樂|暂[无無]翻译|[暂暫]無翻譯|翻译贡献者|[暂暫][无無]歌[词詞]|[请請]欣[赏賞])");
    static string NormalizeArtist(string value){
        string s=Regex.Split(Meta.Han(value),@"(?i), |、| & | feat\.? | ft\.? | x |（合作音乐人| \(")[0];
        return Regex.Replace(s,@"^([\u3400-\u9fff]{2,})\s+[a-zA-Z].*","$1").Trim();
    }
    public static bool Needs(Sheet? sheet,Preferences prefs){
        if(!prefs.Lookup||prefs.TranslationOrder=="ai"||sheet?.Instrumental==true)return false;
        if(sheet==null)return true;
        return sheet.Lines.Any(l=>l.Zh.Length==0&&!Metadata.IsMatch(l.Text)&&!Translator.Skip(l.Text,prefs));
    }
    public static Sheet Join(string original,string translated,Choice option,double duration){
        var input=Lrc.Parse(original,duration,option.From);
        var target=Lrc.Parse(translated,duration,option.From);
        var good=target.Lines.Where(Valid).ToList();
        var rows=new List<Line>();
        double lastTranslation=good.LastOrDefault()?.Time??double.PositiveInfinity;
        int used=0;
        foreach(var l in input.Lines){
            if(Metadata.IsMatch(l.Text)||l.Time>lastTranslation&&Regex.IsMatch(l.Text,@"^[^:：]{1,34}\s*[:：]\s*.+$")||l.Time<4&&
                (Norm(l.Text)==Norm(option.Name)||Norm(l.Text)==Norm(option.Name+option.Artist)||
                 l.Text.Contains(" (")&&l.Text.Contains(" - ")||l.Text.Contains("QQ音乐")))continue;
            string zh=l.Zh;
            if(!input.Estimated&&!target.Estimated&&zh==""&&good.Count>0){
                int near=good.FindIndex(t=>t.Time>=l.Time-.36);
                if(near>=0){
                    while(near+1<good.Count&&Math.Abs(good[near+1].Time-l.Time)<Math.Abs(good[near].Time-l.Time))near++;
                    if(Math.Abs(good[near].Time-l.Time)<.36){zh=good[near].Text;good.RemoveAt(near);}
                }
            }
            if(zh==l.Text||!IsZh(zh))zh="";
            if(zh!="")used++;
            rows.Add(l with{Zh=zh,Provider=zh==""?"":option.From});
        }
        return input with{Lines=rows,Credit=used>0?option.From:"",Info=option.Name+" · "+option.Artist};
    }
    public static Sheet Transfer(Sheet original,Sheet provider){
        var byText=provider.Lines.Where(l=>l.Zh.Length>0&&IsZh(l.Zh)).GroupBy(l=>Norm(l.Text)).Where(g=>g.Key.Length>0).ToDictionary(g=>g.Key,g=>g.ToList());
        if(byText.Count==0)return original;
        int found=0;
        var result=original.Lines.Select(row=>{
            if(row.Zh.Length!=0||!byText.TryGetValue(Norm(row.Text),out var candidates))return row;
            var match=candidates.MinBy(t=>Math.Abs(t.Time-row.Time))!;
            found++;return row with{Zh=match.Zh,Provider=match.Provider!=""?match.Provider:provider.Credit};
        }).ToList();
        var credits=new[]{original.Credit,provider.Credit}.Where(s=>s!="").Distinct();
        return found==0?original:original with{Lines=result,Credit=string.Join(" + ",credits)};
    }
    static string Str(JsonElement obj,string key)=>obj.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static string Decode(JsonElement obj,string key){
        var s=Str(obj,key);if(s=="")return "";
        try{return WebUtility.HtmlDecode(Encoding.UTF8.GetString(Convert.FromBase64String(s))).TrimStart('\uFEFF');}
        catch(FormatException){return WebUtility.HtmlDecode(s);}
    }
    static async Task<JsonDocument> QGet(string url,CancellationToken ct){
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.Referrer=new Uri("https://y.qq.com/");
        request.Headers.UserAgent.ParseAdd("Tinglan/1.3 (Windows; personal lyrics viewer)");
        using var res=await Client.SendAsync(request,ct);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsByteArrayAsync(ct));
    }
    static async Task<List<(Choice c,string mid)>> Suggestions(string q,CancellationToken ct){
        using var doc=await QGet("https://c.y.qq.com/splcloud/fcgi-bin/smartbox_new.fcg?format=json&key="+Uri.EscapeDataString(q),ct);
        var all=new List<(Choice,string)>();
        if(!doc.RootElement.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Object||
            !data.TryGetProperty("song",out var songs)||songs.ValueKind!=JsonValueKind.Object||
            !songs.TryGetProperty("itemlist",out var items)||items.ValueKind!=JsonValueKind.Array)return all;
        foreach(var item in items.EnumerateArray()){
            string mid=Str(item,"mid");
            if(!long.TryParse(Str(item,"id"),out var id)||id<=0||!Regex.IsMatch(mid,@"^[a-zA-Z0-9]{5,32}$"))continue;
            all.Add((new Choice(WebUtility.HtmlDecode(Str(item,"name")),WebUtility.HtmlDecode(Str(item,"singer")),"",0,
                QQ,true,false,null,id),mid));
        }
        return all;
    }
    static async Task<List<(Choice c,string mid)>> Candidates(string q,string service,CancellationToken ct,bool suggest=false){
        if(service==Net)return (await Lyrics.Search(q,true,ct)).Select(c=>(c,"")).ToList();
        if(suggest)return await Suggestions(q,ct);
        using var doc=await QGet("https://c.y.qq.com/soso/fcgi-bin/client_search_cp?format=json&p=1&n=8&w="+Uri.EscapeDataString(q),ct);
        var all=new List<(Choice,string)>();
        foreach(var item in doc.RootElement.GetProperty("data").GetProperty("song").GetProperty("list").EnumerateArray()){
            var artists=string.Join(", ",item.GetProperty("singer").EnumerateArray().Select(s=>Str(s,"name")));
            var c=new Choice(WebUtility.HtmlDecode(Str(item,"songname")),artists,Str(item,"albumname"),item.GetProperty("interval").GetDouble(),
                  QQ,true,false,null,item.GetProperty("songid").GetInt64());
            all.Add((c,Str(item,"songmid")));
        }
        return all;
    }
    public static async Task<Sheet> Load(Choice option,string mid,double duration,CancellationToken ct){
        if(option.From==Net){
            using var doc=await Lyrics.Get($"song/lyric?id={option.NetId}&lv=-1&kv=-1&tv=-1",true,ct);
            var r=doc.RootElement;
            string GetPart(string key)=>r.TryGetProperty(key,out var l)&&l.ValueKind==JsonValueKind.Object?Str(l,"lyric"):"";
            return Join(GetPart("lrc"),GetPart("tlyric"),option,duration);
        }
        var body=new Dictionary<string,object>{
            ["comm"]=new{ct=24,cv=0},
            ["req"]=new{module="music.musichallSong.PlayLyricInfo",method="GetPlayLyricInfo",
                param=new{songID=option.NetId,songMID=mid,trans=1,qrc=0,roma=0,crypt=0}}};
        // QQ suggestions don't include duration. Verify the track in the same round trip as the lyrics.
        if(option.Duration==0)body["info"]=new{module="music.pf_song_detail_svr",method="get_song_detail_yqq",param=new{song_mid=mid}};
        using var result=await QGet("https://u.y.qq.com/cgi-bin/musicu.fcg?format=json&data="+Uri.EscapeDataString(JsonSerializer.Serialize(body)),ct);
        if(option.Duration==0){
            var detail=result.RootElement.GetProperty("info").GetProperty("data").GetProperty("track_info");
            var length=detail.GetProperty("interval").GetDouble();
            if(Str(detail,"mid")!=mid||detail.GetProperty("id").GetInt64()!=option.NetId||length<=0||
               duration>0&&Math.Abs(length-duration)>Math.Max(5,duration*.03))return new([],QQ);
        }
        var data=result.RootElement.GetProperty("req").GetProperty("data");
        return Join(Decode(data,"lyric"),Decode(data,"trans"),option,duration);
    }
    public static bool Accept(Choice candidate,Song s){
        if(Lyrics.Score(candidate,s)<0||!Meta.Same(candidate.Artist,NormalizeArtist(s.Artist)))return false;
        var name=Norm(Meta.Clean(candidate.Name));var wanted=Norm(s.Title);
        if(name!=wanted)return false;
        if(s.Duration>0&&candidate.Duration>0&&Math.Abs(s.Duration-candidate.Duration)>Math.Max(5,s.Duration*.03))return false;
        return true;
    }
    public static string Key(Song song,bool qq)=>"platform/"+Files.Hash($"{(qq?QQ:Net)}|{song.Key}|{Math.Round(song.Duration)}|2");
    public static Sheet? Cached(Song song,bool qq,Preferences p){
        string key=Key(song,qq);
        return p.KeepCache&&DateTime.UtcNow-File.GetLastWriteTimeUtc(Files.PathFor(key))<TimeSpan.FromDays(30)&&
             Files.Get<Sheet>(key) is {Lines.Count:>0} saved?saved:null;
    }
    public static bool ConfirmWords(Sheet basis,Sheet other){
        static HashSet<string> LinesOf(Sheet s)=>s.Lines.Select(l=>Norm(l.Text)).Where(x=>x.Length>=5).ToHashSet();
        var a=LinesOf(basis);var b=LinesOf(other);
        if(Math.Min(a.Count,b.Count)<5)return false;
        int matches=a.Count(b.Contains);
        return matches>=5&&matches>=Math.Max(a.Count,b.Count)*.50;
    }
    static bool Near(Choice choice,Song song)=>song.Duration>0&&choice.Duration>0&&
        Math.Abs(song.Duration-choice.Duration)<3&&Norm(Meta.Clean(choice.Name))==Norm(song.Title);
    public static Task<Sheet?> Fetch(Song s,bool qq,Preferences p,CancellationToken token)=>Fetch(s,qq,p,token,null);
    public static async Task<Sheet?> Fetch(Song s,bool qq,Preferences p,CancellationToken token,Task<Sheet?>? basis){
        string service=qq?QQ:Net;
        if(Cached(s,qq,p) is Sheet saved)return saved;
        var title=Meta.Han(s.Title);var artist=NormalizeArtist(s.Artist);
        var seen=new HashSet<long>();Sheet? best=null,original=null;
        var full=(title+" "+artist).Trim();
        var terms=new[]{full,title}.Distinct().Select(q=>(q,suggest:qq)).ToList();
        if(qq)terms.Add((full,false));
        foreach(var (query,suggest) in terms){
            token.ThrowIfCancellationRequested();
            List<(Choice c,string mid)> matches;
            try{matches=await Candidates(query,service,token,suggest);}
            catch(Exception e)when(!token.IsCancellationRequested&&e is HttpRequestException or JsonException or KeyNotFoundException or TaskCanceledException){
                if(e is HttpRequestException{StatusCode:HttpStatusCode.TooManyRequests})break;
                Files.Log(e);continue;
            }
            foreach(var (candidate,mid) in matches.Where(x=>Accept(x.c,s)||basis!=null&&Near(x.c,s))
                .OrderByDescending(x=>Accept(x.c,s)).ThenByDescending(x=>Norm(NormalizeArtist(x.c.Artist))==Norm(artist))
                .ThenByDescending(x=>Lyrics.Score(x.c,s)).Take(2)){
                if(!seen.Add(candidate.NetId))continue;
                Sheet sheet;
                try{sheet=await Load(candidate,mid,s.Duration,token);}
                catch(Exception e)when(!token.IsCancellationRequested&&e is HttpRequestException or JsonException or KeyNotFoundException or TaskCanceledException){
                    if(e is HttpRequestException{StatusCode:HttpStatusCode.TooManyRequests})throw;
                    Files.Log(e);continue;
                }
                if(sheet.Estimated||sheet.Lines.Count==0)continue;
                if(!Accept(candidate,s)){
                    if(basis==null||await basis.WaitAsync(token) is not Sheet reference||!ConfirmWords(reference,sheet))continue;
                }
                if(sheet.Credit==""){
                    if(sheet.Lines.Count>=2&&sheet.Lines.Any(l=>!Metadata.IsMatch(l.Text)))original??=sheet;
                    continue;
                }
                if(best==null||sheet.Lines.Count(l=>l.Zh.Length>0)>best.Lines.Count(l=>l.Zh.Length>0))best=sheet;
                if(sheet.Lines.Count(l=>l.Zh.Length>0)>=sheet.Lines.Count*.75)break;
            }
            if(best!=null||seen.Count>=2)break;
        }
        token.ThrowIfCancellationRequested();
        if(best!=null&&p.KeepCache)Files.Set(Key(s,qq),best);
        return best??original;
    }
    public static async Task<Sheet?> First(Song song,Preferences p,CancellationToken ct,Task<Sheet?>? basis=null){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(5.5));
        try{return await Fetch(song,p.TranslationOrder=="qq",p,limit.Token,basis);}
        catch(OperationCanceledException)when(!ct.IsCancellationRequested){return null;}
        catch(Exception ex)when(!ct.IsCancellationRequested){Files.Log(ex);return null;}
    }
    public static async Task<Sheet?> Match(Song s,Preferences p,Sheet? basis,bool pinned,CancellationToken token,
        Func<Song,bool,Preferences,CancellationToken,Task<Sheet?>>? fetch=null){
        if(!Needs(basis,p))return basis;
        var result=basis;Sheet? fallback=null;bool adopted=false;
        fetch??=((song,qq,pref,ct)=>Fetch(song,qq,pref,ct,Task.FromResult(basis)));
        foreach(var qq in p.TranslationOrder=="qq"?new[]{true,false}:new[]{false,true}){
            token.ThrowIfCancellationRequested();
            if(!pinned&&result?.Credit==(qq?QQ:Net)&&result.Lines.Any(l=>l.Zh!="")){adopted=true;continue;}
            using var time=CancellationTokenSource.CreateLinkedTokenSource(token);
            time.CancelAfter(TimeSpan.FromSeconds(5.5));
            try{
                var candidate=await fetch(s,qq,p,time.Token);
                token.ThrowIfCancellationRequested();
                if(candidate==null)continue;
                if(candidate.Credit==""){
                    if(qq||p.Second)fallback??=candidate;
                    continue;
                }
                bool preferred=candidate.Lines.Count(x=>x.Zh.Length!=0)>=candidate.Lines.Count*.55;
                if(result==null||(!pinned&&!adopted&&preferred&&result.Lines.All(l=>l.Zh=="")&&
                    (result.Estimated||candidate.Lines.Count>=result.Lines.Count*.64))){
                    result=candidate;adopted=true;
                }else result=Transfer(result,candidate);
                if(!Needs(result,p))break;
            }catch(Exception e)when(!token.IsCancellationRequested){
                if(e is not OperationCanceledException)Files.Log(e);
            }
        }
        token.ThrowIfCancellationRequested();
        return result??fallback;
    }
}
