using System.Text;
using System.Net;
using System.Text.Json;

sealed class BrokenModel:HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel)=>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(new byte[64])});
}

sealed class MockYtm:HttpMessageHandler
{
    public bool Revoked;
    public bool Disabled;
    public int Reads;
    public string Choice="",List="";
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel){
        if(!request.RequestUri!.IsLoopback)throw new Exception("URL");
        string op=request.RequestUri.AbsolutePath["/api/v1/".Length..];
        bool post=op!="playlists";
        if((request.Method==HttpMethod.Post)!=post)throw new Exception("method");
        if(!op.StartsWith("auth/")&&(Revoked||!request.Headers.TryGetValues("Authorization",out var values)||values.Single()!="testing-only-1234567"))
            return new(HttpStatusCode.Unauthorized);
        var body=post?await request.Content!.ReadAsStringAsync(cancel):"{}";
        using var doc=JsonDocument.Parse(body);
        var root=doc.RootElement;
        string response;
        switch(op){
            case "auth/requestcode":
                if(Disabled)return new(HttpStatusCode.Forbidden);
                if(root.GetProperty("appId").GetString()!="tinglan")throw new Exception("app");
                response="""{"code":"0234"}""";break;
            case "auth/request":
                if(root.GetProperty("code").GetString()!="0234")throw new Exception("code");
                response="""{"token":"testing-only-1234567"}""";break;
            case "playlists":
                ++Reads;response="""[{"id":"LM","title":"音乐"},{"id":"PL_d-2","title":"Weekend"},{"id":"../x","title":"Invalid"}]""";break;
            case "command":
                var data=root.GetProperty("data");
                string cmd=root.GetProperty("command").GetString()!;
                if(cmd=="playQueueIndex")Choice=data.GetInt32().ToString();
                if(cmd=="changeVideo")List=data.GetProperty("playlistId").GetString()!;
                return new(HttpStatusCode.NoContent);
            default:throw new Exception("request");
        }
        return new(HttpStatusCode.OK){Content=new StringContent(response,Encoding.UTF8,"application/json")};
    }
}
