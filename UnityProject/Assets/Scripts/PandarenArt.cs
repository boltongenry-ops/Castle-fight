using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleFight {
internal static class PandarenArt {
    internal const int Race=14;
    internal const string Appearance="pandaren-authored";
    const string Folder="PandarenArt/";
    static readonly string[] actorIds={"hPBu","nP09","nP0A"};
    static readonly Dictionary<string,GameObject> models=new Dictionary<string,GameObject>(StringComparer.Ordinal);
    static readonly List<GltfImport> imports=new List<GltfImport>();
    static readonly List<Material> ownedMaterials=new List<Material>();
    static GameObject library;
    static Task loading;

    internal static bool Needed(int race)=>race==Race||race==12;

    internal static GameObject Model(string id) {
        if(id=="pS01")id="nP09";
        if(id=="pS02")id="nP0A";
        return id!=null&&models.TryGetValue(id,out var model)?model:null;
    }

    internal static IEnumerator Prepare() {
        var pending=loading??=Load();
        yield return new WaitUntil(()=>pending.IsCompleted);
        if(pending.IsFaulted)Debug.LogWarning("CF_PANDAREN_ART "+pending.Exception.GetBaseException().Message);
    }

    static async Task Load() {
        Shader surface=Resources.Load<Shader>(Folder+"Surface");
        Shader wards=Resources.Load<Shader>(Folder+"Wards");
        if((!surface||!wards)&&!Application.isMobilePlatform){
            string path=MobileContent.Media("Frontend/"+Folder+"shaders.windows");
            if(File.Exists(path)){
                var bundle=AssetBundle.LoadFromFile(path);
                if(bundle){
                    surface=bundle.LoadAsset<Shader>("surface");
                    wards=bundle.LoadAsset<Shader>("wards");
                    bundle.Unload(false);
                }
            }
        }
        if(!surface||!wards||!surface.isSupported||!wards.isSupported)return;

        library=new GameObject("Pandaren art templates");
        library.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(library);
        foreach(string id in actorIds){
            var data=Read(id);
            if(data==null)continue;
            try {await Import(id,data,surface,wards);}
            catch(Exception error){Debug.LogWarning("CF_PANDAREN_ART "+id+" "+error.Message);}
        }
    }

    static byte[] Read(string id) {
        var asset=Resources.Load<TextAsset>(Folder+id);
        if(asset){var bytes=asset.bytes;Resources.UnloadAsset(asset);return bytes;}
        if(Application.isMobilePlatform)return null;
        string path=MobileContent.Media("Frontend/"+Folder+id+".bytes");
        return File.Exists(path)?File.ReadAllBytes(path):null;
    }

    static async Task Import(string id,byte[] data,Shader surface,Shader wards) {
        var importer=new GltfImport();
        var materials=new List<Material>();
        var root=new GameObject("Pandaren "+id);
        root.transform.SetParent(library.transform,false);
        var animated=new GameObject("Rig");
        animated.transform.SetParent(root.transform,false);
        try{
            if(!await importer.LoadGltfBinary(data,importSettings:new ImportSettings{
                AnimationMethod=AnimationMethod.Legacy,GenerateMipMaps=true,AnisotropicFilterLevel=2}))
                throw new InvalidDataException("GLB import failed");
            var specs=JObject.Parse(Encoding.UTF8.GetString(data,20,BitConverter.ToInt32(data,12)))["materials"];
            foreach(var spec in specs){
                string name=(string)spec["name"]??"";
                materials.Add(name=="Jade FX material placeholder"?Ward(wards,id):Surface(surface,importer,spec,name,id));
            }
            int vfx=0;
            bool builder=id=="hPBu";
            var instantiator=new GameObjectInstantiator(importer,animated.transform,
                settings:new InstantiationSettings{SceneObjectCreation=SceneObjectCreation.Never});
            instantiator.MeshAdded+=(meshObject,_,__,meshResult,___,____,_____,______)=>{
                var renderer=meshObject.GetComponent<Renderer>();
                if(!renderer)return;
                var slots=new Material[meshResult.materialIndices.Length];
                for(int i=0;i<slots.Length;i++){
                    slots[i]=materials[meshResult.materialIndices[i]];
                    if(slots[i].shader==wards&&renderer is SkinnedMeshRenderer)vfx++;
                }
                renderer.sharedMaterials=slots;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                if(renderer is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=false;
            };
            if(!await importer.InstantiateMainSceneAsync(instantiator))
                throw new InvalidDataException("GLB scene is empty");
            if(!builder&&vfx!=1)throw new InvalidDataException("Expected one combined skinned ward mesh, got "+vfx);
            var clips=importer.GetAnimationClips();
            if(clips==null||new[]{"Stand","Walk","Attack","Death"}.Any(prefix=>!clips.Any(c=>c.name.StartsWith(prefix,StringComparison.Ordinal)))||
                builder&&!clips.Any(c=>c.name=="Stand Work"))throw new InvalidDataException("Missing actor animation");

            float factor=builder?1.11f:1.53f;
            root.transform.localScale=Vector3.one*factor;
            var view=root.AddComponent<PcModel>();
            view.raw=id;view.appearanceKey=Appearance;view.reforged=true;
            view.animatedRoot=animated;view.clips=clips;
            view.godotHeight=(id=="nP0A"?1.72f:1.62f)*factor;
            imports.Add(importer);
            ownedMaterials.AddRange(materials);
            models.Add(id,root);
            Debug.Log("CF_PANDAREN_HD_READY "+id+" clips="+clips.Length+" wards="+vfx);
        }catch{
            UnityEngine.Object.Destroy(root);
            foreach(var material in materials)UnityEngine.Object.Destroy(material);
            importer.Dispose();
            throw;
        }
    }

    static Material Surface(Shader shader,GltfImport importer,JToken spec,string name,string id) {
        var pbr=spec["pbrMetallicRoughness"];
        var result=new Material(shader){name=name};
        Texture TextureOf(JToken tok)=>tok?["index"] is JToken index?importer.GetTexture((int)index):null;
        var diffuse=TextureOf(pbr?["baseColorTexture"]);
        var normal=TextureOf(spec["normalTexture"]);
        var orm=TextureOf(pbr?["metallicRoughnessTexture"]);
        var emission=TextureOf(spec["emissiveTexture"]);
        result.mainTexture=diffuse?diffuse:Texture2D.whiteTexture;
        result.SetColor("_Tint",ReadColor(pbr?["baseColorFactor"],Color.white));
        result.SetFloat("_Metal",(float?)pbr?["metallicFactor"]??1);
        result.SetFloat("_Rough",(float?)pbr?["roughnessFactor"]??1);
        result.SetFloat("_Cutoff",(float?)spec["alphaCutoff"]??.014f);
        if(normal){result.SetTexture("_NormalMap",normal);result.SetFloat("_HasNormal",1);}
        if(orm){result.SetTexture("_ORMMap",orm);result.SetFloat("_HasORM",1);}
        if(emission){result.SetTexture("_EmissionMap",emission);result.SetColor("_EmissionTint",ReadColor(spec["emissiveFactor"],Color.black)*.35f);}
        if(name.Contains("jade finish"))result.SetFloat("_Jade",id=="nP0A"?1:.9f);
        if(name.Contains("breathing jade engravings"))result.SetFloat("_Runes",.72f);
        return result;
    }

    static Color ReadColor(JToken channel,Color fallback)=>channel is JArray values&&values.Count>=3?
        new Color((float)values[0],(float)values[1],(float)values[2],values.Count>3?(float)values[3]:1):fallback;

    static Material Ward(Shader shader,string id) {
        bool warden=id=="nP0A";
        var mat=new Material(shader){name="Pandaren jade ward"};
        mat.SetFloat("_Crests",warden?2:1);
        mat.SetFloat("_Power",warden?1.25f:.98f);
        mat.SetFloat("_Rate",warden?3.59f:2.96f);
        return mat;
    }

    internal static void Release() {
        if(loading==null||!loading.IsCompleted)return;
        if(library)UnityEngine.Object.Destroy(library);
        foreach(var mat in ownedMaterials)UnityEngine.Object.Destroy(mat);
        foreach(var importer in imports)importer.Dispose();
        ownedMaterials.Clear();imports.Clear();models.Clear();
        library=null;loading=null;
    }
}
}
