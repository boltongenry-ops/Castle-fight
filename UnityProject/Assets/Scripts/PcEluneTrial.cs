using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace CastleFight {
public sealed partial class PcGame {
    const string EluneTitle="Раскол Серебряной Луны";
    const float EluneIntroDuration=14.5f;
    static readonly Rect EluneHud=new Rect(218,29,432,112);
    bool moonScene,moonSplitScene,moonQueenScene,moonVersus,moonShotReleased,moonLighting;
    float moonSceneAge,moonEclipse;
    float moonNextViewSweep;
    string moonRemoteTransition;
    GameObject moonStage,moonActors,moonBody,moonUmbra,moonArrow;
    PcModel moonRanger;
    readonly List<Transform> moonShards=new List<Transform>();
    readonly List<Mesh> moonMeshes=new List<Mesh>();
    readonly Dictionary<int,PcModel> moonImages=new Dictionary<int,PcModel>();
    readonly Dictionary<int,int> moonImageKinds=new Dictionary<int,int>();
    readonly Dictionary<Material,Material> moonImageMaterials=new Dictionary<Material,Material>();
    readonly HashSet<int> moonVisible=new HashSet<int>();
    readonly List<int> moonExpired=new List<int>();
    readonly List<(MeshRenderer renderer,Material original)> moonGround=new List<(MeshRenderer,Material)>();
    readonly List<Material> moonGroundMaterials=new List<Material>();
    static readonly string[] MoonAtlasKeys={"e001-0","e003-0","e003-2","n01Z-0","n020-1","e007-0","e007-1","e00J-0","e00B-0","e002-0","e000-0","e004-0"};
    readonly Dictionary<string,Texture2D> moonAtlases=new Dictionary<string,Texture2D>();
    readonly Dictionary<(Material,string),Material> moonSilverMaterials=new Dictionary<(Material,string),Material>();
    readonly HashSet<PcModel> moonStyled=new HashSet<PcModel>();
    Texture2D moonPainting,moonDisk;
    Material moonSurface,moonBlack,moonTrailMaterial;
    Shader moonUnitShader,moonEchoShader,moonDiskShader,moonGroundShader,astralShader;
    bool lunarShadersBusy;
    readonly Dictionary<PcModel,Material[][]> astralOriginals=new Dictionary<PcModel,Material[][]>();
    readonly Dictionary<Material,Material> astralMaterials=new Dictionary<Material,Material>();
    LineRenderer moonArrowTrail,moonCorona,moonCrack;
    readonly LineRenderer[] moonLanes=new LineRenderer[2];
    AudioSource moonAudio;
    AudioClip moonRumble;
    Color moonAmbient,moonSunColor;
    Light moonSun;
    float moonSunIntensity;
    Vector3 moonLocation,moonRangerPoint,moonReturnFrom;
    Quaternion moonReturnRotation;
    float moonFov,moonFar;
    CameraClearFlags moonClear;
    Color moonBackground;
    readonly Color moonSilver=new Color(.62f,.70f,1);
    Vector3 MoonPosition=>moonLocation;

    internal static JObject EluneDefinition()=>new JObject{
        ["id"]=HumanMatch.EluneTrial,["title"]=EluneTitle,["opponent"]="Night Elfs",
        ["summary"]="Затмение, лунные щиты и теневые залпы.",
        ["description"]="Армия босса имеет +35% здоровья, +20% урона оружия и +3 брони. Эльфы получают лунный щит на 24% здоровья. Через 6 с без урона щит восстанавливается за 8 с. Каждый боец имеет теневое отражение: повтор залпа через 0,35 с наносит 45% урона оружия. Ассасинки сильнее бьют раненых из тени. Полосы лунного света усиливают эльфов, ваших бойцов опутывают корни. На половине здоровья замка луна раскалывается и начинается звездопад. Зоны попаданий видны за 2 секунды.",
        ["start_gold"]=500,["opponent_start_gold"]=500,["opponent_castle_hp"]=18000,
        ["difficulty"]=2,["reward"]=0,["xp"]=0
    };
    internal static JObject EluneExpertDefinition(){
        var row=ExpertDefinition(EluneDefinition(),"Расколотая луна. Последняя охота Следопытки.",
            "Армия босса имеет +50% здоровья, +30% урона оружия и +4 брони. Лунные щиты поглощают 30% здоровья, теневые залпы наносят 55% урона. Звездопад поражает до трёх областей за волну. Следопытка каждые 12 с опутывает троих врагов и вызывает дополнительные удары луны. После падения замка выходит Следопытка с 12000 HP. Её отражение повторяет залпы. Победите её и разрушьте замок. На Следопытку не действует спасительный взрыв.");
        row["opponent_castle_hp"]=24000;
        return row;
    }

    Texture2D MoonTexture(string key,bool mipmaps=false){
        var text=Resources.Load<TextAsset>("EluneBattle/"+key);
        byte[] bytes=text?text.bytes:null;
        if(text)Resources.UnloadAsset(text);
        if(bytes==null&&!Application.isMobilePlatform){
            var path=MobileContent.Media("Frontend/EluneBattle/"+key+".png");
            if(File.Exists(path))bytes=File.ReadAllBytes(path);
        }
        if(bytes==null)return null;
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,mipmaps){name=key,wrapMode=TextureWrapMode.Clamp};
        if(ImageConversion.LoadImage(texture,bytes,true))return texture;
        Destroy(texture);return null;
    }

    void DrawElunePainting(Rect rect){
        if(!moonPainting)moonPainting=MoonTexture("LastMoon");
        Fill(rect,new Color(.03f,.035f,.07f));
        if(moonPainting)GUI.DrawTexture(rect,moonPainting,ScaleMode.ScaleAndCrop);
    }

    Material MoonMaterial(Color color,Texture texture=null){
        var material=new Material(Shader.Find("Sprites/Default")){color=color};
        if(texture)material.mainTexture=texture;
        return material;
    }

    static string MoonAtlasFor(string raw,int slot)=>raw switch{
        "e001" when slot<2=>"e001-0",
        "e003" when slot<2=>"e003-0",
        "e003" when slot==3=>"e003-2",
        "n01Z" when slot!=2=>"n01Z-0",
        "n020" when slot>0=>"n020-1",
        "e007" when slot<2=>"e007-0",
        "e007" when slot<4=>"e007-1",
        "e00J" when slot<2=>"e00J-0",
        "e00B" when slot==0||slot==3=>"e00B-0",
        "e002" when slot<2=>"e002-0",
        "e000" when slot<2=>"e000-0",
        "e004" when slot==0||slot==2=>"e004-0",
        _=>null
    };

    void StyleMoonActor(PcModel view,bool huntress=false){
        if(!view||moonStyled.Contains(view)||!view.reforged&&(moonAtlases.Count<MoonAtlasKeys.Length||!moonUnitShader))return;
        moonStyled.Add(view);
        view.transform.localScale*=1.10f;
        if(view.reforged||view.raw=="e00A"){
            if(!DressTrialUnitPaint(view,huntress?"huntress":"elune"))view.SetEffectTint(new Color(.82f,.90f,1));
            return;
        }
        foreach(var skin in view.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var materials=skin.sharedMaterials;
            for(int i=0;i<materials.Length;i++){
                string key=MoonAtlasFor(view.raw,i);
                if(key==null||!materials[i]||!moonAtlases.TryGetValue(key,out var atlas)||!atlas)continue;
                var original=materials[i];
                if(!moonSilverMaterials.TryGetValue((original,key),out var material)){
                    material=new Material(original){name="Elune silver "+key,shader=moonUnitShader};
                    material.SetTexture("_MoonAtlas",atlas);
                    material.SetFloat("_Unlit",.18f);
                    moonSilverMaterials[(original,key)]=material;
                }
                materials[i]=material;
            }
            skin.sharedMaterials=materials;
        }
    }

    static Vector2 MoonSeed(int index){
        if(index<3){float angle=index*2.094f+.4f;return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*4.5f;}
        float a=(index-3)*.69813f+.12f;
        return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(11.2f+(index%3)*1.2f);
    }
    Mesh MoonFragment(int index){
        var polygon=Enumerable.Range(0,96).Select(i=>new Vector2(Mathf.Cos(i*Mathf.PI/48),Mathf.Sin(i*Mathf.PI/48))*16).ToList();
        var seed=MoonSeed(index);
        for(int j=0;j<12;j++){
            if(j==index)continue;
            var other=MoonSeed(j);var axis=other-seed;float bound=(other.sqrMagnitude-seed.sqrMagnitude)*.5f;
            var cut=new List<Vector2>();
            for(int i=0;i<polygon.Count;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];float da=Vector2.Dot(a,axis)-bound,db=Vector2.Dot(b,axis)-bound;
                if(da<=0)cut.Add(a);
                if((da<0)!=(db<0))cut.Add(Vector2.LerpUnclamped(a,b,da/(da-db)));
            }
            polygon=cut;
        }
        var mesh=new Mesh{name="Fractured lunar rock "+index};
        mesh.vertices=polygon.Select(v=>new Vector3(v.x,v.y,0)).ToArray();
        mesh.uv=polygon.Select(v=>v/32+Vector2.one*.5f).ToArray();
        mesh.triangles=Enumerable.Range(1,polygon.Count-2).SelectMany(i=>new[]{0,i,i+1}).ToArray();
        mesh.RecalculateBounds();moonMeshes.Add(mesh);return mesh;
    }

    Mesh MoonSlice(float start,float end){
        var mesh=new Mesh{name="Lunar surface shard"};
        var vertices=new List<Vector3>{Vector3.zero};
        var uv=new List<Vector2>{new Vector2(.5f,.5f)};
        var indices=new List<int>();
        int steps=Mathf.Max(12,Mathf.CeilToInt((end-start)*24));
        for(int i=0;i<=steps;i++){
            float angle=Mathf.Lerp(start,end,i/(float)steps);
            var point=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*16;
            vertices.Add(point);uv.Add(new Vector2(point.x/32+.5f,point.y/32+.5f));
            if(i>0)indices.AddRange(new[]{0,i,i+1});
        }
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
        mesh.RecalculateBounds();moonMeshes.Add(mesh);return mesh;
    }

    GameObject MoonMesh(string name,Mesh mesh,Material material,Transform parent){
        var obj=new GameObject(name);
        obj.transform.SetParent(parent,false);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        return obj;
    }

    LineRenderer MoonLine(string name,int count,bool loop,Transform parent,Material material){
        var line=new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(parent,false);line.sharedMaterial=material;
        line.useWorldSpace=true;line.positionCount=count;line.loop=loop;
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
        return line;
    }

    IEnumerator PrepareMoonResources(int generation){
        if(!moonDisk)moonDisk=MoonTexture("MoonDisk");
        foreach(string key in MoonAtlasKeys){
            if(!moonAtlases.ContainsKey(key))moonAtlases[key]=MoonTexture("Silver-"+key,true);
            yield return null;
        }
        yield return PrepareAstralVisuals();
        var shader=moonGroundShader;
        if(moonDiskShader)moonSurface.shader=moonDiskShader;
        if(moonRanger)StyleMoonActor(moonRanger,true);
        if(generation!=versusSerial||!shader||!shader.isSupported)yield break;
        foreach(Transform root in controls.sceneryRoot.transform.parent){
            if(!root.name.StartsWith("Terrain",StringComparison.Ordinal))continue;
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>()){
                if(!renderer.name.StartsWith("Ground ",StringComparison.Ordinal))continue;
                var original=renderer.sharedMaterial;
                if(!original||!original.mainTexture)continue;
                var material=new Material(original){shader=shader,renderQueue=original.renderQueue};
                material.SetFloat("_Layer",original.HasProperty("_Layer")?original.GetFloat("_Layer"):0);
                material.SetFloat("_MoonBlend",0);
                moonGround.Add((renderer,original));moonGroundMaterials.Add(material);
                renderer.sharedMaterial=material;
            }
        }
    }

    IEnumerator PrepareAstralVisuals(){
        while(lunarShadersBusy)yield return null;
        if(astralShader)yield break;
        lunarShadersBusy=true;
        moonGroundShader=Resources.Load<Shader>("EluneBattle/EluneGround");
        moonUnitShader=Resources.Load<Shader>("EluneBattle/EluneUnit");
        moonDiskShader=Resources.Load<Shader>("EluneBattle/EluneDisk");
        moonEchoShader=Resources.Load<Shader>("EluneBattle/EluneEcho");
        astralShader=Resources.Load<Shader>("EluneBattle/Astral");
        if(!astralShader&&!Application.isMobilePlatform){
            string path=MobileContent.Media("Frontend/EluneBattle/elune-ground.windows");
            if(File.Exists(path)){
                var request=AssetBundle.LoadFromFileAsync(path);yield return request;
                if(request.assetBundle){
                    var bundle=request.assetBundle;
                    moonGroundShader=bundle.LoadAsset<Shader>("EluneGround");
                    moonUnitShader=bundle.LoadAsset<Shader>("EluneUnit");
                    moonDiskShader=bundle.LoadAsset<Shader>("EluneDisk");
                    moonEchoShader=bundle.LoadAsset<Shader>("EluneEcho");
                    astralShader=bundle.LoadAsset<Shader>("Astral");bundle.Unload(false);
                }
            }
        }
        lunarShadersBusy=false;
    }

    void RenderAstralVisuals(){
        var veil=HumanFx.astral?HumanFx.astral:astralShader;
        if(match==null||!veil)return;
        foreach(var unit in match.Units){
            if(!units.TryGetValue(unit.id,out var view)||!view)continue;
            bool astral=unit.hp>0&&match.Ethereal(unit);
            if(!astral&&!astralOriginals.ContainsKey(view))continue;
            var skins=view.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(astral&&!astralOriginals.ContainsKey(view)){
                astralOriginals[view]=skins.Select(s=>s.sharedMaterials).ToArray();
                foreach(var skin in skins){
                    var slots=skin.sharedMaterials;
                    for(int i=0;i<slots.Length;i++){
                        var original=slots[i];if(!original)continue;
                        if(!astralMaterials.TryGetValue(original,out var material)){
                            material=new Material(original){shader=veil,renderQueue=-1,name="Astral "+original.name};
                            if(original.mainTexture)material.mainTexture=original.mainTexture;
                            astralMaterials[original]=material;
                        }
                        slots[i]=material;
                    }
                    skin.sharedMaterials=slots;
                }
            }else if(!astral&&astralOriginals.TryGetValue(view,out var original)){
                for(int i=0;i<skins.Length&&i<original.Length;i++)skins[i].sharedMaterials=original[i];
                astralOriginals.Remove(view);
            }
            if(astral&&!HasAuthoredHumanFx&&ShowUnitArt036(unit,view)){
                DrawPepeWarcraftFx("slow",view.transform.position,match.Elapsed+unit.id*.07f,Mathf.Clamp(view.ClassicHeight*.35f,.8f,1.7f),true);
            }
        }
        foreach(var view in astralOriginals.Keys.Where(view=>!view).ToArray())astralOriginals.Remove(view);
    }

    void ClearAstralVisuals(){
        foreach(var pair in astralOriginals)if(pair.Key){
            var skins=pair.Key.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for(int i=0;i<skins.Length&&i<pair.Value.Length;i++)skins[i].sharedMaterials=pair.Value[i];
        }
        astralOriginals.Clear();foreach(var material in astralMaterials.Values)Destroy(material);astralMaterials.Clear();
    }

    void PrepareMoonStage(){
        if(moonStage)return;
        moonStage=new GameObject(EluneTitle);moonStage.transform.SetParent(visuals.transform,false);
        moonActors=new GameObject("Moon ritual actors");moonActors.transform.SetParent(moonStage.transform,false);
        moonLocation=World(HumanMatch.CastlePosition(1))+new Vector3(-35,104,57);
        if(!moonDisk)moonDisk=MoonTexture("MoonDisk");
        moonSurface=MoonMaterial(Color.white,moonDisk);
        moonBlack=MoonMaterial(new Color(.006f,.008f,.018f,1));
        moonTrailMaterial=MoonMaterial(moonSilver);
        moonBody=new GameObject("Full moon");moonBody.transform.SetParent(moonStage.transform,false);
        moonBody.transform.position=MoonPosition;
        var stars=new Mesh{name="Distant lunar sky"};
        var starVertices=new List<Vector3>();var starIndices=new List<int>();
        var random=new System.Random(5186);
        for(int i=0;i<96;i++){
            float x=(float)(random.NextDouble()-.5)*110,y=(float)(random.NextDouble()-.5)*70;
            if(x*x+y*y<420)continue;
            float size=.035f+(float)random.NextDouble()*.055f;int start=starVertices.Count;
            starVertices.AddRange(new[]{new Vector3(x-size,y,3),new Vector3(x,y+size,3),new Vector3(x+size,y,3),new Vector3(x,y-size,3)});
            starIndices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
        }
        stars.SetVertices(starVertices);stars.SetTriangles(starIndices,0);stars.RecalculateBounds();moonMeshes.Add(stars);
        MoonMesh("Distant silver stars",stars,moonTrailMaterial,moonBody.transform);
        for(int i=0;i<12;i++){
            var part=MoonMesh("Moon shard "+i,MoonFragment(i),moonSurface,moonBody.transform);
            moonShards.Add(part.transform);
        }
        moonUmbra=MoonMesh("Eclipse shadow",MoonSlice(0,Mathf.PI*2),moonBlack,moonBody.transform);
        moonUmbra.transform.localScale=Vector3.one*.97f;
        moonCorona=MoonLine("Silver corona",97,true,moonStage.transform,moonTrailMaterial);
        moonCorona.startWidth=moonCorona.endWidth=.24f;
        moonCrack=MoonLine("Fracturing lunar crust",21,false,moonStage.transform,moonTrailMaterial);
        moonCrack.startWidth=moonCrack.endWidth=.25f;moonCrack.enabled=false;
        moonArrow=new GameObject("Arrow to the moon");moonArrow.transform.SetParent(moonStage.transform,false);
        var shaft=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Destroy(shaft.GetComponent<Collider>());
        shaft.transform.SetParent(moonArrow.transform,false);shaft.transform.localScale=new Vector3(.07f,1.1f,.07f);
        shaft.GetComponent<Renderer>().sharedMaterial=moonTrailMaterial;
        var head=GameObject.CreatePrimitive(PrimitiveType.Sphere);Destroy(head.GetComponent<Collider>());
        head.transform.SetParent(moonArrow.transform,false);head.transform.localPosition=Vector3.up*1.17f;
        head.transform.localScale=new Vector3(.23f,.55f,.16f);head.GetComponent<Renderer>().sharedMaterial=moonTrailMaterial;
        moonArrow.SetActive(false);
        moonArrowTrail=MoonLine("Silver arrow wake",24,false,moonStage.transform,moonTrailMaterial);
        moonArrowTrail.startWidth=.03f;moonArrowTrail.endWidth=.17f;moonArrowTrail.enabled=false;
        for(int i=0;i<2;i++){
            moonLanes[i]=MoonLine("Moving moonlight "+i,15,false,moonStage.transform,moonTrailMaterial);
            moonLanes[i].startWidth=moonLanes[i].endWidth=HumanMatch.EluneBandWidth*2;
            moonLanes[i].startColor=moonLanes[i].endColor=new Color(.51f,.55f,1,.10f);
        }
        moonAudio=moonStage.AddComponent<AudioSource>();moonAudio.spatialBlend=0;moonAudio.playOnAwake=false;
        moonRumble=CreateSealDarkness();
        moonAmbient=RenderSettings.ambientLight;moonSun=RenderSettings.sun;
        if(!moonSun)moonSun=FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(light=>light.type==LightType.Directional);
        if(moonSun){moonSunIntensity=moonSun.intensity;moonSunColor=moonSun.color;}
        moonLighting=true;
    }

    void BeginMoonIntro(){
        PrepareMoonStage();
        moonScene=true;moonSceneAge=0;moonSplitScene=moonQueenScene=false;
        moonRangerPoint=World(HumanMatch.CastlePosition(1)+new Vector2(-16,5));
        int kind=match.Kind("h03E");
        var prefab=kind>=0?RaceModel(1,kind,false):null;
        if(prefab){
            moonRanger=Instantiate(prefab,moonRangerPoint,Quaternion.identity,moonActors.transform).GetComponent<PcModel>();
            StyleMoonActor(moonRanger,true);moonRanger.transform.localScale*=1.7f;moonRanger.Face(new Vector2(-.3f,-1),true);moonRanger.Play("Stand");
        }
        LockMoonCamera();
        UpdateMoonCinematic(false);
    }

    void LockMoonCamera(){
        controls.InputBlocked=true;controls.EdgePan=false;controls.GameplayViewport(false);
        var camera=Camera.main;
        if(!camera)return;
        moonFov=camera.fieldOfView;moonFar=camera.farClipPlane;moonClear=camera.clearFlags;moonBackground=camera.backgroundColor;
        camera.farClipPlane=Mathf.Max(650,camera.farClipPlane);
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.004f,.006f,.02f);
    }

    void BeginMoonSplitScene(bool queen=false){
        if(moonScene)return;
        moonScene=true;moonSplitScene=!queen;moonQueenScene=queen;moonSceneAge=0;
        moonReturnFrom=Camera.main.transform.position;moonReturnRotation=Camera.main.transform.rotation;
        LockMoonCamera();
        if(bossSoundtrack)bossSoundtrack.volume=.8f;
    }

    Vector3 MoonArrowPosition(float t){
        var a=moonRangerPoint+Vector3.up*2.3f;
        return Vector3.Lerp(a,MoonPosition,t)+new Vector3(-8,12,0)*Mathf.Sin(t*Mathf.PI);
    }

    Vector3 MoonBuilderCameraOffset(){
        float distance=(2000f/30)*StartCamera(options).Distance;
        return new Vector3(0,distance*Mathf.Sin(56*Mathf.Deg2Rad),-distance*Mathf.Cos(56*Mathf.Deg2Rad));
    }

    void MoonCamera(Vector3 position,Vector3 target,float fov=43){
        var camera=Camera.main;
        camera.transform.position=position;camera.transform.LookAt(target);
        camera.fieldOfView=fov;controls.GameplayViewport(false);
    }

    void SetMoonLighting(float eclipse){
        moonEclipse=eclipse;
        foreach(var material in moonGroundMaterials)material.SetFloat("_MoonBlend",eclipse);
        RenderSettings.ambientLight=Color.Lerp(moonAmbient,new Color(.20f,.23f,.37f),eclipse);
        if(moonSun){
            moonSun.intensity=Mathf.Lerp(moonSunIntensity,moonSunIntensity*.46f,eclipse);
            moonSun.color=Color.Lerp(moonSunColor,new Color(.57f,.65f,1),eclipse);
        }
    }

    void UpdateMoonSky(float fractured){
        var camera=Camera.main;if(!moonBody||!camera)return;
        moonBody.transform.rotation=Quaternion.LookRotation(moonBody.transform.position-camera.transform.position);
        moonUmbra.transform.localPosition=new Vector3(Mathf.Lerp(34,0,moonEclipse),0,-.22f);
        moonUmbra.SetActive(!moonDiskShader&&fractured<.02f);
        if(moonDiskShader)moonSurface.SetFloat("_Eclipse",fractured>.02f?0:moonEclipse);
        moonCorona.enabled=false;
        for(int i=0;i<moonShards.Count;i++){
            var drift=MoonSeed(i).normalized;
            moonShards[i].localPosition=new Vector3(drift.x,drift.y,0)*fractured*(2.8f+i%3);
            moonShards[i].localRotation=Quaternion.Euler(fractured*(i%2==0?8:-8),fractured*(i%3-1)*8,fractured*(i%2==0?2:-2));
        }
        for(int i=0;i<moonCorona.positionCount;i++){
            float a=i*Mathf.PI*2/(moonCorona.positionCount-1);
            moonCorona.SetPosition(i,moonBody.transform.TransformPoint(new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(16.5f+fractured*.5f)));
        }
        moonCrack.enabled=false;
        if(moonCrack.enabled)for(int i=0;i<moonCrack.positionCount;i++){
            float v=i/20f;
            float x=Mathf.Sin(i*2.17f)*1.2f;
            moonCrack.SetPosition(i,moonBody.transform.TransformPoint(new Vector3(x,Mathf.Lerp(-15,15,v),-.3f)));
        }
    }

    void UpdateMoonCinematic(bool advance=true){
        if(advance)moonSceneAge+=Mathf.Min(.08f,Time.unscaledDeltaTime);
        float t=moonSceneAge;
        if(moonQueenScene){
            if(t>=1&&!match.NetworkReplica)match.ReleaseMoonQueen();
            var boss=match.EluneQueen;
            var at=World(boss?.position??HumanMatch.CastlePosition(1));
            FrameWinterCamera(at+Vector3.up,26-t,40,25);
            if(t>=4.5f)FinishMoonCinematic();
            return;
        }
        if(moonSplitScene){
            float rupture=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,5,t));
            UpdateMoonSky(rupture);
            if(t<5.4f){
                var target=MoonPosition+Vector3.up*.8f;
                var close=target+new Vector3(0,-3,-75);
                var eye=Vector3.Lerp(moonReturnFrom,close,Mathf.SmoothStep(0,1,Mathf.Clamp01(t/1.8f)));
                MoonCamera(eye,Vector3.Lerp(moonReturnFrom+moonReturnRotation*Vector3.forward*30,target,Mathf.Clamp01(t/1.8f)),40);
                if(t>=2&&!moonShotReleased){moonShotReleased=true;if(moonAudio)moonAudio.PlayOneShot(moonRumble,.85f);}
                if(t>=3.3f&&t<4.7f)DrawPepeWarcraftFx("naga_purge",MoonPosition,t-3.3f,6);
            }else{
                float p=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.4f,HumanMatch.EluneSplitDuration,t));
                var target=World(match.Builders[0].position);
                var start=MoonPosition+new Vector3(0,-3,-75);
                var end=target+MoonBuilderCameraOffset();
                MoonCamera(Vector3.Lerp(start,end,p),Vector3.Lerp(MoonPosition,target,p),43);
            }
            if(t>=HumanMatch.EluneSplitDuration)FinishMoonCinematic();
            return;
        }
        if(t<2.8f){
            float p=Mathf.SmoothStep(0,1,t/2.8f);
            FrameWinterCamera(moonRangerPoint+Vector3.up*3.5f,Mathf.Lerp(25,17,p),36,Mathf.Lerp(23,17,p));
            Camera.main.fieldOfView=43;
            if(t>=1.25f&&!moonShotReleased){
                moonShotReleased=true;
                if(moonRanger)moonRanger.Play("Attack",.72f,1);
                if(moonAudio)moonAudio.PlayOneShot(moonRumble,.40f);
            }
        }else if(t<6.4f){
            float p=Mathf.Clamp01((t-2.8f)/3.6f);
            var arrow=MoonArrowPosition(p);
            var ahead=MoonArrowPosition(Mathf.Min(1,p+.035f));
            moonArrow.SetActive(true);moonArrow.transform.position=arrow;
            moonArrow.transform.up=(ahead-arrow).sqrMagnitude>.001f?(ahead-arrow).normalized:Vector3.up;
            moonArrowTrail.enabled=true;
            for(int i=0;i<24;i++)moonArrowTrail.SetPosition(i,MoonArrowPosition(Mathf.Max(0,p-(23-i)*.0028f)));
            var eye=arrow+new Vector3(Mathf.Lerp(4,-4,p),-2,-Mathf.Lerp(10,75,Mathf.SmoothStep(0,1,p)));
            MoonCamera(eye,Vector3.Lerp(arrow+moonArrow.transform.up*4,MoonPosition,Mathf.SmoothStep(0,1,p)),43);
        }else if(t<10.5f){
            moonArrow.SetActive(false);moonArrowTrail.enabled=false;
            float p=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.4f,8.7f,t));
            SetMoonLighting(p);
            MoonCamera(MoonPosition+new Vector3(-4,-2,-75),MoonPosition,42);
        }else{
            float p=Mathf.SmoothStep(0,1,Mathf.InverseLerp(10.5f,EluneIntroDuration,t));
            var end=World(match.Builders[0].position);
            MoonCamera(Vector3.Lerp(MoonPosition+new Vector3(-4,-2,-75),end+MoonBuilderCameraOffset(),p),
                Vector3.Lerp(MoonPosition,end,p),43);
        }
        UpdateMoonSky(0);
        if(t>=EluneIntroDuration)FinishMoonCinematic();
    }

    void FinishMoonCinematic(){
        if(moonSplitScene&&!match.NetworkReplica)match.ReleaseMoonSplit();
        if(moonQueenScene&&!match.NetworkReplica)match.ReleaseMoonQueen();
        SetMoonLighting(1);
        moonScene=false;moonSplitScene=moonQueenScene=false;moonShotReleased=false;
        if(moonActors)moonActors.SetActive(false);
        if(moonArrow)moonArrow.SetActive(false);
        if(moonArrowTrail)moonArrowTrail.enabled=false;
        var camera=Camera.main;
        camera.fieldOfView=moonFov;camera.farClipPlane=moonFar;camera.clearFlags=moonClear;camera.backgroundColor=moonBackground;
        controls.InputBlocked=false;controls.EdgePan=true;
        controls.FocusWorld(World(match.Builders[0].position),(2000f/30)*StartCamera(options).Distance);
        UpdateFog(true);
    }

    void DrawMoonCinematic(){
        Fill(new Rect(0,0,1280,90),Color.black);Fill(new Rect(0,600,1280,120),Color.black);
        string text=moonQueenScene?"Следопытка выходит на последнюю охоту":
            moonSplitScene?(moonSceneAge<2?"Последняя луна":"Луна расколота. Начинается звездопад"):
            moonSceneAge<2.8f?"Стрела, которая погасит небо":moonSceneAge<6.4f?"К сердцу луны":"Луна раскалывается";
        FitBossText(new Rect(45,624,990,54),text,heading,27);
        if(LobbyButton("elune.skip",new Rect(1090,643,155,38),"Пропустить"))FinishMoonCinematic();
        float flash=moonSplitScene?Mathf.Max(0,1-Mathf.Abs(moonSceneAge-3.2f)/.27f):0;
        if(flash>0)Fill(new Rect(0,90,1280,510),new Color(.68f,.73f,1,flash*.57f));
    }

    void RenderMoonBattle(){
        if(match==null||!match.EluneActive||!moonStage)return;
        if(Time.unscaledTime>=moonNextViewSweep){moonNextViewSweep=Time.unscaledTime+3;moonStyled.RemoveWhere(view=>!view);}
        if(!moonScene)UpdateMoonSky(match.EluneShattered?1:0);
        for(int lane=0;lane<2;lane++){
            float x=match.EluneBandX(lane);
            for(int p=0;p<15;p++)moonLanes[lane].SetPosition(p,World(new Vector2(x,Mathf.Lerp(-44,44,p/14f)))+Vector3.up*.18f);
        }
        moonVisible.Clear();
        int budget=Application.isMobilePlatform?48:80;
        foreach(var actor in match.Units){
            if(!match.MoonEnemy(actor)||!units.TryGetValue(actor.id,out var original)||!ShowUnitArt036(actor,original))continue;
            if(budget<=0)continue;
            StyleMoonActor(original);
            var at=original.transform.position;
            var screen=Camera.main.WorldToViewportPoint(at);
            if(screen.z<=0||screen.x<-.12f||screen.x>1.12f||screen.y<-.12f||screen.y>1.12f)continue;
            budget--;moonVisible.Add(actor.id);
            if(!moonImages.TryGetValue(actor.id,out var echo)||!echo||moonImageKinds[actor.id]!=actor.kind){
                if(echo)Destroy(echo.gameObject);
                var prefab=RaceModel(1,actor.kind,false);
                if(!prefab)continue;
                echo=Instantiate(prefab,moonStage.transform).GetComponent<PcModel>();
                foreach(var renderer in echo.GetComponentsInChildren<Renderer>()){
                    var mats=renderer.sharedMaterials;
                    for(int i=0;i<mats.Length;i++){
                        var source=mats[i];if(!source)continue;
                        if(!moonImageMaterials.TryGetValue(source,out var replacement)){
                            replacement=new Material(source){renderQueue=3000,shader=moonEchoShader?moonEchoShader:source.shader};
                            replacement.SetColor("_Tint",new Color(.40f,.34f,.77f,.34f));
                            replacement.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                            replacement.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                            replacement.SetInt("_ZWrite",0);moonImageMaterials.Add(source,replacement);
                        }
                        mats[i]=replacement;
                    }
                    renderer.sharedMaterials=mats;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    if(renderer is ParticleSystemRenderer)renderer.enabled=false;
                }
                echo.SetEffectTint(new Color(.40f,.34f,.77f,.34f));
                moonImages[actor.id]=echo;moonImageKinds[actor.id]=actor.kind;
            }
            echo.gameObject.SetActive(true);
            echo.transform.localScale=original.transform.localScale;
            echo.transform.position=at-original.transform.forward*1.55f-original.transform.right*.75f;
            echo.transform.rotation=original.transform.rotation;
            bool firing=match.MoonGuards.TryGetValue(actor.id,out var guard)&&match.Elapsed-guard.echoAt<.65f;
            echo.SampleEchoPose(original,firing?match.Elapsed-guard.echoAt:-1);
        }
        moonExpired.Clear();
        foreach(var pair in moonImages)if(!moonVisible.Contains(pair.Key)){
            if(match.MoonGuards.ContainsKey(pair.Key)&&moonImages.Count<=budget+96)pair.Value.gameObject.SetActive(false);
            else moonExpired.Add(pair.Key);
        }
        foreach(int id in moonExpired){Destroy(moonImages[id].gameObject);moonImages.Remove(id);moonImageKinds.Remove(id);}
        foreach(var pulse in match.Pulses){
            if(pulse.fx?.StartsWith("elune:",StringComparison.Ordinal)!=true||!ShowPulse036(pulse))continue;
            if(!HasAuthoredHumanFx&&pulse.fx==HumanMatch.MoonFallImpactFx)DrawPepeWarcraftFx("naga_purge",World(pulse.position),pulse.age,2);
        }
    }

    void PaintMoonEffects(ref PepeSkillFx batch){
        if(!match.EluneActive)return;
        int budget=Application.isMobilePlatform?32:64;
        foreach(var unit in match.Units){
            if(budget<=0)break;
            if(!units.TryGetValue(unit.id,out var view)||!ShowUnitArt036(unit,view))continue;
            bool shield=match.MoonGuards.TryGetValue(unit.id,out var guard)&&guard.shield>0;
            bool root=unit.effects.Any(e=>e.id==HumanMatch.EluneRoot&&e.left>0);
            if(!shield&&!root)continue;
            if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
            batch.Paint(root?"elune:roots":"elune:shield",view.transform.position,1.45f,Mathf.Repeat(match.Elapsed*.4f,1),unit.id);
            budget--;
        }
        if(HasAuthoredHumanFx)return;
        foreach(var pulse in match.Pulses){
            if(pulse.fx!=HumanMatch.MoonFallWarningFx||!ShowPulse036(pulse))continue;
            if(!batch)batch=visuals.AddComponent<PepeSkillFx>();
            batch.Paint("elune:warning",World(pulse.position),pulse.radius,pulse.age/pulse.duration,pulse.id);
        }
    }

    void RenderEluneStarfall(BattleVfxBatch fx,Camera camera){
        if(!match.EluneActive)return;
        var violet=new Color(.58f,.48f,1);
        var white=new Color(.88f,.92f,1);
        foreach(var pulse in match.Pulses){
            if(pulse.fx is not (HumanMatch.MoonFallWarningFx or HumanMatch.MoonFallImpactFx)||
                pulse.duration<=0||pulse.age>=pulse.duration||!ShowPulse036(pulse))continue;
            var ground=World(pulse.position);
            if(!HumanScreenVisible(camera,ground,.4f))continue;
            float radius=pulse.radius;
            if(pulse.fx==HumanMatch.MoonFallWarningFx){
                float progress=Mathf.Clamp01(pulse.age/pulse.duration);
                float brightness=.75f+progress*.25f;
                DrawEluneFallRim(fx,pulse.position,radius,violet,brightness);
                fx.Ground(ground+Vector3.up*.015f,radius*(.40f+.53f*progress),white,.48f*brightness,1,0);
                fx.Ground(ground,radius,violet,.28f,0,0);
                float left=pulse.duration-pulse.age;
                if(left<.55f){
                    float flight=Mathf.Clamp01(left/.55f);
                    var path=Vector3.up*21+fx.Right*6;
                    var head=ground+Vector3.up*.35f+path*flight;
                    fx.Stroke(head+path*.30f,head,.74f,violet,1-flight*.45f);
                    fx.Stroke(head+path*.24f,head,.30f,white,1-flight*.36f);
                    fx.Glow(head,.94f,1.35f,white,1-flight*.32f);
                }
            }else{
                float progress=Mathf.Clamp01(pulse.age/pulse.duration);
                float flash=Mathf.Clamp01(1-pulse.age*3.1f);
                DrawEluneFallRim(fx,pulse.position,radius*Mathf.Lerp(.30f,1,progress),white,1-progress);
                fx.Ground(ground,radius,violet,.58f*(1-progress),0,0);
                fx.Glow(ground+Vector3.up*.95f,3.8f,2.4f,white,flash);
                fx.Spray(ground+Vector3.up*.2f,pulse.age,violet,Application.isMobilePlatform?8:15,10,1.05f);
            }
            Art036.rendered.Add(pulse.id);
        }
    }

    void DrawEluneFallRim(BattleVfxBatch fx,Vector2 center,float radius,Color tint,float alpha){
        const int steps=32;
        var last=World(center+Vector2.right*radius)+Vector3.up*.18f;
        for(int i=1;i<=steps;i++){
            float angle=i*(2*Mathf.PI/steps);
            var point=World(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius)+Vector3.up*.18f;
            fx.Stroke(last,point,.20f,tint,alpha);
            last=point;
        }
    }

    void DrawMoonHud(){
        Fill(EluneHud,new Color(.022f,.028f,.064f,.96f));Border(EluneHud,new Color(.59f,.60f,.84f),1);
        if(moonDisk)GUI.DrawTexture(new Rect(EluneHud.x+10,EluneHud.y+21,66,66),moonDisk,ScaleMode.ScaleToFit);
        FitBossText(new Rect(EluneHud.x+86,EluneHud.y+10,EluneHud.width-102,36),EluneTitle,heading,22);
        string phase=match.EluneCastleLocked?"Последняя охота · Следопытка":
            match.EluneShattered?"Расколотая луна · Звездопад":"Затмение · Теневые залпы";
        FitBossText(new Rect(EluneHud.x+86,EluneHud.y+47,EluneHud.width-102,28),phase,small,16);
        string detail=match.EluneShattered?$"Звездопад через {Mathf.CeilToInt(match.EluneStormIn)} с":"Лунные щиты · Не дайте им восстановиться";
        if(match.Pulses.Any(p=>p.fx==HumanMatch.MoonFallWarningFx&&p.age<p.duration))
            detail="Звезды ударят по отмеченным кругам";
        FitBossText(new Rect(EluneHud.x+86,EluneHud.y+78,EluneHud.width-102,25),detail,small,13);
    }

    void ClearMoonTrial(){
        if(moonScene&&Camera.main){
            Camera.main.fieldOfView=moonFov;Camera.main.farClipPlane=moonFar;
            Camera.main.clearFlags=moonClear;Camera.main.backgroundColor=moonBackground;
        }
        if(moonLighting){
            RenderSettings.ambientLight=moonAmbient;
            if(moonSun){moonSun.intensity=moonSunIntensity;moonSun.color=moonSunColor;}
        }
        foreach(var pair in moonGround)if(pair.renderer)pair.renderer.sharedMaterial=pair.original;
        foreach(var material in moonGroundMaterials)Destroy(material);
        moonGround.Clear();moonGroundMaterials.Clear();
        foreach(var material in moonSilverMaterials.Values)Destroy(material);
        foreach(var texture in moonAtlases.Values)if(texture)Destroy(texture);
        moonSilverMaterials.Clear();moonAtlases.Clear();moonStyled.Clear();
        if(moonStage){moonStage.SetActive(false);Destroy(moonStage);}
        foreach(var material in moonImageMaterials.Values)Destroy(material);
        moonImageMaterials.Clear();moonImages.Clear();moonImageKinds.Clear();moonVisible.Clear();moonExpired.Clear();
        foreach(var mesh in moonMeshes)Destroy(mesh);
        moonMeshes.Clear();moonShards.Clear();
        if(moonSurface)Destroy(moonSurface);if(moonBlack)Destroy(moonBlack);if(moonTrailMaterial)Destroy(moonTrailMaterial);
        if(moonDisk)Destroy(moonDisk);if(moonRumble)Destroy(moonRumble);
        if(moonPainting)Destroy(moonPainting);moonPainting=null;
        moonDisk=null;moonStage=null;moonScene=moonLighting=moonShotReleased=false;moonEclipse=0;
        moonRemoteTransition=null;moonNextViewSweep=0;
    }
}
}
