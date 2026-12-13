using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CastleFight;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

// Android release with immutable content and an optional rebuilt compatibility supplement.
public static class BuildAndroidRelease {
    public static void BuildUpdate(){PrepareContent();Build();}
    public static void PrepareContent(){
        BuildMobileContent.Restore();
        BuildNerubian033.Validate();
        const string output="Builds/CentaurAndroid028";
        Directory.CreateDirectory(output);
        var registry=JObject.Parse(File.ReadAllText("Assets/Centaur028/index.json"));
        var assets=registry.Properties().Select(p=>(string)p.Value).Concat(new[]{"Assets/Centaur028/index.json"}).Distinct().ToArray();
        var built=BuildPipeline.BuildAssetBundles(output,new[]{new AssetBundleBuild{assetBundleName="centaur-028",assetNames=assets}},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,BuildTarget.Android);
        if(!built)throw new Exception("Android supplement build failed");
        string source=output+"/centaur-028",hash;
        using(var stream=File.OpenRead(source))using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        const string content="Builds/ContentAndroid021";
        Directory.CreateDirectory(content);
        var catalog=JObject.Parse(File.ReadAllText("Assets/MobileBootstrap/content.json"));
        var bundle=((JArray)catalog["bundles"]).Single(b=>(string)b["name"]=="centaur-028");
        bundle["file"]=hash+".cfb";bundle["sha256"]=hash;bundle["size"]=new FileInfo(source).Length;
        bundle["url"]="https://github.com/boltongenry-ops/Castle-fight/releases/download/v0.33.0/"+hash+".cfb";
        File.Copy(source,content+"/"+hash+".cfb",true);
        foreach(var entry in registry.Properties()){
            var row=((JArray)catalog["resources"]).FirstOrDefault(r=>(string)r["key"]==entry.Name);
            if(row==null)((JArray)catalog["resources"]).Add(new JObject{["key"]=entry.Name,["asset"]=entry.Value.DeepClone(),["bundle"]="centaur-028"});
            else{row["asset"]=entry.Value.DeepClone();row["bundle"]="centaur-028";}
        }
        catalog["version"]="0.33.0";catalog["minimumPlayerVersion"]="0.33.0";
        if(!ContentCatalog031.Compatible(catalog,"0.33.0")||ContentCatalog031.Compatible(catalog,"0.32.1"))throw new Exception("Android content compatibility check failed");
        string url=(string)bundle["url"];
        if(ContentCatalog031.AssetUrl(catalog,bundle)!=url)throw new Exception("Supplement URL override failed");
        var unchanged=((JArray)catalog["bundles"]).First(b=>b["url"]==null);
        if(ContentCatalog031.AssetUrl(catalog,unchanged)!=(string)catalog["baseUrl"]+"/"+(string)unchanged["file"])throw new Exception("Legacy content URL fallback failed");
        bundle["url"]="http://example.invalid/content.cfb";
        if(ContentCatalog031.Compatible(catalog,"0.33.0"))throw new Exception("Insecure asset URL accepted");
        bundle["url"]=url;
        Debug.Log("CF_CONTENT_URL_PASS override=verified legacyFallback=verified http=rejected");
        File.WriteAllText(content+"/manifest.json",catalog.ToString());
        File.WriteAllText("Assets/MobileBootstrap/content.json",catalog.ToString());
        AssetDatabase.ImportAsset("Assets/MobileBootstrap/content.json",ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("CF_ANDROID_SUPPLEMENT_PASS version=0.33.0 sha256="+hash);
    }
    public static void Build()=>BuildSigned(null,0);
    public static void BuildUnity045()=>BuildSigned("0.45.0",42);
    public static void BuildBattleSocial0451()=>BuildSigned("0.45.1",43);
    public static void BuildMythic046()=>BuildSigned("0.46.0",44);
    public static void BuildFuneralChoir047()=>BuildSigned("0.47.0",47);
    public static void BuildAcquisition0471()=>BuildSigned("0.47.1",48);
    public static void BuildWinterFair0472()=>BuildSigned("0.47.2",49);
    public static void BuildCursedHorde048()=>BuildSigned("0.48.0",50);
    public static void BuildCursedHorde0481()=>BuildSigned("0.48.1",51);
    public static void BuildCursedHorde0482()=>BuildSigned("0.48.2",52);
    public static void BuildGroundMarch0483()=>BuildSigned("0.48.3",53);
    public static void BuildLastProtocol0484()=>BuildSigned("0.48.4",54);
    public static void BuildProtocolMarch0485()=>BuildSigned("0.48.5",55);
    public static void BuildAbyssTidePreview()=>BuildSigned("0.48.6",56);
    public static void BuildAbyssBalancePreview()=>BuildSigned("0.48.7",57);
    public static void BuildCommandDeskPreview()=>BuildSigned("0.49.0",63);
    public static void BuildAccountGuide0491()=>BuildSigned("0.49.1",64);
    public static void BuildMenu0492()=>BuildSigned("0.49.2",65);
    public static void BuildQuack0493()=>BuildSigned("0.49.3",66);
    public static void BuildQuack0494()=>BuildSigned("0.49.4",67);
    public static void BuildSocial0495()=>BuildSigned("0.49.5",68);
    public static void BuildQuack0496()=>BuildSigned("0.49.6",69);
    public static void BuildQuack0497()=>BuildSigned("0.49.7",70);
    public static void BuildQuack0498()=>BuildSigned("0.49.8",71);
    public static void BuildRitualBosses0499()=>BuildSigned("0.49.9",72);
    public static void BuildCastleFight050()=>BuildSigned("0.50.0",73);
    public static void BuildCastleFight0501()=>BuildSigned("0.50.1",74);
    public static void BuildChaosSealPreview()=>BuildSigned("0.50.2",75);
    public static void BuildCastleFight051()=>BuildSigned("0.51.0",76);
    public static void BuildCastleFight0511()=>BuildSigned("0.51.1",77);
    public static void BuildCastleFight0512()=>BuildSigned("0.51.2",78);
    public static void BuildCastleFight0513()=>BuildSigned("0.51.3",79);
    public static void BuildCastleFight0518()=>BuildSigned("0.51.8",84);
    public static void BuildCastleFight0519()=>BuildSigned("0.51.9",85);
    public static void BuildCastleFight052()=>BuildSigned("0.52.0",86);
    public static void BuildCastleFight0521()=>BuildSigned("0.52.1",87);
    public static void BuildCastleFight0522()=>BuildSigned("0.52.2",88);
    public static void BuildCastleFight0523()=>BuildSigned("0.52.3",89);
    public static void BuildCastleFight0524()=>BuildSigned("0.52.4",90);
    public static void BuildCastleFight0525()=>BuildSigned("0.52.5",91);
    public static void BuildCastleFight0526()=>BuildSigned("0.52.6",92);
    public static void BuildCastleFight0527()=>BuildSigned("0.52.7",93);
    public static void BuildCastleFight0528()=>BuildSigned("0.52.8",94);
    public static void BuildCastleFight053()=>BuildSigned("0.53.0",95);
    public static void BuildCastleFight0531()=>BuildSigned("0.53.1",96);
    public static void BuildCastleFight0532()=>BuildSigned("0.53.2",97);
    public static void BuildCastleFight0533()=>BuildSigned("0.53.3",98);
    public static void BuildCastleFight0534()=>BuildSigned("0.53.4",99);
    public static void BuildCastleFight0535()=>BuildSigned("0.53.5",100);
    public static void BuildCastleFight0536()=>BuildSigned("0.53.6",101);
    public static void BuildCastleFight0537()=>BuildSigned("0.53.7",102);
    public static void BuildCastleFight0538()=>BuildSigned("0.53.8",103);
    public static void BuildCastleFight0539()=>BuildSigned("0.53.9",104);
    public static void BuildCastleFight05310()=>BuildSigned("0.53.10",105);
    public static void BuildCastleFight05311()=>BuildSigned("0.53.11",106);
    public static void BuildCastleFight05313()=>BuildSigned("0.53.13",108);
    public static void BuildCastleFight05314()=>BuildSigned("0.53.14",109);
    public static void BuildCastleFight05315()=>BuildSigned("0.53.15",110);
    public static void BuildCastleFight05316()=>BuildSigned("0.53.16",111);
    public static void BuildCastleFight05317()=>BuildSigned("0.53.17",112);
    public static void BuildCastleFight05318()=>BuildSigned("0.53.18",113);
    public static void BuildCastleFight05319()=>BuildSigned("0.53.19",114);
    public static void BuildCastleFight05320()=>BuildSigned("0.53.20",115);
    public static void BuildCastleFight05312()=>BuildSigned("0.53.12",107);
    public static void BuildCastleFight0517()=>BuildSigned("0.51.7",83);
    public static void BuildCastleFight0516()=>BuildSigned("0.51.6",82);
    public static void BuildCastleFight0515()=>BuildSigned("0.51.5",81);
    public static void BuildCastleFight0514()=>BuildSigned("0.51.4",80);
    public static void BuildWinterFront0462()=>BuildSigned("0.46.2",46);
    public static void BuildWinterBoss0461()=>BuildSigned("0.46.1",45);
    public static void BuildSquad0442()=>BuildSigned("0.44.2",41);
    public static void BuildHelp0441()=>BuildSigned("0.44.1",40);
    public static void BuildClan044()=>BuildSigned("0.44.0",39);
    public static void BuildBlackHandPreview()=>BuildSigned("0.43.0",38);
    static void BuildSigned(string version,int code){
        string key=Environment.GetEnvironmentVariable("CF_KEYSTORE_PATH");
        string password=Environment.GetEnvironmentVariable("CF_KEYSTORE_PASSWORD");
        if(string.IsNullOrEmpty(key)||!File.Exists(key)||string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Set CF_KEYSTORE_PATH and CF_KEYSTORE_PASSWORD outside the repository.");
        string root=Environment.GetEnvironmentVariable("CF_ANDROID_TOOLS_ROOT")??Path.Combine(EditorApplication.applicationContentsPath,"PlaybackEngines/AndroidPlayer");
        AndroidExternalToolsSettings.jdkRootPath=Path.Combine(root,"OpenJDK");
        AndroidExternalToolsSettings.sdkRootPath=Path.Combine(root,"SDK");
        AndroidExternalToolsSettings.ndkRootPath=Path.Combine(root,"NDK");
        const string manifest="Builds/ContentAndroid021/manifest.json";
        if(!File.Exists(manifest)){
            Directory.CreateDirectory(Path.GetDirectoryName(manifest));
            File.Copy("Assets/MobileBootstrap/content.json",manifest);
        }
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.castlefight.unitymap");PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;PlayerSettings.allowedAutorotateToPortrait=false;PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;PlayerSettings.allowedAutorotateToLandscapeLeft=true;PlayerSettings.allowedAutorotateToLandscapeRight=true;
        bool custom=PlayerSettings.Android.useCustomKeystore;
        string oldKey=PlayerSettings.Android.keystoreName,oldAlias=PlayerSettings.Android.keyaliasName;
        try{
            PlayerSettings.Android.useCustomKeystore=true;
            PlayerSettings.Android.keystoreName=key;
            PlayerSettings.Android.keyaliasName=Environment.GetEnvironmentVariable("CF_KEY_ALIAS")??"androiddebugkey";
            PlayerSettings.Android.keystorePass=password;
            PlayerSettings.Android.keyaliasPass=password;
            if(version==null)BuildMobileContent.RebuildPlayer();
            else BuildMobileContent.RebuildPlayerForRelease(version,code);
        }finally{
            PlayerSettings.Android.keystorePass="";PlayerSettings.Android.keyaliasPass="";
            PlayerSettings.Android.useCustomKeystore=custom;
            PlayerSettings.Android.keystoreName=oldKey;PlayerSettings.Android.keyaliasName=oldAlias;
            AssetDatabase.SaveAssets();
        }
    }
}
