using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;
namespace CastleFight {
// World-space accents shared by the spell renderers. Flat additive triangles
// use the center of the existing glow shader. No new texture or runtime bundle.
internal static class SpellMotion {
    static readonly Vector3 U=Vector3.up;
    static readonly Vector2 Mid=new Vector2(.5f,.5f);
    internal static void Rim(BattleVfxBatch fx,Vector3 p,float radius,Color tint,float light,float width=.095f,float lift=.095f){
        if(light<.012f||radius<.04f)return;
        int n=Application.isMobilePlatform?20:32;
        var edge=tint;edge.a=0;
        var center=p+U*lift;
        int previous=-1;
        for(int i=0;i<=n;i++){
            var ray=Radial(i*(PI*2/n));
            tint.a=light;
            int k=fx.AddSurfaceVertex(center+ray*(radius-width),Mid,edge,0,0);
            fx.AddSurfaceVertex(center+ray*radius,Mid,tint,0,0);
            fx.AddSurfaceVertex(center+ray*(radius+width),Mid,edge,0,0);
            if(i!=0){
                fx.AddSurfaceCell(previous,k,k+1,previous+1);
                fx.AddSurfaceCell(previous+1,k+1,k+2,previous+2);
            }
            previous=k;
        }
    }

    internal static void Drop(BattleVfxBatch fx,Vector3 p,Vector3 axis,Color color,float size,float light){
        if(light<.015f)return;
        var dir=axis.normalized;
        var across=Vector3.Cross(dir,Vector3.Cross(fx.Right,fx.Up));
        if(across.sqrMagnitude<.02f)across=fx.Right;
        fx.Quad(p,across.normalized*size,dir*(size*1.52f),color,light,6,0);
        fx.Glow(p+fx.Up*(size*.37f),size*.74f,size*.65f,Ivory,light);
    }

    internal static void Acid(BattleVfxBatch fx,Vector3 p,float r,float t,float fade,Color tint,bool sea=false){
        float h=4*t*(1-t);
        var q=p+U*.13f;
        fx.Ground(p,r*.72f,tint,.38f*fade,0);
        for(int i=0;i<(Application.isMobilePlatform?6:9);i++){
            var ray=Radial(i*2.39996f);
            float reach=r*(.43f+i%4*.16f);
            float peak=(sea?1.55f:1.04f)+i%3*.38f;
            var at=q+ray*(reach*t)+U*(peak*h);
            var vel=ray*reach+U*(4*peak*(1-2*t));
            fx.Stroke(at-vel*.066f,at,.092f,tint,fade);
            VitalArt.Bead(fx,at,vel,.099f+.024f*(i%3),.25f+Abs(1-2*t)*.28f,tint,tint*.31f,fade);
            var small=at+ray*(.24f+.16f*t)+U*(.14f+i%3*.15f);
            fx.Glow(small,.079f,.103f,tint,fade,6);
            if(i%2==0)fx.Glow(at,.34f,.34f,tint,fade*.55f);
        }
    }

    internal static void Burn(BattleVfxBatch fx,Vector3 p,float radius,float height,float time,float alpha,int count,Color color){
        if(alpha<.012f)return;
        fx.Ground(p,radius*.98f,color,.57f*alpha,0);
        for(int i=0;i<count;i++){
            var ray=Radial(i*2.39996f);
            var q=p+ray*(radius*(i==0?0:.32f+(i%4)*.165f))+U*.06f;
            float phase=time+i*.61f;
            float h=height*(.45f+.12f*Sin(7*phase)+.075f*Cos(13*phase)+.08f*(i%3));
            float w=Clamp(radius*.28f,.22f,.86f);
            var flame=U*h+fx.Up*(h*.22f)+fx.Right*(w*.31f*Sin(phase*5));
            fx.Quad(q+flame*.78f,fx.Right*w,flame,color,alpha,9,phase);
            fx.Glow(q+U*(h*.33f),w*.89f,h*.63f,Gold,.93f*alpha);
            float life=Repeat(phase*1.32f,1);
            var spark=q+U*(height*life*1.6f)+ray*life*.47f;
            fx.Glow(spark,.084f,.16f,Ivory,alpha*Sin(PI*life));
        }
    }

    internal static void Vents(BattleVfxBatch fx,Vector3 p,float r,float time,float alpha){
        for(int i=0;i<6;i++){
            float u=Repeat(time*1.6f+i*.618f,1);
            var axis=Radial(i*2.39996f);
            var a=p+axis*(r*(.52f+.23f*u))+U*(.56f+u*1.43f);
            float light=Sin(PI*u)*alpha;
            fx.Stroke(a,a+(axis*.46f+U)*.46f,.11f,Ember,light);
            fx.Glow(a,.18f,.24f,Gold,light);
        }
    }
    internal static void Surge(BattleVfxBatch fx,Vector3 p,float r,float h,float time,float alpha,Color tint){
        for(int i=0;i<5;i++){
            float u=Repeat(time*.87f+i*.2f,1);
            var dir=Radial(time*1.6f+i*2.39996f);
            var tail=p+dir*(r*.69f)+U*(.21f+h*u*.79f);
            var tip=tail+U*h*.24f+Vector3.Cross(U,dir)*r*.29f;
            float light=Sin(PI*u)*alpha;
            fx.Stroke(tail,tip,.16f,tint,light);
            fx.Glow(tip,.14f,.22f,Color.Lerp(tint,Ivory,.44f),light);
        }
    }

    internal static void Shock(BattleVfxBatch fx,Vector3 p,float r,float t,float alpha,Color tint,int count){
        float wave=1-(1-t)*(1-t);
        Rim(fx,p,r*wave,tint,alpha*1.15f,.12f+r*.025f);
        fx.Glow(p+U*.28f,r*.5f,1.3f,Ivory,alpha*Max(0,1-t*4));
        for(int i=0;i<count;i++){
            var ray=Radial(i*2.39996f);
            float lift=Max(0,t*(.85f-t))*(4.8f+i%5);
            var point=p+ray*(r*(.2f+.07f*(i%6))*wave)+U*(.12f+lift);
            var dir=(ray+U*(.85f-2*t)*2).normalized;
            fx.Quad(point,fx.Right*(.08f+.032f*(i%3)),dir*.17f,tint*.55f,alpha,6,0);
            if(i%2==0)fx.Stroke(point-dir*.34f,point,.074f,Gold,alpha);
        }
    }
}
}
