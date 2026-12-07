using System.Collections;
using System.Collections.Generic;
using System.IO;
using GLTFast;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    const string NerubArtFolder="NerubianRemake";
    const int NerubRace=13;
    const string NerubWeaverRaw="hUAv";
    internal const string NerubWeaverAppearance="nerubian-weaver";
    readonly Dictionary<string,(GameObject template,GltfImport importer,Material[] materials)> nerubModels=
        new Dictionary<string,(GameObject,GltfImport,Material[])>();
    readonly Dictionary<string,Texture2D> nerubIcons=new Dictionary<string,Texture2D>();

    internal static bool UsesNerubArt(int race)=>race==13||race==12;
    byte[] ReadNerubArt(string name,string extension){
        var asset=Resources.Load<TextAsset>(NerubArtFolder+"/"+name);
        if(asset){var bytes=asset.bytes;Resources.UnloadAsset(asset);return bytes;}
        if(Application.isMobilePlatform)return null;
        string path=MobileContent.Media("Frontend/"+NerubArtFolder+"/"+name+extension);
        return File.Exists(path)?File.ReadAllBytes(path):null;
    }
    IEnumerator PrepareNerubArt(int generation){
        foreach(var (file,raw,height,spell) in new[]{
            ("Weaver",NerubWeaverRaw,1.86f,false),
            ("Devourer",HumanMatch.NerubDevourUnit,4.85f,true),
            ("Stinger","nN0B",3.6f,true),
            ("Spreader",HumanMatch.NerubSiegeUnit,3.59f,false)}){
            if(nerubModels.ContainsKey(file))continue;
            var data=ReadNerubArt(file,".glb");
            if(data==null)continue;
            bool weaver=raw==NerubWeaverRaw;
            var job=ImportRitualActor(data,raw,file,weaver ? .36f : 1,height,0,spell,
                mipmaps:true,singleAnimationRoot:weaver);
            while(!job.IsCompleted)yield return null;
            if(job.IsFaulted){Debug.LogWarning("CF_NERUB_MODEL "+file+" "+job.Exception.GetBaseException().Message);continue;}
            var art=job.Result;
            if(generation!=versusSerial||nerubModels.ContainsKey(file)){
                ReleaseRitualArt(art.Item1,art.Item2,art.Item3);
                if(generation!=versusSerial)yield break;
            }else{
                if(weaver){
                    var model=art.Item1.GetComponent<PcModel>();
                    model.appearanceKey=NerubWeaverAppearance;
                    model.reforged=true;
                }
                nerubModels[file]=art;
            }
        }
    }
    GameObject NerubWeaver()=>nerubModels.TryGetValue("Weaver",out var art)?art.template:null;
    GameObject NerubModel(string producer){
        string name=producer switch{
            HumanMatch.NerubDevourBuilding=>"Devourer",
            HumanMatch.NerubSiegeBuilding=>"Spreader",
            "hNA1"=>"Stinger",
            _=>null
        };
        return name!=null&&nerubModels.TryGetValue(name,out var loaded)?loaded.template:null;
    }
    Texture2D NerubIcon(string key){
        if(nerubIcons.TryGetValue(key,out var icon))return icon;
        var bytes=ReadNerubArt(key,".png");
        if(bytes!=null){
            icon=new Texture2D(2,2,TextureFormat.RGBA32,false){name=key,wrapMode=TextureWrapMode.Clamp};
            if(!ImageConversion.LoadImage(icon,bytes,true)){Destroy(icon);icon=null;}
        }
        nerubIcons[key]=icon;
        return icon;
    }
    Texture2D NerubFighterIcon(string id)=>id is "nN0B" or HumanMatch.NerubDevourUnit or HumanMatch.NerubSiegeUnit?
        NerubIcon("Portrait-"+id):null;
    Texture2D NerubAbilityIcon(string id)=>id==HumanMatch.NerubAmbushArmor?AbilityArt("AUN6"):id is HumanMatch.NerubLongVenom or HumanMatch.NerubParalysis or HumanMatch.NerubSlowAttacks
        or HumanMatch.NerubDevour or HumanMatch.NerubCorrosion or "AUN4" or "AUN5" or "AUW1" or "AUW2" or "AUWB" or "AUMW"?
        NerubIcon("Skill-"+(id switch{"AUW2" or "AUWB" or "AUMW"=>"AUW1","AUN5"=>"AUN4",_=>id})):null;
    void TeamNerubModel(PcModel model,int owner){
        var color=HumanMatch.SideOf(owner)==0?new Color(.17f,.36f,.84f):new Color(.72f,.10f,.22f);
        var block=new MaterialPropertyBlock();
        block.SetColor("_Tint",color);
        foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var materials=renderer.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
                if(materials[i]&&materials[i].name=="NerubTeam")renderer.SetPropertyBlock(block,i);
        }
    }
    void PaintNerubArt(ref PepeSkillFx batch,float alpha){
        bool textureEffects=HumanFx.batch&&HumanFx.batch.HasRaceSpells;
        bool visible(PcModel model)=>model&&model.isActiveAndEnabled&&
            ViewportNerubFx(model.transform.position+Vector3.up*.9f);
        int left=Application.isMobilePlatform?32:80;
        foreach(var unit in match.Units){
            if(left<=0)break;
            string raw=match.Lines[unit.kind].unit;
            bool carries=raw is "nN08" or "nN07" or HumanMatch.NerubSiegeUnit or "nN0C";
            if(unit.hp<=0||!carries&&unit.effects.Count==0||!units.TryGetValue(unit.id,out var view)||
                !visible(view)||!ShowUnitArt036(unit,view))continue;
            var point=view.transform.position;
            float phase=match.Elapsed+unit.id*.031f;
            if(carries){
                if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
                string style=raw==HumanMatch.NerubSiegeUnit?"nerub-vat":raw=="nN0C"?"nerub-fangs":"nerub-glands";
                bool siege=raw==HumanMatch.NerubSiegeUnit;
                var anchor=siege?NerubSiegeMuzzle(view):point+Vector3.up*(raw=="nN0C"?1.7f:1.35f)+view.transform.forward*.9f;
                batch.Paint(style,anchor,siege?1.3f:.8f,Mathf.Repeat(phase*.84f,1),unit.id);
                left--;
            }
            int flags=0;
            foreach(var effect in unit.effects){
                if(effect.left<=0)continue;
                if(textureEffects&&RemainingRaceSpellArt.ReplacesLegacyStatus(effect.id))continue;
                flags|=effect.id switch{
                    HumanMatch.NerubParalysis=>1,HumanMatch.NerubSlowAttacks=>2,HumanMatch.NerubLongVenom=>4,
                    "AUN4" or "AUN5"=>8,HumanMatch.NerubAmbushArmor=>16,_=>0
                };
            }
            if(flags==0)continue;
            if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
            for(int i=0;i<5&&left>0;i++){
                if((flags&(1<<i))==0)continue;
                string style=i switch{0=>"nerub-bind",1=>"nerub-turquoise",2=>"nerub-emerald",3=>"nerub-tinge",_=>"nerub-ambush-armor"};
                batch.Paint(style,point+Vector3.up*.45f,i==0?1.75f:1.45f,Mathf.Repeat(phase*.72f+i*.13f,1),unit.id);
                left--;
            }
        }
        if(!textureEffects)foreach(var hut in match.Huts){
            if(left<=0)break;
            if(hut.nerubCorrosionUntil<=match.Elapsed||hut.hp<=0||!FogVisible(hut.position))continue;
            var point=World(hut.position);
            if(!ViewportNerubFx(point))continue;
            if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
            batch.Paint("nerub-corrosion",point,4.0f,Mathf.Repeat(match.Elapsed*.8f+hut.id*.14f,1),hut.id);
            left--;
        }
        foreach(var shot in match.Shots){
            if(left<=0)break;
            string style=match.NerubProjectileArt(shot);
            if(style==null||!projectiles.TryGetValue(shot.id,out var view)||!view||view.VisualHit)continue;
            float t=Mathf.Clamp01((shot.age-(1-alpha)*.05f)/Mathf.Max(.01f,shot.duration));
            var point=view.transform.position;
            if(!ViewportNerubFx(point)||!FogVisible(Vector2.Lerp(shot.start,shot.end,t)))continue;
            if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
            batch.Paint(style,point,.65f,Mathf.Repeat(shot.age*2,1),shot.id);
            left--;
        }
        foreach(var pair in projectileTracks){
            if(left<=0)break;
            if(pair.Value.poisonArt==null||!onlineProjectiles.TryGetValue(pair.Key,out var shot)||!shot.activeInHierarchy||
                !ViewportNerubFx(shot.transform.position))continue;
            if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
            batch.Paint(pair.Value.poisonArt,shot.transform.position,.65f,Mathf.Repeat(projectileRender*2,1),pair.Key);
            left--;
        }
    }
    static Vector3 NerubSiegeMuzzle(PcModel unit)=>unit.AcidMuzzle?unit.AcidMuzzle.position:unit.transform.TransformPoint(0,2.75f,1.2f);
    bool ViewportNerubFx(Vector3 point){
        var camera=Camera.main;
        if(!camera)return false;
        var viewport=camera.WorldToViewportPoint(point);
        return viewport.z>0&&viewport.x>-.08f&&viewport.x<1.08f&&viewport.y>-.12f&&viewport.y<1.12f;
    }
    void DisposeNerubArt(){
        foreach(var model in nerubModels.Values)ReleaseRitualArt(model.template,model.importer,model.materials);
        foreach(var icon in nerubIcons.Values)if(icon)Destroy(icon);
        nerubModels.Clear();
        nerubIcons.Clear();
    }
}
}
