using System.Security.Cryptography;

namespace Tinglan;

// The optional model is never fetched on startup. Download it only on an explicit
// request and don't make a partial or unverified file visible to the translator.
internal static class ModelPack
{
    internal const long Length=2497281120;
    internal const string Sha256="3605803b982cb64aead44f6c1b2ae36e3acdb41d8e46c8a94c6533bc4c67e597";
    const string Url="https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/resolve/main/Qwen3-4B-Instruct-2507-Q4_K_M.gguf?download=true";
    internal const long SpeechLength=190085487;
    const string SpeechHash="ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb";
    const string SpeechUrl="https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin?download=true";
    internal static string SpeechPath=>Path.Combine(Files.Root,"models","whisper-small.bin");
    internal static bool HasSpeech=>File.Exists(SpeechPath)&&new FileInfo(SpeechPath).Length==SpeechLength;
    internal static async Task Install(IProgress<int> progress,CancellationToken cancel,HttpMessageHandler? handler=null,bool speech=false){
        var length=speech?SpeechLength:Length;
        var checksum=speech?SpeechHash:Sha256;
        using var client=new HttpClient(handler??new HttpClientHandler{UseCookies=false}){Timeout=TimeSpan.FromMinutes(3)};
        var final=speech?SpeechPath:Translator.ProPath;
        var temp=final+".part";
        Directory.CreateDirectory(Path.GetDirectoryName(final)!);
        try{
            using var response=await client.GetAsync(speech?SpeechUrl:Url,HttpCompletionOption.ResponseHeadersRead,cancel);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long n&&n!=length)throw new InvalidDataException();
            await using var input=await response.Content.ReadAsStreamAsync(cancel);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,131072,true)){
                var buffer=new byte[131072];long size=0;int last=0;
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
                for(;;){
                    timeout.CancelAfter(TimeSpan.FromMinutes(2));
                    var read=await input.ReadAsync(buffer,timeout.Token);
                    if(read==0)break;
                    size+=read;
                    if(size>length)throw new InvalidDataException();
                    hash.AppendData(buffer,0,read);
                    await output.WriteAsync(buffer.AsMemory(0,read),cancel);
                    var pct=(int)(size*100/length);
                    if(last!=pct){last=pct;progress.Report(pct);}
                }
                if(size!=length||!Convert.ToHexString(hash.GetHashAndReset()).Equals(checksum,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
            }
            cancel.ThrowIfCancellationRequested();
            File.Move(temp,final,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}

sealed partial class Shell
{
    CancellationTokenSource? installer;
    int modelPercent;
    bool speechDownload;
    async Task DownloadPro(bool speech=false){
        if(installer!=null||(speech?ModelPack.HasSpeech:Translator.ProInstalled))return;
        speechDownload=speech;
        using var request=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
        installer=request;modelPercent=0;Apply();
        try{
            var progress=new Progress<int>(value=>{
                if(!quitting&&installer==request){modelPercent=value;Post("download",value);}
            });
            await Task.Run(()=>ModelPack.Install(progress,request.Token,speech:speech));
            if(!quitting)Toast(speech?"听写模型已校验，可在来源与缓存中启用":"4B 模型已校验，可在翻译设置中启用");
        }catch(Exception e){
            if(quitting)return;
            if(request.IsCancellationRequested)Toast("下载已取消");
            else{Files.Log(e);Toast("下载或校验失败，请检查网络和可用空间后重试");}
        }finally{installer=null;modelPercent=0;if(!quitting){Apply();Post("modelChanged");}}
    }
}
