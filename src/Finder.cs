using System.Net;
using System.Text.RegularExpressions;

namespace Tinglan;

// Manual search may deliberately target another language, artist or recording.
// Keep alternatives visible without relaxing the automatic matcher's safeguards.
internal static class Finder
{
    internal record Hit(Choice Item,string Mid="",int Order=0){
        internal string Key=>Item.From+"|"+(Item.NetId>0?Item.NetId.ToString():Files.Hash(
            $"{Item.Name}|{Item.Artist}|{Item.Album}|{Item.Duration}|{Item.Timed}|{Item.Instrumental}")+
            (Item.Content is string body&&body.Length>0?Files.Hash(body):""));
    }
    internal static string[] Terms(Song song,string q){
        var title=Meta.Han(song.Title);
        var artist=Identity.SearchArtist(song.Artist);
        var full=(title+" "+artist).Trim();
        if(Meta.Norm(q)==Meta.Norm(song.Title+" "+song.Artist))
            return new[]{Identity.LocalQuery(song)??full,full,title,song.Title}.Where(x=>x!="").Distinct().ToArray();
        if(Meta.Norm(q)==Meta.Norm(song.Title)&&Identity.LocalTitle(song) is {} local)return [local,title];
        var simple=Meta.Han(q);
        var clean=Regex.Replace(Meta.Clean(simple),@"\s+[-—–]\s+"," ").Trim();
        return new[]{simple,clean,q}.Where(x=>x!="").Distinct().ToArray();
    }
    // Suppress title and session credits only in the short preview.
    internal static Line[] Preview(Sheet view,Choice item){
        var name=Meta.Norm(Meta.Clean(item.Name));
        var artist=Meta.Norm(item.Artist);
        var rows=view.Lines.Where(l=>!ChineseLyrics.IsCredit(l.Text)&&
            !Regex.IsMatch(l.Text,@"^(?:贝斯|貝斯|弦乐编写|弦樂編寫|弦乐编曲|弦樂編曲|键盘|鍵盤|人声编辑|人聲編輯|鼓手|乐团|樂團|配唱制作人|音乐总监|录音室|混音室|出品方)\s*[:：]")&&
            !(l.Time<=1&&name.Length>0&&artist.Length>0&&Meta.Norm(l.Text).StartsWith(name,StringComparison.Ordinal)&&
                Meta.Norm(l.Text).EndsWith(artist,StringComparison.Ordinal))).Take(3).ToArray();
        return rows.Length>0?rows:view.Lines.Take(3).ToArray();
    }
    internal static bool Relevant(Choice c,Song s,string query){
        string q=Meta.Norm(query),title=Meta.Norm(c.Name),artist=Meta.Norm(c.Artist);
        if(q==Meta.Norm(s.Title+s.Artist)||q==Meta.Norm(s.Title)){
            if(Identity.TitleRank(c,s)>0||Meta.Same(c.Name,s.Title))return true;
            if(Identity.ArtistRank(c,s)>0&&(c.Duration==0||s.Duration==0||Math.Abs(s.Duration-c.Duration)<12))return true;
            return false;
        }
        var hay=title+artist+Meta.Norm(c.Album);
        if(hay.Contains(q)||c.Aliases?.Any(v=>Meta.Norm(v).Contains(q))==true)return true;
        var parts=Regex.Split(query.Trim(),@"\s+").Select(Meta.Norm).Where(p=>p!="").ToArray();
        return parts.Length>0&&parts.Count(p=>hay.Contains(p))>parts.Length/2;
    }
    internal static double Rank(Choice c,Song s,string query){
        string q=Meta.Norm(query),title=Meta.Norm(c.Name),artist=Meta.Norm(c.Artist);
        bool auto=q==Meta.Norm(s.Title+s.Artist)||q==Meta.Norm(s.Title);
        double score=0;
        if(!auto){
            if(q==title||q==title+artist||q==artist+title)score=200;
            else if(q==artist||c.Aliases?.Any(v=>Meta.Norm(v)==q)==true)score=170;
            else if(title.Contains(q)||artist.Contains(q))score=145;
            else{
                var parts=Regex.Split(query.Trim(),@"\s+").Select(Meta.Norm).Where(p=>p!="").ToArray();
                var hay=title+artist+Meta.Norm(c.Album);
                score=parts.Length==0?0:120d*parts.Count(hay.Contains)/parts.Length;
            }
        }
        int name=Identity.TitleRank(c,s),singer=Identity.ArtistRank(c,s);
        double delta=c.Duration>0&&s.Duration>0?Math.Abs(c.Duration-s.Duration):double.PositiveInfinity;
        double evidence=(name>0?name:title==Meta.Norm(s.Title)?18:0)+(singer>0?24+Math.Min(singer,10):0)
           +(delta<=3?22-delta:delta<=9?8:0)+(Identity.SameVersion(c,s)?3:-12);
        return score+(auto?evidence:0)+(c.Timed&&c.From=="LRCLIB"?3:0)-(c.Instrumental?8:0);
    }
    internal static async Task<List<Hit>> Find(Song song,string query,string service,CancellationToken cancel){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        var token=limit.Token;
        var found=new Dictionary<string,Hit>();
        var terms=Terms(song,query);
        bool ok=false;
        var requests=terms.Take(2).Select(term=>(term,suggest:false)).ToList();
        if(service=="QQ 音乐"&&terms.Length>0)requests.Add((terms[Math.Min(1,terms.Length-1)],true));
        foreach(var (term,suggest) in requests){
            cancel.ThrowIfCancellationRequested();
            try{
                var batch=service=="LRCLIB"?(await Lyrics.Search(term,false,token)).Select(c=>(c,mid:"")).ToList():
                    await ChineseLyrics.Candidates(term,service,token,suggest);
                ok=true;
                foreach(var (c,mid) in batch){
                    if(c.Name.Length==0||c.Content?.Length>1_500_000||!Relevant(c,song,query))continue;
                    var h=new Hit(c,mid,found.Count);
                    found.TryAdd(h.Key,h);
                }
                if(found.Count>0&&(Meta.Norm(query)!=Meta.Norm(song.Title+song.Artist)||
                    found.Values.Any(h=>Identity.TitleRank(h.Item,song)>0&&
                        (song.Artist==""||Identity.ArtistRank(h.Item,song)>0))))break;
            }catch(Exception e)when(!cancel.IsCancellationRequested){
                if(e is HttpRequestException{StatusCode:HttpStatusCode.TooManyRequests}||token.IsCancellationRequested)break;
                if(service!="QQ 音乐")break;
            }
        }
        cancel.ThrowIfCancellationRequested();
        if(!ok)throw new HttpRequestException("检索失败，请切换来源或稍后重试");
        var pool=found.Values.ToList();
        return pool.OrderByDescending(h=>Rank(h.Item,song,query)+CommonLength(h.Item,pool,query)).Take(16).ToList();
    }
    internal static double CommonLength(Choice c,List<Hit> pool,string q){
        if(c.Duration<=0)return 0;
        return Math.Min(6,pool.Count(h=>Math.Abs(h.Item.Duration-c.Duration)<3&&string.Equals(h.Item.Name,c.Name,StringComparison.OrdinalIgnoreCase)));
    }
    internal static async Task<Sheet> Load(Hit hit,double seconds,bool estimate,CancellationToken token){
        var c=hit.Item;
        if(c.From=="LRCLIB")return await Lyrics.Load(c,seconds,estimate,token);
        var sheet=await ChineseLyrics.Load(c,hit.Mid,seconds,token);
        if(sheet.Estimated&&!estimate)sheet=sheet with{Lines=sheet.Lines.Select(l=>l with{Time=-1}).ToList()};
        return sheet;
    }
}
