using System.Collections.Generic;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    sealed class RosterFlight {
        public Vector3 start,oldEnd,end;
        public float age,oldDuration,duration;
        public int frame;
        public bool resolvedNative,sky;
        public GameObject native;
        public ClassicProjectileModel classic;
        public PcModel model;
    }
    readonly Dictionary<int,RosterFlight> rosterFlights=new Dictionary<int,RosterFlight>();
    readonly List<int> retiredRosterFlights=new List<int>();
    readonly Stack<RosterFlight> reusableRosterFlights=new Stack<RosterFlight>();

    void RenderRosterProjectiles(BattleVfxBatch fx,Camera camera,float time,float alpha) {
        int frame=Time.frameCount;
        foreach(var shot in match.Shots) {
            var art=match.RosterProjectile(shot);
            if(shot.duration<=0)continue;
            if(art==null) {
                if(fx.HasProjectileEnergy&&shot.kind is 2 or 3 or 5 or 6 or 7)
                    DrawExtraProjectileTexture(fx,camera,shot,time,alpha);
                continue;
            }
            if(!rosterFlights.TryGetValue(shot.id,out var flight)) {
                var start=World(shot.start)+Vector3.up*shot.startHeight;
                var end=RosterContact(shot);
                if(art.JadeTowerFire&&huts.TryGetValue(shot.sourceId,out var tower)&&tower) {
                    var mouth=HumanSocket(tower).jadeMouth;
                    if(mouth)start=mouth.position;
                }
                if(shot.age<=.11f&&units.TryGetValue(shot.sourceId,out var shooter)&&shooter) {
                    if(CinnabarStart(shot,out var origin)||DawnStart(shot,out origin))start=origin;
                    else if(art.shape==MissileShape.FrostBreath&&shot.reflections==0)
                        start=FrostBreathMuzzle(shooter,start,shot.end-shot.start);
                    else if(shooter.raw==HumanMatch.NerubSiegeUnit)start=NerubSiegeMuzzle(shooter);
                    else if(HumanHammerPoint(shooter,out var hammer))start=hammer;
                    else if(shot.reflections>0&&HumanShieldPoint(shooter,out var shield,out _))start=shield;
                }
                flight=reusableRosterFlights.Count>0?reusableRosterFlights.Pop():new RosterFlight();
                flight.start=start;
                flight.end=flight.oldEnd=end;
                flight.duration=flight.oldDuration=shot.duration;
                flight.age=shot.age;
                flight.resolvedNative=false;flight.sky=false;
                flight.native=null;
                flight.classic=null;
                flight.model=null;
                rosterFlights.Add(shot.id,flight);
            } else if(shot.age!=flight.age) {
                flight.oldEnd=flight.end;
                flight.end=RosterContact(shot);
                flight.oldDuration=flight.duration;
                flight.duration=shot.duration;
                flight.age=shot.age;
            }
            flight.frame=frame;
            var age=Mathf.Max(0,shot.age-(1-alpha)*.05f);
            var duration=Mathf.Lerp(flight.oldDuration,flight.duration,alpha);
            var endPoint=Vector3.Lerp(flight.oldEnd,flight.end,alpha);
            if(shot.kind==1) {
                PresentRosterNative(flight,shot,art,endPoint,endPoint-flight.start,RosterVisible(camera,endPoint));
                DrawRosterTracer(fx,camera,art,flight.start,endPoint,age,duration);
                continue;
            }
            if(shot.chaosSpell=="hand-stone"&&age>=duration*.72f&&age<duration) {
                if(flight.native)flight.native.SetActive(false);
                continue;
            }
            if(shot.hit&&age>=duration) {
                if(flight.native) {
                    flight.native.transform.position=endPoint;
                    FinishRosterNative(flight,RosterVisible(camera,endPoint));
                }
                if(!DrawRosterHdImpact(art,endPoint,age-duration))DrawRosterImpact(fx,camera,art,endPoint,age-duration);
                continue;
            }
            float p=Mathf.Clamp01(age/Mathf.Max(.001f,duration));
            float arc=Vector2.Distance(shot.start,shot.end)*shot.arc;
            var head=Arc(flight.start,endPoint,arc,p);
            if(!RosterVisible(camera,head)) {
                if(flight.native)flight.native.SetActive(false);
                continue;
            }
            var tail=Arc(flight.start,endPoint,arc,Mathf.Max(0,p-RosterTrailTime(art,duration*.07f)/duration));
            var direction=p>.002f?head-tail:Arc(flight.start,endPoint,arc,.04f)-head;
            if(!FogVisible(new Vector2(tail.x,-tail.z)))tail=head;
            bool original=PresentRosterNative(flight,shot,art,head,direction,true);
            if(flight.sky&&age<.024f){flight.native.SetActive(false);continue;}
            if(HdArt040&&!(original&&DawnShaft(art.key,flight.classic))&&(!original||!Application.isMobilePlatform||art.shape is MissileShape.Ice or MissileShape.FrostBreath or MissileShape.Ember or MissileShape.Venom))
                original|=DrawHdFlight040(art,shot.weapon.missile,head,direction,age);
            DrawRosterMissile(fx,art,head,tail,direction,time+shot.id*.14f,original);
            if((art.key=="n01O"||art.key=="n02G")&&HdModels.Active&&orcMarks.TryGetValue(shot,out _))CinnabarFlight(fx,head,tail,time,art.key=="n02G");
        }

        retiredRosterFlights.Clear();
        foreach(var item in rosterFlights)if(item.Value.frame!=frame)retiredRosterFlights.Add(item.Key);
        foreach(int id in retiredRosterFlights) {
            var flight=rosterFlights[id];
            FinishRosterNative(flight,false);
            if(reusableRosterFlights.Count<128)reusableRosterFlights.Push(flight);
            rosterFlights.Remove(id);
        }

        foreach(var pair in projectileTracks) {
            var track=pair.Value;
            var art=track.rosterArt;
            if(projectileRender<track.born)continue;
            var pose=DawnView(track,projectileRender);
            if(art==null) {
                if(fx.HasProjectileEnergy&&track.extraTexture!=null) {
                    var prior=DawnView(track,Mathf.Max(track.born,projectileRender-.061f)).position;
                    DrawExtraProjectileTexture(fx,camera,track.extraTexture,pose.position,prior,time,projectileRender-track.orcImpact);
                }
                continue;
            }
            if(track.hitscan) {
                DrawRosterTracer(fx,camera,art,DawnView(track,track.born).position,
                    DawnView(track,track.orcImpact).position,projectileRender-track.born,track.orcFlight);
                continue;
            }
            if(projectileRender>=track.orcImpact) {
                if(!DrawRosterHdImpact(art,pose.position,projectileRender-track.orcImpact))
                    DrawRosterImpact(fx,camera,art,pose.position,projectileRender-track.orcImpact);
                continue;
            }
            if(track.rosterCutoff<1&&projectileRender-track.born>=track.orcFlight*track.rosterCutoff)continue;
            if(!RosterVisible(camera,pose.position))continue;
            var tail=DawnView(track,Mathf.Max(track.born,projectileRender-RosterTrailTime(art,.06f))).position;
            var direction=pose.position-tail;
            if(direction.sqrMagnitude<.0001f)direction=pose.rotation*Vector3.forward;
            if(!FogVisible(new Vector2(tail.x,-tail.z)))tail=pose.position;
            if(track.sky&&projectileRender-track.born<.024f)continue;
            bool original=onlineProjectiles.TryGetValue(pair.Key,out var source)&&source&&source.activeSelf;
            if(HdArt040&&!(original&&DawnShaft(art.key,track.nativeModel))&&(!original||!Application.isMobilePlatform||art.shape is MissileShape.Ice or MissileShape.FrostBreath or MissileShape.Ember or MissileShape.Venom)){
                HdModels.ShotPaths.TryGetValue(pair.Key,out string path);
                original|=DrawHdFlight040(art,path,pose.position,direction,projectileRender-track.born);
            }
            DrawRosterMissile(fx,art,pose.position,tail,direction,time+pair.Key*.14f,original);
            if((art.key=="n01O"||art.key=="n02G")&&HdModels.Active&&track.socketDelta.sqrMagnitude>.000001f)CinnabarFlight(fx,pose.position,tail,time,art.key=="n02G");
        }
    }

    bool PresentRosterNative(RosterFlight flight,HumanMatch.Shot shot,RangedArt art,Vector3 position,Vector3 direction,bool visible) {
        if(!visible) {
            if(flight.native)flight.native.SetActive(false);
            return false;
        }
        if(!flight.resolvedNative) {
            flight.resolvedNative=true;
            if(art.key=="o009"&&shot.reflections==0&&HdModels.Active&&orcMarks.TryGetValue(shot,out _)){
                flight.native=MeridianHuman.Skythorn(visuals.transform);
                flight.sky=flight.native!=null;
            }
            var prefab=flight.sky?null:RosterNativePrefab(art,shot.weapon.missile,shot.team);
            if(prefab) {
                flight.native=Instantiate(prefab,visuals.transform);
                PolishProjectile(flight.native,art);
                flight.classic=flight.native.GetComponent<ClassicProjectileModel>();
                FitDawnBolt(art.key,flight.classic);
                if(HdArt040&&flight.classic)flight.classic.UsePalette(HdMissilePalette(art,shot.weapon.missile));
                FitDawnArrow(art.key,flight.classic);
                flight.model=flight.native.GetComponent<PcModel>();
            }
        }
        if(!flight.native)return false;
        PlaceRosterModel(flight.native,flight.model,flight.classic,position,direction);
        if(flight.sky)flight.native.SetActive(shot.age>=.024f);
        return true;
    }

    bool DrawRosterHdImpact(RangedArt art,Vector3 point,float age){
        var camera=Camera.main;
        if(!HdArt040||!camera||!RosterVisible(camera,point))return false;
        string sheet=art.shape switch {
            MissileShape.Ember or MissileShape.Rocket or MissileShape.Shell or MissileShape.Boulder=>"incinerate",
            MissileShape.Ice or MissileShape.FrostBreath=>"slow",
            MissileShape.Venom or MissileShape.Spore=>"acid",
            MissileShape.Water=>"naga_wave_impact",
            MissileShape.Spark or MissileShape.Soul or MissileShape.Orb=>"boltimpact",
            _=>null
        };
        const float lifetime=.48f;
        if(sheet==null||age>=lifetime)return false;
        return DrawHdSheet040(sheet,point,Mathf.Max(0,age),Mathf.Clamp(art.width,.72f,1.4f),
            tint:HdMissilePalette(art,null),opacity:1-Mathf.SmoothStep(0,1,age/lifetime));
    }

    static void PlaceRosterModel(GameObject native,PcModel model,ClassicProjectileModel classic,Vector3 position,Vector3 forward) {
        native.transform.position=position;
        if(!native.activeSelf)native.SetActive(true);
        if(classic) {
            classic.Face(forward);
            classic.Play(false);
        } else if(model) {
            model.Face(new Vector2(forward.x,-forward.z),true);
            model.Play("Stand");
        } else if(forward.sqrMagnitude>.0001f)native.transform.rotation=Quaternion.LookRotation(forward);
    }

    void FinishRosterNative(RosterFlight flight,bool impact) {
        if(!flight.native)return;
        float life=impact&&flight.classic&&flight.native.activeSelf?flight.classic.Finish():0;
        Destroy(flight.native,life);
        flight.native=null;
        flight.model=null;
        flight.classic=null;
    }

    static float RosterTrailTime(RangedArt art,float ordinary)=>art.JadeTowerFire?(art.JadeTowerAscended?.18f:.13f):art.shape switch {
        MissileShape.FrostBreath=>.118f,
        MissileShape.Venom=>.088f,
        _=>ordinary
    };

    Vector3 FrostBreathMuzzle(PcModel view,Vector3 original,Vector2 heading) {
        var rig=view.animatedRoot?view.animatedRoot.transform:view.transform;
        var sockets=HumanSocket(view);
        if(!sockets.lookedForMouth) {
            sockets.mouth=HumanVfxSockets.Find(rig,"Attack Ref")??HumanVfxSockets.Find(rig,"Head Ref")
                ??HumanVfxSockets.Find(rig,"Bone_Head");
            sockets.lookedForMouth=true;
        }
        var direction=new Vector3(heading.x,0,-heading.y).normalized;
        if(sockets.mouth)return sockets.mouth.position+direction*.48f;
        return original+direction*Mathf.Clamp(view.ClassicHeight*.32f,.48f,1.3f)+Vector3.up*.27f;
    }

    Vector3 RosterContact(HumanMatch.Shot shot) {
        if(shot.kind==3&&shot.weapon?.attack=="pierce"&&units.TryGetValue(shot.target,out var guard)&&HumanShieldPoint(guard,out var hit,out _))return hit;
        return World(shot.end)+Vector3.up*shot.endHeight;
    }
    static Vector3 Arc(Vector3 start,Vector3 end,float arc,float t)=>Vector3.Lerp(start,end,t)+Vector3.up*(4*arc*t*(1-t));
    bool RosterVisible(Camera camera,Vector3 p)=>FogVisible(new Vector2(p.x,-p.z))&&HumanScreenVisible(camera,p,.18f);

    void DrawRosterTracer(BattleVfxBatch fx,Camera camera,RangedArt art,Vector3 start,Vector3 end,float age,float duration) {
        if(age>duration||!RosterVisible(camera,end))return;
        if(!RosterVisible(camera,start)) {
            DrawRosterImpact(fx,camera,art,end,age);
            return;
        }
        float t=Mathf.Clamp01(age/Mathf.Max(.01f,duration));
        float a=Fade(age,duration)*.96f;
        var ray=Vector3.Lerp(start,end,Mathf.Clamp01(t*1.6f+.28f));
        var rear=Vector3.Lerp(start,end,Mathf.Clamp01(t*1.53f-.11f));
        switch(art.shape) {
        case MissileShape.Ember:
            for(int i=0;i<5;i++) {
                float p=i*.21f;
                fx.Glow(Vector3.Lerp(rear,ray,p),.45f+p*.25f,.53f+p*.28f,art.main,a,9,age*5+i*.6f);
            }
            break;
        case MissileShape.Spark:
            fx.Lightning(rear,ray,age,a,6,.83f);
            break;
        case MissileShape.Blade:
            DrawRosterMissile(fx,art,ray,rear,end-start,age);
            break;
        default:
            fx.Stroke(rear,ray,.075f*art.width,art.main,a);
            fx.Stroke(Vector3.Lerp(rear,ray,.52f),ray,.029f,art.edge,a);
            break;
        }
        if(art.shape!=MissileShape.Blade)DrawProjectileTexture(fx,art,ray,rear,end-start,age,a);
        fx.Glow(start,.33f,.25f,art.edge,Fade(age,.08f),6);
        fx.Glow(end,.36f,.42f,art.main,a);
    }

    void DrawRosterImpact(BattleVfxBatch fx,Camera camera,RangedArt art,Vector3 point,float age) {
        if(art.JadeTowerFire&&fx.HasRaceSpells) {
            if(age<.58f&&RosterVisible(camera,point))JadeFireImpact(fx,point,age,art.JadeTowerAscended);
            return;
        }
        float duration=art.shape switch {
            MissileShape.FrostBreath or MissileShape.Venom=>.40f,
            MissileShape.Shell or MissileShape.Boulder or MissileShape.Rocket=>.26f,
            _=>.19f
        };
        if(age>=duration||!RosterVisible(camera,point))return;
        float light=Fade(age,duration);
        if(fx.HasProjectileEnergy) {
            float size=art.ForgedBody?.28f:.48f;
            fx.Quad(point,fx.Right*(size+age*.64f),fx.Up*(size+age*.94f),art.edge,light*.51f,17+art.EnergyTile,1);
        }
        switch(art.shape) {
        case MissileShape.Arrow:case MissileShape.Bolt:case MissileShape.Spear:case MissileShape.Slug:
            fx.Glow(point,.22f,.33f,art.edge,light*.87f);
            fx.Spray(point,age,art.edge,3,2.1f,duration);
            break;
        case MissileShape.FrostBreath:
            fx.Glow(point,.96f+age*2.15f,.72f+age*.75f,art.edge,light*.86f,14,age);
            fx.Glow(point,.56f,.44f,art.main,light*.83f);
            fx.Spray(point,age,FrostWhite,8,4.7f,duration);
            break;
        case MissileShape.Venom:
            VenomSplash(fx,point,art.edge,age,duration);
            break;
        case MissileShape.Ice:
            fx.Glow(point,.48f,.72f,art.edge,light*.83f);
            fx.Spray(point,age,IceGlass,7,3.8f,duration);
            break;
        case MissileShape.Seed:case MissileShape.Spore:
            for(int i=0;i<4;i++) {
                var radial=Radial(i*1.5708f);
                ElfLeaf(fx,point+radial*(.2f+age*2.8f),Vector3.up+radial,.35f,art.edge,light);
            }
            break;
        case MissileShape.Shell:case MissileShape.Rocket:case MissileShape.Boulder:
            fx.Glow(point,.8f,.72f,art.main,light*.88f,7,age);
            fx.Glow(point,.44f,.42f,art.edge,light);
            fx.Spray(point,age,art.main,6,5.2f,duration);
            break;
        default:
            fx.Glow(point,.43f,.52f,art.main,light,.0f,age);
            fx.Spray(point,age,art.edge,4,3.60f,duration);
            break;
        }
    }

    static void DrawRosterMissile(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 travel,float time,bool original=false) {
        Vector3 forward=travel.sqrMagnitude>.00001f?travel.normalized:fx.Right;
        Vector3 side=Vector3.Cross(forward,Vector3.up).normalized;
        if(side.sqrMagnitude<.01f)side=fx.Right;
        if(art.JadeTowerFire&&fx.HasRaceSpells) {
            JadeFireFlight(fx,head,tail,forward,side,time,art.JadeTowerAscended);
            return;
        }
        TowerArt.Missile(fx,art.key,head,tail,forward,side,time);
        DrawProjectileTexture(fx,art,head,tail,forward,time,1);
        if(original) {
            DrawRosterEnhancement(fx,art,head,tail,forward,side,time);
            // The converted machine rocket contains its smoke and flame, but its body is invisible in flight.
            if(art.key=="n02J.1") {
                var up=Vector3.Cross(side,forward).normalized;
                MachineRocket(fx,art,head,tail,forward,side,up,time);
            }
            return;
        }
        Vector3 cross=Vector3.Cross(side,forward).normalized;
        float length=art.length,width=art.width;
        float turn=time*art.spin*11f;
        Vector3 roll=side*Mathf.Cos(turn)+cross*Mathf.Sin(turn);
        Vector3 rollUp=Vector3.Cross(forward,roll);
        Color main=art.main,edge=art.edge;
        switch(art.shape) {
        case MissileShape.Arrow:case MissileShape.Bolt:case MissileShape.Spear:
            FittedArrow(fx,art,head,tail,forward,side,cross);
            break;
        case MissileShape.Axe:case MissileShape.Hammer:case MissileShape.Blade:
            ThrownWeapon(fx,art,head,tail,forward,side,cross,turn);
            break;
        case MissileShape.Slug:
            fx.Stroke(head-forward*.40f*length,head,.085f*width,main,.96f);
            fx.Stroke(head-forward*.45f*length,head,.027f,edge,.97f);
            fx.Stroke(tail,head,.034f,main,.35f);
            break;
        case MissileShape.Rocket:case MissileShape.Shell:case MissileShape.Boulder:
            if(art.shape==MissileShape.Rocket)MachineRocket(fx,art,head,tail,forward,roll,rollUp,time);
            else ForgedOrdnance(fx,art,head,tail,forward,roll,rollUp,turn,time);
            break;
        case MissileShape.Ember:
            fx.Stroke(tail,head,.25f*width,main,.53f);
            fx.Quad(head-forward*.19f,side*.42f*width,forward*.56f*length,main,.95f,9,time);
            fx.Glow(head,.29f*width,.27f*length,edge,.95f,2,time);
            break;
        case MissileShape.FrostBreath:
            DrawFrostBreath(fx,art,head,tail,forward,side,time);
            break;
        case MissileShape.Ice:
            fx.Stroke(tail,head,.14f*width,main,.52f);
            fx.Stroke(head-forward*.84f*length,head,.19f*width,main,.94f);
            fx.Stroke(head-forward*.54f*length+roll*.08f,head,.087f,edge,1);
            for(int i=0;i<2+art.signature%2;i++)
                fx.Stroke(head-forward*(.52f+i*.14f)-roll*.16f,head-forward*(.20f+i*.12f),.043f,edge,.86f);
            break;
        case MissileShape.Spark:
            fx.Glow(head,.32f*width,.37f*length,edge,1);
            for(int i=0;i<2+art.signature%2;i++)
                fx.Lightning(head,Vector3.Lerp(head,tail,.68f)+roll*.21f*(i-1),time+i,.85f,3,.68f);
            break;
        case MissileShape.Venom:
            DrawVenomBolt(fx,art,head,tail,forward,side,time);
            break;
        case MissileShape.Spore:
        case MissileShape.Seed: {
            bool seed=art.shape==MissileShape.Seed;
            for(int i=0;i<3;i++) {
                float t=(i+1)*.27f;
                var p=Vector3.Lerp(head,tail,t)+roll*Mathf.Sin(turn+i)*(.16f+.15f*t);
                fx.Glow(p,(.17f+.1f*t)*width,.22f*length,main,.71f-t*.33f,7,time+i);
            }
            if(seed) {
                ElfLeaf(fx,head,forward,.64f*length,main,.99f);
                ElfLeaf(fx,head-forward*.26f,forward+roll*.62f,.35f,edge,.91f);
            } else {
                fx.Quad(head,roll*.34f*width,forward*.46f*length,main,1,7,time);
                fx.Glow(head,.21f*width,.26f,edge,.88f,6);
            }
            break;
        }
        case MissileShape.Skull:
            fx.Glow(head,.33f*width,.34f*length,main,.97f,6);
            fx.Glow(head+fx.Right*.105f,.088f,.1f,edge,.9f);
            fx.Glow(head-fx.Right*.105f,.088f,.1f,edge,.9f);
            fx.Stroke(tail,head,.17f,main,.44f);
            break;
        case MissileShape.Net:
            NatureSilk(fx,head,.61f*width,.72f*length,.91f,time);
            fx.Stroke(tail,head,.06f,main,.49f);
            break;
        case MissileShape.Wind:
        case MissileShape.Water:
            for(int i=0;i<(art.shape==MissileShape.Water?4:3);i++) {
                var p=head-forward*(.13f+i*.18f)*length+roll*(i*.13f);
                fx.Quad(p,side*.32f*width,forward*.36f*length,i==0?edge:main,.93f-i*.16f,12,time+i);
            }
            break;
        case MissileShape.Soul:
        case MissileShape.Wisp:
            fx.Stroke(tail,head,.17f*width,main,.73f);
            fx.Quad(head-forward*.14f,roll*.33f*width,forward*.46f*length,main,.90f,12,time);
            fx.Glow(head,.30f*width,.33f,edge,.91f,art.shape==MissileShape.Soul?6:0);
            if(art.signature>=1)fx.Glow(head-roll*.23f-forward*.24f,.19f,.21f,edge,.57f,7,time);
            break;
        default:
            fx.Glow(head,.42f*width,.35f*length,main,.96f,2,time);
            fx.Glow(head,.17f,.17f,edge,.97f,6,time);
            for(int i=0;i<art.signature+1;i++) {
                var p=Vector3.Lerp(head,tail,(i+1f)/(art.signature+2f));
                fx.Glow(p+roll*(.13f+i*.05f),.17f,.18f,main,.65f-i*.08f);
            }
            break;
        }
    }

    static void DrawProjectileTexture(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 travel,float time,float alpha) {
        if(!fx.HasProjectileEnergy)return;
        var planeNormal=Vector3.Cross(fx.Right,fx.Up);
        var axis=Vector3.ProjectOnPlane(travel,planeNormal).normalized;
        if(axis.sqrMagnitude<.001f)axis=fx.Up;
        var across=Vector3.Cross(axis,planeNormal);
        bool physical=art.ForgedBody||art.shape==MissileShape.Slug;
        float distance=Vector3.Distance(head,tail);
        float width=(physical?.18f:.34f)*art.width;
        float height=Mathf.Clamp(distance*.55f,physical?.21f:.36f,physical?.76f:1.04f)*art.length;
        var point=head-axis*height*(physical?.76f:.31f);
        float flicker=.90f+.10f*Mathf.Sin(time*27+art.signature);
        fx.Quad(point,across*width,axis*height,art.edge,alpha*flicker*(physical?.53f:.79f),17+art.EnergyTile,art.signature%2);
    }

    void DrawExtraProjectileTexture(BattleVfxBatch fx,Camera camera,RangedArt art,Vector3 point,Vector3 prior,float time,float impactAge) {
        if(!RosterVisible(camera,point))return;
        if(impactAge>=0) {
            if(impactAge<.19f)fx.Glow(point,.39f,.46f,art.edge,Fade(impactAge,.19f)*.51f,17+art.EnergyTile);
            return;
        }
        if((point-prior).sqrMagnitude<.0001f)return;
        if(!FogVisible(new Vector2(prior.x,-prior.z)))prior=point;
        DrawProjectileTexture(fx,art,point,prior,point-prior,time,.82f);
    }

    void DrawExtraProjectileTexture(BattleVfxBatch fx,Camera camera,HumanMatch.Shot shot,float time,float alpha) {
        float age=Mathf.Max(0,shot.age-(1-alpha)*.05f);
        float progress=Mathf.Clamp01(age/shot.duration);
        var start=CinnabarStart(shot,out var origin)||DawnStart(shot,out origin)?origin:World(shot.start)+Vector3.up*shot.startHeight;
        var end=World(shot.end)+Vector3.up*shot.endHeight;
        float arc=Vector2.Distance(shot.start,shot.end)*shot.arc;
        var point=Arc(start,end,arc,progress);
        var prior=Arc(start,end,arc,Mathf.Max(0,progress-.16f));
        DrawExtraProjectileTexture(fx,camera,RangedArt.ExtraTexture(shot.weapon?.missile,shot.chaosSpell,shot.kind),
            point,prior,time,shot.hit?age-shot.duration:-1);
    }
    static void DrawRosterEnhancement(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 forward,Vector3 side,float time) {
        switch(art.shape) {
        case MissileShape.FrostBreath:
            DrawFrostBreath(fx,art,head,tail,forward,side,time,true);
            break;
        case MissileShape.Venom:
            DrawVenomBolt(fx,art,head,tail,forward,side,time,true);
            break;
        case MissileShape.Slug:
            fx.Stroke(tail,head-forward*.26f,.047f*art.width,art.main,.53f);
            fx.Stroke(head-forward*.24f,head,.048f*art.width,art.edge,.72f);
            break;
        case MissileShape.Ember:
            fx.Glow(head,.29f*art.width,.38f*art.length,art.main,.47f,9,time);
            fx.Glow(head-forward*.22f,.13f,.19f,art.edge,.53f,6);
            fx.Glow(Vector3.Lerp(head,tail,.48f),.25f,.19f,art.main,.44f,14,Mathf.Repeat(time,1));
            break;
        case MissileShape.Spark:
            fx.Glow(head,.29f*art.width,.29f*art.width,art.main,.66f,7,time);
            fx.Lightning(Vector3.Lerp(head,tail,.68f)+side*.18f,head,time,.68f,4,.69f);
            fx.Lightning(head-side*.31f,head+side*.21f+Vector3.up*.27f,time+.2f,.74f,4,.72f);
            break;
        default:
            fx.Stroke(tail,head-forward*.13f,.095f*art.width,art.main,.54f);
            fx.Glow(head,.29f*art.width,.27f*art.width,art.edge,.34f);
            break;
        }
    }

    static void DrawFrostBreath(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 forward,Vector3 side,float time,bool original=false) {
        // A short, thick tongue at the mouth followed by loose powder along the actual path.
        var core=head-forward*.31f*art.length;
        fx.Glow(core,.56f*art.width,.49f*art.width,art.main,original?.56f:.86f,14,.18f);
        if(!original)fx.Glow(head,.29f*art.width,.33f*art.width,art.edge,.95f,6);
        for(int i=1;i<=5;i++) {
            float t=i/5f;
            var point=Vector3.Lerp(core,tail,t);
            point+=side*(.06f+t*.24f)*Mathf.Sin(time*14+i*1.7f);
            var tint=i<=2?art.edge:Color.Lerp(art.main,art.edge,.46f);
            fx.Glow(point,(.48f+t*.41f)*art.width,(.36f+t*.21f)*art.width,tint,.93f-t*.58f,14,
                Mathf.Repeat(time*.54f+i*.17f,1));
            if(i%2==1) {
                var sliver=point+side*.31f*Mathf.Cos(time*14+i);
                fx.Stroke(sliver-forward*.14f,sliver+forward*.15f,.074f,FrostWhite,.86f-t*.42f);
            }
        }
    }

    static void DrawVenomBolt(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 forward,Vector3 side,float time,bool original=false) {
        Color body=Color.Lerp(art.main,new Color(.18f,.24f,.04f),.53f);
        var core=head-forward*.14f;
        if(!original) {
            fx.Glow(core,.43f*art.width,.38f*art.width,body,.96f,6);
            fx.Glow(core+fx.Up*.11f,.29f*art.width,.25f*art.width,art.edge,.91f,2,time);
            fx.Stroke(core-forward*.45f*art.length,head,.085f,art.edge,.92f);
        }
        for(int i=1;i<=3;i++) {
            float t=i*.25f;
            var point=Vector3.Lerp(core,tail,t)+side*(.16f+.15f*t)*Mathf.Sin(time*11f+i*2f);
            fx.Glow(point,.31f*art.width,.24f*art.width,body,.61f-t*.22f,14,time%1);
            fx.Glow(point,.11f,.12f,art.edge,.88f-t*.36f,6);
        }
    }

    static void VenomSplash(BattleVfxBatch fx,Vector3 point,Color tint,float age,float duration) {
        float a=Fade(age,duration);
        var residue=new Color(.27f,.32f,.07f);
        var burst=point+fx.Up*.25f;
        fx.Glow(burst,.68f+age*1.36f,.51f+age*.61f,residue,a*.98f,14,age);
        fx.Glow(burst,.49f,.31f,tint,a*.62f,7,age);
        for(int i=0;i<6;i++) {
            var radial=Radial(i*2.39996f);
            float reach=.28f+(2.32f+(i%4)*.60f)*age;
            var drop=burst+radial*reach+Vector3.up*(.08f+age*1.9f-age*age*4.2f);
            fx.Glow(drop,.19f,.24f,residue,a,6);
            fx.Glow(drop+Vector3.up*.052f,.14f,.17f,tint,a*.97f,6);
            if(age<.19f)fx.Stroke(drop-radial*.20f,drop,.080f,tint,a*.85f);
        }
    }

}
}
