using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class HumanMatch {
    internal bool HasCorruptedAura(Unit unit)=>CorruptedFighter(unit)&&!unit.corruptedThrall;
    internal static bool ElementalCorruptedPulse(string key) =>
        key?.StartsWith("elemental:",StringComparison.Ordinal)==true||
        key?.StartsWith("corrupted:",StringComparison.Ordinal)==true;
}

public sealed partial class PcGame {
    const string ElementalForkPath="elemental_fork";
    static readonly Color AirSilver=new Color(.77f,.94f,.99f);
    static readonly Color AirGold=new Color(.89f,.99f,.53f);
    static readonly Color LithicOchre=new Color(.69f,.49f,.31f);
    static readonly Color ArcViolet=new Color(.58f,.39f,.94f);
    static readonly Color ArcPale=new Color(.84f,.80f,1f);
    static readonly Color Blight=new Color(.61f,.84f,.21f);
    static readonly Color BlightDark=new Color(.31f,.42f,.14f);
    static readonly Color VoidIris=new Color(.68f,.36f,.81f);
    static readonly Color VoidDark=new Color(.28f,.12f,.32f);

    sealed class RaceAuraAnchor {
        public Transform bone;
        public Vector3 offset;
    }
    sealed class RaceAuraAnchors {
        public readonly Dictionary<string,RaceAuraAnchor> elemental=new Dictionary<string,RaceAuraAnchor>();
        public readonly Dictionary<string,RaceAuraAnchor> corrupted=new Dictionary<string,RaceAuraAnchor>();
    }
    static readonly ConditionalWeakTable<PcModel,RaceAuraAnchors> originalAuraAnchors=new ConditionalWeakTable<PcModel,RaceAuraAnchors>();

    Vector3 RaceEffectAnchor(PcModel view,string attachment,JObject index,bool elemental) {
        attachment=string.IsNullOrEmpty(attachment)?"origin":attachment;
        if(attachment=="origin")return view.transform.position;
        var state=originalAuraAnchors.GetValue(view,_=>new RaceAuraAnchors());
        var cache=elemental?state.elemental:state.corrupted;
        if(!cache.TryGetValue(attachment,out var anchor)) {
            anchor=new RaceAuraAnchor();
            var tokens=attachment.Split(new[]{',',' '},StringSplitOptions.RemoveEmptyEntries);
            var points=index["attachments"]?[view.raw]?["points"] as JArray;
            var point=points?.FirstOrDefault(p=>tokens.All(t=>((string)p["name"]??"").IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0));
            if(point!=null) {
                var offset=(JArray)point["offset"];
                anchor.offset=new Vector3(-(float)offset[0],(float)offset[1],(float)offset[2]);
                string bone=(string)point["bone"];
                anchor.bone=HumanVfxSockets.Find(view.transform,bone);
                if(!anchor.bone&&view.animatedRoot)anchor.bone=view.animatedRoot.transform;
            } else {
                var sockets=HumanSocket(view);
                anchor.bone=attachment.Contains("hand")?(attachment.Contains("left")?sockets.otherHand:sockets.hand):sockets.chest;
                if(!anchor.bone) {
                    anchor.bone=view.transform;
                    anchor.offset=Vector3.up*Mathf.Max(.55f,view.ClassicHeight*.51f);
                }
            }
            cache[attachment]=anchor;
        }
        return anchor.bone?anchor.bone.TransformPoint(anchor.offset):view.transform.position;
    }

    void DrawElementalCorruptedAuras(BattleVfxBatch fx,HumanMatch.Unit unit,PcModel view,Vector3 feet,float height,float time) {
        var p=view.transform.position;
        var waist=p+Vector3.up*height*.42f;
        float reach=Mathf.Clamp(height*.48f,.91f,2.4f);
        float phase=time+unit.id*.31f;
        bool elderWind=unit.abilities.Contains("A0E6");
        if(elderWind||unit.abilities.Contains("A0E5")) {
            WindVeil(fx,waist,reach*(elderWind?1.27f:1.04f),height*.30f,phase,AirSilver,.78f);
            if(elderWind)WindVeil(fx,waist+Vector3.up*.38f,reach*1.14f,-height*.35f,-phase*.86f,AirGold,.51f);
        }
        if(unit.auraIds.Contains("A0CQ")||unit.auraIds.Contains("A0CR"))
            WindVeil(fx,p+Vector3.up*height*.19f,reach,0,-phase*.87f,AirSilver,unit.auraIds.Contains("A0CR")?.72f:.54f);
        if(unit.auraIds.Contains("A0D7"))
            WindVeil(fx,waist,reach*1.34f,height*.43f,phase*1.8f,AirGold,.87f);
        if(unit.abilities.Contains("A0D6")) {
            for(int i=0;i<3;i++) {
                var rock=Radial(i*2.0944f+phase*.57f);
                var edge=Vector3.Cross(Vector3.up,rock);
                var root=waist+rock*reach;
                fx.FrostShard(root,(Vector3.up-rock*.65f).normalized,edge,
                    .48f+reach*.31f,reach*.18f,LithicOchre,.78f);
            }
        }
        if(unit.abilities.Contains("A0F1")) {
            var ember=waist+Radial(phase)*reach*.83f;
            fx.Glow(ember,.38f,.46f,Ember,.67f,9,phase);
            fx.Rising(p,phase,Gold,3,reach,height*.68f,.66f);
        }
        int aspect=match.Aspects[unit.team];
        if(selectedUnit==unit.id&&match.TeamElemental[unit.team]) {
            if(aspect==0) {
                var glow=p+Vector3.up*.11f;
                fx.Ground(glow,reach*1.38f,IceGlass,.42f,13,Mathf.Repeat(phase*.28f,1));
                fx.Rising(p,phase,AirGold,5,reach*1.04f,height*.83f,.72f);
            } else if(aspect==1) {
                var rim=waist+Radial(phase*.93f)*reach;
                fx.Lightning(rim,waist+Radial(phase*.93f+.74f)*reach+Vector3.up*.25f,phase,.76f,5,.82f);
                fx.Ground(feet,reach*1.39f,ArcViolet,.62f,0);
            }
        }
        if(unit.auraIds.Contains("A04T")) {
            VeilFlecks(fx,waist,reach,phase,VoidIris,.68f);
            fx.Ground(feet,reach*1.10f,VoidDark,.41f,6);
        }
        bool decay=unit.auraIds.Contains("A05F")||unit.auraIds.Contains("A05G");
        if(decay) {
            var stain=p+Vector3.up*.15f;
            fx.Ground(stain,reach*1.32f,BlightDark,.78f,15,phase);
            SpellMotion.Drop(fx,waist-Radial(phase)*reach*.82f,Vector3.down,Blight,.167f,.91f);
        }
        if(unit.auraIds.Contains("A02C")) {
            var socket=waist+Vector3.up*height*.33f;
            fx.Glow(socket,.48f,.29f,VoidDark,.91f,6);
            fx.Glow(socket,.18f,.22f,VoidIris,.68f,6);
        }
        if(match.TeamCorrupted[unit.team]&&match.HasCorruptedAura(unit)) {
            if(aspect==0) {
                fx.Ground(feet,reach*1.27f,BlightDark,.47f,6);
                for(int i=0;i<2;i++) {
                    var fumes=p+Radial(i*2.4f+phase*.4f)*reach*.81f+Vector3.up*(.27f+.21f*Mathf.Sin(phase+i));
                    fx.Stroke(fumes,fumes+Vector3.up*.71f+Radial(phase+i)*.37f,.158f,Blight,.88f);
                }
            } else if(aspect==1)VeilFlecks(fx,p+Vector3.up*.32f,reach*.96f,-phase,VoidIris,.54f);
        }
    }

    void DrawElementalCorruptedBuildingAuras(BattleVfxBatch fx,Camera camera,float time) {
        foreach(var hut in match.Huts) {
            if(!hut.paid||hut.hp<=0||match.BuildingDisabled(hut)>0)continue;
            string raw=match.Lines[hut.kind].building;
            if(raw!="h062"&&raw!="h04T")continue;
            if(!huts.TryGetValue(hut.id,out var model)||!model||!model.gameObject.activeInHierarchy||!FogVisible(hut.position))continue;
            var point=model.transform.position;
            if(!HumanScreenVisible(camera,point,.20f))continue;
            float phase=time+hut.id*.16f;
            if(raw=="h062") {
                var socket=point+Vector3.up*Mathf.Max(1f,model.ClassicHeight*.71f);
                for(int i=0;i<5;i++) {
                    var spur=Radial(i*2.39996f+phase*.31f);
                    float drift=Mathf.Repeat(phase*.61f+i*.21f,1);
                    var charge=socket+spur*(.48f+1.50f*drift)+Vector3.up*(-.53f+drift*1.14f);
                    fx.Glow(charge,.18f,.22f,AirSilver,Mathf.Sin(drift*Mathf.PI)*.82f,6);
                    fx.Stroke(charge-spur*.28f,charge,.072f,IceGlass,Mathf.Sin(drift*Mathf.PI)*.87f);
                }
            } else {
                fx.Ground(point,2.4f,VoidDark,.55f,6);
                VeilFlecks(fx,point+Vector3.up*.39f,2.2f,phase,VoidIris,.70f);
            }
        }
    }

    void RenderElementalCorruptedSpells(BattleVfxBatch fx,Camera camera,float time,float alpha) {
        DrawElementalCorruptedBuildingAuras(fx,camera,time);
        foreach(var shot in match.Shots)if(shot.weapon?.missile==ElementalForkPath&&ShowBeam036(shot)) {
            var start=PcShotView.Position(shot,0,World);
            var end=PcShotView.Position(shot,1,World);
            DrawElementalFork(fx,start,end,shot.age,shot.duration,time+shot.id);
        }
        foreach(var wave in match.CorruptedWaves) {
            var point=wave.origin+wave.direction*wave.distance;
            if(!FogVisible(point))continue;
            var head=World(point)+Vector3.up*.85f;
            if(HumanScreenVisible(camera,head,.22f))
                SwarmWake(fx,head,new Vector3(wave.direction.x,0,-wave.direction.y),time+wave.id*.16f);
        }
        foreach(var ray in match.ElementalRays) {
            var point=Vector2.Lerp(ray.previous,ray.point,alpha);
            var head=World(point)+Vector3.up*HumanMatch.F(elementalFxIndex?["decorProfiles"]?["h03H"],"height",1);
            if(!RosterVisible(camera,head))continue;
            var direction=new Vector3(Mathf.Cos(ray.angle),0,-Mathf.Sin(ray.angle));
            fx.Lightning(head-direction*1.17f,head,time+ray.id,.83f,6,1.08f);
            fx.Glow(head,.36f,.39f,ArcPale,.79f,6);
        }
        foreach(var sphere in match.ElementalSpheres) {
            var point=Vector2.Lerp(sphere.previous,sphere.point,alpha);
            var head=World(point)+Vector3.up*HumanMatch.F(elementalFxIndex?["decorProfiles"]?["h068"],"height",1);
            if(!RosterVisible(camera,head))continue;
            var direction=new Vector3(Mathf.Cos(sphere.angle),0,-Mathf.Sin(sphere.angle));
            DrawFrostBreath(fx,RangedArt.Find("n010"),head,head-direction*1.82f,direction,Vector3.Cross(direction,Vector3.up),time,true);
        }
        foreach(var pulse in match.Pulses) {
            if(!HumanMatch.ElementalCorruptedPulse(pulse.fx)||!ShowLegacyPulse036(pulse))continue;
            var ground=World(pulse.position);
            if(HumanScreenVisible(camera,ground,.40f)&&DrawElementalCorruptedPulse(fx,pulse,ground,time))
                Art036.rendered.Add(pulse.id);
        }
    }

    bool DrawElementalCorruptedPulse(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 ground,float time) {
        float age=p.age,fade=Fade(age,p.duration);
        var body=ground;
        float height=2.1f;
        if(units.TryGetValue(p.visualUnitId,out var unit)&&unit) {
            body=unit.transform.position;
            height=Mathf.Clamp(unit.ClassicHeight>0?unit.ClassicHeight:2.1f,1.3f,5.6f);
        }
        var chest=body+Vector3.up*height*.56f;
        float radius=Mathf.Clamp(p.radius,1.15f,13f);
        switch(p.fx) {
        case "elemental:elemental_rain_A0D0:effect":
        case "elemental:elemental_rain_A0D1:effect":
        case "elemental:elemental_rain_A0E3:effect":
            ElementalWeather(fx,p,ground,radius);
            break;
        case "elemental:elemental_link_heal:effect":
            VitalArt.Renew(fx,body,height,age,fade,false,true);
            fx.Spray(chest,age,AirSilver,6,2.4f,.71f);
            break;
        case "elemental:elemental_resonance:trigger":
            fx.Ground(body,radius*1.38f,AirSilver,fade*.71f,13,age);
            for(int i=0;i<4;i++) {
                var outwards=Radial(i*1.5708f+age*1.3f);
                var mote=body+outwards*radius*(.37f+age*.62f)+Vector3.up*(.33f+height*age);
                fx.Stroke(mote-Vector3.up*.54f,mote,.14f,i%2==0?AirGold:AirSilver,fade);
                fx.Glow(mote,.24f,.27f,AirSilver,fade);
            }
            break;
        case "elemental:elemental_storm:trigger":
        case "elemental:elemental_bolt_hit:effect":
        case "elemental:A0D5:target":
            for(int i=0;i<3;i++)fx.Lightning(chest,chest+Radial(i*2.0944f+age)*Mathf.Min(radius,2.8f)+Vector3.up*.47f,
                time+i,fade*.95f,5,.91f);
            fx.Glow(chest,.68f,.57f,ArcPale,fade*.84f);
            break;
        case "elemental:fork:beam":
            if(FogVisible(p.visualSourcePosition))
                DrawElementalFork(fx,World(p.visualSourcePosition)+Vector3.up*p.visualStartHeight,
                    ground+Vector3.up*p.visualEndHeight,age,p.duration,time+p.id);
            break;
        case "elemental:A0CU:target":
            WindVeil(fx,body+Vector3.up*.19f,1.15f+age*2.2f,.19f,age*2f,AirSilver,fade);
            fx.Glow(chest,.83f,height*.58f,IceGlass,fade*.73f,0);
            break;
        case "elemental:elemental_enchant_target:effect":
        case "elemental:elemental_enchant_caster:effect":
            fx.Glow(chest,.78f,height*.63f,AirGold,fade*.87f,0);
            fx.Rising(body,age*1.35f,AirSilver,9,1.4f,height*1.25f,fade);
            break;
        case "elemental:elemental_wind_blast:effect":
            WindVeil(fx,ground+Vector3.up*.68f,radius*Mathf.Clamp01(age*2.0f),.81f,age*2.1f,AirSilver,fade);
            WindVeil(fx,ground+Vector3.up*1.27f,radius*Mathf.Clamp01(age*1.65f),-.65f,-age*1.9f,AirGold,fade*.67f);
            fx.Spray(ground,age,AirSilver,9,7,.64f);
            break;
        case "elemental:A0DY:effect":
        case "elemental:forge:impact":
            LavaSurge(fx,ground,radius,age,p.duration,p.id);
            break;
        case "elemental:earth:crush":
        case "elemental:A0DC:target":
            EarthSplinters(fx,ground,radius,age,p.duration,p.id);
            break;
        case "elemental:A043:effect":
            FrostBloom(fx,ground,radius,age,p.duration,p.id);
            break;
        case "corrupted:wave:flight":
            var direction=ground-World(p.visualSourcePosition);
            SwarmWake(fx,ground+Vector3.up*.85f,direction.normalized,time+p.id*.16f);
            break;
        case "corrupted:rot:effect":
            VitalArt.Poisoned(fx,body,height,age,fade);
            fx.Glow(chest+fx.Right*.40f,.19f,.20f,Blight,fade*.87f,6);
            break;
        case "corrupted:parasite:trigger":
        case "corrupted:prison:effect":
            RootClutch(fx,ground,radius,age,p.duration,p.fx=="corrupted:prison:effect"?6:4,p.id);
            break;
        case "corrupted:A0AF:special":
            EarthSplinters(fx,ground,1.90f,age,.66f,p.id,true);
            break;
        case "corrupted:death_blast:effect":
            fx.Ground(ground,radius*Mathf.Clamp01(.29f+age*2.3f),BlightDark,fade*.83f,15,age);
            for(int i=0;i<7;i++) {
                var ash=ground+Radial(p.id*.41f+i*2.39996f)*radius*(.31f+age*.47f)+Vector3.up*(.43f+age);
                fx.Quad(ash,fx.Right*.23f,(ash-ground).normalized*.45f,i%2==0?BlightDark:VoidDark,fade,6,0);
                fx.Stroke(ash,ash-(ash-ground)*.36f,.15f,Blight,fade);
            }
            fx.Spray(ground,age,Blight,9,9,.71f);
            break;
        case "corrupted:incinerate_blast:effect":
            LavaSurge(fx,ground,radius,age,p.duration,p.id);
            break;
        case "corrupted:A057:target":
            fx.Glow(chest,.77f+age*.44f,.98f,VoidDark,fade*.78f,6);
            fx.Glow(chest,.45f,.46f,VoidIris,fade*.82f,2,age);
            for(int i=0;i<4;i++) {
                var claw=Radial(i*1.5708f+.25f);
                var p0=chest+claw*(1.34f-age*.68f);
                fx.Stroke(p0+Vector3.up*.82f,p0-claw*.29f-Vector3.up*.36f,.16f,VoidIris,fade*.91f);
            }
            break;
        case "corrupted:A04O:target":
            RootClutch(fx,body,1.26f,age,p.duration,3,p.id);
            fx.Glow(chest,.55f,.81f,VoidIris,fade*.82f,0);
            break;
        case "corrupted:A04Q:caster":case "corrupted:A055:caster":case "corrupted:A0AB:caster":
        case "corrupted:A067:special":case "corrupted:A0AD:special":
            for(int i=0;i<2;i++) {
                var p0=chest+fx.Right*(-.7f+i*.38f)+fx.Up*.64f;
                fx.Stroke(p0,p0+fx.Right*(.87f+age)-fx.Up*1.19f,.16f,VoidIris,fade*.84f);
            }
            break;
        default:
            return false;
        }
        return true;
    }

    static void DrawElementalFork(BattleVfxBatch fx,Vector3 source,Vector3 target,float age,float duration,float time) {
        if(age>=duration)return;
        float fade=Fade(age,duration);
        fx.Lightning(source,target,time,fade,10,1.14f);
        var bend=Vector3.Lerp(source,target,.56f);
        var off=Vector3.Cross(Vector3.up,(target-source).normalized)*.35f;
        fx.Lightning(bend+off,target,time+.25f,fade*.69f,5,.81f);
        fx.Glow(target,.53f,.52f,ArcPale,fade*.89f,6);
    }

    static void WindVeil(BattleVfxBatch fx,Vector3 center,float radius,float tilt,float time,Color tint,float opacity) {
        if(radius<=.05f)return;
        float heading=time*2.5f;
        var previous=center+Radial(heading)*radius;
        for(int i=1;i<=9;i++) {
            float t=i/9f,swell=Mathf.Sin(t*Mathf.PI);
            var direction=Radial(heading+t*3.68f);
            var next=center+direction*radius*(.87f+.22f*swell)+Vector3.up*swell*tilt;
            var flow=next-previous;
            fx.Quad((previous+next)*.5f,flow*.88f,Vector3.up*(.15f+.32f*swell),
                tint,opacity*swell*.56f,0,0);
            if(i>=3&&i<=7)fx.Stroke(previous,next,.069f+.072f*swell,tint,opacity*swell*.68f);
            if(i%3==0)fx.Glow(next,.17f,.12f,tint,opacity*swell*.62f);
            previous=next;
        }
    }
    static void VeilFlecks(BattleVfxBatch fx,Vector3 p,float radius,float time,Color tint,float alpha) {
        for(int i=0;i<3;i++) {
            float drift=Mathf.Repeat(time*.54f+i*.3333f,1);
            var v=Radial(i*2.39996f+drift)*radius*(.8f+.34f*drift);
            fx.Glow(p+v+Vector3.up*drift*.68f,.29f+.14f*drift,.22f,tint,Mathf.Sin(drift*Mathf.PI)*alpha,0);
        }
    }
    static void RootClutch(BattleVfxBatch fx,Vector3 point,float radius,float age,float duration,int strands,int seed) {
        float fade=Fade(age,duration);
        float lift=Mathf.SmoothStep(0,1,age*4.4f);
        fx.Ground(point,radius*1.27f,VoidDark,fade*.76f,15,age);
        for(int i=0;i<strands;i++) {
            var flank=Radial(seed*.31f+i*Mathf.PI*2/strands);
            var bend=Radial(seed*.31f+i*Mathf.PI*2/strands+.43f);
            var root=point+flank*radius*1.04f+Vector3.up*.11f;
            var elbow=point+bend*radius*.86f+Vector3.up*(lift*(.61f+.15f*(i%3)));
            var tip=point+bend*radius*.56f+Vector3.up*(lift*(1.15f+.26f*(i%3)));
            fx.Stroke(root,elbow,.26f,VoidDark,fade);
            fx.Stroke(elbow,tip,.20f,VoidDark,fade);
            fx.Stroke(Vector3.Lerp(root,elbow,.29f),Vector3.Lerp(elbow,tip,.61f),.089f,VoidIris,fade*.83f);
            fx.Glow(tip,.16f,.24f,Blight,fade*.63f,6);
        }
    }
    static void SwarmWake(BattleVfxBatch fx,Vector3 point,Vector3 forward,float time) {
        var side=Vector3.Cross(Vector3.up,forward);
        for(int i=0;i<5;i++) {
            float offset=(i-2)*.40f;
            var creature=point-forward*(Mathf.Abs(offset)*.72f+.11f*i)
                +side*(offset+.17f*Mathf.Sin(time*5+i))+Vector3.up*(.26f+i%2*.25f);
            fx.Quad(creature,fx.Right*.56f,fx.Up*.43f,i%2==0?VoidIris:VoidDark,.79f,8,time+i*.14f);
            fx.Stroke(creature-forward*.7f,creature,.073f,VoidIris,.68f);
        }
    }
    static void LavaSurge(BattleVfxBatch fx,Vector3 p,float radius,float age,float duration,int seed) {
        float rise=Mathf.Clamp01(age*3.3f),fade=Fade(age,duration);
        fx.Ground(p,radius*(.43f+rise*.57f),new Color(.49f,.20f,.067f),fade*.94f,15,age);
        for(int i=0;i<6;i++) {
            var foot=p+Radial(seed*.36f+i*2.39996f)*radius*(.24f+.48f*rise);
            fx.Glow(foot+Vector3.up*.52f,.45f+rise*.2f,.80f,Ember,fade*.91f,9,age+i*.24f);
        }
        fx.Spray(p,age,Gold,10,Mathf.Min(8,radius*1.8f),.64f);
    }
    static void EarthSplinters(BattleVfxBatch fx,Vector3 p,float radius,float age,float duration,int seed,bool corrupted=false) {
        if(age>=duration)return;
        float fade=Fade(age,duration),spread=radius*(.41f+Mathf.Clamp01(age*3f)*.59f);
        fx.Ground(p,spread,corrupted?VoidDark:LithicOchre,fade*.88f,15,age);
        for(int i=0;i<(corrupted?3:6);i++) {
            var ray=Radial(seed*.29f+i*2.39996f);
            var edge=Vector3.Cross(Vector3.up,ray);
            var root=p+ray*spread*(.38f+i*.079f)+Vector3.up*.09f;
            var rise=(Vector3.up+ray*.43f).normalized;
            fx.FrostShard(root,rise,edge,.24f+(i%3)*.23f+age*.36f,.19f+(i%2)*.12f,corrupted?VoidDark:LithicOchre,fade*.92f);
        }
    }
    static void ElementalWeather(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 point,float radius) {
        bool meteor=p.fx=="elemental:elemental_rain_A0D0:effect";
        bool storm=p.fx=="elemental:elemental_rain_A0E3:effect";
        float power=Envelope(p.age,p.duration);
        var tint=meteor?Ember:storm?ArcViolet:AirSilver;
        fx.Ground(point,radius,tint,power*.46f,meteor?15:13,p.age);
        int count=Application.isMobilePlatform?6:11;
        for(int i=0;i<count;i++) {
            float drift=Mathf.Repeat(p.age*(meteor?1.1f:1.6f)+i*.173f,1f);
            float alpha=power*Mathf.Sin(drift*Mathf.PI);
            var outwards=Radial(p.id+i*2.39996f);
            var q=point+outwards*radius*(.22f+(i%5)*.15f)
                +Vector3.up*(.37f+(1-drift)*(meteor?7f:5.4f));
            var trail=Vector3.up*(meteor?1.56f:storm?.88f:.41f)-outwards*(meteor?.66f:.23f);
            fx.Stroke(q+trail,q,meteor?.22f:storm?.07f:.11f,tint,alpha*.85f);
            if(meteor)fx.Glow(q,.43f,.52f,Gold,alpha*.91f,2,p.age+i);
            else if(storm&&i<2&&drift>.67f)fx.Lightning(q+trail*3,q,p.age+i,alpha*.72f,5,1.22f);
            else if(!storm)fx.Glow(q,.18f,.19f,AirSilver,alpha*.84f);
        }
    }
}
}
