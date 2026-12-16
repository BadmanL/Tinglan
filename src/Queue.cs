using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace Tinglan;

public record Track(string Title,string Artist,int Seconds,string Art="",string Video="",string Playlist="",bool Radio=false,string Raw="",int Order=-1,string OriginalAuthor="",bool Spotify=false)
{
    public string Key=>Files.Hash((Spotify?"spotify|":"")+Title.Trim().ToLowerInvariant()+"|"+Artist.Trim().ToLowerInvariant());
    public string Id=>Video.Length==11?Video:Key;
    public static bool Same(Track a,Track b)=>a.Video!=""&&b.Video!=""?a.Video==b.Video:a.Key==b.Key;
    public bool Matches(Song s){
        bool title=Raw!=""&&Raw==s.Raw||Meta.Norm(Title)==Meta.Norm(s.Raw)||Meta.Norm(Meta.Clean(Title))==Meta.Norm(s.Title);
        return title&&(s.Artist==""||Artist==""||Meta.Same(s.Artist,Artist)||Meta.Same(s.Channel,Artist))&&
               (s.Duration<=0||Seconds<=0||Math.Abs(s.Duration-Seconds)<=5);
    }
    public static string VideoCode(string s)=>Regex.IsMatch(s,@"\A[A-Za-z0-9_-]{11}\z")?s:"";
    public static string ListCode(string s)=>Regex.IsMatch(s,@"\A[A-Za-z0-9_-]{2,128}\z")?s:"";
    public string OpenUrl(bool desktop){
        if(Spotify)return "https://open.spotify.com/search/"+Uri.EscapeDataString((Title+" "+Artist).Trim());
        if(VideoCode(Video)=="")return "https://music.youtube.com/search?q="+Uri.EscapeDataString((Title+" "+Artist).Trim());
        string list=ListCode(Playlist);
        if(desktop)return "ytmd://play/"+Video+(list==""?"":"/"+list);
        return "https://music.youtube.com/watch?v="+Video+(list==""?"":"&list="+list);
    }
    public static string Thumbnail(string value){
        if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return "";
        return new[]{".googleusercontent.com",".ytimg.com",".ggpht.com"}.Any(s=>uri.Host.EndsWith(s,StringComparison.OrdinalIgnoreCase))?uri.AbsoluteUri:"";
    }
    public static Track Local(Song s)=>new(s.Title,s.Artist,(int)Math.Round(s.Duration),Spotify:s.Spotify);
}
public record Playlist(List<Track> Items,int Index,bool Shuffle=false,int Repeat=0)
{
    public Track? Active=>Index>=0&&Index<Items.Count?Items[Index]:null;
    public bool Matches(Song song)=>song.Desktop&&Media.Browser(song.Id)==""&&Active?.Matches(song)==true;
}

public static class DesktopQueue
{
    static string Str(JsonElement j,string field)=>j.ValueKind==JsonValueKind.Object&&j.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()!.Trim():"";
    static int Number(JsonElement j,string field,int def=0)=>j.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)?n:def;
    static bool Bool(JsonElement j,string field)=>j.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.True;
    static string Artwork(JsonElement j){
        if(!j.TryGetProperty("thumbnails",out var a)||a.ValueKind!=JsonValueKind.Array)return "";
        return a.EnumerateArray().Where(o=>o.ValueKind==JsonValueKind.Object).OrderBy(o=>Math.Abs(Number(o,"width")-90))
                .Select(o=>Track.Thumbnail(Str(o,"url"))).FirstOrDefault(s=>s.Length>0)??"";
    }
    static int Time(string s){
        int total=0;
        foreach(var part in s.Split(':')){
            if(!int.TryParse(part,out int number)||number is <0 or >86400||total>1440)return 0;
            total=total*60+number;
        }
        return total;
    }
    static bool Queue(JsonElement root,out JsonElement q){
        q=default;
        return root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("player",out var player)&&player.ValueKind==JsonValueKind.Object&&
               player.TryGetProperty("queue",out q)&&q.ValueKind==JsonValueKind.Object;
    }
    public static Playlist? Parse(JsonElement root){
        if(!Queue(root,out var q))return null;
        string playing=root.TryGetProperty("video",out var video)?Track.VideoCode(Str(video,"id")):"";
        string list=Track.ListCode(Str(root,"playlistId"));
        int chosen=Number(q,"selectedItemIndex",-1),flag=-1,index=-1;
        var tracks=new List<Track>();int order=-1;
        foreach(var key in new[]{"items","automixItems"}){
            if(!q.TryGetProperty(key,out var arr)||arr.ValueKind!=JsonValueKind.Array)continue;
            int n=0;
            foreach(var j in arr.EnumerateArray()){
                order++;
                bool selected=key=="items"&&n++==chosen;
                var title=Str(j,"title");
                if(title==""||tracks.Count>=5000)continue;
                var radio=key!="items";
                var name=Str(j,"author");int seconds=Time(Str(j,"duration"));
                var song=Song.Make(title,name,seconds,"","");
                bool cleaned=Meta.Clean(title)!=title||title.Contains('《')||Meta.Same(song.Artist,name);
                var item=new Track(cleaned?song.Title:title,cleaned?song.Artist:name,seconds,Artwork(j),Track.VideoCode(Str(j,"videoId")),radio?"":list,radio,title,order,name);
                if(selected)index=tracks.Count;
                if(Bool(j,"selected"))flag=tracks.Count;
                tracks.Add(item);
            }
        }
        if(flag>=0)index=flag;
        if(playing!=""&&(index<0||tracks[index].Video!=playing)){
            int found=tracks.FindIndex(t=>t.Video==playing);
            if(found>=0)index=found;
        }
        return tracks.Count>0?new(tracks,index,Bool(q,"shuffleEnabled"),Number(q,"repeatMode")):null;
    }
    static async Task Ping(Stream pipe,CancellationToken ct){
        while(true){
            await Task.Delay(15000,ct);
            await pipe.WriteAsync(new byte[]{3,0,0,0},ct);
        }
    }
    public static async Task Connect(Action<Playlist?> emit,CancellationToken ct){
        using var pipe=new NamedPipeClientStream(".","ytmdesktop-ipc",PipeDirection.InOut,PipeOptions.Asynchronous,
            System.Security.Principal.TokenImpersonationLevel.Identification);
        await pipe.ConnectAsync(1200,ct);
        await pipe.WriteAsync(new byte[]{1,0,0,0,2,0,0,0,118,49},ct);
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var beat=Ping(pipe,stop.Token);
        byte[] head=new byte[8],buffer=[];string last="";
        try{
            while(true){
                using var read=CancellationTokenSource.CreateLinkedTokenSource(ct);
                read.CancelAfter(TimeSpan.FromSeconds(34));
                await pipe.ReadExactlyAsync(head.AsMemory(0,4),read.Token);
                int op=BitConverter.ToInt32(head,0);
                if(op==4)continue;
                if(op!=2)throw new InvalidDataException("IPC event");
                await pipe.ReadExactlyAsync(head,read.Token);
                int name=BitConverter.ToInt32(head,0),size=BitConverter.ToInt32(head,4);
                if(name is <=0 or >512||size is <0 or >12000000)throw new InvalidDataException("IPC length");
                if(buffer.Length<name+size)buffer=new byte[name+size];
                await pipe.ReadExactlyAsync(buffer.AsMemory(0,name+size),read.Token);
                if(!buffer.AsSpan(0,name).SequenceEqual("state-update"u8))continue;
                using var doc=JsonDocument.Parse(buffer.AsMemory(name,size));
                var r=doc.RootElement;
                if(!Queue(r,out var q)){if(last!="")emit(null);last="";continue;}
                var identity=Convert.ToHexString(SHA256.HashData(JsonMarshal.GetRawUtf8Value(q)))+"|"+Str(r,"playlistId")+"|"+(r.TryGetProperty("video",out var v)?Str(v,"id"):"");
                if(identity==last)continue;
                last=identity;emit(Parse(r));
            }
        }finally{stop.Cancel();try{await beat;}catch(OperationCanceledException){}}
    }
    public static async Task Watch(Action<Playlist?> emit,CancellationToken ct){
        while(!ct.IsCancellationRequested){
            try{await Connect(emit,ct);}
            catch(Exception e)when(!ct.IsCancellationRequested){if(e is JsonException or InvalidDataException)Files.Log(e);}
            if(ct.IsCancellationRequested)return;
            emit(null);await Task.Delay(3200,ct);
        }
    }
}

public sealed class Collection
{
    public List<Track> Likes=Files.Get<List<Track>>("likes")??[];
    public List<Track> Recent=Files.Get<List<Track>>("recent")??[];
    public void Heard(Track t){
        if(Recent.FirstOrDefault()==t)return;
        var hit=Recent.Find(s=>Track.Same(s,t));
        if(t.Video==""&&hit is {Video.Length:>0})t=hit;
        Recent.RemoveAll(s=>Track.Same(s,t));Recent.Insert(0,t);
        if(Recent.Count>80)Recent.RemoveRange(80,Recent.Count-80);
        Files.Set("recent",Recent);
    }
    public void Clear(){Recent.Clear();Files.Drop("recent");}
    public bool Heart(Track t){
        bool add=Likes.RemoveAll(s=>Track.Same(s,t))==0;
        if(add)Likes.Insert(0,t with{Radio=false});
        Files.Set("likes",Likes);return add;
    }
}

sealed partial class Shell
{
    readonly Collection library=new();
    Playlist? desktopQueue,lastWebList;
    string lastHistory="";
    Track? nowTrack;
    Playlist? visibleQueue;
    bool queueStarted;
    void BeginQueue(){
        if(queueStarted)return;
        queueStarted=true;
        if(prefs.WebQueue)ConfigureBridge(true);
        _=Task.Run(()=>DesktopQueue.Watch(list=>OnUi(()=>{
            if(desktopQueue==null&&list==null)return;
            desktopQueue=list;UpdateQueue();
        }),life.Token));
    }
    void UpdateQueue(){
        var song=current?.Song;
        webFeed=song==null||song.Spotify?null:bridge?.Match(song);
        lastWebList=UseWeb?online?.List:null;
        var synced=UseWeb?lastWebList:song!=null&&desktopQueue?.Matches(song)==true?desktopQueue:webFeed?.List;
        nowTrack=synced?.Active??(song==null?null:Track.Local(song));
        visibleQueue=synced??(nowTrack==null?null:new([nowTrack],0));
        Preload();
        if(prefs.History&&nowTrack!=null&&current!.Playing&&nowTrack.Id!=lastHistory){
            library.Heard(nowTrack);lastHistory=nowTrack.Id;
        }
        Post("queue",new{list=visibleQueue,connected=synced!=null,browser=UseWeb?"内置网页":webFeed?.Browser,likes=library.Likes,recent=prefs.History?library.Recent:[]});
    }
    async Task QueueAction(JsonElement d,bool like){
        string tab=d.GetProperty("tab").GetString()??"";
        var list=tab switch{"likes"=>library.Likes,"recent"=>prefs.History?library.Recent:null,"queue"=>visibleQueue?.Items,_=>null};
        int i=d.GetProperty("index").GetInt32();
        if(list==null||i<0||i>=list.Count||list[i].Id!=d.GetProperty("id").GetString()){
            Toast("列表已更新，请重新选择");UpdateQueue();return;
        }
        var track=list[i];
        if(like){
            Toast(library.Heart(track)?"已加入本地喜欢":"已从本地喜欢移除");
            UpdateQueue();return;
        }
        if(tab=="queue"?i==visibleQueue?.Index:nowTrack!=null&&Track.Same(track,nowTrack)){
            if(!await SendPlayer("play"))Toast("当前播放器未接受这项操作");return;
        }
        if(tab=="queue"&&UseWeb){
            if(online?.Control("choose",item:track)!=true)Toast("未连接内置网页");
            return;
        }
        if(tab=="queue"&&webFeed!=null){
            if(bridge?.Select(webFeed,i)!=true){Toast("网页队列已变化，请重新选择");UpdateQueue();}
            else Toast("已将选曲请求发给 "+webFeed.Browser);
            return;
        }
        if(tab=="queue"&&visibleQueue==desktopQueue&&account.Paired&&track.Order>=0){
            try{await account.Choose(track.Order,life.Token);return;}
            catch(Exception)when(!quitting){AccountState();Toast("桌面版未确认切歌，请检查配对后重试");return;}
        }
        if(tab=="queue"&&visibleQueue!=null&&i==visibleQueue.Index+1&&current?.CanSkipNext==true&&!visibleQueue.Shuffle){
            if(await media.Send("next"))return;
        }
        using var protocol=Registry.ClassesRoot.OpenSubKey(@"ytmd\shell\open\command");
        bool desktop=protocol!=null&&(current==null||current.Song.Desktop);
        Process.Start(new ProcessStartInfo(track.OpenUrl(desktop)){UseShellExecute=true});
        Toast(track.Spotify?"已在 Spotify 中搜索":track.Video==""?"已在 YouTube Music 中搜索":desktop?"已发送到 YouTube Music Desktop":"已在 YouTube Music 中打开");
    }
}
