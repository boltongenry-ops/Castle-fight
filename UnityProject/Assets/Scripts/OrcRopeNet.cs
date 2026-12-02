using UnityEngine;

namespace CastleFight {
internal sealed class OrcRopeNet {
    const int Width=7;
    const int Count=Width*Width;
    const float Step=1f/90f;
    const int Sides=16;
    static readonly float[] Latitudes={1.31f,.96f,.59f,.23f,-.15f,-.52f,-.87f,-1.17f};
    const int Bands=8;
    readonly Vector3[] points=new Vector3[Count];
    readonly Vector3[] previous=new Vector3[Count];
    readonly Vector3[] rings=new Vector3[Bands*Sides];
    Vector3 center,face,right;
    float accumulator,flightTime,wrapTime;
    bool initialized;

    internal void Fly(Vector3 anchor,Vector3 direction,Vector3 body,float deploy,float delta) {
        if(!initialized) {
            initialized=true;
            center=anchor;
            face=direction.sqrMagnitude>.001f?direction.normalized:Vector3.forward;
            right=Vector3.Cross(Vector3.up,face);
            for(int i=0;i<Count;i++)points[i]=previous[i]=anchor+Layout(i,body,deploy);
        }
        Vector3 movement=anchor-center;
        center=anchor;
        for(int i=0;i<Count;i++){points[i]+=movement;previous[i]+=movement;}
        accumulator=Mathf.Min(accumulator+delta,4*Step);
        while(accumulator>=Step) {
            accumulator-=Step;
            AdvanceFlight(body,deploy);
        }
    }

    Vector3 Layout(int i,Vector3 body,float deploy) {
        float s=i%Width/(Width-1f)-.5f,t=(i/Width)/(Width-1f)-.5f;
        return (right*((s+t)*body.x*2.35f)+Vector3.up*((t-s)*body.y*2.35f))*deploy;
    }

    void AdvanceFlight(Vector3 body,float deploy) {
        float rest=Mathf.Lerp(body.x,body.y,.5f)*3.35f/(Width-1)*deploy;
        flightTime+=Step;
        for(int i=0;i<Count;i++) {
            Vector3 old=points[i];
            var velocity=Vector3.ClampMagnitude(points[i]-previous[i],.14f);
            points[i]+=velocity*.91f+Vector3.down*(IsCorner(i)?14f:9f)*(Step*Step);
            previous[i]=old;
            var layout=Layout(i,body,deploy);
            float sag=1f-Mathf.Clamp01(layout.magnitude/(body.x+body.y));
            float flutter=Mathf.Sin(flightTime*12f+i*.53f)*.10f;
            var trailing=center+layout-face*((.45f*sag+flutter)*deploy);
            points[i]=Vector3.Lerp(points[i],trailing,IsCorner(i)?.48f:.28f);
        }
        for(int pass=0;pass<4;pass++) {
            for(int i=0;i<Count;i++) {
                if(i%Width<Width-1)Link(i,i+1,rest);
                if(i<Count-Width)Link(i,i+Width,rest);
            }
        }
    }

    void Link(int a,int b,float rest) {
        Vector3 d=points[b]-points[a];
        float length=d.magnitude;
        if(length<=rest)return;
        Vector3 correction=d*((length-rest)/length*.5f);
        points[a]+=correction;
        points[b]-=correction;
    }

    static bool IsCorner(int i)=>i==0||i==Width-1||i==Count-Width||i==Count-1;

    internal void DrawFlight(BattleVfxBatch fx,float opacity) {
        var cameraNormal=Vector3.Cross(fx.Right,fx.Up);
        for(int i=0;i<Count;i++) {
            if(i%Width<Width-1)Rope(fx,points[i],points[i+1],cameraNormal,opacity);
            if(i<Count-Width)Rope(fx,points[i],points[i+Width],cameraNormal,opacity);
            if((i+i/Width)%3==0||IsCorner(i))
                Knot(fx,points[i]+face*.026f,IsCorner(i)?.105f:.056f,opacity);
        }
    }

    internal void DrawWrap(BattleVfxBatch fx,Transform actor,OrcNetFit fit,float floor,float opacity,float delta) {
        wrapTime+=delta;
        float settle=initialized?Mathf.SmoothStep(0,1,wrapTime/.19f):1;
        if(initialized&&settle<1)DrawFlight(fx,opacity*(1-settle));
        opacity*=settle;

        // A weighted net falls over the top, then its slack slides down the sides.
        // Each strand is laid on the rounded envelope of the animated model.
        var rotation=actor.rotation;
        var origin=actor.position;
        var normal=Vector3.Cross(fx.Right,fx.Up);
        for(int row=0;row<Bands;row++)for(int col=0;col<Sides;col++)
            rings[row*Sides+col]=Surface(Latitudes[row],Angle(row,col),row);

        for(int row=0;row<Bands-1;row++)for(int col=0;col<Sides;col++) {
            var a=rings[row*Sides+col];
            int neighbor=(col+(row%2==0?Sides-1:1))%Sides;
            LinkAround(col);
            LinkAround(neighbor);
            void LinkAround(int next) {
                float angle=Angle(row,col);
                float mid=angle+Mathf.DeltaAngle(angle*Mathf.Rad2Deg,Angle(row+1,next)*Mathf.Rad2Deg)*Mathf.Deg2Rad*.5f;
                var bend=Surface((Latitudes[row]+Latitudes[row+1])*.5f,mid,row+.5f);
                Rope(fx,a,bend,normal,opacity);
                Rope(fx,bend,rings[(row+1)*Sides+next],normal,opacity);
            }
        }

        int last=(Bands-1)*Sides;
        var top=Surface(Mathf.PI*.5f,0,0);
        for(int col=0;col<Sides;col+=2) {
            Rope(fx,rings[col],top,normal,opacity*.8f);
            var tie=rings[last+col];
            var weight=tie+rotation*new Vector3(Mathf.Cos(Angle(Bands-1,col))*.12f,-.20f,Mathf.Sin(Angle(Bands-1,col))*.12f);
            weight.y=Mathf.Max(floor,weight.y);
            Rope(fx,tie,weight,normal,opacity);
            Knot(fx,weight,.103f,opacity);
        }
        Knot(fx,top,.09f,opacity);

        Vector3 Surface(float latitude,float angle,float row) {
            float horizontal=Mathf.Cos(latitude);
            var direction=new Vector3(Mathf.Cos(angle)*horizontal,Mathf.Sin(latitude),Mathf.Sin(angle)*horizontal);
            float sag=.05f*(1+Mathf.Sin(angle*3f+row*.58f+wrapTime*4f*Mathf.Exp(-wrapTime*3.1f)));
            float radius=fit.Distance(direction)+sag+(1-settle)*.26f;
            Vector3 point=origin+rotation*(fit.Center+direction*radius);
            point.y=Mathf.Max(floor,point.y);
            return point;
        }
    }

    static float Angle(int row,int col)=>(col+(row%2)*.5f)*(2*Mathf.PI/Sides);

    static void Knot(BattleVfxBatch fx,Vector3 point,float size,float opacity) =>
        fx.Glow(point,size,size*1.12f,new Color(.87f,.66f,.38f),opacity,6);

    static void Rope(BattleVfxBatch fx,Vector3 a,Vector3 b,Vector3 cameraNormal,float opacity) {
        Vector3 d=b-a,middle=(a+b)*.5f,side=Vector3.Cross(d,cameraNormal).normalized;
        fx.Quad(middle,d*.53f,side*.061f,new Color(.25f,.17f,.08f),opacity,5,0);
        fx.Quad(middle+side*.020f,d*.53f,side*.025f,new Color(.88f,.72f,.45f),opacity*.92f,5,0);
    }
}

// Each tangent plane is fitted to vertices of the animated model. Intersecting them
// yields a close envelope with independent room for the wings, crest, and tail.
internal sealed class OrcNetFit {
    static readonly Vector3[] normals=CreateNormals();
    readonly float[] planes=new float[normals.Length];
    Vector3 sum;
    int count;
    float floor;
    internal Bounds Bounds {get;private set;}
    internal Vector3 Center {get;private set;}
    internal bool Sampled {get;private set;}

    internal void Begin(float floor) {
        this.floor=floor;
        sum=Vector3.zero;
        count=0;
        for(int i=0;i<planes.Length;i++)planes[i]=float.NegativeInfinity;
    }

    internal void Include(Vector3 point) {
        point.y=Mathf.Max(floor,point.y);
        var bounds=Bounds;
        if(count==0)bounds=new Bounds(point,Vector3.zero);
        else bounds.Encapsulate(point);
        Bounds=bounds;
        count++;
        sum+=point;
        for(int i=0;i<planes.Length;i++)
            planes[i]=Mathf.Max(planes[i],Vector3.Dot(normals[i],point));
    }

    internal void Follow(OrcNetFit sample) {
        if(sample.count==0)return;
        Center=sample.sum/sample.count;
        Bounds=sample.Bounds;
        for(int i=0;i<planes.Length;i++) {
            float next=sample.planes[i]+.16f;
            planes[i]=Sampled?Mathf.Max(next,Mathf.Lerp(planes[i],next,.32f)):next;
        }
        Sampled=true;
    }

    internal void SetFallback(Vector3 center,Vector3 radii) {
        Center=center;
        Bounds=new Bounds(center,radii*2);
        for(int i=0;i<planes.Length;i++)
            planes[i]=Vector3.Dot(normals[i],center)+Vector3.Scale(normals[i],radii).magnitude+.16f;
    }

    internal float Distance(Vector3 direction) {
        float distance=float.PositiveInfinity;
        for(int i=0;i<planes.Length;i++) {
            float facing=Vector3.Dot(normals[i],direction);
            if(facing>.0001f)distance=Mathf.Min(distance,(planes[i]-Vector3.Dot(normals[i],Center))/facing);
        }
        return distance;
    }

    static Vector3[] CreateNormals() {
        const int slices=12;
        var result=new Vector3[slices*3+2];
        result[0]=Vector3.up;
        result[1]=Vector3.down;
        for(int ring=0;ring<3;ring++) {
            float latitude=(1-ring)*.73f;
            for(int i=0;i<slices;i++) {
                float yaw=(i+ring*.5f)*(2*Mathf.PI/slices);
                result[2+ring*slices+i]=new Vector3(Mathf.Cos(yaw)*Mathf.Cos(latitude),
                    Mathf.Sin(latitude),Mathf.Sin(yaw)*Mathf.Cos(latitude));
            }
        }
        return result;
    }
}
}
