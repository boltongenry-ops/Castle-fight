using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    static readonly Color Sunlight=new Color(1f,.77f,.35f);
    static readonly Color SunMist=new Color(.90f,.48f,.19f);
    static readonly Color Renewal=new Color(.53f,.95f,.71f);
    static readonly Color RenewalMist=new Color(.24f,.61f,.38f);
    static readonly Color Moonlight=new Color(.63f,.78f,1f);
    static readonly Color MoonMist=new Color(.22f,.33f,.60f);
    static readonly Color VioletMist=new Color(.38f,.20f,.59f);
    static readonly Color LeafLight=new Color(.43f,.74f,.43f);
    static readonly Color ForestMist=new Color(.15f,.31f,.20f);

    static bool AuthoredLightElfStatus(string id)=>id is "A00W" or "A010";
    static bool AuthoredNightElfStatus(string id)=>id is "A08A" or "A08F" or "A07C" or "A07D" or "A07A" or "A07Q";

    void DrawAuthoredElfActor(BattleVfxBatch fx,HumanMatch.Unit unit,PcModel view,Vector3 feet,float height,float time) {
        bool marked=false,burning=false,blessed=false,corroded=false;
        float rootGrowth=0,rootOpacity=0;
        foreach(var e in unit.effects) {
            if(e.left<=0)continue;
            marked|=e.id=="A00W";
            burning|=e.id=="A010";
            blessed|=e.id=="A08A";
            corroded|=e.id is "A07C" or "A07D";
            if(e.id is "A07A" or "A07Q") {
                rootGrowth=Mathf.Max(rootGrowth,Mathf.SmoothStep(0,1,.20f+(e.lifetime-e.left)*2.65f));
                rootOpacity=Mathf.Max(rootOpacity,Mathf.Clamp01(e.left*3f));
            }
        }
        var body=view.transform.position;
        float width=Mathf.Clamp(height*.46f,.81f,2.4f);
        if(marked)ElfFaerieFire(fx,body+Vector3.up*(height*.91f),width,time);
        if(burning)ElfBurn(fx,body,width,height,time,.73f);
        if(corroded)ElfArmorCorrosion(fx,body,width,height,time);
        if(rootGrowth>0)ElfBranches(fx,feet,width,height,rootGrowth,time,rootOpacity);
        if(blessed) {
            ElfMoonSeal(fx,body+Vector3.up*(height*1.12f),width*.43f,time,.58f);
            fx.Ground(feet,width*1.10f,MoonMist,.32f,7,time*.6f);
        } else if(unit.abilities.Contains("A08F")) {
            for(int i=0;i<2;i++) {
                float angle=time*.72f+Mathf.PI*i;
                var side=Radial(angle);
                ElfLeaf(fx,body+side*width*.75f+Vector3.up*(height*.57f),Vector3.up+side*.59f,
                    width*.44f,LeafLight,.63f);
            }
        }
        if(unit.nightInvisible||unit.nightFade>0)
            ElfSlipIntoShadow(fx,body,width,height,time,unit.nightInvisible?.59f:.42f);
    }

    void RenderAuthoredElfFx(BattleVfxBatch fx,Camera camera,float time,float alpha) {
        foreach(var shot in match.Shots) {
            var beam=HumanMatch.ElvenBeamPulse(shot.weapon?.missile);
            if(beam!=null) {
                if(shot.age<shot.duration&&ShowBeam036(shot))
                    DrawElfBeam(fx,DawnSample(shot,0),PcShotView.Position(shot,1,World),
                        shot.age,shot.duration,beam);
                continue;
            }
            if(shot.hit||shot.duration<=0||match.RosterProjectile(shot)!=null)continue;
            var style=match.ElfProjectileStyle(shot);
            if(style==null)continue;
            float progress=Mathf.Clamp01((shot.age-(1-alpha)*.05f)/shot.duration);
            var position=Vector2.Lerp(shot.start,shot.end,progress);
            if(!FogVisible(position)||!HumanScreenVisible(camera,World(position),.26f))continue;
            var head=DawnSample(shot,progress);
            var prior=DawnSample(shot,Mathf.Max(0,progress-.07f));
            var direction=head-prior;
            for(int i=5;i>=0;i--)
                DrawElfMissile(fx,DawnSample(shot,Mathf.Max(0,progress-i*.038f)),direction,style,i,time);
        }
        foreach(var entry in projectileTracks) {
            var track=entry.Value;
            if(track.rosterArt!=null||track.elfArt==null||projectileRender<track.born||projectileRender>=track.orcImpact)continue;
            var pose=DawnView(track,projectileRender);
            var head=pose.position;
            if(!FogVisible(new Vector2(head.x,-head.z))||!HumanScreenVisible(camera,head,.26f))continue;
            for(int i=5;i>=0;i--) {
                var position=DawnView(track,Mathf.Max(track.born,projectileRender-i*.024f)).position;
                DrawElfMissile(fx,position,pose.rotation*Vector3.forward,track.elfArt,i,time);
            }
        }
        float area=HumanMatch.F(match.Abilities["A07T"],"area",1);
        foreach(var zone in match.NightZones) {
            if(FogVisible(zone.point)&&HumanScreenVisible(camera,World(zone.point),.45f))
                DrawStarfallZone(fx,zone.point,area,zone.age,11,zone.id);
            if(zone.age<8&&huts.TryGetValue(zone.sourceId,out var altar)&&FogVisible(zone.caster)
               &&HumanScreenVisible(camera,altar.transform.position)) {
                var tip=altar.transform.position+Vector3.up*Mathf.Max(1f,altar.ClassicHeight*.86f);
                float light=.48f+.24f*Mathf.Sin(zone.age*3.1f);
                ElfVapour(fx,tip,1.12f,1.28f,MoonMist,Moonlight,light,zone.age);
                fx.Glow(tip,.60f,.84f,Moonlight,light*.74f);
            }
        }

        foreach(var pulse in match.Pulses) {
            if(!HumanMatch.AuthoredElfPulse(pulse.fx)||!ShowLegacyPulse036(pulse))continue;
            var point=World(pulse.position);
            if(!HumanScreenVisible(camera,point,.35f))continue;
            DrawElfPulse(fx,pulse,point);
            Art036.rendered.Add(pulse.id);
        }
    }

    void DrawElfPulse(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 ground) {
        float age=p.age,fade=Fade(age,p.duration);
        var body=ground;
        float height=2.1f;
        if(units.TryGetValue(p.visualUnitId,out var actor)&&actor) {
            body=actor.transform.position;
            height=Mathf.Clamp(actor.ClassicHeight,.95f,6f);
        }
        var chest=body+Vector3.up*(height*.55f);
        var head=body+Vector3.up*(height*1.10f);
        switch(p.fx) {
        case "elven:healing_beam":
        case "elven:lightning_beam":
        case "night:faerie_beam":
            if(FogVisible(p.visualSourcePosition))
                DrawElfBeam(fx,World(p.visualSourcePosition)+Vector3.up*p.visualStartHeight,
                    ground+Vector3.up*p.visualEndHeight,age,p.duration,p.fx);
            break;
        case "elven:A00Y:target":
        case "elven:A0A8:target":
            ElfHealingBloom(fx,body,height,age,p.duration,false);
            if(p.fx=="elven:A0A8:target")SkillCues.Twist(fx,body,1.51f,height,Mathf.Clamp01(age/p.duration),Sunlight,fade,2);
            break;
        case "night:faerie_heal":
            ElfHealingBloom(fx,body,height,age,p.duration,true);
            VitalArt.Renew(fx,body,height,age,.78f*fade,false,true);
            break;
        case "elven:elven_resurrect:effect":
            ElfGraceRise(fx,body,age,p.duration);
            break;
        case "elven:A018:special":
            ElfHexFold(fx,ground,age,p.duration);
            break;
        case "night:starfall:zone":
            DrawStarfallZone(fx,p.position,p.radius,age,p.duration,p.id);
            break;
        case "night:night_starfall_hit:effect":
            ElfStarImpact(fx,body+Vector3.up*.39f,age);
            break;
        case "night:A08A:buff":
            ElfMoonSeal(fx,head+Vector3.up*(age*.51f),1.03f,age,fade);
            ElfHealingBloom(fx,body,height,age,p.duration,true);
            break;
        case "night:moonshine_ready:effect":
            ElfMoonSeal(fx,ground+Vector3.up*(3.25f+age*.74f),1.03f,age,fade);
            break;
        case "night:night_grant_caster:effect":
            SkillCues.Twist(fx,body,1.95f,height,Mathf.Clamp01(age/p.duration),Moss,fade,3);
            ElfMoonSeal(fx,head,.66f,age,fade);
            break;
        case "night:night_grant_target:effect":
            ElfWilderness(fx,body,height,1.30f,age,fade);
            break;
        case "night:A07A:buff":
        case "night:A07Q:buff":
            if(age<.64f)fx.Spray(ground+Vector3.up*.11f,age,Moss,9,1.95f,.50f);
            break;
        case "elven:spell_shield":
            SpellMotion.Rim(fx,body,1.52f,Sunlight,fade,.162f,Mathf.Clamp01(age/p.duration)*height);
            ElfArc(fx,chest,age,Sunlight,1.87f,fade);
            fx.Glow(chest,.73f,1.11f,IceWhite,fade);
            break;
        case "elven:resistance":
            if(actor&&(actor.raw=="n006"||actor.raw=="n00Y")&&DawnPoint(actor,false,out var ward))chest=ward;
            fx.Spray(chest,age,Sunlight,9,3.17f,.52f);
            ElfArc(fx,chest,age,Sunlight,1.36f,fade);
            break;
        case "night:resistance":
            ElfArc(fx,chest-Vector3.up*.46f,age,Moonlight,1.63f,fade*.87f);
            ElfArc(fx,chest,age+.33f,IceWhite,1.52f,fade*.72f);
            fx.Glow(chest,.86f,1.32f,Moonlight,Fade(age,.31f)*.81f);
            break;
        case "elven:A000:target":
            fx.Column(body,4.35f,.86f,Sunlight,Fade(age,.54f)*1.17f);
            fx.Spray(chest,age,Sunlight,11,2.38f,.62f);
            break;
        case "elven:A010:target":
            ElfBurn(fx,body,1.65f,height+1.05f,age,fade);
            fx.Spray(chest,age,Ember,19,3.8f,.78f);
            break;
        case "elven:A08U:target":
            for(int i=0;i<5;i++) {
                var side=Radial(i*2.39996f);
                var line=chest+side*(.35f+age*2.10f)+Vector3.up*(2.45f-age*1.2f);
                fx.Stroke(chest+side*.28f,line,.16f,Sunlight,Fade(age,.57f)*.89f);
            }
            fx.Glow(chest,1.03f,1.09f,Ivory,Fade(age,.45f)*1.33f);
            break;
        case "elven:tower_impact":
            fx.Spray(chest,age,Sunlight,11,2.55f,.52f);
            fx.Glow(chest,.45f,.56f,Sunlight,Fade(age,.26f));
            break;
        case "elven:elven_blood:trigger":
            ElfManaSparks(fx,chest,age,p.duration,new Color(.99f,.29f,.22f),true);
            break;
        case "elven:mana_burn":
            ElfManaSparks(fx,chest,age,p.duration,Sunlight,false);
            break;
        case "night:mana_burn":
            ElfManaSparks(fx,chest,age,p.duration,Moonlight,false);
            break;
        case "night:tower_impact":
            ElfMoonSeal(fx,head,.57f,age,fade);
            ElfManaSparks(fx,chest,age,p.duration,Moonlight,false);
            break;
        case "night:night_vengeance:trigger":
        case "night:soul_absorb":
            if(p.visualSourceId>0&&FogVisible(p.visualSourcePosition)) {
                var from=World(p.visualSourcePosition)+Vector3.up*.5f;
                DrawUndeadStream(fx,from,chest,age,p.duration,VioletMist,Moonlight);
            }
            ElfSlipIntoShadow(fx,body,1.12f,height,age+1,fade);
            break;
        case "night:soul_revenge":
            ElfArc(fx,chest,age,VioletMist,2.16f,fade*1.17f);
            fx.Glow(chest,.67f,1.3f,Moonlight,Fade(age,.33f));
            break;
        case "elven:critical":
            ElfArc(fx,chest-Vector3.up*.67f,age,Sunlight,2.14f,fade*1.13f);
            ElfArc(fx,chest-Vector3.up*.53f,age+.22f,Ivory,1.9f,fade*.79f);
            fx.Spray(chest,age,Sunlight,8,2.5f,.56f);
            break;
        case "elven:arrow_stun":
            for(int i=0;i<4;i++) {
                var point=head+Radial(age*5.2f+i*1.5708f)*(.52f+age*.23f);
                fx.Glow(point,.17f,.19f,Sunlight,fade*1.27f);
            }
            break;
        case "elven:evade":
        case "night:evade":
        case "night:stealth_open":
            ElfAfterimage(fx,chest,height,age,p.duration,p.fx.StartsWith("night:",System.StringComparison.Ordinal));
            break;
        }
    }

    static void DrawElfBeam(BattleVfxBatch fx,Vector3 from,Vector3 to,float age,float duration,string style) {
        if(style=="elven:lightning_beam") {
            float spark=Fade(age,.54f);
            if(spark<=.005f)return;
            fx.Lightning(from,to,age,spark*1.21f,12,1.37f);
            var tangent=(to-from).normalized;
            var across=Vector3.Cross(tangent,Vector3.up).normalized;
            var fork=Vector3.Lerp(from,to,.52f);
            fx.Lightning(fork,fork+tangent*1.42f+across*.47f+Vector3.up*.92f,age+.23f,spark*.76f,5,.64f);
            fx.Lightning(fork,fork+tangent*.69f-across*.63f-Vector3.up*.61f,age+.57f,spark*.66f,4,.54f);
            fx.Glow(to,.66f,.62f,IceWhite,Fade(age,.37f)*1.38f);
            return;
        }
        bool faerie=style=="night:faerie_beam";
        var hue=faerie?new Color(.38f,1f,.91f):Renewal;
        float light=Fade(age,Mathf.Min(duration,1.15f));
        if(light<=.006f)return;
        float advance=Mathf.SmoothStep(0,1,(age+.065f)*5.45f);
        var axis=to-from;
        var along=Vector3.Cross(axis.normalized,Vector3.up);
        var last=from;
        const int joints=22;
        for(int i=1;i<=joints;i++) {
            float t=i/(float)joints*advance;
            float arch=Mathf.Sin(t*Mathf.PI);
            var point=from+axis*t+Vector3.up*(arch*(faerie?1.50f:1.04f))
                +along*(arch*.23f*Mathf.Sin(t*10f-age*10f));
            float pulse=.72f+.28f*Mathf.Sin(t*18f-age*21f);
            fx.Stroke(last,point,.29f+.12f*pulse,hue,light*.85f);
            fx.Stroke(last,point,.095f+.041f*pulse,HealCore,light*1.41f);
            if(i%4==0)ElfLeaf(fx,point+Vector3.up*.19f,Vector3.up+along*.74f,
                .28f+i%3*.045f,faerie?Moonlight:Renewal,light*.87f);
            last=point;
        }
        fx.Glow(last,.73f,.85f,hue,light*1.34f);
    }

    void DrawStarfallZone(BattleVfxBatch fx,Vector2 point,float radius,float age,float duration,int seed) {
        float next=2-Mathf.Repeat(age,2);
        float fade=Mathf.Min(Mathf.Clamp01(age*3f),Mathf.Clamp01((duration-age)*2f));
        var center=World(point);
        fx.Ground(center,radius*.73f,MoonMist,fade*.20f,7,age*.6f);
        for(int i=0;i<8;i++) {
            float angle=i*2.39996f+seed*.17f;
            float spread=radius*(.21f+i%4*.18f);
            var cell=point+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*spread;
            if(!FogVisible(cell))continue;
            var ground=World(cell);
            float drift=Mathf.Repeat(age*.36f+i*.271f,1f);
            float size=Mathf.Clamp(radius*.18f,.76f,2.5f);
            ElfVapour(fx,ground+Vector3.up*(.25f+drift*.51f),size,size*.61f,
                MoonMist,Moonlight,Envelope(drift,1)*fade*.54f,age+i*.37f);
            if(next<.48f&&age+next<=10.05f) {
                float height=next*(10.3f+i%3*1.5f);
                var mote=ground+Vector3.up*height+Vector3.right*(height*.25f);
                ElfVapour(fx,mote,.29f,.74f,MoonMist,Moonlight,(1-next/.48f)*fade,age+i);
            }
        }
    }

    static void DrawElfMissile(BattleVfxBatch fx,Vector3 point,Vector3 direction,string style,int index,float time) {
        float fade=1-index*.13f;
        var normal=Vector3.Cross(fx.Right,fx.Up);
        var axis=Vector3.ProjectOnPlane(direction,normal).normalized;
        if(axis.sqrMagnitude<.01f)axis=fx.Right;
        var side=Vector3.Cross(normal,axis).normalized;
        switch(style) {
        case "phoenix":
            fx.Quad(point,side*(index==0?1.22f:.46f),axis*(index==0?1.02f:.61f),
                index==0?Sunlight:FlameRed,fade*(index==0?1.5f:.68f),index==0?PhoenixShape:FlameShape,time+index*.17f);
            if(index==0)fx.Glow(point,.49f,.43f,Sunlight,.95f);
            break;
        case "light_ray":
            if(index<4) {
                fx.Quad(point,axis*(1.02f-index*.12f),side*.145f,Sunlight,fade*1.19f,4,0);
                fx.Quad(point,axis*(.88f-index*.11f),side*.056f,Ivory,fade*1.53f,4,0);
            }
            break;
        case "solar":
            float core=.56f-index*.063f;
            fx.Glow(point,core,core,Sunlight,fade*1.23f);
            if(index==0) {
                fx.Glow(point,.27f,.27f,Ivory,1.37f);
                fx.Quad(point,axis*.79f,side*.17f,Sunlight,.71f,4,0);
            }
            break;
        case "gold_arrow":
            fx.Quad(point,axis*(index==0?.56f:.38f),side*.115f,Sunlight,fade*1.04f,4,0);
            if(index==0)fx.Glow(point,.23f,.23f,Ivory,1.31f);
            break;
        default:
            if(index<4)fx.Quad(point,axis*.37f,side*.077f,Moonlight,fade*.59f,4,0);
            if(index==0)fx.Glow(point,.22f,.19f,Moonlight,.67f);
            break;
        }
    }

    static void ElfVapour(BattleVfxBatch fx,Vector3 point,float width,float height,
                         Color smoke,Color glow,float opacity,float phase) {
        fx.Glow(point,width,height,smoke,opacity*.84f,7,phase);
        fx.Glow(point+Vector3.up*.10f,width*.75f,height*.73f,glow,opacity*.63f,7,phase+.48f);
    }
}
}
