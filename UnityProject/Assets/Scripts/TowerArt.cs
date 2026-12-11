using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
// World-space details in the existing battle mesh. The simulation owns attack
// cadence, special shots and status lifetimes (including replay and Party).
internal static class TowerArt {
    static readonly Vector3 U=Vector3.up;
    static readonly Color Ink=new Color(.025f,.012f,.056f);
    static readonly Color Quill=new Color(.15f,.12f,.29f);
    static readonly Color Lilac=new Color(.68f,.57f,1);
    static readonly Color Ocean=new Color(.10f,.92f,.82f);
    static readonly Color Honey=new Color(1,.51f,.12f);

    static void Rook(BattleVfxBatch fx,Vector3 p,Vector3 course,float size,float beat,float alpha){
        if(alpha<.035f)return;
        var x=course.normalized*size;
        var side=Vector3.Cross(course,U).normalized*size;
        var up=Vector3.Cross(side,course).normalized*size;
        float flap=Sin(beat),flex=Sin(beat-.8f);
        fx.Quad(p,side*.165f,x*.51f,Ink,alpha,6,0);
        fx.Surface(p+x*.55f,p+x*.24f+side*.117f,p+x*.24f-side*.117f,Ink,alpha);
        fx.Surface(p-x*.16f,p-x*.64f+side*.18f,p-x*.64f-side*.18f,Quill,alpha);
        for(int sign=-1;sign<=1;sign+=2){
            var y=side*sign;
            var elbow=p+x*.19f+y*(.52f-.09f*Abs(flap))+up*(.32f*flap);
            var wrist=elbow-x*.14f+y*.24f+up*(.21f*flex);
            var back=p-x*.25f+y*.36f+up*.16f*flap;
            fx.Surface(p+x*.19f,elbow,back,Ink,alpha);
            fx.Surface(p+x*.19f,back,p-x*.28f,Ink,alpha);
            fx.Surface(elbow,wrist,back,Ink,alpha);
            fx.Stroke(p+x*.19f,elbow,size*.057f,Lilac,alpha*.95f);
            for(int j=0;j<4;j++){
                var tip=wrist+y*(.48f-.11f*j)-x*(.21f+.12f*j)+up*(.28f-.05f*j)*flex;
                fx.Surface(Vector3.Lerp(wrist,back,j*.22f),Vector3.Lerp(wrist,back,(j+1)*.25f),tip,j%2==0?Ink:Quill,alpha);
                if(j==0)fx.Stroke(wrist,tip,size*.045f,Lilac,alpha);
            }
        }
        fx.Glow(p+x*.35f+up*.08f,size*.105f,size*.092f,Ember,alpha*1.6f);
    }

    // A ground shadow edged by uneven moving currents of ink. No fog sheets.
    internal static void Murder(BattleVfxBatch fx,Vector3 p,float r,float time,float alpha,bool nest){
        fx.Ground(p,r*1.10f,Ink,alpha*.75f,6);
        for(int i=0;i<3;i++){
            float a=time*(nest?.95f:2.55f)+i*2.0944f;
            float radius=r*(.84f+.082f*Sin(a*3+time));
            var d=Radial(a);
            var b=p+d*radius+U*(.16f+.095f*Sin(2*a));
            var tangent=Radial(a+1.5708f);
            var last=b;
            for(int j=1;j<=6;j++){
                float s=j/6f;
                var q=p+Radial(a-1.27f*s)*radius*(1-.18f*s*s)+U*.13f;
                fx.Quad((last+q)*.5f,(q-last)*.86f,d*(r*.141f*(1-.77f*s)),Ink,alpha,5,0);
                fx.Stroke(last,q,.137f*(1-.68f*s),Purple,alpha*(1-s));
                last=q;
            }
            if(!nest||i==2){
                fx.Glow(b,.29f,.19f,Lilac,alpha);
                continue;
            }
            Rook(fx,b+d*.31f+U*(.89f+.56f*Sin(a*2)),tangent,.67f,time*10+i*2,alpha);
        }
    }

    internal static void Unbind(BattleVfxBatch fx,Vector3 p,float t,float fade,int seed){
        for(int i=0;i<3;i++){
            var axis=Radial(i*2.0944f+seed*.81f+t*.52f);
            var q=p+axis*(.24f+2.36f*t)+U*(.59f+t*(2+i*.61f));
            Rook(fx,q,axis,.48f+.18f*t,t*12+i,fade);
            fx.Stroke(q-axis*.76f-U*.75f,q,.152f,Purple,fade);
        }
    }

    internal static void Missile(BattleVfxBatch fx,string key,Vector3 p,Vector3 tail,Vector3 axis,Vector3 side,float time){
        var lift=Vector3.Cross(side,axis);
        switch(key){
        case "hand-raven":
            Rook(fx,p-axis*.43f,axis,.98f,time*19,1);
            fx.Stroke(tail,p,.29f,Purple,.76f);
            break;
        case "hand-raven-arrow":case "bH18":
            fx.Quad((p+tail)*.5f,(p-tail)*.59f,side*.133f,Ink,.85f,5,0);
            fx.Stroke(tail,p,.066f,Lilac,.95f);
            break;
        case "h006": // hot iron tip and two short tracer sparks
            fx.Glow(p,.42f,.27f,Honey,1.3f);
            fx.Stroke(p-axis*1.06f,p,.066f,Ivory,1);
            fx.Stroke(p-axis*.81f-lift*.16f,p-axis*.4f,.047f,Gold,.86f);
            break;
        case "h001":
            SpellMotion.Burn(fx,p-axis*.37f,.33f,.92f,time,.78f,3,Ember);
            fx.Stroke(tail,p,.24f,Honey,.85f);
            break;
        case "o000":case "o000.1":
            for(int j=-1;j<=1;j+=2){
                var edge=p-axis*.3f+side*(.14f*j);
                fx.Stroke(edge-axis*.94f+lift*(Sin(time*28)*.14f)-side*.09f*j,edge,.077f,Ember,.96f);
            }
            break;
        case "h01O":
            for(int j=0;j<4;j++){
                float a=time*11+j*1.57f;
                var w=p-axis*(.24f+j*.29f)+(side*Cos(a)+lift*Sin(a))*(.21f+j*.055f);
                fx.Stroke(w,w-axis*.65f,.14f,Green,.94f-j*.16f);
                fx.Glow(w,.24f,.28f,Green,.81f);
            }
            break;
        case "h03Q":
            for(int j=0;j<3;j++){
                float a=time*4+j*2.0944f;
                var d=side*Cos(a)+lift*Sin(a);
                fx.FrostShard(p+d*.21f-axis*(1+j*.21f),axis,d,.78f,.105f,Cyan,.85f);
            }
            break;
        case "h05L":fx.Lightning(tail,p,time,1,6,1.23f);break;
        case "h014":
            for(int i=0;i<2;i++){
                var d=(side*Cos(time*17)+lift*Sin(time*17))*(i==0?.34f:-.34f);
                fx.Stroke(p+d-axis*.48f,tail-d,.093f,Gold,.95f);
                fx.Glow(p+d-axis*.48f,.23f,.23f,Ivory,.95f);
            }
            break;
        case "h073":
            for(int i=0;i<4;i++){
                var v=p+side*(Sin(time*7+i*.62f)*.51f)-axis*i*.47f;
                fx.Glow(v,.34f-i*.045f,.34f-i*.045f,Lilac,.89f,12,time);
            }
            break;
        case "h061":
            for(int i=0;i<3;i++){
                float a=time*9+i*2.0944f;
                var v=p+(side*Sin(a)+lift*Cos(a))*.39f;
                fx.Stroke(v,v-axis*.72f,.159f,i==0?Ember:i==1?Cyan:Green,1.1f);
            }
            break;
        case "n02D":
            for(int j=0;j<3;j++){
                float spin=time*12+j*2.094f;
                fx.Quad(p-axis*(.89f+j*.44f)+side*Sin(spin)*.48f,side*.19f,(axis*Cos(spin)+lift*Sin(spin))*.38f,Green,.87f,10,spin);
            }
            break;
        case "n01J":
            var scythe=side*Cos(time*19)+lift*Sin(time*19);
            fx.Stroke(p-scythe*.71f,p+scythe*.71f,.139f,Purple,.96f);
            fx.Stroke(p-scythe*.71f,p+axis*.38f,.072f,Lilac,.92f);
            break;
        case "hNT1":case "hNT2":
            int n=key=="hNT2"?6:4;
            for(int j=0;j<n;j++){
                float a=j*(2*PI/n)+time*3;
                var tip=p+(side*Cos(a)+lift*Sin(a))*(n==6?.63f:.39f);
                fx.Stroke(tail,tip,.047f,Ivory,.77f);
                fx.Glow(tip,.115f,.115f,Green,.84f);
            }
            break;
        case "pB10":case "pB10.1":
            SpellMotion.Drop(fx,p-axis*.4f,axis,Green,.176f,.97f);
            SpellMotion.Drop(fx,p-axis*1.24f-U*.19f,axis,Ocean,.12f,.83f);
            break;
        case "c008":case "c018":
            bool longbow=key=="c018";
            var end=p-axis*(longbow?2.45f:1.24f);
            fx.Stroke(end,p,longbow?.097f:.072f,Honey,.94f);
            if(longbow)fx.Stroke(end-side*.28f,p,.048f,Ivory,.87f);
            break;
        }
    }

    internal static void Building(BattleVfxBatch fx,string id,HumanMatch.Hut hut,Vector3 p,float time){
        float pulse=.5f+.5f*Sin(time*4);
        switch(id){
        case "bH18":
            Murder(fx,p,3.38f,time,.93f,true);
            if(hut.attackSerial>0&&hut.attackSerial%3==0&&hut.attackPoseLeft>0){
                float power=Clamp01(hut.attackPoseLeft*4);
                fx.Glow(p+U*4.82f,1.52f,1.41f,Purple,power);
                fx.Rising(p,time,Lilac,6,2.1f,4.7f,power);
            }
            break;
        case "h00G": // tide lines carrying luminous pearls up the reef
            for(int i=0;i<3;i++){
                float angle=time*.68f+2.0944f*i;
                var prev=p+Radial(angle)*3.1f+U*.12f;
                for(int j=1;j<=7;j++){
                    float v=j/7f;
                    var tip=p+Radial(angle-v*1.52f)*(3.1f-.62f*v)+U*(.12f+.47f*v*v);
                    fx.Stroke(prev,tip,.05f+.13f*v,Ocean,.18f+.74f*v);
                    prev=tip;
                }
                float t=Repeat(time*.64f+i/3f,1);
                var pearl=prev+U*(2.66f*t)+Radial(angle-1.52f)*(.18f*Sin(t*8));
                float a=Sin(PI*t);
                fx.Glow(pearl,.39f,.53f,Ocean,a);
                SpellMotion.Drop(fx,pearl,U,Ocean,.15f,a);
            }
            break;
        case "h09T":
            var pole=p+U*5.61f;
            fx.Glow(pole,.69f,.86f,Cyan,.65f+pulse*.45f);
            for(int i=0;i<2;i++){
                float cycle=Repeat(time*1.62f+i*.56f,1);
                var tip=p+Radial(Floor(time*1.62f+i*.56f)*2.39996f+PI*i)*3.04f+U*.24f;
                fx.Lightning(pole,tip,time+i,Sin(PI*cycle),9,1.72f);
                fx.Glow(tip,.51f,.34f,Cyan,Sin(PI*cycle));
            }
            break;
        case "h100":
            var weld=p+Radial(time*.9f)*2.64f+U*(1.12f+.68f*Cos(time*3));
            fx.Spray(weld,Repeat(time,.52f),Gold,6,3.8f,.52f);
            fx.Glow(weld,.53f,.62f,Ivory,pulse);
            break;
        case "h03Q":
            for(int i=0;i<5;i++){
                var frost=Radial(i*2.51327f);
                float rise=Repeat(time*.45f+i*.2f,1);
                var ice=p+frost*2.54f+U*.13f;
                fx.FrostShard(ice,(U+frost*.5f).normalized,Vector3.Cross(U,frost),.36f+Sin(PI*rise)*.96f,.21f,Cyan,.86f);
                fx.Glow(ice+U*(rise*2.05f),.27f,.38f,Cyan,Sin(PI*rise));
            }
            break;
        case "h01O":
            for(int j=0;j<3;j++){
                float v=Repeat(time*.46f+j/3f,1);
                var w=p+Radial(time*1.85f+j*2.0944f)*(2.84f-1.63f*v*v)+U*(.18f+v*5);
                fx.Stroke(w,w-Radial(time*1.85f+j*2.0944f+1.57f)*.65f-U*.68f,.18f,Green,Sin(PI*v));
                fx.Glow(w,.39f,.48f,Green,Sin(PI*v));
            }
            break;
        case "h01F":
            SpellMotion.Vents(fx,p,3.86f,time,.88f);
            break;
        case "hNC1":
            for(int j=0;j<4;j++){
                float v=Repeat(time*.89f+j*.25f,1);
                var w=p+Radial(j*2.39996f+Floor(time*.89f+j*.25f))*(2.14f+v*.93f);
                var acid=new Color(.69f,1,.084f);
                SpellMotion.Drop(fx,w+U*(.19f+v*(1-v)*5),U,acid,.205f,Sin(PI*v));
                fx.Ground(w,.6f*v,acid,v*.81f,0);
            }
            break;
        case "h073":
            fx.Glow(p+U*4.41f,.75f,.75f,Lilac,.71f+.24f*pulse,12,time);
            fx.Rising(p,time,Lilac,5,2.48f,3.92f,.69f);
            break;
        case "h014":
            var lens=p+U*4.72f;
            fx.Glow(lens,.72f,.95f,Gold,.64f+.31f*pulse);
            for(int j=-1;j<=1;j+=2){
                var hand=lens+Radial(time*2.9f)*j*1.45f+U*(.61f*Cos(time*2.9f)*j);
                fx.Glow(hand,.3f,.3f,Ivory,.89f);
                fx.Stroke(lens,hand,.062f,Gold,.79f);
            }
            break;
        case "h02A":
            for(int j=0;j<5;j++){
                float beat=time*1.6f+j*1.2566f;
                var leaf=p+Radial(beat)*3.04f+U*(1.73f+Sin(beat*2)*.79f);
                fx.Quad(leaf,fx.Right*.22f,(U+Radial(beat+1.57f))*.42f,Green,.94f,10,beat);
                fx.Stroke(leaf,leaf-Radial(beat+1.57f)*.88f,.055f,Green,.49f);
            }
            break;
        case "h062":
            for(int j=0;j<6;j++){
                float beat=Repeat(.67f*time+j/6f,1);
                var energy=p+Radial(j*2.4f)*(3.16f-1.8f*beat)+U*(.16f+beat*beat*3.47f);
                fx.Glow(energy,.31f,.42f,Cyan,Sin(PI*beat));
                fx.Stroke(energy,energy+Radial(j*2.4f)*.39f-U*beat,.11f,Lilac,Sin(PI*beat));
            }
            break;
        case "h06J":case "h05R":
            if(hut.attackPoseLeft<=0)break;
            float b=1-Clamp01(hut.attackPoseLeft/.3f);
            SpellMotion.Rim(fx,p,2.62f+b*.62f,Cyan,1-b,.21f,.31f+b*2.8f);
            if(id=="h05R")SpellMotion.Rim(fx,p,2.72f+b*.4f,Lilac,1-b,.16f,.11f+b*1.21f);
            break;
        }
    }
}
}
