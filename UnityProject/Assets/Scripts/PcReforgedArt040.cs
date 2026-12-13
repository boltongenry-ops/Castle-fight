using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleFight {
public sealed partial class PcGame {
    bool HdArt040=>HdModels.ArtEffects!=null;
    bool HdParticleAssets040=>HdArt040||options.hdTextures;
    GameObject HdFxModel040(string key)=>HdModels.Asset<GameObject>("fx-model/"+key)??ContentResources.Load<GameObject>("RefFx/"+key);
    Texture2D HdFxTexture040(string key)=>HdModels.Asset<Texture2D>("fx-texture/"+key)??ContentResources.Load<Texture2D>("RefFx/"+key);
    Shader HdFlameShader040()=>HdModels.Asset<Shader>("fx-040-flame-shader")??Shader.Find("CastleFight/ReforgedFlame");

    void MarkHdPulse040(string id){
        if(!id.StartsWith("pulse-",StringComparison.Ordinal))return;
        int separator=id.IndexOf('-',6);
        if(separator>6&&int.TryParse(id.Substring(6,separator-6),out int pulse))Art036.rendered.Add(pulse);
    }

    bool EnsureHdSheet040(string key){
        if(string.IsNullOrEmpty(key))return false;
        if(reforgedFx.ContainsKey(key))return true;
        if(!HdArt040||!HdModels.MissingSheets.Add(key))return false;
        var texture=HdModels.Asset<Texture2D>("fx-sheet/"+key);
        var layout=HdModels.Asset<TextAsset>("fx-layout/"+key);
        var shader=HdModels.Asset<Shader>("fx-040-shader");
        if(!texture||!layout||!shader||!shader.isSupported)return false;
        var info=JsonUtility.FromJson<FxInfo>(layout.text);
        if(info==null||info.Centre==null||info.Columns<1||info.Rows<1||info.Duration<=0||info.HalfSize<=0)return false;
        var material=new Material(shader){mainTexture=texture};
        material.SetFloat("_DstBlend",info.Additive?(float)BlendMode.One:(float)BlendMode.OneMinusSrcAlpha);
        reforgedFx.Add(key,new FxArt{texture=texture,info=info,material=material});
        EnsureReforgedFxQuad();
        return true;
    }

    bool DrawHdSheet040(string key,Vector3 point,float elapsed,float scale=1,float angle=0,Color? tint=null,float opacity=1){
        if(!EnsureHdSheet040(key))return false;
        DrawRefFx(key,point,elapsed,scale,angle,opacity:opacity,tint:tint);
        return true;
    }

    bool DrawHdLayers040(JArray layers,Vector3 point,float elapsed,float scale=1,float angle=0,bool flight=false,Color? tint=null){
        if(layers==null)return false;
        bool drawn=false;
        foreach(var layer in layers){
            var emitter=(string)layer["emitter"]??"";
            if(flight&&(emitter.IndexOf("death",StringComparison.OrdinalIgnoreCase)>=0||emitter.IndexOf("birth",StringComparison.OrdinalIgnoreCase)>=0))continue;
            drawn|=DrawHdSheet040((string)layer["key"],point,elapsed,scale,angle,tint);
        }
        return drawn;
    }

    bool TryPlaceHdArt040(string id,string key,int team,Vector3 point,Vector2 direction=default,float elapsed=-1,
        string locomotion=null,float walkRate=1,Color? tint=null,float size=1){
        if(!HdArt040||string.IsNullOrEmpty(key)||id.StartsWith("decor-",StringComparison.Ordinal))return false;
        var location=new Vector2(point.x,-point.z);
        bool visible=FogVisible(location);
        var forward=new Vector3(direction.x,0,-direction.y);
        var camera=Camera.main;
        if(!visible||!camera||!HumanScreenVisible(camera,point,.30f))
            return HdLayers040(key)!=null||HdModels.HasArt("fx-geometry/"+key+"/"+team);
        if(locomotion==null&&DrawHdLayers040(HdLayers040(key),point,elapsed<0?EffectClock:elapsed,size,HdShotAngle040(point,forward),forward.sqrMagnitude>.001f,tint))return true;
        var prefab=HdGeometry040(key,team);
        if(!prefab)return false;
        string instance=key+"/"+team+"/"+id;
        if(!HdModels.LiveEffects.TryGetValue(instance,out var model)||!model){
            model=Instantiate(prefab,visuals.transform).GetComponent<ClassicProjectileModel>();
            // A051 (six orbs on the Ancient) and A053 (two on the Dragon)
            // use separate geometry, not a surface of the owning actor.
            if(key=="fx_1ffb9317c2f7")PcModel.PrepareReforgedSurfaces(model.gameObject,key);
            HdModels.LiveEffects[instance]=model;
            model.transform.localScale*=size;
            model.UsePalette(tint??HdSheetPalette(key));
            if(id.StartsWith("pulse-",StringComparison.Ordinal))model.PlayCast();
            else model.Play(false);
        }
        HdModels.CurrentEffects.Add(instance);
        model.transform.position=point;
        // The HD sheep's nose points along local -X. Face() aligns local +Z.
        if(locomotion!=null&&key=="fx_8aa143151bd2")forward=Quaternion.AngleAxis(90,Vector3.up)*forward;
        model.Face(forward);
        if(locomotion!=null)model.PlayLoopPose(locomotion,walkRate);
        return true;
    }

    GameObject HdGeometry040(string key,int team){
        if(!HdArt040||string.IsNullOrEmpty(key))return null;
        string address="fx-geometry/"+key+"/"+team;
        var entries=HdModels.Geometry;
        if(!entries.TryGetValue(address,out var prefab))entries[address]=prefab=HdModels.Asset<GameObject>(address);
        return prefab;
    }

    void SweepHdEffects040(){
        var state=HdModels;
        if(state.LiveEffects.Count==0)return;
        state.ExpiredEffects.Clear();
        foreach(var pair in state.LiveEffects)
            if(!state.CurrentEffects.Contains(pair.Key)){
                if(pair.Value){pair.Value.gameObject.SetActive(false);Destroy(pair.Value.gameObject);}
                state.ExpiredEffects.Add(pair.Key);
            }
        foreach(string key in state.ExpiredEffects)state.LiveEffects.Remove(key);
    }

    JArray HdLayers040(string key)=>string.IsNullOrEmpty(key)?null:HdModels.ArtEffects?["modelEffects"]?[key] as JArray;

    void RenderHdActorArt040(){
        var catalog=HdModels.ArtEffects;
        if(catalog==null||Camera.main==null)return;
        for(int team=0;team<builders.Length;team++){
            var builder=builders[team];
            if(!builder||!builder.reforged||!builder.gameObject.activeInHierarchy||!FogVisible(match.Builders[team].position))continue;
            var pose=match.Builders[team].pose;
            bool working=!string.IsNullOrEmpty(pose)&&pose.IndexOf("Work",StringComparison.OrdinalIgnoreCase)>=0;
            DrawHdActor040(builder,working,EffectClock+team*.17f);
        }
        foreach(var unit in match.Units){
            if(unit.hp<=0||!units.TryGetValue(unit.id,out var view)||!view||!view.reforged||!ShowUnitArt036(unit,view))continue;
            DrawHdActor040(view,false,EffectClock+(unit.id%11)*.09f);
        }
    }

    void DrawHdActor040(PcModel view,bool working,float elapsed,Camera camera=null,int layer=0){
        var catalog=HdModels.ArtEffects;
        var special=catalog?["specialActors"]?[view.raw];
        var point=view.transform.position;
        var viewport=(camera?camera:Camera.main).WorldToViewportPoint(point);
        if(viewport.z<=0||viewport.x<-.3f||viewport.x>1.3f||viewport.y<-.3f||viewport.y>1.3f)return;
        if(special!=null&&view.raw!="h030"){
            string key=(string)special[working?"work":"idle"]??(string)special["idle"];
            if(EnsureHdSheet040(key)){
                var info=reforgedFx[key].info;
                bool wisp=view.raw=="h051"||view.raw=="h06B";
                if(wisp&&!view.HdWispHidden){
                    foreach(var r in view.GetComponentsInChildren<Renderer>())if(r.enabled)r.enabled=false;
                    view.HdWispHidden=true;
                }
                float size=wisp?.78f:.9f;
                float scale=Mathf.Clamp(view.ClassicHeight*30f*size/(2f*info.HalfSize),.12f,3f);
                point+=Vector3.up*view.ClassicHeight*(wisp?.48f:.16f);
                var tint=wisp?JadeLight:AmberFire;
                DrawRefFx(key,point,elapsed,scale,targetCamera:camera,layer:layer,opacity:wisp?.95f:1,tint:tint);
                return;
            }
        }
        if(view.raw=="n02E"||!(catalog?["actors"]?[view.raw] is JArray layers))return;
        float factor=Mathf.Clamp(view.visualScale,.12f,3f);
        float maxWorldSize=Mathf.Clamp(view.ClassicHeight*.95f,2.2f,4.4f);
        foreach(var emitter in layers){
            string emitterName=(string)emitter["emitter"]??"";
            if(emitterName.IndexOf("blood",StringComparison.OrdinalIgnoreCase)>=0||
               emitterName.IndexOf("death",StringComparison.OrdinalIgnoreCase)>=0||
               emitterName.IndexOf("explosion",StringComparison.OrdinalIgnoreCase)>=0||
               emitterName.IndexOf("kaboom",StringComparison.OrdinalIgnoreCase)>=0||
               emitterName.IndexOf("portrait",StringComparison.OrdinalIgnoreCase)>=0||
               emitterName.IndexOf("outro",StringComparison.OrdinalIgnoreCase)>=0||
               emitterName.IndexOf("bladestorm",StringComparison.OrdinalIgnoreCase)>=0)continue;
            string key=(string)emitter["key"];
            if(!EnsureHdSheet040(key)||!reforgedFx.TryGetValue(key,out var art))continue;
            if(!art.info.Loops)continue;
            float layerFactor=factor;
            float worldSize=2f*art.info.HalfSize*layerFactor/30f;
            if(worldSize>maxWorldSize&&worldSize>.001f)layerFactor*=maxWorldSize/worldSize;
            var origin=point;
            if(emitter["pivot"] is JArray p&&p.Count==3)
                origin+=view.transform.rotation*new Vector3((float)p[1],(float)p[2],(float)p[0])*(layerFactor/30f);
            DrawRefFx(key,origin,elapsed,layerFactor,targetCamera:camera,layer:layer);
        }
    }

    void FrameWisp040(PcModel model){
        if(!model.reforged&&model.TryGetComponent<ClassicWispBody040>(out var wisp)){
            Vector3 core=wisp.Center;
            float distance=Mathf.Max(2.8f,model.ClassicHeight*1.9f);
            portraitCamera.transform.position=core+new Vector3(0,distance*.08f,distance);
            portraitCamera.transform.LookAt(core);
            return;
        }
        float size=Mathf.Max(.5f,model.ClassicHeight);
        Vector3 point=model.transform.position+Vector3.up*(size*.45f);
        portraitCamera.transform.position=point+new Vector3(size*.12f,size*.08f,size*1.65f);
        portraitCamera.transform.LookAt(point);
    }

    void RenderHdPulses040(){
        var catalog=HdModels.ArtEffects;
        var camera=Camera.main;
        if(catalog==null||!camera)return;
        foreach(var pulse in match.Pulses){
            if(Art036.rendered.Contains(pulse.id)||!ShowPulse036(pulse)||pulse.age>=pulse.duration||
                RandomiusReplacesBlink(pulse)||pulse.fx is "jade-keg-flight" or "naga-wave-front" or "chaos:eruption:warn"||
                pulse.fx==HumanMatch.MechFlameLineFx||pulse.fx?.StartsWith("elune:",StringComparison.Ordinal)==true||
                pulse.fx?.StartsWith("legion:",StringComparison.Ordinal)==true||
                pulse.fx?.StartsWith("seal:",StringComparison.Ordinal)==true)continue;
            string name=PulseFx(pulse);
            if(name==null)continue;
            var point=World(pulse.position);
            if(units.TryGetValue(pulse.visualUnitId,out var target)&&target)point=target.transform.position;
            if(!HumanScreenVisible(camera,point,.31f))continue;
            var style=HdSpellPalette(name);
            float scale=pulse.radius>0?Mathf.Clamp(pulse.radius*.25f,.76f,2.1f):1;
            string reference=name=="mech:blast"?"fx_845c2620fca6":ClassicCastKey036(pulse);
            bool drawn=TryPlaceHdArt040("pulse-"+pulse.id+"-source",reference,0,point,
                elapsed:pulse.age,tint:style.tint,size:scale);
            if(!drawn){
                var parts=name.Split(':');
                if(parts.Length==3&&catalog["spellVisuals"]?[parts[1]]?[parts[2]] is JArray effects)
                    foreach(var effect in effects)
                        drawn|=TryPlaceHdArt040("pulse-"+pulse.id+"-"+(string)effect["key"],(string)effect["key"],0,point,
                            elapsed:pulse.age,tint:style.tint,size:scale);
            }
            if(!drawn)drawn=DrawHdSheet040(name=="heal_direct"?"heal":name,point,pulse.age,scale,tint:style.tint);
            if(!drawn)drawn=DrawHdSheet040(style.sheet,point,pulse.age,scale,tint:style.tint,
                opacity:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(pulse.duration*.55f,pulse.duration,pulse.age)));
            // Sandstorms and area boundaries use world-space geometry. The HD
            // atlas gives the cast a brief highlight over that ground effect.
            if(drawn&&style.sheet!="tornado"){Art036.rendered.Add(pulse.id);hdStyledPulses.Add(pulse.id);}
        }
    }

    void RenderHdStatusArt040(){
        var camera=Camera.main;
        if(!HdArt040||!camera||HumanFx.batch&&HumanFx.batch.HasRaceSpells)return;
        foreach(var unit in match.Units){
            if(unit.hp<=0||unit.effects.Count==0||!units.TryGetValue(unit.id,out var view)||!ShowUnitArt036(unit,view))continue;
            var feet=view.transform.position;
            if(!HumanScreenVisible(camera,feet,.18f))continue;
            float scale=Mathf.Clamp(view.ClassicHeight*.32f,.58f,1.65f);
            int drawn=0,limit=Application.isMobilePlatform?1:2;
            foreach(var effect in unit.effects){
                if(effect.left<=0)continue;
                var look=RemainingRaceSpellArt.Status(effect.id);
                var style=HdLook(look);
                if(style.sheet==null||look is RaceSpellLook.Web or RaceSpellLook.SandCyclone or RaceSpellLook.SandSlash)continue;
                bool ground=look is RaceSpellLook.Corrosion or RaceSpellLook.SwampWard or RaceSpellLook.IronWard or RaceSpellLook.WarChant;
                var center=ground?feet:EffectAnchor(unit,view,3);
                if(DrawHdSheet040(style.sheet,center,EffectClock+unit.id*.07f,scale,tint:style.tint,opacity:.78f)&&++drawn>=limit)
                    break;
            }
        }
    }

    readonly Dictionary<string,string> hdMissileKeys=new Dictionary<string,string>(StringComparer.Ordinal);
    int hdMissileRevision=-1;

    string HdMissileKey040(string path){
        if(string.IsNullOrEmpty(path))return null;
        if(path.StartsWith("native:",StringComparison.Ordinal))return path.Substring(7);
        if(path=="centaur:axe")return "fx_6d82ad02f70a";
        if(hdMissileRevision!=HdModels.Revision){
            hdMissileKeys.Clear();
            hdMissileRevision=HdModels.Revision;
        }
        if(hdMissileKeys.TryGetValue(path,out var known))return known;
        var catalog=HdModels.ArtEffects;
        string key=null;
        int separator=path.LastIndexOf(':');
        if(separator>=0&&path.Length-separator==5){
            var art=catalog?["spellVisuals"]?[path.Substring(separator+1)]?["missile"] as JArray;
            if(art!=null&&art.Count>0)key=(string)art[0]["key"];
        }
        key??=(string)catalog?["missilePaths"]?[ProjectilePath(path)];
        if(hdMissileKeys.Count<512)hdMissileKeys[path]=key;
        return key;
    }

    static string HdMissileFamily(RangedArt art)=>art?.shape switch {
        MissileShape.Arrow or MissileShape.Bolt=>"fx_57860be9e4be",
        MissileShape.Axe=>"fx_6d82ad02f70a",
        MissileShape.Spear=>"fx_94270251cf9e",
        MissileShape.Hammer=>"fx_614ac9db9b78",
        MissileShape.Blade=>"fx_919fafac64c5",
        MissileShape.Shell or MissileShape.Rocket=>"fx_0600db19e2fe",
        MissileShape.Boulder=>"fx_ddd1f25a027d",
        MissileShape.FrostBreath or MissileShape.Ice=>"fx_bfb1aa56c70b",
        MissileShape.Ember=>"fx_056e0b78c920",
        MissileShape.Venom or MissileShape.Spore=>"fx_a030aa0a203a",
        MissileShape.Water=>"fx_8fb3d14d1d90",
        MissileShape.Skull or MissileShape.Soul=>"fx_a12abcfd418b",
        MissileShape.Seed=>"fx_f964cb3e759b",
        MissileShape.Wind=>"fx_7cdb034ee9aa",
        MissileShape.Orb or MissileShape.Wisp or MissileShape.Spark=>"fx_0ae025fb66fb",
        _=>null
    };

    bool DrawHdFlight040(RangedArt art,string path,Vector3 position,Vector3 forward,float elapsed){
        if(!HdArt040)return false;
        var layers=HdLayers040(HdMissileKey040(path))??HdLayers040(HdMissileFamily(art));
        if(layers==null)return false;
        float size=art==null?1:Mathf.Clamp(art.width,.74f,1.42f);
        return DrawHdLayers040(layers,position,elapsed,size,HdShotAngle040(position,forward),true,HdMissilePalette(art,path));
    }

    static float HdShotAngle040(Vector3 point,Vector3 direction){
        var camera=Camera.main;
        if(!camera||direction.sqrMagnitude<.001f)return 0;
        var from=camera.WorldToScreenPoint(point);
        var to=camera.WorldToScreenPoint(point+direction);
        return Mathf.Atan2(to.y-from.y,to.x-from.x)*Mathf.Rad2Deg;
    }

    bool DrawHdShot040(HumanMatch.Shot shot,PcShotView view){
        if(!HdArt040||view.VisualHit)return false;
        var point=view.transform.position;
        if(!FogVisible(new Vector2(point.x,-point.z)))return false;
        var art=match.RosterProjectile(shot);
        string key=HdMissileKey040(shot.weapon?.missile)??ClassicWeaponKey(shot)??HdMissileFamily(art);
        var tint=HdMissilePalette(art,shot.weapon?.missile);
        if(shot.kind==1||shot.kind==4){
            if(!ShowBeam036(shot))return false;
            point=PcShotView.Position(shot,1,World);
        }
        var direction=shot.end-shot.start;
        if(DrawHdLayers040(HdLayers040(key),point,shot.age,angle:HdShotAngle040(point,new Vector3(direction.x,0,-direction.y)),flight:shot.kind!=1&&shot.kind!=4,tint:tint))return true;
        var alias=NativeMissileFx(shot);
        if(shot.kind==1)alias="rifle_impact";
        if(shot.kind==4)alias="boltimpact";
        return DrawHdSheet040(alias,point,shot.age,tint:tint);
    }
}
}
