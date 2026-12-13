using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using BlendMode=UnityEngine.Rendering.BlendMode;

namespace CastleFight {
public sealed partial class PcGame {
    JObject factionPaintIndex;
    bool factionPaintIndexRead;
    JObject architecturePaintIndex;
    bool architecturePaintIndexRead;
    JObject trialPaintIndex;
    bool trialPaintIndexRead;
    Vector2[] hydraUvs;
    int hydraUvReferenceCount;
    bool hydraUvsRead;
    readonly Dictionary<Mesh,Mesh> hydraMeshes=new Dictionary<Mesh,Mesh>();
    readonly Dictionary<(Material,string),Material> factionPaintMaterials=new Dictionary<(Material,string),Material>();

    JObject FactionPaintIndex(){
        if(factionPaintIndexRead)return factionPaintIndex;
        factionPaintIndexRead=true;
        return factionPaintIndex=ReadMaterialIndex("FactionPaint");
    }

    JObject ArchitecturePaintIndex(){
        if(architecturePaintIndexRead)return architecturePaintIndex;
        architecturePaintIndexRead=true;
        return architecturePaintIndex=ReadMaterialIndex("ArchitecturePaint");
    }

    static JObject ReadMaterialIndex(string folder){
        var index=Resources.Load<TextAsset>(folder+"/index");
        string json=null;
        if(index){json=index.text;Resources.UnloadAsset(index);}
        else if(!Application.isMobilePlatform){
            string path=MobileContent.Media("Frontend/"+folder+"/index.json");
            if(System.IO.File.Exists(path))json=System.IO.File.ReadAllText(path);
        }
        if(json!=null)try{return JObject.Parse(json);}
        catch(Newtonsoft.Json.JsonException error){Debug.LogWarning("CF_MATERIAL_INDEX "+folder+" "+error.Message);}
        return null;
    }

    void DressFactionPaint(PcModel view,int owner,bool builder=false){
        if(!view||string.IsNullOrEmpty(view.raw))return;
        int race=BattleOwnerRace(owner);
        string key=builder&&race==BlackHand.Race?"blackhand-builder":view.raw;
        if(FactionPaintIndex()?[key] is JObject entries)DressMaterialPaint(view,key,entries,"FactionPaint");
    }

    void DressBuildingPaint(PcModel view,int owner,string building){
        if(!view||string.IsNullOrEmpty(building))return;
        var index=ArchitecturePaintIndex();
        string key=building=="h008"&&view.appearanceKey=="blackhand"?"blackhand-chest":building;
        bool painted=(index?[key]??index?[view.raw]) is JObject entries&&DressMaterialPaint(view,key,entries,"ArchitecturePaint");
        if(!painted)DressFactionPaint(view,owner);
        if(!view.reforged&&view.raw is ("h04M" or "h055" or "h04B"))RestoreClassicStructure(view);
    }

    void RestoreClassicStructure(PcModel view){
        if(!view.animatedRoot)return;
        var skin=view.animatedRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(!skin||!skin.sharedMesh)return;
        var mats=skin.sharedMaterials;
        if(view.raw=="h04M"){
            // NativeUnit clips *after* multiplying the 40% ghost tint. Compare
            // against a tint-scaled mask threshold, leaving translucency intact.
            for(int i=0;i<mats.Length;i++){
                var src=mats[i];
                if(!src||!src.HasProperty("_Tint")||!src.HasProperty("_Cutoff"))continue;
                float a=src.GetColor("_Tint").a,cut=src.GetFloat("_Cutoff");
                if(a<=0||cut<=a||cut>1)continue;
                var cache=(src,"h04M/mask");
                if(!factionPaintMaterials.TryGetValue(cache,out var mask)){
                    mask=new Material(src){name=src.name};
                    mask.SetFloat("_Cutoff",cut*a);
                    factionPaintMaterials.Add(cache,mask);
                }
                mats[i]=mask;
            }
        }else{
            // The legacy Necropolis export keeps one additive overlay per wall,
            // but omits its base layer. Match the exact mesh, not other upgrades.
            int wall=view.raw=="h055"?9:2,trim=view.raw=="h055"?1:3;
            var appearance=view.animatedRoot.GetComponent<NativeAppearance>();
            if(!appearance||mats.Length!=10||skin.sharedMesh.subMeshCount!=10||
               skin.sharedMesh.GetIndexCount(wall)!=3u*(view.raw=="h055"?492u:246u)||
               !mats[wall]||!mats[trim]||!mats[wall].HasProperty("_DstBlend")||
               mats[wall].GetInt("_DstBlend")!=(int)BlendMode.One||mats[trim].GetInt("_DstBlend")!=(int)BlendMode.Zero||
               !mats[trim].HasProperty("_Team"))return;
            var cache=(mats[trim],"necropolis/wall");
            if(!factionPaintMaterials.TryGetValue(cache,out var body)){
                body=new Material(mats[trim]){name=mats[wall].name};
                body.SetFloat("_Team",0);
                factionPaintMaterials.Add(cache,body);
            }
            mats[wall]=body;
            appearance.BindWallOpacity(wall,trim);
        }
        skin.sharedMaterials=mats;
    }

    bool DressTrialPaint(PcModel view,string family,string raw=null){
        if(!view)return false;
        if(!trialPaintIndexRead){
            trialPaintIndexRead=true;
            trialPaintIndex=ReadMaterialIndex("TrialPaint");
        }
        string key=family+":"+(raw??view.raw);
        return trialPaintIndex?[key] is JObject entries&&DressMaterialPaint(view,key,entries,"TrialPaint");
    }

    string TrialUnitPaint(HumanMatch.Unit unit){
        if(unit==null||unit.team!=1)return null;
        string raw=match.Lines[unit.kind].unit;
        string spectator=SpectatorSceneReady?SpectatorChallengeFamily:null;
        if(raw==HumanMatch.WinterQueenRaw)return "winter";
        if(raw==HumanMatch.YurneroRaw)return "yurnero";
        if(raw==HumanMatch.HydraRaw)return "hydra";
        if(match.AbyssDeepForm(unit)||spectator==HumanMatch.AbyssTrial&&AbyssSkinIndex(raw)>=0)return "abyss";
        if(match.MoonEnemy(unit))return raw=="elune_queen"?"huntress":"elune";
        if((match.QuackActive||spectator==HumanMatch.QuackTrial)&&raw=="pU13")return "quack";
        if(match.FuneralChoir||spectator==HumanMatch.ChoirTrial)return "choir";
        if(match.CursedHorde&&(match.HordeRaging(unit)||match.IsHordeWarchief(unit)))return "horde";
        if((match.EternalWinter||spectator==HumanMatch.WinterTrial)&&raw=="n014")return "frost";
        return null;
    }

    bool DressTrialUnitPaint(PcModel view,string family){
        if(!view||family==null)return false;
        if(family=="winter"&&view.reforged)return DressTrialPaint(view,"frost");
        if(family=="abyss")return ApplyAbyssSkin(view);
        if(family=="hydra")return DressTrialPaint(view,family,"n01P")||ApplyAbyssSkin(view);
        if(!view.reforged&&family is ("elune" or "huntress" or "choir" or "horde" or "frost"))return false;
        string asset=family switch{
            "quack"=>"GreatQuack","winter"=>"WinterQueen","yurnero"=>"Yurnero",_=>null
        };
        return DressTrialPaint(view,family,asset);
    }

    void RepairHydraUv(PcModel view){
        if(!view||!view.reforged||view.raw is not ("n01P" or "n01Q" or "n01R"))return;
        var skin=view.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(!skin||!skin.sharedMesh)return;
        var mesh=skin.sharedMesh;
        if(!hydraMeshes.TryGetValue(mesh,out var corrected)){
            corrected=PatchHydraMesh(mesh);
            hydraMeshes.Add(mesh,corrected);
        }
        skin.sharedMesh=corrected;
    }

    Mesh PatchHydraMesh(Mesh original){
        if(!hydraUvsRead){
            hydraUvsRead=true;
            var asset=Resources.Load<TextAsset>("TrialPaint/hydra-uv");
            string path=MobileContent.Media("Frontend/TrialPaint/hydra-uv.bin");
            byte[] data=asset?asset.bytes:!Application.isMobilePlatform&&File.Exists(path)?File.ReadAllBytes(path):null;
            if(asset)Resources.UnloadAsset(asset);
            if(data!=null&&data.Length>=12){
                using var reader=new BinaryReader(new MemoryStream(data,false));
                uint magic=reader.ReadUInt32();
                int reference=reader.ReadInt32(),count=reader.ReadInt32();
                if(magic==0x56555948&&count==(data.Length-12)/8&&reference>0&&reference<count){
                    hydraUvReferenceCount=reference;
                    hydraUvs=new Vector2[count];
                    for(int i=0;i<count;i++)hydraUvs[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                }
            }
        }
        if(hydraUvs==null||!original.isReadable||original.vertexCount!=hydraUvs.Length){
            Debug.LogWarning("CF_HYDRA_UV unsupported mesh "+original.name);
            return original;
        }
        var current=original.uv;
        if(current.Length!=hydraUvs.Length)return original;
        float straight=0,flipped=0;
        for(int i=0;i<hydraUvReferenceCount;i++){
            Vector2 uv=hydraUvs[i];
            straight+=(current[i]-uv).sqrMagnitude;
            flipped+=(current[i]-new Vector2(uv.x,1-uv.y)).sqrMagnitude;
        }
        if(Mathf.Min(straight,flipped)>1e-4f){
            Debug.LogWarning("CF_HYDRA_UV vertex order changed in "+original.name);
            return original;
        }
        bool flip=flipped<straight;
        var repaired=new Vector2[current.Length];
        bool differs=false;
        for(int i=0;i<repaired.Length;i++){
            Vector2 uv=hydraUvs[i];
            repaired[i]=flip?new Vector2(uv.x,1-uv.y):uv;
            differs|=(current[i]-repaired[i]).sqrMagnitude>1e-6f;
        }
        if(!differs)return original;
        var mesh=Instantiate(original);
        mesh.name=original.name+" · restored UV";
        mesh.uv=repaired;
        return mesh;
    }

    bool DressMaterialPaint(PcModel view,string key,JObject entries,string folder){
        int surface=0;
        bool applied=false;
        bool trial=folder=="TrialPaint";
        bool meshSlots=trial||folder=="ArchitecturePaint";
        foreach(var renderer in view.GetComponentsInChildren<Renderer>(true)){
            if(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer))continue;
            var materials=renderer.sharedMaterials;
            bool changed=false;
            for(int i=0;i<materials.Length;i++,surface++){
                var original=materials[i];
                if(!original||!original.mainTexture)continue;
                string name=original.mainTexture.name;
                if(name.StartsWith("Meridian/",StringComparison.Ordinal))continue;
                if(name.StartsWith("TrialPaint-",StringComparison.Ordinal)){applied|=trial;continue;}
                if(name.StartsWith("ArchitecturePaint-",StringComparison.Ordinal)||
                    !trial&&(name.StartsWith("ReforgedPaint-",StringComparison.Ordinal)||name.StartsWith("ReforgedHeraldry-",StringComparison.Ordinal)||
                    name.StartsWith("FactionPaint-",StringComparison.Ordinal)))continue;
                bool wispCore=(key=="h051"||key=="h06B")&&name.StartsWith("NightElf_Wisp_Ingame_Diffuse",StringComparison.OrdinalIgnoreCase);
                if(!wispCore&&original.HasProperty("_DstBlend")&&original.GetInt("_DstBlend")==1)continue;
                string texture=(string)entries[name.ToLowerInvariant()]??(string)entries["material:"+original.name.ToLowerInvariant()];
                string slot=meshSlots?(view.reforged?"hd:":"classic:"):"surface:";
                if(texture==null&&entries[slot+surface] is JArray fallback&&
                    original.mainTexture.width==(int)fallback[1]&&original.mainTexture.height==(int)fallback[2])texture=(string)fallback[0];
                if(texture==null)continue;
                var materialKey=(original,folder+"/"+texture);
                if(!factionPaintMaterials.TryGetValue(materialKey,out var replacement)){
                    var paint=AuthoredIcon(folder,texture,folder+"-",true);
                    if(!paint)continue;
                    paint.wrapMode=original.mainTexture.wrapMode;
                    replacement=new Material(original){name=original.name,mainTexture=paint};
                    if(trial&&key is ("hydra:n01P" or "abyss:n01P" or "abyss:n01Q" or "abyss:n01R")&&replacement.HasProperty("_TeamColor"))
                        replacement.SetColor("_TeamColor",new Color(.015f,.13f,.095f));
                    factionPaintMaterials.Add(materialKey,replacement);
                }
                materials[i]=replacement;changed=true;
            }
            if(changed){renderer.sharedMaterials=materials;applied=true;}
        }
        return applied;
    }

    void ClearFactionPaint(){
        foreach(var entry in hydraMeshes)if(entry.Value&&entry.Value!=entry.Key)Destroy(entry.Value);
        hydraMeshes.Clear();
        foreach(var replacement in factionPaintMaterials.Values)if(replacement)Destroy(replacement);
        factionPaintMaterials.Clear();
        DisposeAuthoredIcons("FactionPaint/");
        DisposeAuthoredIcons("ArchitecturePaint/");
        DisposeAuthoredIcons("TrialPaint/");
    }
}
}
