using Windows.Media.Control;
using Windows.Storage.Streams;
using System.Text.RegularExpressions;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Tinglan;
public record SourceInfo(string Id,string Name,bool Playing);
public record Frame(Song Song,double Position,bool Playing,double Rate,bool CanSeek,bool CanSkipBack,bool CanSkipNext,bool CanPlay,string? Cover=null);

public sealed class Media
{
    Manager? manager;
    Session? session;
    string lastSource="";
    string lastSong="";
    string lastList="";
    long lastArtwork;
    DateTimeOffset previousStamp;
    double extrapolateFrom;
    bool previousPlay;
    public Action<List<SourceInfo>>? Sources;
    public static bool Desktop(string id)=>Regex.IsMatch(id,@"youtube[.\-_ ]*music|ytmdesktop|th-ch|pear[.\-_ ]*desktop|cinhbniobmkkgpkpppgcagfaffamkibp",RegexOptions.IgnoreCase);
    public static bool Spotify(string id)=>Regex.IsMatch(id,
        @"^(?:(?:.*[\\/])?spotify(?:\.exe)?|spotifyab\.spotifymusic_[a-z0-9]+!spotify|spotify\.spotify(?:\.music)?|com\.spotify\.music)$",RegexOptions.IgnoreCase);
    public static string Browser(string id){
        if(id==MusicWeb.SourceId)return "内置网页";
        foreach(var (pattern,name) in new[]{("chrome","Chrome"),("msedge|microsoftedge","Edge"),("firefox|mozilla","Firefox"),("brave","Brave"),("opera","Opera"),("vivaldi","Vivaldi"),("arc\\.exe","Arc")})
            if(Regex.IsMatch(id,pattern,RegexOptions.IgnoreCase))return name;
        return "";
    }
    public static string Label(string app)=>Spotify(app)?"Spotify":Desktop(app)?"YouTube Music Desktop":Browser(app)!=""?Browser(app):Path.GetFileNameWithoutExtension(app);
    internal static bool Matches(string src,string id)=>src switch{
        "auto"=>Desktop(id)||Spotify(id)||Browser(id)!="","desktop"=>Desktop(id),"spotify"=>Spotify(id),
        "spotify-web"=>Browser(id)!=""&&id!=MusicWeb.SourceId,"browser"=>Browser(id)!="",_=>src==id};
    public static double Project(double pos,double length,DateTimeOffset stamp,bool play,double rate,DateTimeOffset now){
        var age=(now-stamp).TotalSeconds;
        if(play&&age>=0&&age<86400)pos+=age*rate;
        return Math.Clamp(pos,0,length>0?length:86400);
    }
    public void Refresh(){lastSong="";lastList="";lastSource="";session=null;}
    public async Task<Frame?> Read(string preference,CancellationToken cancel){
        manager??=await Manager.RequestAsync().AsTask(cancel);
        var all=manager.GetSessions();
        var list=new List<SourceInfo>();
        Session? best=null;int score=-1;
        string current=manager.GetCurrentSession()?.SourceAppUserModelId??"";
        foreach(var item in all){
            try{
                var id=item.SourceAppUserModelId;
                bool playing=item.GetPlaybackInfo()?.PlaybackStatus==Status.Playing;
                list.Add(new(id,Label(id),playing));
                if(!Matches(preference,id))continue;
                int rank=(playing?50:0)+(Desktop(id)||Spotify(id)?10:0)+(id==current?3:0)+(id==lastSource&&!playing?16:0);
                if(rank>score){best=item;score=rank;}
            }catch{}
        }
        var key=string.Join(",",list);
        if(key!=lastList){lastList=key;Sources?.Invoke(list);}
        session=best;
        if(session==null){lastSong="";lastSource="";return null;}
        var p=await best!.TryGetMediaPropertiesAsync().AsTask(cancel).WaitAsync(TimeSpan.FromSeconds(3),cancel);
        if(p==null||string.IsNullOrWhiteSpace(p.Title))return null;
        var state=best.GetPlaybackInfo();
        var t=best.GetTimelineProperties();
        bool play=state.PlaybackStatus==Status.Playing;
        double rate=state.PlaybackRate is >0 and <8?state.PlaybackRate.Value:1;
        var app=best.SourceAppUserModelId;
        double length=t.EndTime.TotalSeconds;
        if(length<=0||length>86400)length=0;
        // Web media sessions identify the browser, not the origin of the tab.
        // Keep the real process id for browser transcription consent.
        string label=preference=="spotify-web"?"Spotify Web · "+Label(app):Label(app);
        var artist=string.IsNullOrWhiteSpace(p.Artist)?p.AlbumArtist:p.Artist;
        var song=Song.Make(p.Title.Trim(),artist?.Trim()??"",length,label,app);
        var changed=lastSong!=song.Key+app;
        string? art=null;
        if(changed||Environment.TickCount64-lastArtwork>20000){
            lastArtwork=Environment.TickCount64;
            if(p.Thumbnail!=null)try{
                using var stream=await p.Thumbnail.OpenReadAsync().AsTask(cancel).WaitAsync(TimeSpan.FromSeconds(1),cancel);
                if(stream.Size is >0 and <6000000){
                    var data=new byte[(int)stream.Size];
                    using var reader=new DataReader(stream);
                    await reader.LoadAsync((uint)data.Length);
                    reader.ReadBytes(data);
                    art="data:image/"+(data[0]==0x89?"png":"jpeg")+";base64,"+Convert.ToBase64String(data);
                }
            }catch(Exception)when(!cancel.IsCancellationRequested){lastArtwork-=16500;}
            else if(changed)lastArtwork-=16500;
        }
        var now=DateTimeOffset.UtcNow;
        var elapsed=(now-t.LastUpdatedTime).TotalSeconds; var raw=t.Position.TotalSeconds;
        if(changed||t.LastUpdatedTime!=previousStamp||play!=previousPlay){
            extrapolateFrom=0;
            if((t.LastUpdatedTime==previousStamp&&play&&!previousPlay&&!changed)||elapsed>86400||elapsed<0||
               (length>0&&raw+elapsed*rate>length+2&&play))extrapolateFrom=now.ToUnixTimeMilliseconds();
        }
        var stamp=extrapolateFrom>0?DateTimeOffset.FromUnixTimeMilliseconds((long)extrapolateFrom):t.LastUpdatedTime;
        var pos=Project(raw,length,stamp,play,rate,now);
        previousStamp=t.LastUpdatedTime; previousPlay=play;lastSong=song.Key+app;lastSource=app;
        var c=state.Controls;
        return new(song,pos,play,rate,c.IsPlaybackPositionEnabled,c.IsPreviousEnabled,c.IsNextEnabled,c.IsPlayEnabled||c.IsPauseEnabled||c.IsPlayPauseToggleEnabled,art);
    }
    public async Task<bool> Send(string command,double sec=0){
        var s=session;if(s==null)return false;
        return command switch{
            "play"=>await s.TryTogglePlayPauseAsync(),
            "next"=>await s.TrySkipNextAsync(),
            "prev"=>await s.TrySkipPreviousAsync(),
            "seek"=>await s.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(Math.Max(0,sec)).Ticks),
            _=>false};
    }
}
