using System.Security.Cryptography;

namespace Tinglan;

// The optional model is never fetched on startup. Download it only on an explicit
// request and don't make a partial or unverified file visible to the translator.
internal static class ModelPack
{
    internal const long Length=2497281120;
    internal const string Sha256="3605803b982cb64aead44f6c1b2ae36e3acdb41d8e46c8a94c6533bc4c67e597";
    const string Url="https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/resolve/main/Qwen3-4B-Instruct-2507-Q4_K_M.gguf?download=true";
    internal static async Task Install(IProgress<int> progress,CancellationToken cancel,HttpMessageHandler? handler=null){
        using var client=new HttpClient(handler??new HttpClientHandler{UseCookies=false}){Timeout=TimeSpan.FromMinutes(3)};
        var final=Translator.ProPath;
        var temp=final+".part";
        Directory.CreateDirectory(Path.GetDirectoryName(final)!);
        try{
            using var response=await client.GetAsync(Url,HttpCompletionOption.ResponseHeadersRead,cancel);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long n&&n!=Length)throw new InvalidDataException();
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
                    if(size>Length)throw new InvalidDataException();
                    hash.AppendData(buffer,0,read);
                    await output.WriteAsync(buffer.AsMemory(0,read),cancel);
                    var pct=(int)(size*100/Length);
                    if(last!=pct){last=pct;progress.Report(pct);}
                }
                if(size!=Length||!Convert.ToHexString(hash.GetHashAndReset()).Equals(Sha256,StringComparison.OrdinalIgnoreCase))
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
    async Task DownloadPro(){
        if(installer!=null||Translator.ProInstalled)return;
        using var request=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
        installer=request;modelPercent=0;Apply();
        try{
            var progress=new Progress<int>(value=>{
                if(!quitting&&installer==request){modelPercent=value;Post("download",value);}
            });
            await Task.Run(()=>ModelPack.Install(progress,request.Token));
            if(!quitting)Toast("4B 模型已校验，可在翻译设置中启用");
        }catch(Exception e){
            if(quitting)return;
            if(request.IsCancellationRequested)Toast("下载已取消");
            else{Files.Log(e);Toast("下载或校验失败，请检查网络和可用空间后重试");}
        }finally{installer=null;modelPercent=0;if(!quitting){Apply();Post("modelChanged");}}
    }
}
