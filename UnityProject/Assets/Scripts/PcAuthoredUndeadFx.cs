using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    static readonly Color GraveLight=new Color(.40f,.97f,.61f);
    static readonly Color GraveSmoke=new Color(.06f,.23f,.16f);
    static readonly Color PlagueLight=new Color(.73f,.82f,.24f);
    static readonly Color PlagueSmoke=new Color(.20f,.30f,.07f);
    static readonly Color SpectralLight=new Color(.57f,.78f,.98f);
    static readonly Color SpectralSmoke=new Color(.19f,.32f,.49f);
    static readonly Color BloodLight=new Color(1f,.24f,.27f);
    static readonly Color BloodSmoke=new Color(.38f,.06f,.12f);
    static readonly Color CarrionSmoke=new Color(.15f,.085f,.23f);

    static bool AuthoredUndeadStatus(string id)=>id is "A01M" or "A01N" or "A01O" or "A01P" or "A06N" or "A01T"
        or "A05Q" or "A05S" or "A05R" || HumanMatch.IsUndeadPlagueAura(id)
        || id.StartsWith("aspect_plague_",System.StringComparison.Ordinal);
    static bool AuthoredUndeadInnate(string id)=>id is "A05O" or "A06O";

    void DrawAuthoredUndeadActor(BattleVfxBatch fx,HumanMatch.Unit unit,PcModel view,Vector3 feet,float height,float time) {
        bool plague=false,poison=false,slowed=false;
        foreach(var status in unit.effects) {
            if(status.left<=0)continue;
            plague|=status.id=="A05R"||status.id.StartsWith("aspect_plague_",System.StringComparison.Ordinal);
            poison|=status.id is "A05Q" or "A05S";
            slowed|=status.id=="A01M";
        }
        foreach(string aura in unit.auraIds)plague|=HumanMatch.IsUndeadPlagueAura(aura)||aura=="A01T";
        float size=Mathf.Clamp(height*.46f,.72f,2.4f);
        var body=view.transform.position;
        if(plague||poison) {
            var green=plague?PlagueLight:GraveLight;
            var smoke=plague?PlagueSmoke:GraveSmoke;
            for(int i=0;i<3;i++) {
                float life=Mathf.Repeat(time*.42f+i*.331f,1);
                var puff=body+Radial(time*.8f+i*2.39996f)*size*.62f+Vector3.up*(height*(.18f+life*.35f));
                DrawUndeadMist(fx,puff,size*(.40f+life*.25f),size*.50f,smoke,green,Envelope(life,1)*.52f,time+i);
            }
        }
        if(slowed||unit.auraIds.Contains("A01N"))for(int i=0;i<2;i++) {
            float life=Mathf.Repeat(time*.51f+i*.50f,1);
            var puff=body+Radial(time*1.6f+i*Mathf.PI)*size*.8f+Vector3.up*(height*(.19f+life*.58f));
            DrawUndeadMist(fx,puff,size*.57f,size*.90f,SpectralSmoke,SpectralLight,Envelope(life,1)*.52f,-time+i);
        }
        bool vampire=unit.abilities.Contains("A06O");
        if(vampire||unit.abilities.Contains("A05O")) {
            var rig=HumanSocket(view);
            var hand=rig.hand?rig.hand.position:body+Vector3.up*(height*.58f);
            DrawUndeadHand(fx,hand,size,vampire?BloodSmoke:GraveSmoke,vampire?BloodLight:GraveLight,time);
            if(vampire) {
                var other=rig.otherHand?rig.otherHand.position:hand-view.transform.right*size*.8f;
                DrawUndeadHand(fx,other,size,BloodSmoke,BloodLight,time+1.3f);
            }
        }
        if(unit.auraIds.Contains("A01O")||unit.auraIds.Contains("A01P")||unit.auraIds.Contains("A06N"))
            fx.Ground(feet,size*.95f,BloodSmoke,.29f,7,time*.43f);
    }

    static void DrawUndeadHand(BattleVfxBatch fx,Vector3 hand,float size,Color smoke,Color light,float time) {
        float flicker=.67f+.23f*Mathf.Sin(time*4.5f)+.10f*Mathf.Sin(time*9.1f);
        DrawUndeadMist(fx,hand,size*.39f,size*.60f,smoke,light,flicker,time);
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
        float strength=1f-index*.12f;
        DrawUndeadMist(fx,point,.27f+index*.077f,.33f+index*.063f,CarrionSmoke,GraveLight,strength,time+index*.48f);
        if(index==0)fx.Glow(point,.39f,.39f,GraveLight,1.10f);
    }

    void DrawUndeadPulse(BattleVfxBatch fx,HumanMatch.Pulse p,Vector3 center) {
        float age=p.age,fade=Fade(age,p.duration);
        units.TryGetValue(p.visualUnitId,out var victim);
        var chest=victim?victim.transform.position+Vector3.up*Mathf.Max(.76f,victim.ClassicHeight*.50f):center+Vector3.up;
        switch(p.fx) {
        case "undead_cloud":
        case "undead_decay":
            DrawUndeadZone(fx,center,p.radius,age,p.duration,p.fx=="undead_cloud");
            break;
        case "undead_soul":
        case "undead_drain":
            bool lifeSteal=p.fx=="undead_drain";
            var tint=lifeSteal?BloodLight:GraveLight;
            var smoke=lifeSteal?BloodSmoke:GraveSmoke;
            if(units.TryGetValue(p.visualSourceId,out var source)&&source&&source.gameObject.activeInHierarchy
               &&FogVisible(p.visualSourcePosition)&&FogVisible(p.position)) {
                var other=source.transform.position+Vector3.up*Mathf.Max(.8f,source.ClassicHeight*.54f);
                DrawUndeadStream(fx,lifeSteal?other:chest,lifeSteal?chest:other,age,p.duration,smoke,tint);
            } else DrawUndeadMist(fx,chest,.52f,.67f,smoke,tint,fade,age*3.1f);
            break;
        case "undead_wave":
            DrawCarrionWave(fx,p.position,(p.position-p.visualSourcePosition).normalized,p.radius,match.Elapsed);
            break;
        case "undead_raise":
        case "undead_turn":
            bool converted=p.fx=="undead_turn";
            var vapour=converted?BloodSmoke:GraveSmoke;
            var fire=converted?BloodLight:GraveLight;
            fx.Ground(center,1.72f,vapour,fade*.68f,7,age*.55f);
            for(int i=0;i<9;i++) {
                float angle=i*2.39996f-age*2.2f;
                float coil=Mathf.Lerp(1.50f,.37f,Mathf.Clamp01(age*.98f));
                var point=center+Radial(angle)*coil*(.55f+i%3*.32f)+Vector3.up*(.20f+age*(1.55f+i%4*.48f));
                DrawUndeadMist(fx,point,.42f+age*.33f,.49f+age*.45f,vapour,fire,fade*.64f,age+i*.53f);
            }
            fx.Spray(center+Vector3.up*.29f,age,fire,13,2.65f,.85f);
            break;
        default:
            bool crush=p.fx=="undead_stomp";
            bool frost=p.fx=="undead_frost";
            var tone=frost?SpectralLight:crush?new Color(.75f,.63f,.44f):GraveLight;
            var dark=frost?SpectralSmoke:crush?new Color(.27f,.22f,.13f):CarrionSmoke;
            float range=Mathf.Clamp(p.radius,1.15f,8f);
            var origin=crush?center:chest;
            for(int i=0;i<8;i++) {
                var direction=Radial(i*2.39996f);
                var point=origin+direction*(.19f+range*age*.66f)+Vector3.up*(age*(.28f+i%3*.79f));
                DrawUndeadMist(fx,point,.43f+age*.48f,.49f+age*.53f,dark,tone,fade*.73f,age+i*.42f);
            }
            fx.Glow(origin,.66f,.92f,tone,Fade(age,.22f));
            fx.Spray(origin,age,tone,12,crush?4f:2.4f,.78f);
            break;
        }
    }

    static void DrawUndeadZone(BattleVfxBatch fx,Vector3 center,float radius,float age,float duration,bool cloud) {
        float strength=Mathf.Min(Mathf.Clamp01((age+.07f)*6f),Mathf.Clamp01((duration-age)*2.1f));
        var dark=cloud?PlagueSmoke:GraveSmoke;
        var light=cloud?PlagueLight:GraveLight;
        float spread=Mathf.Lerp(.48f,1,Mathf.SmoothStep(0,1,age/(cloud?.75f:.46f)));
        fx.Ground(center,radius*spread,dark,strength*.72f,7,age*.36f);
        for(int i=0;i<11;i++) {
            float life=Mathf.Repeat(age*.40f+i*.093f,1);
            float distance=radius*spread*Mathf.Sqrt((i+.5f)/12f)*.84f;
            var spot=center+Radial(i*2.39996f+age*.16f)*distance+Vector3.up*(.22f+life*(cloud?1.95f:.85f));
            float size=Mathf.Clamp(radius*.35f,.48f,2.42f)*(1+life*.52f);
            DrawUndeadMist(fx,spot,size,size*(cloud?.95f:.59f),dark,light,strength*Envelope(life,1)*.67f,age+i*.71f);
        }
    }

    void DrawCarrionWave(BattleVfxBatch fx,Vector2 head,Vector2 direction,float width,float time) {
        var side=new Vector2(-direction.y,direction.x);
        for(int i=0;i<13;i++) {
            float offset=(i-6)/6f;
            float trail=.20f+(i%4)*.69f;
            var cell=head+side*offset*width-direction*(trail+offset*offset*1.25f);
            if(!FogVisible(cell))continue;
            var point=World(cell)+Vector3.up*(.60f+i%3*.38f+.21f*Mathf.Sin(time*9f+i));
            float size=1.40f+(i%3)*.31f;
            DrawUndeadMist(fx,point,size,size*.82f,CarrionSmoke,new Color(.46f,.29f,.62f),.83f,time*1.7f+i);
            if(i%2==0) {
                var bat=point+Vector3.up*(.57f+.26f*Mathf.Sin(time*8f+i*.73f));
                fx.Glow(bat,.57f+i%3*.145f,.46f,new Color(.095f,.076f,.14f),.86f,8,time+i*.57f);
            }
        }
    }

    static void DrawUndeadStream(BattleVfxBatch fx,Vector3 from,Vector3 to,float age,float duration,Color smoke,Color light) {
        float front=Mathf.Clamp01(age/Mathf.Min(.4f,duration*.66f));
        var across=Vector3.Cross(Vector3.up,(to-from).normalized);
        for(int i=0;i<13;i++) {
            float progress=front-i*.047f;
            if(progress<0)break;
            float bend=Mathf.Sin(progress*Mathf.PI);
            var point=Vector3.Lerp(from,to,progress)+Vector3.up*(bend*1.45f)+across*(bend*.35f*Mathf.Sin(progress*6f-age*4f));
            float strength=Fade(age,duration)*Mathf.Lerp(.90f,.24f,i/12f);
            DrawUndeadMist(fx,point,.43f+i*.015f,.37f+i*.020f,smoke,light,strength,age*2f+i*.49f);
        }
    }

    static void DrawUndeadMist(BattleVfxBatch fx,Vector3 point,float width,float height,
                               Color dark,Color light,float opacity,float phase) {
        fx.Glow(point,width,height,dark,opacity,7,phase);
        fx.Glow(point+Vector3.up*.16f,width*.82f,height*.78f,light,opacity*.54f,7,phase+.48f);
    }
}
}
