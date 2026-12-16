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
    public static WhisperFactory OpenModel(){
        Whisper.net.LibraryLoader.RuntimeOptions.LibraryPath=Path.Combine(Files.Assets,"whisper.dll");
        return WhisperFactory.FromPath(Model);
    }
    public static int Pid(string app){
        if(app==MusicWeb.SourceId)return Environment.ProcessId;
        string id=app.ToLowerInvariant();
        string[] names=Media.Browser(app) switch{
            "Chrome"=>["chrome"],"Edge"=>["msedge"],"Firefox"=>["firefox"],"Brave"=>["brave"],"Opera"=>["opera"],
            "Vivaldi"=>["vivaldi"],"Arc"=>["arc"],_=> id.Contains("youtube-music-desktop-app")||id.Contains("ytmdesktop")?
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
    public static WhisperProcessor Build(WhisperFactory factory,string lang){
        return factory.CreateBuilder().WithLanguage(lang).WithThreads(5).WithNoContext().WithProbabilities()
            .WithTemperature(0).WithTemperatureInc(0).WithNoSpeechThreshold(0.55f).WithMaxTokensPerSegment(72).Build();
    }
    public static async Task<List<Line>> Decode(WhisperProcessor processor,float[] audio,double start,CancellationToken cancel){
        var rows=new List<Line>();
        if(!audio.Any(x=>Math.Abs(x)>0.002))return rows;
        await foreach(var seg in processor.ProcessAsync(audio,cancel)){
            var line=seg.Text.Trim();
            if(seg.Probability<0.3||line.Length==0||line.Length>260||!Regex.IsMatch(line,@"\p{L}")||
              Regex.IsMatch(line,@"(?i)^\s*[\(\[].*[\)\]]\s*$|字幕|[订訂][阅閱]|谢谢观看|感謝收看|thanks? (you )?for watching|subtitles|amara\.org|^\s*(music|音乐|音樂|musique)\s*$|(.{2,})\1{4,}"))continue;
            rows.Add(new(start+seg.Start.TotalSeconds,line));
        }
        return rows;
    }
    // Process loopback only. No microphone, no device-wide fallback and no audio on disk.
    public static async Task Run(int pid,string language,Func<Frame?> state,Action<List<Line>> found,Action<string> info,CancellationToken cancel){
        if(pid<=0)throw new InvalidOperationException("没有找到可单独听写的播放器进程");
        if(!File.Exists(Model))throw new InvalidOperationException("本地听写模型缺失");
        var queue=Channel.CreateBounded<(float[],double)>(new BoundedChannelOptions(2){FullMode=BoundedChannelFullMode.DropOldest});
        await using var rec=await new WasapiRecorderBuilder()
            .WithProcessLoopback((uint)pid,ProcessLoopbackMode.IncludeTargetProcessTree)
            .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(Rate,1)).BuildAsync();
        cancel.ThrowIfCancellationRequested();
        float[] block=new float[Block]; int used=0;double start=0;
        rec.DataAvailable+=(buffer,_,_,_)=>{
            var f=state();
            if(f==null||!f.Playing||cancel.IsCancellationRequested){used=0;return;}
            var audio=MemoryMarshal.Cast<byte,float>(buffer);
            if(Math.Abs(f.Position-start-used*f.Rate/Rate)>1.3)used=0;
            while(!audio.IsEmpty){
                if(used==0)start=f.Position;
                int n=Math.Min(Block-used,audio.Length);
                audio[..n].CopyTo(block.AsSpan(used));used+=n;audio=audio[n..];
                if(used==Block){
                    queue.Writer.TryWrite((block,start));
                    block=new float[Block];used=0;
                }
            }
        };
        rec.StartRecording();
        using var factory=OpenModel();
        await using var processor=Build(factory,language);
        info("本机听写中，约需 6–10 秒");
        await foreach(var (audio,offset) in queue.Reader.ReadAllAsync(cancel)){
            var lines=await Decode(processor,audio,offset,cancel);
            if(lines.Count>0)found(lines);
            else info("暂未辨认出人声，正在继续听写");
        }
    }
}
