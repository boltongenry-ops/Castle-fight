using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleFight {
internal static class PrimarchArtPackage {
    const string Name="CastleFight-Primarch-Windows.zip";
    const string Url="https://github.com/boltongenry-ops/Castle-fight/releases/download/v0.52.3/"+Name;
    const long Size=27488310;
    const string Digest="f9e69ba980baecec857046783a420c22d17fe59812509b9e04acbb90873bf5e6";
    static string archivePath;
    static bool busy;

    internal static bool Contains(string name)=>name.StartsWith("primarch-",StringComparison.Ordinal)||
        name=="outfit_vladimir_primarch-preview";

    internal static bool IsReady=>archivePath!=null||File.Exists(MobileContent.Media("Frontend/Wardrobe/primarch-builder.bytes"));

    static bool Valid(string path){
        if(!File.Exists(path)||new FileInfo(path).Length!=Size)return false;
        using var stream=File.OpenRead(path);
        using var hash=SHA256.Create();
        return string.Equals(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-",""),Digest,StringComparison.OrdinalIgnoreCase);
    }

    internal static IEnumerator Prepare(string storageRoot=null) {
        if(Application.isMobilePlatform||IsReady||busy)yield break;
        busy=true;
        var folder=Path.Combine(storageRoot??Application.persistentDataPath,"WardrobePacks",Digest.Substring(0,16));
        string cached=Path.Combine(folder,Name);
        string temporary=cached+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            Directory.CreateDirectory(folder);
            var prior=Task.Run(()=>Valid(cached));
            while(!prior.IsCompleted)yield return null;
            if(prior.Status==TaskStatus.RanToCompletion&&prior.Result){archivePath=cached;yield break;}
            using var request=UnityWebRequest.Get(Url);
            request.downloadHandler=new DownloadHandlerFile(temporary){removeFileOnAbort=true};
            request.timeout=65;
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success){Debug.LogWarning("Primarch artwork: "+request.error);yield break;}
            var verify=Task.Run(()=>Valid(temporary));
            while(!verify.IsCompleted)yield return null;
            if(verify.Status!=TaskStatus.RanToCompletion||!verify.Result){Debug.LogWarning("Primarch artwork: archive integrity mismatch");yield break;}
            try{
                if(File.Exists(cached))File.Delete(cached);
                File.Move(temporary,cached);
                archivePath=cached;
            }catch(IOException error){
                Debug.LogWarning("Primarch artwork cache: "+error.Message);
            }
        }finally{
            busy=false;
            try{if(File.Exists(temporary))File.Delete(temporary);}catch(IOException){}
        }
    }

    internal static IEnumerator Wait() {
        if(Application.isMobilePlatform||IsReady)yield break;
        yield return Prepare();
        float until=Time.realtimeSinceStartup+65;
        while(busy&&!IsReady&&Time.realtimeSinceStartup<until)yield return null;
    }

    internal static byte[] Bytes(string name) {
        if(archivePath==null||!Contains(name))return null;
        try{
            using var archive=ZipFile.OpenRead(archivePath);
            var entry=archive.GetEntry(name+".bytes");
            if(entry==null||entry.Length<=0||entry.Length>28*1024*1024)return null;
            using var stream=entry.Open();
            using var data=new MemoryStream((int)entry.Length);
            stream.CopyTo(data);
            return data.ToArray();
        }catch(IOException error){
            Debug.LogWarning("Primarch artwork read: "+error.Message);
            return null;
        }
    }
}

public sealed partial class PcGame {
    IEnumerator PreparePrimarchArt()=>PrimarchArtPackage.Prepare();
    IEnumerator AwaitPrimarchArt()=>PrimarchArtPackage.Wait();
}
}
