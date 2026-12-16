using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Tinglan;

// Optional Chrome/Edge content script. Never enabled on the user's behalf.
public sealed class WebQueue:IDisposable
{
    public record Setup(int Port,byte[] Wrapped);
    public record Feed(string Tab,string Browser,int Rev,bool Playing,Playlist List,long Received);
    record Selection(Feed Feed,Track Track,long Expires);
    public static string Folder=>Path.Combine(Files.Root,"网页队列助手");
    static readonly byte[] Scope=Encoding.ASCII.GetBytes("Tinglan:WebQueue");
    readonly object gate=new();
    readonly Dictionary<string,Feed> feeds=new();
    readonly HttpListener server=new();
    readonly CancellationTokenSource stop=new();
    readonly Action changed;
    Selection? pending;
    byte[] key=[];
    public string Url{get;private set;}="";
    public WebQueue(Action notify)=>changed=notify;
    static string Read(string name){
        using var s=typeof(WebQueue).Assembly.GetManifestResourceStream("Tinglan.bridge."+name)!;
        using var r=new StreamReader(s);return r.ReadToEnd();
    }
    public void Start(){
        var setup=Files.Get<Setup>("web-helper");
        if(setup!=null){
            try{key=ProtectedData.Unprotect(setup.Wrapped,Scope,DataProtectionScope.CurrentUser);}
            catch(CryptographicException){setup=null;}
        }
        if(setup==null||key.Length!=32||setup.Port is <35000 or >49000){
            key=RandomNumberGenerator.GetBytes(32);
            setup=new(RandomNumberGenerator.GetInt32(35000,49001),ProtectedData.Protect(key,Scope,DataProtectionScope.CurrentUser));
        }
        Url="http://127.0.0.1:"+setup.Port+"/tinglan/queue/";
        server.Prefixes.Add(Url);server.Start();
        Directory.CreateDirectory(Folder);
        foreach(var file in new[]{"manifest.json","content.js","worker.js"}){
            string script=Read(file).Replace("__PORT__",setup.Port.ToString()).Replace("__LOCAL_KEY__",Convert.ToBase64String(key));
            var path=Path.Combine(Folder,file);
            if(!File.Exists(path)||File.ReadAllText(path)!=script)File.WriteAllText(path,script);
        }
        Files.Set("web-helper",setup);
        _=Task.Run(()=>ReadLoop(stop.Token));
        _=Task.Run(()=>Expire(stop.Token));
    }
    public Feed? Match(Song song){
        var name=Media.Browser(song.Id);
        if(name is not ("Chrome" or "Edge"))return null;
        lock(gate)return feeds.Values.Where(f=>f.Browser==name&&Environment.TickCount64-f.Received<15000&&f.List.Active?.Matches(song)==true)
                 .OrderByDescending(f=>f.Playing).ThenByDescending(f=>f.Received).FirstOrDefault();
    }
    public bool Select(Feed feed,int index){
        lock(gate){
            if(!feeds.TryGetValue(feed.Tab,out var fresh)||fresh.Rev!=feed.Rev||fresh.List!=feed.List||index<0||index>=feed.List.Items.Count)return false;
            pending=new(fresh,fresh.List.Items[index],Environment.TickCount64+5500);
            return true;
        }
    }
    async Task Expire(CancellationToken ct){
        while(!ct.IsCancellationRequested){
            await Task.Delay(3200,ct);bool removed=false;
            lock(gate){
                var now=Environment.TickCount64;
                foreach(var k in feeds.Keys.ToArray())if(now-feeds[k].Received>=15000)removed|=feeds.Remove(k);
                if(pending?.Expires<now)pending=null;
            }
            if(removed)changed();
        }
    }
    internal static byte[] Encrypt(byte[] key,byte[] plain){
        var msg=new byte[plain.Length+28];RandomNumberGenerator.Fill(msg.AsSpan(0,12));
        using var cipher=new AesGcm(key,16);
        cipher.Encrypt(msg.AsSpan(0,12),plain,msg.AsSpan(12,plain.Length),msg.AsSpan(12+plain.Length));
        return msg;
    }
    internal static byte[] Decrypt(byte[] key,byte[] msg){
        if(msg.Length<28)throw new InvalidDataException();
        using var cipher=new AesGcm(key,16);
        var plain=new byte[msg.Length-28];cipher.Decrypt(msg.AsSpan(0,12),msg.AsSpan(12,plain.Length),msg.AsSpan(msg.Length-16),plain);
        return plain;
    }
    byte[] Handle(byte[] body){
        using var doc=JsonDocument.Parse(Decrypt(key,body));
        var row=doc.RootElement;
        string nonce=row.GetProperty("nonce").GetString()??"",tab=row.GetProperty("tab").GetString()??"",browser=row.GetProperty("browser").GetString()??"";
        if(!Guid.TryParse(tab,out _)||!Guid.TryParse(nonce,out _)||browser is not ("Chrome" or "Edge"))throw new InvalidDataException();
        int rev=row.GetProperty("rev").GetInt32();
        bool play=row.GetProperty("playing").GetBoolean();
        var list=DesktopQueue.Parse(row);
        bool dirty=false,refresh=false;object? choice=null;
        lock(gate){
            var now=Environment.TickCount64;
            feeds.TryGetValue(tab,out var old);
            if(list?.Active==null&&(old==null||old.Rev!=rev||old.Browser!=browser))refresh=true;
            else{
                list??=old!.List;
                dirty=old==null||old.Rev!=rev||old.Playing!=play||list!=old.List;
                if(old==null&&feeds.Count>=12)feeds.Remove(feeds.Values.MinBy(f=>f.Received)!.Tab);
                feeds[tab]=new(tab,browser,rev,play,list,now);
                if(pending is {Feed:var sent,Track:var t,Expires:var until}&&sent.Tab==tab){
                    if(sent.List==list&&sent.Rev==rev&&until>=now)choice=new{order=t.Order,title=t.Raw,author=t.OriginalAuthor};
                    pending=null;
                }
            }
        }
        if(dirty)changed();
        return Encrypt(key,JsonSerializer.SerializeToUtf8Bytes(new{refresh,choice,rev,nonce},Files.Json));
    }
    async Task ReadLoop(CancellationToken ct){
        while(!ct.IsCancellationRequested){
            HttpListenerContext context;
            try{context=await server.GetContextAsync().WaitAsync(ct);}
            catch(Exception)when(ct.IsCancellationRequested){return;}
            var req=context.Request;
            using var response=context.Response;
            try{
                if(!req.IsLocal||req.HttpMethod!="POST"||req.Url?.AbsoluteUri!=Url||req.ContentLength64 is <28 or >2000000){
                    response.StatusCode=403;continue;
                }
                using var read=CancellationTokenSource.CreateLinkedTokenSource(ct);read.CancelAfter(2500);
                var msg=new byte[(int)req.ContentLength64];await req.InputStream.ReadExactlyAsync(msg,read.Token);
                var data=Handle(msg);
                response.ContentType="application/octet-stream";response.ContentLength64=data.Length;
                await response.OutputStream.WriteAsync(data,read.Token);
            }catch{try{response.StatusCode=400;}catch{}}
        }
    }
    public void Dispose(){stop.Cancel();server.Close();}
}

sealed partial class Shell
{
    WebQueue? bridge;
    WebQueue.Feed? webFeed;
    void ConfigureBridge(bool enable){
        bridge?.Dispose();bridge=null;
        if(enable)try{
            bridge=new WebQueue(()=>OnUi(UpdateQueue));
            bridge.Start();
        }catch(Exception e){
            bridge?.Dispose();bridge=null;Files.Log(e);
            prefs=prefs with{WebQueue=false};Files.Set("preferences",prefs);Apply();
            Toast("网页队列助手未能启动，请检查本机端口和目录权限");
        }
        UpdateQueue();
    }
}
