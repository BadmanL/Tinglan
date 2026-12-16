using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Tinglan;
public record UserPlaylist(string Id,string Title);
public sealed class PairingDisabled:InvalidOperationException
{
    public PairingDisabled():base("请在 YTMDesktop 的 Settings → Integrations 打开 Enable companion authorization，再点配对。"){}
}

// Optional, user-initiated connection. The IPC queue remains independent of this connection.
public sealed class Companion : IDisposable
{
    const string Name="ytmd-companion";
    const string AppId="tinglan";
    static readonly byte[] Scope=Encoding.UTF8.GetBytes("Tinglan:YTMDesktop:127.0.0.1:9863");
    readonly HttpClient client;
    string access="";
    List<UserPlaylist>? saved;
    long fetched;
    int generation;
    public bool Paired=>access!="";
    public Companion(HttpMessageHandler? handler=null){
        client=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false}){
            BaseAddress=new Uri("http://127.0.0.1:9863/api/v1/"),Timeout=TimeSpan.FromSeconds(80),MaxResponseContentBufferSize=1_000_000};
        if(Files.Get<byte[]>(Name) is {Length:>0} bytes)try{
            access=Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes,Scope,DataProtectionScope.CurrentUser));
        }catch(CryptographicException){}
    }
    public void Forget(){
        generation++;access="";saved=null;Files.Drop(Name);
    }
    async Task<JsonElement> Request(string action,object? body,CancellationToken cancel,bool auth=true){
        int previous=generation;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(action=="auth/request"?75:8));
        using var request=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,action);
        if(auth){
            if(!Paired)throw new InvalidOperationException("请先在听澜中配对桌面版");
            request.Headers.Add("Authorization",access);
        }
        if(body!=null)request.Content=JsonContent.Create(body);
        using var result=await client.SendAsync(request,limit.Token);
        cancel.ThrowIfCancellationRequested();
        if(generation!=previous)throw new OperationCanceledException();
        if(auth&&result.StatusCode==HttpStatusCode.Unauthorized){
            Forget();throw new InvalidOperationException("桌面版配对已失效，请重新连接");
        }
        if(result.StatusCode==HttpStatusCode.TooManyRequests)throw new InvalidOperationException("请求较频繁，请稍后再试");
        if(action=="auth/requestcode"&&result.StatusCode==HttpStatusCode.Forbidden)throw new PairingDisabled();
        if(!result.IsSuccessStatusCode)throw new InvalidOperationException(action switch{
            "auth/requestcode"=>"请先在桌面版的 Companion Server 中开启配对授权",
            "auth/request"=>"配对未获确认，请重新连接",
            "playlists"=>"未能获取歌单，请检查桌面版的登录状态",
            _=>"桌面版没有接受播放请求"});
        if(action=="command")return default;
        return await result.Content.ReadFromJsonAsync<JsonElement>(limit.Token);
    }
    public async Task Pair(Action<string> showCode,CancellationToken ct,Action? waiting=null){
        JsonElement resp;
        for(int tries=0;;tries++){
            try{
                resp=await Request("auth/requestcode",new{appId=AppId,appName="Tinglan",appVersion="1.4.0"},ct,false);
                break;
            }catch(PairingDisabled)when(waiting!=null&&tries<9){
                if(tries==0)waiting();
                await Task.Delay(TimeSpan.FromSeconds(20),ct);
            }
        }
        string code=resp.GetProperty("code").GetString()??"";
        if(code.Length is <1 or >4||!code.All(char.IsAsciiDigit))throw new InvalidDataException("桌面版配对码异常");
        showCode(code);
        var confirm=await Request("auth/request",new{appId=AppId,code},ct,false);
        ct.ThrowIfCancellationRequested();
        var token=confirm.GetProperty("token").GetString()??"";
        if(token.Length is <12 or >1024||token.Any(c=>c<33||c>126))throw new InvalidDataException("配对未完成");
        Files.Set(Name,ProtectedData.Protect(Encoding.UTF8.GetBytes(token),Scope,DataProtectionScope.CurrentUser));
        access=token;
    }
    public async Task<List<UserPlaylist>> Lists(bool refresh,CancellationToken ct){
        if(saved!=null&&Environment.TickCount64-fetched<(refresh?31000:300000))return saved;
        var resp=await Request("playlists",null,ct);
        var all=new List<UserPlaylist>();
        foreach(var item in resp.EnumerateArray()){
            var id=Track.ListCode(item.GetProperty("id").GetString()??"");
            var title=item.GetProperty("title").GetString()?.Trim()??"";
            if(id!=""&&title!="")all.Add(new(id,title));
        }
        fetched=Environment.TickCount64;return saved=all;
    }
    public async Task PlayList(string id,CancellationToken ct){
        if(!Paired||saved?.Any(e=>e.Id==id)!=true)throw new InvalidOperationException("请刷新歌单后重试");
        await Request("command",new{command="changeVideo",data=new{playlistId=id}},ct);
    }
    public async Task Choose(int index,CancellationToken ct){
        if(index<0)throw new ArgumentOutOfRangeException(nameof(index));
        await Request("command",new{command="playQueueIndex",data=index},ct);
    }
    public void Dispose()=>client.Dispose();
}

sealed partial class Shell
{
    readonly Companion account=new();
    bool pairing,gettingLists;
    CancellationTokenSource pairCancel=new();
    void AccountState(string error="",string code="",List<UserPlaylist>? entries=null){
        Post("account",new{paired=account.Paired,pairing,gettingLists,error,code,entries});
    }
    async Task UserLists(string op,JsonElement d){
        try{
            if(op=="forget"){
                pairCancel.Cancel();account.Forget();AccountState();Toast("已移除听澜保存的配对");return;
            }
            if(op=="cancelPair"){pairCancel.Cancel();return;}
            if(op=="pair"){
                if(pairing||account.Paired)return;
                Renew(ref pairCancel);
                using var linked=CancellationTokenSource.CreateLinkedTokenSource(life.Token,pairCancel.Token);
                try{
                    pairing=true;AccountState();
                    await account.Pair(code=>AccountState(code:code),linked.Token,
                        ()=>AccountState("请在 YTMDesktop 的 Settings → Integrations 打开 Enable companion authorization。听澜会在 3 分钟内每 20 秒重试一次。"));
                }
                finally{pairing=false;}
                Toast("配对成功");
            }
            if(!account.Paired){AccountState();return;}
            if(op=="playPlaylist"){
                await account.PlayList(d.GetProperty("id").GetString()??"",life.Token);
                Post("openedList");return;
            }
            if(gettingLists)return;
            gettingLists=true;AccountState();
            List<UserPlaylist> entries;
            try{entries=await account.Lists(op=="refreshLists",life.Token);}finally{gettingLists=false;}
            AccountState(entries:entries);
        }catch(Exception e){
            if(quitting)return;
            var error=e switch{
                OperationCanceledException=>pairCancel.IsCancellationRequested?"已取消配对":"连接超时，请重试",
                InvalidOperationException or InvalidDataException=>e.Message,
                _=>"未能连接本机 YTMDesktop，请检查 Companion Server"};
            AccountState(error);
            if(op=="playPlaylist")Toast(error);
        }
    }
}
