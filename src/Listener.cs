using NAudio.Wave;
using NAudio.CoreAudioApi;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Whisper.net;

namespace Tinglan;
public static class Listener
{
    const int Rate=16000;
    const int Block=6*Rate;
    public static string Model=>Path.Combine(Files.Assets,"small.bin");
    public static WhisperFactory OpenModel(bool quality=false){
        Whisper.net.LibraryLoader.RuntimeOptions.LibraryPath=Path.Combine(Files.Assets,"whisper.dll");
        return WhisperFactory.FromPath(quality&&ModelPack.HasSpeech?ModelPack.SpeechPath:Model);
    }
    public static int Pid(string app){
        if(app==MusicWeb.SourceId)return Environment.ProcessId;
        string id=app.ToLowerInvariant();
        string[] names=Media.Browser(app) switch{
            "Chrome"=>["chrome"],"Edge"=>["msedge"],"Firefox"=>["firefox"],"Brave"=>["brave"],"Opera"=>["opera"],
            "Vivaldi"=>["vivaldi"],"Arc"=>["arc"],_=> Media.Spotify(app)?["Spotify"]:id.Contains("youtube-music-desktop-app")||id.Contains("ytmdesktop")?
                ["youtube-music-desktop-app"]:id.Contains("pear")?["pear-desktop"]:Media.Desktop(app)?["youtube-music","youtube music","pear-desktop"]:[]
        };
        foreach(var name in names){
            var procs=Process.GetProcessesByName(name);
            try{
                var first=procs.Where(x=>!x.HasExited).OrderBy(x=>x.StartTime).FirstOrDefault();
                if(first!=null)return first.Id;
            }catch{}finally{foreach(var p in procs)p.Dispose();}
        }
        return 0;
    }
    public static WhisperProcessor Build(WhisperFactory factory,string lang,bool retry=false){
        var builder=factory.CreateBuilder().WithLanguage(lang).WithThreads(5).WithNoContext().WithProbabilities()
            .WithTemperature(0).WithTemperatureInc(0).WithNoSpeechThreshold(0.55f).WithMaxTokensPerSegment(72);
        if(retry)builder.WithBeamSearchSamplingStrategy(b=>b.WithBeamSize(3));
        return builder.Build();
    }
    internal static bool Audible(float[] audio){
        double power=0;float peak=0;
        foreach(float x in audio){if(!float.IsFinite(x))return false;power+=x*x;peak=Math.Max(peak,Math.Abs(x));}
        return peak>=.00025f&&power>audio.Length*1e-9;
    }
    internal static void VoiceBand(float[] buffer){
        // A gentle bass cut for a second pass only. Do not boost silence.
        float a=Rate/(Rate+MathF.Tau*110);
        for(int pass=0;pass<2;pass++){
            float tail=0,last=0;
            for(int i=0;i<buffer.Length;i++){var x=buffer[i];buffer[i]=tail=a*(tail+x-last);last=x;}
        }
        float gain=Math.Clamp(.8f/Math.Max(.0003f,buffer.Max(Math.Abs)),1,16);
        for(int i=0;i<buffer.Length;i++)buffer[i]*=gain;
    }
    internal static List<Line> Clock(IEnumerable<Line> words,double start,double rate)=>words.Select(l=>l with{Time=start+l.Time*rate}).ToList();
    public static async Task<List<Line>> Decode(WhisperProcessor processor,float[] audio,double start,CancellationToken cancel){
        var rows=new List<Line>();
        if(!Audible(audio))return rows;
        await foreach(var seg in processor.ProcessAsync(audio,cancel)){
            var line=seg.Text.Trim(' ','\r','\n','♪','♫','♬').Trim();
            if(seg.Probability<0.3||line.Length==0||line.Length>260||!Regex.IsMatch(line,@"\p{L}")||
              Regex.IsMatch(line,@"(?i)^\s*[\(\[].*[\)\]]\s*$|字幕|[订訂][阅閱]|谢谢观看|感謝收看|(?:thanks?|thank you) for watching|like and subscribe|subtitles|amara\.org|^\s*(music|音乐|音樂|musique)\s*$|(.{2,})\1{4,}"))continue;
            rows.Add(new(start+seg.Start.TotalSeconds,line));
        }
        return rows;
    }
    // Process loopback only. No microphone, no device-wide fallback and no audio on disk.
    public static async Task Run(int pid,string language,Func<Frame?> state,Action<List<Line>> found,Action<string> info,CancellationToken cancel,bool quality=false){
        if(pid<=0)throw new InvalidOperationException("没有找到可单独听写的播放器进程");
        if(!File.Exists(Model))throw new InvalidOperationException("本地听写模型缺失");
        var queue=Channel.CreateBounded<(float[],double,double,int)>(new BoundedChannelOptions(2){FullMode=BoundedChannelFullMode.DropOldest});
        await using var rec=await new WasapiRecorderBuilder()
            .WithProcessLoopback((uint)pid,ProcessLoopbackMode.IncludeTargetProcessTree)
            .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(Rate,1)).BuildAsync();
        cancel.ThrowIfCancellationRequested();
        float[] block=new float[Block];int used=0,generation=0;double start=0,speed=1;
        bool active=false;
        rec.DataAvailable+=(buffer,_,_,_)=>{
            var f=state();
            if(f==null||!f.Playing||cancel.IsCancellationRequested){
                if(active)Interlocked.Increment(ref generation);
                active=false;used=0;return;
            }
            var audio=MemoryMarshal.Cast<byte,float>(buffer);
            if(active&&(Math.Abs(f.Position-start-used*speed/Rate)>1.3||Math.Abs(speed-f.Rate)>.01)){
                used=0;Interlocked.Increment(ref generation);
            }
            if(!active||used==0){start=f.Position;speed=f.Rate;}
            active=true;
            while(!audio.IsEmpty){

                int n=Math.Min(Block-used,audio.Length);
                audio[..n].CopyTo(block.AsSpan(used));used+=n;audio=audio[n..];
                if(used==Block){
                    queue.Writer.TryWrite((block,start,speed,generation));start+=6*speed;
                    block=new float[Block];used=0;
                }
            }
        };
        rec.StartRecording();
        using var factory=OpenModel(quality);
        await using var processor=Build(factory,language);
        info("本机听写中，约需 6–10 秒");
        float[] tail=[];
        int prior=-1;
        double end=0;
        await foreach(var (audio,offset,rate,id) in queue.Reader.ReadAllAsync(cancel)){
            if(id!=Volatile.Read(ref generation))continue;
            if(id!=prior||Math.Abs(offset-end)>.5)tail=[];
            prior=id;end=offset+6*rate;
            var lines=await Decode(processor,audio,0,cancel);
            // Keep the 6 s fast path. Retry only a missed, audible passage,
            // with up to 9 s of preceding context. Never cross a seek or pause.
            if(lines.Count==0&&Audible(audio)&&id==Volatile.Read(ref generation)&&!queue.Reader.TryPeek(out _)){
                float[] longer=[..tail,..audio];VoiceBand(longer);
                await using var retry=Build(factory,language,true);
                var other=await Decode(retry,longer,0,cancel);
                double lead=tail.Length/(double)Rate;
                lines=other.Where(l=>l.Time>=lead-.8).Select(l=>l with{Time=Math.Max(0,l.Time-lead)}).ToList();
            }
            tail=[..tail.TakeLast(3*Rate),..audio];
            if(id!=Volatile.Read(ref generation)||state()?.Playing!=true||cancel.IsCancellationRequested)continue;
            if(lines.Count>0)found(Clock(lines,offset,rate));
            else info("暂未辨认出人声，正在继续听写");
        }
    }
}
