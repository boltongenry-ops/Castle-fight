using System.Collections.Generic;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    sealed class OrcNetView {
        internal readonly OrcRopeNet rope=new OrcRopeNet();
        internal Vector3 body,direction;
        internal readonly OrcNetFit fit=new OrcNetFit();
        internal Renderer[] renderers;
        internal float nextSample;
        internal PcModel actor;
        internal int frame;
    }

    static readonly Color OrcBlood=new Color(1f,.19f,.065f);
    static readonly Color OrcAcid=new Color(.67f,.98f,.15f);
    static readonly Color OrcSand=new Color(.95f,.61f,.31f);
    static readonly Color OrcViolet=new Color(.59f,.38f,1f);

    void RenderAuthoredOrcFx(BattleVfxBatch fx,Camera camera,float time,float alpha) {
        var state=HumanFx;
        int frame=++state.orcFxFrame;
        float delta=Mathf.Min(Time.deltaTime,.045f);
        foreach(var shot in match.Shots) {
            if(match.RosterProjectile(shot)!=null)continue;
            if(!IsAuthoredOrcShot(shot))continue;
            if(shot.hit) {
                if(shot.kind==5&&units.TryGetValue(shot.target,out var targetView)
                   &&state.orcNetFlights.TryGetValue(shot.id,out var landing)&&landing.actor==targetView
                   &&match.VisualUnit036(shot.target) is HumanMatch.Unit target
                   &&target.effects.Exists(e=>e.left>0&&IsOrcNetEffect(e.id))
                   &&!state.orcNets.ContainsKey(shot.target))state.orcNets.Add(shot.target,landing);
                continue;
            }
            float t=Mathf.Clamp01((shot.age-(1-alpha)*.05f)/shot.duration);
            Vector3 point=PcShotView.Position(shot,t,World);
            if(shot.kind==5&&CinnabarStart(shot,out var hand))
                point+=(hand-World(shot.start)-Vector3.up*shot.startHeight)*(1-t);
            if(!FogVisible(Vector2.Lerp(shot.start,shot.end,t))||!HumanScreenVisible(camera,point))continue;
            if(shot.kind==5) {
                units.TryGetValue(shot.target,out var actor);
                var direction=NetFacing(camera,World(shot.start)-World(shot.end));
                var net=OrcNetFor(state.orcNetFlights,shot.id,actor,direction,frame);
                float deploy=Mathf.Lerp(.19f,1f,Mathf.SmoothStep(0,1,t));
                net.rope.Fly(point,net.direction,net.body,deploy,delta);
                if(orcMarks.TryGetValue(shot,out _)&&units.TryGetValue(shot.sourceId,out var hunter)&&hunter)
                    CinnabarThrow(fx,point,time,hunter.raw=="n02G",deploy);
                net.rope.DrawFlight(fx,1);
                continue;
            }
            DrawOrcMissile(fx,shot,t);
        }
        state.incomingOrcNets.Clear();
        RenderOnlineOrcMissiles(fx,camera,state,frame,delta);
        int poseSamples=2;
        float now=Time.unscaledTime;
        foreach(var u in match.Units) {
            if(u.hp<=0||!units.TryGetValue(u.id,out var view)||!ShowUnitArt036(u,view))continue;
            Vector3 body=view.transform.position;
            if(!HumanScreenVisible(camera,body))continue;
            float height=Mathf.Clamp(view.godotHeight>0?view.godotHeight:2.5f,1.3f,7f);
            float radius=Mathf.Clamp(height*.39f,.8f,2.1f);
            var feet=World(u.position);
            float phase=time+u.id*.17f;
            DrawOrcAuras(fx,u,feet,radius,phase);
            if(u.stasisLeft>0)DrawOrcStasis(fx,body,height,radius,phase,Mathf.Min(1,u.stasisLeft*5f));
            foreach(var e in u.effects) {
                if(e.left<=0)continue;
                if(IsOrcNetEffect(e.id)&&!state.incomingOrcNets.Contains(u.id)) {
                    var net=OrcNetFor(state.orcNets,u.id,view,-camera.transform.forward,frame);
                    float floor=feet.y+.07f;
                    if(poseSamples>0&&now>=net.nextSample) {
                        poseSamples--;
                        net.nextSample=now+.16f+(u.id&3)*.016f;
                        view.SampleNetPose(fx.NetPoseMesh,state.orcPoseVertices,state.orcPoseTriangles,
                            state.orcPoseVerticesUsed,net.renderers,state.orcPoseSample,floor);
                        net.fit.Follow(state.orcPoseSample);
                    }
                    net.rope.DrawWrap(fx,view.transform,net.fit,floor,Mathf.Min(1,e.left*5f),delta);
                    continue;
                }
                DrawOrcStatus(fx,e.id,body,height,radius,phase,Mathf.Min(1,e.left*3f));
            }
        }
        ExpireOrcNets(state.orcNets,state.orcExpired,frame);
        ExpireOrcNets(state.orcNetFlights,state.orcExpired,frame);
        foreach(var p in match.Pulses) {
            if(!IsAuthoredOrcPulse(p.fx)||!ShowLegacyPulse036(p))continue;
            var point=World(p.position);
            if(!HumanScreenVisible(camera,point,.33f))continue;
            DrawOrcPulse(fx,p,point);
            Art036.rendered.Add(p.id);
        }
    }

    void RenderOnlineOrcMissiles(BattleVfxBatch fx,Camera camera,HumanVisuals state,int frame,float delta) {
        foreach(var pair in projectileTracks) {
            var track=pair.Value;
            if(track.rosterArt!=null||track.orcArt==null||projectileRender<track.born||projectileRender>=track.orcImpact)continue;
            var pose=OrcViewSample(track,projectileRender);
            if(!FogVisible(new Vector2(pose.position.x,-pose.position.z))||!HumanScreenVisible(camera,pose.position))continue;
            float progress=Mathf.Clamp01((projectileRender-track.born)/track.orcFlight);
            if(track.orcArt=="net") {
                if(track.orcTarget>0)state.incomingOrcNets.Add(track.orcTarget);
                units.TryGetValue(track.orcTarget,out var actor);
                var net=OrcNetFor(state.orcNetFlights,pair.Key,actor,NetFacing(camera,-(pose.rotation*Vector3.forward)),frame);
                float deploy=Mathf.Lerp(.19f,1f,Mathf.SmoothStep(0,1,progress));
                net.rope.Fly(pose.position,net.direction,net.body,deploy,delta);
                if(track.socketDelta.sqrMagnitude>.000001f)CinnabarThrow(fx,pose.position,Time.time,track.socketRaw=="n02G",deploy);
                net.rope.DrawFlight(fx,1);
                continue;
            }
            Color color=track.orcArt=="steal"?OrcViolet:track.orcArt=="acid"?OrcAcid:Ember;
            for(int i=6;i>=0;i--) {
                var point=OrcViewSample(track,Mathf.Max(track.born,projectileRender-i*.024f)).position;
                DrawOrcMissileGlow(fx,point,color,track.orcArt=="fire",i,progress);
            }
        }
    }

    static bool IsOrcNetEffect(string id)=>HumanMatch.IsOrcNet(id);
    static bool IsAuthoredOrcShot(HumanMatch.Shot shot)=>HumanMatch.OrcProjectileArt(shot)!=null;
    static bool ReplaceOrcShot(HumanMatch.Shot shot)=>IsAuthoredOrcShot(shot)&&!shot.incendiary;
    static bool IsAuthoredOrcPulse(string key)=>key?.StartsWith("orc:",System.StringComparison.Ordinal)==true;

    static Vector3 NetFacing(Camera camera,Vector3 incoming) {
        var front=Vector3.ProjectOnPlane(-camera.transform.forward,Vector3.up).normalized;
        var flight=Vector3.ProjectOnPlane(incoming,Vector3.up).normalized;
        if(Vector3.Dot(front,flight)<0)flight=-flight;
        return (front+flight*.42f).normalized;
    }

    static OrcNetView OrcNetFor(Dictionary<int,OrcNetView> active,int id,PcModel actor,Vector3 direction,int frame) {
        if(!active.TryGetValue(id,out var net)||net.actor!=actor) {
            float height=actor?Mathf.Max(1.3f,actor.godotHeight,actor.ClassicHeight):2.5f;
            var size=new Vector3(height*1.10f,height,height*1.10f);
            net=new OrcNetView {
                actor=actor,direction=Vector3.ProjectOnPlane(direction,Vector3.up),
                body=size*.48f,
                renderers=actor?actor.GetComponentsInChildren<Renderer>(true):System.Array.Empty<Renderer>()
            };
            net.fit.SetFallback(Vector3.up*height*.50f,size*.50f);
            active[id]=net;
        }
        net.frame=frame;
        return net;
    }

    static void ExpireOrcNets(Dictionary<int,OrcNetView> active,List<int> expired,int frame) {
        expired.Clear();
        foreach(var entry in active)if(entry.Value.frame!=frame)expired.Add(entry.Key);
        foreach(int id in expired)active.Remove(id);
    }

    void DrawOrcMissile(BattleVfxBatch fx,HumanMatch.Shot shot,float progress) {
        Color color=shot.kind==6?OrcViolet:shot.kind==7?OrcAcid:Ember;
        for(int i=6;i>=0;i--) {
            var p=PcShotView.Position(shot,Mathf.Max(0,progress-i*.035f),World);
            DrawOrcMissileGlow(fx,p,color,shot.incendiary,i,progress);
        }
    }

    static void DrawOrcMissileGlow(BattleVfxBatch fx,Vector3 point,Color color,bool fire,int i,float progress) {
        float size=.58f-i*.068f;
        fx.Glow(point,size,size,i==0&&fire?Gold:color,.98f-i*.1f,i==0?0:3,progress*8f+i);
    }

    static void DrawOrcAuras(BattleVfxBatch fx,HumanMatch.Unit u,Vector3 feet,float radius,float phase) {
        if(u.auraIds.Contains("Aakb")) {
            float wave=Mathf.Repeat(phase*1.65f,1);
            fx.Ground(feet,radius*(1+wave*.40f),Ember,Fade(wave,1)*.84f,1,phase);
            var direction=u.team==0?Vector3.right:Vector3.left;
            for(int i=-1;i<=1;i++) {
                var p=feet+Vector3.up*(.08f+wave*.24f)+Vector3.forward*i*.33f;
                var tip=p+direction*.3f;
                fx.Stroke(p+Vector3.forward*.115f,tip,.05f,OrcSand,Fade(wave,1));
                fx.Stroke(p-Vector3.forward*.115f,tip,.05f,OrcSand,Fade(wave,1));
            }
        }
        if(u.auraIds.Contains("A034")) {
            fx.Ground(feet,radius*1.13f,OrcSand,.6f,1,phase);
            for(int i=0;i<6;i++) {
                var radial=Radial(i*1.0472f+phase*.42f);
                var side=Vector3.Cross(radial,Vector3.up);
                var p=feet+radial*radius+Vector3.up*(.22f+.12f*Mathf.Sin(phase*4f+i));
                var tip=p+radial*.27f+Vector3.up*.29f;
                fx.Stroke(p-side*.19f,tip,.082f,OrcSand,.8f);
                fx.Stroke(p+side*.19f,tip,.065f,Gold,.8f);
                fx.Stroke(p-side*.19f,p+side*.19f,.05f,Ember,.67f);
            }
        }
    }

    static void DrawOrcStatus(BattleVfxBatch fx,string id,Vector3 body,float height,float radius,float phase,float opacity) {
        if(id is "A02M" or "A02I" or "aspect_orc_honor") {
            Color color=id=="A02I"?OrcBlood:Ember;
            float speed=id=="A02I"?7.5f:2.1f;
            for(int i=0;i<3;i++) {
                float angle=phase*speed+i*2.0944f;
                float lift=height*(.35f+i*.17f);
                var p=body+Vector3.up*lift;
                var first=p+Radial(angle)*radius;
                for(int j=1;j<=4;j++) {
                    var next=p+Radial(angle+j*.27f)*radius+Vector3.up*(j*.025f);
                    fx.Stroke(first,next,.061f,color,opacity*(.23f+j*.14f));
                    first=next;
                }
            }
            if(id=="aspect_orc_honor")fx.Seal(body,radius,Gold,phase,opacity*.66f,5);
        } else if(id=="A030") {
            VitalArt.Poisoned(fx,body,height,phase,opacity);
        }
    }

    static void DrawOrcStasis(BattleVfxBatch fx,Vector3 body,float height,float radius,float phase,float strength) {
        fx.Seal(body,radius,OrcViolet,-phase,strength,5);
        for(int i=0;i<3;i++) {
            float lift=height*(.20f+i*.24f);
            fx.Ground(body+Vector3.up*lift,radius*(.86f+i*.10f),OrcViolet,strength*.76f,1,phase+i*.36f);
            var edge=body+Radial(phase+i*2.0944f)*radius;
            fx.Stroke(edge+Vector3.up*.28f,edge+Vector3.up*(height*.91f),.055f,Cyan,strength*.62f);
        }
    }

    void DrawOrcPulse(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 ground) {
        var body=ground;
        if(units.TryGetValue(p.visualUnitId,out var actor)&&actor)
            body=actor.transform.position;
        var point=body+Vector3.up*(actor?Mathf.Clamp(actor.godotHeight*.52f,.8f,3.8f):1.2f);
        bool hasSource=units.TryGetValue(p.visualSourceId,out var caster)&&caster
            &&caster.gameObject.activeInHierarchy&&FogVisible(p.visualSourcePosition);
        var origin=hasSource?caster.transform.position+Vector3.up*1.25f:point;
        float age=p.age,fade=Fade(age,p.duration);
        switch(p.fx) {
        case "orc:steal":
            if(hasSource){
                float flight=Mathf.Clamp01(age/.44f);
                var spark=Vector3.Lerp(point,origin,flight)+Vector3.up*Mathf.Sin(flight*Mathf.PI);
                fx.Glow(spark,.59f,.69f,OrcViolet,fade);
                fx.Lightning(point,spark,age,fade,7,1.15f);
            }
            SkillCues.Twist(fx,ground,1.33f,2.4f,1-Mathf.Clamp01(age/p.duration),OrcViolet,fade,2);
            break;
        case "orc:stasis":
            DrawOrcStasis(fx,body,2.68f,1.38f,age,fade);
            break;
        case "orc:blessing":
            SpellMotion.Surge(fx,body,1.46f,3.54f,age,fade,Gold);
            fx.Column(body,2.87f,.49f,Ivory,fade);
            break;
        case "orc:honor":
            if(hasSource)fx.Stroke(origin,Vector3.Lerp(origin,point,Mathf.Clamp01(age*3.1f)),.117f,OrcBlood,fade);
            for(int i=-1;i<=1;i+=2){
                var edge=point+fx.Right*(i*1.14f);
                fx.Stroke(edge-Vector3.up*.83f,edge+Vector3.up*.91f+fx.Right*(i*.61f),.19f,OrcBlood,fade);
                fx.Spray(edge,age,Gold,4,2.66f,.63f);
            }
            break;
        case "orc:stomp":
            fx.Ground(ground,Mathf.Lerp(.5f,p.radius,age/p.duration),OrcSand,fade,1,age);
            for(int i=0;i<9;i++) {
                var axis=Radial(i*2.39996f);
                var bend=ground+axis*(.7f+age)+Vector3.up*.12f;
                var end=bend+axis*(1.3f+age)+Vector3.Cross(axis,Vector3.up)*.42f;
                fx.Stroke(ground+axis*.3f,bend,.092f,Ember,fade);
                fx.Stroke(bend,end,.072f,OrcSand,fade);
            }
            fx.Spray(ground+Vector3.up*.18f,age,OrcSand,20,4.2f,p.duration);
            break;
        case "orc:fire":
        case "orc:acid":
            bool acid=p.fx=="orc:acid";
            var color=acid?OrcAcid:Ember;
            fx.Ground(ground,p.radius,color,fade*.62f,0,age);
            fx.Spray(ground+Vector3.up*.15f,age,color,acid?13:24,3.9f,.74f);
            for(int i=0;i<(acid?8:11);i++) {
                var position=ground+Radial(i*2.39996f+age*.3f)*p.radius*(.22f+i%4*.19f);
                fx.Glow(position+Vector3.up*(.35f+age*.77f),.55f+age*.4f,.52f+age*.39f,
                    acid?new Color(.37f,.54f,.09f):new Color(.34f,.21f,.14f),fade*.72f,3,age+i*.24f);
                if(!acid)fx.Glow(position+Vector3.up*.57f,.44f,.83f,i%2==0?Ember:Gold,fade*.8f,2,age+i*.4f);
            }
            break;
        case "orc:critical":
            var line=hasSource?(point-origin).normalized:fx.Right;
            fx.Stroke(point-line*.85f+Vector3.up*.56f,point+line*.85f-Vector3.up*.48f,.19f,OrcBlood,fade);
            fx.Stroke(point-line*.76f+Vector3.up*.47f,point+line*.76f-Vector3.up*.42f,.058f,Ivory,fade);
            fx.Spray(point,age,Ember,13,3.2f,.65f);
            break;
        case "orc:poison":
            fx.Glow(point,.43f,.51f,OrcAcid,fade);
            SpellMotion.Acid(fx,body,1.67f,Mathf.Clamp01(age/p.duration),fade,OrcAcid);
            break;
        case "orc:resist":
            var normal=hasSource?(origin-point).normalized:Vector3.Cross(fx.Right,fx.Up);
            var across=Vector3.Cross(normal,Vector3.up).normalized;
            fx.Quad(point+normal*.38f,across*(.61f+age),Vector3.up*(.67f+age),OrcSand,fade,1,age);
            fx.Spray(point,age,OrcViolet,8,2f,.58f);
            break;
        default:
            var glow=p.fx=="orc:steal"||p.fx=="orc:stasis"?OrcViolet:p.fx=="orc:honor"?OrcBlood:Gold;
            fx.Seal(body,Mathf.Clamp(p.radius,.9f,2.1f),glow,age,fade,5);
            fx.Column(body,2.3f,.57f,glow,fade*.76f);
            fx.Rising(body,age,glow,11,1.25f,2.4f,fade);
            if(hasSource&&(p.fx=="orc:support"||p.fx=="orc:honor")&&age<.46f) {
                var tip=Vector3.Lerp(origin,point,Mathf.Clamp01(age/.30f));
                fx.Glow(tip,.45f,.48f,glow,fade);
                fx.Stroke(origin,tip,.072f,glow,fade*.8f);
            }
            break;
        }
    }
}
}
