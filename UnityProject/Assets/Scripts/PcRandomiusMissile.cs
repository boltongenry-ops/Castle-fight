using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    static void DrawRandomiusSoulAura(BattleVfxBatch fx,Vector3 center,Vector3 forward,Vector3 side,Vector3 up,
        Color tint,float age,int seed){
        float phase=age*8f+seed*.57f;
        fx.Glow(center,.63f,.63f,tint,.76f);
        fx.Glow(center,.23f,.23f,RandomiusLilac,.86f);
        for(int ring=0;ring<3;ring++){
            float tilt=ring*Mathf.PI/3+phase*.32f;
            var x=side*Mathf.Cos(tilt)+up*Mathf.Sin(tilt);
            var y=(forward*.74f+Vector3.Cross(forward,x)*.67f).normalized;
            float radius=.62f+ring*.055f;
            var previous=center+x*radius;
            for(int i=1;i<=24;i++){
                float a=i*Mathf.PI*2/24;
                var radial=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                var point=center+radial*radius;
                float intensity=.65f+.35f*Mathf.Cos(a-phase-ring*2.1f);
                fx.Stroke(previous,point,.115f,tint,intensity*.86f);
                fx.Stroke(previous,point,.033f,RandomiusLilac,intensity*.92f);
                previous=point;
            }
            float angle=phase+ring*Mathf.PI*2/3;
            var spark=center+(x*Mathf.Cos(angle)+y*Mathf.Sin(angle))*radius;
            fx.Glow(spark,.14f,.14f,tint,1.1f);
        }
        fx.Stroke(center-forward*.85f,center,.14f,tint,.65f);
    }

    static void DrawRandomiusMissileAura(BattleVfxBatch fx,Vector3 head,Vector3 tail,Vector3 forward,
        Vector3 side,Vector3 up,RandomiusMissile style,Color tint,float age,int seed){
        float phase=age*11f+seed*.57f;
        Color accent=style switch {
            RandomiusMissile.Helix=>new Color(.31f,.68f,1f),
            RandomiusMissile.Wisps=>new Color(1f,.19f,.72f),
            _=>new Color(.90f,.54f,1f)
        };
        float radius=style==RandomiusMissile.Wisps?.83f:.70f;
        var nose=head+forward*1.05f;
        var wake=head-forward*3.3f;
        if((tail-head).sqrMagnitude>.16f)wake=Vector3.Lerp(wake,tail,.30f);
        fx.Glow(head,.93f,.74f,tint,.64f);
        fx.Glow(head-forward*.80f,1.10f,.85f,tint,.44f);
        for(int strand=0;strand<3;strand++){
            Vector3 previous=nose;
            for(int i=1;i<=24;i++){
                float t=i/24f;
                float angle=phase+t*Mathf.PI*3.6f+strand*Mathf.PI*2/3;
                float envelope=Mathf.Sin(Mathf.PI*Mathf.Pow(t,.74f));
                var radial=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                var point=Vector3.Lerp(nose,wake,t)+radial*(radius*envelope);
                var color=strand==1?accent:tint;
                float opacity=(1-t*.77f)*1.12f;
                fx.Stroke(previous,point,.22f*(1-t*.48f),color,opacity*.72f);
                fx.Stroke(previous,point,.072f*(1-t*.36f),color,opacity*1.30f);
                previous=point;
            }
        }
        for(int spark=0;spark<5;spark++){
            float t=Mathf.Repeat(age*1.5f+spark*.213f,1f);
            float angle=phase-t*5f+spark*2.39996f;
            var radial=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);
            var point=Vector3.Lerp(head,wake,t)+radial*(radius*(.75f+t*.3f));
            fx.Glow(point,.17f*(1-t*.6f),.17f*(1-t*.6f),spark%2==0?accent:tint,1.08f*(1-t));
        }
        if(style==RandomiusMissile.Runes){
            for(int ring=0;ring<2;ring++){
                float a=phase*(ring==0?1:-1);
                var x=side*Mathf.Cos(a)+up*Mathf.Sin(a);
                var y=Vector3.Cross(forward,x);
                fx.Quad(head+forward*(ring==0?.62f:-.68f),x*.90f,y*.90f,tint,.85f,1,a);
            }
        }
        if(style==RandomiusMissile.Wisps){
            for(int wisp=0;wisp<3;wisp++){
                float a=phase+wisp*Mathf.PI*2/3;
                var radial=side*Mathf.Cos(a)+up*Mathf.Sin(a);
                var point=head+radial*.95f-forward*.24f;
                fx.Glow(point,.27f,.27f,accent,1.2f);
                fx.Glow(point,.085f,.085f,RandomiusLilac,1.1f);
            }
        }
    }
}
}
