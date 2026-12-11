using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
// Cues that need their own trajectory even when the art catalogue assigns
// the same texture to several unrelated skills.
internal static class SkillCues {
    static readonly Vector3 U=Vector3.up;
    static readonly Color Tide=new Color(.07f,.84f,1);
    static readonly Color Reed=new Color(.52f,1,.20f);
    static readonly Color Malice=new Color(1,.05f,.24f);
    static readonly Color Sap=new Color(.12f,1,.36f);
    static readonly Color Dusk=new Color(.44f,.14f,1);
    internal static bool Play(BattleVfxBatch fx,string id,Vector3 p,float r,float t,float age,float a,int seed){
        var mid=p+U*1.52f;
        float hit=1-t;
        float travel=1-hit*hit;
        switch(id){
        case "blackhand:heal":case "pepe:PHea":case "pepe:PHe2":case "pepe-wc3:heal":
        case "pepe:PRes":case "final:APM1:effect":case "final:APM2:effect":case "nerub:nurse":
            VitalArt.Renew(fx,p,2.85f,age+seed*.17f,a);
            if(id=="blackhand:heal")fx.Column(p,3.8f,.42f,Sap,a);
            else if(id=="nerub:nurse")Twist(fx,p,1.35f,2.35f,1-t,Ivory,a,2);
            else if(id is "final:APM1:effect" or "final:APM2:effect")
                fx.Spray(mid,age,Gold,8,2.33f,.75f);
            else Lily(fx,p,r*.91f,travel,a);
            break;
        case "blackhand:bleed":case "blackhand:execute":
            bool lethal=id=="blackhand:execute";
            var slash=(fx.Right-fx.Up*.83f)*(lethal?1.83f:1.04f);
            fx.Stroke(mid-slash,mid+slash*Min(1,t*5),.22f,Malice,a*hit);
            if(lethal)fx.Stroke(mid+U*(4*hit),p,.39f,Ivory,a*hit);
            for(int j=0;j<(lethal?11:6);j++){
                var d=Radial(seed+j*2.39996f);
                var v=d*(1.3f+j%4*.44f)+U*(.7f+j%3*.55f);
                var pos=mid+v*t-U*(3.52f*t*t);
                if(pos.y>p.y)fx.Quad(pos,fx.Right*.094f,(v-U*7*t)*.084f,new Color(.85f,.012f,.02f),a,5,0);
            }
            break;
        case "blackhand:pike":case "blackhand:bolt":case "jade:combo":case "pepe-wc3:rifle_impact":
            var line=(fx.Right+fx.Up*(id=="blackhand:pike"?.36f:-.27f))*r;
            fx.Stroke(mid-line*hit,mid+line*travel,.18f,Ivory,a*hit);
            fx.Spray(mid,age,id=="jade:combo"?Green:Gold,8,5,.42f);
            break;
        case "blackhand:bash":
            fx.Spray(mid,age,Ivory,9,5.4f,.42f);
            SpellMotion.Shock(fx,p,r,t,a,Gold,7);
            break;
        case "blackhand:tithe":case "blackhand:tithe-hit":
            bool pay=id=="blackhand:tithe-hit";
            Twist(fx,p,r,2.94f,pay?t:1-t,pay?Gold:Malice,a,3);
            fx.Glow(mid,.87f,.89f,Gold,a*hit);
            break;
        case "blackhand:judgment":
            SpellMotion.Rim(fx,p,r,Malice,a,.21f);
            for(int i=0;i<5;i++){
                var v=p+Radial(1.2566f*i)*r;
                float high=2.51f+.79f*Sin(age*4+i);
                fx.Stroke(v,v+U*high,.23f,Malice,a);
                fx.Glow(v+U*high,.26f,.48f,Ivory,a);
            }
            break;
        case "blackhand:curse":case "blackhand:invoke":
            Twist(fx,p,r,3.31f,id=="blackhand:invoke"?t:1-t,Dusk,a,3);
            break;
        case "blackhand:silence":
            fx.Stroke(mid-fx.Right*r,mid+fx.Right*r,.22f,Malice,hit);
            SpellMotion.Rim(fx,p,r*(1-.54f*t),Malice,a,.129f,1.8f+hit);
            break;
        case "naga_quake":
            SpellMotion.Shock(fx,p,r,t,a,Tide,12);
            for(int i=0;i<7;i++){
                var d=Radial(i*2.39996f);
                var q=p+d*r*travel+U*.12f;
                var tip=q+(U+d*.39f)*Sin(t*PI)*(1.63f+i%3);
                fx.Stroke(q,tip,.31f,Tide,a);
                fx.Stroke(q-d*.31f,tip-U*.32f,.17f,Ivory,a*.65f);
                VitalArt.Bead(fx,tip,U+d*.39f,.147f,.65f,Tide,Tide*.37f,a);
                fx.Glow(tip+d*.3f,.11f,.16f,Ivory,a);
            }
            break;
        case "naga:spawn":case "naga:split":
            for(int i=-1;i<=1;i+=2){
                var q=p+fx.Right*r*(id=="naga:split"?travel*.79f:.48f)*i;
                SpellMotion.Acid(fx,q,r*.65f,t,a,Tide,true);
            }
            break;
        case "naga_charm":
            Twist(fx,p,r,3.25f,t,new Color(1,.31f,.68f),a,2);
            fx.Glow(mid+U*1.12f,.62f,.72f,Tide,a);
            break;
        case "naga_purge":case "mech:cleanse":
            var clear=id=="naga_purge"?Tide:Green;
            SpellMotion.Rim(fx,p,r*(1-.29f*t),clear,a,.16f,.12f+3.46f*t);
            if(id=="naga_purge")SpellMotion.Acid(fx,p,r,travel,a,Tide,true);
            else fx.Spray(mid,age,Ivory,8,3.6f,.63f);
            break;
        case "naga:ward":case "mech:ward":
            for(int j=0;j<2;j++){
                float h=j==0?travel:1-travel;
                SpellMotion.Rim(fx,p,r*(.77f+.22f*Sin(PI*h)),id=="naga:ward"?Tide:Cyan,a,.17f,.12f+2.86f*h);
            }
            if(id=="mech:ward")fx.Lightning(p+fx.Right*r,mid+U*1.56f,age,a,7,1.31f);
            else Twist(fx,p,r,2.7f,t,Tide,a,2);
            break;
        case "mech:mine":
            SpellMotion.Rim(fx,p,r*hit,Gold,a,.17f);
            fx.Glow(p+U*.38f,.46f,.48f,Malice,Sin(t*PI*3)*.51f+.52f);
            break;
        case "chaos:erase":
            var core=p+U*(2.27f*hit+.12f);
            fx.Glow(core,1.47f*hit,1.85f*hit,new Color(.025f,.012f,.04f),a*.91f,6);
            Twist(fx,p,r,3.1f,1-t,Dusk,a,5);
            fx.Stroke(p,p+U*(5.68f*hit),.34f,Malice,a);
            break;
        case "chaos:mana-burn":
            for(int j=0;j<3;j++){
                var end=mid+Radial(j*2.0944f+seed)*r*travel+U*t;
                fx.Lightning(mid,end,age+j,a,6,1.41f);
                fx.Glow(end,.47f,.61f,Dusk,a);
            }
            break;
        case "chaos:gift":
            Twist(fx,p,r,3.6f,travel,Dusk,a,3);
            fx.Spray(mid,age,Malice,9,3.1f,.72f);
            break;
        case "chaos:seal":
            SpellMotion.Rim(fx,p,r*hit,Malice,a,.18f,.18f+2.43f*hit);
            SpellMotion.Burn(fx,p,r*.83f,2.88f,age,a*travel,5,Malice);
            break;
        case "chaos:fist":
            SpellMotion.Burn(fx,p,r,4.1f,age,a,5,Ember);
            fx.Stroke(p,mid+U*4.2f,.37f,Gold,a*hit);
            break;
        case "chaos:fist-impact":
            SpellMotion.Shock(fx,p,r,t,a,Ember,10);
            SpellMotion.Burn(fx,p,r*.92f,3.48f,age,a,6,Ember);
            break;
        case "nerub:plague":case "nerub-vat":
            fx.Ground(p,r*.98f,new Color(.15f,.27f,.014f),a*.52f,6);
            SpellMotion.Acid(fx,p,r,Repeat(t*(id=="nerub:plague"?3:1),1),a,Reed);
            fx.Rising(p,age,Reed,7,r*.73f,1.77f,a);
            break;
        case "nerub-corrosion":
            VitalArt.Poisoned(fx,p,5.1f,age,a);
            SpellMotion.Acid(fx,p,r,travel,a,Reed);
            break;
        case "nerub-emerald":case "nerub-turquoise":
            bool blue=id=="nerub-turquoise";
            SpellMotion.Acid(fx,p,r*1.29f,t,a,blue?Tide:Reed,blue);
            if(blue)Twist(fx,p,r,1.9f,1-t,Tide,a,2);
            break;
        case "final:APGo:effect":case "pepe:PBll":case "pepe:PHrn":case "pepe:PHr2":
            bool gong=id=="final:APGo:effect";
            int n=id=="pepe:PHr2"?3:id=="pepe:PHrn"?1:2;
            for(int i=0;i<n;i++){
                float wave=t*(1+(n-1)*.25f)-i*.25f;
                if(wave>0&&wave<1)SpellMotion.Rim(fx,p,r*wave*(gong?1.62f:1.2f),gong?Gold:Reed,
                    a*(1-wave),.18f,.17f+wave*(gong?1.78f:.84f));
            }
            if(gong)fx.Rising(p,age,Gold,6,r,2.6f,a);
            break;
        case "final:APL1:effect":
            for(int i=0;i<3;i++){
                var elem=i==0?Ember:i==1?Cyan:Gold;
                var tip=mid+Radial(i*2.0944f+seed)*travel*r*1.32f+U*(1.87f*Sin(PI*t));
                fx.Stroke(mid,tip,.24f,elem,a);
                fx.Glow(tip,.85f,.86f,elem,a);
                if(i==1)fx.Lightning(mid,tip,age,a,7,1.13f);
                if(i==0)SpellMotion.Burn(fx,tip,.43f,1.5f,age,a,3,Ember);
            }
            break;
        case "pepe:PLil":case "pepe:PTmp":case "pepe:PMrk":case "pepe:PMr2":
            Lily(fx,p,r,id=="pepe:PLil"?1-t:travel,a);
            if(id=="pepe:PLil")Twist(fx,p,r,1.62f,t,Reed,a,3);
            break;
        case "pepe:PQua":case "pepe-wc3:stomp":
            SpellMotion.Shock(fx,p,r,t,a,Reed,8);
            SpellMotion.Acid(fx,p,r,t,a,Tide,true);
            break;
        case "pepe-wc3:stun":
            for(int j=0;j<3;j++){
                var spark=p+U*3.12f+Radial(age*9+j*2.0944f)*.82f;
                fx.Glow(spark,.34f,.34f,Gold,a);
                fx.Stroke(spark-U*.21f,spark+U*.21f,.09f,Ivory,a);
            }
            break;
        case "pepe-wc3:bloodlust":case "pepe:PInf":case "pepe:PIn2":
            SpellMotion.Surge(fx,p,r,3.23f,age,a,Gold);
            fx.Spray(p,age,Reed,7,3.1f,.56f);
            break;
        case "pepe:PEva":
            fx.Stroke(mid-fx.Right*1.73f,mid+fx.Right*.8f,.21f,Green,a*hit);
            fx.Stroke(mid-fx.Right*1.32f+U*.51f,mid+fx.Right*.51f+U*.51f,.11f,Ivory,a*hit);
            break;
        case "pepe:reed-tower":
            SpellMotion.Acid(fx,p,r,t,a,Reed,true);break;
        case "ultimate:rescue":
            SpellMotion.Shock(fx,p,r,t,a,Gold,16);
            fx.Column(p,5.86f,1.36f,Ivory,a*hit);
            fx.Spray(mid,age,Cyan,11,6.12f,.72f);
            break;
        default:return false;
        }
        return true;
    }

    static void Lily(BattleVfxBatch fx,Vector3 p,float r,float t,float a){
        for(int i=0;i<7;i++){
            var d=Radial(i*.8976f);
            var side=Vector3.Cross(d,U);
            var q=p+d*r*(.61f+.33f*t)+U*(.18f+.3f*Sin(PI*t));
            fx.Quad(q,side*r*.22f,d*(.41f*r)+U*(1-t)*.78f,Reed,a,10,i);
            fx.Glow(q,.21f,.25f,Green,a);
        }
    }

    internal static void Twist(BattleVfxBatch fx,Vector3 p,float r,float h,float t,Color tint,float a,int count){
        for(int i=0;i<count;i++){
            float phase=i*(2*PI/count);
            var tip=p+Radial(phase+t*5)*r*(1-.36f*t)+U*(.16f+h*t);
            fx.Glow(tip,.34f,.47f,tint,a);
            for(int j=1;j<=6;j++){
                float f=Max(0,t-.046f*j);
                var pos=p+Radial(phase+f*5)*r*(1-.36f*f)+U*(.16f+h*f);
                if(f==t)break;
                fx.Stroke(tip,pos,.201f-j*.022f,tint,a*(1-.12f*j));
                tip=pos;
                if(f==0)break;
            }
        }
    }
}
}
