using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleFight {
internal static class DesktopRefreshAssets {
    const string Manifest = "Frontend/Refresh053.json";
    static readonly List<string> roots=new List<string>();

    internal static string PathFor(string relative,string installed) {
        if(!relative.StartsWith("Frontend/",StringComparison.Ordinal))return installed;
        string path=relative.Replace('/',Path.DirectorySeparatorChar);
        foreach(string root in roots) {
            string cached=Path.Combine(root,path);
            if(File.Exists(cached))return cached;
        }
        return installed;
    }

    // Visual updates may sit above the mandatory map. Only a digest already
    // present in the authenticated descriptor chain can redirect a map retry.
    static int ClassicRepairIndex(List<JObject> packs) {
        string wanted=(packs[0]["classicRepairSha256"] as JValue)?.Value as string;
        if(wanted!=null&&wanted.Length==64){
            for(int i=1;i<packs.Count;i++)
                if(string.Equals(wanted,(string)packs[i]["sha256"],StringComparison.Ordinal))return i;
        }
        return 0;
    }

    internal static IEnumerator Open(Action<float> progress,bool refreshCurrent=false) {
        if(Application.isMobilePlatform)yield break;
        string manifest=Path.Combine(Application.streamingAssetsPath,Manifest);
        if(!File.Exists(manifest))yield break;
        roots.Clear();
        var packs=new List<JObject>();
        for(var config=JObject.Parse(File.ReadAllText(manifest));config!=null;config=config["base"] as JObject)
            packs.Add(config);
        int repairIndex=refreshCurrent?ClassicRepairIndex(packs):-1;
        for(int index=packs.Count-1;index>=0;index--){
            float completed=packs.Count-1-index;
            yield return OpenPack(packs[index],value=>progress((completed+value)/packs.Count),path=>roots.Insert(0,path),index==repairIndex);
        }
    }

    static IEnumerator OpenPack(JObject config,Action<float> progress,Action<string> ready,bool refresh) {
        string digest=(string)config["sha256"];
        long length=(long)config["size"];
        string url=(string)config["url"];
        string folder=Path.GetFullPath(Path.Combine(Application.persistentDataPath,"VisualPacks",digest));
        string stamp=Path.Combine(folder,"verified");
        if(!refresh&&File.Exists(stamp)&&File.ReadAllText(stamp)==digest){ready(folder);progress(1);yield break;}
        Directory.CreateDirectory(folder);
        string zip=Path.Combine(folder,"art.zip");
        using(var request=UnityWebRequest.Get(url)){
            request.downloadHandler=new DownloadHandlerFile(zip){removeFileOnAbort=true};
            request.timeout=1200;
            var download=request.SendWebRequest();
            while(!download.isDone){progress(Mathf.Clamp01((float)request.downloadedBytes/length)*.9f);yield return null;}
            if(request.result!=UnityWebRequest.Result.Success){Debug.LogWarning("Castle Fight visuals: "+request.error);yield break;}
        }
        var staging=Task.Run(()=>Unpack(zip,folder,digest,length));
        while(!staging.IsCompleted){progress(.94f);yield return null;}
        if(staging.IsFaulted){Debug.LogWarning("Castle Fight visuals: "+staging.Exception.GetBaseException().Message);yield break;}
        ready(folder);
        progress(1);
        Debug.Log("CF_DESKTOP_VISUALS_READY "+digest);
    }

    static void Unpack(string zip,string folder,string digest,long length) {
        try {
            using(var file=File.OpenRead(zip))using(var sha=SHA256.Create()) {
                string actual=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
                if(file.Length!=length||actual!=digest)throw new InvalidDataException("Invalid visual archive checksum");
            }
            string prefix=folder+Path.DirectorySeparatorChar;
            using(var archive=ZipFile.OpenRead(zip))foreach(var entry in archive.Entries){
                string path=Path.GetFullPath(Path.Combine(folder,entry.FullName));
                if(!entry.FullName.StartsWith("Frontend/",StringComparison.Ordinal)||!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Invalid visual archive path");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                entry.ExtractToFile(path,true);
            }
            File.WriteAllText(Path.Combine(folder,"verified"),digest);
        } finally {File.Delete(zip);}
    }
}
}
