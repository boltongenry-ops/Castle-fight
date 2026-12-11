using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GLTFast;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
internal static class BlackHandArt {
    static readonly string[] names={"Footman","Sergeant","Captain","SiegeEngine","Crossbow","HeavyCrossbow","Warlock","Pikeman","Halberdier","Inquisitor","Headsman"};
    static readonly int[][] roleIndices={new[]{0},new[]{1},new[]{2},new[]{11,12,13,14},new[]{3},new[]{4},new[]{9},new[]{5},new[]{6},new[]{10},new[]{7,8}};
    static readonly GameObject[,] fighters=new GameObject[15,2];
    static readonly GameObject[,] legionFighters=new GameObject[15,2];
    static readonly string[] legionNames={"Infantry","Captain","Captain","Archer","Archer","Knight","Knight","Hydra","HydraElite","Cleric","Cleric","Golem","Venom","Fire","Curse"};
    static readonly List<GltfImport> imports=new List<GltfImport>();
    static GameObject library;
    static GameObject ashWorker;
    internal const string WorkerAppearance="ash-clan-worker";
    internal static bool Ready {get;private set;}
    internal static bool LegionReady {get;private set;}
    internal static string LegionName(int row)=>row>=0&&row<legionNames.Length?legionNames[row]:null;
    internal static bool EliteRole(int role)=>role is 2 or 4 or 6 or 8 or 10;
    public static GameObject Fighter(int row,int team,bool legion=false)=>row>=0&&row<fighters.GetLength(0)?(legion?legionFighters:fighters)[row,team]:null;
    public static IEnumerator Open(Shader hdShader) {
        if(library){while(!Ready)yield return null;yield break;}
        library=new GameObject("Black Legion model templates");
        library.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(library);
        var legionShader=hdShader?hdShader:Shader.Find("CastleFight/NativeUnit");
        if(ReadAsset("AshWorker") is byte[] worker){
            var job=PcGame.ImportRitualActor(worker,"h00C","Ashen Seal Worker",1.06f,1.88f,0,
                false,mipmaps:true,singleAnimationRoot:true);
            while(!job.IsCompleted)yield return null;
            if(job.IsFaulted)Debug.LogWarning("CF_ASH_WORKER "+job.Exception.GetBaseException().Message);
            else{
                var actor=job.Result;
                ashWorker=actor.Item1;
                var holder=ashWorker.transform.parent.gameObject;
                ashWorker.transform.SetParent(library.transform,false);
                UnityEngine.Object.Destroy(holder);
                var view=ashWorker.GetComponent<PcModel>();
                view.appearanceKey=WorkerAppearance;
                view.reforged=true;
                imports.Add(actor.Item2);
            }
        }
        for(int row=0;row<names.Length;row++){
            byte[] data=ReadAsset(names[row]);
            if(data==null)continue;
            var task=Import(row,data);while(!task.IsCompleted)yield return null;
            if(task.IsFaulted)Debug.LogWarning("Black Legion "+names[row]+": "+task.Exception.GetBaseException().Message);
        }
        foreach(string name in legionNames.Where(name=>name!=null&&name!="Golem").Distinct()){
            if(name=="Captain"&&previewCaptain!=null){
                while(!previewCaptain.IsCompleted)yield return null;
                if(previewCaptain.IsCompletedSuccessfully&&legionFighters[2,0])continue;
            }
            byte[] data=ReadAsset("Legion/"+name);
            if(data==null)continue;
            var task=ImportLegion(name,data,Enumerable.Range(0,legionNames.Length).Where(i=>legionNames[i]==name).ToArray(),legionShader);
            while(!task.IsCompleted)yield return null;
            if(task.IsFaulted)Debug.LogWarning("Yalorol "+name+": "+task.Exception.GetBaseException().Message);
        }
        byte[] golem=ReadAsset("Legion/Golem");
        if(golem!=null){
            var roles=Enumerable.Range(11,4).Where(i=>!legionFighters[i,0]||!legionFighters[i,1]).ToArray();
            var task=ImportLegion("Golem",golem,roles,legionShader);while(!task.IsCompleted)yield return null;
            if(task.IsFaulted)Debug.LogWarning("Yalorol Golem: "+task.Exception.GetBaseException().Message);
        }
        LegionReady=Enumerable.Range(0,legionNames.Length).All(row=>legionNames[row]==null||legionFighters[row,0]&&legionFighters[row,1]);
        yield return BlackHandBuildings.Open(library.transform);
        Ready=true;
    }

    static Task previewCaptain;
    internal static Task PrepareCaptain(Shader shader){
        if(!shader||legionFighters[2,0])return Task.CompletedTask;
        if(previewCaptain!=null)return previewCaptain;
        byte[] data=ReadAsset("Legion/Captain");
        if(data==null)return Task.CompletedTask;
        if(!builderLibrary){
            builderLibrary=new GameObject("Black Hand menu templates");
            builderLibrary.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(builderLibrary);
        }
        return previewCaptain=ImportLegion("Captain",data,new[]{1,2},shader,builderLibrary.transform);
    }
    static async Task ImportLegion(string name,byte[] data,int[] roles,Shader shader,Transform menuParent=null) {
        var json=JObject.Parse(System.Text.Encoding.UTF8.GetString(data,20,BitConverter.ToInt32(data,12)));
        var profile=json["extras"]["legionAppearance"];
        var elitePalette=json["extras"]["elitePalette"] as JObject;
        var eliteGlow=json["extras"]["eliteGlow"] as JObject;
        bool ashFinish=(bool?)json["extras"]["ashFinish"]==true;
        string key="yalorol-"+name+"_ref";
        var importer=new GltfImport();
        if(!await importer.LoadGltfBinary(data,importSettings:new ImportSettings{AnimationMethod=AnimationMethod.Legacy,GenerateMipMaps=true})){
            importer.Dispose();throw new InvalidDataException("GLB");
        }
        imports.Add(importer);
        var clips=importer.GetAnimationClips();
        if(!new[]{"Stand","Walk","Attack","Death"}.All(p=>clips.Any(c=>c.name.StartsWith(p,StringComparison.Ordinal))))
            throw new InvalidDataException("Missing battle animation");
        if(!shader)throw new InvalidDataException("Missing unit shader");
        var primitives=(JArray)json["meshes"][0]["primitives"];
        NativeAppearance.AddOptionalProfiles(new JObject{[key]=profile.DeepClone()}.ToString());
        Texture2D Texture(JToken token)=>token==null?null:importer.GetTexture(token is JObject?(int)token["index"]:(int)token);
        for(int team=0;team<2;team++){
            Material[] MakeMaterials(bool elite)=>primitives.Select(p=>{
                int slot=(int)p["material"];
                var src=json["materials"][slot];var pbr=src["pbrMetallicRoughness"];
                var albedo=elite?elitePalette?[slot.ToString()]:null;
                var mat=new Material(shader){name=name,mainTexture=Texture(albedo??pbr?["baseColorTexture"])};
                var normal=Texture(src["normalTexture"]);if(normal&&mat.HasProperty("_NormalMap")){mat.SetTexture("_NormalMap",normal);mat.SetFloat("_HasNormal",1);}
                var orm=Texture(pbr?["metallicRoughnessTexture"]);if(orm&&mat.HasProperty("_ORMMap")){mat.SetTexture("_ORMMap",orm);mat.SetFloat("_HasORM",1);}
                var emission=elite?eliteGlow?[slot.ToString()]:null;
                var glow=Texture(emission??src["emissiveTexture"]);if(glow&&mat.HasProperty("_EmissionMap"))mat.SetTexture("_EmissionMap",glow);
                var mask=Texture(src["extras"]?["teamColorMask"]);if(mask&&mat.HasProperty("_TeamMask"))mat.SetTexture("_TeamMask",mask);
                if(ashFinish&&mat.HasProperty("_Unlit"))mat.SetFloat("_Unlit",elite?.57f:.42f);
                mat.SetColor("_TeamColor",team==0?new Color(.14f,.38f,.94f):new Color(.86f,.10f,.07f));
                mat.SetFloat("_Cutoff",(float?)src["alphaCutoff"]??.001f);
                mat.renderQueue=2450;
                return mat;
            }).ToArray();
            var materials=roles.Any(role=>!EliteRole(role))?MakeMaterials(false):null;
            var eliteMaterials=roles.Any(EliteRole)?MakeMaterials(true):null;
            foreach(int role in roles){
                var root=new GameObject("Yalorol "+name+" "+role+" "+team);
                root.transform.SetParent(menuParent?menuParent:library.transform,false);
                var model=new GameObject("Model");model.transform.SetParent(root.transform,false);
                if(!await importer.InstantiateMainSceneAsync(model.transform))throw new InvalidDataException("mesh");
                var skin=model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                var paints=EliteRole(role)?eliteMaterials:materials;
                if(skin.sharedMesh.subMeshCount!=paints.Length)throw new InvalidDataException("Surface count mismatch");
                skin.sharedMaterials=paints;skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if(role is 1 or 2)model.transform.localScale=Vector3.one*(role==1?1.02f:1.08f);
                else if(role is 3 or 4)model.transform.localScale=Vector3.one*(role==3?1.16f:1.22f);
                else if(role is 5 or 6)model.transform.localScale=Vector3.one*(role==5?.78f:.82f);
                else if(role is 7 or 8){
                    model.transform.localScale=Vector3.one*(role==7?.43f:.53f);
                    skin.updateWhenOffscreen=true;
                }
                else if(role is 9 or 10)model.transform.localScale=Vector3.one*(role==9?.84f:.88f);
                if(role>=11){
                    model.transform.localScale=Vector3.one*(role==11?.63f:name=="Golem"?.79f:.49f);
                    if(role>=12){
                        var hand=skin.bones.FirstOrDefault(bone=>bone&&bone.name=="bone_hand_right");
                        var socket=new GameObject("Elemental aura").transform;
                        socket.SetParent(hand?hand:model.transform,false);
                        if(!hand)socket.localPosition=Vector3.up*2.35f;
                        MountAmmoFx(model.transform,role,socket);
                    }
                }
                var view=root.AddComponent<PcModel>();
                view.raw="bU"+role.ToString("00");view.appearanceKey=key;view.reforged=true;
                view.animatedRoot=model;view.clips=clips;
                if(ashFinish&&role<11&&role is not (7 or 8)){
                    var flame=EliteRole(role)?BlackHandUi.EliteFlame():null;
                    AshWeaponFire.Mount(model,name,role,flame?flame:BlackHandUi.WeaponFlame(),flame!=null);
                    if(role==2)AshWeaponFire.MountVisor(model,BlackHandUi.MarshalVisor());
                }
                legionFighters[role,team]=root;
            }
        }
        Debug.Log("CF_YALOROL_IMPORTED "+name+" roles="+string.Join(",",roles));
    }
    static GameObject builderLibrary;
    static readonly GameObject[] builders=new GameObject[2];
    internal static GameObject Builder(GameObject human,int team) {
        if(ashWorker)return ashWorker;
        if(builders[team])return builders[team];
        var texture=BlackHandUi.BuilderSkin();
        if(!human||!texture)return human;
        if(!builderLibrary){
            builderLibrary=new GameObject("Black Hand builder templates");
            builderLibrary.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(builderLibrary);
        }
        var builder=UnityEngine.Object.Instantiate(human,builderLibrary.transform,false);
        builder.name="Black Hand Builder "+team;
        foreach(var skin in builder.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var materials=skin.sharedMaterials;
            for(int i=0;i<materials.Length;i++){
                var material=new Material(materials[i]);
                material.mainTexture=texture;
                if(material.HasProperty("_TeamColor"))material.SetColor("_TeamColor",new Color(.065f,.06f,.055f));
                if(material.HasProperty("_HDPresent"))material.SetFloat("_HDPresent",0);
                materials[i]=material;
            }
            skin.sharedMaterials=materials;
        }
        builders[team]=builder;
        return builder;
    }

    internal static byte[] ReadAsset(string key) {
        var asset=Resources.Load<TextAsset>("BlackHand/"+key);
        if(asset) {
            byte[] bytes=asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }
        if(Application.isMobilePlatform)return null;
        string relative="Frontend/BlackHand/"+key+".bytes";
        string installed=Path.Combine(Application.streamingAssetsPath,relative);
        string path=key.StartsWith("Legion/",StringComparison.Ordinal)&&File.Exists(installed)
            ?installed:MobileContent.Media(relative);
        return File.Exists(path)?File.ReadAllBytes(path):null;
    }
    internal static Shader SurfaceShader() {
        if(Application.isMobilePlatform) {
            var mobile=Resources.Load<Shader>("BlackHand/ClanSurface");
            if(mobile)return mobile;
        }
        return Shader.Find("Standard")??Shader.Find("Unlit/Texture");
    }

    static readonly Material[] ammoMaterials=new Material[2];

    static Material AmmoMaterial(bool bubble) {
        int slot=bubble?1:0;
        if(ammoMaterials[slot])return ammoMaterials[slot];
        const int size=32;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            float radius=new Vector2((x+.5f)/16-1,(y+.5f)/16-1).magnitude;
            float alpha=bubble?Mathf.Clamp01(1-Mathf.Abs(radius-.72f)*6)+.22f*Mathf.Clamp01(1-radius):
                Mathf.Pow(Mathf.Clamp01(1-radius),1.3f);
            texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(alpha)));
        }
        texture.Apply(true,true);
        return ammoMaterials[slot]=new Material(Shader.Find("Sprites/Default")){mainTexture=texture};
    }

    static void MountAmmoFx(Transform model,int role,Transform anchor=null) {
        // Object01 is the socket at the end of Arm1/Arm2/Arm3 on the siege rig.
        var socket=anchor?anchor:model.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Object01");
        bool venom=role==12, fire=role==13;
        for(int layer=0;layer<2;layer++){
            bool accent=layer==1;
            var obj=new GameObject(accent?"Ammunition motes":"Ammunition plume");
            obj.transform.SetParent(socket,false);
            var ps=obj.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=true;main.prewarm=true;main.maxParticles=accent?8:18;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.scalingMode=ParticleSystemScalingMode.Hierarchy;
            main.startLifetime=accent?.75f:venom?1.15f:fire?.75f:1.35f;main.startSpeed=0;
            main.startSize=accent?(fire?.04f:.09f):(fire?.26f:venom?.32f:.46f)*(anchor?1.45f:1f);
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=anchor?.42f:.075f;
            var emit=ps.emission;emit.rateOverTime=accent?7:16;
            var drift=ps.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;
            drift.x=new ParticleSystem.MinMaxCurve(-.12f,.12f);
            drift.y=new ParticleSystem.MinMaxCurve(accent?.55f:.38f,fire?1.3f:.78f);
            drift.z=new ParticleSystem.MinMaxCurve(-.12f,.12f);
            if(!venom&&!fire){
                drift.orbitalY=.75f;
                var expand=ps.sizeOverLifetime;expand.enabled=true;
                expand.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.35f),new Keyframe(1,1)));
            }
            var tint=ps.colorOverLifetime;tint.enabled=true;
            var gradient=new Gradient();
            Color start=venom?new Color(.72f,1,.12f):fire?new Color(1,.94f,.28f):new Color(.67f,.26f,1);
            Color end=venom?new Color(.16f,.52f,.03f):fire?new Color(1,.19f,.015f):new Color(.075f,.025f,.11f);
            gradient.SetKeys(new[]{new GradientColorKey(start,0),new GradientColorKey(end,.72f)},
                new[]{new GradientAlphaKey(.88f,0),new GradientAlphaKey(.8f,.42f),new GradientAlphaKey(0,1)});
            tint.color=gradient;
            var renderer=obj.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=AmmoMaterial(venom&&accent);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
    }

    static async Task Import(int row,byte[] data) {
        var importer=new GltfImport();
        if(!await importer.LoadGltfBinary(data,importSettings:new ImportSettings{AnimationMethod=AnimationMethod.Legacy})){
            importer.Dispose();throw new InvalidDataException("GLB");
        }
        imports.Add(importer);
        var json=Newtonsoft.Json.Linq.JObject.Parse(System.Text.Encoding.UTF8.GetString(data,20,BitConverter.ToInt32(data,12)));
        var slots=json["meshes"][0]["primitives"].Select(primitive=>(int)json["materials"][(int)primitive["material"]]["pbrMetallicRoughness"]["baseColorTexture"]["index"]).ToArray();
        var palette=new Dictionary<(int,int),Material>();
        var shader=SurfaceShader();
        foreach(int role in roleIndices[row])for(int team=0;team<2;team++){
            var root=new GameObject("Black Legion "+names[row]+" "+team);
            root.transform.SetParent(library.transform,false);
            var model=new GameObject("Model");
            model.transform.SetParent(root.transform,false);
            // The GLB's Facing node already aligns the rig with PcModel.Face.
            if(!await importer.InstantiateMainSceneAsync(model.transform))throw new InvalidDataException("mesh");
            float scale = role >= 11 ? 3.0f : role == 6 ? 4.2f : role == 5 ? 3.7f : role == 8 ? 1.12f : 1f;
            model.transform.localScale = Vector3.one * scale;
            var view=root.AddComponent<PcModel>();
            view.raw="bU"+role.ToString("00");view.appearanceKey="blackhand";
            view.animatedRoot=model;view.clips=importer.GetAnimationClips();
            int primitiveIndex=0;
            foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                var materials=skin.sharedMaterials;
                for(int k=0;k<materials.Length;k++){
                    int index=slots[primitiveIndex++];
                    if(!palette.TryGetValue((team,index),out var material)){
                    material=new Material(shader){name=names[row]+" "+index,mainTexture=importer.GetTexture(index)};
                    material.color=index==1?(team==0?new Color(.73f,.79f,.98f):new Color(.99f,.74f,.69f)):Color.white;
                    palette[(team,index)]=material;
                    }
                    materials[k]=material;
                }
                skin.sharedMaterials=materials;
            }
            if(primitiveIndex!=slots.Length)throw new InvalidDataException("Submesh count mismatch");
            if(!view.clips.Any(c=>c.name=="Death")||!model.GetComponentInChildren<SkinnedMeshRenderer>(true))throw new InvalidDataException("rig or death animation");
            if(role>=12 && role<=14)MountAmmoFx(model.transform,role);
            fighters[role,team]=root;
        }
    }
}
}
