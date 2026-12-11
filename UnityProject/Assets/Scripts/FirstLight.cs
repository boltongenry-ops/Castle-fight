#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using GLTFast;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;
using Object=UnityEngine.Object;

namespace CastleFight {
// Offline, sample-accurate director. Nothing is loaded from the old movie or gallery captures.
public sealed class FirstLight {
    const string Dir="Assets/Editor/FirstLight/";
    static readonly Vector3 U=Vector3.up,X=Vector3.right,Z=Vector3.forward;
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Color C(float x,float y,float z)=>new Color(x,y,z);
    static float Ramp(float a,float b,float t)=>Clamp01((t-a)/(b-a));
    static float Ease(float a,float b,float t)=>SmoothStep(0,1,Ramp(a,b,t));
    static float Hit(float t,float beat,float rate=10)=>Exp(-Abs(t-beat)*rate);
    static Vector3 Axis(float a)=>V(Cos(a),0,Sin(a));
    static readonly Color Fire=C(1,.27f,.043f);
    Camera cam;
    GameObject root;
    Material stock;
    Shader scenic;
    BattleVfxBatch fx;
    Light key,rim,flare;
    Transform sky,logo;
    RenderTexture film,raw;
    Texture2D buffer;
    readonly Vector4[] shadows=new Vector4[64];
    int shadowCount;
    readonly List<Actor> soldiers=new List<Actor>();
    readonly List<Vector3> flames=new List<Vector3>();
    Actor king,dragon,demon;
    Transform jaw;
    float t;
    class Actor{
        public Transform holder;
        public PcModel body;
        // Multiple samples are rendered during a single editor update. GPU skinning
        // otherwise reuses the first pose for every Camera.Render in this update.
        public readonly List<(SkinnedMeshRenderer skin,Mesh mesh,MeshRenderer view)> surfaces=new List<(SkinnedMeshRenderer,Mesh,MeshRenderer)>();
        public void Prepare(){
            foreach(var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>()){
                if(!skin.enabled||!skin.sharedMesh)continue;
                var node=new GameObject("Sample");
                node.transform.SetParent(skin.transform,false);
                var mesh=new Mesh{name="Pose"};mesh.MarkDynamic();
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var view=node.AddComponent<MeshRenderer>();view.sharedMaterials=skin.sharedMaterials;
                var props=new MaterialPropertyBlock();
                skin.GetPropertyBlock(props);view.SetPropertyBlock(props);
                skin.forceRenderingOff=true;
                surfaces.Add((skin,mesh,view));
            }
        }
        public AnimationClip idle,march,hit,cast,death;
        public int side,index;
        public void Pose(AnimationClip clip,float u){
            if(!clip)return;
            clip.SampleAnimation(body.animatedRoot,clip.length*Clamp01(u));
            foreach(var part in surfaces){
                part.skin.BakeMesh(part.mesh,false);
                part.mesh.RecalculateBounds();
            }
        }
    }
    GameObject Node(string name,Transform parent=null){
        var go=new GameObject(name);go.transform.SetParent(parent?parent:root.transform,false);return go;
    }
    Material Mat(int mode,Color tone){
        var m=new Material(scenic);m.SetFloat("_Mode",mode);m.SetColor("_Tone",tone);return m;
    }
    Transform Shape(string name,Mesh mesh,Material mat,Vector3 pos){
        var o=Node(name);
        o.AddComponent<MeshFilter>().sharedMesh=mesh;
        o.AddComponent<MeshRenderer>().sharedMaterial=mat;
        o.transform.position=pos;return o.transform;
    }
    Transform Solid(PrimitiveType type,Vector3 p,Vector3 dimensions,Material m){
        var go=GameObject.CreatePrimitive(type);go.transform.SetParent(root.transform,false);
        go.transform.position=p;go.transform.localScale=dimensions;
        go.GetComponent<Renderer>().sharedMaterial=m;return go.transform;
    }
    Mesh Grid(int w,int h,Func<float,float,Vector3> at){
        var mesh=new Mesh();int stride=w+1;
        var pts=new Vector3[stride*(h+1)];var tex=new Vector2[pts.Length];var ix=new List<int>();
        for(int j=0;j<=h;j++)for(int i=0;i<=w;i++){
            int u=i+j*stride;tex[u]=new Vector2((float)i/w,(float)j/h);
            pts[u]=at(tex[u].x,tex[u].y);
            if(i<w&&j<h)ix.AddRange(new[]{u,u+stride,u+1,u+1,u+stride,u+stride+1});
        }
        mesh.vertices=pts;mesh.uv=tex;mesh.SetTriangles(ix,0);mesh.RecalculateNormals();return mesh;
    }
    Actor Load(string id,float height,int side,int index=0){
        string asset="Assets/GeneratedReforged/"+id+"-t"+(side<0?"1":"0")+".prefab";
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(asset);
        if(!prefab)throw new FileNotFoundException(asset);
        var parent=Node(id).transform;var p=Object.Instantiate(prefab,parent,false);
        p.transform.localPosition=Vector3.zero;p.SetActive(true);
        var b=p.GetComponent<PcModel>();b.InitializeLegendPreview();b.Face(Vector2.down,true);b.SampleLegendPose(0,false);
        foreach(var skin in p.GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=true;
        var a=b.animatedRoot.GetComponent<Animation>();a.cullingType=AnimationCullingType.AlwaysAnimate;
        var bb=b.BodyBounds();float scale=height/Max(.1f,bb.size.y);
        p.transform.localPosition-=V(bb.center.x,bb.min.y,bb.center.z);
        parent.localScale=Vector3.one*scale;parent.rotation=Quaternion.LookRotation(X*side);
        if(index==0)Debug.Log("FIRST_MODEL "+id+" "+bb+" "+string.Join(",",b.clips.Select(c=>c.name)));
        AnimationClip Clip(string prefix)=>b.clips.FirstOrDefault(c=>c.name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&!c.name.Contains("Alternate")&&!c.name.Contains("Stand Hit"));
        var idle=b.StandClip();a.Stop();a.enabled=false;
        var actor=new Actor{holder=parent,body=b,idle=idle,march=Clip("Walk")??idle,hit=Clip("Attack")??idle,
            cast=Clip("Spell")??Clip("Attack")??idle,death=Clip("Death")??idle,side=side,index=index};
        actor.Prepare();return actor;
    }
    async System.Threading.Tasks.Task Build(int width){
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        root=new GameObject("FIRST LIGHT");
        scenic=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Valley.shader");
        stock=new Material(AssetDatabase.LoadAssetAtPath<Shader>(Dir+"FilmStock.shader"));
        if(!scenic||ShaderUtil.ShaderHasError(scenic)||ShaderUtil.ShaderHasError(stock.shader))throw new Exception("Invalid film shader");
        NativeAppearance.AddOptionalProfiles(File.ReadAllText("Assets/SourceAssets/Reforged/native-appearance-hd.json"));
        cam=Node("Camera").AddComponent<Camera>();cam.enabled=false;
        cam.nearClipPlane=.075f;cam.farClipPlane=350;cam.allowHDR=false;cam.useOcclusionCulling=false;
        cam.aspect=16f/7;
        raw=new RenderTexture(width,width*7/16,24){antiAliasing=2};film=new RenderTexture(raw.width,raw.height,0);
        buffer=new Texture2D(raw.width,raw.height,TextureFormat.RGB24,false);
        cam.targetTexture=raw;
        sky=Solid(PrimitiveType.Sphere,Vector3.zero,Vector3.one*530,Mat(0,Color.white));
        Shape("Pass",Grid(1,1,(x,z)=>V((x-.5f)*220,0,(z-.5f)*220)),Mat(1,Color.white),Vector3.zero);
        var stone=Mat(2,Color.white);
        for(int j=0;j<3;j++){
            int k=j;
            Shape("Ridge",Grid(384,54,(a,b)=>{
                var dir=Axis(a*2*PI);
                float r=18+37*k+42*b+Abs(dir.x)*20;
                float px=dir.x*r,pz=dir.z*r;
                float noise=PerlinNoise(px*.059f+9,pz*.059f+11)+.28f*PerlinNoise(px*.24f,pz*.24f)+.10f*PerlinNoise(px*.8f,pz*.8f);
                float h=Pow(Max(.05f,noise),2)*(14+13*k)*Sin(PI*b)*(.38f+Abs(dir.z)*.58f)*.82f-1;
                return V(px,h,pz);
            }),stone,Vector3.zero);
        }
        var model=new GltfImport(deferAgent:new UninterruptedDeferAgent());
        if(!await model.LoadGltfBinary(Resources.Load<TextAsset>("AllianceCitadels/Citadel").bytes,
            importSettings:new ImportSettings{AnimationMethod=AnimationMethod.None}))throw new Exception("Citadel");
        var mesh=model.GetMeshes()[0];
        foreach(int s in new[]{1,-1}){
            var mat=Mat(3,Color.white);
            var tex=new Texture2D(2,2,TextureFormat.RGB24,true);tex.LoadImage(Resources.Load<TextAsset>("AllianceCitadels/"+(s==1?"human":"chaos")).bytes);
            mat.mainTexture=tex;
            var tower=Shape("Citadel",mesh,mat,Vector3.zero);
            var b=mesh.bounds;float size=26/Max(b.size.x,b.size.z);
            tower.localScale=Vector3.one*size;tower.rotation=Quaternion.LookRotation(X*s);
            tower.position=V(-39*s,-.35f,0)-tower.rotation*(V(b.center.x,b.min.y,b.center.z)*size);
            Debug.Log("FIRST_TOWER "+tower.GetComponent<Renderer>().bounds);
        }
        var bronze=Mat(5,C(.44f,.24f,.09f));var iron=Mat(5,C(.14f,.155f,.18f));
        var cloth=Grid(10,32,(x,y)=>V(1.6f*(x-.5f),-y*(4.4f-.8f*Abs(2*x-1)),0));
        var blue=Mat(4,C(.032f,.18f,.54f));var red=Mat(4,C(.6f,.06f,.025f));
        for(int x=-26;x<=26;x+=4)foreach(int s in new[]{1,-1}){
            var p=V(x,0,s*9.85f);
            Solid(PrimitiveType.Cylinder,p+U*.54f,V(.77f,.54f,.77f),iron);
            Solid(PrimitiveType.Cylinder,p+U*1.41f,V(.29f,.5f,.29f),bronze);
            Solid(PrimitiveType.Cylinder,p+U*1.91f,V(.63f,.099f,.63f),iron);
            flames.Add(p+U*2.08f);
            if(x%8==2||x%8==-2){
                p+=Z*s*1.5f;
                Solid(PrimitiveType.Cylinder,p+U*3.76f,V(.114f,3.8f,.114f),bronze);
                Solid(PrimitiveType.Sphere,p+U*7.68f,Vector3.one*.27f,bronze);
                var flag=Shape("Silk",cloth,x<0?blue:red,p+U*7.18f);
                flag.rotation=Quaternion.Euler(0,x<0?58:-58,0);
                Solid(PrimitiveType.Cylinder,p+U*7.18f,V(.09f,1,.09f),bronze).rotation=flag.rotation*Quaternion.Euler(0,0,90);
            }
        }
        key=Node("Sun").AddComponent<Light>();key.type=LightType.Directional;key.transform.forward=V(.67f,-.58f,-.72f);key.color=C(1,.79f,.58f);
        rim=Node("Edge").AddComponent<Light>();rim.type=LightType.Directional;rim.transform.forward=V(-.38f,-.26f,.63f);rim.color=C(.53f,.74f,1);
        flare=Node("Strike").AddComponent<Light>();flare.type=LightType.Point;flare.range=17;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=C(.4f,.42f,.52f);
        king=Load("h074",3.42f,1);demon=Load("n00Z",4.48f,-1);dragon=Load("n001",8.06f,-1);
        jaw=dragon.body.GetComponentsInChildren<Transform>().FirstOrDefault(b=>b.name=="jaw_bind_jnt");
        for(int j=0;j<21;j++)foreach(int side in new[]{1,-1})
            soldiers.Add(Load(side>0?"hfoo":"n009",side>0?3.09f:3.26f,side,j));
        fx=Node("Magic").AddComponent<BattleVfxBatch>();fx.Configure(Resources.Load<Shader>("AuthoredBattleVfx/HumanImpactLight"));
        logo=Node("Title").transform;logo.SetParent(cam.transform,false);
        using(var reader=new BinaryReader(File.OpenRead(Dir+"Type.bytes"))){
            int count=reader.ReadInt32(),index=reader.ReadInt32();
            var pts=new Vector3[count];var idx=new int[index];
            for(int i=0;i<count;i++)pts[i]=V(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int i=0;i<index;i++)idx[i]=reader.ReadInt32();
            var type=new Mesh{vertices=pts,triangles=idx};type.RecalculateNormals();
            var letters=Shape("Inscription",type,Mat(6,Gold),Vector3.zero);
            letters.SetParent(logo,false);
        }
        logo.gameObject.SetActive(false);
    }
    void Shadow(Vector3 p,float radius,float strength=.72f){
        shadows[shadowCount++]=new Vector4(p.x,p.z,1/radius,strength);
    }
    void Armies(){
        float drive=Ramp(8.15f,19.18f,t);
        float end=Ease(26.68f,28.17f,t);
        shadowCount=0;

        foreach(var a in soldiers){
            int i=a.index;int row=i/7;
            float lane=(i%7-3)*2.02f;
            if(lane!=0)lane+=Sign(lane)*Ease(10,18,t)*(3.86f-Abs(lane)*.27f);
            float run=Ramp(8.15f+i*.014f,19.18f+row*.16f,t);
            float lunge=Sin(5*t+i*.83f);
            float x=Lerp(20+2.64f*row+.22f*Sin(i),.89f+row*2.35f+.19f*lunge+(i%7==3?3.2f:0),run);
            float fall=a.side<0?Ease(26.68f+row*.115f,27.7f+row*.115f,t):0;
            a.holder.position=V(-x*a.side+fall*4,2*Sin(PI*fall),lane+.17f*Sin(i*13));
            if(fall>0)a.Pose(a.death,fall);
            else if(run==0)a.Pose(a.idle,Repeat(t*.47f+i*.17f,1));
            else if(run<1)a.Pose(a.march,Repeat(t*1.17f+i*.164f,1));
            else a.Pose(a.hit,Repeat((t-19.18f)*.83f+i*.26f+(a.side==1?0:.5f),1));
            Shadow(a.holder.position,1.1f);
        }
        king.holder.position=V(-Lerp(16,1.31f,drive),0,0);
        demon.holder.position=V(Lerp(16,1.46f,drive)+end*6,2.4f*Sin(end*PI),.03f);
        foreach(var a in new[]{king,demon}){
            Shadow(a.holder.position,1.72f);
            if(end>0&&a==demon)a.Pose(a.death,end);
            else if(t<6.73f)a.Pose(a.idle,Repeat(t*.37f,1));
            else if(t<8.15f)a.Pose(a.cast,Ramp(6.73f,8.15f,t));
            else if(t<19.18f)a.Pose(a.march,Repeat((t-8.15f)*.97f,1));
            else if(t<24.8f)a.Pose(a.hit,Repeat((t-19.18f)/1.873f+(a==demon?.85f:.38f),1));
            else if(t<28.56f)a.Pose(a.cast,Ramp(24.8f,28.56f,t));
            else a.Pose(a.idle,Repeat(t*.41f,1));
        }
        dragon.holder.position=DragonAt(t);
        dragon.holder.rotation=Quaternion.LookRotation(V(-1,.11f*Sin(t*.9f),-.14f),U)*Quaternion.AngleAxis(12*Sin(t*1.1f),Z);
        dragon.Pose(t>13.56f&&t<16.37f?dragon.hit:dragon.march,t>13.56f&&t<16.37f?Ramp(13.56f,16.37f,t):Repeat(t*.79f,1));
        Shadow(dragon.holder.position,6,.46f);
        Shader.SetGlobalVectorArray("_Spots",shadows);Shader.SetGlobalInt("_CastCount",shadowCount);
    }
    Vector3 DragonAt(float time)=>V(9-(time-13.56f)*4.7f,7.74f+1.45f*Cos(time*.79f)+Max(0,time-16)*1.13f,3-(time-13.56f)*1.47f);
    void CameraPath(){
        var k=king.holder.position;var d=dragon.holder.position;var e=demon.holder.position;
        float shock=Hit(t,15.418f)+Hit(t,19.18f)+Hit(t,21.06f)+Hit(t,22.918f)+Hit(t,26.68f,4);
        void Shot(float from,float to,Vector3 start,Vector3 stop,Vector3 focus,Vector3 last,float fov,float fov2,float angle=0){
            float u=Ramp(from,to,t);
            cam.transform.position=Vector3.Lerp(start,stop,u)+shock*V(.076f*Sin(t*113),.11f*Cos(146*t),.19f*Sin(81*t));
            cam.transform.LookAt(Vector3.Lerp(focus,last,u));
            cam.transform.Rotate(0,0,angle*(1-u*1.45f)+shock*1.19f*Sin(120*t));
            cam.fieldOfView=Lerp(fov,fov2,u)+shock*3;
        }
        if(t<4.226f)Shot(0,4.226f,V(2,1.12f,-6.8f),V(-5,14,-25),V(-36,5,0),V(-31,9.3f,0),48,38,-4);
        else if(t<6.734f)Shot(4.226f,6.734f,k+V(6,1,-4),k+V(3.65f,2.57f,-.6f),k+U*1.96f,k+U*2.68f,32,28,2);
        else if(t<8.15f)Shot(6.734f,8.15f,e+V(-7.3f,1,2),e+V(-5.4f,1.8f,3.8f),e+U*2.3f,e+U*2.4f,32,31,-5);
        else if(t<9.892f)Shot(8.15f,9.892f,k+V(7,.57f,-7.12f),k+V(1,.86f,-8.7f),k+V(-4,1.45f,1),k+V(-3,1.55f,1),33,32,3);
        else if(t<12.655f)Shot(9.892f,12.655f,d+V(-14,-4,-8),d+V(-4,2.8f,-13),d+U*3.49f,d+U*3.58f,36,35,-11);
        else if(t<13.56f)Shot(12.655f,13.56f,V(2,1.4f,-4),V(1,1,-4),k+U*2,k+U*2,29,25,5);
        else if(t<15.418f)Shot(13.56f,15.418f,d+V(-13,-2,1),d+V(-11,-.5f,-5),d+U*3.28f,d+U*3.34f,40,39,4);
        else if(t<17.299f)Shot(15.418f,17.299f,V(-16,4.42f,-8.2f),V(-13,3.3f,-8.57f),V(0,7.7f,0),V(-3,6.52f,0),56,65,7);
        else if(t<19.18f)Shot(17.299f,19.18f,V(1,20,-7),V(0,8,-11),V(0,0,0),V(0,1.4f,0),46,37,8);
        else if(t<21.06f)Shot(19.18f,21.06f,V(-.4f,1.13f,-4.17f),V(.44f,2.57f,-4.05f),U*1.76f,U*1.91f,49,47,-5);
        else if(t<22.918f)Shot(21.06f,22.918f,V(-1.55f,4,4.11f),V(.65f,1.3f,4.17f),U*1.7f,U*1.8f,47,45,5);
        else if(t<24.799f)Shot(22.918f,24.799f,V(-.45f,2.21f,3.82f),V(-.3f,1.5f,4.12f),e+U*2.4f,e+U*2.28f,42,38,4);
        else if(t<26.68f)Shot(24.799f,26.68f,V(.4f,2.65f,3.82f),V(.42f,1.58f,4.25f),k+U*2.32f,k+U*2.2f,34,40,-4);
        else if(t<28.561f)Shot(26.68f,28.561f,V(0,6.6f,-7),V(1,19,-20),U*1.83f,U*1.2f,38,41,-5);
        else Shot(28.561f,33.42f,V(-8.1f,11.3f,-18),V(-1.3f,13,-24),V(-37,8,0),V(-37,9.4f,0),37,35);
        sky.position=cam.transform.position;
        logo.gameObject.SetActive(t>=28.561f);
        if(logo.gameObject.activeSelf){
            logo.localPosition=V(0,-.08f,7);
            logo.localRotation=Quaternion.Euler(0,17*Exp(-(t-28.561f)*3),0);
            logo.localScale=Vector3.one*(.93f+.13f*Hit(t,28.561f,5)+.003f*(t-28.561f));
        }
    }
    void Burst(Vector3 at,float age,float strength,Color tint){
        if(age<0||age>1.5f)return;
        float a=Exp(-age*3.1f);
        fx.Glow(at,strength*(.78f+age),strength*(.66f+age),tint,a*1.46f);
        fx.Glow(at,strength*1.8f,.17f,Ivory,a);
        for(int i=0;i<80;i++){
            Vector3 vel=(Axis(i*2.4f)*(.33f+Repeat(i*.453f,1))+U*(Repeat(i*.731f,1)*1.7f-.35f))*strength*1.7f;
            var point=at+vel*age-U*(5*age*age);
            fx.Stroke(point,point-(vel-U*age*10)*.055f,.029f+strength*.005f,tint,Min(1,a*3));
        }
    }
    void Atmosphere(){
        fx.Begin(cam);
        var k=king.holder.position;var d=dragon.holder.position;
        float storm=Ease(6.4f,8.14f,t)-Ease(26.6f,28,t);
        Shader.SetGlobalFloat("_FilmTime",t);Shader.SetGlobalFloat("_Storm",storm);
        key.intensity=1.17f-.16f*storm;rim.intensity=1.12f;
        float blast=Hit(t,17.3f,5)+Hit(t,26.68f,4)+Hit(t,21.06f);
        flare.transform.position=V(t<18?-5:0,2.8f,-.8f);flare.color=t<18?Fire:Gold;flare.intensity=blast*8;
        Shader.SetGlobalVector("_Flash",new Vector4(flare.transform.position.x,2,-.8f,blast*2));
        foreach(var p in flames){
            float m=.54f+.12f*Sin(t*14+p.x)+.05f*Cos(t*33+p.z);
            fx.Glow(p+U*.35f,1.32f,1.57f,Fire,.71f);
            fx.Glow(p+U*.22f,.3f,m,Ivory,.95f);
            for(int j=0;j<7;j++){
                float h=Repeat(t*1.62f+j*.14f+p.z,1);
                var a=p+U*h*.93f+V(.117f*Sin(19*h+j),0,.09f*Cos(j*5+h*8));
                fx.Glow(a,.21f*(1-h),.41f*(1-h),j%2==0?Fire:Gold,.9f);
            }
        }
        for(int i=0;i<525;i++){
            float y=Repeat(.05f*t+i*.7543f,1);
            Vector3 p=V(Repeat(i*17.065f+t*1.6f,62)-31,y*y*16,Repeat(i*19.57f,26)-13);
            fx.Glow(p,.016f+i%4*.009f,.023f+i%4*.009f,i%3==0?Gold:Fire,Sin(PI*y)*1.12f);
        }
        if(t>=6.73f&&t<8.15f){
            for(int j=0;j<5;j++)fx.Lightning(demon.holder.position+V(2,14,j*1.6f-4),demon.holder.position+U*2.46f,t+j,.77f*Hit(t,7.2f+j*.16f,8),17,1.7f);
        }
        if(t>9&&t<19){
            for(int j=0;j<29;j++){
                float u=Repeat(.45f*t+j*.37f,1);
                Vector3 p=V(30-52*u,3+19*u*(1-u)+3*Sin(j),14+Sin(j*9)*7);
                fx.Stroke(p,p+V(3,(u-.5f)*2,0),.056f,Gold,.64f);fx.Glow(p,.32f,.33f,Fire,.81f);
            }
        }
        if(t>=14.95f&&t<17.88f){
            Vector3 start=jaw?jaw.position-X*.27f:d+V(-2.65f,1.94f,0);
            float u=Ramp(15.418f,17.299f,t);
            Vector3 to=V(-5.3f,.14f,-1.9f);
            fx.Glow(start,2,2,Fire,Ease(14.95f,15.33f,t));
            for(int j=0;j<155;j++){
                float r=Repeat(t*1.93f+j*.0713f,1);
                if(r>Min(1,u*2.28f)||r<(t-17.24f)*2.1f)continue;
                float z=1.08f*r*Sin(j*29);
                Vector3 tip=Vector3.Lerp(start,to,r)+V(z,.69f*Sin(r*PI)+z,1.38f*r*Cos(j*21));
                fx.Glow(tip,.42f+r*.71f,.49f+r*.77f,j%4==0?Gold:Fire,.43f);
            }
            Burst(to+U*.8f,t-16.37f,5,Fire);
        }
        if(t>17&&t<27){
            for(int i=-3;i<=3;i++)if(i!=0){
                float age=Repeat(t-19.34f+i*.137f,1.23f);
                if(t>19.18f)Burst(V(.13f,1.14f,i*1.475f+Sign(i)*3.86f),age,1.4f,Gold);
            }
            foreach(float beat in new[]{19.18f,20.108f,21.06f,21.989f,22.918f,24.335f})Burst(U*1.88f,t-beat,1.84f,Gold);
        }
        if(t>=24.8f&&t<28.56f){
            float a=Ease(24.8f,26.68f,t);
            var impact=k+X*.54f+U*1.1f;
            fx.Rising(k,t,Cyan,92,2.5f,4.7f,a);
            fx.Glow(impact,3,3,Gold,a*.42f);
            if(t>=26.68f){
                float age=t-26.68f;
                Burst(impact,age,10,Ivory);
                for(int i=0;i<6;i++)fx.Lightning(impact+V(1.6f*Sin(i),22,1.6f*Cos(i)),impact,t+i,Exp(-age*2.4f),24,2.6f);
                fx.Column(impact,26,2,Gold,Exp(-age*2));
                for(int i=0;i<140;i++){
                    var p=k+Axis(i*PI/70)*age*13;
                    fx.Glow(p+U*.18f,1.4f,.55f,i%3==0?Cyan:Gold,.75f*Exp(-age*1.61f));
                }
            }
        }
        if(t>=28.561f){
            for(int i=0;i<65;i++){
                float h=Repeat(t*.16f+i*.453f,1);
                var pt=cam.transform.TransformPoint(V((Repeat(i*.614f,1)-.5f)*9,h*4-2,6.3f));
                fx.Glow(pt,.017f,.028f,Gold,.93f*Sin(PI*h));
            }
        }
        fx.End();
        stock.SetFloat("_Burn",.22f*Hit(t,4.226f)+.21f*Hit(t,15.418f)+.16f*Hit(t,19.18f)+.86f*Hit(t,26.68f,6)+.41f*Hit(t,28.561f,5));
        stock.SetFloat("_Fade",Ease(.05f,.52f,t)*(1-Ease(32.4f,33.4f,t)));
    }
    static readonly float[] Sample={1.2f,3.98f,4.52f,6.58f,7.23f,9.3f,10.64f,12.41f,13,14.4f,15.77f,16.54f,18.42f,19.37f,20.56f,21.82f,23.5f,25.69f,27.08f,28.33f,30.73f};
    void Capture(string dir,int n,float time){
        t=time;Armies();CameraPath();Atmosphere();
        cam.Render();Graphics.Blit(raw,film,stock);
        RenderTexture.active=film;
        buffer.ReadPixels(new Rect(0,0,raw.width,raw.height),0,0,false);buffer.Apply(false);
        File.WriteAllBytes(Path.Combine(dir,n.ToString("D4")+".jpg"),buffer.EncodeToJPG(96));
        if(n%60==0)Debug.Log("FIRST_FRAME "+n);
    }
    public static async void Render(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
        try{
            bool all=Environment.GetEnvironmentVariable("CF_CUT")=="master";
            var film=new FirstLight();
            await film.Build(all?1536:896);
            string dir=Path.GetFullPath("../../work/FirstLight/"+(all?"master":"proof"));Directory.CreateDirectory(dir);
            if(all){
                string check=Path.GetFullPath("../../work/FirstLight/review");
                Directory.CreateDirectory(check);
                for(int i=0;i<Sample.Length;i++)film.Capture(check,i,Sample[i]);
                Debug.Log("FIRST_REVIEW");
            }
            for(int i=0;i<(all?1003:Sample.Length);i++)film.Capture(dir,i,all?i/30f:Sample[i]);
            RenderTexture.active=null;film.cam.targetTexture=null;
            Debug.Log("FIRST_COMPLETE "+dir);
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
}
#endif
