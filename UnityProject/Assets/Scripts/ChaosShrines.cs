using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace CastleFight {
// Self-contained architecture. The pair controller has no unit renderer of its own.
internal sealed class ChaosShrines : MonoBehaviour {
    static readonly GameObject[] library=new GameObject[2];
    static Mesh sparkMesh;
    static Material sparkSurface;
    public static GameObject Model(bool twins){
        int index=twins?1:0;
        if(library[index])return library[index];
        var root=new GameObject(twins?"Twin reliquary":"Blood well");
        root.SetActive(false);
        var pc=root.AddComponent<PcModel>();
        pc.raw=twins?"h06O":"h025";pc.particleOnly=true;pc.clips=Array.Empty<AnimationClip>();
        pc.animatedRoot=new GameObject("Obsidian");pc.animatedRoot.transform.SetParent(root.transform,false);
        var form=new Mason();
        form.Tier(Vector3.zero,0,1.94f,1.94f,.22f,12,Mason.Rock);
        form.Tier(Vector3.zero,.22f,1.96f,1.79f,.38f,12,Mason.Trim);
        form.Tier(Vector3.zero,.38f,1.81f,1.7f,.56f,12,Mason.Rock);
        if(twins){
            for(int i=-1;i<=1;i+=2){
                var p=Vector3.right*i*.88f;
                var fire=i<0?new Color(1,.19f,.032f):new Color(.72f,.24f,1);
                form.Tier(p,.53f,.95f,.8f,.86f,10,Mason.Trim);
                form.Tier(p,.86f,.79f,.76f,.93f,10,fire);
                for(int j=0;j<10;j++){
                    var n=Mason.Dir(j*PI/5);
                    form.Beam(p+n*.74f+Vector3.up*.89f,p+n*.8f+Vector3.up*2.37f,.064f,.081f,Mason.Trim);
                    form.Beam(p+n*.8f+Vector3.up*2.37f,p+n*.32f+Vector3.up*3,.085f,.045f,Mason.Rock);
                }
                form.Tier(p,2.25f,.89f,.92f,2.4f,10,Mason.Trim);
                form.Tier(p,2.4f,.82f,.24f,3.04f,10,Mason.Rock);
                form.Tier(p,2.97f,.38f,.24f,3.12f,10,Mason.Trim);
                for(int j=0;j<10;j++){
                    var n=Mason.Dir(j*PI/5);
                    form.Beam(p+n*.86f+Vector3.up*2.33f,p+n*.22f+Vector3.up*3.06f,.045f,.028f,Mason.Trim);
                    form.Tier(p+n*.84f,2.33f,.081f,0,2.66f,5,Mason.Trim);
                }
                form.Tier(p,3.12f,.2f,0,3.75f,6,fire);
                form.Tier(p,1.02f,0,.49f,1.69f,7,fire);
                form.Tier(p,1.69f,.49f,0,2.23f,7,fire);
            }
        }else{
            form.Tier(Vector3.zero,.54f,1.65f,1.76f,.86f,24,Mason.Rock);
            form.Tier(Vector3.zero,.85f,1.77f,1.56f,.99f,24,Mason.Trim);
            form.Tier(Vector3.zero,1,1.53f,0,1.05f,32,Mason.Red);
            form.Tier(Vector3.zero,1,.6f,.28f,2.06f,12,Mason.Rock);
            form.Tier(Vector3.zero,1.9f,.31f,1.01f,2.32f,16,Mason.Trim);
            form.Tier(Vector3.zero,2.32f,1,.94f,2.49f,16,Mason.Rock);
            form.Tier(Vector3.zero,2.5f,.95f,0,2.55f,20,Mason.Red);
            for(int i=0;i<8;i++){
                var n=Mason.Dir(i*PI/4);
                var p=n*1.72f;
                form.Tier(p,.46f,.23f,.16f,1.1f,6,Mason.Trim);
                form.Tier(p,1.1f,.16f,0,1.53f,6,Mason.Rock);
                Vector3 Flow(float t)=>n*(.86f+.59f*t)+Vector3.up*(2.51f+.45f*t-1.94f*t*t);
                for(int j=0;j<8;j++)form.Beam(Flow(j/8f),Flow((j+1)/8f),.083f,.076f,Mason.Red);
            }
            form.Tier(Vector3.zero,2.5f,.23f,.09f,3.02f,12,Mason.Red);
            form.Tier(Vector3.zero,3.02f,.09f,0,3.14f,12,Mason.Red);
            for(int j=0;j<24;j++){
                var d=Mason.Dir(j*PI/12);
                form.Beam(d*1.72f+Vector3.up*.83f,d*1.69f+Vector3.up*.5f,.055f,.095f,Mason.Trim);
                form.Beam(d*.34f+Vector3.up*1.77f,d*.86f+Vector3.up*2.28f,.045f,.058f,Mason.Rock);
                if(j%3!=0)form.Tier(d*1.68f,.89f,.092f,0,1.05f,5,Mason.Red);
            }
        }
        form.Finish(pc.animatedRoot);
        root.AddComponent<ChaosShrines>();
        root.transform.position=Vector3.down*500;
        root.SetActive(true);
        if(Application.isPlaying)DontDestroyOnLoad(root);
        return library[index]=root;
    }
    Transform[] motes;
    void Start(){
        if(transform.position.y<-400)return;
        bool twin=GetComponent<PcModel>().raw=="h06O";
        var form=new Mason();
        form.Tier(Vector3.zero,-.12f,0,.066f,0,5,new Color(1,.31f,.08f));
        form.Tier(Vector3.zero,0,.066f,0,.14f,5,new Color(1,.79f,.37f));
        motes=new Transform[twin?10:12];
        for(int i=0;i<motes.Length;i++){
            var go=i==0?new GameObject("Sparks"):Instantiate(motes[0].gameObject);
            if(i==0){
                if(!sparkMesh){
                    form.Finish(go);sparkMesh=go.GetComponent<MeshFilter>().sharedMesh;
                    sparkSurface=go.GetComponent<MeshRenderer>().sharedMaterial;
                }else{
                    go.AddComponent<MeshFilter>().sharedMesh=sparkMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial=sparkSurface;
                }
            }
            motes[i]=go.transform;motes[i].SetParent(transform,false);
        }
    }
    void Update(){
        if(motes==null)return;
        for(int i=0;i<motes.Length;i++){
            float t=Repeat(Time.time*1.5f+i*.381966f,1);
            var n=Mason.Dir(i*2.4f+t);
            motes[i].localPosition=motes.Length==10?
                Vector3.right*(i%2==0?.88f:-.88f)+n*.65f+Vector3.up*(1+t*1.45f):
                n*(.51f*t)+Vector3.up*(2.9f+t*2.52f-2.9f*t*t);
            motes[i].localScale=Vector3.one*Sin(t*PI);
        }
    }
    sealed class Mason {
        internal static readonly Color Rock=new Color(.18f,.155f,.22f),Trim=new Color(.72f,.39f,.17f),Red=new Color(.96f,.018f,.045f);
        readonly List<Vector3> v=new List<Vector3>();
        readonly List<Color> c=new List<Color>();
        readonly List<int> tri=new List<int>();
        public static Vector3 Dir(float a)=>new Vector3(Sin(a),0,Cos(a));
        public void Tier(Vector3 p,float y,float a,float b,float z,int sides,Color tint)=>
            Tube(p+Vector3.up*y,p+Vector3.up*z,a,b,sides,tint,Vector3.forward,Vector3.right);
        public void Beam(Vector3 p,Vector3 q,float a,float b,Color tint){
            var n=(q-p).normalized;
            var u=Vector3.Cross(n,Abs(n.y)>.9f?Vector3.right:Vector3.up).normalized;
            Tube(p,q,a,b,5,tint,u,Vector3.Cross(n,u));
        }
        void Tube(Vector3 p,Vector3 q,float a,float b,int sides,Color color,Vector3 x,Vector3 z){
            Vector3 D(int i)=>x*Cos(i*2*PI/sides)+z*Sin(i*2*PI/sides);
            for(int i=0;i<sides;i++){
                int k=v.Count;var l=D(i);var r=D(i+1);
                v.Add(p+l*a);v.Add(p+r*a);v.Add(q+r*b);v.Add(q+l*b);
                var normal=Vector3.Cross(r-l,q-p+l*(b-a)).normalized;
                float light=.76f+.31f*Vector3.Dot(normal,new Vector3(-.6f,.75f,.27f))+.07f*Sin(i*13.9f);
                for(int j=0;j<4;j++){var shade=color*(light*(j<2?.78f:1.13f));shade.a=1;c.Add(shade);}
                tri.Add(k);tri.Add(k+1);tri.Add(k+2);tri.Add(k);tri.Add(k+2);tri.Add(k+3);
            }
        }
        public void Finish(GameObject go){
            var mesh=new Mesh{name="Carved basalt"};
            mesh.SetVertices(v);mesh.SetTriangles(tri,0);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            // A small palette supplies opaque facets even in builds without a custom vertex shader.
            var palette=new Texture2D(128,(v.Count+127)/128,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            var uv=new Vector2[v.Count];
            for(int i=0;i<v.Count;i++){
                palette.SetPixel(i%128,i/128,c[i]);
                uv[i]=new Vector2((i%128+.5f)/128,(i/128+.5f)/palette.height);
            }
            palette.Apply(false,true);mesh.uv=uv;mesh.RecalculateNormals();
            var shader=Shader.Find("Unlit/Texture")??Shader.Find("Standard")??Shader.Find("Sprites/Default");
            var material=new Material(shader){mainTexture=palette};
            if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",.06f);
            if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",.17f);
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
    }
}
}
