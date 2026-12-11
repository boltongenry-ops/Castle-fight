using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    const int FlameShape=9,LeafShape=10,PhoenixShape=11,MoonShape=12;
    static readonly Color Bark=new Color(.27f,.15f,.063f);
    static readonly Color Moss=new Color(.51f,.69f,.22f);
    static readonly Color HealCore=new Color(.92f,1f,.79f);
    static readonly Color FlameRed=new Color(1f,.25f,.025f);
    static readonly Color IceWhite=new Color(.84f,.94f,1f);

    static void ElfLeaf(BattleVfxBatch fx,Vector3 position,Vector3 direction,float size,Color tint,float opacity) {
        var axis=direction.normalized;
        var across=Vector3.Cross(axis,Vector3.Cross(fx.Right,fx.Up)).normalized;
        fx.Quad(position,across*size*.49f,axis*size,tint,opacity,LeafShape,0);
    }

    static void ElfHealingBloom(BattleVfxBatch fx,Vector3 body,float height,float age,float duration,bool faerie) {
        float rise=Mathf.Clamp01(age*.95f),fade=Fade(age,Mathf.Min(duration,1.22f));
        float width=Mathf.Clamp(height*.39f,.68f,1.72f);
        var tint=faerie?new Color(.43f,1f,.90f):Renewal;
        var heart=body+Vector3.up*(.43f+rise*height*.56f);
        fx.Glow(heart,width*1.14f,height*.73f,tint,fade*1.35f);
        fx.Glow(heart,width*.50f,height*.58f,HealCore,fade*1.41f);
        for(int i=0;i<8;i++) {
            float angle=i*2.39996f+age*2.6f;
            Vector3 outward=Radial(angle);
            var point=body+outward*width*(.36f+rise*.83f)
                +Vector3.up*(.30f+rise*height*(.73f+i%4*.21f));
            float flutter=.69f+.31f*Mathf.Sin(age*14f+i);
            ElfLeaf(fx,point,Vector3.up+outward*.76f,.27f+i%3*.081f,
                i%3==0?HealCore:tint,fade*flutter);
            fx.Glow(point,.18f,.18f,tint,fade*.86f);
        }
    }

    static void ElfBranches(BattleVfxBatch fx,Vector3 feet,float width,float height,float growth,float time,float light=1f) {
        // The roots start out in the soil, curve towards the ankles and grow up the body.
        var normal=Vector3.Cross(fx.Right,fx.Up);
        for(int strand=0;strand<4;strand++) {
            float seed=strand*1.5708f;
            var outside=Radial(seed);
            var prior=feet+outside*width*1.66f+Vector3.up*.04f;
            for(int i=1;i<=9;i++) {
                float t=i/9f*growth;
                float inward=Mathf.SmoothStep(0,1,Mathf.Min(1,t*1.55f));
                float curl=seed+t*2.6f+Mathf.Sin(time*2.2f+strand)*.08f*t;
                var point=feet+Radial(curl)*Mathf.Lerp(width*1.66f,width*.42f,inward)
                    +Vector3.up*(.08f+height*.56f*t*t);
                float thickness=(.17f+width*.11f)*(1-t*.76f);
                var stemAxis=point-prior;
                var side=Vector3.Cross(stemAxis,normal).normalized;
                var middle=(prior+point)*.5f;
                fx.Quad(middle,stemAxis*.56f,side*thickness,Bark,light,5,0);
                fx.Quad(middle+side*thickness*.36f,stemAxis*.56f,side*thickness*.31f,
                    new Color(.62f,.48f,.23f),light*.83f,5,0);
                fx.Stroke(prior+Vector3.up*.045f,point+Vector3.up*.045f,thickness*.23f,Moss,light*.64f);
                if(i==5||i==8) {
                    var stem=Radial(curl-.92f);
                    ElfLeaf(fx,point+stem*.23f,stem+Vector3.up*.48f,thickness*2.55f,Moss,light);
                    ElfLeaf(fx,point-stem*.21f,-stem+Vector3.up*.68f,thickness*2.2f,LeafLight,light*.95f);
                }
                prior=point;
            }
        }
    }

    static void ElfFaerieFire(BattleVfxBatch fx,Vector3 top,float width,float time) {
        for(int i=0;i<5;i++) {
            float angle=time*(i%2==0?2.75f:-1.64f)+i*2.39996f;
            float drift=.19f*Mathf.Sin(time*4.9f+i);
            var p=top+Radial(angle)*(width*(.68f+i%3*.17f))+Vector3.up*drift;
            var curve=Radial(angle-Mathf.Sign(i%2==0?1f:-1f)*.24f);
            float light=.48f+.51f*Mathf.Pow(.5f+.5f*Mathf.Sin(time*(7+i)+i),3f);
            fx.Stroke(top+curve*width*.84f+Vector3.up*(drift*.64f),p,.043f,new Color(.83f,.94f,.31f),light*.82f);
            fx.Glow(p,.25f,.27f,new Color(1f,.90f,.28f),light*1.08f);
            fx.Glow(p,.07f,.09f,Ivory,light);
        }
    }

    static void ElfBurn(BattleVfxBatch fx,Vector3 body,float width,float height,float time,float strength) {
        for(int i=0;i<5;i++) {
            float a=i*2.39996f+time*.23f;
            float flicker=.8f+.2f*Mathf.Sin(time*8.6f+i);
            var basePoint=body+Radial(a)*width*(.34f+i%3*.17f);
            float tall=height*(.50f+i%3*.19f)*flicker;
            var center=basePoint+Vector3.up*tall*.48f;
            fx.Glow(center,width*.61f,tall,FlameRed,strength*.98f,FlameShape,time+i*.49f);
            fx.Glow(center-Vector3.up*.19f,width*.30f,tall*.78f,Sunlight,strength*.94f,FlameShape,time+i*.53f);
        }
    }

    static void ElfArmorCorrosion(BattleVfxBatch fx,Vector3 body,float width,float height,float time) {
        var violet=new Color(.56f,.29f,.74f);
        for(int i=0;i<6;i++) {
            float fall=Mathf.Repeat(time*.96f+i*.29f,1f);
            var point=body+Radial(i*2.39996f+time*.22f)*width*.61f+Vector3.up*(height*(.77f-.69f*fall*fall));
            float opacity=Envelope(fall,1)*.92f;
            fx.Stroke(point+Vector3.up*.33f,point-Vector3.up*.11f,.097f,VioletMist,opacity);
            fx.Glow(point,.21f,.31f,violet,opacity*.72f);
        }
        fx.Ground(body,width*1.03f,VioletMist,.34f,0);
    }

    static void ElfMoonSeal(BattleVfxBatch fx,Vector3 position,float size,float age,float fade) {
        fx.Glow(position,size*1.34f,size*1.34f,MoonMist,fade*.42f);
        fx.Glow(position,size,size,IceWhite,fade*1.29f,MoonShape,age);
        for(int i=0;i<4;i++) {
            float angle=i*1.5708f+age*1.4f;
            var point=position+fx.Right*Mathf.Cos(angle)*size+fx.Up*Mathf.Sin(angle)*size*.87f;
            fx.Glow(point,.11f,.16f,Moonlight,fade*.8f);
        }
    }

    static void ElfSlipIntoShadow(BattleVfxBatch fx,Vector3 body,float width,float height,float time,float fade) {
        for(int i=0;i<4;i++) {
            var path=Radial(time*.9f+i*1.5708f);
            var trail=body+path*width*(.60f+i*.20f)+Vector3.up*(.21f+height*.19f+i*.13f);
            var outline=new Vector3(path.z,.28f,-path.x).normalized;
            fx.Quad(trail,outline*width*.69f,Vector3.up*height*.077f,VioletMist,fade*.81f,5,0);
            fx.Stroke(trail,trail+outline*width*.63f,.083f,Moonlight,fade*.79f);
        }
    }

    static void ElfHexFold(BattleVfxBatch fx,Vector3 place,float age,float duration) {
        float scale=Mathf.Lerp(1.7f,.28f,Mathf.SmoothStep(0,1,age/.59f));
        float fade=Fade(age,duration);
        for(int i=0;i<5;i++) {
            float a=i*1.2566f+age*8f;
            var spot=place+Radial(a)*scale+Vector3.up*(.64f+scale*.46f);
            fx.Glow(spot,.37f,.54f,VioletMist,fade);
            fx.Stroke(spot,spot-Radial(a+1.57f)*scale*.72f,.151f,Moonlight,fade);
        }
        fx.Glow(place+Vector3.up*.83f,scale*.79f,scale*.93f,new Color(.74f,.60f,1f),Fade(age,.31f)*1.37f);
    }

    static void ElfGraceRise(BattleVfxBatch fx,Vector3 body,float age,float duration) {
        float fade=Fade(age,duration),opening=Mathf.Clamp01(age*3.1f);
        fx.Column(body,4.35f,1.30f,Sunlight,fade*.94f);
        for(int i=0;i<12;i++) {
            float angle=i*2.39996f+age*.64f;
            var outward=Radial(angle);
            var point=body+outward*(.39f+i%4*.26f)*opening
                +Vector3.up*(.22f+age*(1.15f+i%5*.57f));
            ElfLeaf(fx,point,Vector3.up+outward*.53f,.23f+i%4*.079f,i%2==0?Ivory:Sunlight,fade*.95f);
        }
        fx.Ground(body,1.63f,Sunlight,fade*.61f,0,age);
    }

    static void ElfWilderness(BattleVfxBatch fx,Vector3 body,float height,float width,float age,float fade) {
        float opening=Mathf.SmoothStep(0,1,age*3.55f);
        for(int i=0;i<5;i++) {
            var direction=Radial(i*2.39996f+age*.26f);
            var leaf=body+direction*width*(.34f+opening*.45f)+Vector3.up*(.31f+opening*height*.58f);
            ElfLeaf(fx,leaf,Vector3.up+direction*.75f,width*.61f,i%2==0?LeafLight:Moss,fade);
            fx.Stroke(body+direction*width*.79f+Vector3.up*.08f,leaf,.056f,Bark,fade*.86f);
        }
    }

    static void ElfManaSparks(BattleVfxBatch fx,Vector3 point,float age,float duration,Color tint,bool drain) {
        float fade=Fade(age,duration);
        for(int i=0;i<10;i++) {
            var outside=Radial(i*2.39996f+age*(drain?1.4f:-2.3f));
            var p=point+outside*(.17f+age*(i%3+1)*1.33f)+Vector3.up*(age*(i%4-1.6f));
            fx.Stroke(p-outside*.38f-Vector3.up*.13f,p,.057f+i%3*.017f,tint,fade*.91f);
        }
        fx.Glow(point,.37f,.55f,tint,Fade(age,.24f)*1.16f);
    }

    static void ElfArc(BattleVfxBatch fx,Vector3 point,float age,Color color,float radius,float strength) {
        if(strength<=.005f)return;
        var prior=point;
        for(int i=0;i<=12;i++) {
            float p=i/12f;
            float a=-.8f+p*2.95f+age*2.4f;
            var q=point+Radial(a)*(radius*(.54f+p*.61f))+Vector3.up*(p*.80f);
            if(i>0)fx.Stroke(prior,q,.13f*Mathf.Sin(p*Mathf.PI)+.035f,color,strength);
            prior=q;
        }
    }

    static void ElfAfterimage(BattleVfxBatch fx,Vector3 center,float height,float age,float duration,bool night) {
        float fade=Fade(age,duration);
        for(int i=0;i<4;i++) {
            float shift=(i+1)*(.18f+age*1.78f);
            var shade=center+fx.Right*shift+Vector3.up*height*.12f;
            fx.Quad(shade,fx.Right*(.23f+i*.08f),fx.Up*height*.45f,night?VioletMist:Renewal,
                fade*(.86f-i*.17f),night?7:0,age+i*.31f);
        }
    }

    static void ElfStarImpact(BattleVfxBatch fx,Vector3 point,float age) {
        float head=Fade(age,.48f);
        var direction=(Vector3.up+fx.Right*.56f).normalized;
        var end=point+direction*(5.2f-age*5.2f);
        if(head>.006f) {
            fx.Stroke(point,end,.26f,Moonlight,head*.98f);
            fx.Stroke(point,Vector3.Lerp(point,end,.63f),.083f,IceWhite,head*1.83f);
            fx.Glow(point,1.1f,1.0f,IceWhite,head*1.61f);
        }
        fx.Ground(point,1.57f+age*3.5f,Moonlight,Fade(age,.68f)*.60f,0,age);
        fx.Spray(point,age,IceWhite,22,4.6f,.68f);
    }
}
}
