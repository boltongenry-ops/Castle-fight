using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
internal sealed partial class LegendStage {
    internal void HallPose(float t){
        if(!actor)return;
        actor.SampleLegendPose(t,true);
        var aim=target;
        camera.transform.position=aim+new Vector3(-2.2f+.25f*Sin(.45f*t),1.25f,10.4f);
        camera.transform.LookAt(aim);
        camera.fieldOfView=24;
        rim.color=new Color(1,.54f,.18f);
        rim.intensity=4+.35f*Sin(t*2);
        camera.Render();
    }
    Light spotlight;
    internal void Studio(float seconds,float offset,float actionAge=-1){
        if(!spotlight){
            spotlight=new GameObject("Gallery spotlight").AddComponent<Light>();
            spotlight.transform.SetParent(root.transform,false);
            spotlight.type=LightType.Spot;
            spotlight.cullingMask=1<<Layer;
            spotlight.range=14;spotlight.spotAngle=40;spotlight.innerSpotAngle=21;
            spotlight.color=Color.Lerp(Ivory,Tint,.21f);
            spotlight.intensity=booth==0?4:1.75f;spotlight.shadows=LightShadows.None;
            spotlight.transform.position=O+new Vector3(-1.25f,7,1.35f);
            spotlight.transform.LookAt(O);
            camera.backgroundColor=new Color(.014f,.023f,.031f);
        }
        var orbit=booth==0?.28f*Sin(seconds*.49f+.65f)-offset*.23f:(booth==1?-.14f:.14f)+.04f*Sin(seconds*.49f);
        var axis=new Vector3(Sin(orbit),0,Cos(orbit));
        var side=Vector3.Cross(U,axis);
        var aim=target+side*offset*4.4f-U*.12f;
        camera.transform.position=aim+axis*(10.98f+.14f*Sin(seconds*.8f))+U*1.52f;
        camera.transform.LookAt(aim);
        camera.fieldOfView=booth==0?26.2f:actionAge>=0?30:24.6f;
        if(actor){
            bool gesture=actionAge>=0&&actionAge<2.4f;
            actor.SampleLegendPose(gesture?actionAge:seconds,!gesture);
        }
        rim.intensity=(booth==0?4.4f:2.6f)+Sin(seconds)*.56f;
        if(!fx)return;
        var color=Color.Lerp(Tint,Ivory,.21f);
        fx.Begin(camera);
        // Fan of light behind the figure, bounded in world space above the dais.
        var back=O-axis*1.4f;
        fx.Glow(back+U*2.15f,7.1f,5.3f,Tint,.56f);
        fx.Glow(back+U*4.75f-side*.56f,2.4f,1.2f,Ivory,.94f);
        for(int i=-24;i<=24;i++){
            float s=i/24f,glint=.68f+.16f*Sin(i*13.4f+seconds*.94f)+.16f*Cos(i*2.31f+seconds*.62f);
            var high=back+U*6.2f+side*(s*.63f-.76f);
            var low=back+side*s*2.58f-U*.65f;
            fx.Quad((high+low)*.5f,side*.33f,(high-low)*.79f,color,.134f*glint*(1-s*s),0,0);
        }
        fx.Ground(O,4.35f,Tint,.51f,0);
        fx.Ground(O,2.24f,Ivory,.32f,0);
        for(int i=0;i<96;i++){
            float a=i*PI/48f,b=(i+1)*PI/48f;
            var p=O+U*.008f;
            fx.Stroke(p+Radial(a)*2.1f,p+Radial(b)*2.1f,.024f,color,.94f);
            fx.Stroke(p+Radial(a)*2.28f,p+Radial(b)*2.28f,.013f,Gold,.52f);
            var dir=Radial(a+seconds*.12f);
            fx.Stroke(p+dir*2.15f,p+dir*(i%4==0?2.24f:2.19f),.018f,Ivory,.52f);
        }
        fx.Rising(O,seconds*.18f,Ivory,38,5.6f,4.65f,.73f);
        fx.Rising(back,-seconds*.13f,Tint,28,5.4f,5,.9f);
        if(actionAge>.67f)fx.Spray(O,actionAge-.67f,color,28,4.3f,1.23f);
        DrawMantles(seconds);
        fx.End();
    }
}
}
