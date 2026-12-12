using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
// Isolated showcase. The camera never needs the battlefield position of an enemy.
internal sealed partial class LegendStage {
    const int Layer=29;
    readonly Vector3 O;
    static readonly Vector3 U=Vector3.up;
    static readonly Color[] Tints={
        Gold,new Color(1,.26f,.08f),new Color(.12f,.88f,1),new Color(.62f,1,.25f),
        new Color(1,.09f,.035f),new Color(.39f,.79f,1),new Color(1,.59f,.14f),
        new Color(.21f,1,.55f),new Color(.91f,.19f,1),new Color(.45f,.46f,1),
        new Color(.63f,.65f,1),new Color(1,.85f,.42f),Ivory,new Color(.68f,.41f,1),
        new Color(.1f,1,.68f),new Color(1,.59f,.28f),new Color(.64f,1,.13f),Ember};
    internal static readonly string[] Titles={
        "Рассвет короны","Гром предков","Зов глубин","Пробуждение рощи","Врата разлома",
        "Сердце зимы","Запуск реактора","Шёпот могил","Багровая порча","Слияние стихий",
        "Серебряное затмение","Крылья солнца","Звёздная кузница","Ткач судьбы","Нефритовый поток",
        "Вихрь степей","Ливень братства","Клятва пепла"};
    internal readonly int race;
    internal Color Tint=>Tints[race];
    internal readonly GameObject root;
    internal readonly Camera camera;
    internal readonly RenderTexture frame;
    readonly BattleVfxBatch fx;
    readonly Light rim;
    internal readonly PcModel actor;
    readonly PcModel twin;
    readonly bool building;
    readonly int booth;
    Vector3 target;
    internal LegendStage(int race,GameObject prefab,bool building,Shader shader,int width,GameObject pair=null,int booth=0,bool portrait=false){
        this.booth=booth;O=new Vector3(860+booth*96,0,860);
        this.race=race;this.building=building;
        root=new GameObject("Legend • "+Titles[race]);
        GameObject Child(string name){
            var go=new GameObject(name){layer=Layer};go.transform.SetParent(root.transform,false);return go;
        }
        camera=Child("Dolly").AddComponent<Camera>();
        camera.cullingMask=1<<Layer;camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.009f,.013f,.024f)+Tint*.032f;
        camera.nearClipPlane=.1f;camera.farClipPlane=42;camera.allowHDR=false;
        camera.useOcclusionCulling=false;camera.depth=-20;
        frame=new RenderTexture(width,portrait?width:width*7/16,24){name="Legend stage",antiAliasing=Application.isMobilePlatform?1:2};
        camera.targetTexture=frame;camera.aspect=portrait?1f:16f/7;
        if(portrait){camera.enabled=false;camera.backgroundColor=Color.clear;}
        Light Key(string name,Vector3 position,Color color,float power){
            var light=Child(name).AddComponent<Light>();
            light.type=LightType.Point;light.transform.position=O+position;
            light.color=color;light.range=13;light.intensity=power;light.cullingMask=1<<Layer;
            light.shadows=LightShadows.None;return light;
        }
        var key=Key("Portrait key",new Vector3(-3,6,4),new Color(1,.93f,.84f),1.37f);
        key.type=booth==0?LightType.Directional:LightType.Point;
        if(booth!=0){key.range=18;key.intensity=2.1f;}
        key.transform.LookAt(O+U*2);
        rim=Key("Edge",new Vector3(2,3,-2),Tint,4);
        target=O+U*1.86f;
        PcModel Place(GameObject prefab,float offset){
            PcModel actor=null;
            var pivot=Child("Plinth").transform;
            var instance=Object.Instantiate(prefab,pivot,false);
            instance.transform.localPosition=Vector3.zero;instance.transform.localRotation=Quaternion.identity;
            instance.SetActive(true);
            foreach(var tr in instance.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=Layer;
            foreach(var sound in instance.GetComponentsInChildren<AudioSource>(true))sound.enabled=false;
            actor=instance.GetComponent<PcModel>();
            if(actor){
#if UNITY_EDITOR
                actor.InitializeLegendPreview();
#endif
                actor.Face(Vector2.down,true);actor.SampleLegendPose(0,building);
                var bounds=actor.BodyBounds();
                float size=Max(bounds.size.y,Max(bounds.size.x,bounds.size.z)*.58f);
                float height=actor.raw switch {"pU13"=>2.68f,"n01P"=>3.28f,"nP0D"=>3.16f,"h074"=>3.2f,_=>3.54f};
                float scale=size>.03f?height/size:1;
                pivot.localScale=Vector3.one*scale;
                var foot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                if(booth!=0&&!building){
                    // Weapons and wings can pull the bounds away from the torso.
                    foreach(var joint in actor.GetComponentsInChildren<Transform>(true)){
                        if(joint.name!="pelvis_bind_jnt"&&joint.name!="Hips")continue;
                        var center=joint.position;
                        foot.x=center.x;foot.z=center.z;
                        break;
                    }
                }
                pivot.position=O+Vector3.right*offset-foot*scale;
                target=O+U*Max(1,bounds.extents.y*scale+(actor.raw=="pU13"?.34f:.09f));
            }
            return actor;
        }
        try{
            if(prefab)actor=Place(prefab,pair?-1.26f:0);
            if(pair)twin=Place(pair,1.26f);
        }catch{Dispose();throw;}
        if(shader){fx=Child("Signature").AddComponent<BattleVfxBatch>();fx.Configure(shader);}
    }

    internal void Animate(float t){
        float open=SmoothStep(0,1,t/1.26f),beat=Exp(-Abs(t-.94f)*6),outro=SmoothStep(0,1,(t-2.2f)/2);
        float angle=(race%2==0?1:-1)*Lerp(.94f,-.35f,open*.63f+outro*.37f);
        float distance=11.45f-1.02f*outro+beat*.4f;
        var aim=target+U*((1-open)*.13f+outro*.12f);
        camera.fieldOfView=Lerp(25.5f,27,open)+2*beat;
        camera.transform.position=aim+new Vector3(Sin(angle)*distance,building?3.9f-open:1.55f-2*open,Cos(angle)*distance);
        camera.transform.LookAt(aim);
        rim.intensity=3+beat*6+Sin(t*3);
        if(actor)actor.SampleLegendPose(t,building);
        if(twin)twin.SampleLegendPose(Max(0,t-.11f),false);
        if(!fx)return;
        fx.Begin(camera);
        var x=fx.Right;var y=fx.Up;var back=camera.transform.forward;
        var sky=target+back*3;
        var c=Tint;
        float gate=SmoothStep(0,1,(t-.15f)/.8f);
        fx.Glow(sky,8,6,c,.62f+.34f*beat);
        fx.Glow(sky,6,.45f,Ivory,.64f*beat);
        fx.Ground(O,3.8f,c,.76f,0);
        fx.Rising(O,t*.43f,c,45,5.6f,5.8f,.82f);
        fx.Spray(O+U*.16f,t-.92f,Ivory,32,5,1.18f);
        // Parametric strokes follow the camera only on the backdrop; foreground
        // particles and the model orbit independently in world space.
        Vector3 Orbit(float a)=>x*Cos(a)+y*Sin(a);
        void Arc(Vector3 center,float radius,float start,float sweep,Color color,float width,int count=40){
            Vector3 a=center+Orbit(start)*radius;
            for(int j=1;j<=count;j++){
                var b=center+Orbit(start+sweep*j/count)*radius;
                fx.Stroke(a,b,width,color,.88f);a=b;
            }
        }
        void Trail(Vector3 a,Vector3 b,Color color,float w){
            fx.Stroke(a,b,w*3,color,.24f);fx.Stroke(a,b,w,color,.93f);
        }
        switch(race){
        case 0: // Cathedral light, rays through a gilded crown
            for(int i=-5;i<=5;i++){
                var d=Orbit(PI/2+i*.275f);
                Trail(sky+d*2,sky+d*(2+gate*(i%2==0?3.3f:1.25f)),c,.074f);
                fx.Glow(sky+d*2,.24f,.27f,Ivory,gate);
            }
            Arc(sky,2,-.12f,3.38f,c,.052f);break;
        case 1:
            for(int i=-1;i<=1;i++){
                var end=O+x*i*2.35f+back*1.52f;
                fx.Lightning(end+U*7-x*i*2,end,t,.45f+beat,16,2);
                fx.Spray(end,Repeat(t+i*.09f,.95f),c,16,3,.95f);
            }break;
        case 2: // Twin breaking waves
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<42;i++){
                float a=i*.089f;var p=sky+x*side*(3.25f+Cos(a-.96f)*1.59f)+y*(Sin(a-.96f)*1.93f-.5f);
                float crest=.5f+.5f*Sin(t*4+a*2);
                fx.Glow(p,.44f,.42f,c,.1f*gate,2,a+t);
                var edge=p+Orbit(i+t)*(.07f+.21f*crest);
                fx.Stroke(edge,edge-x*side*(.14f+crest*.17f)+y*(.11f+.27f*Cos(a)),.067f,c,.89f*gate);
                fx.Glow(p-y*Repeat(i*.067f+t*.42f,1),.065f,.32f,Cyan,.41f);
                var spray=p+Orbit(i+t)*(.14f+.26f*Sin(t*4+i));
                fx.Glow(spray,.082f,.08f,Ivory,gate);
            }break;
        case 3:
            for(int i=0;i<62;i++){
                float h=Repeat(t*.32f+i*.619f,1);
                var p=O+Radial(i*2.4f+t)*(.68f+3.45f*h)+U*h*4.6f;
                fx.Quad(p,Orbit(i+t)*.056f,Orbit(i+t+1.57f)*.21f,i%3==0?Gold:c,Sin(h*PI),2,i);
            }break;
        case 4:
            for(int i=0;i<9;i++){
                float a=i*PI*2/9-t*.7f;
                Arc(sky,2.4f,a,.58f,c,.18f,9);
                fx.Lightning(sky+Orbit(a)*2.4f,sky+Orbit(a+t)*.74f,t,.83f,9);
                fx.Column(O+Radial(i*2.4f)*2.3f,gate*(1+.58f*Sin(t*5+i)),.46f,Ember,.94f);
            }break;
        case 5:
            for(int i=-5;i<=5;i++){
                var d=Orbit(PI/2+i*.31f);
                fx.FrostShard(sky+d*.89f,d,back,gate*(i%2==0?2.36f:1.84f),.31f,c,.91f);
            }break;
        case 6:
            for(int i=0;i<22;i++){
                float a=i*PI/11+t*.52f;
                Arc(sky,2.35f,a,.18f,c,.15f,3);
                Trail(sky+Orbit(a)*2.5f,sky+Orbit(a)*2.8f,c,.1f);
                if(i%5==0)fx.Lightning(sky+Orbit(a)*2.3f,sky,t,.8f,10);
            }break;
        case 7:
            for(int i=0;i<7;i++){
                float a=t*1.64f+i*2.4f;
                var p=O+Radial(a)*2.5f+U*(2.15f+Sin(i+t*2)*1.36f);
                fx.Glow(p,.2f,.25f,c,.89f);
                for(int j=1;j<12;j++)fx.Glow(p+(Radial(a-j*.049f)-Radial(a))*2.5f-U*j*.086f,.11f,.175f,c,1-j/12f);
            }break;
        case 8:
            for(int i=0;i<12;i++){
                float a=i*PI/6+t*.43f;
                var p=sky+Orbit(a)*1.78f;
                for(int j=1;j<=17;j++){
                    var q=sky+Orbit(a+j*.06f+.15f*Sin(t*3+j*.26f))*(1.78f+j*.14f);
                    fx.Stroke(p,q,.17f-j*.009f,i%2==0?Purple:c,gate);p=q;
                }
            }break;
        case 9:
            for(int i=0;i<4;i++){
                var color=i==0?Ember:i==1?Cyan:i==2?Green:Gold;
                float a=t*1.48f+i*PI*.5f;
                Arc(sky,2.47f,a-1.23f,1.24f,color,.097f,15);
                fx.Glow(sky+Orbit(a)*2.47f,.46f,.46f,color,1.32f);
            }break;
        case 10:
            Arc(sky,2.55f,-t*.27f,2*PI,c,.049f,80);
            Arc(sky,2.51f,.46f+t*.19f,1.73f,Ivory,.118f);
            fx.Glow(sky+Orbit(.46f+t*.19f)*2.51f,.7f,.73f,Ivory,1);break;
        case 11:
            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<16;i++){
                var feather=sky+x*side*(1.35f+i*.106f)+y*(.47f-i*.099f);
                var dir=(x*side+y*(1.92f-i*.158f+Sin(t*2+i*.085f)*.33f)).normalized;
                fx.FrostShard(feather,dir,back,(3.24f-i*.138f)*gate,.091f,i%3==0?Ivory:c,.8f);
            }break;
        case 12:
            for(int i=0;i<12;i++){
                float a=i*PI/6;
                var p=sky+Orbit(a)*(4.7f-2.45f*Repeat(t*.77f+i*.26f,1));
                Trail(p,p+Orbit(a)*1.4f,i%2==0?Gold:Cyan,.045f);
                fx.Glow(p,.16f,.16f,c,1);
            }
            fx.Crest(sky,x,y,3.54f,Gold,gate);break;
        case 13:
            for(int i=0;i<12;i++){
                float a=i*PI/6+t*.125f;
                Trail(sky,sky+Orbit(a)*6,c,.024f);
                for(int j=1;j<7;j++){
                    float r=j*.81f;
                    var m=sky+Orbit(a+PI/12)*r*.85f;
                    fx.Stroke(sky+Orbit(a)*r,m,.022f,c,.8f);
                    fx.Stroke(m,sky+Orbit(a+PI/6)*r,.022f,c,.8f);
                }
            }break;
        case 14:
            for(int i=0;i<2;i++){
                var color=i==0?c:Gold;
                float a=t*1.43f+PI*i;
                var p=sky+Orbit(a)*2.47f;
                fx.Glow(p,.27f,.27f,Ivory,1);
                for(int j=1;j<=36;j++){
                    var q=sky+Orbit(a-j*.075f)*(2.47f-j*.023f);
                    fx.Stroke(p,q,.24f-j*.006f,color,.93f);p=q;
                }
            }break;
        case 15:
            for(int i=0;i<85;i++){
                float h=Repeat(t*.45f+i*.618f,1);
                var p=O+Radial(t*4+i*2.4f)*(1.77f+2.17f*h)+U*(h*h*3);
                fx.Stroke(p,p+Radial(t*4+i*2.4f+1.57f)*.46f,.065f,c,1-h);
            }break;
        case 16:
            for(int i=0;i<66;i++){
                float a=i*2.4f,h=Repeat(1-t*1.3f+i*.137f,1);
                var p=O+Radial(a)*(2+i%8*.46f);
                Trail(p+U*6*h,p+U*(6*h+.48f),i%4==0?c:Cyan,.024f);
                if(h<.24f)fx.Ground(p,.64f-h*2,c,h*3.5f);
            }break;
        case 17:
            for(int i=-4;i<=4;i++){
                var p=sky+x*i*1.19f-U*2.7f;
                float h=gate*(3.44f+1.26f*Sin(i*2+t*3));
                fx.Column(p,h,.47f,Ember,.95f);
                fx.Spray(p,Repeat(t+i*.24f,1.28f),Gold,15,4,1.28f);
            }break;
        }
        DrawMantles(t);
        fx.End();
    }
    void DrawMantles(float t){
        if(building)return;
        float size=2*(target.y-O.y);
        if(actor)LegendMantle.Draw(actor,actor.raw,fx,O,size,t,showcase:true);
        if(twin)LegendMantle.Draw(twin,twin.raw,fx,O,size,t,showcase:true);
    }
    internal void Dispose(){
        if(camera)camera.targetTexture=null;
        if(root)root.SetActive(false);
        if(frame)frame.Release();
        if(Application.isPlaying){
            if(root)Object.Destroy(root);
            if(frame)Object.Destroy(frame);
        }else{
            if(root)Object.DestroyImmediate(root);
            if(frame)Object.DestroyImmediate(frame);
        }
    }
}
}
