using System.Security.Cryptography;

namespace Tinglan;

// Store all CPU and Vulkan backends once in the compressed managed assembly.
// Only a local AI request needs the native server. Validate the cache before reuse.
internal static class EngineFiles
{
    const string Prefix="Tinglan.native.";
    static readonly System.Reflection.Assembly Assembly=typeof(EngineFiles).Assembly;
    static readonly string[] Names=Assembly.GetManifestResourceNames()
        .Where(x=>x.StartsWith(Prefix,StringComparison.Ordinal)).Select(x=>x[Prefix.Length..]).ToArray();
    public static bool Included=>Names.Contains("llama-server.exe");
    static bool Valid(string dir){
        if(!Directory.Exists(dir))return false;
        try{
            if(Directory.GetFileSystemEntries(dir).Length!=Names.Length)return false;
            foreach(string name in Names){
                using var input=Assembly.GetManifestResourceStream(Prefix+name)!;
                using var disk=File.OpenRead(Path.Combine(dir,name));
                if(input.Length!=disk.Length||!SHA256.HashData(input).SequenceEqual(SHA256.HashData(disk)))return false;
            }
            return true;
        }catch(IOException){return false;}
    }
    public static string Resolve(CancellationToken ct){
        if(!Included)return Path.Combine(Files.Assets,"llama");
        var dir=Path.Combine(Files.Root,"runtime","llama-b13350");
        if(Valid(dir))return dir;
        var temp=dir+"-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temp);
        try{
            foreach(var name in Names){
                ct.ThrowIfCancellationRequested();
                if(Path.GetFileName(name)!=name||!(name.EndsWith(".dll")||name=="llama-server.exe"))throw new InvalidDataException();
                using var source=Assembly.GetManifestResourceStream(Prefix+name)!;
                using var output=File.Open(Path.Combine(temp,name),FileMode.CreateNew,FileAccess.Write);
                source.CopyTo(output);
            }
            if(Directory.Exists(dir)&&!Valid(dir))
                Directory.Move(dir,dir+"-old-"+Guid.NewGuid().ToString("N"));
            try{Directory.Move(temp,dir);}catch(IOException)when(Valid(dir)){}
            if(!Valid(dir))throw new InvalidDataException("Local engine check failed");
            return dir;
        }finally{
            if(Directory.Exists(temp)){
                foreach(string file in Names)File.Delete(Path.Combine(temp,file));
                Directory.Delete(temp);
            }
        }
    }
}
