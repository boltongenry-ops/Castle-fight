using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    // All accents write into the existing battle mesh. No per-impact renderers or lights.
    static void ImpactArc(BattleVfxBatch fx,Vector3 center,Vector3 x,Vector3 y,float angle,float span,
        float width,Color edge,Color core,float power,int segments=12){
        var last=center+Mathf.Cos(angle)*x+Mathf.Sin(angle)*y;
        for(int i=1;i<=segments;i++){
            float s=i/(float)segments;
            float a=angle+s*span;
            var next=center+Mathf.Cos(a)*x+Mathf.Sin(a)*y;
            float thickness=width*Mathf.Sin((i-.5f)*Mathf.PI/segments);
            fx.Stroke(last,next,thickness*2.35f,edge,power*.46f);
            fx.Stroke(last,next,thickness,core,power);
            last=next;
        }
    }

    static void HexWisps(BattleVfxBatch fx,Vector3 point,float size,float height,float time,float alpha){
        for(int i=0;i<2;i++){
            float a=time*3.4f+Mathf.PI*i;
            var center=point+Vector3.up*(height*(.51f+.19f*Mathf.Sin(time*4+i*3.14f)));
            var x=Vector3.right*size*.73f;
            var y=(Vector3.forward*.73f+Vector3.up*.29f)*size;
            var head=center+Mathf.Cos(a)*x+Mathf.Sin(a)*y;
            ImpactArc(fx,center,x,y,a,-1.92f,.16f,Purple,new Color(1,.50f,.99f),alpha,9);
            fx.Glow(head,.40f,.43f,Purple,alpha);
            for(int j=1;j<=4;j++){
                float b=a-j*.39f;
                var mote=center+x*Mathf.Cos(b)+y*Mathf.Sin(b)+Vector3.up*(.22f*Mathf.Sin(time*4+j*7.7f));
                fx.Glow(mote,.079f,.13f,Purple,alpha*(1.27f-j*.15f));
            }
            fx.Glow(head,.095f,.19f,Ivory,alpha);
        }
    }

    static void SpiritImpact(BattleVfxBatch fx,string id,Vector3 p,float radius,float age,float life,int seed){
        float t=Mathf.Clamp01(age/life),fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1,t));
        float r=Mathf.Clamp(radius,1.35f,6f);
        float angle=(seed%113)*.71f;
        bool mobile=Application.isMobilePlatform;
        if(id=="jade:panda_stomp"){
            float front=1-(1-t)*(1-t)*(1-t);
            fx.Ground(p,r*front*1.25f,Gold,fade*.9f,1,age);
            fx.Ground(p,r*front,new Color(.45f,.19f,.048f),fade*.54f,0);
            fx.Glow(p+Vector3.up*.33f,2.4f,1.2f,Ivory,Fade(age,.22f));
            // Fissures split out from the hit, with a bright edge and a cooling inner seam.
            for(int i=0;i<(mobile?5:8);i++){
                float bearing=angle+i*2.39996f;
                var prior=p+Vector3.up*.11f;
                for(int j=1;j<=5;j++){
                    float along=Mathf.Clamp01(front*5-j+1);
                    if(along<=0)break;
                    var contact=p+Vector3.up*.11f+Radial(bearing+Mathf.Sin(i+j*4.31f)*.115f)
                        *(r*(j-1+along)*(.125f+.023f*(i%3)));
                    var delta=contact-prior;
                    var normal=Vector3.Cross(delta,Vector3.up).normalized;
                    float thick=(.23f-j*.025f)*fade;
                    fx.Quad((contact+prior)*.5f,delta*.59f,normal*thick,new Color(.13f,.073f,.032f),fade*.97f,5,0);
                    fx.Stroke(prior,contact,thick*.61f,Gold,fade*(1.27f-t*.82f));
                    prior=contact;
                }
            }
            int rocks=mobile?9:15;
            for(int i=0;i<rocks;i++){
                var d=Radial(angle+2.39996f*i);
                float rise=Mathf.Sin(t*Mathf.PI);
                float size=(.15f+i%4*.073f)*(.64f+.36f*rise);
                var center=p+d*r*(.1f+front*(.38f+i%5*.122f))+Vector3.up*(.15f+rise*(.42f+i%4*.47f));
                var axis=Vector3.Cross(d,Vector3.up);
                var top=center+(Vector3.up*Mathf.Cos(age*6+i)+d*Mathf.Sin(age*6+i))*size;
                var side=axis*size;
                var depth=(d*Mathf.Cos(age*6+i)-Vector3.up*Mathf.Sin(age*6+i))*size;
                var basePoint=center-(top-center)*1.24f;
                fx.Surface(top,center-side,center+depth,new Color(.79f,.53f,.22f),fade);
                fx.Surface(top,center+depth,center+side,new Color(.42f,.31f,.20f),fade);
                fx.Surface(basePoint,center-side,center+depth,new Color(.28f,.17f,.09f),fade);
                fx.Surface(basePoint,center+depth,center+side,new Color(.19f,.12f,.09f),fade);
                fx.Stroke(center-side,top,.087f,Gold,fade*.94f);
                fx.Glow(center-d*size*1.8f,size*1.9f,size*1.2f,Ember,fade*.49f);
            }
        }else if(id=="jade:panda_brew"){
            float spread=1-(1-t)*(1-t);
            fx.Ground(p,r*spread*1.2f,Ember,fade*.90f,1,t);
            fx.Glow(p+Vector3.up*.39f,2,1.44f,Gold,Fade(age,.29f),2,age);
            int tongues=mobile?9:15;
            for(int j=0;j<(mobile?13:24);j++){
                float a=angle+j*2.39996f;
                var d=Radial(a);
                float rise=t*(1.7f+j%4*.54f);
                var spark=p+d*(r*(.08f+spread*(.43f+j%5*.14f)))+Vector3.up*(.32f+rise);
                var velocity=d*(.37f*(1-t))+Vector3.up*(.082f+.035f*(j%4));
                fx.Stroke(spark-velocity,spark,.073f,Gold,fade);
                fx.Glow(spark,.14f,.15f,Ember,fade*.96f);
            }
            for(int i=0;i<tongues;i++){
                var d=Radial(angle+i*2.39996f+t*.47f);
                float lift=(.43f+.25f*(i%4))*Mathf.Sin(t*Mathf.PI);
                var foot=p+d*r*spread*(.36f+i%5*.14f)+Vector3.up*.19f;
                float flicker=.86f+.14f*Mathf.Sin(i+age*18);
                float h=(.34f+lift)*flicker;
                var up=(Vector3.up+d*.50f)*h;
                fx.Quad(foot+up,fx.Right*h*.55f,up*1.32f,Ember,fade*.93f,2,i+age);
                fx.Glow(foot+up*.62f,.34f,.58f,Gold,fade*flicker,2,age+i*.26f);
                fx.Stroke(foot+up*2.03f,foot+up*2.29f,.063f,Ivory,fade*.86f);
            }
        }else if(id=="jade:panda_gust"){
            var hit=p+Vector3.up*1.12f;
            float flash=fade*(.46f+.58f*Mathf.Clamp01(1-t*3)+.58f*Mathf.Max(0,1-Mathf.Abs(t-.49f)*9));
            if(flash>0){
                var top=hit+Vector3.up*6.9f+fx.Right*.61f;
                var prior=top;
                for(int i=1;i<=12;i++){
                    var next=Vector3.Lerp(top,hit,i/12f);
                    if(i!=12)next+=fx.Right*(Mathf.Sin(angle+i*4.67f+(t>.425f?2:0))*.49f+Mathf.Sin(i*2.1f+t*13)*.11f);
                    fx.Stroke(prior,next,.81f,new Color(.13f,.31f,1),.29f*flash);
                    fx.Stroke(prior,next,.36f,Cyan,.86f*flash);
                    fx.Stroke(prior,next,.143f,Color.white,flash*1.62f);
                    if(i==5||i==9){
                        var fork=next+fx.Right*(i==5?1.65f:-1.42f)-Vector3.up*1.81f;
                        fx.Lightning(next,fork,age,flash,6,1.58f);
                        fx.Glow(fork,.27f,.32f,Cyan,.58f*flash);
                    }
                    prior=next;
                }
            }
            fx.Ground(p,1.82f,Cyan,fade*.71f,1,age);
            fx.Glow(hit,1.85f,1.18f,Cyan,flash);
            fx.Glow(hit,.23f,1.55f,Cyan,fade);
            fx.Glow(hit,1.29f,.16f,Color.white,fade);
            fx.Spray(hit,age,Cyan,mobile?6:11,4,life);
        }
    }
}
}
