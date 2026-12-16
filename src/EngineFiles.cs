using System.Security.Cryptography;
using System.IO.Compression;

namespace Tinglan;

// Store all CPU and Vulkan backends once in the compressed managed assembly.
// Only a local AI request needs the native server. Validate the cache before reuse.
internal static class EngineFiles
{
    const string Prefix="Tinglan.native.";
    static readonly System.Reflection.Assembly Assembly=typeof(EngineFiles).Assembly;
    record Entry(string Name,long Size,string Hash);
    static readonly Entry[] Index=ReadIndex();
    static Entry[] ReadIndex(){
        using var resource=Assembly.GetManifestResourceStream(Prefix+"engine-index.txt");
        if(resource==null)return [];
        using var text=new StreamReader(resource);
        var entries=new List<Entry>();
        while(text.ReadLine() is {} line){
            var parts=line.Split(' ');
            string name=parts[0];
            if(parts.Length!=3||Path.GetFileName(name)!=name||!(name.EndsWith(".dll")||name=="llama-server.exe")||
               !long.TryParse(parts[1],out var size)||size<=0||parts[2].Length!=64)throw new InvalidDataException();
            entries.Add(new(name,size,parts[2]));
        }
        return entries.ToArray();
    }
    public static bool Included=>Index.Any(e=>e.Name=="llama-server.exe");
    static bool Valid(string dir){
        if(!Directory.Exists(dir))return false;
        try{
            if(Directory.GetFileSystemEntries(dir).Length!=Index.Length)return false;
            foreach(var entry in Index){
                using var disk=File.OpenRead(Path.Combine(dir,entry.Name));
                if(entry.Size!=disk.Length||entry.Hash!=Convert.ToHexString(SHA256.HashData(disk)))return false;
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
            using var source=new BrotliStream(Assembly.GetManifestResourceStream(Prefix+"engine.br")!,CompressionMode.Decompress);
            byte[] buffer=new byte[81920];
            foreach(var entry in Index){
                using var output=File.Open(Path.Combine(temp,entry.Name),FileMode.CreateNew,FileAccess.Write);
                for(long left=entry.Size;left>0;){
                    ct.ThrowIfCancellationRequested();
                    int count=(int)Math.Min(left,buffer.Length);
                    source.ReadExactly(buffer,0,count);
                    output.Write(buffer,0,count);
                    left-=count;
                }
            }
            if(source.ReadByte()!=-1)throw new InvalidDataException();
            if(Directory.Exists(dir)&&!Valid(dir))
                Directory.Move(dir,dir+"-old-"+Guid.NewGuid().ToString("N"));
            try{Directory.Move(temp,dir);}catch(IOException)when(Valid(dir)){}
            if(!Valid(dir))throw new InvalidDataException("Local engine check failed");
            return dir;
        }finally{
            if(Directory.Exists(temp)){
                foreach(var entry in Index)File.Delete(Path.Combine(temp,entry.Name));
                Directory.Delete(temp);
            }
        }
    }
}
