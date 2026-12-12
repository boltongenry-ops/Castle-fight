using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GLTFast;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public partial class PcGame {
    const string SealTitle="Печать забвения";
    const float SealIntroDuration=11.2f;
    const float SealIntroCast=1.65f,SealIntroMorph=3.15f,SealIntroFly=5.55f;
    static readonly Rect SealHud=new Rect(218,29,382,94);
    static readonly int SealFrontProperty=Shader.PropertyToID("_SealFront");
    static readonly int SealMainTexture=Shader.PropertyToID("_MainTex");
    static readonly int SealVentProperty=Shader.PropertyToID("_Vent");
    readonly Dictionary<MeshRenderer,Material> sealGroundOriginal=new Dictionary<MeshRenderer,Material>();
    readonly Dictionary<Material,Material> sealGround=new Dictionary<Material,Material>();
    readonly Dictionary<Material,Material> sealGuardMaterials=new Dictionary<Material,Material>();
    readonly LineRenderer[] sealRings=new LineRenderer[HumanMatch.SealVents.Length];
    readonly MeshRenderer[] sealVentGlows=new MeshRenderer[HumanMatch.SealVents.Length];
    readonly MeshRenderer[] sealVentPlumes=new MeshRenderer[HumanMatch.SealVents.Length];
    Texture2D sealPainting;
    Texture2D sealBladeAtlas,sealCasterAtlas,sealRockAtlas,sealTimeFrame;
    (GameObject template,GltfImport importer,Material[] materials) sealWarriorForm,sealSorcererForm;
    GUIStyle sealTitleStyle,sealClockStyle;
    GameObject sealScene,sealActors;
    Material sealRingMaterial;
    Material sealGlowMaterial,sealPlumeMaterial,sealSparkMaterial;
    Mesh sealVentQuad;
    Texture2D sealSparkTexture;
    MaterialPropertyBlock sealVentBlock;
    ParticleSystem sealSparks;
    AudioSource sealAudio;
    AudioClip sealDarkness;
    int sealHeardCast;
    PcModel sealCaster,sealBlade;
    LineRenderer[] sealSigils,sealSpirals;
    LineRenderer sealShockwave;
    static readonly Vector2[] SealCircle=CreateSealCircle();
    Vector3 sealOrigin;
    float sealIntroAge,sealNextEmit;
    bool sealIntro,sealVersus,sealIntroMorphed;

    static JObject ChaosSealDefinition()=>new JObject{
        ["id"]=HumanMatch.ChaosSealTrial,["title"]=SealTitle,["opponent"]="Chaos Legions",
        ["summary"]="Огненные гейзеры и Печать, стирающая бойцов.",
        ["description"]="Гейзеры на дороге обжигают наземных бойцов. Каждый пятый убитый боец армии босса вызывает случайный Дар Хаоса по бойцу поблизости. Первое стирание на 2:00, затем каждые 75 секунд. За 8 секунд Печать отмечает тип бойцов, который нанёс больше всего урона за последнюю минуту. Она стирает треть бойцов этого типа с округлением вверх, максимум восемь. На 30% здоровья замок запирают Близнецы. Победите обоих и разрушьте замок.",
        ["start_gold"]=500,["opponent_start_gold"]=500,["opponent_castle_hp"]=12000,
        ["difficulty"]=2,["reward"]=0,["xp"]=0
    };

    static JObject ChaosSealExpertDefinition(){
        var row=ExpertDefinition(ChaosSealDefinition(),"Восемь Даров Хаоса. Пять стражей Печати.",
            "Обойдите гейзеры и восемь башен «Дар Хаоса». Каждый пятый убитый боец армии босса вызывает случайный Дар Хаоса по бойцу поблизости. За 8 секунд Печать объявляет цель, затем стирает всех бойцов выбранного типа по всей карте. На 30% здоровья замок запирают пять демонов. Победите всех стражей и разрушьте замок.");
        row["opponent_start_gold"]=500;
        row["opponent_castle_hp"]=15000;
        return row;
    }

    void DrawChaosSealPainting(Rect area){
        if(!sealPainting)sealPainting=LoadProtocolTexture("ChaosSeal","jpg",TextureFormat.RGB24,false);
        Fill(area,new Color(.09f,.037f,.041f));
        if(!sealPainting)return;
        float height=Mathf.Min(1,area.height*sealPainting.width/(area.width*sealPainting.height));
        float width=Mathf.Min(1,area.width*sealPainting.height/(area.height*sealPainting.width));
        GUI.DrawTextureWithTexCoords(area,sealPainting,new Rect((1-width)*.87f,(1-height)*.54f,width,height),false);
    }

    void PrepareChaosSealGround(){
        LoadDemonicTwinAtlases();
        if(!sealRockAtlas)sealRockAtlas=LoadProtocolTexture("SealVolcanicTile","png",TextureFormat.RGBA32,true);
        if(!sealTimeFrame)sealTimeFrame=LoadProtocolTexture("SealHourglass","png",TextureFormat.RGBA32,false);
        sealOrigin=World(HumanMatch.CastlePosition(1));
        var shader=PepeContent.Load<Shader>("Pepe/ClassicFx/ChaosLava.shader")??
            PepeContent.Load<Shader>("Pepe/ClassicFx/ChaosLava");
        if(shader&&shader.isSupported){
            var terrain=controls.sceneryRoot.transform.parent;
            foreach(Transform child in terrain){
                if(!child.name.StartsWith("Terrain",StringComparison.Ordinal))continue;
                foreach(var renderer in child.GetComponentsInChildren<MeshRenderer>()){
                    var original=renderer.sharedMaterial;
                    if(!renderer.name.StartsWith("Ground ",StringComparison.Ordinal)||!original||!original.mainTexture)continue;
                    if(!sealGround.TryGetValue(original,out var material)){
                        material=new Material(original){shader=shader,renderQueue=original.renderQueue};
                        material.SetFloat("_Layer",original.HasProperty("_Layer")?original.GetFloat("_Layer"):0);
                        if(sealRockAtlas){
                            material.SetTexture("_SealRock",sealRockAtlas);
                            material.SetFloat("_SealRockReady",1);
                            material.SetFloat("_SealRockNative",renderer.name is "Ground 3" or "Ground 12"?1:0);
                        }
                        sealGround.Add(original,material);
                    }
                    sealGroundOriginal.Add(renderer,original);
                    renderer.sharedMaterial=material;
                }
            }
        }
        SetSealFront(0);
        sealScene=new GameObject(SealTitle);
        sealScene.transform.SetParent(visuals.transform,false);
        sealDarkness=CreateSealDarkness();
        sealAudio=sealScene.AddComponent<AudioSource>();
        sealAudio.playOnAwake=false;
        sealAudio.spatialBlend=0;
        sealRingMaterial=new Material(Shader.Find("Sprites/Default")??shellMaterial.shader);
        PrepareSealGeysers();
        for(int i=0;i<sealRings.Length;i++){
            var ring=new GameObject("Гейзер "+(i+1)).AddComponent<LineRenderer>();
            ring.transform.SetParent(sealScene.transform,false);
            ring.sharedMaterial=sealRingMaterial;
            ring.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows=false;
            ring.startWidth=ring.endWidth=.19f;
            ring.loop=true;
            var points=Outline(HumanMatch.SealVents[i],HumanMatch.SealGeyserRadius);
            ring.positionCount=points.Length;
            ring.SetPositions(points);
            ring.enabled=false;
            sealRings[i]=ring;
        }
        sealSparks=sealScene.AddComponent<ParticleSystem>();
        sealSparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var shape=sealSparks.shape;shape.enabled=false;
        var emission=sealSparks.emission;emission.enabled=false;
        var settings=sealSparks.main;
        settings.loop=true;settings.playOnAwake=false;
        settings.simulationSpace=ParticleSystemSimulationSpace.World;
        settings.maxParticles=Application.isMobilePlatform?84:136;
        settings.gravityModifier=.44f;
        var sizes=sealSparks.sizeOverLifetime;
        sizes.enabled=true;
        sizes.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
        var sparks=sealSparks.GetComponent<ParticleSystemRenderer>();
        sparks.sharedMaterial=sealSparkMaterial;
        sparks.renderMode=ParticleSystemRenderMode.Stretch;
        sparks.velocityScale=.18f;
        sparks.lengthScale=1.85f;
        sealSparks.Play();
        sealNextEmit=0;
    }

    void PrepareSealGeysers(){
        var source=PepeContent.Load<Shader>("Pepe/ClassicFx/ChaosGeyser");
        if(source&&source.isSupported){
            sealGlowMaterial=new Material(source){renderQueue=3009};
            sealPlumeMaterial=new Material(source){renderQueue=3015};
            sealPlumeMaterial.SetFloat("_Mode",1);
            sealVentBlock=new MaterialPropertyBlock();
            sealVentQuad=new Mesh{name="Лавовый выброс"};
            sealVentQuad.vertices=new[]{new Vector3(-.5f,0,0),new Vector3(.5f,0,0),new Vector3(.5f,1,0),new Vector3(-.5f,1,0)};
            sealVentQuad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            sealVentQuad.triangles=new[]{0,1,2,0,2,3};
            sealVentQuad.UploadMeshData(true);
            for(int i=0;i<sealRings.Length;i++){
                var point=World(HumanMatch.SealVents[i]);
                var glow=CreateSealVentLayer("Раскалённое жерло",sealGlowMaterial);
                glow.transform.SetPositionAndRotation(point+new Vector3(0,.15f,4.2f),Quaternion.Euler(-90,0,0));
                glow.transform.localScale=new Vector3(8.4f,8.4f,1);
                sealVentGlows[i]=glow;
                var plume=CreateSealVentLayer("Столб пламени и пепла",sealPlumeMaterial);
                plume.transform.position=point+Vector3.up*.18f;
                plume.transform.localScale=new Vector3(7,10.5f,1);
                sealVentPlumes[i]=plume;
            }
        }
        sealSparkTexture=new Texture2D(48,48,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var pixels=new Color32[48*48];
        for(int y=0;y<48;y++)for(int x=0;x<48;x++){
            float radial=new Vector2((x+.5f)/24-1,(y+.5f)/24-1).magnitude;
            float glow=1-Mathf.SmoothStep(0,1,radial);
            pixels[y*48+x]=new Color(1,1,1,glow*glow);
        }
        sealSparkTexture.SetPixels32(pixels);
        sealSparkTexture.Apply(false,true);
        sealSparkMaterial=new Material(sealRingMaterial){mainTexture=sealSparkTexture,renderQueue=3020};
    }

    MeshRenderer CreateSealVentLayer(string name,Material material){
        var layer=new GameObject(name);
        layer.transform.SetParent(sealScene.transform,false);
        layer.AddComponent<MeshFilter>().sharedMesh=sealVentQuad;
        var renderer=layer.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.enabled=false;
        return renderer;
    }

    void SetSealFront(float progress){
        var front=new Vector4(sealOrigin.x,sealOrigin.z,Mathf.Lerp(-14,405,progress),8);
        foreach(var material in sealGround.Values)material.SetVector(SealFrontProperty,front);
    }

    PcModel CreateSealActor(string code,Vector2 position){
        var prefab=DemonicTwinPrefab(1,code);
        if(!prefab)return null;
        var actor=Instantiate(prefab,sealActors.transform).GetComponent<PcModel>();
        if(!actor)return null;
        DressBattleActor(actor,1,false);
        actor.transform.position=World(position);
        actor.transform.localScale*=1.24f;
        actor.Face(new Vector2(-.40f,1),true);
        actor.Play("Stand");
        return actor;
    }

    PcModel TransformSealActor(PcModel actor,string pose){
        if(!actor)return null;
        var demon=DemonTwinForm(actor.raw);
        if(demon){
            var replacement=Instantiate(demon,actor.transform.position,actor.transform.rotation,sealActors.transform).GetComponent<PcModel>();
            DressDemonTwinPaint(replacement);
            replacement.transform.localScale*=1.24f;
            actor.gameObject.SetActive(false);
            Destroy(actor.gameObject);
            actor=replacement;
        }else ApplyDemonicTwinAtlas(actor);
        actor.Play(pose,1,1);
        return actor;
    }

    static Vector2 SealCasterStage=>HumanMatch.CastlePosition(1)+new Vector2(-24,1);
    static Vector2 SealBladeStage=>HumanMatch.CastlePosition(1)+new Vector2(-19,8);

    static AudioClip CreateSealDarkness(){
        const int rate=22050;
        var samples=new float[rate*2];
        var random=new System.Random(719);
        float wind=0,rumble=0,phase=0;
        for(int i=0;i<samples.Length;i++){
            float t=i/(float)rate;
            float noise=(float)random.NextDouble()*2-1;
            wind+=(noise-wind)*.25f;
            rumble+=(noise-rumble)*.038f;
            phase+=2*Mathf.PI*Mathf.Lerp(77,39,t*.5f)/rate;
            float surge=Mathf.SmoothStep(0,1,t/.48f)*Mathf.Exp(-2.1f*Mathf.Max(0,t-.48f));
            float hit=t<.48f?0:Mathf.Exp(-8*(t-.48f))*(.26f*Mathf.Sin(phase)+.27f*wind);
            float shiver=.72f+.28f*Mathf.Sin(t*57);
            float voice=.17f*Mathf.Sin(phase)+.11f*Mathf.Sin(phase*2.022f)+.038f*Mathf.Sin(phase*4.06f);
            samples[i]=(surge*(voice+rumble*.58f+(wind-rumble)*.22f*shiver)+hit)*
                (1-Mathf.SmoothStep(0,1,(t-1.55f)/.45f));
        }
        var clip=AudioClip.Create("Гул Печати",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void PlaySealDarkness(float pitch,float volume){
        if(!sealAudio||!sealDarkness)return;
        sealAudio.pitch=pitch;
        sealAudio.PlayOneShot(sealDarkness,volume);
    }

    void UpdateSealCastAudio(int cast,bool initial=false){
        if(cast>sealHeardCast&&!initial)PlaySealDarkness(1,.85f);
        sealHeardCast=cast;
    }

    static Vector2[] CreateSealCircle(){
        var points=new Vector2[48];
        for(int i=0;i<points.Length;i++){
            float angle=2*Mathf.PI*i/points.Length;
            points[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        }
        return points;
    }

    LineRenderer CreateSealIntroLine(string name,int points,bool loop){
        var line=new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(sealActors.transform,false);
        line.sharedMaterial=sealRingMaterial;
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows=false;
        line.positionCount=points;
        line.loop=loop;
        line.enabled=false;
        return line;
    }

    void DrawSealIntroRing(LineRenderer line,Vector3 center,float radius,float width,Color color,float rotation=0){
        line.enabled=color.a>.01f;
        if(!line.enabled)return;
        line.startColor=line.endColor=color;
        line.startWidth=line.endWidth=width;
        var spin=Quaternion.Euler(0,rotation,0);
        for(int i=0;i<line.positionCount;i++){
            int index=line.positionCount==8?i*18%SealCircle.Length:i;
            var point=SealCircle[index]*radius;
            line.SetPosition(i,center+spin*new Vector3(point.x,0,point.y));
        }
    }

    void UpdateSealRitual(float time,Vector3 center){
        float age=time-SealIntroCast,impact=time-SealIntroMorph;
        float charge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(SealIntroCast,SealIntroMorph,time));
        float light=charge*(1-Mathf.SmoothStep(0,1,impact/.85f));
        for(int actor=0;actor<2;actor++){
            var ground=World(actor==0?SealCasterStage:SealBladeStage);
            var color=actor==0?HumanMatch.SealViolet:HumanMatch.SealEmber;
            color.a=.88f*light;
            DrawSealIntroRing(sealSigils[actor*2],ground+Vector3.up*.24f,Mathf.Lerp(1.3f,3.8f,charge),.15f,color);
            color.a*=.75f;
            DrawSealIntroRing(sealSigils[actor*2+1],ground+Vector3.up*.27f,Mathf.Lerp(1.1f,3.45f,charge),.085f,color,age*(actor==0?40:-40));
            for(int strand=0;strand<2;strand++){
                var line=sealSpirals[actor*2+strand];
                line.enabled=light>.02f;
                if(!line.enabled)continue;
                line.startColor=new Color(color.r,color.g,color.b,.08f*light);
                line.endColor=new Color(color.r,color.g,color.b,.85f*light);
                line.startWidth=.18f;line.endWidth=.055f;
                for(int i=0;i<line.positionCount;i++){
                    float height=i/(float)(line.positionCount-1);
                    float angle=(height*5.2f+age*8)*(actor==0?1:-1)+strand*Mathf.PI;
                    float radius=Mathf.Lerp(3.2f,.55f,height)*(.85f+.15f*charge);
                    line.SetPosition(i,ground+new Vector3(Mathf.Cos(angle)*radius,.34f+6*height*charge,Mathf.Sin(angle)*radius));
                }
            }
        }
        float spread=Mathf.Clamp01(impact/1.12f);
        DrawSealIntroRing(sealShockwave,center,Mathf.Lerp(2.5f,20,spread),Mathf.Lerp(.56f,.13f,spread),
            new Color(1,.67f,.32f,impact<0?0:(1-spread)*(1-spread)));
    }

    void BeginChaosSealIntro(){
        PrepareChaosSealGround();
        sealIntro=true;sealIntroAge=0;sealIntroMorphed=false;
        sealActors=new GameObject("Стражи Печати");
        sealActors.transform.SetParent(sealScene.transform,false);
        sealCaster=CreateSealActor("n02L",SealCasterStage);
        sealBlade=CreateSealActor("n02K",SealBladeStage);
        sealSigils=new LineRenderer[4];
        sealSpirals=new LineRenderer[4];
        for(int i=0;i<4;i++){
            sealSigils[i]=CreateSealIntroLine("Знак Печати",i%2==0?SealCircle.Length:8,true);
            sealSpirals[i]=CreateSealIntroLine("Вихрь тьмы",20,false);
        }
        sealShockwave=CreateSealIntroLine("Волна превращения",SealCircle.Length,true);
        controls.InputBlocked=true;
        controls.GameplayViewport(false);
        UpdateChaosSealIntro(false);
    }

    void UpdateChaosSealIntro(bool advance=true){
        float previous=sealIntroAge;
        if(advance)sealIntroAge+=Mathf.Min(.08f,Time.unscaledDeltaTime);
        float t=sealIntroAge;
        if(previous<SealIntroCast&&t>=SealIntroCast){
            if(sealCaster)sealCaster.Play("Spell",1,1);
            if(sealBlade)sealBlade.Play("Spell",1,1);
            PlaySealDarkness(.94f,.85f);
        }
        if(!sealIntroMorphed&&t>=SealIntroMorph){
            sealIntroMorphed=true;
            sealCaster=TransformSealActor(sealCaster,"Spell");
            sealBlade=TransformSealActor(sealBlade,"Attack");
            PlaySealDarkness(.73f,1);
        }
        float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(SealIntroMorph,8.9f,t));
        SetSealFront(front);
        var ground=World((SealCasterStage+SealBladeStage)*.5f);
        var center=ground+Vector3.up*2.2f;
        UpdateSealRitual(t,ground+Vector3.up*.28f);
        if(t>=SealIntroCast&&t<SealIntroMorph+.23f){
            float age=t-SealIntroCast;
            DrawPepeWarcraftFx("naga_purge",World(SealCasterStage)+Vector3.up*1.6f,age,1.5f,true);
            DrawPepeWarcraftFx("innerfire",World(SealBladeStage)+Vector3.up,age,1.55f,true);
        }
        if(t>=SealIntroMorph&&t<SealIntroMorph+.9f){
            float age=t-SealIntroMorph;
            DrawPepeWarcraftFx("naga_quake",World(SealBladeStage),age,1.6f);
            DrawPepeWarcraftFx("naga_purge",World(SealCasterStage)+Vector3.up*1.55f,age,1.3f);
        }
        if(t<SealIntroFly){
            float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,SealIntroMorph,t));
            float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(SealIntroMorph,SealIntroFly,t));
            float jolt=t<SealIntroMorph?0:Mathf.Sin((t-SealIntroMorph)*52)*Mathf.Max(0,1-(t-SealIntroMorph)*3.3f)*.16f;
            FrameWinterCamera(Vector3.Lerp(sealOrigin+Vector3.up*2,center,approach)+Vector3.up*jolt,
                Mathf.Lerp(53,20,approach)+4*reveal,Mathf.Lerp(51,35,approach)-12*reveal,Mathf.Lerp(31,23,approach)+8*reveal);
        }else{
            float fly=Mathf.SmoothStep(0,1,Mathf.InverseLerp(SealIntroFly,SealIntroDuration,t));
            FrameWinterCamera(Vector3.Lerp(center,World(match.Builders[0].position),fly),24+52*Mathf.Sin(fly*Mathf.PI)+16*fly,23*(1-fly),31+31*fly);
        }
        if(t>=SealIntroDuration||advance&&Input.GetKeyDown(KeyCode.Escape))EndChaosSealIntro();
    }

    void EndChaosSealIntro(){
        sealIntro=false;
        SetSealFront(1);
        if(sealActors){sealActors.SetActive(false);Destroy(sealActors);}
        sealActors=null;sealCaster=sealBlade=null;
        sealSigils=sealSpirals=null;sealShockwave=null;
        accumulator=0;
        controls.InputBlocked=false;
        controls.GameplayViewport(true);
        FocusOpeningBuilder();
        UpdateFog(true);
        ApplyFogViews();
    }

    void DrawChaosSealIntro(){
        float age=sealIntroAge-SealIntroMorph;
        float darkness=Mathf.SmoothStep(0,1,Mathf.InverseLerp(SealIntroCast,SealIntroMorph,sealIntroAge))*
            (1-Mathf.SmoothStep(0,1,age/.7f));
        if(darkness>0)Fill(new Rect(0,0,1280,720),new Color(.018f,.005f,.037f,.38f*darkness));
        if(age>=0&&age<.22f)Fill(new Rect(0,0,1280,720),new Color(.96f,.68f,1,.55f*(1-age/.22f)));
        Fill(new Rect(0,0,1280,57),Color.black);
        Fill(new Rect(0,600,1280,120),Color.black);
        string line=sealIntroAge<SealIntroCast?SealTitle:sealIntroAge<SealIntroFly?"Близнецы принимают истинный облик":
            sealIntroAge<8.9f?"Земля раскалывается":"Остановите Легионы Хаоса";
        FitBossText(new Rect(50,626,940,53),line,new GUIStyle(heading){normal={textColor=HumanMatch.SealEmber}},26);
        if(LobbyButton("seal.skip",new Rect(1049,631,176,42),"Пропустить"))EndChaosSealIntro();
    }

    void RenderChaosSeal(){
        if(!sealScene||sealIntro)return;
        if(!SpectatorSceneReady)UpdateSealCastAudio(match.SealCastCount);
        var camera=Camera.main;
        bool emit=Time.unscaledTime>=sealNextEmit;
        if(emit)sealNextEmit=Time.unscaledTime+.085f;
        for(int i=0;i<sealRings.Length;i++){
            var point=HumanMatch.SealVents[i];
            float phase=match.SealGeyserPhase(i);
            int stage=HumanMatch.SealGeyserStageAt(phase);
            var ring=sealRings[i];
            var center=World(point);
            var screen=camera?camera.WorldToViewportPoint(center):default;
            bool visible=stage!=0&&screen.z>0&&screen.x>-.20f&&screen.x<1.20f&&screen.y>-.25f&&screen.y<1.20f&&FogVisible(point);
            ring.enabled=visible;
            var glow=sealVentGlows[i];
            var plume=sealVentPlumes[i];
            if(glow)glow.enabled=visible;
            if(plume)plume.enabled=visible&&stage==2;
            if(!visible)continue;
            float age=phase-2.6f;
            float heat=stage==1?Mathf.Lerp(.22f,.80f,(phase-1)/1.6f):
                Mathf.SmoothStep(.38f,1,age/.20f)*(1-Mathf.SmoothStep(0,.92f,Mathf.InverseLerp(3.15f,4,age)));
            float pulse=.77f+.23f*Mathf.Sin(phase*9);
            var tint=stage==1?new Color(1,.64f,.15f,.57f*pulse):new Color(1,.25f,.042f,.57f*heat);
            ring.startColor=ring.endColor=tint;
            if(glow){
                sealVentBlock.SetVector(SealVentProperty,new Vector4(heat*pulse,phase,i*13.71f,0));
                glow.SetPropertyBlock(sealVentBlock);
            }
            if(plume&&plume.enabled){
                var direction=camera.transform.position-center;direction.y=0;
                if(direction.sqrMagnitude>.001f)plume.transform.rotation=Quaternion.LookRotation(direction);
                sealVentBlock.SetVector(SealVentProperty,new Vector4(heat,age,i*13.71f,0));
                plume.SetPropertyBlock(sealVentBlock);
            }
            if(!emit||stage!=2||heat<.25f)continue;
            int count=age<.4f?7:Application.isMobilePlatform?3:5;
            for(int spark=0;spark<count;spark++){
                var drift=UnityEngine.Random.insideUnitCircle;
                sealSparks.Emit(new ParticleSystem.EmitParams{
                    position=center+new Vector3(drift.x*.65f,.35f,drift.y*.65f),velocity=new Vector3(drift.x*4,5+5*Mathf.Abs(drift.y),drift.y*4),
                    startSize=.19f+Mathf.Abs(drift.x)*.25f,startLifetime=.53f+Mathf.Abs(drift.y)*.48f,
                    startColor=spark%2==0?new Color(1,.87f,.35f,.92f):new Color(1,.41f,.09f,.9f)
                },1);
            }
        }
        bool locked=SpectatorSceneReady?(bool?)spectatorBoss?["locked"]==true:match.ChaosSealLocked;
        if(locked&&FogVisible(HumanMatch.CastlePosition(1)))
            DrawPepeWarcraftFx("naga_purge",sealOrigin+Vector3.up*4,match.Elapsed,4,true);
    }

    bool DrawSealPulse(HumanMatch.Pulse pulse){
        if(pulse.fx=="seal:morph"){
            var center=World(pulse.position);
            if(pulse.age<1.18f)return DrawPepeWarcraftFx("innerfire",center+Vector3.up*1.65f,pulse.age,1.32f,true);
            return DrawPepeWarcraftFx("naga_quake",center,pulse.age-1.18f,1.75f);
        }
        var (art,height,scale)=pulse.fx switch{
            "seal:erase"=>("naga_purge",0f,1.3f),"seal:portal"=>("stomp",0f,1.6f),
            "seal:death"=>("naga_purge",.4f,2.2f),"seal:gift-0"=>("naga_purge",1.2f,1.7f),
            "seal:gift-1"=>("naga_quake",0f,1.9f),"seal:gift-2"=>("stomp",0f,1.15f),
            "seal:gift-3"=>("heal",.7f,1.4f),"seal:gift-4"=>("slow",0f,1.45f),
            "seal:gift-5"=>("naga_purge",.6f,1.5f),"seal:gift-6"=>("stun",2.65f,1.45f),
            "seal:gift-7"=>("poison",.8f,1.6f),"seal:gift-8" or "seal:gift-9"=>("naga_purge",0f,.6f),
            _=>(null,0f,0f)
        };
        return art!=null&&DrawPepeWarcraftFx(art,World(pulse.position)+Vector3.up*height,pulse.age,scale);
    }

    bool SealGuardVisual(HumanMatch.Unit unit)=>match.ChaosSealDemon(unit)||SpectatorSceneReady&&
        SpectatorChallengeFamily==HumanMatch.ChaosSealTrial&&spectatorBoss?["guards"] is JArray guards&&
        System.Linq.Enumerable.Any(guards,id=>(int)id==unit.id);

    float SealGuardAge=>match.Elapsed-(SpectatorSceneReady?((float?)spectatorBoss?["morph_at"]??0):match.SealMorphAt);
    bool SealGuardAwakened=>SealGuardAge>=1.1f;
    bool IsSealGuard(HumanMatch.Unit unit)=>sealScene&&unit.team==1&&SealGuardVisual(unit);
    static bool IsDemonicTwin(string code)=>code is "n02K" or "n02L";

    static bool RaceCanProduceTwins(int race)=>race==4||race==12;
    GameObject DemonTwinForm(string code)=>code=="n02K"?sealWarriorForm.template:code=="n02L"?sealSorcererForm.template:null;

    IEnumerator LoadDemonTwinArt(int generation){
        if(!sealWarriorForm.template)yield return LoadDemonTwinForm(generation,"DemonTwinWarrior","n02K","Близнец-разрушитель",4.1f);
        if(generation==versusSerial&&!sealSorcererForm.template)
            yield return LoadDemonTwinForm(generation,"DemonTwinSorcerer","n02L","Близнец-опустошитель",4.0f);
    }

    IEnumerator LoadDemonTwinForm(int generation,string name,string code,string title,float height){
        byte[] bytes=null;
        var asset=Resources.Load<TextAsset>("WinterBattle/"+name);
        if(asset){bytes=asset.bytes;Resources.UnloadAsset(asset);}
        else if(!Application.isMobilePlatform){
            var path=MobileContent.Media("Frontend/"+name+".glb");
            if(File.Exists(path))bytes=File.ReadAllBytes(path);
        }
        if(bytes==null)yield break;
        var load=ImportRitualActor(bytes,code,title,1,height,0,true,mipmaps:true);
        while(!load.IsCompleted)yield return null;
        if(load.IsFaulted){Debug.LogWarning("CF_DEMON_TWIN_IMPORT "+code+" "+load.Exception.GetBaseException().Message);yield break;}
        var model=load.Result;
        if(generation!=versusSerial){ReleaseRitualArt(model.Item1,model.Item2,model.Item3);yield break;}
        if(code=="n02K")sealWarriorForm=model;else sealSorcererForm=model;
    }

    void DressDemonTwinPaint(PcModel view){
        DressTrialPaint(view,"twins",view.raw=="n02K"?"DemonTwinWarrior":"DemonTwinSorcerer");
    }

    void DisposeDemonTwinArt(){
        ReleaseRitualArt(sealWarriorForm.template,sealWarriorForm.importer,sealWarriorForm.materials);
        ReleaseRitualArt(sealSorcererForm.template,sealSorcererForm.importer,sealSorcererForm.materials);
    }

    GameObject DemonicTwinPrefab(int team,string code){
        team=HumanMatch.SideOf(team);
        if(HdModels.Active&&HdModels.Model(code,team) is GameObject hd&&hd)return hd;
        if(chaosPack&&raceIndices[4].TryGetValue(code,out int chaosRow))
            return CatalogModel(4,team,chaosRow,code,false);
        if(!ultimatePack||!raceIndices[12].TryGetValue(code,out int ultimateRow))return null;
        return CatalogModel(12,team,ultimateRow,code,false);
    }

    void LoadDemonicTwinAtlases(){
        if(!sealBladeAtlas)sealBladeAtlas=LoadProtocolTexture("SealBladeAtlas","png",TextureFormat.RGBA32,true);
        if(!sealCasterAtlas)sealCasterAtlas=LoadProtocolTexture("SealCasterAtlas","png",TextureFormat.RGBA32,true);
    }

    void ApplyDemonicTwinAtlas(PcModel view){
        if(view.DemonicTwinSkin)return;
        if(view.reforged){
            view.SetEffectTint(new Color(1.13f,.64f,.69f));
            view.DemonicTwinSkin=true;
            return;
        }
        LoadDemonicTwinAtlases();
        var atlas=view.raw=="n02L"?sealCasterAtlas:view.raw=="n02K"?sealBladeAtlas:null;
        if(!atlas)return;
        foreach(var skin in view.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var slots=skin.sharedMaterials;
            bool changed=false;
            for(int i=0;i<slots.Length;i++){
                var original=slots[i];
                if(!original||!original.HasProperty(SealMainTexture)||original.mainTexture is not Texture2D tex||
                    i!=0||tex.width!=128||tex.height!=128)continue;
                if(!sealGuardMaterials.TryGetValue(original,out var material)){
                    material=new Material(original){mainTexture=atlas};
                    sealGuardMaterials.Add(original,material);
                }
                slots[i]=material;changed=true;
            }
            if(changed){skin.sharedMaterials=slots;view.DemonicTwinSkin=true;}
        }
    }

    void DrawChaosSealHud(){
        bool locked=SpectatorSceneReady?(bool?)spectatorBoss?["locked"]==true:match.ChaosSealLocked;
        bool finale=SpectatorSceneReady?(bool?)spectatorBoss?["finale"]==true:match.ChaosSealFinale;
        int alive=SpectatorSceneReady?(int?)spectatorBoss?["alive"]??0:match.SealDemonsAlive;
        int total=SpectatorSceneReady?(int?)spectatorBoss?["total"]??0:match.SealDemonsTotal;
        float left=SpectatorSceneReady?(float?)spectatorBoss?["left"]??0:match.SealTimeLeft;
        string target=SpectatorSceneReady?(string)spectatorBoss?["target"]:match.SealWarningActive?match.SealTargetName:null;
        if(sealTimeFrame)GUI.DrawTexture(SealHud,sealTimeFrame,ScaleMode.StretchToFill,true);
        else{Fill(SealHud,new Color(.09f,.026f,.035f,.96f));Border(SealHud,HumanMatch.SealEmber,1);}
        sealTitleStyle??=new GUIStyle(heading){alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
        sealClockStyle??=new GUIStyle(heading){alignment=TextAnchor.MiddleRight,padding=new RectOffset()};
        var tint=locked||target!=null?HumanMatch.SealViolet:new Color(1,.67f,.32f);
        sealTitleStyle.normal.textColor=tint;
        sealClockStyle.normal.textColor=tint;
        float start=SealHud.x+84,y=SealHud.y;
        FitBossText(new Rect(start,y+14,190,28),SealTitle,sealTitleStyle,22);
        string clock=locked?$"{alive}/{total}":TimeSpan.FromSeconds(Mathf.CeilToInt(left)).ToString(@"mm\:ss");
        FitBossText(new Rect(SealHud.xMax-91,y+13,67,32),clock,sealClockStyle,25);
        bool expert=SpectatorSceneReady?HumanMatch.IsExpertTrial(SpectatorChallengeId):match.ExpertTrial;
        int giftIn=SpectatorSceneReady?(int?)spectatorBoss?["gift_in"]??5:match.SealKillsUntilGift;
        string status=locked?"Замок запечатан · Стражи":target!=null?(expert?"Сотрёт всех · ":"Под Печатью · ")+target:
            $"Дар Хаоса через {giftIn} убийств";
        FitBossText(new Rect(start,y+45,SealHud.xMax-start-24,24),status,small,15);
        var gauge=new Rect(start,y+73,SealHud.xMax-start-27,3);
        Fill(gauge,new Color(.36f,.26f,.26f,.9f));
        float progress=locked?alive/(float)Mathf.Max(1,total):left/(target!=null?HumanMatch.SealWarning:match.Elapsed<120?120:75);
        Fill(new Rect(gauge.x,gauge.y,gauge.width*Mathf.Clamp01(progress),gauge.height),tint);
    }

    void ClearChaosSeal(){
        if(sealAudio)sealAudio.Stop();
        if(sealDarkness)Destroy(sealDarkness);
        sealAudio=null;sealDarkness=null;sealHeardCast=0;
        foreach(var pair in sealGroundOriginal)if(pair.Key)pair.Key.sharedMaterial=pair.Value;
        foreach(var material in sealGround.Values)Destroy(material);
        sealGround.Clear();sealGroundOriginal.Clear();
        foreach(var material in sealGuardMaterials.Values)Destroy(material);
        sealGuardMaterials.Clear();
        if(sealBladeAtlas)Destroy(sealBladeAtlas);
        if(sealCasterAtlas)Destroy(sealCasterAtlas);
        if(sealRockAtlas)Destroy(sealRockAtlas);
        if(sealTimeFrame)Destroy(sealTimeFrame);
        sealBladeAtlas=sealCasterAtlas=sealRockAtlas=sealTimeFrame=null;
        if(sealScene){sealScene.SetActive(false);Destroy(sealScene);}
        if(sealRingMaterial)Destroy(sealRingMaterial);
        if(sealGlowMaterial)Destroy(sealGlowMaterial);
        if(sealPlumeMaterial)Destroy(sealPlumeMaterial);
        if(sealSparkMaterial)Destroy(sealSparkMaterial);
        if(sealSparkTexture)Destroy(sealSparkTexture);
        if(sealVentQuad)Destroy(sealVentQuad);
        sealGlowMaterial=sealPlumeMaterial=sealSparkMaterial=null;
        sealVentQuad=null;sealSparkTexture=null;sealVentBlock=null;
        sealScene=null;sealActors=null;sealCaster=sealBlade=null;sealSparks=null;sealRingMaterial=null;sealIntro=false;
        sealSigils=sealSpirals=null;sealShockwave=null;
        Array.Clear(sealRings,0,sealRings.Length);
        Array.Clear(sealVentGlows,0,sealVentGlows.Length);
        Array.Clear(sealVentPlumes,0,sealVentPlumes.Length);
    }
}
}
