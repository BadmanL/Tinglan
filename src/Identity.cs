using System.Text;
using System.Text.RegularExpressions;

namespace Tinglan;

// Evidence about a recording, kept separate from search rank. Durations alone
// cannot distinguish a vocal from its backing track or another language edition.
internal static class Identity
{
    static readonly Regex SplitArtists=new(@"(?i)\s*(?:[,，、;/；&＋]|\s(?:feat\.?|ft\.?|with|x|and)\s|(?<=[a-z\d])和(?=\p{L})|(?<=[\u3400-\u9fffぁ-ヿ])和(?=[a-z\d]))\s*");
    static readonly Regex Version=new(@"(?i)(?:伴奏|纯音乐|纯音樂|和声版|翻唱|现场|現場|串烧|片段|安可|钢琴版|变速|加速|降调|慢速|剪辑|合唱版|(?:中文|英文|日文|韩文|国语|粤语|普通话)版|(?<![a-z])(?:instrumental|karaoke|off vocal|cover|live|remix|reprise|encore|acoustic|demo|radio edit|sped up|slowed|nightcore|piano ver|(?:english|chinese|korean|japanese|eng|jpn|kor|jp|cn) ver)(?![a-z]))");
    static readonly Regex HanBlock=new(@"[\u3400-\u9fff]+");
    // Romanized credits and native artist names used by different catalogs.
    static string ArtistKey(string name)=>Meta.Norm(name) switch{
        "khalilfong"=>"方大同",
        "jaychou"=>"周杰伦",
        "fayewong"=>"王菲",
        "ronghaoli" or "lironghao"=>"李荣浩",
        "hiroyukisawano" or "sawanohiroyuki"=>"泽野弘之",
        "mikakobayashi" or "kobayashimika"=>"小林未郁",
        "mirei" or "mireitoyama" or "toyamamirei"=>"当山みれい",
        "kenshiyonezu" or "yonezukenshi"=>"米津玄师",
        var key=>key
    };
    static string[] Artists(string value){
        string main=Meta.Han(value.Normalize(NormalizationForm.FormKC));
        var names=SplitArtists.Split(main).Select(a=>Regex.Replace(a.Trim(),@"\s*\((?:合作音乐人|feat\.).*$","",RegexOptions.IgnoreCase))
            .SelectMany(a=>new[]{a,Regex.Match(a,@"^[\u3400-\u9fff]{2,}(?=\s+[a-zA-Z])").Value})
            .Select(ArtistKey).Where(x=>x!="").Distinct().ToArray();
        return names;
    }
    public static string CacheKey(Song s)=>string.Join("|",Meta.Norm(s.Title),Edition(s.Title),string.Join(",",Artists(s.Artist).Order()),Math.Round(s.Duration));
    public static string SearchArtist(string name){
        var first=SplitArtists.Split(Meta.Han(name))[0].Trim();
        return Regex.Replace(first,@"^([\u3400-\u9fff]{2,})\s+[a-zA-Z].*","$1");
    }
    public static int ArtistRank(Choice c,Song s){
        var a=Artists(s.Artist);var b=Artists(c.Artist);
        if(a.Contains("hoyomix")||b.Contains("hoyomix")){
            a=a.Select(x=>x=="robin"?"知更鸟":x).ToArray();
            b=b.Select(x=>x=="robin"?"知更鸟":x).ToArray();
        }
        int common=a.Intersect(b).Count();
        if(common==0)return 0;
        // Two different credited singers over the same producer is not an artist match.
        if(common<a.Length&&common<b.Length&&a.Length>1&&b.Length>1&&!Meta.Same(c.Artist,s.Artist))return 0;
        return common*4+(a[0]==b[0]?1:0);
    }
    static string Edition(string name)=>string.Join("|",Version.Matches(Meta.Han(name.ToLowerInvariant())).Select(m=>m.Value).Distinct().Order());
    public static bool SameVersion(Choice c,Song s)=>Edition(c.Name)==Edition(s.Title);
    static bool Dual(string full,string part){
        if(part.Length<2||part.Length>=full.Length)return false;
        string? extra=full.StartsWith(part,StringComparison.Ordinal)?full[part.Length..]:
                      full.EndsWith(part,StringComparison.Ordinal)?full[..^part.Length]:null;
        if(extra==null||extra.Length is <1 or >64)return false;
        // A complete second title in a different script. Never use a partial Latin word.
        return !HanBlock.IsMatch(part)&&part.Length>=4&&HanBlock.Match(extra).Length==extra.Length||
               HanBlock.Match(part).Length==part.Length&&Regex.IsMatch(extra,@"^[a-z]{3,}$");
    }
    // A translated title is scoped to its credited artist. Duration and
    // edition checks still apply to the candidate returned by the service.
    internal static string? LocalTitle(Song s)=>Meta.Norm(s.Title)=="noregret"&&
        ArtistKey(s.Artist)=="李荣浩"?"不遗憾":null;
    internal static string? LocalQuery(Song s)=>LocalTitle(s) is {} name?name+" "+ArtistKey(s.Artist):null;
    public static int TitleRank(Choice c,Song s){
        string title=Meta.Norm(Meta.Clean(c.Name)),wanted=Meta.Norm(s.Title);
        if(title==""||wanted==""||!SameVersion(c,s))return 0;
        if(title==wanted)return 60;
        if(title==LocalTitle(s)&&ArtistRank(c,s)>0)return 53;
        if(Dual(title,wanted)||Dual(wanted,title))return 55;
        if(c.Aliases?.Any(v=>v.Length<=160&&Meta.Norm(v)==wanted)==true)return 53;
        // Some singles list the translated name only in the bilingual album title.
        if(wanted.Length>=6&&HanBlock.Match(title).Length==title.Length&&title.Length>=2){
            string album=Meta.Norm(c.Album);
            if(album.EndsWith(title+wanted,StringComparison.Ordinal)||album.EndsWith(wanted+title,StringComparison.Ordinal))return 48;
        }
        return 0;
    }
    public static double Score(Choice c,Song s){
        int title=TitleRank(c,s);
        if(title==0)return -1;
        double delta=c.Duration>0&&s.Duration>0?Math.Abs(c.Duration-s.Duration):double.PositiveInfinity;
        int artists=ArtistRank(c,s);
        if(artists==0&&(title!=60||delta>2.6||s.Title.Length<3||s.Artist!=""&&c.Artist!=""))return -1;
        if(double.IsFinite(delta)&&delta>(title<60?Math.Max(3,s.Duration*.015):Math.Max(7,s.Duration*.04)))return -1;
        if(title<60&&c.Duration<=0&&c.From!="QQ 音乐")return -1;
        return title+(artists>0?30+artists:0)+(c.Timed?14:0)+(delta<=2?25:delta<=6?12:0)-Math.Min(delta,18);
    }
}
