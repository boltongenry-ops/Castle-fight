using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleFight {
// One transparent mesh per battlefield. Auras and spells share buffers and a material.
internal sealed class BattleVfxBatch : MonoBehaviour {
    internal static readonly Color Gold = new Color(1f,.68f,.24f);
    internal static readonly Color Ivory = new Color(1f,.93f,.68f);
    internal static readonly Color Cyan = new Color(.22f,.75f,1f);
    internal static readonly Color Green = new Color(.40f,1f,.70f);
    internal static readonly Color Purple = new Color(.60f,.27f,1f);
    internal static readonly Color Ember = new Color(1f,.35f,.078f);
    static readonly Vector2[] Shield = {
        new Vector2(-.37f,.33f),new Vector2(0,.45f),new Vector2(.37f,.33f),
        new Vector2(.32f,-.15f),new Vector2(0,-.45f),new Vector2(-.32f,-.15f)
    };

    readonly List<Vector3> vertices = new List<Vector3>(4096);
    readonly List<Vector2> uv = new List<Vector2>(4096);
    readonly List<Vector2> styles = new List<Vector2>(4096);
    readonly List<Color> colors = new List<Color>(4096);
    readonly List<int> triangles = new List<int>(6144);
    Mesh mesh,netPoseMesh;
    internal Mesh NetPoseMesh=>netPoseMesh?netPoseMesh:(netPoseMesh=new Mesh {name="Net pose sample"});
    MeshRenderer surface;
    Material material,guardContour;
    Camera contourCamera;
    CommandBuffer contourCommands;
    static readonly int ContourOpacity=Shader.PropertyToID("_CFGuardContourOpacity");
    internal int ContourDraws { get; private set; }

    internal void ConfigureGuardContour(Shader shader) {
        if(!shader||!shader.isSupported)return;
        guardContour=new Material(shader);
        contourCommands=new CommandBuffer {name="Golden contours on guarded units"};
    }

    internal bool DrawGuardContour((Renderer renderer,int submesh)[] parts,float opacity) {
        if(contourCommands==null||parts.Length==0)return false;
        contourCommands.SetGlobalFloat(ContourOpacity,opacity);
        int before=ContourDraws;
        foreach(var part in parts) {
            if(!part.renderer||!part.renderer.enabled||!part.renderer.gameObject.activeInHierarchy)continue;
            contourCommands.DrawRenderer(part.renderer,guardContour,part.submesh,0);
            ContourDraws++;
        }
        return ContourDraws>before;
    }
    internal Vector3 Right { get; private set; }
    internal Vector3 Up { get; private set; }
    internal bool HasProjectileEnergy { get; private set; }
    internal bool HasProjectileMaterials { get; private set; }
    internal bool HasRaceSpells { get; private set; }
    internal bool HasTideGeometry { get; private set; }
    Vector3 forward;

    internal void Configure(Shader shader) {
        mesh=new Mesh {name="Authored battle effects",indexFormat=IndexFormat.UInt32};
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        surface=gameObject.AddComponent<MeshRenderer>();
        material=new Material(shader);
        HasTideGeometry=material.HasProperty("_TideDeepColor");
        surface.sharedMaterial=material;
        surface.shadowCastingMode=ShadowCastingMode.Off;
        surface.receiveShadows=false;
        surface.sortingOrder=2;
        surface.enabled=false;
    }

    internal void Begin(Camera camera) {
        legends?.Clear();
        ContourDraws=0;
        if(contourCommands!=null) {
            contourCommands.Clear();
            if(contourCamera!=camera) {
                if(contourCamera)contourCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha,contourCommands);
                contourCamera=camera;
                contourCamera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha,contourCommands);
            }
        }
        Right=camera.transform.right;
        Up=camera.transform.up;
        forward=camera.transform.forward;
        vertices.Clear();uv.Clear();styles.Clear();colors.Clear();triangles.Clear();
    }

    internal void SetProjectileAtlases(Texture2D materials,Texture2D energy) {
        HasProjectileMaterials=materials&&material.HasProperty("_ProjectileMaterials");
        HasProjectileEnergy=energy&&material.HasProperty("_ProjectileEnergy");
        if(HasProjectileMaterials)material.SetTexture("_ProjectileMaterials",materials);
        if(HasProjectileEnergy)material.SetTexture("_ProjectileEnergy",energy);
    }

    internal void SetRaceSpellAtlases(Texture2D classic,Texture2D wild,Texture2D frontier) {
        HasRaceSpells=classic&&wild&&frontier&&material.HasProperty("_RaceSpellGeometry");
        if(!HasRaceSpells)return;
        material.SetTexture("_ClassicSpells",classic);
        material.SetTexture("_WildSpells",wild);
        material.SetTexture("_FrontierSpells",frontier);
    }

    // Legacy Animation samples between Update and LateUpdate. Delay only the
    // battle mesh with visible legends so the glints match this frame's bones.
    List<(PcModel body,string id,Vector3 feet,float height,float time,HumanMatch.Unit unit)> legends;
    internal void QueueLegend(PcModel body,string id,Vector3 feet,float height,float time,HumanMatch.Unit unit){
        if(!LegendMantle.Has(id))return;
        legends??=new List<(PcModel,string,Vector3,float,float,HumanMatch.Unit)>(4);
        legends.Add((body,id,feet,height,time,unit));
    }
    internal void FinishBattle(){
        if(legends==null||legends.Count==0)End();
    }
    void LateUpdate(){
        if(legends==null||legends.Count==0)return;
        foreach(var entry in legends)
            if(entry.body&&entry.body.gameObject.activeInHierarchy)
                LegendMantle.Draw(entry.body,entry.id,this,entry.feet,entry.height,entry.time,entry.unit);
        legends.Clear();
        End();
    }

    internal void End() {
        if(ContourDraws>0)contourCommands.SetGlobalFloat(ContourOpacity,0);
        surface.enabled=vertices.Count>0;
        if(!surface.enabled)return;
        mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,styles);
        mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
    }

    void OnDestroy() {
        if(contourCommands!=null) {
            if(contourCamera)contourCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha,contourCommands);
            contourCommands.Release();
        }
        if(Application.isPlaying) {
            if(mesh)Destroy(mesh);
            if(netPoseMesh)Destroy(netPoseMesh);
            if(material)Destroy(material);
            if(guardContour)Destroy(guardContour);
        } else {
            if(mesh)DestroyImmediate(mesh);
            if(netPoseMesh)DestroyImmediate(netPoseMesh);
            if(material)DestroyImmediate(material);
            if(guardContour)DestroyImmediate(guardContour);
        }
    }

    internal static Vector3 Radial(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
    internal static float Fade(float t,float life)=>Mathf.Pow(1f-Mathf.Clamp01(t/life),1.6f);
    internal static float Envelope(float t,float life)=>Mathf.Clamp01(t*8f)*Mathf.Clamp01((life-t)*3.2f);

    internal void Ground(Vector3 center,float radius,Color color,float alpha,float style=1,float phase=0) =>
        Quad(center+Vector3.up*.075f,Vector3.right*radius,Vector3.forward*radius,color,alpha,style,phase);
    internal void Glow(Vector3 center,float width,float height,Color color,float alpha,float style=0,float phase=0) =>
        Quad(center,Right*width,Up*height,color,alpha,style,phase);

    internal void Stroke(Vector3 a,Vector3 b,float width,Color color,float alpha) {
        Vector3 axis=b-a;
        Vector3 normal=Vector3.Cross(axis,forward).normalized;
        Quad((a+b)*.5f,axis*.61f,normal*width,color,alpha,4,0);
    }

    internal void Seal(Vector3 p,float radius,Color tint,float t,float alpha,int marks=6) {
        Ground(p,radius*1.14f,tint,alpha*.67f,1,t*.48f);
        Ground(p+Vector3.up*.009f,radius*.84f,tint,alpha*.53f,1,-t*.54f);
        for(int i=0;i<marks;i++) {
            float angle=i*(2*Mathf.PI/marks)+t*.47f;
            Vector3 direction=Radial(angle), across=Vector3.Cross(Vector3.up,direction);
            Quad(p+direction*radius+Vector3.up*.078f,direction*.088f*radius,across*.065f*radius,tint,alpha,0,0);
        }
    }

    internal void Crest(Vector3 center,Vector3 x,Vector3 y,float size,Color tint,float alpha) {
        Vector2 prior=Shield[Shield.Length-1];
        foreach(var point in Shield) {
            Stroke(center+(x*prior.x+y*prior.y)*size,center+(x*point.x+y*point.y)*size,size*.041f,tint,alpha);
            prior=point;
        }
        Stroke(center-y*.23f*size,center+y*.29f*size,.031f*size,Ivory,alpha*.8f);
        Stroke(center-x*.20f*size,center+x*.20f*size,.033f*size,Ivory,alpha*.8f);
        Quad(center,x*.47f*size,y*.56f*size,tint,alpha*.26f,0,0);
    }

    internal void Lightning(Vector3 from,Vector3 to,float t,float alpha,int segments=12,float width=1) {
        Vector3 prior=from;
        float distance=Vector3.Distance(from,to);
        float deviation=Mathf.Min(.27f,distance*.15f);
        for(int i=1;i<=segments;i++) {
            float p=i/(float)segments;
            float zigzag=Mathf.Sin(p*Mathf.PI)*(i%2==0?1f:-1f);
            Vector3 point=Vector3.Lerp(from,to,p)+Up*zigzag*deviation*(.62f+.38f*Mathf.Sin(t*48f+i*3f));
            Stroke(prior,point,.097f*width,Cyan,alpha*.7f);
            Stroke(prior,point,.034f*width,Ivory,alpha*1.16f);
            prior=point;
        }
    }

    internal void Rising(Vector3 center,float t,Color tint,int count,float radius,float height,float alpha) {
        for(int i=0;i<count;i++) {
            float phase=Mathf.Repeat(t*.73f+i*.618f,1f);
            Vector3 p=center+Radial(i*2.39996f+t*.91f)*(radius*(.54f+.44f*Mathf.Sin(i*2.16f)))
                +Vector3.up*(.15f+phase*height);
            Glow(p,.06f+(i%4)*.018f,.13f,tint,alpha*Mathf.Sin(phase*Mathf.PI)*.89f);
        }
    }

    internal void Column(Vector3 center,float height,float width,Color tint,float alpha) {
        Glow(center+Vector3.up*height*.52f,width,height*.62f,tint,alpha*.57f);
        Glow(center+Vector3.up*height*.49f,width*.35f,height*.62f,Ivory,alpha*.71f);
    }

    internal void Spray(Vector3 center,float age,Color color,int count,float speed,float lifetime) {
        if(age<0||age>=lifetime)return;
        for(int i=0;i<count;i++) {
            Vector3 velocity=Radial(i*2.39996f)*(speed*(.47f+(i%5)*.126f))+Vector3.up*(1.30f+(i%7)*.30f);
            Vector3 p=center+velocity*age-Vector3.up*(4.4f*age*age);
            Stroke(p-velocity*.045f,p,.057f,color,Fade(age,lifetime)*1.37f);
        }
    }

    internal void FrostShard(Vector3 origin,Vector3 direction,Vector3 side,float length,float width,Color tint,float opacity) {
        if(opacity<=.005f)return;
        var edge=Vector3.Cross(side,direction).normalized;
        var neck=origin+direction*(length*.59f);
        var tip=origin+direction*length+side*width*.36f;
        Vector3 Corner(int corner,float radius,Vector3 center) {
            float angle=corner*(2*Mathf.PI/5);
            return center+(side*Mathf.Cos(angle)+edge*Mathf.Sin(angle))*radius;
        }
        for(int i=0;i<5;i++) {
            var a=Corner(i,width*.59f,origin);
            var b=Corner(i+1,width*.59f,origin);
            var c=Corner(i,width,neck);
            var d=Corner(i+1,width,neck);
            var shade=Color.Lerp(tint,new Color(.89f,.97f,1f),i==0||i==4?.64f:.11f*i);
            Surface(a,b,d,shade,opacity*.88f);
            Surface(a,d,c,shade,opacity*.88f);
            Surface(c,d,tip,shade,opacity);
        }
    }

    internal void Surface(Vector3 a,Vector3 b,Vector3 c,Color tint,float opacity=1) {
        SurfaceTriangle(a,b,c,tint,opacity,6,Vector2.one*.5f,Vector2.one*.5f,Vector2.one*.5f);
    }

    internal void TexturedSurface(Vector3 a,Vector3 b,Vector3 c,Color tint,int tile,Vector2 uvA,Vector2 uvB,Vector2 uvC) {
        SurfaceTriangle(a,b,c,tint,1,HasProjectileMaterials?32+tile:6,uvA,uvB,uvC);
    }

    void SurfaceTriangle(Vector3 a,Vector3 b,Vector3 c,Color tint,float opacity,int style,Vector2 uvA,Vector2 uvB,Vector2 uvC) {
        tint.a=opacity;
        int n=vertices.Count;
        triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
        vertices.Add(a);vertices.Add(b);vertices.Add(c);
        uv.Add(uvA);uv.Add(uvB);uv.Add(uvC);
        styles.Add(new Vector2(style,0));styles.Add(new Vector2(style,0));styles.Add(new Vector2(style,0));
        colors.Add(tint);colors.Add(tint);colors.Add(tint);
    }

    internal void Quad(Vector3 p,Vector3 a,Vector3 b,Color color,float alpha,float style,float phase) {
        if(alpha<=.001f)return;
        color.a=alpha;
        int n=vertices.Count;
        Vertex(p-a-b,0,0);Vertex(p+a-b,1,0);Vertex(p+a+b,1,1);Vertex(p-a+b,0,1);
        triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
        triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
        void Vertex(Vector3 pos,float u,float v) {
            vertices.Add(pos);uv.Add(new Vector2(u,v));styles.Add(new Vector2(style,phase));colors.Add(color);
        }
    }

    internal int AddSurfaceVertex(Vector3 point,Vector2 textureCoord,Color color,float style,float phase) {
        int index=vertices.Count;
        vertices.Add(point);
        uv.Add(textureCoord);
        styles.Add(new Vector2(style,phase));
        colors.Add(color);
        return index;
    }

    internal void AddSurfaceCell(int a,int b,int c,int d) {
        triangles.Add(a);triangles.Add(b);triangles.Add(c);
        triangles.Add(a);triangles.Add(c);triangles.Add(d);
    }
}
}
