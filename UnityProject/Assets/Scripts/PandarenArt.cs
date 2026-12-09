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
    internal const int CentaurRace=15;
    internal const string Appearance="pandaren-authored";
    internal const string CentaurAppearance="centaur-authored";
    const string Folder="PandarenArt/";
    static readonly string[] actorIds={"hPBu","nP01","nP02","nP03","nP04","nP09","nP0A","nP0B","nP0C"};
    static readonly string[] centaurIds={"cBld","cU03","cU06","cU13","cU16"};
    static readonly Dictionary<string,GameObject> models=new Dictionary<string,GameObject>(StringComparer.Ordinal);
    static readonly Dictionary<string,Texture2D> flyingIcons=new Dictionary<string,Texture2D>(StringComparer.Ordinal);
    static readonly List<GltfImport> imports=new List<GltfImport>();
    static readonly List<Material> ownedMaterials=new List<Material>();
    static GameObject library;
    static Task loading,centaurLoading;

    internal static bool Needed(int race)=>race==Race||race==12;

    internal static GameObject Model(string id) {
        return id!=null&&models.TryGetValue(id,out var model)?model:null;
    }

    internal static Texture2D FlyingIcon(string id) {
        if(string.IsNullOrEmpty(id))return null;
        if(flyingIcons.TryGetValue(id,out var cached))return cached;
        var res=Resources.Load<Texture2D>("FlyingIcons/"+id);
        if(res){flyingIcons[id]=res;return res;}
        if(!Application.isMobilePlatform){
            string path=MobileContent.Media("Frontend/FlyingIcons/"+id+".png");
            if(File.Exists(path)){
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){name="FlyingIcon "+id,wrapMode=TextureWrapMode.Clamp};
                if(tex.LoadImage(File.ReadAllBytes(path),true)){flyingIcons[id]=tex;return tex;}
                UnityEngine.Object.Destroy(tex);
            }
        }
        flyingIcons[id]=null;
        return null;
    }

    internal static GameObject Fighter(string producer)=>Model(producer switch {
        "pB01"=>"nP01", "pB02"=>"nP02", "pA01"=>"nP03", "pA02"=>"nP04", "pS01"=>"nP09", "pS02"=>"nP0A", "pW01"=>"nP0B", "pW02"=>"nP0C", _=>producer
    });

    internal static GameObject CentaurFighter(string producer)=>Model(producer switch {
        "c003"=>"cU03", "c013"=>"cU13", "c006"=>"cU06", "c016"=>"cU16", _=>null
    });

    internal static IEnumerator PrepareRaces(int player,int opponent=-1) {
        if(Needed(player)||Needed(opponent))yield return WaitForArt(loading??=Load(actorIds));
        if(player is CentaurRace or 12||opponent is CentaurRace or 12)
            yield return WaitForArt(centaurLoading??=Load(centaurIds));
    }

    static IEnumerator WaitForArt(Task pending) {
        yield return new WaitUntil(()=>pending.IsCompleted);
        if(pending.IsFaulted)Debug.LogWarning("CF_RACE_ART "+pending.Exception.GetBaseException().Message);
    }

    static async Task Load(string[] ids) {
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

        if(!library){
            library=new GameObject("Authored race art templates");
            library.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(library);
        }
        foreach(string id in ids){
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
        bool centaur=id.StartsWith("c",StringComparison.Ordinal);
        var root=new GameObject((centaur?"Centaur ":"Pandaren ")+id);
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
            bool builder=id is "hPBu" or "cBld";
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
                if(renderer is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=id is "nP0B" or "nP0C" or "cU03" or "cU13";
            };
            if(!await importer.InstantiateMainSceneAsync(instantiator))
                throw new InvalidDataException("GLB scene is empty");
            if((id is "nP09" or "nP0A")&&vfx!=1)throw new InvalidDataException("Expected one combined skinned ward mesh, got "+vfx);
            var clips=importer.GetAnimationClips();
            if(clips==null||new[]{"Stand","Walk","Attack","Death"}.Any(prefix=>!clips.Any(c=>c.name.StartsWith(prefix,StringComparison.Ordinal)))||
                builder&&!clips.Any(c=>c.name=="Stand Work"))throw new InvalidDataException("Missing actor animation");

            float factor=id switch {"cU03"=>1f,"cU13"=>1.12f,"nP0B"=>1.25f,"nP0C"=>1.45f,"hPBu"=>1.11f,"nP01"=>1.46f,_=>centaur?1f:1.53f};
            root.transform.localScale=Vector3.one*factor;
            var view=root.AddComponent<PcModel>();
            view.raw=id;view.appearanceKey=centaur?CentaurAppearance:Appearance;view.reforged=true;
            view.animatedRoot=animated;view.clips=clips;
            view.godotHeight=id switch {"cBld"=>3.05f,"cU03"=>3.8f,"cU06"=>3.8f,"cU13"=>4.2f,"cU16"=>4.05f,
                "nP0B"=>3.2f,"nP0C"=>3.6f,"nP0A"=>1.72f*factor,_=>1.62f*factor};
            imports.Add(importer);
            ownedMaterials.AddRange(materials);
            models.Add(id,root);
            Debug.Log((centaur?"CF_CENTAUR_HD_READY ":"CF_PANDAREN_HD_READY ")+id+" clips="+clips.Length+" wards="+vfx);
        }catch{
            UnityEngine.Object.Destroy(root);
            foreach(var material in materials)UnityEngine.Object.Destroy(material);
            importer.Dispose();
            throw;
        }
    }

    static Material Surface(Shader shader,GltfImport importer,JToken spec,string name,string id) {
        var pbr=spec["pbrMetallicRoughness"];
        Texture TextureOf(JToken tok)=>tok?["index"] is JToken index?importer.GetTexture((int)index):null;
        var diffuse=TextureOf(pbr?["baseColorTexture"]);
        if(string.Equals((string)spec["alphaMode"],"BLEND",StringComparison.OrdinalIgnoreCase)){
            var blendShader=Shader.Find("Sprites/Default")??shader;
            var soft=new Material(blendShader){name=name,mainTexture=diffuse?diffuse:Texture2D.whiteTexture};
            var baseCol=ReadColor(pbr?["baseColorFactor"],Color.white);
            if(id is "nP0B" or "nP0C")
                baseCol=id=="nP0C"?new Color(.56f,.90f,1f,.52f):new Color(.46f,.76f,1f,.46f);
            else baseCol.a=Mathf.Clamp(baseCol.a,.35f,.72f);
            soft.color=baseCol;
            soft.renderQueue=3000;
            return soft;
        }
        var result=new Material(shader){name=name};
        var normal=TextureOf(spec["normalTexture"]);
        var orm=TextureOf(pbr?["metallicRoughnessTexture"]);
        var emission=TextureOf(spec["emissiveTexture"]);
        result.mainTexture=diffuse?diffuse:Texture2D.whiteTexture;
        result.SetColor("_Tint",ReadColor(pbr?["baseColorFactor"],Color.white));
        result.SetFloat("_Metal",(float?)pbr?["metallicFactor"]??1);
        result.SetFloat("_Rough",(float?)pbr?["roughnessFactor"]??1);
        bool corpseSubmesh=name.IndexOf("Corpse",StringComparison.OrdinalIgnoreCase)>=0;
        result.SetFloat("_Cutoff",corpseSubmesh?2f:((float?)spec["alphaCutoff"]??.014f));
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
        if((loading==null&&centaurLoading==null)||loading?.IsCompleted==false||centaurLoading?.IsCompleted==false)return;
        if(library)UnityEngine.Object.Destroy(library);
        foreach(var mat in ownedMaterials)UnityEngine.Object.Destroy(mat);
        foreach(var importer in imports)importer.Dispose();
        ownedMaterials.Clear();imports.Clear();models.Clear();
        library=null;loading=null;centaurLoading=null;
    }
}
}
