using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Globalization;

namespace Tinglan;

public record Preferences
{
    public string UiLanguage {get;init;}="system";
    public bool MiniPreview {get;init;}=true;
    public string MiniPreviewLayout {get;init;}="follow";
    public string Source {get;init;}="auto";
    public string Theme {get;init;}="album";
    public string Accent {get;init;}="#ff8178";
    public string Layout {get;init;}="both";
    public string Align {get;init;}="left";
    public int Font {get;init;}=30;
    public int SubFont {get;init;}=18;
    public int Gap {get;init;}=26;
    public int Offset {get;init;}
    public int ReturnAfter {get;init;}=5;
    public bool Motion {get;init;}=true;
    public bool Follow {get;init;}=true;
    public bool Pin {get;init;}
    public bool Tray {get;init;}
    public bool Startup {get;init;}
    public bool KeepCache {get;init;}=true;
    public bool Lookup {get;init;}=true;
    public bool Second {get;init;}=true;
    public string TranslationOrder {get;init;}="netease";
    public bool History {get;init;}=true;
    public bool QueueArt {get;init;}=true;
    public bool QueuePreview {get;init;}=true;
    public bool WebQueue {get;init;}
    public bool Quality {get;init;}
    public bool PrepareNext {get;init;}=true;
    public bool AlbumArt {get;init;}=true;
    public bool BrowserListen {get;init;}
    public bool Estimate {get;init;}=true;
    public bool SpeechQuality {get;init;}
    public bool Listen {get;init;}=true;
    public string SpeechLanguage {get;init;}="auto";
    public string Engine {get;init;}="local";
    public string Endpoint {get;init;}="https://api.openai.com/v1";
    public string Model {get;init;}="gpt-4.1-mini";
    public string Script {get;init;}="简体中文";
    public string Style {get;init;}="自然";
    public bool Cpu {get;init;}
    public bool SkipAiWithPlatform {get;init;}=true;
    public bool SmartSkip {get;init;}=true;
    public int MiniOpacity {get;init;}=96;
}
public record Line(double Time, string Text, string Zh="",string Provider="");
public record Sheet(List<Line> Lines, string From, bool Estimated=false, bool Instrumental=false, string Info="", string Credit="",bool SingleChinese=false);
public record Song(string Title,string Artist,string Raw,string Channel,double Duration,string App,string Id)
{
    public string Key=>Files.Hash(Raw.Trim()+"|"+Channel.Trim());
    public bool Desktop=>Media.Desktop(Id);
    public bool Spotify=>Media.Spotify(Id)||App.StartsWith("Spotify Web · ",StringComparison.Ordinal);
    public bool Preview=>Spotify&&Duration is >0 and <=31&&Channel==""&&Raw.EndsWith("| Spotify",StringComparison.OrdinalIgnoreCase);
    public static bool WebTitle(string text)=>Regex.IsMatch(text,@"(?i)\s+\|\s+spotify\s*$");
    public static Song Make(string raw,string artist,double length,string app,string id)
    {
        var title=Meta.Clean(raw);
        string name=Regex.Replace(artist,@"\s*(- Topic|VEVO| - 主題| - 主题)\s*$","", RegexOptions.IgnoreCase).Trim();
        if(Media.Browser(id)!=""&&WebTitle(raw)){
            app="Spotify Web · "+Media.Browser(id);
            title=Regex.Replace(title,@"(?i)\s+\|\s+spotify\s*$","").Trim();
            var credits=Regex.Match(title,@"^(.+)\s+[-–—]\s+(.+)$");
            if(credits.Success&&(name==""||Meta.Norm(name)==Meta.Norm(credits.Groups[2].Value))){
                title=credits.Groups[1].Value.Trim();name=credits.Groups[2].Value.Trim();
            }
        }
        if(Media.Spotify(id)||app.StartsWith("Spotify Web · ",StringComparison.Ordinal)){
            title=Regex.Replace(title,@"(?i)\s+[-–—]\s+(?:\d{4}\s+)?remaster(?:ed)?(?:\s+\d{4})?$","").Trim();
            return new Song(title.Length==0?raw:title,name,raw,artist,length,app,id);
        }
        var pair=Regex.Match(title,@"^(.{1,68}?)\s+[-–—]\s+(.+)$");
        var book=Regex.Match(title,@"^(.*?)《(.+?)》");
        if(book.Success) { name=book.Groups[1].Value.Trim() is {Length:>0} singer?singer:name; title=book.Groups[2].Value; }
        else if(pair.Success) {
            var a=pair.Groups[1].Value.Trim(); var b=pair.Groups[2].Value.Trim();
            if(Meta.Same(name,b)) {title=a;name=b;}
            else if(!Regex.IsMatch(b,@"^(remaster|live|acoustic|radio edit|single version|concert|bonus|mono|instrumental)",RegexOptions.IgnoreCase)) { title=b;name=a; }
        }
        return new Song(title.Length==0?raw:title,name,raw,artist,length,app,id);
    }
}
public static class Meta
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern int LCMapStringEx(string name,uint flags,string src,int count,StringBuilder dst,int cap,IntPtr ver, IntPtr reserved, IntPtr handle);
    public static string Han(string s,bool traditional=false){
        if(s.Length==0||!s.Any(c=>c>=0x3400))return s;
        var dst=new StringBuilder(s.Length*2+10);
        return LCMapStringEx("zh-CN",traditional?0x4000000u:0x2000000u,s,-1,dst,dst.Capacity,0,0,0)>0?dst.ToString():s;
    }
    public static string Clean(string input){
        // Parenthesized soundtrack information describes the film, not the song.
        var s=Regex.Replace(input,@"(?<=\S)\s*[（(]\s*(?:电[视視]剧|電視劇|[电電]影|[动動][画畫])?\s*《[^》]{1,100}》\s*(?:插曲|主[题題]曲|片[头頭尾]曲|推广曲|推廣曲|原[声聲][带帶]|OST)\s*[）)]"," ",RegexOptions.IgnoreCase);
        s=Regex.Replace(s,@"[\[\(【（][^\]\)】）]{0,80}(?:official|lyrics?|video|audio|字幕|歌[词詞]|翻[译譯]|mv\b|高清|4k|visuali[sz]er|feat\.?|ft\.|合作音[乐樂]人|中字|[動动][態态]|hq\b|remastered)[^\]\)】）]{0,80}[\]\)】）]", " ",RegexOptions.IgnoreCase);
        s=Regex.Replace(s,@"\s*(?:\||｜)\s*(?:official|live|lyrics?|[動动][態态]|MV|官方|[中英日韓韩]文).*|\s+(?:official (?:music )?(?:video|audio)|lyrics?|MV|HD|4K)\s*$","",RegexOptions.IgnoreCase);
        return Regex.Replace(s,@"\s{2,}"," ").Trim(' ','「','」','『','』','“','”','"');
    }
    public static string Norm(string s)=>Regex.Replace(Han(s.Normalize(NormalizationForm.FormKC)).ToLowerInvariant(),@"[^\p{L}\d]","");
    public static bool Same(string a,string b){
        a=Norm(a); b=Norm(b);
        return a.Length>0&&b.Length>0&&(a==b||Math.Min(a.Length,b.Length)>=2&&(a.Contains(b)||b.Contains(a)));
    }
}
public static class Files
{
    public static readonly string Root=Environment.GetEnvironmentVariable("TL_DATA")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tinglan");
    public static readonly string Assets=Environment.GetEnvironmentVariable("TL_MODELS")??Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)??AppContext.BaseDirectory,"音源引擎");
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull};
    public static string Hash(string str)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(str)))[..32];
    public static string PathFor(string name)=>Path.Combine(Root,name+".json");
    public static T? Get<T>(string name){
        try{ return JsonSerializer.Deserialize<T>(File.ReadAllText(PathFor(name)),Json); }catch{return default;}
    }
    static readonly object Gate=new();
    public static void Set<T>(string name,T obj){
        lock(Gate){
            var file=PathFor(name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file+".new",JsonSerializer.Serialize(obj,Json));
            File.Move(file+".new",file,true);
        }
    }
    public static void Drop(string name){
        lock(Gate){var path=PathFor(name);if(File.Exists(path))File.Delete(path);}
    }
    public static void ClearCache(){
        lock(Gate)foreach(var folder in new[]{"cache","translation","platform","artwork"}){
            var path=Path.Combine(Root,folder);
            if(Directory.Exists(path))foreach(var file in Directory.GetFiles(path,"*.json"))File.Delete(file);
        }
    }
    public static string Secret(string endpoint){
        try{
            var b=Get<byte[]>("key"); if(b==null)return "";
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(b,Encoding.UTF8.GetBytes(endpoint.TrimEnd('/')),DataProtectionScope.CurrentUser));
        }catch{return "";}
    }
    public static void StoreSecret(string value,string endpoint){
        if(string.IsNullOrWhiteSpace(value))Drop("key");
        else Set("key",ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()),Encoding.UTF8.GetBytes(endpoint.TrimEnd('/')),DataProtectionScope.CurrentUser));
    }
    public static void Log(Exception e){
        try{lock(Gate){Directory.CreateDirectory(Root);var file=Path.Combine(Root,"diagnostic.log");
            if(File.Exists(file)&&new FileInfo(file).Length>256000)File.Delete(file);
            File.AppendAllText(file,$"{DateTime.Now:s} {e.GetType().Name} {e.HResult:x} {e.StackTrace?.Split('\n').FirstOrDefault()}\n");}}catch{}
    }
}
