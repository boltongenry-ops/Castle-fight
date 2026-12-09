using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    const string AshenTitle="Пепельный Суд";
    const float AshenIntroDuration=9.8f, AshenIntroRoar=2.4f, AshenIntroSeals=5.4f, AshenIntroFly=7.2f;
    static readonly Rect AshenHud=new Rect(218,29,432,108);
    static readonly Color AshenEmber=new Color(.96f,.52f,.14f);
    static readonly Color AshenGold=new Color(1f,.76f,.36f);

    struct AshenSceneryItem {
        public MeshRenderer renderer;
        public MaterialPropertyBlock original, scorched;
        public float dist;
        public bool applied;
    }

    bool ashenVersus, ashenIntro, ashenIntroRoared, ashenLighting, ashenLandscapeReady, ashenLandscapeComplete;
    float ashenIntroAge;
    Vector3 ashenWaveOrigin;
    GameObject ashenScene, ashenActors, ashenDomeObj;
    Mesh ashenDomeMesh, ashenQuadMesh;
    Material ashenDomeMat, ashenRingMat, ashenEmberMat, ashenFlakeMat;
    Texture2D ashenEmberTex, ashenFlakeTex, ashenRuneDiscTex, ashenOrbTex, ashenGroundTileTex;
    readonly LineRenderer[] ashenDomeHoops=new LineRenderer[2];
    readonly LineRenderer[] ashenAltarRings=new LineRenderer[3];
    readonly LineRenderer[] ashenAltarBeams=new LineRenderer[3];
    PcModel ashenIntroHydra, ashenIntroFire, ashenIntroCurse;
    LineRenderer[] ashenRings;
    LineRenderer ashenShockwave, ashenCastleRing;
    readonly List<LineRenderer> ashenBattleRings=new List<LineRenderer>();
    readonly List<LineRenderer> ashenBattleBeams=new List<LineRenderer>();
    readonly List<(MeshRenderer disc, Material mat)> ashenRuneDiscs=new List<(MeshRenderer, Material)>();
    readonly List<(MeshRenderer orb, Material mat)> ashenRuneOrbs=new List<(MeshRenderer, Material)>();
    readonly Dictionary<MeshRenderer,Material> ashenGroundOriginal=new Dictionary<MeshRenderer,Material>();
    readonly Dictionary<Material,Material> ashenGroundMaterials=new Dictionary<Material,Material>();
    readonly List<AshenSceneryItem> ashenSceneryItems=new List<AshenSceneryItem>();
    readonly Dictionary<Texture,Texture2D> ashenSceneryTextures=new Dictionary<Texture,Texture2D>();
    ParticleSystem ashenSparks, ashenAshFall;
    Color ashenOrigAmbient, ashenOrigSunColor;
    Light ashenSun;
    float ashenOrigSunIntensity;
    GUIStyle ashenTitleStyle, ashenClockStyle;

    internal static JObject AshenDefinition()=>new JObject{
        ["id"]=HumanMatch.AshenTrial,["title"]=AshenTitle,["opponent"]="Black Hand",
        ["summary"]="Усиленный Клан, взрыв пепла, Три Печати и Повелитель Пепла.",
        ["description"]="Армия босса усилена (+30% HP, +18% урона, +2 брони), а каждый 4-й павший враг взрывается пеплом (65 маг. урона + ожог). С 0:55 каждые 38 с по 4 целям бьёт одна из Трёх Печатей: Яд (яд, −35% скорости, анти-хил), Огонь (взрыв 225 + горящая земля 5 с), Проклятие (−3 брони, −30% урона, −60 маны) + Гигант и 2 рыцаря. На 50% HP замок закрывает Пепельный купол и выходит Повелитель Пепла (18 000 HP, 12 брони героя, 25% магрезиста) с двумя Древними гидрами. Раз в 11 с босс поджигает 4 зоны и призывает легионеров.",
        ["start_gold"]=500,["opponent_start_gold"]=500,["opponent_castle_hp"]=22000,
        ["difficulty"]=2,["reward"]=0,["xp"]=0
    };

    internal static JObject AshenExpertDefinition(){
        var row=ExpertDefinition(AshenDefinition(),"+50% армии, Маршал с клириками, Катаклизм и три гиганта.",
            "Армия босса получает +50% HP, +30% урона и +4 брони; каждый 3-й убитый враг взрывается на 95 урона. Замок — 30 000 HP. На 75% HP выходит Чёрный Маршал Печати (13 000 HP, 70% магрезиста) с 2 Огненными гигантами и 2 Старшими клириками; пока он жив, замок получает −60% урона. На 50% HP замок закрывает купол и выходит Повелитель Пепла (28 000 HP, 15 брони героя, 35% магрезиста) с 2 Древними гидрами; печати бьют по 5 целям каждые 30 с (24 с во 2-й фазе). На 25% HP босс вызывает Пепельный катаклизм (Огонь + Проклятие сразу), а при гибели распадается на трёх гигантов.");
        row["opponent_castle_hp"]=30000;
        return row;
    }

    void DrawAshenPainting(Rect rect){
        var art=PandarenArt.FlyingIcon("AshenJudgment");
        Fill(rect,new Color(.08f,.045f,.03f));
        if(art)GUI.DrawTexture(rect,art,ScaleMode.ScaleAndCrop);
    }

    static Texture2D MakeAshenEmberTexture(){
        const int s=64;
        var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){name="AshenEmberTex",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var px=new Color32[s*s];
        for(int y=0;y<s;y++)for(int x=0;x<s;x++){
            float dx=(x+.5f)/s*2f-1f, dy=(y+.5f)/s*2f-1f;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            float core=Mathf.Exp(-r*r*6.5f);
            float halo=Mathf.Clamp01(1f-r)*Mathf.Clamp01(1f-r)*.55f;
            float a=Mathf.Clamp01(core+halo);
            float hot=Mathf.Clamp01(core*1.4f);
            px[y*s+x]=new Color(1f,Mathf.Lerp(.48f,.96f,hot),Mathf.Lerp(.10f,.72f,hot),a);
        }
        tex.SetPixels32(px);tex.Apply(false,true);
        return tex;
    }

    static Texture2D MakeAshenFlakeTexture(){
        const int s=64;
        var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){name="AshenFlakeTex",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var px=new Color32[s*s];
        for(int y=0;y<s;y++)for(int x=0;x<s;x++){
            float dx=(x+.5f)/s*2f-1f, dy=(y+.5f)/s*2f-1f;
            float ang=Mathf.Atan2(dy,dx);
            float lobe=1f+.18f*Mathf.Sin(ang*3f+.6f)+.11f*Mathf.Cos(ang*5f-1.1f);
            float r=Mathf.Sqrt(dx*dx*1.15f+dy*dy*.88f)/lobe;
            float a=Mathf.SmoothStep(1f,0f,Mathf.InverseLerp(.38f,.92f,r));
            float shade=Mathf.Lerp(.78f,1f,Mathf.Clamp01(1f-r*.7f));
            px[y*s+x]=new Color(shade,shade*.94f,shade*.90f,a*.88f);
        }
        tex.SetPixels32(px);tex.Apply(false,true);
        return tex;
    }

    static Texture2D MakeAshenRuneDiscTexture(){
        const int s=128;
        var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){name="AshenRuneDisc",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var px=new Color32[s*s];
        for(int y=0;y<s;y++)for(int x=0;x<s;x++){
            float dx=(x+.5f)/s*2f-1f, dy=(y+.5f)/s*2f-1f;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            if(r>1f){px[y*s+x]=new Color32(0,0,0,0);continue;}
            float ang=Mathf.Atan2(dy,dx);
            // Soft radial fill
            float fill=Mathf.Clamp01(1f-r)*.26f;
            // Double crisp outer rune rings
            float outerRing=Mathf.Exp(-Mathf.Pow((r-.92f)/.032f,2f))*.92f;
            float innerRing=Mathf.Exp(-Mathf.Pow((r-.78f)/.022f,2f))*.58f;
            // 12 radial rune notches between rings
            float notch=(r>.79f&&r<.91f)?Mathf.Pow(Mathf.Abs(Mathf.Cos(ang*6f)),10f)*.55f:0f;
            // 6-pointed arcane star inside
            float starWave=.54f+.18f*Mathf.Cos(ang*6f);
            float star=Mathf.Exp(-Mathf.Pow((r-starWave)/.028f,2f))*.52f;
            // Focused impact center reticle
            float core=Mathf.Exp(-r*r*38f)*.95f;
            float bullseye=Mathf.Exp(-Mathf.Pow((r-.20f)/.024f,2f))*.75f;
            float a=Mathf.Clamp01(fill+outerRing+innerRing+notch+star+core+bullseye);
            float whiteMix=Mathf.Clamp01(core+outerRing*.45f+bullseye*.35f);
            px[y*s+x]=new Color(Mathf.Lerp(.85f,1f,whiteMix),Mathf.Lerp(.85f,1f,whiteMix),Mathf.Lerp(.85f,1f,whiteMix),a);
        }
        tex.SetPixels32(px);tex.Apply(false,true);
        return tex;
    }

    static Texture2D MakeAshenOrbTexture(){
        const int s=64;
        var tex=new Texture2D(s,s,TextureFormat.RGBA32,false){name="AshenOrbTex",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var px=new Color32[s*s];
        for(int y=0;y<s;y++)for(int x=0;x<s;x++){
            float dx=(x+.5f)/s*2f-1f, dy=(y+.5f)/s*2f-1f;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            float core=Mathf.Exp(-r*r*10f);
            float glow=Mathf.Exp(-r*r*2.4f)*.72f;
            float a=Mathf.Clamp01(core+glow);
            float w=Mathf.Clamp01(core*1.5f);
            px[y*s+x]=new Color(1f,Mathf.Lerp(.75f,1f,w),Mathf.Lerp(.55f,1f,w),a);
        }
        tex.SetPixels32(px);tex.Apply(false,true);
        return tex;
    }

    static Texture2D MakeAshenGroundTile(){
        const int s=256;
        var tex=new Texture2D(s,s,TextureFormat.RGBA32,true){name="AshenVolcanicTile",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
        var px=new Color32[s*s];
        for(int y=0;y<s;y++)for(int x=0;x<s;x++){
            float u=x/(float)s*6f, v=y/(float)s*6f;
            float n1=Mathf.PerlinNoise(u,v);
            float n2=Mathf.PerlinNoise(u*2.4f+17.3f,v*2.4f+9.1f);
            float n3=Mathf.PerlinNoise(u*5.5f+4.2f,v*5.5f+21.7f);
            float h=n1*.55f+n2*.30f+n3*.15f;
            float ash=.12f+h*.22f;
            // Subtle warm ember vein in deepest cracks
            float crack=Mathf.Clamp01((.24f-h)/.14f);
            float ember=crack*crack*.55f;
            px[y*s+x]=new Color(Mathf.Min(1f,ash*1.04f+ember*.92f),Mathf.Min(1f,ash*.94f+ember*.28f),ash*.90f,1f);
        }
        tex.SetPixels32(px);tex.Apply(true,true);
        return tex;
    }

    static Texture2D MakeAshenSceneryTexture(Texture source){
        float shrink=Mathf.Min(1,512f/Mathf.Max(source.width,source.height));
        int w=Mathf.Max(1,Mathf.RoundToInt(source.width*shrink));
        int h=Mathf.Max(1,Mathf.RoundToInt(source.height*shrink));
        var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var prev=RenderTexture.active;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,true){
            name="AshenScenery",wrapMode=source.wrapMode,filterMode=source.filterMode
        };
        try{
            Graphics.Blit(source,rt);
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
        }finally{
            RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
        }
        var px=tex.GetPixels32();
        for(int i=0;i<px.Length;i++){
            var c=px[i];
            if(c.a<8)continue;
            float lum=(c.r*.213f+c.g*.715f+c.b*.072f)/255f;
            float green=Mathf.Clamp01((c.g-Mathf.Max(c.r,c.b)+12)/58f);
            var foliage=new Color(.19f+lum*.28f,.16f+lum*.22f,.15f+lum*.19f,c.a/255f);
            var bark=new Color(.11f+lum*.24f,.09f+lum*.19f,.085f+lum*.16f,c.a/255f);
            px[i]=Color.Lerp(bark,foliage,green);
        }
        tex.SetPixels32(px);tex.Apply(true,true);
        return tex;
    }

    void PrepareAshenLandscape(){
        if(ashenLandscapeReady||!controls||!controls.sceneryRoot)return;
        ashenLandscapeReady=true;
        ashenWaveOrigin=World(HumanMatch.CastlePosition(1));
        if(!ashenGroundTileTex)ashenGroundTileTex=MakeAshenGroundTile();

        // Smooth per-pixel radial wave shader (same shader as Chaos Seal, with our volcanic ash tile!)
        var shader=PepeContent.Load<Shader>("Pepe/ClassicFx/ChaosLava.shader")??
            PepeContent.Load<Shader>("Pepe/ClassicFx/ChaosLava");
        var root=controls.sceneryRoot.transform.parent;
        if(shader&&shader.isSupported&&root){
            foreach(Transform section in root){
                if(!section.name.StartsWith("Terrain",StringComparison.Ordinal))continue;
                foreach(var mr in section.GetComponentsInChildren<MeshRenderer>()){
                    var orig=mr?mr.sharedMaterial:null;
                    if(!mr||!mr.name.StartsWith("Ground ",StringComparison.Ordinal)||!orig||!orig.mainTexture)continue;
                    if(!ashenGroundMaterials.TryGetValue(orig,out var mat)){
                        mat=new Material(orig){shader=shader,renderQueue=orig.renderQueue};
                        mat.SetFloat("_Layer",orig.HasProperty("_Layer")?orig.GetFloat("_Layer"):0);
                        mat.SetTexture("_SealRock",ashenGroundTileTex);
                        mat.SetFloat("_SealRockReady",1);
                        mat.SetFloat("_SealRockNative",mr.name is "Ground 3" or "Ground 12"?1:0);
                        ashenGroundMaterials.Add(orig,mat);
                    }
                    ashenGroundOriginal[mr]=orig;
                    mr.sharedMaterial=mat;
                }
            }
        }
        SetAshenFront(0f);

        ashenSceneryItems.Clear();
        foreach(var mr in controls.sceneryRoot.GetComponentsInChildren<MeshRenderer>(true)){
            if(!mr||!mr.sharedMaterial)continue;
            var src=mr.sharedMaterial.mainTexture;
            if(!src)continue;
            if(!ashenSceneryTextures.TryGetValue(src,out var ashTex)){
                ashTex=MakeAshenSceneryTexture(src);
                ashenSceneryTextures.Add(src,ashTex);
            }
            var orig=new MaterialPropertyBlock();mr.GetPropertyBlock(orig);
            var scorched=new MaterialPropertyBlock();mr.GetPropertyBlock(scorched);
            scorched.SetTexture("_MainTex",ashTex);
            float d=Vector2.Distance(new Vector2(mr.bounds.center.x,mr.bounds.center.z),new Vector2(ashenWaveOrigin.x,ashenWaveOrigin.z));
            ashenSceneryItems.Add(new AshenSceneryItem{renderer=mr,original=orig,scorched=scorched,dist=d,applied=false});
        }
    }

    void SetAshenFront(float progress){
        if(!ashenLandscapeReady)return;
        float radius=Mathf.Lerp(-16f,420f,Mathf.Clamp01(progress));
        var front=new Vector4(ashenWaveOrigin.x,ashenWaveOrigin.z,radius,16f);
        foreach(var mat in ashenGroundMaterials.Values)if(mat)mat.SetVector(SealFrontProperty,front);
        if(ashenLandscapeComplete)return;
        bool allDone=true;
        for(int i=0;i<ashenSceneryItems.Count;i++){
            var item=ashenSceneryItems[i];
            if(item.applied||!item.renderer)continue;
            if(progress>=.999f||item.dist<=radius-4f){
                item.renderer.SetPropertyBlock(item.scorched);
                item.applied=true;
                ashenSceneryItems[i]=item;
            }else allDone=false;
        }
        if(allDone&&progress>=.999f)ashenLandscapeComplete=true;
    }

    Mesh EnsureAshenQuad(){
        if(ashenQuadMesh)return ashenQuadMesh;
        ashenQuadMesh=new Mesh{name="AshenQuad"};
        ashenQuadMesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(.5f,0,-.5f),new Vector3(.5f,0,.5f),new Vector3(-.5f,0,.5f)};
        ashenQuadMesh.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};
        ashenQuadMesh.triangles=new[]{0,2,1,0,3,2};
        ashenQuadMesh.RecalculateNormals();
        return ashenQuadMesh;
    }

    LineRenderer CreateAshenLine(string name,Transform parent,int count,bool loop){
        var lr=new GameObject(name).AddComponent<LineRenderer>();
        lr.transform.SetParent(parent,false);
        lr.sharedMaterial=ashenRingMat;
        lr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows=false;
        lr.loop=loop;
        lr.positionCount=count;
        lr.enabled=false;
        return lr;
    }

    LineRenderer CreateAshenRing(string name,int count)=>CreateAshenLine(name,ashenActors.transform,count,true);

    static void DrawAshenRing(LineRenderer lr,Vector3 center,float radius,float width,Color color){
        if(!lr)return;
        lr.enabled=color.a>.01f&&radius>.05f;
        if(!lr.enabled)return;
        lr.startWidth=lr.endWidth=width;
        lr.startColor=lr.endColor=color;
        int n=lr.positionCount;
        for(int i=0;i<n;i++){
            float a=i*(Mathf.PI*2f/n);
            lr.SetPosition(i,center+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));
        }
    }

    static void DrawAshenTiltedRing(LineRenderer lr,Vector3 center,float radius,float width,Color color,Quaternion rot){
        if(!lr)return;
        lr.enabled=color.a>.01f&&radius>.05f;
        if(!lr.enabled)return;
        lr.startWidth=lr.endWidth=width;
        lr.startColor=lr.endColor=color;
        int n=lr.positionCount;
        for(int i=0;i<n;i++){
            float a=i*(Mathf.PI*2f/n);
            Vector3 local=new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
            lr.SetPosition(i,center+rot*local);
        }
    }

    void BuildAshenDome(){
        if(ashenDomeObj||!ashenScene)return;
        const int segs=24, rings=10;
        const float radius=11.4f;
        var verts=new List<Vector3>();
        var cols=new List<Color>();
        var tris=new List<int>();
        for(int r=0;r<=rings;r++){
            float phi=(r/(float)rings)*(Mathf.PI*.5f);
            float y=Mathf.Sin(phi)*radius*.88f;
            float rad=Mathf.Cos(phi)*radius;
            float rimAlpha=Mathf.Lerp(.42f,.10f,r/(float)rings);
            var col=Color.Lerp(new Color(1f,.54f,.12f,rimAlpha),new Color(1f,.82f,.36f,rimAlpha),r/(float)rings);
            for(int s=0;s<=segs;s++){
                float theta=(s/(float)segs)*Mathf.PI*2f;
                verts.Add(new Vector3(Mathf.Cos(theta)*rad,y,Mathf.Sin(theta)*rad));
                cols.Add(col);
            }
        }
        int stride=segs+1;
        for(int r=0;r<rings;r++){
            for(int s=0;s<segs;s++){
                int a=r*stride+s, b=a+stride;
                tris.Add(a);tris.Add(b);tris.Add(a+1);
                tris.Add(a+1);tris.Add(b);tris.Add(b+1);
            }
        }
        ashenDomeMesh=new Mesh{name="AshenDomeMesh"};
        ashenDomeMesh.SetVertices(verts);
        ashenDomeMesh.SetColors(cols);
        ashenDomeMesh.SetTriangles(tris,0);
        ashenDomeMesh.RecalculateNormals();

        ashenDomeMat=new Material(Shader.Find("Sprites/Default")??shellMaterial.shader){renderQueue=3055};
        ashenDomeObj=new GameObject("AshenCastleDome");
        ashenDomeObj.transform.SetParent(ashenScene.transform,false);
        ashenDomeObj.transform.position=World(HumanMatch.CastlePosition(1))+Vector3.up*.12f;
        ashenDomeObj.AddComponent<MeshFilter>().sharedMesh=ashenDomeMesh;
        var mr=ashenDomeObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial=ashenDomeMat;
        mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows=false;
        ashenDomeObj.SetActive(false);

        for(int i=0;i<2;i++)ashenDomeHoops[i]=CreateAshenLine("AshenDomeHoop "+i,ashenScene.transform,40,true);
    }

    PcModel SpawnAshenIntroActor(int row,Vector3 pos,float scale,float yaw=270f){
        var prefab=BlackHandArt.Fighter(row,1,LocalLegion);
        if(!prefab)return null;
        var go=Instantiate(prefab,ashenActors.transform);
        go.SetActive(true);
        go.transform.position=pos;
        go.transform.rotation=Quaternion.Euler(0,yaw,0);
        go.transform.localScale*=scale;
        foreach(var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))smr.updateWhenOffscreen=true;
        var pm=go.GetComponent<PcModel>();
        if(pm)pm.Play("Stand",1,1);
        return pm;
    }

    void PrepareAshenAtmosphere(){
        if(ashenScene)return;
        PrepareAshenLandscape();
        ashenScene=new GameObject(AshenTitle);
        ashenScene.transform.SetParent(visuals.transform,false);
        var sprShader=Shader.Find("Sprites/Default")??shellMaterial.shader;
        if(!ashenRingMat)ashenRingMat=new Material(sprShader){renderQueue=3045};
        if(!ashenEmberTex)ashenEmberTex=MakeAshenEmberTexture();
        if(!ashenFlakeTex)ashenFlakeTex=MakeAshenFlakeTexture();
        if(!ashenRuneDiscTex)ashenRuneDiscTex=MakeAshenRuneDiscTexture();
        if(!ashenOrbTex)ashenOrbTex=MakeAshenOrbTexture();
        if(!ashenEmberMat)ashenEmberMat=new Material(sprShader){mainTexture=ashenEmberTex,renderQueue=3060};
        if(!ashenFlakeMat)ashenFlakeMat=new Material(sprShader){mainTexture=ashenFlakeTex,renderQueue=3058};

        if(!ashenLighting){
            ashenOrigAmbient=RenderSettings.ambientLight;
            ashenSun=FindAnyObjectByType<Light>();
            if(ashenSun){ashenOrigSunColor=ashenSun.color;ashenOrigSunIntensity=ashenSun.intensity;}
            RenderSettings.ambientLight=Color.Lerp(ashenOrigAmbient,new Color(.38f,.21f,.14f),.52f);
            if(ashenSun){
                ashenSun.color=Color.Lerp(ashenOrigSunColor,new Color(1f,.68f,.44f),.52f);
                ashenSun.intensity=ashenOrigSunIntensity*.90f;
            }
            ashenLighting=true;
        }

        // Smooth fade-in / fade-out gradient (prevents popping & flickering!)
        var smoothFade=new Gradient();
        smoothFade.SetKeys(
            new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
            new[]{new GradientAlphaKey(0f,0f),new GradientAlphaKey(1f,.18f),new GradientAlphaKey(.9f,.75f),new GradientAlphaKey(0f,1f)}
        );

        // 1. Soft glowing rising embers around Ash Seal Castle
        var psGo=new GameObject("AshenEmbers");
        psGo.transform.SetParent(ashenScene.transform,false);
        psGo.transform.position=World(HumanMatch.CastlePosition(1))+Vector3.up*1.2f;
        ashenSparks=psGo.AddComponent<ParticleSystem>();
        var main=ashenSparks.main;
        main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(3.2f,4.8f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(1.4f,2.6f);
        main.startSize=new ParticleSystem.MinMaxCurve(.35f,.75f);
        main.startColor=new ParticleSystem.MinMaxGradient(new Color(1f,.64f,.24f,.85f),new Color(1f,.34f,.10f,.70f));
        main.gravityModifier=-.14f;main.maxParticles=Application.isMobilePlatform?55:110;
        var em=ashenSparks.emission;em.rateOverTime=Application.isMobilePlatform?12:22;
        var sh=ashenSparks.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(28,2,24);
        var colLife=ashenSparks.colorOverLifetime;colLife.enabled=true;colLife.color=smoothFade;
        var szLife=ashenSparks.sizeOverLifetime;szLife.enabled=true;
        szLife.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0f,.6f,1f,.15f));
        ashenSparks.GetComponent<ParticleSystemRenderer>().sharedMaterial=ashenEmberMat;
        ashenSparks.Play();

        // 2. Soft organic ash flakes drifting smoothly across the entire battlefield
        var ashGo=new GameObject("AshenSkyFall");
        ashGo.transform.SetParent(ashenScene.transform,false);
        ashGo.transform.position=new Vector3(0,26f,0);
        ashenAshFall=ashGo.AddComponent<ParticleSystem>();
        var am=ashenAshFall.main;
        am.loop=true;am.startLifetime=new ParticleSystem.MinMaxCurve(6.0f,8.5f);
        am.startSpeed=.4f;
        am.startSize=new ParticleSystem.MinMaxCurve(.36f,.82f);
        am.startRotation=new ParticleSystem.MinMaxCurve(0f,Mathf.PI*2f);
        am.startColor=new ParticleSystem.MinMaxGradient(new Color(.82f,.76f,.72f,.52f),new Color(1f,.62f,.30f,.58f));
        am.gravityModifier=.06f;am.maxParticles=Application.isMobilePlatform?110:220;
        var aem=ashenAshFall.emission;aem.rateOverTime=Application.isMobilePlatform?20:36;
        var ashSh=ashenAshFall.shape;ashSh.shapeType=ParticleSystemShapeType.Box;ashSh.scale=new Vector3(340,6,120);
        var vel=ashenAshFall.velocityOverLifetime;vel.enabled=true;vel.x=-2.4f;vel.y=-2.6f;vel.z=.35f;
        var rot=ashenAshFall.rotationOverLifetime;rot.enabled=true;rot.z=new ParticleSystem.MinMaxCurve(-.9f,.9f);
        var ashFade=ashenAshFall.colorOverLifetime;ashFade.enabled=true;ashFade.color=smoothFade;
        ashenAshFall.GetComponent<ParticleSystemRenderer>().sharedMaterial=ashenFlakeMat;
        ashenAshFall.Play();

        // 3. Three Seal Altars in front of Boss Castle + 3D Dome
        for(int i=0;i<3;i++){
            ashenAltarRings[i]=CreateAshenLine("AshenAltarRing "+i,ashenScene.transform,32,true);
            ashenAltarBeams[i]=CreateAshenLine("AshenAltarBeam "+i,ashenScene.transform,2,false);
        }
        BuildAshenDome();
    }

    void BeginAshenIntro(){
        PrepareAshenAtmosphere();
        ashenIntro=true;ashenIntroAge=0;ashenIntroRoared=false;
        ashenActors=new GameObject("Пепельный Суд Интро");
        ashenActors.transform.SetParent(ashenScene.transform,false);
        Vector2 castle=HumanMatch.CastlePosition(1);
        Vector3 center=World(castle+Vector2.left*7.5f);
        ashenIntroHydra=SpawnAshenIntroActor(8,center+Vector3.up*7.8f,1.95f,270f);
        ashenIntroFire=SpawnAshenIntroActor(13,World(castle+new Vector2(-11f,4.8f)),1.25f,260f);
        ashenIntroCurse=SpawnAshenIntroActor(14,World(castle+new Vector2(-11f,-4.8f)),1.25f,280f);
        ashenRings=new LineRenderer[3];
        for(int i=0;i<3;i++)ashenRings[i]=CreateAshenRing("Печать "+(i+1),36);
        ashenShockwave=CreateAshenRing("Волна Пепла",48);
        controls.InputBlocked=true;
        controls.GameplayViewport(false);
        UpdateAshenIntro(false);
    }

    void UpdateAshenIntro(bool advance=true){
        if(advance)ashenIntroAge+=Mathf.Min(.08f,Time.unscaledDeltaTime);
        float t=ashenIntroAge;
        Vector2 castle=HumanMatch.CastlePosition(1);
        Vector3 castlePos=World(castle);
        Vector3 focus=World(castle+Vector2.left*7.5f);
        if(ashenIntroHydra){
            float hover=Mathf.Sin(t*2.1f)*.45f;
            float descend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,AshenIntroRoar,t));
            ashenIntroHydra.transform.position=focus+Vector3.up*(Mathf.Lerp(15.5f,7.8f,descend)+hover);
        }
        if(!ashenIntroRoared&&t>=AshenIntroRoar){
            ashenIntroRoared=true;
            if(ashenIntroHydra)ashenIntroHydra.Play("Attack",1,1);
            if(ashenIntroFire)ashenIntroFire.Play("Attack",1,1);
            if(ashenIntroCurse)ashenIntroCurse.Play("Attack",1,1);
        }
        // Smooth per-pixel radial ash wave expanding outward right when actors shift into Attack pose!
        float ashFront=Mathf.SmoothStep(0,1,Mathf.InverseLerp(AshenIntroRoar,AshenIntroDuration-.7f,t));
        SetAshenFront(ashFront);

        if(t>=AshenIntroRoar&&t<AshenIntroRoar+1.4f){
            float p=(t-AshenIntroRoar)/1.4f;
            DrawAshenRing(ashenShockwave,focus+Vector3.up*.42f,Mathf.Lerp(2f,28f,p),Mathf.Lerp(.55f,.12f,p),
                new Color(1f,.54f,.14f,(1-p)*.88f));
        }else if(ashenShockwave)ashenShockwave.enabled=false;

        if(ashenRings!=null){
            float pulse=.5f+.5f*Mathf.Sin(t*2.8f);
            float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(AshenIntroRoar,AshenIntroSeals,t))*.78f;
            Color[] colors={new Color(.32f,.92f,.36f,alpha),new Color(1f,.42f,.12f,alpha),new Color(.76f,.36f,1f,alpha)};
            Vector3[] pts={World(castle+new Vector2(-11f,4.8f)),focus,World(castle+new Vector2(-11f,-4.8f))};
            for(int i=0;i<3;i++)DrawAshenRing(ashenRings[i],pts[i]+Vector3.up*.36f,3.2f+pulse*.35f,.18f,colors[i]);
        }

        if(t<AshenIntroFly){
            float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,AshenIntroRoar,t));
            float orbit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(AshenIntroRoar,AshenIntroFly,t));
            float shake=t>=AshenIntroRoar&&t<AshenIntroRoar+.55f?Mathf.Sin((t-AshenIntroRoar)*44)*(1-(t-AshenIntroRoar)/.55f)*.18f:0;
            FrameWinterCamera(Vector3.Lerp(castlePos+Vector3.up*3,focus+Vector3.up*3.5f,approach)+Vector3.up*shake,
                Mathf.Lerp(52,25,approach)+5*orbit,Mathf.Lerp(42,20,approach)-14*orbit,Mathf.Lerp(32,21,approach)+7*orbit);
        }else{
            float fly=Mathf.SmoothStep(0,1,Mathf.InverseLerp(AshenIntroFly,AshenIntroDuration,t));
            FrameWinterCamera(Vector3.Lerp(focus+Vector3.up*2,World(match.Builders[0].position),fly),
                30+46*Mathf.Sin(fly*Mathf.PI)+12*fly,6*(1-fly),28+32*fly);
        }
        if(t>=AshenIntroDuration||advance&&Input.GetKeyDown(KeyCode.Escape))EndAshenIntro();
    }

    void EndAshenIntro(){
        ashenIntro=false;
        SetAshenFront(1f);
        if(ashenActors){ashenActors.SetActive(false);Destroy(ashenActors);}
        ashenActors=null;ashenIntroHydra=ashenIntroFire=ashenIntroCurse=null;
        ashenRings=null;ashenShockwave=null;
        accumulator=0;
        controls.InputBlocked=false;
        controls.GameplayViewport(true);
        FocusOpeningBuilder();
        UpdateFog(true);
        ApplyFogViews();
    }

    void DrawAshenIntro(){
        float flash=ashenIntroAge>=AshenIntroRoar&&ashenIntroAge<AshenIntroRoar+.28f
            ?1-(ashenIntroAge-AshenIntroRoar)/.28f:0;
        if(flash>0)Fill(new Rect(0,0,1280,720),new Color(1f,.64f,.28f,.32f*flash));
        Fill(new Rect(0,0,1280,57),Color.black);
        Fill(new Rect(0,600,1280,120),Color.black);
        string line=ashenIntroAge<AshenIntroRoar?AshenTitle:
            ashenIntroAge<AshenIntroSeals?"Повелитель Пепла пробуждается":
            ashenIntroAge<AshenIntroFly?"Пепел накрывает поле боя":"Остановите Клан Пепельной Печати";
        FitBossText(new Rect(50,626,940,53),line,new GUIStyle(heading){normal={textColor=AshenEmber}},26);
        if(LobbyButton("ashen.skip",new Rect(1049,631,176,42),"Пропустить"))EndAshenIntro();
    }

    LineRenderer EnsureAshenBattleRing(int index){
        while(ashenBattleRings.Count<=index)
            ashenBattleRings.Add(CreateAshenLine("AshenBattleRing "+ashenBattleRings.Count,ashenScene.transform,40,true));
        return ashenBattleRings[index];
    }

    LineRenderer EnsureAshenBeam(int index){
        while(ashenBattleBeams.Count<=index)
            ashenBattleBeams.Add(CreateAshenLine("AshenBeam "+ashenBattleBeams.Count,ashenScene.transform,2,false));
        return ashenBattleBeams[index];
    }

    (MeshRenderer disc, Material mat) EnsureAshenRuneDisc(int index){
        while(ashenRuneDiscs.Count<=index){
            var go=new GameObject("AshenRuneDisc "+ashenRuneDiscs.Count);
            go.transform.SetParent(ashenScene.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=EnsureAshenQuad();
            var mr=go.AddComponent<MeshRenderer>();
            var mat=new Material(Shader.Find("Sprites/Default")??shellMaterial.shader){mainTexture=ashenRuneDiscTex,renderQueue=3035};
            mr.sharedMaterial=mat;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
            go.SetActive(false);
            ashenRuneDiscs.Add((mr,mat));
        }
        return ashenRuneDiscs[index];
    }

    (MeshRenderer orb, Material mat) EnsureAshenRuneOrb(int index){
        while(ashenRuneOrbs.Count<=index){
            var go=new GameObject("AshenRuneOrb "+ashenRuneOrbs.Count);
            go.transform.SetParent(ashenScene.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=EnsureAshenQuad();
            var mr=go.AddComponent<MeshRenderer>();
            var mat=new Material(Shader.Find("Sprites/Default")??shellMaterial.shader){mainTexture=ashenOrbTex,renderQueue=3052};
            mr.sharedMaterial=mat;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
            go.SetActive(false);
            ashenRuneOrbs.Add((mr,mat));
        }
        return ashenRuneOrbs[index];
    }

    static Color AshenSealColor(int seal,float alpha=1f)=>seal==0?new Color(.30f,.94f,.38f,alpha):
        seal==1?new Color(1f,.46f,.10f,alpha):new Color(.78f,.38f,1f,alpha);

    void UpdateAshenEffects(){
        if(match==null||!match.AshenActive||ashenIntro)return;
        if(!ashenScene)PrepareAshenAtmosphere();
        if(!ashenLandscapeComplete)SetAshenFront(1f);
        float now=match.Elapsed;
        float ut=Time.unscaledTime;

        // 1. Dynamic lighting (Phase 2 crimson dusk + active Seal elemental tint pulse)
        if(ashenLighting){
            bool phase2=match.AshenCastleLocked;
            Color targetAmb=Color.Lerp(ashenOrigAmbient,phase2?new Color(.44f,.15f,.10f):new Color(.38f,.21f,.14f),phase2?.68f:.52f);
            Color targetSun=Color.Lerp(ashenOrigSunColor,phase2?new Color(1f,.48f,.28f):new Color(1f,.68f,.44f),phase2?.65f:.52f);
            if(now<match.AshenBannerUntil){
                float sealPulse=Mathf.Clamp01((match.AshenBannerUntil-now)/1.2f)*.28f;
                Color sc=AshenSealColor(match.AshenBannerSeal,1f);
                targetAmb=Color.Lerp(targetAmb,sc,sealPulse);
                targetSun=Color.Lerp(targetSun,sc,sealPulse*.65f);
            }
            RenderSettings.ambientLight=Color.Lerp(RenderSettings.ambientLight,targetAmb,Mathf.Min(1,Time.unscaledDeltaTime*3f));
            if(ashenSun){
                ashenSun.color=Color.Lerp(ashenSun.color,targetSun,Mathf.Min(1,Time.unscaledDeltaTime*3f));
                ashenSun.intensity=ashenOrigSunIntensity*(phase2?.82f:.90f);
            }
        }
        if(ashenAshFall){
            var em=ashenAshFall.emission;
            em.rateOverTime=match.AshenCastleLocked?(Application.isMobilePlatform?34:64):(Application.isMobilePlatform?20:36);
        }

        // 2. Three Seal Altars in front of Boss Castle (calm smooth breathing, no strobing)
        Vector2 castle=HumanMatch.CastlePosition(1);
        Vector2[] altarPts={castle+new Vector2(-10.2f,5.2f),castle+new Vector2(-11.6f,0f),castle+new Vector2(-10.2f,-5.2f)};
        int nextSeal=match.AshenSealKind;
        for(int i=0;i<3;i++){
            bool active=i==nextSeal;
            float pulse=.5f+.5f*Mathf.Sin(ut*2.4f+i);
            Vector3 p=World(altarPts[i])+Vector3.up*.36f;
            Color c=AshenSealColor(i,active?.80f+.14f*pulse:.30f);
            DrawAshenRing(ashenAltarRings[i],p,active?2.3f+pulse*.22f:1.65f,active?.22f:.11f,c);
            var beam=ashenAltarBeams[i];
            if(beam){
                beam.enabled=active;
                if(active){
                    beam.startWidth=.50f+.15f*pulse;beam.endWidth=.05f;
                    beam.startColor=new Color(c.r,c.g,c.b,.55f);beam.endColor=new Color(c.r,c.g,c.b,0);
                    beam.SetPosition(0,p);beam.SetPosition(1,p+Vector3.up*(8f+1.5f*pulse));
                }
            }
        }

        // 3. Layered Magic Seal Impact Visuals (rotating ornate rune disc + contracting ring + descending glowing orb)
        int usedRings=0, usedBeams=0, usedDiscs=0, usedOrbs=0;
        Quaternion camFace=Camera.main?Camera.main.transform.rotation*Quaternion.Euler(90,0,0):Quaternion.Euler(90,0,0);

        foreach(var r in match.AshenRunes){
            float left=Mathf.Clamp(r.due-now,0f,2f);
            float frac=1f-left/2f;
            float easeIn=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(frac*4f));
            Vector3 center=World(r.point);
            Color baseCol=AshenSealColor(r.seal,1f);
            Color brightCol=Color.Lerp(baseCol,Color.white,.42f);

            // Rotating ornate rune ground decal
            var d=EnsureAshenRuneDisc(usedDiscs++);
            d.disc.gameObject.SetActive(true);
            d.disc.transform.position=center+Vector3.up*.32f;
            d.disc.transform.rotation=Quaternion.Euler(0f,ut*(r.seal==1?-42f:38f),0f);
            d.disc.transform.localScale=Vector3.one*(r.radius*2f*(.94f+.06f*easeIn));
            d.mat.color=new Color(baseCol.r,baseCol.g,baseCol.b,.88f*easeIn);

            // Contracting lock-on ring converging cleanly to the impact point
            DrawAshenRing(EnsureAshenBattleRing(usedRings++),center+Vector3.up*.42f,
                Mathf.Lerp(r.radius*.96f,.45f,frac),.28f,new Color(brightCol.r,brightCol.g,brightCol.b,.95f*easeIn));

            // Soft energy descent beam + glowing falling Seal orb
            float orbY=Mathf.Lerp(23f,.65f,frac*frac);
            var beam=EnsureAshenBeam(usedBeams++);
            beam.enabled=true;
            beam.startWidth=Mathf.Lerp(.35f,1.05f,frac);beam.endWidth=.08f;
            beam.startColor=new Color(brightCol.r,brightCol.g,brightCol.b,.55f*easeIn);
            beam.endColor=new Color(baseCol.r,baseCol.g,baseCol.b,0f);
            beam.SetPosition(0,center+Vector3.up*.42f);
            beam.SetPosition(1,center+Vector3.up*(orbY+5f));

            var orb=EnsureAshenRuneOrb(usedOrbs++);
            orb.orb.gameObject.SetActive(true);
            orb.orb.transform.position=center+Vector3.up*orbY;
            orb.orb.transform.rotation=camFace;
            float orbSize=Mathf.Lerp(2.4f,4.6f,frac);
            orb.orb.transform.localScale=Vector3.one*orbSize;
            orb.mat.color=new Color(brightCol.r,brightCol.g,brightCol.b,.95f);
        }

        // Burning Ash Zones (calm warm glowing ground disc + ember ring, zero flicker)
        foreach(var f in match.AshenFires){
            float pulse=.5f+.5f*Mathf.Sin(ut*2.6f);
            float fade=Mathf.Clamp01(f.left/.8f);
            Vector3 center=World(f.point);
            var d=EnsureAshenRuneDisc(usedDiscs++);
            d.disc.gameObject.SetActive(true);
            d.disc.transform.position=center+Vector3.up*.28f;
            d.disc.transform.rotation=Quaternion.Euler(0f,ut*18f,0f);
            d.disc.transform.localScale=Vector3.one*(f.radius*2f);
            d.mat.color=new Color(1f,.40f,.08f,(.52f+.14f*pulse)*fade);

            DrawAshenRing(EnsureAshenBattleRing(usedRings++),center+Vector3.up*.38f,
                f.radius*(.94f+.04f*pulse),.22f,new Color(1f,.68f,.18f,.78f*fade));
        }

        for(int i=usedRings;i<ashenBattleRings.Count;i++)if(ashenBattleRings[i])ashenBattleRings[i].enabled=false;
        for(int i=usedBeams;i<ashenBattleBeams.Count;i++)if(ashenBattleBeams[i])ashenBattleBeams[i].enabled=false;
        for(int i=usedDiscs;i<ashenRuneDiscs.Count;i++)if(ashenRuneDiscs[i].disc)ashenRuneDiscs[i].disc.gameObject.SetActive(false);
        for(int i=usedOrbs;i<ashenRuneOrbs.Count;i++)if(ashenRuneOrbs[i].orb)ashenRuneOrbs[i].orb.gameObject.SetActive(false);

        // 4. 3D Ashen Castle Dome (Phase 2) & Crimson Shield Ring (Marshal alive)
        if(!ashenCastleRing)ashenCastleRing=CreateAshenLine("AshenCastleShield",ashenScene.transform,48,true);
        Vector3 castleWorld=World(castle);
        bool locked=match.AshenCastleLocked;
        if(ashenDomeObj){
            ashenDomeObj.SetActive(locked);
            if(locked){
                float pulse=.5f+.5f*Mathf.Sin(ut*2.4f);
                ashenDomeObj.transform.localScale=Vector3.one*(1f+.02f*pulse);
                DrawAshenTiltedRing(ashenDomeHoops[0],castleWorld+Vector3.up*4.2f,10.6f,.26f,
                    new Color(1f,.74f,.24f,.85f),Quaternion.Euler(24f,ut*32f,14f));
                DrawAshenTiltedRing(ashenDomeHoops[1],castleWorld+Vector3.up*4.2f,10.6f,.22f,
                    new Color(1f,.42f,.10f,.78f),Quaternion.Euler(-28f,-ut*26f,18f));
            }else{
                for(int i=0;i<2;i++)if(ashenDomeHoops[i])ashenDomeHoops[i].enabled=false;
            }
        }
        if(locked||match.AshenMarshalAlive){
            float pulse=.5f+.5f*Mathf.Sin(ut*2.6f);
            Color c=locked?new Color(1f,.62f,.16f,.76f+.16f*pulse):new Color(.94f,.26f,.14f,.68f+.16f*pulse);
            DrawAshenRing(ashenCastleRing,castleWorld+Vector3.up*.44f,11.4f+pulse*.25f,.34f,c);
        }else if(ashenCastleRing)ashenCastleRing.enabled=false;
    }

    void DrawAshenHud(){
        var box=AshenHud;
        Fill(box,new Color(.055f,.024f,.018f,.95f));
        Border(box,match.AshenCastleLocked?AshenEmber:new Color(.76f,.44f,.18f,.92f),1);
        var port=new Rect(box.x+10,box.y+18,70,70);
        AtlasTile(port,false,false);
        string iconKey=match.AshenMarshalAlive&&!match.AshenCastleLocked?"bU02":"bU08";
        var portrait=BlackHandUi.Fighter(iconKey,true);
        if(portrait)GUI.DrawTexture(new Rect(port.x+4,port.y+4,62,62),portrait,ScaleMode.ScaleToFit);

        ashenTitleStyle??=new GUIStyle(heading){alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
        ashenClockStyle??=new GUIStyle(heading){alignment=TextAnchor.MiddleRight,padding=new RectOffset()};
        ashenTitleStyle.normal.textColor=match.AshenCastleLocked?AshenGold:AshenEmber;
        ashenClockStyle.normal.textColor=AshenGold;

        float tx=box.x+90, tw=box.width-102;
        string header=match.ExpertTrial?"Пепельный Суд · Эксперт":AshenTitle;
        FitBossText(new Rect(tx,box.y+10,tw-68,28),header,ashenTitleStyle,20);
        string clock=TimeSpan.FromSeconds(Mathf.CeilToInt(match.AshenSealIn)).ToString(@"mm\:ss");
        FitBossText(new Rect(box.xMax-78,box.y+10,66,28),clock,ashenClockStyle,20);

        string sealName=match.AshenSealKind==0?"Печать Яда":match.AshenSealKind==1?"Печать Огня":"Печать Проклятия";
        string phase, detail;
        float progress;
        Color barColor;
        if(match.AshenCastleLocked&&match.AshenBoss!=null&&match.AshenBoss.hp>0){
            var b=match.AshenBoss;
            phase="Повелитель Пепла · Купол активен";
            detail=$"{Mathf.CeilToInt(b.hp)} / {Mathf.CeilToInt(b.maxHp)} HP · {sealName}";
            progress=Mathf.Clamp01(b.hp/Mathf.Max(1,b.maxHp));
            barColor=AshenEmber;
        }else if(match.AshenMarshalAlive&&match.AshenMarshal!=null){
            var m=match.AshenMarshal;
            phase="Чёрный Маршал · Замок −60% урона";
            detail=$"{Mathf.CeilToInt(m.hp)} / {Mathf.CeilToInt(m.maxHp)} HP · {sealName}";
            progress=Mathf.Clamp01(m.hp/Mathf.Max(1,m.maxHp));
            barColor=new Color(.92f,.34f,.14f);
        }else{
            phase=$"Следующая: {sealName}";
            detail=match.ExpertTrial?"Замок "+Mathf.CeilToInt(Mathf.Max(0,match.CastleHp[1]))+" HP · Маршал на 75%":"Замок "+Mathf.CeilToInt(Mathf.Max(0,match.CastleHp[1]))+" HP · Босс на 50%";
            float cycle=match.Elapsed<55f?55f:match.ExpertTrial?(match.AshenCastleLocked?24f:30f):38f;
            progress=1f-Mathf.Clamp01(match.AshenSealIn/cycle);
            barColor=AshenSealColor(match.AshenSealKind,1f);
        }
        FitBossText(new Rect(tx,box.y+41,tw,22),phase,small,15);
        var gauge=new Rect(tx,box.y+67,tw,6);
        Fill(gauge,new Color(.20f,.10f,.07f,.95f));
        Fill(new Rect(gauge.x,gauge.y,gauge.width*progress,gauge.height),barColor);
        FitBossText(new Rect(tx,box.y+78,tw,22),detail,small,13);

        if(match.Elapsed<match.AshenBannerUntil&&!string.IsNullOrEmpty(match.AshenBannerTitle)){
            float fade=Mathf.Clamp01((match.AshenBannerUntil-match.Elapsed)/.6f);
            var prevCol=GUI.color;
            GUI.color=new Color(1,1,1,fade);
            var toast=new Rect(365,148,550,62);
            Fill(toast,new Color(.05f,.022f,.016f,.93f));
            Color sc=AshenSealColor(match.AshenBannerSeal,.95f);
            Border(toast,sc,2);
            var titleSt=new GUIStyle(heading){alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),normal={textColor=sc}};
            var subSt=new GUIStyle(small){alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),normal={textColor=Color.white}};
            FitBossText(new Rect(toast.x+14,toast.y+6,toast.width-28,26),match.AshenBannerTitle,titleSt,20);
            FitBossText(new Rect(toast.x+14,toast.y+34,toast.width-28,22),match.AshenBannerDetail??"",subSt,14);
            GUI.color=prevCol;
        }
    }

    void ClearAshenTrial(){
        foreach(var pair in ashenGroundOriginal)if(pair.Key)pair.Key.sharedMaterial=pair.Value;
        foreach(var mat in ashenGroundMaterials.Values)if(mat)Destroy(mat);
        ashenGroundOriginal.Clear();ashenGroundMaterials.Clear();

        for(int i=0;i<ashenSceneryItems.Count;i++){
            var item=ashenSceneryItems[i];
            if(item.applied&&item.renderer)item.renderer.SetPropertyBlock(item.original);
        }
        ashenSceneryItems.Clear();
        foreach(var tex in ashenSceneryTextures.Values)if(tex)Destroy(tex);
        ashenSceneryTextures.Clear();
        ashenLandscapeReady=ashenLandscapeComplete=false;

        if(ashenLighting){
            RenderSettings.ambientLight=ashenOrigAmbient;
            if(ashenSun){ashenSun.color=ashenOrigSunColor;ashenSun.intensity=ashenOrigSunIntensity;}
            ashenLighting=false;
        }
        foreach(var entry in ashenRuneDiscs)if(entry.mat)Destroy(entry.mat);
        foreach(var entry in ashenRuneOrbs)if(entry.mat)Destroy(entry.mat);
        ashenRuneDiscs.Clear();ashenRuneOrbs.Clear();

        if(ashenScene){ashenScene.SetActive(false);Destroy(ashenScene);}
        if(ashenDomeMesh)Destroy(ashenDomeMesh);
        if(ashenQuadMesh)Destroy(ashenQuadMesh);
        if(ashenDomeMat)Destroy(ashenDomeMat);
        if(ashenRingMat)Destroy(ashenRingMat);
        if(ashenEmberMat)Destroy(ashenEmberMat);
        if(ashenFlakeMat)Destroy(ashenFlakeMat);
        if(ashenEmberTex)Destroy(ashenEmberTex);
        if(ashenFlakeTex)Destroy(ashenFlakeTex);
        if(ashenRuneDiscTex)Destroy(ashenRuneDiscTex);
        if(ashenOrbTex)Destroy(ashenOrbTex);
        if(ashenGroundTileTex)Destroy(ashenGroundTileTex);
        ashenScene=null;ashenActors=null;ashenDomeObj=null;
        ashenDomeMesh=null;ashenQuadMesh=null;ashenDomeMat=null;ashenRingMat=null;ashenEmberMat=null;ashenFlakeMat=null;
        ashenEmberTex=null;ashenFlakeTex=null;ashenRuneDiscTex=null;ashenOrbTex=null;ashenGroundTileTex=null;
        ashenSparks=null;ashenAshFall=null;
        ashenIntroHydra=ashenIntroFire=ashenIntroCurse=null;
        ashenRings=null;ashenShockwave=null;ashenCastleRing=null;
        Array.Clear(ashenDomeHoops,0,ashenDomeHoops.Length);
        Array.Clear(ashenAltarRings,0,ashenAltarRings.Length);
        Array.Clear(ashenAltarBeams,0,ashenAltarBeams.Length);
        ashenBattleRings.Clear();ashenBattleBeams.Clear();
        ashenIntro=false;ashenIntroRoared=false;
    }
}
}
