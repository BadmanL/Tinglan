using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tinglan;
public static class Lrc
{
    static readonly Regex Stamp=new(@"\[(\d{1,4}):(\d{1,2})(?:[\.:](\d{1,3}))?\]",RegexOptions.Compiled);
    static readonly Regex Tags=new(@"^\s*\[(?:ti|ar|al|au|by|offset|length|re|ve|id|tool|language):.*?\]\s*$",RegexOptions.IgnoreCase);
    static double Number(Group g)=>double.Parse(g.Value,CultureInfo.InvariantCulture);
    public static Sheet Parse(string? input,double length,string origin,bool estimate=true){
        var rows=new List<Line>(); var plain=new List<string>();
        input=(input??"").TrimStart('\uFEFF');
        double offset=0;
        var off=Regex.Match(input,@"(?i)\[offset:\s*([+\-]?\d+)\s*\]");
        if(off.Success&&int.TryParse(off.Groups[1].Value,out int o))offset=o/1000d;
        foreach(var raw in input.Split('\n').Take(3000)){
            var line=raw.Trim(); if(line==""||Tags.IsMatch(line))continue;
            var stamps=Stamp.Matches(line);
            var text=Regex.Replace(Stamp.Replace(line,""),@"<\d{1,4}:\d\d[.:]\d{1,3}>","").Trim();
            if(text==""||text.Length>1500)continue;
            if(stamps.Count==0){plain.Add(text);continue;}
            foreach(Match m in stamps){
                var g=m.Groups; double t=Number(g[1])*60+Number(g[2])+(g[3].Success?Number(g[3])/Math.Pow(10,g[3].Length):0)-offset;
                rows.Add(new(Math.Max(0,Math.Round(t,3)),text));
            }
        }
        if(rows.Count==0){
            var total=length>1?length:Math.Max(5,plain.Count*4.5);
            var head=Math.Min(8,total*.04); var step=(total-head-Math.Min(6,total*.03))/Math.Max(1,plain.Count);
            return new(plain.Select((s,i)=>new Line(estimate?head+i*step:-1,s)).ToList(),origin,Estimated:plain.Count>0);
        }
        var result=new List<Line>();
        foreach(var grouping in rows.GroupBy(l=>l.Time).OrderBy(g=>g.Key).Take(3000)){
            var words=grouping.Select(l=>l.Text).Distinct().ToList();
            var trans=words.Count==2?words.FirstOrDefault(x=>Regex.IsMatch(x,@"[\u3400-\u9FFF]")&&!Regex.IsMatch(x,@"[ぁ-ヿ가-힣]")):null;
            if(trans!=null&&words.Any(x=>x!=trans&&Regex.IsMatch(x,@"[A-Za-zぁ-ヿ가-힣]")))result.Add(new(grouping.Key,words.First(x=>x!=trans),trans));
            else result.Add(new(grouping.Key,string.Join(" / ",words)));
        }
        return new(result,origin);
    }
    public static string ReadLocal(string file){
        if(new FileInfo(file).Length>1500000)throw new InvalidDataException("文件超过 1.5 MB");
        try{return File.ReadAllText(file,new UTF8Encoding(false,true));}
        catch(DecoderFallbackException){Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);return File.ReadAllText(file,Encoding.GetEncoding(936));}
    }
}
public record Choice(string Name,string Artist,string Album,double Duration,string From,bool Timed,bool Instrumental,
                     [property:JsonIgnore] string? Content=null,[property:JsonIgnore] long NetId=0);
public class Lyrics
{
    static readonly HttpClient Http=new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All}){
        Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=8_000_000};
    static readonly SemaphoreSlim LibraryGate=new(1,1);
    static DateTime nextRequest;
    internal static async Task<JsonDocument> Get(string path,bool backup,CancellationToken cancel){
        if(!backup)await LibraryGate.WaitAsync(cancel);
        try{
            if(!backup){
                var wait=nextRequest-DateTime.UtcNow;
                if(wait.TotalSeconds>2)throw new HttpRequestException("请稍后再试");
                if(wait.TotalSeconds>0)await Task.Delay(wait,cancel);
            }
            using var req=new HttpRequestMessage(HttpMethod.Get,(backup?"https://music.163.com/api/":"https://lrclib.net/api/")+path);
            req.Headers.UserAgent.ParseAdd("Tinglan/1.3 (Windows; personal lyrics viewer)");
            if(backup)req.Headers.Referrer=new Uri("https://music.163.com/");
            using var res=await Http.SendAsync(req,cancel);
            if(!backup)nextRequest=DateTime.UtcNow.Add(res.StatusCode==HttpStatusCode.TooManyRequests?
                (res.Headers.RetryAfter?.Delta??TimeSpan.FromMinutes(1)):TimeSpan.FromMilliseconds(300));
            res.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await res.Content.ReadAsByteArrayAsync(cancel));
        }finally{if(!backup)LibraryGate.Release();}
    }
    static string Str(JsonElement obj,string key)=>obj.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static double Num(JsonElement obj,string key)=>obj.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number?v.GetDouble():0;
    public static async Task<List<Choice>> Search(string q,bool backup,CancellationToken cancel){
        if(q.Trim().Length<1)return [];
        var query=Uri.EscapeDataString(q.Trim());
        var list=new List<Choice>();
        if(!backup){
            using var doc=await Get("search?q="+query,false,cancel);
            foreach(var r in doc.RootElement.EnumerateArray()){
                var sync=Str(r,"syncedLyrics"); var plain=Str(r,"plainLyrics");
                var instr=r.TryGetProperty("instrumental",out var a)&&a.ValueKind==JsonValueKind.True;
                if(sync.Length==0&&plain.Length==0&&!instr)continue;
                list.Add(new(Str(r,"trackName"),Str(r,"artistName"),Str(r,"albumName"),Num(r,"duration"),
                   "LRCLIB",sync.Length>0,instr,sync.Length>0?sync:plain));
            }
        }else{
            using var doc=await Get("search/get/?type=1&limit=12&s="+query,true,cancel);
            if(doc.RootElement.TryGetProperty("result",out var res)&&res.ValueKind==JsonValueKind.Object&&res.TryGetProperty("songs",out var songs))
            foreach(var r in songs.EnumerateArray()){
                var artists=string.Join(", ",r.GetProperty("artists").EnumerateArray().Select(a=>Str(a,"name")));
                list.Add(new(Str(r,"name"),artists,Str(r.GetProperty("album"),"name"),Num(r,"duration")/1000,
                        "网易云音乐",false,false,null,(long)Num(r,"id")));
            }
        }
        return list;
    }
    public static async Task<Sheet> Load(Choice option,double duration,bool estimate,CancellationToken cancel){
        var body=option.Content; var instrumental=option.Instrumental;
        if(option.NetId>0){
            using var doc=await Get($"song/lyric?id={option.NetId}&lv=-1&kv=-1&tv=-1",true,cancel);
            var r=doc.RootElement;
            if(r.TryGetProperty("lrc",out var l)&&l.ValueKind==JsonValueKind.Object)body=Str(l,"lyric");
            instrumental=r.TryGetProperty("nolyric",out var n)&&n.ValueKind==JsonValueKind.True;
        }
        var parsed=Lrc.Parse(body,duration,option.From,estimate);
        return parsed with{Instrumental=instrumental&&parsed.Lines.Count==0,Info=option.Name+" · "+option.Artist};
    }
    public static async Task<string?> Artwork(Song song,Preferences prefs,CancellationToken ct){
        var key="artwork/"+song.Key;
        if(prefs.KeepCache&&Files.Get<string>(key) is string saved)return saved;
        var artist=Regex.Replace(Meta.Han(song.Artist),@"^([\u3400-\u9fff]{2,})\s+[a-zA-Z].*","$1");
        var found=await Search(Meta.Han(song.Title)+" "+artist,true,ct);
        var match=found.OrderByDescending(c=>Score(c,song)).FirstOrDefault(c=>Score(c,song)>=90&&Meta.Same(c.Artist,song.Artist));
        if(match==null)return null;
        using var album=await Get($"song/detail/?id={match.NetId}&ids=%5B{match.NetId}%5D",true,ct);
        var url=Str(album.RootElement.GetProperty("songs")[0].GetProperty("album"),"picUrl").Replace("http://","https://");
        if(!Regex.IsMatch(url,@"^https://p\d+\.music\.126\.net/[\w\-=/]+\.(?:jpg|jpeg|png)$",RegexOptions.IgnoreCase))return null;
        var bytes=await Http.GetByteArrayAsync(url+"?param=600y600",ct);
        if(bytes.Length<3000||bytes.Length>3000000||bytes[0]!=255&&bytes[0]!=137)return null;
        string img="data:image/"+(bytes[0]==137?"png":"jpeg")+";base64,"+Convert.ToBase64String(bytes);
        if(prefs.KeepCache&&!ct.IsCancellationRequested)Files.Set(key,img);
        return img;
    }
    public static double Score(Choice c,Song s){
        var title=Meta.Norm(Meta.Clean(c.Name)); var wanted=Meta.Norm(s.Title);
        if(wanted==""||title=="")return -1;
        bool artist=Meta.Same(c.Artist,s.Artist)||Meta.Same(c.Artist,s.Channel);
        double diff=s.Duration>0&&c.Duration>0?Math.Abs(s.Duration-c.Duration):double.PositiveInfinity;
        bool exact=title==wanted;
        if(!exact&&(!artist||!title.Contains(wanted)||diff>6))return -1;
        if(!artist&&(!exact||diff>2.6||wanted.Length<3))return -1;
        if(double.IsFinite(diff)&&diff>Math.Max(20,s.Duration*.12))return -1;
        return (exact?60:34)+(artist?32:0)+(c.Timed?14:0)+(diff<=2?25:diff<=6?12:0)-Math.Min(diff,18);
    }
    public static async Task<Sheet?> Find(Song s,Preferences p,CancellationToken token){
        var title=Meta.Han(s.Title); var artist=Meta.Han(s.Artist);
        var shortName=Regex.Match(artist,@"^[\u3400-\u9fff]{2,}(?=\s+[a-zA-Z])").Value;
        if(shortName!="")artist=shortName;
        else artist=Regex.Split(artist,@"(?i), |、| & | feat\.? | ft\.? |、| x ")[0];
        var full=(title+" "+artist).Trim();
        var terms=new List<string>{full,title};
        if(title!=s.Title)terms.Add(s.Title);
        if(s.Raw!=s.Title&&!Meta.Same(s.Channel,s.Artist)&&!s.Raw.Contains('['))terms.Add(Meta.Clean(s.Raw));
        Sheet? fallback=null;int successes=0;
        foreach(bool backup in p.Second?new[]{false,true}:new[]{false}){
            foreach(var q in terms.Distinct().Take(backup?2:3)){
                token.ThrowIfCancellationRequested();
                try{
                    var found=await Search(q,backup,token);successes++;
                    var best=found.Select(x=>(x,score:Score(x,s))).Where(t=>t.score>=0).OrderByDescending(t=>t.score).Take(backup?2:1);
                    foreach(var (candidate,_) in best){
                        var sheet=await Load(candidate,s.Duration,p.Estimate,token);
                        if(sheet.Lines.Count>0&&!sheet.Estimated)return sheet;
                        if(sheet.Lines.Count>0&&(fallback==null||fallback.Instrumental))fallback=sheet;
                        else if(sheet.Instrumental)fallback??=sheet;
                    }
                    if(fallback!=null)break;
                }catch(Exception e)when(!token.IsCancellationRequested){Files.Log(e);break;}
            }
        }
        if(successes==0)throw new HttpRequestException("歌词服务暂时无法访问");
        return fallback;
    }
}
