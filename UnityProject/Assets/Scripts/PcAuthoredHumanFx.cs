using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    sealed class HumanVisuals {
        internal BattleVfxBatch batch;
        internal Shader astral,projectileSurface,guardContour;
        internal Texture2D projectileMaterials,projectileEnergy;
        internal Texture2D classicSpells,wildSpells,frontierSpells;
        internal bool loaded;
        internal readonly Dictionary<int,OrcNetView> orcNets=new Dictionary<int,OrcNetView>();
        internal readonly Dictionary<int,OrcNetView> orcNetFlights=new Dictionary<int,OrcNetView>();
        internal readonly List<int> orcExpired=new List<int>();
        internal readonly HashSet<int> incomingOrcNets=new HashSet<int>();
        internal readonly List<Vector3> orcPoseVertices=new List<Vector3>();
        internal readonly List<int> orcPoseTriangles=new List<int>();
        internal readonly HashSet<int> orcPoseVerticesUsed=new HashSet<int>();
        internal readonly OrcNetFit orcPoseSample=new OrcNetFit();
        internal int orcFxFrame;
        internal readonly Dictionary<PcModel,HumanSockets> sockets=new Dictionary<PcModel,HumanSockets>();
        internal readonly List<PcModel> expired=new List<PcModel>();
    }

    sealed class HumanSockets {
        internal Transform hammer,shield,hand,otherHand,chest,mouth,jadeMouth;
        internal bool lookedForMouth;
        internal float iceHeight;
        internal Vector2 wardSize;
        internal (Renderer renderer,int submesh)[] contourParts;
        internal Vector3 hammerOffset;
        internal int lastSerial;
        internal float windupAt=-1;
        internal VitalArt.Fluid blood,poison;
    }

    const string HumanLightningPath="human:hammer-chain";
    static AssetBundle authoredBattleShaderBundle;
    static readonly ConditionalWeakTable<PcGame,HumanVisuals> HumanVisualState=new ConditionalWeakTable<PcGame,HumanVisuals>();
    HumanVisuals HumanFx=>HumanVisualState.GetValue(this,_=>new HumanVisuals());
    bool HasAuthoredHumanFx=>HumanFx.batch;

    BattleVfxBatch HumanFxBatch() {
        var state=HumanFx;
        if(state.batch)return state.batch;
        if(state.loaded)return null;
        state.loaded=true;
        var shader=Resources.Load<Shader>("AuthoredBattleVfx/HumanImpactLight");
        state.projectileSurface=Resources.Load<Shader>("AuthoredBattleVfx/ProjectileSurface");
        state.guardContour=Resources.Load<Shader>("AuthoredBattleVfx/GuardContour");
        state.projectileMaterials=Resources.Load<Texture2D>("AuthoredBattleVfx/ProjectileMaterials");
        state.projectileEnergy=Resources.Load<Texture2D>("AuthoredBattleVfx/ProjectileEnergy");
        state.classicSpells=Resources.Load<Texture2D>("AuthoredBattleVfx/ClassicSpells");
        state.wildSpells=Resources.Load<Texture2D>("AuthoredBattleVfx/WildSpells");
        state.frontierSpells=Resources.Load<Texture2D>("AuthoredBattleVfx/FrontierSpells");
        if(!shader) {
            string path=MobileContent.Media("Frontend/human-effects.windows");
            if(File.Exists(path)) {
                if(!authoredBattleShaderBundle)authoredBattleShaderBundle=AssetBundle.LoadFromFile(path);
                var bundle=authoredBattleShaderBundle;
                if(bundle) {
                    shader=bundle.LoadAsset<Shader>("human-impact");
                    state.astral=bundle.LoadAsset<Shader>("battle-astral");
                    state.projectileSurface=bundle.LoadAsset<Shader>("projectile-surface");
                    state.guardContour=bundle.LoadAsset<Shader>("guard-contour");
                    state.projectileMaterials=bundle.LoadAsset<Texture2D>("projectile-materials");
                    state.projectileEnergy=bundle.LoadAsset<Texture2D>("projectile-energy");
                    state.classicSpells=bundle.LoadAsset<Texture2D>("classic-spells");
                    state.wildSpells=bundle.LoadAsset<Texture2D>("wild-spells");
                    state.frontierSpells=bundle.LoadAsset<Texture2D>("frontier-spells");
                }
            }
        }
        if(!shader||!shader.isSupported)return null;
        var obj=new GameObject("Authored battle effects");
        obj.transform.SetParent(visuals.transform,false);
        state.batch=obj.AddComponent<BattleVfxBatch>();
        state.batch.Configure(shader);
        state.batch.ConfigureGuardContour(state.guardContour);
        state.batch.SetProjectileAtlases(state.projectileMaterials,state.projectileEnergy);
        state.batch.SetRaceSpellAtlases(state.classicSpells,state.wildSpells,state.frontierSpells);
        return state.batch;
    }

    HumanSockets HumanSocket(PcModel view) {
        var state=HumanFx;
        if(state.sockets.TryGetValue(view,out var cached))return cached;
        var rig=view.animatedRoot ? view.animatedRoot.transform : view.transform;
        cached=new HumanSockets {
            shield=HumanVfxSockets.Find(rig,view.reforged?"shield_bind_jnt":"Mesh01"),
            hand=HumanVfxSockets.Find(rig,"Hand Right Ref")??HumanVfxSockets.Find(rig,"Bone_Hand_R"),
            otherHand=HumanVfxSockets.Find(rig,"Hand Left Ref")??HumanVfxSockets.Find(rig,"Bone_Hand_L"),
            chest=HumanVfxSockets.Find(rig,"Chest Ref")??HumanVfxSockets.Find(rig,"Bone_Chest")
        };
        if(view.raw=="h016") HumanVfxSockets.Hammer(rig,out cached.hammer,out cached.hammerOffset);
        state.sockets.Add(view,cached);
        return cached;
    }

    bool HumanHammerPoint(PcModel view,out Vector3 point) {
        point=default;
        if(!view||view.raw!="h016")return false;
        var anchors=HumanSocket(view);
        if(!anchors.hammer)return false;
        point=anchors.hammer.TransformPoint(anchors.hammerOffset);
        return true;
    }

    bool HumanShieldPoint(PcModel view,out Vector3 point,out Vector3 normal) {
        point=normal=default;
        if(!view||view.raw!="h03A")return false;
        var shield=HumanSocket(view).shield;
        if(!shield)return false;
        var face=view.reforged?new Vector3(.080f,-.155f,.090f):new Vector3(.221f,-1.474f,1.228f);
        var axis=view.reforged?new Vector3(-.075f,-.807f,.586f):new Vector3(-.018f,-.196f,.980f);
        point=shield.TransformPoint(face);
        normal=shield.TransformDirection(axis).normalized;
        return true;
    }

    bool HumanScreenVisible(Camera camera,Vector3 position,float margin=.18f) {
        var point=camera.WorldToViewportPoint(position);
        return point.z>0&&point.x>=-margin&&point.x<=1+margin&&point.y>=-margin&&point.y<=1+margin;
    }

    void RenderAuthoredHumanFx(float alpha) {
        var camera=Camera.main;
        if(!visuals||!camera)return;
        var fx=HumanFxBatch();
        if(!fx)return;
        var state=HumanFx;
        state.expired.Clear();
        foreach(var model in state.sockets.Keys)if(!model)state.expired.Add(model);
        foreach(var model in state.expired)state.sockets.Remove(model);
        fx.Begin(camera);
        float time=match.NetworkReplica?EffectClock:match.Elapsed-(1-alpha)*.05f;
        foreach(var u in match.Units) {
            if(u.hp<=0||!units.TryGetValue(u.id,out var view)||!ShowUnitArt036(u,view))continue;
            Vector3 body=view.transform.position;
            if(!HumanScreenVisible(camera,body))continue;
            Vector3 feet=World(PresentedNetworkActor(u.id,u.position));
            float height=Mathf.Clamp(view.godotHeight>0?view.godotHeight:2.35f,1.4f,5.6f);
            float phase=time+u.id*.17f;
            var contact=body;
            contact.y=feet.y;
            fx.QueueLegend(view,match.Lines[u.kind].unit,contact,height,time,u);
            DrawAuthoredUndeadActor(fx,u,view,feet,height,phase);
            DrawAuthoredElfActor(fx,u,view,feet,height,phase);
            DrawNorthernNatureActor(fx,u,view,feet,height,time);
            DrawElementalCorruptedAuras(fx,u,view,feet,height,time);
            if(fx.HasRaceSpells)DrawRemainingRaceAuras(fx,u,view,height,phase);
            if(u.auraIds.Contains("A03J")||u.auraIds.Contains("A0HZ")) {
                bool bearer=u.abilities.Contains("A03J")||u.abilities.Contains("A0HZ");
                float radius=Mathf.Clamp(height*.40f,.87f,1.55f);
                fx.Seal(feet,radius,Gold,phase,bearer?.94f:.57f,bearer?8:4);
                if(bearer)for(int i=0;i<3;i++) {
                    float angle=phase*1.35f+i*2.0944f;
                    var side=Radial(angle);
                    var point=body+side*radius+Vector3.up*(height*.49f+.13f*Mathf.Sin(angle));
                    fx.Crest(point,Vector3.Cross(Vector3.up,side),Vector3.up,
                        Mathf.Clamp(height*.40f,.76f,1.44f),Ivory,.73f);
                }
            }
            if(u.auraIds.Contains("A00F")&&view.raw=="n005") {
                fx.Seal(feet,.98f,Cyan,-phase,.82f);
                for(int i=0;i<3;i++) {
                    float angle=phase*3.1f+i*2.0944f;
                    Vector3 p=body+Radial(angle)*.95f+Vector3.up*(height*.55f+.51f*Mathf.Sin(angle));
                    fx.Glow(p,.27f,.32f,Cyan,.87f);
                    fx.Stroke(p-Vector3.up*.14f,p+Vector3.up*.14f,.065f,Ivory,.81f);
                }
            }
            if(view.raw=="h016"&&u.abilities.Contains("A01B")&&HumanHammerPoint(view,out var hammer)) {
                var sockets=HumanSocket(view);
                if(sockets.lastSerial!=u.attackSerial) {
                    sockets.lastSerial=u.attackSerial;
                    sockets.windupAt=time;
                }
                float charge=0;
                if(match.NetworkReplica && u.pose?.StartsWith("Attack",System.StringComparison.Ordinal)==true) {
                    float age=time-sockets.windupAt;
                    if(sockets.windupAt>=0&&age<.34f)charge=Mathf.Clamp01(age/.15f);
                } else if(!match.NetworkReplica&&u.strikeLeft>0&&u.pendingWeapon!=null) {
                    float windup=Mathf.Max(.08f,u.pendingWeapon.point/match.AttackSpeed(u));
                    charge=Mathf.Clamp01(1f-u.strikeLeft/windup);
                }
                if(charge>0) {
                    fx.Glow(hammer,.52f,.49f,Cyan,charge*1.17f);
                    for(int i=0;i<3;i++)
                        fx.Lightning(hammer,hammer+Radial(phase*11f+i*2.0944f)*(.29f+charge*.25f)
                            +Vector3.up*.14f,phase+i,charge*.84f,4,.65f);
                }
            }
            string venom=null;
            float poisonLeft=0,bleedLeft=0,renewLeft=0;
            bool deep=false;
            foreach(var e in u.effects) {
                if(e.left<=0)continue;
                if(VitalArt.Venom(e.id)){
                    if(e.left>poisonLeft){venom=e.id;poisonLeft=e.left;}
                }else if(VitalArt.Wound(e.id)){
                    bleedLeft=Mathf.Max(bleedLeft,e.left);
                    deep|=e.id is "BHW2" or "expert_bleed";
                }else if(VitalArt.Renewal(e.id)||(string)e.config?["kind"]=="regen")
                    renewLeft=Mathf.Max(renewLeft,e.left);
                if(e.id is "A03I" or "A03M") {
                    float intensity=Mathf.Min(1f,e.left*1.7f);
                    var chest=HumanSocket(view).chest;
                    var center=chest?chest.position:body+Vector3.up*(height*.62f);
                    for(int i=0;i<4;i++) {
                        float angle=i*1.57f+phase*.85f;
                        fx.Glow(center+Radial(angle)*.56f+Vector3.up*(.15f*Mathf.Sin(phase*4f+angle)),
                            .24f,.37f,Gold,intensity*.67f,2,phase*.52f+i*.29f);
                    }
                } else if(e.id=="A0I2") fx.Seal(feet,.94f,Ivory,-phase,Mathf.Min(.6f,e.left),4);
            }
            if(poisonLeft>0)VitalArt.Emit(fx,body,contact,height,phase,Mathf.Min(1,poisonLeft*4),u.id,venom,false,ref HumanSocket(view).poison);
            if(bleedLeft>0)VitalArt.Emit(fx,body,contact,height,phase,Mathf.Min(1,bleedLeft*4),u.id,null,deep,ref HumanSocket(view).blood);
            bool reef=u.auraIds.Contains("A007")||u.auraIds.Contains("A07V");
            if(renewLeft>0||u.hp<u.maxHp&&(u.auraRegen>0||reef||u.auraIds.Contains("A0B0")||u.auraIds.Contains("A10D")))
                VitalArt.Renew(fx,body,height,phase,renewLeft>0?Mathf.Min(1,renewLeft*4):.84f,u.auraIds.Contains("A10D"),reef);
        }
        foreach(var hut in match.Huts) {
            if(!hut.paid||hut.hp<=0||!match.TeamHuman[hut.team]||match.Aspects[hut.team]!=0||
               match.Lines[hut.kind].building!="h006"||!FogVisible(hut.position))continue;
            Vector3 point=World(hut.position);
            if(!HumanScreenVisible(camera,point))continue;
            fx.Seal(point,2.1f,Cyan,time,.62f,5);
            for(int i=0;i<3;i++) {
                var axis=Radial(time*.46f+i*2.0944f);
                fx.Crest(point+axis*1.72f+Vector3.up*1.1f,Vector3.Cross(Vector3.up,axis),Vector3.up,
                    1.0f,Cyan,.56f);
            }
        }

        foreach(var shot in match.Shots) {
            if(shot.weapon?.missile!=HumanLightningPath||!ShowBeam036(shot))continue;
            var start=World(shot.start)+Vector3.up*shot.startHeight;
            var end=World(shot.end)+Vector3.up*shot.endHeight;
            if(!HumanScreenVisible(camera,start,.32f)&&!HumanScreenVisible(camera,end,.32f))continue;
            if(shot.start!=shot.end)fx.Lightning(start,end,shot.age,Fade(shot.age,shot.duration));
            fx.Glow(end,.62f,.60f,Cyan,Fade(shot.age,shot.duration)*1.3f);
            fx.Spray(end,shot.age,Cyan,8,2f,shot.duration);
        }
        foreach(var p in match.Pulses) {
            if(!IsAuthoredHumanPulse(p.fx)||!ShowLegacyPulse036(p))continue;
            var point=World(p.position);
            if(!HumanScreenVisible(camera,point,.33f))continue;
            units.TryGetValue(p.visualUnitId,out var target);
            RenderHumanPulse(fx,p,point,target);
            Art036.rendered.Add(p.id);
        }
        RenderAuthoredOrcFx(fx,camera,time,alpha);
        RenderAuthoredUndeadFx(fx,camera,time,alpha);
        RenderAuthoredElfFx(fx,camera,time,alpha);
        RenderNorthernNaturePulses(fx,camera);
        RenderElementalCorruptedSpells(fx,camera,time,alpha);
        if(fx.HasRaceSpells)RenderRemainingRaceSpells(fx,camera,time,alpha);
        RenderEluneStarfall(fx,camera);
        RenderMechFlameLines(fx,camera);
        RenderRosterProjectiles(fx,camera,time,alpha);
        RenderPrimarchEffects(fx,camera);
        RenderRandomiusMagic(fx,camera,alpha);
        RenderWeaverSilk(fx,camera);
        fx.FinishBattle();
    }

    static bool IsAuthoredHumanPulse(string key)=>key is "resurrect" or "resurrect_caster" or "heal_direct" or "heal" or "defend" or "cleave"
        or "human:deflect" or "human:blast" or "human:prayer" or "human:fire" or "human:holy"
        or "human:muster" or "human:reinforce" or HumanLightningPath or HumanMatch.PandaFocusFx;

    void RenderHumanPulse(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 point,PcModel target) {
        float age=p.age, life=p.duration, fade=Fade(age,life);
        switch(p.fx) {
        case HumanMatch.PandaFocusFx:
            var chest=target?HumanSocket(target).chest:null;
            if(chest)point=chest.position;
            else if(target)point=target.transform.position+Vector3.up*Mathf.Max(.8f,target.ClassicHeight*.62f);
            else point+=Vector3.up*1.3f;
            Vector3 front=Vector3.Cross(fx.Right,fx.Up)*.48f;
            PaintPandaFocusHit(fx,point-front,p);
            break;
        case HumanLightningPath:
            var from=World(p.visualSourcePosition)+Vector3.up*p.visualStartHeight;
            var to=point+Vector3.up*p.visualEndHeight;
            if(!FogVisible(p.visualSourcePosition))break;
            if((to-from).sqrMagnitude>.0001f)fx.Lightning(from,to,age,fade);
            fx.Glow(to,.62f,.60f,Cyan,fade*1.3f);
            fx.Spray(to,age,Cyan,8,2f,life);
            break;
        case "cleave":
            var center=point+Vector3.up*.94f;
            float sweep=Mathf.Clamp01(age/life);
            float reach=Mathf.Clamp(p.radius*.66f,1.25f,3.9f);
            ImpactArc(fx,center,fx.Right*reach,(Vector3.forward*.78f+Vector3.up*.28f)*reach,
                -.4f+sweep*2,2.55f,.15f,Ember,Ivory,fade);
            fx.Spray(center,age,Gold,7,3.9f,life);
            break;
        case "defend":
        case "human:deflect":
            if(target&&HumanShieldPoint(target,out var shield,out var normal)) {
                Vector3 x=Vector3.Cross(Vector3.up,normal).normalized;
                Vector3 y=Vector3.Cross(normal,x).normalized;
                float r=.25f+age*1.34f;
                fx.Quad(shield,x*r,y*r,Cyan,fade*1.3f,1,age);
                fx.Glow(shield,.39f,.32f,Ivory,Fade(age,.18f)*1.3f);
                fx.Spray(shield,age,Cyan,9,1.6f,life);
            } else fx.Glow((target?target.transform.position:point)+Vector3.up*1.1f,.32f,.38f,Cyan,fade);
            break;
        case "resurrect":
            float strength=Envelope(age,life);
            float height=target&&target.godotHeight>0?Mathf.Clamp(target.godotHeight,1.4f,6f):2.4f;
            fx.Seal(point,1.41f,Ivory,-age,strength,8);
            fx.Column(point,height*.91f,.64f,Ivory,strength*.76f);
            fx.Rising(point,age*1.38f,Ivory,15,1.28f,height,strength);
            float crestAge=age-.36f;
            if(crestAge>0)fx.Crest(point+Vector3.up*(height+.16f+crestAge*.35f),
                fx.Right,fx.Up,1.12f,Ivory,Envelope(crestAge,life-.36f));
            break;
        case "resurrect_caster":
            fx.Seal(point,1.46f,Gold,age,Fade(age,1.3f),6);
            break;
        case "heal":
            var healAt=target?target.transform.position:point;
            VitalArt.Renew(fx,healAt,2.95f,age,Mathf.Min(1,(life-age)*4));
            fx.Ground(healAt,1.36f,Green,fade*.66f,1,age);
            fx.Glow(healAt+Vector3.up*(.62f+age*2),.46f,.83f,Green,fade*.63f);
            break;
        case "heal_direct":
            var receive=target?HumanSocket(target).chest:null;
            Vector3 end=receive?receive.position:point+Vector3.up*1.2f;
            if(units.TryGetValue(p.visualSourceId,out var source)&&source&&source.gameObject.activeInHierarchy
                &&FogVisible(p.visualSourcePosition)) {
                var hand=HumanSocket(source).hand;
                Vector3 start=hand?hand.position:source.transform.position+Vector3.up*1.5f;
                if(age<.36f) {
                    float arrival=age/.36f;
                    for(int i=0;i<7;i++) {
                        float t=Mathf.Clamp01(arrival-i*.064f);
                        var spark=Vector3.Lerp(start,end,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*.82f;
                        fx.Glow(spark,.29f-i*.021f,.34f-i*.023f,Green,.94f-i*.11f);
                    }
                }
            }
            fx.Glow(end,.63f,.74f,Green,Envelope(age-.16f,1.1f)*.92f);
            fx.Rising(point,age,Green,9,.76f,2.1f,fade);
            break;
        case "human:blast":
            fx.Ground(point,Mathf.Lerp(.7f,p.radius*1.27f,Mathf.Clamp01(age/life)),Purple,fade*1.45f,1,age);
            fx.Glow(point+Vector3.up*.63f,1.6f,1.25f,Purple,Fade(age,.4f)*1.9f);
            fx.Spray(point+Vector3.up*.32f,age,Purple,27,6.8f,.94f);
            break;
        case "human:fire":
            SpellMotion.Burn(fx,point,Mathf.Clamp(p.radius,.84f,6),1.69f,age,1-age/Mathf.Max(.01f,life),
                Application.isMobilePlatform?5:7,Ember);
            break;
        case "human:holy":
            fx.Ground(point,Mathf.Lerp(1f,p.radius*1.22f,Mathf.Clamp01(age/life)),Gold,fade,1,age);
            fx.Column(point,3.8f,.68f,Ivory,fade*.69f);
            break;
        case "human:prayer":
            fx.Ground(point,Mathf.Lerp(1f,p.radius*1.22f,Mathf.Clamp01(age/life)),Ivory,fade,1,-age);
            fx.Seal(point,1.63f,Gold,age,fade,8);
            fx.Column(point,3.6f,.87f,Gold,fade*.7f);
            fx.Crest(point+Vector3.up*3.58f,fx.Right,fx.Up,1.44f,Ivory,Envelope(age,life));
            break;
        case "human:muster":
        case "human:reinforce":
            Color tint=p.fx=="human:muster"?Gold:Cyan;
            fx.Seal(point,1.52f,tint,age,fade,8);
            fx.Column(point,2.9f,.61f,tint,fade*.69f);
            fx.Crest(point+Vector3.up*(2.5f+age*.34f),fx.Right,fx.Up,1.18f,tint,fade);
            break;
        }
    }

    static void PaintPandaFocusHit(BattleVfxBatch fx,Vector3 point,HumanMatch.Pulse pulse){
        float age=pulse.age;
        float opacity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,pulse.duration,age));
        float radius=Mathf.Lerp(.83f,.44f,Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.11f)));
        Vector3 OnRing(float angle)=>point+(fx.Right*Mathf.Cos(angle)+fx.Up*Mathf.Sin(angle))*radius;
        const int segments=20;
        var prior=OnRing(0);
        for(int i=1;i<=segments;i++){
            var next=OnRing(i*Mathf.PI*2/segments);
            fx.Stroke(prior,next,.048f,pulse.color,opacity);
            prior=next;
        }
        for(int i=0;i<4;i++){
            var axis=i==0?fx.Right:i==1?-fx.Right:i==2?fx.Up:-fx.Up;
            fx.Stroke(point+axis*radius*.71f,point+axis*radius*1.26f,.061f,Ivory,opacity);
        }
        float flash=1-Mathf.Clamp01(age/.14f);
        if(flash>0)fx.Glow(point,.38f,.38f,pulse.color,flash);
        if(age<.30f)fx.Spray(point,age,pulse.color,Application.isMobilePlatform?4:7,3.3f,.30f);
    }
}
}
