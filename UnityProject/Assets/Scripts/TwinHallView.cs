using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace CastleFight {
// Render-only attachment. Native model remains the owner of sockets, gameplay ID and lifetime.
internal sealed class TwinHallView : MonoBehaviour {
    struct Pose {
        public Vector3 position,scale;
        public Quaternion rotation;
        public Pose(BinaryReader r){
            position=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            rotation=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            scale=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        }
    }
    sealed class Part {
        public Mesh mesh;
        public Material[] materials;
        public Pose[] keys;
    }
    static readonly Dictionary<string,Part[]> cache=new Dictionary<string,Part[]>();
    static readonly List<Object> owned=new List<Object>();
    static Material transparent,lights;
    static Sprite halo;
    static Material surface;
    static readonly Dictionary<int,Vector2> swatches=new Dictionary<int,Vector2>();
    // TwinHalls V2 Blender pigments, in the same display space as pack.py.
    // Each row is a single pigment ramp. Adjacent vertices interpolate only
    // brightness within a row, not unrelated colors from a per-face atlas.
    static readonly int[] pigments={
        0xe3ceaa,0x8f8475,0x423944,0xe2a543,0x995025,0x104060,
        0x147888,0x972322,0x561423,0x623321,0xa35a2b,0x221a22,
        0x49505b,0xedd3a0,0xba7436,0xdda65a,0x344b36
    };
    static int Key(Color32 c)=>(c.r<<16)|(c.g<<8)|c.b;
    static void Palette(){
        if(surface)return;
        int height=pigments.Length;
        var pixels=new Color32[height*256];
        for(int row=0;row<height;row++){
            int pigment=pigments[row];
            for(int j=0;j<256;j++){
                double f=Math.Pow(j/255d,.45);
                byte Shade(int shift)=>(byte)Math.Round(((pigment>>shift)&255)*f);
                var color=new Color32(Shade(16),Shade(8),Shade(0),255);
                pixels[row*256+j]=color;
                if(j>=66)swatches[Key(color)]=new Vector2((j+.5f)/256,(row+.5f)/height);
            }
        }
        var tex=Keep(new Texture2D(256,height,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp});
        tex.SetPixels32(pixels);tex.Apply(false,true);
        var shader=Shader.Find("CastleFight/NativeUnit")??Shader.Find("CastleFight/BlackHandSurface")??Shader.Find("Standard");
        if(!shader)throw new InvalidOperationException("No opaque building shader");
        surface=Keep(new Material(shader){mainTexture=tex});
        if(surface.HasProperty("_Unlit")){
            surface.SetFloat("_Unlit",.38f);surface.SetColor("_Tint",new Color(.82f,.83f,.85f,1));
        }else if(surface.HasProperty("_Glossiness")){
            surface.SetFloat("_Glossiness",0);surface.SetFloat("_SpecularHighlights",0);
            surface.SetFloat("_GlossyReflections",0);surface.color=new Color(.68f,.70f,.73f,1);
        }
    }
    static T Keep<T>(T obj) where T:Object {owned.Add(obj);return obj;}
    internal static void Clear(){
        foreach(var obj in owned)if(obj)Destroy(obj);
        owned.Clear();cache.Clear();transparent=lights=surface=null;swatches.Clear();halo=null;
    }
    static void Prepare(){
        if(halo)return;
        var shader=Shader.Find("Sprites/Default");
        if(!shader)throw new InvalidOperationException("Missing sprite shader");
        transparent=Keep(new Material(shader));
        lights=Keep(new Material(shader));
        var tex=Keep(new Texture2D(64,64,TextureFormat.RGBA32,false));
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            float r=new Vector2(x-31.5f,y-31.5f).magnitude/32;
            tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(1.35f*Mathf.Exp(-r*r*70)+.51f*Mathf.Pow(Mathf.Max(0,1-r),2))));
        }
        tex.Apply(false,true);
        halo=Keep(Sprite.Create(tex,new Rect(0,0,64,64),Vector2.one*.5f,64,0,SpriteMeshType.FullRect));
    }
    static byte[] Read(string raw){
        var asset=Resources.Load<TextAsset>("TwinHalls/"+raw);
        if(asset){var bytes=asset.bytes;Resources.UnloadAsset(asset);return bytes;}
        return File.ReadAllBytes(MobileContent.Media("Frontend/TwinHalls/"+raw+".bytes"));
    }
    static Part[] Load(string raw){
        if(cache.TryGetValue(raw,out var known))return known;
        using var r=new BinaryReader(new GZipStream(new MemoryStream(Read(raw)),CompressionMode.Decompress));
        if(r.ReadInt32()!=0x32485754)throw new InvalidDataException(raw);
        var parts=new Part[r.ReadInt32()];
        for(int j=0;j<parts.Length;j++){
            var p=parts[j]=new Part{keys=new Pose[r.ReadInt32()]};
            for(int i=0;i<p.keys.Length;i++)p.keys[i]=new Pose(r);
            int count=r.ReadInt32();
            var verts=new Vector3[count];var normals=new Vector3[count];var colors=new Color32[count];
            for(int i=0;i<count;i++){
                verts[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                normals[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                colors[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
            }
            var mesh=p.mesh=Keep(new Mesh{name="TwinHalls/"+raw+j,vertices=verts,normals=normals,colors32=colors});
            var mats=new List<Material>();
            for(int type=0;type<3;type++){
                int length=r.ReadInt32();if(length==0)continue;
                int[] tri=new int[length];
                for(int i=0;i<length;i++)tri[i]=r.ReadUInt16();
                mesh.subMeshCount=mats.Count+1;mesh.SetTriangles(tri,mats.Count);
                if(type!=0){mats.Add(type==1?lights:transparent);continue;}
                Palette();
                var uv=new Vector2[count];
                for(int i=0;i<tri.Length;i++){
                    int k=tri[i];if(uv[k].x>0)continue;
                    if(!swatches.TryGetValue(Key(colors[k]),out uv[k]))
                        throw new InvalidDataException(raw+" unknown pigment "+Key(colors[k]).ToString("X6"));
                }
                mesh.uv=uv;mats.Add(surface);
            }
            p.materials=mats.ToArray();mesh.UploadMeshData(true);
        }
        return cache[raw]=parts;
    }
    Part[] parts;
    Transform[] nodes;
    readonly List<SpriteRenderer> flames=new List<SpriteRenderer>();
    float phase;
    bool holy,forge,legend;
    void Glow(Vector3 at,Color tint,float size){
        var light=new GameObject("Lantern").AddComponent<SpriteRenderer>();
        light.transform.SetParent(transform,false);light.transform.localPosition=at;
        light.sprite=halo;light.sharedMaterial=transparent;light.color=tint;
        light.transform.localScale=Vector3.one*size;flames.Add(light);
    }
    internal static bool Attach(PcModel view,string raw,int side,int seed){
        if(!IsHall(raw)&&!IsHuman(raw))return false;
        GameObject root=null;
        try {
            Prepare();
            var parts=IsHall(raw)?Load(raw):null;
            var old=view.GetComponentsInChildren<Renderer>(true);
            root=new GameObject("TwinHalls/"+raw);root.transform.SetParent(view.transform,false);
            var fx=root.AddComponent<TwinHallView>();fx.phase=(seed%113)*.081f;
            fx.parts=parts;
            if(parts!=null){
                fx.nodes=new Transform[parts.Length];
                for(int i=0;i<parts.Length;i++){
                    var node=new GameObject("Part "+i);node.transform.SetParent(root.transform,false);
                    fx.nodes[i]=node.transform;
                    node.AddComponent<MeshFilter>().sharedMesh=parts[i].mesh;
                    var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterials=parts[i].materials;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                }
                root.transform.localScale=Vector3.one*1.04f;
                fx.Sample(0);
                fx.Glow(new Vector3(0,.35f,-1.47f),side==0?new Color(.25f,.76f,1):new Color(1,.16f,.06f),1.08f);
                foreach(var renderer in old)renderer.forceRenderingOff=true;
            }else{
                view.SamplePose();
                var bounds=view.BodyBounds();
                float w=Mathf.Clamp(Mathf.Max(bounds.size.x,bounds.size.z)*.38f,.76f,1.55f);
                float y=Mathf.Clamp(bounds.size.y,1.6f,6);
                fx.legend=raw is "h05G" or "h072";
                fx.holy=fx.legend||raw is "h037" or "h038" or "h00K" or "h010" or "h015";
                fx.forge=raw is "h004" or "h05D" or "h001";
                var tint=fx.holy?new Color(.48f,.88f,1):new Color(1,.51f,.11f);
                for(int d=-1;d<=1;d+=2){
                    fx.Glow(new Vector3(w*.67f*d,.69f,-w),tint,1.16f);
                    fx.Glow(new Vector3(w*.67f*d,.69f,-w),new Color(1,.95f,.64f),.48f);
                }
                if(fx.holy||fx.forge)for(int j=0;j<(fx.legend?12:5);j++)
                    fx.Glow(new Vector3(0,y,0),tint,.52f);
                root.name="Meridian lights/"+raw;
            }
            return true;
        }catch(Exception e){
            if(root){root.SetActive(false);Destroy(root);}
            Debug.LogWarning("CF_HALL_FALLBACK "+raw+" "+e.Message);return false;
        }
    }
    void Sample(float t){
        float frame=Mathf.Repeat(t,4)*12;int a=(int)frame;float f=frame-a;
        for(int i=0;i<parts.Length;i++){
            var keys=parts[i].keys;
            if(keys.Length==1&&t!=0)continue;
            var l=keys[keys.Length==1?0:a];var r=keys[keys.Length==1?0:a+1];
            nodes[i].SetLocalPositionAndRotation(Vector3.Lerp(l.position,r.position,f),Quaternion.Slerp(l.rotation,r.rotation,f));
            nodes[i].localScale=Vector3.Lerp(l.scale,r.scale,f);
        }
    }
    float summit;
    void LateUpdate(){
        float t=Time.time+phase;
        if(parts!=null)Sample(t);
        var cam=Camera.main;
        for(int i=0;i<flames.Count;i++){
            var lamp=flames[i];var c=lamp.color;
            if(cam)lamp.transform.rotation=cam.transform.rotation;
            c.a=.79f+.14f*Mathf.Sin(7*t+i)+.06f*Mathf.Cos(19*t);
            if(i>=4){
                if(summit==0)summit=lamp.transform.localPosition.y;
                float a=t*1.5f+(i-4)*Mathf.PI*2/(flames.Count-4);
                float u=Mathf.Repeat(t*.62f+i*.41f,1);
                float radius=legend?1.12f:forge?.36f:.6f;
                lamp.transform.localPosition=new Vector3(radius*Mathf.Cos(a),summit*.86f+(forge?u*1.3f:.23f*Mathf.Sin(2*a)+.24f),radius*Mathf.Sin(a));
                if(forge)c.a=Mathf.Sin(u*Mathf.PI);
            }
            lamp.color=c;
        }
    }

    static bool IsHall(string raw)=>raw is "h029" or "h02K" or "h02U" or "h031" or "h02H" or "h05E" or "h06D" or "h02B" or "h06I" or "h092" or "h035" or "h036" or "h02P" or "h02I" or "h02R" or "h02O" or "h02N" or "o000" or "h059" or "h00Z" or "h014" or "h09X" or "h00V" or "h00T" or "h08X" or "h070" or "h06Y" or "h005" or "h00X" or "h03F" or "h08Y";
    static bool IsHuman(string raw)=>raw is "h000" or "h003" or "h004" or "h015" or "h037" or "h00K" or "h010" or "h001" or "h006" or "h05G" or "h039" or "h0A1" or "h05D" or "h038" or "h072";
}}
