using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    static readonly Color GraveLight=new Color(.40f,.97f,.61f);
    static readonly Color GraveSmoke=new Color(.06f,.23f,.16f);
    static readonly Color PlagueLight=new Color(.73f,.82f,.24f);
    static readonly Color SpectralLight=new Color(.57f,.78f,.98f);
    static readonly Color BloodLight=new Color(1f,.24f,.27f);
    static readonly Color BloodSmoke=new Color(.38f,.06f,.12f);

    static bool AuthoredUndeadStatus(string id)=>id is "A01M" or "A01N" or "A01O" or "A01P" or "A06N" or "A01T"
        or "A05Q" or "A05S" or "A05R" || HumanMatch.IsUndeadPlagueAura(id)
        || id.StartsWith("aspect_plague_",System.StringComparison.Ordinal);
    static bool AuthoredUndeadInnate(string id)=>id is "A05O" or "A06O";

    void DrawAuthoredUndeadActor(BattleVfxBatch fx,HumanMatch.Unit unit,PcModel view,Vector3 feet,float height,float time) {
        bool plague=false,slowed=false;
        foreach(var status in unit.effects) {
            if(status.left<=0)continue;
            plague|=status.id=="A05R"||status.id.StartsWith("aspect_plague_",System.StringComparison.Ordinal);
            slowed|=status.id=="A01M";
        }
        foreach(string aura in unit.auraIds)plague|=HumanMatch.IsUndeadPlagueAura(aura)||aura=="A01T";
        float size=Mathf.Clamp(height*.46f,.72f,2.4f);
        var body=view.transform.position;
        if(plague) {
            var green=PlagueLight;
            for(int i=0;i<3;i++){
                float life=Mathf.Repeat(time*.82f+i/3f,1);
                var drop=body+Radial(time*.8f+i*2.0944f)*size*.77f+Vector3.up*(height*(.18f+(1-life)*.42f));
                SpellMotion.Drop(fx,drop,Vector3.down,green,.12f*size,Envelope(life,1));
            }
        }
        if(slowed||unit.auraIds.Contains("A01N"))for(int i=0;i<2;i++){
            float a=time*1.78f+i*Mathf.PI;
            var at=body+Radial(a)*size*.81f+Vector3.up*(.44f+.19f*Mathf.Sin(a));
            fx.Glow(at,.25f,.31f,SpectralLight,.92f);
            fx.Stroke(at,at+Radial(a+1.57f)*.49f,.11f,Cyan,.85f);
        }
        bool vampire=unit.abilities.Contains("A06O");
        if(vampire||unit.abilities.Contains("A05O")) {
            var rig=HumanSocket(view);
            var hand=rig.hand?rig.hand.position:body+Vector3.up*(height*.58f);
            DrawUndeadHand(fx,hand,size,vampire?BloodLight:GraveLight,time);
            if(vampire) {
                var other=rig.otherHand?rig.otherHand.position:hand-view.transform.right*size*.8f;
                DrawUndeadHand(fx,other,size,BloodLight,time+1.3f);
            }
        }
        if(unit.auraIds.Contains("A01O")||unit.auraIds.Contains("A01P")||unit.auraIds.Contains("A06N"))
            fx.Ground(feet,size*.9f,BloodLight,.32f,0);
    }

    static void DrawUndeadHand(BattleVfxBatch fx,Vector3 hand,float size,Color light,float time) {
        float flicker=.67f+.23f*Mathf.Sin(time*4.5f)+.10f*Mathf.Sin(time*9.1f);
        fx.Glow(hand,size*.37f,size*.54f,light,flicker*.71f,9,time);
        fx.Glow(hand,size*.21f,size*.23f,light,flicker*.71f);
    }

    void RenderAuthoredUndeadFx(BattleVfxBatch fx,Camera camera,float time,float alpha) {
        foreach(var pulse in match.Pulses) {
            if(!HumanMatch.AuthoredUndeadPulse(pulse.fx)||!ShowLegacyPulse036(pulse))continue;
            var center=World(pulse.position);
            if(!HumanScreenVisible(camera,center,.32f))continue;
            DrawUndeadPulse(fx,pulse,center);
            Art036.rendered.Add(pulse.id);
        }
        var config=match.Abilities["A05M"];
        foreach(var wave in match.UndeadWaves) {
            float length=HumanMatch.F(config,"wave_length",1);
            float progress=Mathf.Clamp01(wave.distance/length);
            var distance=Mathf.Max(0,wave.distance-(1-alpha)*.05f*HumanMatch.F(config,"missile_speed"));
            var head=wave.origin+wave.direction*distance;
            if(!FogVisible(head)||!HumanScreenVisible(camera,World(head),.35f))continue;
            float width=Mathf.Lerp(HumanMatch.F(config,"start_width"),HumanMatch.F(config,"end_width"),progress);
            DrawCarrionWave(fx,head,wave.direction,width,time);
        }
        foreach(var shot in match.Shots) {
            if(match.RosterProjectile(shot)!=null||shot.hit||!match.IsSoulTowerShot(shot)||shot.duration<=0)continue;
            float progress=Mathf.Clamp01((shot.age-(1-alpha)*.05f)/shot.duration);
            var point=PcShotView.Position(shot,progress,World);
            if(!FogVisible(Vector2.Lerp(shot.start,shot.end,progress))||!HumanScreenVisible(camera,point))continue;
            for(int i=5;i>=0;i--)
                DrawSoulBolt(fx,PcShotView.Position(shot,Mathf.Max(0,progress-i*.038f),World),i,time);
        }
        foreach(var row in projectileTracks) {
            var track=row.Value;
            if(track.rosterArt!=null||!track.soulBolt||projectileRender<track.born||projectileRender>=track.orcImpact)continue;
            var head=track.motion.Sample(projectileRender).position;
            if(!FogVisible(new Vector2(head.x,-head.z))||!HumanScreenVisible(camera,head))continue;
            for(int i=5;i>=0;i--)
                DrawSoulBolt(fx,track.motion.Sample(Mathf.Max(track.born,projectileRender-i*.024f)).position,i,time);
        }
    }

    static void DrawSoulBolt(BattleVfxBatch fx,Vector3 point,int index,float time) {
        float size=.36f-index*.047f;
        fx.Glow(point,size,size,GraveLight,1.15f-index*.16f);
        if(index==0)fx.Glow(point,.17f,.17f,Ivory,1.3f);
    }

    void DrawUndeadPulse(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 center) {
        float age=p.age,t=Mathf.Clamp01(age/Mathf.Max(.01f,p.duration));
        float fade=1-t*t;
        var up=Vector3.up;
        units.TryGetValue(p.visualUnitId,out var victim);
        var chest=victim?victim.transform.position+up*Mathf.Max(.76f,victim.ClassicHeight*.50f):center+up;
        switch(p.fx) {
        case "undead_cloud":
        case "undead_decay":
            DrawUndeadZone(fx,center,p.radius,age,p.duration,p.fx=="undead_cloud");
            break;
        case "undead_soul":
        case "undead_drain":
            // Heal sends the recipient as visualUnitId. The soul proc sends the victim.
            bool drain=p.fx=="undead_drain";
            var tint=drain?BloodLight:GraveLight;
            if(units.TryGetValue(p.visualSourceId,out var source)&&source&&source.gameObject.activeInHierarchy
               &&FogVisible(p.visualSourcePosition)&&FogVisible(p.position)) {
                var other=source.transform.position+up*Mathf.Max(.8f,source.ClassicHeight*.54f);
                DrawUndeadStream(fx,drain?other:chest,drain?chest:other,age,p.duration,drain?BloodSmoke:GraveSmoke,tint);
            } else fx.Glow(chest,.52f,.67f,tint,fade);
            break;
        case "undead_wave":
            DrawCarrionWave(fx,p.position,(p.position-p.visualSourcePosition).normalized,p.radius,EffectClock);
            break;
        case "undead_raise":
        case "undead_turn":{
            var light=p.fx=="undead_turn"?BloodLight:GraveLight;
            float rising=Mathf.Sin(t*Mathf.PI);
            SpellMotion.Rim(fx,center,1.42f*(1-.83f*t),light,fade,.14f);
            for(int i=0;i<6;i++){
                var axis=Radial(i*1.0472f+t*2.7f);
                var foot=center+axis*(1.94f-1.11f*t)+up*.14f;
                var tip=foot+up*((1.5f+.45f*(i%3))*rising)-axis*.24f;
                fx.Stroke(foot,tip,.17f,light,fade*.9f);
                fx.Glow(tip,.16f,.33f,Ivory,fade);
            }
            fx.Glow(center+up*(.25f+t*2.9f),.88f,1.42f,light,rising*.86f);
            break;
        }
        case "undead_tower":
            SkillCues.Twist(fx,center,1.64f,2.8f,t,GraveLight,fade,3);
            fx.Glow(chest,.79f,.95f,GraveLight,fade);
            break;
        case "undead_stomp":
            SpellMotion.Shock(fx,center,Mathf.Clamp(p.radius,1.15f,8),t,fade,new Color(.93f,.74f,.44f),10);
            break;
        case "undead_frost":{
            float r=Mathf.Clamp(p.radius,1.15f,5);
            SpellMotion.Rim(fx,center,r*Mathf.Sqrt(t),Cyan,fade,.16f);
            fx.Glow(chest,1,1,SpectralLight,Fade(age,.22f)*1.6f);
            int n=Application.isMobilePlatform?5:8;
            for(int i=0;i<n;i++){
                var ray=Radial(i*2.39996f);
                var tip=center+ray*r*(.1f+t*(.46f+.11f*(i%4)))+up*(.11f+t*(1-t)*(4+i%5));
                var dir=(ray+up*(1-2*t)).normalized;
                fx.FrostShard(tip,dir,Vector3.Cross(up,ray),(1.05f+.21f*(i%3))*fade,.214f*fade,Cyan,fade);
                fx.Glow(tip,.21f,.31f,SpectralLight,fade);
            }
            break;
        }
        case "undead_execute_block":
            SpellMotion.Rim(fx,center,1.3f,Cyan,fade,.14f,1+t);
            fx.Glow(chest,.89f,1.23f,Cyan,fade);
            fx.Spray(chest,age,Cyan,8,2.4f,.62f);break;
        case "undead_execute":
            var end=center+up*.18f;
            float strike=Fade(age,.42f);
            fx.Stroke(end,end+up*6,.57f,GraveLight,strike);
            fx.Stroke(end,end+up*5,.17f,Ivory,strike);
            SpellMotion.Rim(fx,center,1.75f*(1-t),GraveLight,fade,.13f);
            fx.Spray(end,age,GraveLight,10,3.8f,.78f);break;
        default:
            fx.Glow(chest,.74f,.92f,GraveLight,fade);
            fx.Spray(chest,age,SpectralLight,8,2.2f,.61f);break;
        }
    }

    static void DrawUndeadZone(BattleVfxBatch fx,Vector3 center,float radius,float age,float duration,bool cloud) {
        float power=Mathf.Min(Mathf.Clamp01((age+.07f)*6),Mathf.Clamp01((duration-age)*2.1f));
        var light=cloud?PlagueLight:GraveLight;
        var up=Vector3.up;
        fx.Ground(center,radius*1.07f,cloud?new Color(.14f,.22f,.01f):new Color(.038f,.099f,.13f),power*.41f,6);
        if(!cloud)SpellMotion.Rim(fx,center,radius,light,power*.74f,.137f);
        int n=Application.isMobilePlatform?7:11;
        for(int i=0;i<n;i++){
            float u=Mathf.Repeat(age*(cloud?.87f:.58f)+i*.618f,1);
            var ray=Radial(i*2.39996f);
            var spot=center+ray*radius*(.21f+.72f*Mathf.Sqrt((i+.5f)/n));
            float alpha=power*Mathf.Sin(Mathf.PI*u);
            if(cloud){
                var across=Vector3.Cross(up,ray);
                var puddle=spot+up*.113f;
                fx.Quad(puddle,ray*(.94f+.43f*u),across*.42f,new Color(.19f,.32f,.026f),alpha*.85f,6,0);
                fx.Quad(puddle+across*.22f,ray*.48f,across*.33f,new Color(.38f,.56f,.038f),alpha*.92f,6,0);
                var lift=puddle+up*(.12f+u*(1-u)*(3.6f+i%4))+ray*(u-.5f)*.81f;
                var direction=ray*.81f+up*((1-2*u)*(3.6f+i%4));
                VitalArt.Bead(fx,lift,direction,.12f+i%3*.037f,.28f+.24f*Mathf.Abs(1-2*u),PlagueLight,new Color(.15f,.31f,.022f),alpha);
                fx.Glow(lift,.39f,.48f,PlagueLight,.66f*alpha);
                var speck=lift+ray*.41f+across*(u*.87f);
                fx.Glow(speck,.085f,.13f,PlagueLight,alpha,6);
                fx.Glow(speck-across*.51f+up*.18f,.064f,.09f,PlagueLight,alpha);
            }else{
                var a=spot+up*.13f;
                var b=a-ray*(radius*.21f)+Vector3.Cross(ray,up)*.44f;
                var c=b-ray*(radius*.23f);
                fx.Stroke(a,b,.14f,GraveLight,power*.83f);
                fx.Stroke(b,c,.084f,GraveLight,power*.77f);
                fx.Glow(Vector3.Lerp(b,a,u)+up*u*.59f,.24f,.61f,GraveLight,alpha);
            }
        }
    }

    void DrawCarrionWave(BattleVfxBatch fx,Vector2 head,Vector2 direction,float width,float time) {
        var side=new Vector2(-direction.y,direction.x);
        int count=Application.isMobilePlatform?8:13;
        for(int i=0;i<count;i++) {
            float offset=i*2f/(count-1)-1;
            var cell=head+side*offset*width-direction*(.2f+(i%4)*.69f+offset*offset*1.25f);
            if(!FogVisible(cell))continue;
            var point=World(cell)+Vector3.up*(.60f+i%3*.38f+.21f*Mathf.Sin(time*9f+i));
            fx.Glow(point,.68f,.48f,Purple,.48f);
            fx.Glow(point,.58f+i%3*.137f,.49f,new Color(.07f,.04f,.11f),.98f,8,time+i*.57f);
        }
    }

    static void DrawUndeadStream(BattleVfxBatch fx,Vector3 from,Vector3 to,float age,float duration,Color dark,Color light) {
        float t=Mathf.Clamp01(age/Mathf.Max(.01f,duration));
        float lead=Mathf.Min(1,t*1.57f);
        var across=Vector3.Cross(Vector3.up,(to-from).normalized);
        Vector3 At(float u)=>Vector3.Lerp(from,to,u)+Mathf.Sin(u*Mathf.PI)*
            (Vector3.up*1.27f+across*(.48f*Mathf.Sin(u*6.28f-age*5)));
        var tip=At(lead);
        float power=Mathf.Clamp01((1-t)*4);
        fx.Glow(tip,.5f,.5f,light,power);
        fx.Glow(tip,.21f,.21f,Ivory,power);
        int count=Application.isMobilePlatform?7:11;
        for(int i=1;i<=count;i++) {
            float u=i/(float)count;
            var point=At(Mathf.Max(0,lead-u*Mathf.Min(.68f,(1-t)*2)));
            if((point-tip).sqrMagnitude<.0001f)break;
            fx.Stroke(tip,point,.22f-u*.16f,Color.Lerp(light,dark,u*.74f),power);
            if(i%3==0)fx.Glow(point,.155f,.18f,light,power);
            tip=point;
        }
    }
}
}
