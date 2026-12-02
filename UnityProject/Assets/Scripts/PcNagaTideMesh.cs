using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // Cross-section from the receding wake, up over the crest, then down into the breaking front.
    static readonly Vector2[] TideProfile={
        new Vector2(-9.0f,.04f),new Vector2(-7.3f,.10f),new Vector2(-5.4f,.22f),
        new Vector2(-3.7f,.36f),new Vector2(-2.2f,.65f),new Vector2(-1.32f,1.18f),
        new Vector2(-.76f,1.97f),new Vector2(-.33f,2.77f),new Vector2(.17f,3.10f),
        new Vector2(.75f,2.98f),new Vector2(1.02f,2.66f),new Vector2(.92f,2.26f),
        new Vector2(.64f,1.84f),new Vector2(.93f,1.18f),new Vector2(1.57f,.44f),new Vector2(2.34f,.045f)
    };

    void DrawTideFront(BattleVfxBatch fx,Vector3 center,Vector2 heading,float time,float rise) {
        if(!fx.HasTideGeometry)return;
        var direction=new Vector3(heading.x,0,-heading.y).normalized;
        if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
        var cross=Vector3.Cross(Vector3.up,direction);
        float width=HumanMatch.F(match.Abilities["A00P"],"start_width",200f/30);
        width=Mathf.Clamp(width,3.5f,10f);
        int columns=Application.isMobilePlatform?15:27;
        int rows=TideProfile.Length;
        int firstVertex=-1;

        for(int i=0;i<columns;i++) {
            float u=i/(float)(columns-1);
            float side=2*u-1;
            float taper=Mathf.SmoothStep(0,1,Mathf.Clamp01((1-Mathf.Abs(side))*3.6f));
            float breakPhase=time*5.7f+side*7.9f;
            float height=(.95f+.086f*Mathf.Sin(breakPhase)+.046f*Mathf.Sin(breakPhase*2.3f+.9f))*taper*rise;
            var bank=center+cross*(side*width);
            float nearGround=World(new Vector2(bank.x,-bank.z)).y;
            var back=bank-direction*9;
            float farGround=World(new Vector2(back.x,-back.z)).y;
            for(int j=0;j<rows;j++) {
                var sample=TideProfile[j];
                float curled=Mathf.Clamp01(sample.y/2.5f);
                float bend=side*side*-1.30f+Mathf.Sin(breakPhase*.92f)*.24f*curled;
                var point=bank+direction*(sample.x+bend);
                float terrainY=Mathf.Lerp(nearGround,farGround,Mathf.Clamp01(-sample.x/9));
                float swell=Mathf.Sin(time*9.5f-sample.x*1.72f+side*7.5f)*.16f*curled*height;
                point.y=terrainY+.045f+sample.y*height+swell;
                int vertex=fx.AddSurfaceVertex(point,new Vector2(u,j/(float)(rows-1)),new Color(1,1,1,rise),84,time);
                if(firstVertex<0)firstVertex=vertex;
            }
        }
        // A thin bed of swash catches the toes of the wave and trails across the ground.
        int wakeStart=-1;
        for(int i=0;i<columns;i++) {
            float u=i/(float)(columns-1);
            float side=u*2-1;
            var edge=center+cross*(side*width*1.12f);
            float fan=side*side*1.32f;
            for(int j=0;j<4;j++) {
                float v=j/3f;
                var p=edge+direction*(Mathf.Lerp(-13.8f,3.02f,v)-fan*v);
                p.y=World(new Vector2(p.x,-p.z)).y+.084f;
                int vertex=fx.AddSurfaceVertex(p,new Vector2(u,v),new Color(1,1,1,rise),85,time);
                if(wakeStart<0)wakeStart=vertex;
            }
        }
        for(int i=0;i<columns-1;i++) {
            int row=wakeStart+i*4;
            for(int j=0;j<3;j++)fx.AddSurfaceCell(row+j,row+j+4,row+j+5,row+j+1);
        }
        for(int i=0;i<columns-1;i++) {
            int row=firstVertex+i*rows;
            for(int j=0;j<rows-1;j++)
                fx.AddSurfaceCell(row+j,row+j+1,row+j+rows+1,row+j+rows);
        }

        int flecks=Application.isMobilePlatform?9:17;
        for(int i=0;i<flecks;i++) {
            float flow=Mathf.Repeat(time*(2.28f+i%4*.11f)+i*.38197f,1f);
            float lane=(((i*19)%flecks)+.5f)/flecks*2-1;
            float fromLip=1.36f+flow*2.05f;
            float sprayHeight=(2.65f+.94f*Mathf.Sin(Mathf.PI*flow)-1.96f*flow*flow)*(1-lane*lane*.49f)*rise;
            var spray=center+cross*(lane*width*.88f+flow*.44f*Mathf.Sin(i*6.3f))
                +direction*fromLip+Vector3.up*sprayHeight;
            fx.Glow(spray,.091f+(i%3)*.041f,.12f+flow*.26f,new Color(.72f,.91f,1f),
                Mathf.Sin(flow*Mathf.PI)*rise*.73f,13,flow);
        }
    }
}
}
