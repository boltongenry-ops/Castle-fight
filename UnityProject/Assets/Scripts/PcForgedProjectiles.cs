using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    static readonly Color BluedSteel=new Color(.27f,.35f,.41f);
    static readonly Color SteelPolish=new Color(.87f,.93f,.96f);
    static readonly Color AshWood=new Color(.23f,.16f,.105f);

    static void FittedArrow(BattleVfxBatch fx,RangedArt art,Vector3 tip,Vector3 tail,Vector3 axis,Vector3 side,Vector3 lift) {
        bool spear=art.shape==MissileShape.Spear,bolt=art.shape==MissileShape.Bolt;
        float length=(spear?1.93f:bolt?.92f:1.26f)*art.length;
        float width=art.width*(spear?1.20f:1f);
        var rear=tip-axis*length;
        var shoulder=tip-axis*(spear?.46f:bolt?.28f:.34f)*art.length;
        var raven=art.key.StartsWith("hand-raven",System.StringComparison.Ordinal);
        Color shaft=raven?new Color(.024f,.024f,.032f):Color.Lerp(AshWood,art.main,.33f);
        Color metal=raven?new Color(.086f,.072f,.111f):Color.Lerp(BluedSteel,art.main,.43f);
        Color edge=raven?new Color(.24f,.24f,.30f):Color.Lerp(SteelPolish,art.edge,.48f);
        float shaftWidth=(spear?.055f:bolt?.057f:.036f)*width;
        FacetedTube(fx,rear,shoulder,side,lift,shaftWidth,shaftWidth*.77f,shaft,edge*.61f,4,raven?1:3);
        var camber=shoulder+axis*.17f*art.length;
        var left=camber-side*(spear?.155f:bolt?.125f:.105f)*width;
        var right=camber+side*(spear?.16f:bolt?.125f:.115f)*width;
        var ridge=camber+lift*.055f*width;
        fx.Surface(tip,left,ridge,edge);
        fx.Surface(tip,ridge,right,metal);
        fx.Surface(shoulder,ridge,left,metal);
        fx.Surface(shoulder,right,ridge,edge*.78f);
        fx.Surface(tip,right,shoulder,metal*.79f);
        fx.Surface(tip,shoulder,left,edge*.78f);
        fx.Stroke(left,tip,.022f*width,edge,.84f);
        fx.Stroke(ridge,tip,.016f*width,edge,.88f);
        for(int i=0;i<2+art.signature%2;i++) {
            var collar=shoulder-axis*(.044f+i*.052f);
            FacetedTube(fx,collar-axis*.029f,collar,side,lift,shaftWidth*1.35f,shaftWidth*1.24f,art.main,edge,4);
        }
        var quill=rear+axis*(spear?.31f:.22f)*art.length;
        int feathers=spear?2:3;
        for(int i=0;i<feathers;i++) {
            float angle=(i*2*Mathf.PI/feathers)+art.signature*.33f;
            var flank=(side*Mathf.Cos(angle)+lift*Mathf.Sin(angle))*width;
            var neck=quill+axis*.055f;
            var vane=rear+flank*(spear?.19f:.15f);
            var notch=vane+axis*.081f-flank*.040f;
            var cloth=raven?new Color(.057f,.058f,.077f):Color.Lerp(art.main,art.edge,i%2==0?.29f:.56f);
            fx.Surface(neck,notch,quill+flank*.071f,cloth);
            fx.Surface(neck,rear+axis*.03f,vane,cloth*.78f);
            fx.Surface(neck,vane,notch,cloth);
            fx.Stroke(vane,notch,.017f,art.edge,.76f);
        }
        fx.Stroke(tail,rear,.044f*width,art.main,.45f);
    }

    static void ThrownWeapon(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 travel,Vector3 right,Vector3 up,float roll) {
        float length=art.length,width=art.width;
        var turn=(right*.73f+up*.68f).normalized;
        var axis=travel*Mathf.Cos(roll)+turn*Mathf.Sin(roll);
        var side=turn*Mathf.Cos(roll)-travel*Mathf.Sin(roll);
        var face=Vector3.Cross(axis,side).normalized;
        var center=head-travel*.17f;
        Color bevel=Color.Lerp(SteelPolish,art.edge,.53f);
        Color steel=Color.Lerp(BluedSteel,art.main,.34f);
        if(art.shape==MissileShape.Blade) {
            var prior=center-axis*.60f*length;
            var spine=center-side*.14f*width;
            for(int i=1;i<=7;i++) {
                float t=i/7f;
                var edge=center+axis*((t-.5f)*length*1.2f)+side*(Mathf.Sin(Mathf.PI*t)*.44f*width);
                var inner=Vector3.Lerp(edge,spine,.33f)+face*.075f;
                fx.Surface(prior,edge,inner,i%2==0?bevel:steel);
                fx.Surface(prior,inner,spine,steel);
                fx.Stroke(prior,edge,.025f,bevel,.91f);
                prior=edge;
            }
        } else {
            var grip=center-axis*.63f*length;
            var socket=center+axis*.29f*length;
            FacetedTube(fx,grip,socket,side,face,.056f*width,.077f*width,
                Color.Lerp(AshWood,art.main,.35f),bevel*.72f,5,3);
            for(int i=0;i<3;i++) {
                var tie=grip+axis*(.05f+i*.08f);
                FacetedTube(fx,tie,tie+axis*.039f,side,face,.073f*width,.075f*width,steel,art.edge,4);
            }
            if(art.shape==MissileShape.Hammer) {
                var headPivot=socket+axis*.09f*length;
                var a=headPivot-side*.36f*width;
                var b=headPivot+side*.39f*width;
                FacetedTube(fx,a,b,axis,face,.184f*width,.198f*width,steel,bevel,4);
                FacetedTube(fx,b-side*.14f,b+side*.05f,axis,face,.215f*width,.244f*width,
                    Color.Lerp(art.main,steel,.3f),bevel,4);
                fx.Stroke(a+face*.15f,b+face*.15f,.036f,art.edge,.83f);
            } else {
                var upper=socket+axis*.22f*length;
                var lower=socket-axis*.22f*length;
                var tang=socket+side*.26f*width+face*.056f;
                var prior=upper+side*.29f*width;
                for(int i=1;i<=6;i++) {
                    float t=i/6f;
                    var curve=Vector3.Lerp(upper,lower,t)+side*(.29f+.32f*Mathf.Sin(t*Mathf.PI))*width;
                    var bevelPoint=Vector3.Lerp(curve,tang,.21f)+face*.061f;
                    fx.Surface(prior,curve,bevelPoint,bevel);
                    fx.Surface(prior,bevelPoint,tang,steel);
                    fx.Stroke(prior,curve,.025f,bevel,.92f);
                    prior=curve;
                }
                fx.Surface(upper,tang,lower,art.main);
                fx.Stroke(socket+face*.077f,tang,.034f,bevel,.91f);
            }
        }
        fx.Stroke(tail,center,.081f*width,art.main,.33f);
    }

    static void ForgedOrdnance(BattleVfxBatch fx,RangedArt art,Vector3 head,Vector3 tail,Vector3 axis,Vector3 side,Vector3 cross,float roll,float time) {
        float width=art.width,length=art.length;
        var rear=head-axis*.94f*length;
        var nose=head-axis*.29f*length;
        if(art.shape==MissileShape.Boulder) {
            var belly=head-axis*.32f*length;
            Color stone=Color.Lerp(new Color(.29f,.30f,.29f),art.main,.45f);
            FacetedTube(fx,rear,belly,side,cross,.22f*width,.39f*width,stone,art.edge*.73f,5,10);
            FacetedTube(fx,belly,head,side,cross,.39f*width,.20f*width,stone,art.edge*.64f,5,10);
            FacetedTube(fx,head,head+axis*.095f,side,cross,.20f*width,.025f,stone,art.edge*.67f,5,10);
            var fracture=Vector3.Lerp(rear,head,.5f)+side*.34f*width;
            fx.Stroke(fracture-cross*.16f,fracture+axis*.28f,.042f,art.edge,.83f);
        } else {
            float radius=.24f*width;
            Color shell=Color.Lerp(BluedSteel,art.main,.62f);
            FacetedTube(fx,rear,nose,side,cross,radius*.92f,radius,shell,art.edge,6);
            FacetedTube(fx,nose,head,side,cross,radius,.022f,shell,SteelPolish,6);
            var collar=Vector3.Lerp(rear,nose,.62f);
            FacetedTube(fx,collar-axis*.041f,collar+axis*.04f,side,cross,radius*1.12f,radius*1.10f,art.main,art.edge,6);
            fx.Glow(rear,.21f,.18f,art.edge,.76f,2,time);
        }
        for(int i=1;i<=3;i++) {
            var smoke=Vector3.Lerp(rear,tail,i*.23f)+cross*Mathf.Sin(roll+i)*i*.09f;
            fx.Glow(smoke,.26f+i*.06f,.19f+i*.03f,art.main,.38f-i*.073f,14,Mathf.Repeat(time+i*.21f,1));
        }
    }

    static void MachineRocket(BattleVfxBatch fx,RangedArt art,Vector3 tip,Vector3 tail,Vector3 axis,Vector3 side,Vector3 up,float time) {
        var nose=tip-axis*.32f;
        var housing=tip-axis*.92f;
        var nozzle=tip-axis*1.35f;
        var shell=new Color(.27f,.26f,.22f);
        var edge=new Color(.72f,.60f,.39f);
        var trim=new Color(.51f,.20f,.073f);
        FacetedTube(fx,nose,tip,side,up,.18f,.008f,BluedSteel,SteelPolish,10);
        FacetedTube(fx,housing,nose,side,up,.17f,.18f,shell,edge,10,2);
        FacetedTube(fx,nozzle,housing,side,up,.11f,.17f,BluedSteel,edge,8);
        FacetedTube(fx,nozzle-axis*.09f,nozzle+axis*.045f,side,up,.137f,.126f,BluedSteel,edge,8);
        for(int i=0;i<3;i++) {
            var band=housing+axis*(.02f+i*.21f);
            FacetedTube(fx,band,band+axis*.048f,side,up,.183f,.187f,trim,edge,8);
        }
        for(int i=0;i<4;i++) {
            float angle=i*Mathf.PI*.5f+.31f+time*2f;
            var fin=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);
            var blade=Vector3.Cross(axis,fin)*.034f;
            var leading=housing+axis*.27f+fin*.15f;
            var trailing=nozzle+axis*.10f+fin*.34f;
            var root=nozzle+axis*.14f+fin*.11f;
            fx.Surface(leading+blade,trailing,root+blade,shell);
            fx.Surface(leading-blade,root-blade,trailing,BluedSteel);
            fx.Surface(leading+blade,root+blade,leading-blade,edge);
            fx.Surface(leading+blade,leading-blade,trailing,edge);
        }
        fx.Glow(nozzle-axis*.14f,.28f,.22f,Ember,.80f,2,time);
        fx.Glow(nozzle-axis*.081f,.10f,.11f,Ivory,.89f,2,time);
        for(int i=1;i<=3;i++) {
            var puff=Vector3.Lerp(nozzle,tail,i*.20f)+up*Mathf.Sin(time*8+i)*i*.052f;
            fx.Glow(puff,.14f+i*.08f,.16f+i*.046f,new Color(.47f,.37f,.28f),.47f-i*.085f,14,Mathf.Repeat(time+i*.24f,1));
        }
    }

    static void FacetedTube(BattleVfxBatch fx,Vector3 a,Vector3 b,Vector3 u,Vector3 v,
        float radiusA,float radiusB,Color metal,Color bevel,int facets,int tile=0) {
        var direction=u;
        Vector3 lo=a+direction*radiusA,hi=b+direction*radiusB;
        for(int i=1;i<=facets;i++) {
            float t=2*Mathf.PI*i/facets;
            var offset=u*Mathf.Cos(t)+v*Mathf.Sin(t);
            var nextLo=a+offset*radiusA;
            var nextHi=b+offset*radiusB;
            float shine=.15f+.68f*Mathf.Abs(Vector3.Dot((direction+offset)*.50f,fx.Up));
            var face=Color.Lerp(metal,bevel,shine);
            float left=(i-1f)/facets,right=i/(float)facets;
            fx.TexturedSurface(lo,nextLo,nextHi,face,tile,new Vector2(left,0),new Vector2(right,0),new Vector2(right,.92f));
            fx.TexturedSurface(lo,nextHi,hi,face,tile,new Vector2(left,0),new Vector2(right,.92f),new Vector2(left,.92f));
            fx.Surface(b,hi,nextHi,face*.79f);
            lo=nextLo;
            hi=nextHi;
            direction=offset;
        }
    }
}
}
