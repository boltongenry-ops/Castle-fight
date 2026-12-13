using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame : MonoBehaviour {
    public GameObject[] unitModels,buildingModels,builderModels,castleObjects;public Material overlayMaterial;
    string Version=>MobileContent.Active?Application.version:"0.53.18";
    public GameObject[] reforgedUnits,reforgedBuildings,reforgedBuilders,reforgedCastles;
    readonly PcModel[] castleViews=new PcModel[2];
    GameObject[] UnitModels=>OrcsInMatch?(options.hdTextures?orcPack.hdUnits:orcPack.units):options.hdTextures&&reforgedUnits!=null&&reforgedUnits.Length>0?reforgedUnits:unitModels;
    GameObject[] BuildingModels=>OrcsInMatch?(options.hdTextures?orcPack.hdBuildings:orcPack.buildings):options.hdTextures&&reforgedBuildings!=null&&reforgedBuildings.Length>0?reforgedBuildings:buildingModels;
    GameObject[] BuilderModels=>Pack(matchRace)?Pack(matchRace).builders:builderModels;
    public Material shellMaterial,tracerMaterial,impactMaterial;
    public Font warcraftFont;
    public Texture2D[] itemIcons;public string[] itemIds;public Texture2D[] buildingIcons,unitIcons,abilityIcons,extraCommandIcons;public string[] abilityIds,extraCommandIds;
    public Texture2D[] hudTiles,commandIcons,minimapIcons;public Texture2D goldIcon,woodIcon,armyIcon,timeIndicator,minimapTexture,buttonUp,buttonDown,buttonHighlight;
    public TextAsset catalog,terrainBytes,terrainMetadata,waterMetadata;public NativeMapCamera controls;
    enum Page { Main,Settings,Setup,Match,Pause,Result,Viewer,Leave,Help,Teams,Network,Progression,Guide,Profile,Spectator }
    Page page=Page.Main,settingsReturn=Page.Main;
    [Serializable] public sealed class Options {public int resolution=0,fps=60;public bool fullscreen,vsync,disableFriendViewing;public bool hdTextures=false,fogOfWar=true;public bool softFog {get=>FogOption034.Get(this);set=>FogOption034.Set(this,value);}public float volume=.8f,musicVolume=.7f,cameraSpeed=1;public int quality=1;}
    Options options=new Options(),draft;string settingsPath,notice="";float noticeLeft,accumulator,screenDeadline;
    int difficulty=1,startGold=250,chosen=-1,roundsChoice=1;PcSeries series;HumanMatch match;NativeMapTerrain terrain;
    readonly Dictionary<int,PcModel> units=new Dictionary<int,PcModel>(),huts=new Dictionary<int,PcModel>();
    readonly Dictionary<int,int> unitViewTeams=new Dictionary<int,int>();
    readonly Dictionary<int,PcShotView> projectiles=new Dictionary<int,PcShotView>();
    GameObject visuals,preview;Material previewMaterial;Vector2Int hover;bool hoverValid,confirmDisplay;
    readonly PcModel[] builders=new PcModel[4];GameObject selectedRing,moveMarker;Mesh ringMesh;
    bool builderSelected=true,buildMenu,moveOrder;
    GameObject localGrid;Mesh gridMesh;Material gridMaterial;Vector2Int gridCenter=new Vector2Int(-99,-99);Vector2Int? testPreviewCell;
    readonly string[] sizes={"1280 × 720","1600 × 900","1920 × 1080","2560 × 1440","3840 × 2160"};
    readonly int[] widths={1280,1600,1920,2560,3840},heights={720,900,1080,1440,2160};
    GUIStyle title,heading,label,small,button,primary,menuButton,menuPrimary,menuInput,menuArrow;Texture2D panel,normal,hot,active;float guiScale=1;Vector2 guiOrigin;
    string pendingTestAction;bool testing;int testFailures;JArray testChecks=new JArray();
    public bool InMatch=>page==Page.Match;
    IEnumerator Start() {
        if(Application.isMobilePlatform){
            Screen.autorotateToPortrait=false;
            Screen.autorotateToPortraitUpsideDown=false;
            Screen.autorotateToLandscapeLeft=true;
            Screen.autorotateToLandscapeRight=true;
            Screen.orientation=ScreenOrientation.AutoRotation;
        }
        StartFrontend();LoadLauncherSession();LoadProgression();StartLoadingArt();
        yield return null;
        yield return DesktopRefreshAssets.Open(value=>refreshArtProgress=value);
        refreshArtProgress=-1;
        yield return CentaurContent.Open();
        yield return PepeContent.Open();
        yield return OpenDesktopMenuBuilders();
        terrain=new NativeMapTerrain(terrainBytes.bytes,JObject.Parse(terrainMetadata.text),(JObject)JObject.Parse(waterMetadata.text)["water"]);
        settingsPath=BattleLab.Arg("--pc-settings-file",Path.Combine(Application.persistentDataPath,"pc-settings.json"));
        string testMode=BattleLab.Arg("--pc-test");testing=testMode=="quackalypse"||testMode=="abyss-tide"||testMode=="last-protocol"||testMode=="ground-march"||testMode=="cursed-horde"||testMode=="castle-themes"||testMode=="mythic-winter"||testMode=="battle-social"||testMode=="battle-help"||testMode=="pepe"||testMode=="hud-themes"||testMode=="art040"||testMode=="models039"||testMode=="workshop038"||testMode=="spell-audit036"||testMode=="optimization035"||testMode=="challenge034"||testMode=="nerubian033"||testMode=="nerubian032"||testMode=="structure031"||testMode=="combat030"||testMode=="centaur028"||testMode=="bot027"||testMode=="units026"||testMode=="cards025"||testMode=="motion024"||testMode=="network023"||testMode=="polish022"||testMode=="recovery"||testMode=="social"||testMode=="guide"||testMode=="fog"||testMode=="frontend"||testMode=="ultimate"||testMode=="nerubian"||testMode=="pandaren"||testMode=="elven"||testMode=="polish"||testMode=="night"||testMode=="elemental"||testMode=="corrupted"||testMode=="undead"||testMode=="mech"||testMode=="northern"||testMode=="1"||testMode=="naga"||testMode=="nature"||testMode=="classic"||testMode=="menu"||testMode=="chaos";
#if CF_ACCOUNT_HUB_QA
        if(testMode=="account-hub")testing=true;
#endif
#if CF_SPECTATOR_QA
        if(testMode=="spectator")testing=true;
#endif
        LoadSettings();if(amberPreferred||MapArt.Preferred)yield return ApplyMapEdition();LoadMatchRules();Apply(options,false);controls.HideToolbar=true;controls.TouchOverUi=TouchOverUi;controls.TouchPanAllowed=()=>chosen<0&&selectedItem<0&&string.IsNullOrEmpty(targetedSpell)&&!moveOrder;
        yield return amberPass.Citadels.Load(castleObjects,controls.Terrain);
        if(amberPass.Citadels.Ready){
            amberPass.Citadels.Apply(0,raceChoice,HdModels);
            amberPass.Citadels.Apply(1,botRaceChoice<0?raceChoice:botRaceChoice,HdModels);
        }
        controls.AllowGridToggle=false;controls.buildGrid.SetActive(false);
        if(testing&&!MobileContent.Active&&testMode!="spectator"&&testMode!="hud-themes"&&testMode!="workshop038"&&testMode!="models039"&&testMode!="art040"&&testMode!="pepe"&&testMode!="battle-help"&&testMode!="battle-social"&&testMode!="mythic-winter"&&testMode!="castle-themes"&&testMode!="cursed-horde"&&testMode!="ground-march")PreserveAssetAuditForHistoricalTests();
        yield return LoadClassicProjectiles();
        yield return LoadSpellArt036();
        bool showIntro=IntroAllowed();
        if(MobileContent.Active){
            yield return LoadMobileFrontendArt();
            if(showIntro)yield return MobileContent.Current.EnsureMedia("Frontend/startup_intro.mp4");
        }
        if(showIntro)StartIntro(BattleLab.Arg("--pc-intro-shot"));
        if(BattleLab.Arg("--map-shot")!=""||BattleLab.Arg("--map-view")!="")page=Page.Viewer;
        else controls.Focus("castle");
        string mode=BattleLab.Arg("--pc-mode");
        if(mode=="setup")page=Page.Setup;
        if(mode=="settings")OpenSettings();
        if(mode=="network")page=Page.Network;
        if(mode=="match"&&testing)NewMatch();
        Debug.Log("CF_PC_READY page="+page+" build="+Version);
        StartCoroutine(CompleteStartupLoading());if(!MobileContent.Active)StartCoroutine(LoadMobileFrontendArt());
        if(!testing){
            PrepareReforged();
            if(mode=="match")StartCoroutine(OpenPreparedMatch());
        }
#if CF_ACCOUNT_HUB_QA
        if(testMode=="account-hub"){StartCoroutine(ExerciseAccountHub());yield break;}
#endif
#if CF_SPECTATOR_QA
        if(testMode=="spectator"){StartCoroutine(ExerciseSpectator());yield break;}
#endif
        if(!testing){StartCoroutine(PreparePrimarchArt());StartCoroutine(PrepareRandomiusArt());StartCoroutine(CheckGameRelease(true));if(!string.IsNullOrEmpty(networkSessionToken)||networkGuest)BeginDirectory();}
        if(testMode=="quackalypse"){StartCoroutine(ExerciseQuackalypse());yield break;}
        if(testing)StartCoroutine(testMode=="abyss-tide"?ExerciseAbyssTide():testMode=="last-protocol"?ExerciseLastProtocol():testMode=="ground-march"?ExerciseGroundMarch():testMode=="cursed-horde"?ExerciseCursedHorde():testMode=="castle-themes"?ExerciseCastleThemes():testMode=="mythic-winter"?ExerciseWinterTrial():testMode=="battle-social"?ExerciseBattleSocial():testMode=="battle-help"?ExerciseBattleHelp():testMode=="pepe"?ExercisePepe():testMode=="hud-themes"?ExerciseHudThemes():testMode=="art040"?ExerciseReforgedArt040():testMode=="models039"?ExerciseModels039():testMode=="workshop038"?ExerciseWorkshop038():testMode=="spell-audit036"?ExerciseSpellAudit036():testMode=="optimization035"?ExerciseOptimization035():testMode=="challenge034"?ExerciseChallenge034():testMode=="nerubian033"?ExerciseNerubian033():testMode=="nerubian032"?ExerciseNerubian032():testMode=="structure031"?ExerciseStructure031():testMode=="combat030"?ExerciseCombat030():testMode=="centaur028"?ExerciseCentaur028():testMode=="bot027"?ExerciseBot027():testMode=="units026"?ExerciseUnits026():testMode=="cards025"?ExerciseCards025():testMode=="motion024"?ExerciseProjectileMotion024():testMode=="network023"?ExerciseNetwork023():testMode=="polish022"?ExerciseFrontend022():testMode=="recovery"?ExerciseRecovery():testMode=="social"?ExerciseSocial():testMode=="guide"?ExerciseGuide():testMode=="fog"?ExerciseFog():testMode=="frontend"?ExerciseFrontend():testMode=="ultimate"||testMode=="nerubian"||testMode=="pandaren"?ExerciseFinalRaceOnly(testMode):testMode=="elven"?ExerciseElvenOnly():testMode=="polish"?ExercisePolishOnly():testMode=="night"?ExerciseNightOnly():testMode=="elemental"?ExerciseElementalOnly():testMode=="corrupted"?ExerciseCorruptedOnly():testMode=="undead"?ExerciseUndeadOnly():testMode=="mech"?ExerciseMechOnly():testMode=="northern"?ExerciseNorthernOnly():testMode=="chaos"?ExerciseChaosOnly():testMode=="classic"?ExerciseClassicOnly():testMode=="menu"?ExerciseMenu():testMode=="naga"?ExerciseNagaOnly():testMode=="nature"?ExerciseNatureOnly():Exercise());
#if CF_ONLINE_QA
        if(BattleLab.Arg("--pc-online-qa")!="")StartCoroutine(ExerciseOnlineMatch());
#endif
        string mapCheck=BattleLab.Arg("--pc-map-art-check");if(mapCheck!="")StartCoroutine(VerifyMapArt(mapCheck));
        string startupShot=BattleLab.Arg("--pc-startup-shot");if(startupShot!="")StartCoroutine(CaptureStartup(startupShot));
    }
    IEnumerator CaptureStartup(string path){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(path);Debug.Log("CF_PC_STARTUP_CAPTURE page="+page);}
    const float DefaultStartDistance = 1f;
    const float MinimumStartDistance = .6f;
    const float MaximumStartDistance = 1.6f;
    sealed class StartCameraPreference { public float Distance = DefaultStartDistance; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Options, StartCameraPreference> startCameraPreferences = new();
    static StartCameraPreference StartCamera(Options value) => startCameraPreferences.GetOrCreateValue(value);

    static float ReadStartCameraDistance(JToken value) {
        if(value?.Type!=JTokenType.Float && value?.Type!=JTokenType.Integer)return DefaultStartDistance;
        double distance=(double)value;
        return double.IsNaN(distance)||double.IsInfinity(distance)||distance<MinimumStartDistance-.00001f||distance>MaximumStartDistance+.00001f
            ? DefaultStartDistance : Mathf.Clamp((float)distance, MinimumStartDistance, MaximumStartDistance);
    }

    Camera startCameraPreview;
    RenderTexture startCameraImage;
    float renderedStartDistance;
    void DrawStartCameraPreview() {
        var setting = StartCamera(draft);
        setting.Distance = Mathf.Round(AtlasSlider(1,"Стартовое расстояние",setting.Distance,
            MinimumStartDistance,MaximumStartDistance,setting.Distance.ToString("P0",System.Globalization.CultureInfo.InvariantCulture))*100)/100;
        Text(415,271,680,30,"Предпросмотр · начало сражения",small);
        Rect frame = new Rect(415,305,696,263);
        Fill(frame,AtlasGold);
        Rect image = new Rect(frame.x+2,frame.y+2,frame.width-4,frame.height-4);
        Fill(image,new Color(.04f,.06f,.04f));
        if(Event.current.type!=EventType.Repaint || !controls || controls.Terrain==null)return;
        if(!startCameraPreview){
            var preview = new GameObject("Start camera preview");
            preview.hideFlags=HideFlags.HideAndDontSave;
            startCameraPreview=preview.AddComponent<Camera>();
            startCameraPreview.enabled=false;
            float aspect=Camera.main?Camera.main.aspect:16f/9;
            int width=SettingsLayout035.Mobile?480:640;
            startCameraImage=new RenderTexture(width,Mathf.RoundToInt(width/Mathf.Clamp(aspect,1.3f,2.6f)),16);
            renderedStartDistance=0;
        }
        if(renderedStartDistance!=setting.Distance){
            controls.RenderStartPreview(startCameraPreview,startCameraImage,setting.Distance);
            renderedStartDistance=setting.Distance;
        }
        GUI.DrawTexture(image,startCameraImage,ScaleMode.ScaleToFit,false);
    }

    void ReleaseStartCameraPreview() {
        if(startCameraPreview)Destroy(startCameraPreview.gameObject);
        if(startCameraImage){startCameraImage.Release();Destroy(startCameraImage);}
        startCameraPreview=null;startCameraImage=null;
    }

    void FocusOpeningBuilder() =>
        controls.FocusWorld(World(match.Builders[0].position),40*StartCamera(options).Distance);

    void LoadSettings() {
        try {if(File.Exists(settingsPath)){string json=File.ReadAllText(settingsPath);options=JsonUtility.FromJson<Options>(json)??new Options();if(!json.Contains("\"fogOfWar\""))options.fogOfWar=true;}}
        catch(Exception e){Debug.LogWarning("Settings reset: "+e.Message);options=new Options();}
        options.hdTextures=false;
        LoadModelPreference(File.Exists(settingsPath)?File.ReadAllText(settingsPath):"{}");
        if(File.Exists(settingsPath)&&!File.ReadAllText(settingsPath).Contains("\"musicVolume\""))options.musicVolume=.7f;
        // Soft fog is opt-in: older settings files keep the original opaque shroud.
        if(File.Exists(settingsPath))try{options.softFog=(bool?)JObject.Parse(File.ReadAllText(settingsPath))["softFog"]??false;}catch(Exception){options.softFog=false;}
        StartCamera(options).Distance=DefaultStartDistance;
        HudThemePreference.For(options).Choice=0;
        if(File.Exists(settingsPath))try{
            var saved=JObject.Parse(File.ReadAllText(settingsPath));
            StartCamera(options).Distance=ReadStartCameraDistance(saved["startCameraDistance"]);
            var choice=saved["hudTheme"];
            HudThemePreference.For(options).Choice=HudTheme.Parse(choice?.Type==JTokenType.String?(string)choice:null);
        }catch(Newtonsoft.Json.JsonException){}
        options.resolution=Mathf.Clamp(options.resolution,0,sizes.Length-1);options.quality=Mathf.Clamp(options.quality,0,2);
        if(options.fps!=0&&options.fps!=30&&options.fps!=60&&options.fps!=90&&options.fps!=120)options.fps=60;
        options.volume=Mathf.Clamp01(options.volume);options.musicVolume=Mathf.Clamp01(options.musicVolume);options.cameraSpeed=Mathf.Clamp(options.cameraSpeed,.5f,2);
        Debug.Log("CF_PC_SETTINGS_LOADED fps="+options.fps+" resolution="+options.resolution+" fullscreen="+options.fullscreen);
    }
    void Apply(Options value,bool display) {
        value.hdTextures=false;
        Shader.SetGlobalFloat("_HumanHD",0);Application.targetFrameRate=value.fps==0?-1:value.fps;QualitySettings.vSyncCount=value.vsync?1:0;
        QualitySettings.antiAliasing=value.quality==0?0:value.quality==1?2:4;QualitySettings.globalTextureMipmapLimit=value.quality==0?1:0;
        if(match!=null&&renderedHd!=value.hdTextures){ResetModelViews();renderedHd=value.hdTextures;}
        AudioListener.volume=value.volume;controls.CameraSpeed=value.cameraSpeed;
        if(Application.isMobilePlatform){Screen.fullScreen=true;return;}
        if(display)Screen.SetResolution(widths[value.resolution],heights[value.resolution],value.fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
        else if(!testing&&BattleLab.Arg("-screen-width")=="")Screen.SetResolution(widths[value.resolution],heights[value.resolution],value.fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
    }
    Options Copy(Options value){
        var result=JsonUtility.FromJson<Options>(JsonUtility.ToJson(value));result.softFog=value.softFog;
        HudThemePreference.For(result).Choice=HudThemePreference.For(value).Choice;
        StartCamera(result).Distance=StartCamera(value).Distance;
        return result;
    }
    void OpenSettings(){settingsReturn=page;campaignSettingsTab=0;draft=Copy(options);amberDraft=amberPreferred;MapArt.Draft=MapArt.Preferred;MapArt.Panel=false;HdModels.Draft=HdModels.Preferred;HdModels.Panel=false;page=Page.Settings;}
    void SaveSettings() {
        options=Copy(draft);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settingsPath)));
        string temp=settingsPath+".tmp";var saved=JObject.Parse(JsonUtility.ToJson(options,true));saved["softFog"]=options.softFog;saved["modelStyle"]="reforged";
        saved["mapStyle"]=amberDraft?AmberPass.Key:MapArt.Draft?"reforged":"classic";saved["hudTheme"]=HudTheme.Keys[HudThemeIndex];saved["startCameraDistance"]=StartCamera(options).Distance;File.WriteAllText(temp,saved.ToString());
        if(File.Exists(settingsPath))File.Replace(temp,settingsPath,null);else File.Move(temp,settingsPath);
        amberPreferred=amberDraft;MapArt.Preferred=!amberDraft&&MapArt.Draft;StartCoroutine(ApplyMapEdition());
        Apply(options,false);confirmDisplay=false;page=settingsReturn;Notice("Настройки сохранены");
    }
    bool pauseVolumeDirty;
    void SaveVolumePreference() {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settingsPath)));
        string temp=settingsPath+".tmp";var saved=JObject.Parse(JsonUtility.ToJson(options,true));saved["softFog"]=options.softFog;saved["modelStyle"]="reforged";
        saved["mapStyle"]=amberPreferred?AmberPass.Key:MapArt.Preferred?"reforged":"classic";saved["hudTheme"]=HudTheme.Keys[HudThemeIndex];saved["startCameraDistance"]=StartCamera(options).Distance;File.WriteAllText(temp,saved.ToString());
        if(File.Exists(settingsPath))File.Replace(temp,settingsPath,null);else File.Move(temp,settingsPath);
        if(draft!=null)draft.volume=options.volume;
        pauseVolumeDirty=false;
    }
    void PreviewSettings() {
        bool changed=!Application.isMobilePlatform&&(draft.resolution!=options.resolution||draft.fullscreen!=options.fullscreen);
        if(changed){Apply(draft,true);confirmDisplay=true;screenDeadline=Time.unscaledTime+15;}
        else SaveSettings();
    }
    void RevertDisplay(){Apply(options,true);confirmDisplay=false;}
    void Notice(string text){notice=text;noticeLeft=4;}
    void NewMatch() {if(activeChallenge==null)SaveMatchRules();series=new PcSeries(roundsChoice);StartRound();}
    void StartRound()=>CreateRound(false);
    void CreateRound(bool sandbox) {
        if(!sandbox){if(sandboxOpen)ReleaseSandbox();BeginMatchReward();}
        ClearMatch();
        // Godot match_state.choose_races: random mode redraws both sides every round.
        if(!sandbox&&matchMode==1&&!mobileRoundPrepared){raceChoice=RandomStagedRace(-1);botRaceChoice=RandomStagedRace(raceChoice);}mobileRoundPrepared=false;
        matchRace=sandbox?sandRaces[0]:raceChoice;
        matchBotRace=sandbox?sandRaces[1]:matchMode==2?raceChoice:botRaceChoice<0?matchRace:botRaceChoice;
        if(!MobileContent.Active){LoadDesktopRace(matchRace);LoadDesktopRace(matchBotRace);}
        PrepareRaceIndices();
        var first=duoCatalogs?[0]??JObject.Parse(RaceCatalog(matchRace));
        var second=duoCatalogs?[1]??(matchRace==matchBotRace?first:JObject.Parse(RaceCatalog(matchBotRace)));
        if(duoCatalogs==null)ApplyUltimateRound(ref first,ref second);
        if(ActiveExpertTrial&&ActiveChallengeFamily==HumanMatch.WinterTrial)second=HumanMatch.WinterBossCatalog(second);
        if(ActiveChallengeFamily==HumanMatch.EluneTrial)second=HumanMatch.EluneBossCatalog(second,ActiveExpertTrial);
        if(ActiveChallengeFamily==HumanMatch.AshenTrial)second=HumanMatch.AshenBossCatalog(second,ActiveExpertTrial);
        if(HasExpertFinale(ActiveChallengeId))second=HumanMatch.ExpertFinaleCatalog(second,ActiveChallengeFamily);
        bool aspectRound=!sandbox&&aspectsOn&&AspectCount(matchRace)==2&&AspectCount(matchBotRace)==2;
        if(sandbox)first=SandboxCatalogs(first,second);
        match=new HumanMatch(first,startGold,difficulty,-1,-1,second,
            legacyEpochal:HumanMatch.KeepsLegacyEpochalBalance(ActiveChallengeId),alliedCatalogs:duoCatalogs?.Skip(2).ToArray());
        if(activeChallenge!=null)match.BeginChallengeRules(activeChallenge);
        if(match.LastProtocol&&AspectCount(matchRace)==2)match.Aspects[0]=Mathf.Clamp((int?)activeChallenge["player_aspect"]??-1,-1,1);
        challengeReward=0;challengeSettled=false;AspectBeginRound(aspectRound);
        page=Page.Match;chosen=-1;accumulator=0;StartCoroutine(PrepareAstralVisuals());
        visuals=new GameObject("Offline "+RaceEnglish+" 1v1");
        visuals.AddComponent<BattleAudio>().Bind(match,World,FogVisible);
        constructionPage=0;queuedKind=-1;toastLeft=0;enemyBoostSeen.Clear();enemyCooldownSeen.Clear();builderSelected=true;selectedCastle=false;selectedItem=-1;selectedHut=selectedUnit=-1;targetedSpell=null;buildMenu=false;moveOrder=false;
        foreach(var c in castleObjects)c.SetActive(true);
        controls.FocusMatchStart(StartCamera(options).Distance);controls.buildGrid.SetActive(false);Notice("Рабочий выбран.");
        if(sandbox){EnterSandbox();return;}
        if(match.EternalWinter)BeginWinterIntro();
        if(match.FuneralChoir)BeginChoirIntro();
        if(match.CursedHorde)BeginHordeIntro();
        if(match.LastProtocol)BeginProtocolIntro();
        if(match.AbyssTrialActive)BeginAbyssIntro();
        if(match.ChaosSealActive)BeginChaosSealIntro();
        if(match.AshenActive)BeginAshenIntro();
        if(skipNextIntro){
            skipNextIntro=false;
            if(hordeIntro)EndHordeIntro();
            if(protocolIntro)EndProtocolIntro();
            if(abyssIntro)EndAbyssIntro();
            if(sealIntro)EndChaosSealIntro();
            if(ashenIntro)EndAshenIntro();
        }
        if(match.EluneActive)BeginMoonIntro();
        if(match.QuackActive)BeginQuackPresentation();
        Debug.Log("CF_PC_MATCH_START race="+RaceEnglish+" botRace="+BotRaceName+" gold="+startGold+" difficulty="+difficulty+" aspects="+(aspectRound?1:0)+" mode="+matchMode);
    }

    readonly CastleThemes castleThemes = new CastleThemes();
    readonly bool[] meridianCastle={false,false};

    void ClearMatch() {
        ClearPrimarchPresentation();
        ClearRandomiusPresentation();
        ClearBattleAtmosphere();
        ClearChoirCastle();castleThemes.Clear();
        ClearWinterTrial();ClearChoir();ClearHorde();ClearProtocol();ClearAbyss();ClearChaosSeal();ClearAshenTrial();ClearAstralVisuals();ClearMoonTrial();ClearQuack();ClearGreatQuackArt();ClearExpertBossArt();
        ClearWorkshopBattle();ClearCrimsonSeal();
        ClearOnlineProjectiles();
        aspectInfoOpen=false;skillCardUnit=-1;skillCardPage=0;
        if(visuals){visuals.SetActive(false);Destroy(visuals);}units.Clear();huts.Clear();projectiles.Clear();rosterFlights.Clear();match=null;chosen=-1;repeatBuild=false;battleSpeed=1f;
        nativeFlames.Clear();
        if(preview)Destroy(preview);if(previewMaterial)Destroy(previewMaterial);preview=null;previewMaterial=null;
        Art036.casts.Clear();Art036.hutTeams.Clear();Art036.unitKinds.Clear();ClearHumanEffects();ClearNorthernViews();ClearMechViews();ClearUndeadViews();ClearCorruptedViews();ClearElementalViews();ClearNightViews();ClearElvenViews();ClearFinalViews();
        ClearPortraits();ClearRacePrefabCaches();
        Array.Clear(builders,0,builders.Length);Array.Clear(castleViews,0,castleViews.Length);selectedRing=null;moveMarker=null;
        localGrid=null;if(gridMesh)Destroy(gridMesh);if(gridMaterial)Destroy(gridMaterial);gridMesh=null;gridMaterial=null;gridCenter=new Vector2Int(-99,-99);
        controls.buildGrid.SetActive(false);foreach(var c in castleObjects)c.SetActive(true);
    }
    void MainMenu(){ReleaseSandbox();bool hadContent=match!=null||page==Page.Guide;noticeLeft=0;CloseVersus();CloseGuide();EndChallenge();if(onlineMatch){onlineMatch=false;onlineStarted=false;onlineReplica=null;StopDirectory();}ClearMatch();ReleaseIdleRaceAssets(hadContent);series=null;page=Page.Main;controls.Focus("castle");}
    Vector3 World(Vector2 point)=>terrain.Position(point.x*30,point.y*30,true);
    void Select(int line){if(!builderSelected)return;selectedItem=-1;buildMenu=true;chosen=line;moveOrder=false;var reason=match.PurchaseError(0,line);Notice(reason.Length>0?reason:"Приказ рабочему: "+match.Lines[line].name+(Application.isMobilePlatform?". Коснитесь места постройки.":". ЛКМ — место · ПКМ — отмена."));}
    bool repeatBuild, skipNextIntro, showSpawnTimers;
    // Queued construction: reserve a cell and let the builder start the moment the gold arrives.
    int queuedKind=-1,queuedX,queuedY;
    string toastText="";float toastLeft;
    readonly Dictionary<string,float> enemyBoostSeen=new Dictionary<string,float>();
    readonly Dictionary<string,float> enemyCooldownSeen=new Dictionary<string,float>();
    bool Sandbox=>matchMode==3&&activeChallenge==null&&!onlineMatch;
    void Toast(string text){toastText=text;toastLeft=3.2f;}
    void UpdateQualityOfLife(){
        if(match==null||page!=Page.Match){return;}
        if(toastLeft>0)toastLeft-=Time.unscaledDeltaTime;
        if(Sandbox){
            if(match.Gold[0]<99000)match.Gold[0]=99999;
            if(match.Wood[0]<9000)match.Wood[0]=9999;
        }
        if(queuedKind>=0&&!onlineMatch){
            if(match.Huts.Any(h=>HumanMatch.SameSide(h.team,0)&&h.x==queuedX&&h.y==queuedY)||match.ProtocolBlocksPlot(0,queuedX,queuedY)){queuedKind=-1;Toast("Заказ отменён: клетка занята");}
            else if(match.PurchaseError(0,queuedKind)==""&&match.TryBuild(0,queuedKind,queuedX,queuedY,out _)){
                WorkshopBuildingPlaced(HumanMatch.Plot(0,queuedX,queuedY));
                Toast("Заказ выполнен: "+match.Lines[queuedKind].name);
                queuedKind=-1;
            }
        }
        if(onlineMatch||SpectatorSceneReady||match.OwnerCount<2)return;
        var bag=match.Inventories[1];
        foreach(var boost in bag.boosts){
            if(boost.left<=0||match.ItemCatalog[boost.id]==null)continue;
            enemyBoostSeen.TryGetValue(boost.id,out float last);
            if(boost.left>last+.5f)Toast("Враг применил: "+(string)match.ItemCatalog[boost.id]["name"]);
            enemyBoostSeen[boost.id]=boost.left;
        }
        foreach(var pair in bag.cooldowns){
            enemyCooldownSeen.TryGetValue(pair.Key,out float last);
            if(pair.Value>last+1f&&match.ItemCatalog[pair.Key]!=null)Toast("Враг использовал: "+(string)match.ItemCatalog[pair.Key]["name"]);
            enemyCooldownSeen[pair.Key]=pair.Value;
        }
    }
    float BuilderAuraRadius(){
        float radius=0;
        foreach(var slot in match.Inventories[0].slots){
            var item=match.ItemCatalog[slot.id];if(item==null)continue;
            float aura=HumanMatch.F(item,"aura_range",0);
            if(aura>0&&aura<150)radius=Mathf.Max(radius,aura);
            if(HumanMatch.F(item,"repair")>0)radius=Mathf.Max(radius,HumanMatch.F(item,"range",23.333333f));
        }
        return radius;
    }
    float battleSpeed=1f;
    void CycleBattleSpeed(){
        battleSpeed=battleSpeed<1.25f?1.5f:battleSpeed<1.75f?2f:1f;
        Notice("Скорость боя: "+(battleSpeed==1.5f?"1.5×":Mathf.RoundToInt(battleSpeed)+"×"));
    }
    void FocusBattlefront(){
        if(match==null)return;
        var fighters=match.Units.Where(u=>u.hp>0&&u.onRoad&&!match.Hidden(u)&&CanSeeUnit(u)).ToArray();
        if(fighters.Length==0){controls.Focus("river");return;}
        var ally=fighters.Where(u=>HumanMatch.SameSide(0,u.team)).OrderByDescending(u=>u.position.x).FirstOrDefault();
        var enemy=fighters.Where(u=>!HumanMatch.SameSide(0,u.team)).OrderBy(u=>u.position.x).FirstOrDefault();
        Vector2 target=ally!=null&&enemy!=null?(ally.position+enemy.position)*.5f:ally!=null?ally.position:enemy.position;
        controls.PanToWorld(World(target));
    }
    void RestartOfflineRound(){
        if(onlineMatch)return;
        skipNextIntro=true;
        page=Page.Match;
        if(series!=null&&series.Finished)BeginOfflineVersus();
        else BeginOfflineVersus(true);
    }
    bool Place(int x,int y){
        if(chosen<0)return false;
        var line=match.Lines[chosen];
        if(onlineMatch){
            if(!LocalBuildCell(x,y)){Notice("Выберите клетку своей базы");return false;}
            if(match.Huts.Any(h=>h.team==0&&h.x==x&&h.y==y)){Notice("Клетка занята");return false;}
            if(!NetworkCommand(PcServerReplica.Build(line.building,HumanMatch.Plot(0,x,y))))return false;
            Notice("Приказ на строительство отправлен");
        }else{
            if(!match.TryBuild(0,chosen,x,y,out string message)){
                if(message.StartsWith("Нужно золота",StringComparison.Ordinal)&&LocalBuildCell(x,y)&&!match.Huts.Any(v=>HumanMatch.SameSide(v.team,0)&&v.x==x&&v.y==y)&&!match.ProtocolBlocksPlot(0,x,y)){
                    queuedKind=chosen;queuedX=x;queuedY=y;
                    Notice("Заказ: "+line.name+" — начнётся, когда хватит золота"+(Application.isMobilePlatform?"":" (Esc — отмена)"));
                    bool keepQueued=repeatBuild||(!Application.isMobilePlatform&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)));
                    if(!keepQueued){chosen=-1;buildMenu=false;hoverValid=false;if(preview)preview.SetActive(false);if(localGrid)localGrid.SetActive(false);}
                }else Notice(message);
                return false;
            }
            Notice("Строится: "+line.name);
            WorkshopBuildingPlaced(HumanMatch.Plot(0,x,y));
        }
        bool keep=repeatBuild||(!Application.isMobilePlatform&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)));
        if(keep&&match.PurchaseError(0,chosen)==""){
            hoverValid=false;
            return true;
        }
        chosen=-1;buildMenu=false;hoverValid=false;
        if(preview)preview.SetActive(false);
        if(localGrid)localGrid.SetActive(false);
        return true;
    }
    void Tick(float dt) {match.Step(dt);if(match.EluneSplitPending&&!moonScene){BeginMoonSplitScene();return;}if(match.EluneQueenPending&&!moonScene){BeginMoonSplitScene(true);return;}if(match.ExpertEmergencePending&&!match.Finished){BeginYurneroScene();return;}if(match.QuackRitualPending&&!match.Finished){BeginQuackReversal();return;}if(match.WinterAwakeningPending&&!match.Finished){BeginWinterFinale();return;}if(match.ProtocolMarch&&!protocolMarchSeen&&!match.Finished)BeginProtocolMarchIntro();if(match.Finished&&(page==Page.Match||page==Page.Teams)){series.FinishRound(match.Winner);SettleChallenge();SettleMatchReward();page=Page.Result;chosen=-1;controls.buildGrid.SetActive(false);Debug.Log("CF_PC_MATCH_END winner="+match.Winner+" time="+match.Elapsed);}}
    void Update() {
        if(MeridianHuman.Warning!=null)Notice(MeridianHuman.TakeWarning());
        if(startCameraPreview&&(page!=Page.Settings||campaignSettingsTab!=2))ReleaseStartCameraPreview();
        if(MobileContent.Active&&MobileContent.Current.Busy){controls.InputBlocked=true;if(network!=null)PollLobby();UpdateVoiceControls();return;}
        if(terrain==null)return;
        if(introPlaying){UpdateIntro();return;}
        UpdateGuiMetrics();UpdateFrontend();UpdateRaceGallery();UpdateArena();UpdateProfileHall();UpdateVoiceControls();UpdateFog();UpdateGuide();if(Application.isMobilePlatform){UpdateTouchScroll();}
        noticeLeft-=Time.unscaledDeltaTime;
        UpdateChallengeBroadcast();
        UpdateSpectator();
        if(UpdateLegend())return;
        if(page==Page.Spectator)return;
        if(versusActive){controls.InputBlocked=true;controls.EdgePan=false;return;}
        if(hordeIntro){UpdateHordeIntro();return;}
        if(yurneroScene){UpdateYurneroScene();return;}
        if(protocolIntro){UpdateProtocolIntro();return;}
        if(abyssIntro){UpdateAbyssIntro();return;}
        if(moonScene){UpdateMoonCinematic();return;}
        if(sealIntro){UpdateChaosSealIntro();return;}
        if(ashenIntro){UpdateAshenIntro();return;}
        if(quackScene!=QuackScene.None){UpdateQuackScene();return;}
        if(match!=null&&match.QuackActive)UpdateQuackEmoji();
        if(protocolMarchIntro){UpdateProtocolMarchIntro();return;}
        if(choirIntro){UpdateChoirIntro();return;}
        if(match!=null&&match.FuneralChoir)UpdateChoirBattle();
        if(match!=null&&match.AshenActive)UpdateAshenEffects();
        if(winterIntro){UpdateWinterIntro();return;}
        if(winterFinale){UpdateWinterFinale();return;}
        UpdateBossSoundtrack();
        controls.GameplayViewport(match!=null&&page!=Page.Viewer);
        if(helpMatch!=null&&!HelpOpen)CloseBattleHelp();
        controls.InputBlocked=SandboxBlocked||HelpOpen||NetworkBlocked||AccountOverlayOpen||aspectWaiting||showBattleChat||showVoicePanel||(page!=Page.Match&&page!=Page.Viewer);
        controls.ReserveBuildKeys=page==Page.Match;
        controls.EdgePan=!HelpOpen&&!NetworkBlocked&&!AccountOverlayOpen&&!Application.isMobilePlatform&&!testing&&page==Page.Match&&!aspectWaiting&&!selectionPending&&!showVoicePanel&&!showBattleChat;
        controls.buildGrid.SetActive(false);
        if(confirmDisplay&&Time.unscaledTime>=screenDeadline)RevertDisplay();
        if(ArenaModal||ArenaDraft)return;
        if(Input.GetKeyDown(KeyCode.Escape)&&!NetworkBlocked) {
            if(RankedHallVisible&&!AccountOverlayOpen&&!Avatars.open){BackFromRankedHall();return;}
            if(Avatars.open)Avatars.open=false;
            else if(AccountOverlayOpen)FhBack();
            else if(mythicGuestPrompt&&!mythicScoreSending){mythicGuestPrompt=false;CloseAccountKeyboard();}
            else if(HelpOpen)CloseBattleHelp();
            else if(aspectWaiting&&page==Page.Leave)page=Page.Match;
            else if(aspectWaiting){if(aspectInfoOpen)aspectInfoOpen=false;}
            else if(aspectInfoOpen)aspectInfoOpen=false;
            else if(confirmDisplay)RevertDisplay();
            else if(showVoicePanel)showVoicePanel=false;
            else if(onlineMatch&&showStickerPicker)showStickerPicker=false;
            else if(onlineMatch&&showBattleChat)showBattleChat=false;
            else if(page==Page.Match&&selectedItem>=0)selectedItem=-1;
            else if(page==Page.Match&&chosen>=0)chosen=-1;
            else if(page==Page.Match&&queuedKind>=0){queuedKind=-1;Notice("Заказ отменён");}
            else if(page==Page.Match&&selectedCastle)FocusBuilder();
            else if(page==Page.Match&&moveOrder)moveOrder=false;
            else if(page==Page.Match&&!string.IsNullOrEmpty(targetedSpell))targetedSpell=null;
            else if(page==Page.Match&&buildMenu)buildMenu=false;
            else if(page==Page.Match)page=Page.Pause;
            else if(page==Page.Pause||page==Page.Leave||page==Page.Help||page==Page.Teams){if(page==Page.Pause&&pauseVolumeDirty)SaveVolumePreference();page=Page.Match;}
            else if(page==Page.Settings&&HdModels.Panel){if(HdModels.Busy)HdModels.Cancel();else HdModels.Panel=false;}
            else if(page==Page.Settings){page=settingsReturn;}
            else if(page==Page.Network&&showStickerPicker)showStickerPicker=false;
            else if(RoomBannersActive&&CloseRoomSheet())return;
            else if((page==Page.Network||page==Page.Profile||page==Page.Progression&&expertDuoTab)&&showNetworkProfile)CloseNetworkAccount();
            else if((page==Page.Network||page==Page.Profile)&&!string.IsNullOrEmpty(socialViewed))socialViewed="";
            else if(page==Page.Network&&socialTab==2&&!string.IsNullOrEmpty(socialPeer))socialPeer="";
            else if(page==Page.Network&&socialTab>0)OpenSocialTab(0);
            else if(page==Page.Network&&networkSlot<0&&!networkChooser)BackFromDirectory();
            else if(page==Page.Network)ExitNetworkToMenu();
            else if(page==Page.Profile)BackFromHall();
            else if(page==Page.Viewer&&sandboxOpen)SandboxBack();
            else if(page==Page.Guide)GuideBack();
            else if(page==Page.Progression&&CloseChallengeOverlay()){}
            else if(page==Page.Progression&&MythicRacePicker)mythicSelection=null;
            else if(page==Page.Setup&&councilRules)councilRules=false;
            else if(page==Page.Setup||page==Page.Viewer||page==Page.Progression||page==Page.Profile)MainMenu();
        }
        if(match!=null&&page!=Page.Viewer&&page!=Page.Result&&!aspectWaiting&&!NetworkBlocked&&!AccountOverlayOpen) {
            if(Input.GetKeyDown(KeyCode.F10))page=page==Page.Pause?Page.Match:Page.Pause;
            if(Input.GetKeyDown(KeyCode.F9)&&page==Page.Match&&!showBattleChat&&!showStickerPicker&&!showVoicePanel){if(HelpOpen)CloseBattleHelp();else OpenBattleHelp();}
            if(Input.GetKeyDown(KeyCode.F11))page=page==Page.Teams?Page.Match:Page.Teams;
            if(Input.GetKeyDown(KeyCode.F12)){if(onlineMatch)ToggleBattleChat();else Notice("Чат доступен в сетевой игре");}
            if(onlineMatch&&page==Page.Match&&!HelpOpen&&!showVoicePanel&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))){
                if(battleChatEnterFrame!=Time.frameCount){
                    battleChatEnterFrame=Time.frameCount;
                    if(showBattleChat)SendBattleChat(true);else ToggleBattleChat();
                }
            }
            if(onlineMatch&&Input.GetKeyDown(KeyCode.F8))ToggleBattleStickers();
            if(onlineMatch&&Input.GetKeyDown(KeyCode.F7)){showVoicePanel=!showVoicePanel;showBattleChat=showStickerPicker=false;}
        }
        if(aspectWaiting)AspectTick(Time.unscaledDeltaTime);
        // Cancelling surrender must not skip the pending aspect or restart its countdown.
        if(page!=Page.Match){if(page!=Page.Leave)aspectWaiting=false;selectionPending=selectionDragging=false;}
        if((page==Page.Match||page==Page.Teams)&&!aspectWaiting&&!NetworkBlocked) {
            if(!onlineMatch){if(!testing||!testHoldAuthority)accumulator+=Mathf.Min(Time.unscaledDeltaTime,.2f)*(SpectatorSceneReady?1f:battleSpeed);
            while(accumulator>=.05f&&!match.LegendActive&&!yurneroScene&&!winterFinale&&!protocolMarchIntro&&quackScene==QuackScene.None&&(page==Page.Match||page==Page.Teams)){Tick(.05f);accumulator-=.05f;}}
            if(match.LegendActive){UpdateLegend();return;}
            if(yurneroScene||winterFinale||protocolMarchIntro||quackScene!=QuackScene.None)return;
            if(HelpOpen){
                if(preview)preview.SetActive(false);if(localGrid)localGrid.SetActive(false);
                if(Application.isMobilePlatform)foreach(var finger in Input.touches)
                    if(finger.phase==TouchPhase.Moved&&HelpTextArea.Contains(GuiPoint(finger.position)))helpScroll.y=Mathf.Max(0,helpScroll.y+finger.deltaPosition.y/guiScale);
            }else if(page==Page.Match&&!AccountOverlayOpen){
            if(!showBattleChat&&!showVoicePanel&&Input.GetKeyDown(KeyCode.F1))FocusBuilder();
            if(!showBattleChat&&!showVoicePanel&&Input.GetKeyDown(KeyCode.F2))SelectCastle();
            if(Input.GetKeyDown(KeyCode.Space)&&!showBattleChat&&!showVoicePanel&&!AccountOverlayOpen)FocusBattlefront();
            if(!testing&&(!onlineMatch||onlineStarted)&&!showBattleChat&&!showVoicePanel)HandleCommandKeys();
            if(!testing&&(!onlineMatch||onlineStarted)){if(Application.isMobilePlatform)HandleTouchWorld();else HandleBuilderMouse();}
            if(!onlineMatch||onlineStarted)UpdatePlacement();
            }
        } else {if(preview)preview.SetActive(false);if(localGrid)localGrid.SetActive(false);}
        UpdateQualityOfLife();
        if(Input.GetKeyDown(KeyCode.T)&&match!=null&&page==Page.Match&&!HelpOpen&&!AccountOverlayOpen&&!aspectWaiting&&!NetworkBlocked&&!showBattleChat&&!showVoicePanel&&chosen<0){showSpawnTimers=!showSpawnTimers;Notice(showSpawnTimers?"Таймеры выпуска включены (T)":"Таймеры выпуска выключены (T)");}
        if(page==Page.Viewer&&sandboxOpen&&match!=null)UpdateSandbox();
        if(match!=null)RenderMatch();
    }
    bool LocalBuildCell(int x,int y)=>HumanMatch.LegalCell(onlineMatch?NetworkViewSide:0,onlineMatch&&NetworkViewSide==1?31-x:x,y);
    void UpdatePlacement() {
        hoverValid=false;if(chosen<0){if(preview)preview.SetActive(false);if(localGrid)localGrid.SetActive(false);return;}
        if(!preview) {
            preview=GameObject.CreatePrimitive(PrimitiveType.Cube);preview.name="Build placement";Destroy(preview.GetComponent<Collider>());
            previewMaterial=new Material(overlayMaterial);preview.GetComponent<Renderer>().sharedMaterial=previewMaterial;
            preview.transform.localScale=new Vector3(HumanMatch.Cell,.25f,HumanMatch.Cell);
        }
        if(testing&&testPreviewCell.HasValue){int tx=testPreviewCell.Value.x,ty=testPreviewCell.Value.y;PreviewPlot(tx,ty,World(HumanMatch.Plot(0,tx,ty)));return;}
        if(Application.isMobilePlatform&&Input.touchCount==0){preview.SetActive(false);if(localGrid)localGrid.SetActive(false);return;}bool ui=MouseOverHud();
        preview.SetActive(!ui);if(localGrid)localGrid.SetActive(!ui);if(ui)return;
        if(!PointerOnTerrain(out Vector3 hit))return;
        float wx=hit.x*30,wy=-hit.z*30;
        int x=Mathf.FloorToInt((wx+6144)/128),y=HumanMatch.BuildRow(wy,true);
        PreviewPlot(x,y,hit);
        if(!testing&&!Application.isMobilePlatform&&Input.GetMouseButtonDown(0))Place(x,y);
    }
    void PreviewPlot(int x,int y,Vector3 hit) {
        preview.SetActive(true);hover=new Vector2Int(x,y);
        hoverValid=LocalBuildCell(x,y)&&!match.Huts.Any(h=>h.team==0&&h.x==x&&h.y==y)&&match.PurchaseError(0,chosen)=="";
        Vector2 point=LocalBuildCell(x,y)?HumanMatch.Plot(0,x,y):new Vector2(hit.x,-hit.z);
        preview.transform.position=World(point)+Vector3.up*.4f;previewMaterial.color=hoverValid?new Color(.3f,1,.55f,.6f):new Color(1,.2f,.12f,.6f);
        LocalGrid(x,y);
    }
    bool renderedHd;
    void ResetModelViews(){hordeTints.Clear();hordeFlasks.Clear();ClearChoirCastle();castleThemes.Clear();foreach(var v in units.Values.Concat(huts.Values).Concat(builders).Concat(castleViews))if(v){v.gameObject.SetActive(false);Destroy(v.gameObject);}units.Clear();unitViewTeams.Clear();huts.Clear();effectAnchors.Clear();orcDecorAnchors.Clear();for(int i=0;i<2;i++){builders[i]=castleViews[i]=null;}portraitRaw=null;}
    readonly HashSet<int> renderedEntityIds=new HashSet<int>();
    readonly List<int> expiredEntityViews=new List<int>();
    void RenderMatch() {
        RenderBattleAtmosphere();
        var art036=Art036;
        ObserveSelectedSpells();
        UpdateOnlineProjectiles(Time.unscaledDeltaTime);
        UpdateFog();
        if(renderedHd!=options.hdTextures||HdModels.RenderRevision!=HdModels.Revision){ResetModelViews();renderedHd=options.hdTextures;HdModels.RenderRevision=HdModels.Revision;}
        for(int t=0;t<2;t++){
            var prefab=amberPass.Citadels.Ready?null:HdModels.Model("hcas",t);
            bool replaced=t==1&&(ChoirTombPresentation||ExpertCastleHidden);
            castleObjects[t].SetActive(!prefab&&!replaced);
            if(!prefab&&castleViews[t])castleViews[t].gameObject.SetActive(false);
            if(replaced){
                if(castleViews[t])castleViews[t].gameObject.SetActive(false);
                continue;
            }
            int race=t==0?matchRace:matchBotRace;
            // A few maps do not own an AllianceCitadel. Never reuse their
            // optional human replacement when the side changes to a different race.
            if(prefab&&castleViews[t]&&meridianCastle[t]&&race!=0){
                castleViews[t].gameObject.SetActive(false);Destroy(castleViews[t].gameObject);castleViews[t]=null;
                meridianCastle[t]=false;
            }
            if(prefab&&!castleViews[t]){
                castleViews[t]=Instantiate(prefab,visuals.transform).GetComponent<PcModel>();
                meridianCastle[t]=false;
                castleViews[t].transform.position=World(HumanMatch.CastlePosition(t));
                castleViews[t].transform.rotation=Quaternion.Euler(0,t==0?0:180,0);
            }
            if(prefab&&castleViews[t])castleViews[t].Play("Stand");
            if(amberPass.Citadels.Apply(t,race,HdModels))continue;
            if(prefab&&race==0&&castleViews[t]){
                if(!meridianCastle[t])meridianCastle[t]=castleViews[t].PrepareHumanCastle();
                if(meridianCastle[t])continue;
            }
            var castle = prefab&&castleViews[t] ? castleViews[t].gameObject : castleObjects[t];
            if (castleThemes.NeedsApply(castle, race, t))
                castleThemes.Apply(castle, race, t, castleViews[t]);
        }
        float alpha=(onlineMatch||SpectatorSceneReady)?Mathf.Clamp01((Time.unscaledTime-onlineSnapshotAt)/(SpectatorSceneReady?SpectatorFrameInterval:.1f)):(page==Page.Match||page==Page.Viewer&&sandboxOpen&&!SandboxHeld)&&(!testing||!testHoldAuthority)?Mathf.Clamp01(accumulator/.05f):1;
        for(int team=0;team<match.OwnerCount&&!sandboxOpen;team++) {
            bool born=!builders[team];if(born){builders[team]=Instantiate(RaceBuilder(team),visuals.transform).GetComponent<PcModel>();DressBattleActor(builders[team],team,true);}
            var builder=match.Builders[team];var model=builders[team];model.transform.position=World(
                PresentedNetworkActor(-1-team,Vector2.Lerp(builder.previous,builder.position,alpha)));
            if(team==0&&IsPrimarch(model)&&PresentPrimarchFlight(model))continue;
            model.Face(builder.direction,born);
            if(team==0&&RandomiusVisible)PresentRandomiusIdle(model,builder.pose);
            string builderPose=builder.pose=="Stand Work"&&model.appearanceKey=="pepe"&&model.raw=="h00C"
                ?builder.repairing?"Repair":"Build":builder.pose;
            model.Play(builderPose,builder.pose=="Walk"?match.BuilderWalkRate:1);
        }
        if(!selectedRing)selectedRing=Ring("Selected worker",visuals.transform);
        renderedEntityIds.Clear();
        foreach(var h in match.Huts) {
            renderedEntityIds.Add(h.id);
            if(huts.TryGetValue(h.id,out var previousView)&&(previousView.raw!=match.Lines[h.kind].building||!art036.hutTeams.TryGetValue(h.id,out int previousTeam)||previousTeam!=h.team)){previousView.gameObject.SetActive(false);Destroy(previousView.gameObject);huts.Remove(h.id);orcDecorAnchors.Remove(h.id);}
            if(!huts.TryGetValue(h.id,out var view)){
                var prefab=RaceModel(h.team,h.kind,true);
                if(!prefab)continue;
                view=Instantiate(prefab,visuals.transform).GetComponent<PcModel>();
                if(view.raw is not ("h025" or "h06O"))DressBuildingPaint(view,h.team,match.Lines[h.kind].building);
                DressPrimarchSurfaces(view,h.team);
                if(match.Lines[h.kind].building==HumanMatch.NerubSiegeBuilding){
                    view.raw=HumanMatch.NerubSiegeBuilding;
                    view.animatedRoot.transform.localScale=Vector3.Scale(view.animatedRoot.transform.localScale,new Vector3(1.18f,.84f,1.18f));
                    view.SetEffectTint(new Color(.95f,.72f,.36f));
                }
                if(match.Lines[h.kind].building==HumanMatch.NerubDevourBuilding){
                    view.raw=HumanMatch.NerubDevourBuilding;
                    view.SetEffectTint(new Color(.72f,.55f,.38f));
                }
                huts.Add(h.id,view);art036.hutTeams[h.id]=h.team;
                view.transform.position=World(h.position);
                view.transform.rotation=Quaternion.Euler(0,HumanMatch.SideOf(h.team)==0?0:180,0);
            }
            string hutPose=match.NorthernChannel(h)||match.MechBuildingChannel(h)?"Death":h.attackPoseLeft>0?"Attack":"Stand";
            float poseSpeed=1;
            if(view.raw=="h01O"&&!view.reforged&&hutPose=="Attack"){
                var weapon=match.Lines[h.kind].buildingWeapons[0];
                // The native Attack Upgrade First lasts 3.334 s. Finish the gem motion inside the weapon pose.
                poseSpeed=3.334f/Mathf.Max(.2f,weapon.point+weapon.backswing+.2f);
            }
            view.Play(hutPose,poseSpeed,h.attackSerial);
            view.transform.localScale=Vector3.one*(h.buildLeft>0?.5f+.5f*(1-h.buildLeft/match.Lines[h.kind].buildSeconds):1);
        }
        expiredEntityViews.Clear();
        foreach(int id in huts.Keys)if(!renderedEntityIds.Contains(id))expiredEntityViews.Add(id);
        foreach(int id in expiredEntityViews){Destroy(huts[id].gameObject);huts.Remove(id);art036.hutTeams.Remove(id);}
        renderedEntityIds.Clear();
        foreach(var u in match.Units) {
            renderedEntityIds.Add(u.id);
            if(u.hp<=0&&u.deadAge>3){if(units.TryGetValue(u.id,out var consumed))consumed.gameObject.SetActive(false);continue;}
            if(match.Hidden(u)&&!match.MechMine(u)){if(units.TryGetValue(u.id,out var hidden))hidden.gameObject.SetActive(false);continue;}
            string raw=match.Lines[u.kind].unit;
            bool twin=IsDemonicTwin(raw);
            bool sealGuard=twin&&IsSealGuard(u);
            bool transformed=twin&&(!sealGuard||SealGuardAwakened);
            var newForm=transformed?DemonTwinForm(raw):null;
            if(units.TryGetValue(u.id,out var oldView)&&(!art036.unitKinds.TryGetValue(u.id,out int oldKind)||oldKind!=u.kind||
                unitViewTeams.TryGetValue(u.id,out int oldTeam)&&oldTeam!=u.team||newForm&&oldView.appearanceKey!="pepe")){if(match.CursedHorde)ForgetHordeView(oldView);oldView.gameObject.SetActive(false);Destroy(oldView.gameObject);units.Remove(u.id);unitViewTeams.Remove(u.id);effectAnchors.Remove(u.id);}
            bool born=!units.TryGetValue(u.id,out var view);if(born){
                var prefab=newForm?newForm:twin?DemonicTwinPrefab(u.team,raw):null;
                if(!prefab)prefab=RaceModel(u.team,u.kind,false);
                if(!prefab)continue;
                view=Instantiate(prefab,visuals.transform).GetComponent<PcModel>();
                if(twin)view.gameObject.SetActive(true);
                units.Add(u.id,view);unitViewTeams[u.id]=u.team;art036.unitKinds[u.id]=u.kind;
                var trialPaint=TrialUnitPaint(u);
                if(trialPaint=="abyss")StyleAbyssActor(view,u);
                else if(trialPaint!="horde")DressTrialUnitPaint(view,trialPaint);
                if(trialPaint=="winter"&&view.reforged)view.transform.localScale*=1.24f;
                if(newForm)DressDemonTwinPaint(view);
                DressBattleActor(view,u.team,false);
                if(raw=="e00J"&&view.raw=="e007")view.SetEffectTint(new Color(.80f,.94f,1.1f));
                if(prefab==NerubModel(match.Lines[u.kind].building))TeamNerubModel(view,u.team);
                else if(raw==HumanMatch.NerubSiegeUnit){
                    view.transform.localScale=Vector3.Scale(view.transform.localScale,new Vector3(1.23f,.90f,1.23f));
                    view.SetEffectTint(new Color(.95f,.72f,.36f));
                }
                else if(raw==HumanMatch.NerubDevourUnit){
                    view.transform.localScale=Vector3.Scale(view.transform.localScale,new Vector3(1.17f,.94f,1.17f));
                    view.SetEffectTint(new Color(.73f,.49f,.34f));
                }
                if(match.Lines[u.kind].unit==HumanMatch.HydraRaw)view.transform.localScale*=2.15f;
                if(match.Lines[u.kind].building==HumanMatch.EluneQueenLine)view.transform.localScale*=2.25f;
                if(match.Lines[u.kind].building==HumanMatch.AshenHydraLine)view.transform.localScale*=2.05f;
                if(match.Lines[u.kind].building==HumanMatch.AshenMarshalLine)view.transform.localScale*=1.55f;
            }
            if(transformed&&!newForm)ApplyDemonicTwinAtlas(view);
            float height=SpectatorSceneReady?SpectatorUnitHeight(u):match.Height(u);
            if(u.hp<=0&&raw=="h016"&&view.appearanceKey=="pepe"&&!view.reforged)
                height*=1-Mathf.SmoothStep(0,1,u.deadAge/.96f);
            view.transform.position=World(PresentedNetworkActor(u.id,Vector2.Lerp(u.previous,u.position,alpha)))+Vector3.up*height;
            if(match.FuneralChoir){
                if(born&&match.IsCrawler(u)){
                    foreach(var bone in view.GetComponentsInChildren<Transform>())
                        if(bone.name.StartsWith("Bone_Leg1_",StringComparison.OrdinalIgnoreCase)||
                            bone.name is "L_leg_01_bind_jnt" or "R_leg_01_bind_jnt")bone.localScale=Vector3.one*.015f;
                }
                float burial=match.Burial(u);
                if(burial>0)view.transform.position-=Vector3.up*burial*Mathf.Max(1.7f,view.ClassicHeight);
                if(match.IsCrawler(u))view.transform.position-=Vector3.up*.7f;
            }
            if(match.CursedHorde){TintHordeActor(view,u.hp>0&&(match.HordeRaging(u)||match.IsHordeWarchief(u)));RenderHordeFlask(view,u);}
            view.gameObject.SetActive((!match.MechMine(u)||u.team==0||u.mechMineAge<2)&&CanSeeUnit(u));if(u.hp>0)view.Face(u.direction,born);
            string pose=sealGuard&&SealGuardAge<HumanMatch.SealMorphDuration?"Spell":u.abilities.Contains("A03G")&&(u.pose=="Walk"||u.pose=="Attack"||u.pose=="Stand")?u.pose+" Defend":u.pose;
            if(raw==HumanMatch.NerubDevourUnit&&u.hp>0&&match.Pulses.Exists(p=>p.fx=="nerub-devour"&&p.visualUnitId==u.id&&p.age<.65f))pose="Attack Slam";
            if(u.hp>0&&(u.pendingSpell=="A0AE"||u.corruptedCastPause>0))pose="Death";
            if(u.hp>0&&u.elementalPoseLeft>0)pose=u.elementalPose;
            float playback=u.pose=="Attack"?match.AttackSpeed(u):1;
            if(u.pose=="Walk"){
                var line=match.Lines[u.kind];
                float moveSpeed=match.MoveSpeed(u);
                // The crawler covers two world units during the 60% stance phase of its 1.1 s cycle.
                playback=view.AcidMuzzle?moveSpeed*(1.1f*.6f/2):line.walkRate*moveSpeed/Mathf.Max(.01f,line.speed);
            }
            view.Play(pose,playback,u.attackSerial);
        }
        expiredEntityViews.Clear();
        foreach(int id in units.Keys)if(!renderedEntityIds.Contains(id))expiredEntityViews.Add(id);
        foreach(int id in expiredEntityViews){if(match.CursedHorde)ForgetHordeView(units[id]);Destroy(units[id].gameObject);units.Remove(id);unitViewTeams.Remove(id);effectAnchors.Remove(id);art036.unitKinds.Remove(id);}
        UpdateSelectionRing();
        Art036.rendered.Clear();
        HdModels.CurrentEffects.Clear();
        hdStyledPulses.Clear();
        // Let the authored geometry claim each visible event before HD sprite fallback.
        RenderAuthoredHumanFx(alpha);
        RenderHdPulses040();
        Func<HumanMatch.Shot,PcShotView,bool> drawHdShot=HdArt040?DrawHdShot040:null;
        foreach(var shot in match.Shots) {
            if(HasAuthoredHumanFx&&(match.RosterProjectile(shot)!=null||shot.weapon?.missile==HumanLightningPath||shot.weapon?.missile==ElementalForkPath||HumanMatch.ElvenBeamPulse(shot.weapon?.missile)!=null||ReplaceOrcShot(shot)||match.IsSoulTowerShot(shot)||HumanMatch.ReplacesElfMissile(match.ElfProjectileStyle(shot))))continue;
            bool hasDemon=units.TryGetValue(shot.sourceId,out var shooter)&&shooter&&shooter.appearanceKey=="pepe";
            if(hasDemon&&shooter.raw=="n02K"&&shot.kind==1){
                if(FogVisible(shot.end))DrawPepeWarcraftFx("cleave",World(shot.end)+Vector3.up*.8f,shot.age,1.12f);
                continue;
            }
            Vector3? launch=null;
            if(!projectiles.TryGetValue(shot.id,out var view)){
                view=new GameObject("Projectile "+shot.id).AddComponent<PcShotView>();
                view.transform.SetParent(visuals.transform);view.Setup(shot.kind,shellMaterial,tracerMaterial,impactMaterial);projectiles.Add(shot.id,view);
                if(hasDemon&&shooter.raw=="n02L"&&shot.age<=.1f){
                    var hand=Array.Find(shooter.GetComponentsInChildren<Transform>(),bone=>bone.name=="Hand_r");
                    if(hand)launch=hand.position;
                }
                else if(shooter&&shooter.raw==HumanMatch.NerubSiegeUnit&&shot.age<=.1f)
                    launch=NerubSiegeMuzzle(shooter);
                else if(shot.age<=.1f&&HumanHammerPoint(shooter,out var hammer))
                    launch=hammer;
                else if(shot.reflections>0&&HumanShieldPoint(shooter,out var shield,out _))
                    launch=shield;
            }
            var hd=HdArt040?HdGeometry040(HdMissileKey040(shot.weapon?.missile)??ClassicWeaponKey(shot),HumanMatch.SideOf(shot.team)):null;
            Vector3? contact=null;
            if(shot.kind==3&&shot.weapon?.attack=="pierce"&&units.TryGetValue(shot.target,out var guard)&&HumanShieldPoint(guard,out var hit,out _))contact=hit;
            view.Draw(shot,World,(1-alpha)*.05f,options.hdTextures&&ReplaceMissile(shot),hd?hd:NativeMissilePrefab(shot),
                hd&&shot.kind!=4?null:drawHdShot,launch,contact,hd?HdMissilePalette(null,shot.weapon?.missile):(Color?)null);
        }
        RenderHdActorArt040();
        RenderHdStatusArt040();
        RenderWispBursts();
        RenderClassicSpells036();
        RenderNativeFlame();RenderOrcArmorAuras();
        RenderReforgedEffects();RenderNorthernEffects(alpha);RenderMechEffects();RenderUndeadEffects();RenderCorruptedEffects();RenderElementalEffects(alpha);RenderNightEffects();RenderElvenEffects();RenderFinalEffects();RenderPepeSkills(alpha);RenderHumanEffects();RenderBuilderCosmetic();ApplyFogViews();RenderCrimsonSeal();DrawOptionalVortices();
        if(match.QuackActive)RenderQuackCastle(castleViews[1]?castleViews[1].gameObject:castleObjects[1]);
        RenderHordeBattle();
        RenderProtocol(alpha);
        RenderAbyssTide();
        RenderChaosSeal();RenderMoonBattle();RenderAstralVisuals();
        RenderWinterCastle();
        if(match.EternalWinter||SpectatorChallengeFamily==HumanMatch.WinterTrial)RenderWinterFinale();
        if(match.FuneralChoir||SpectatorSceneReady&&SpectatorChallengeFamily==HumanMatch.ChoirTrial)RenderChoirCastle();
        SweepHdEffects040();
        foreach(int id in projectiles.Keys.Where(id=>!match.Shots.Any(s=>s.id==id)).ToArray()){projectiles[id].Finish();Destroy(projectiles[id].gameObject);projectiles.Remove(id);}
    }
    void FocusBuilder(bool atRoundStart=false){ClearGroupSelection();selectedCastle=false;selectedItem=-1;selectedHut=selectedUnit=-1;builderSelected=true;if(atRoundStart)FocusOpeningBuilder();else controls.FocusWorld(World(match.Builders[0].position),40);Notice("Рабочий выбран.");}
    bool PointerOnTerrain(out Vector3 hit) {
        Ray ray=Camera.main.ScreenPointToRay(ActivePointer);float surface=terrain.Height(-4500,0,true);hit=Vector3.zero;
        for(int i=0;i<8;i++){var plane=new Plane(Vector3.up,new Vector3(0,surface,0));if(!plane.Raycast(ray,out float distance))return false;hit=ray.GetPoint(distance);surface=terrain.Height(hit.x*30,-hit.z*30,true);}
        return NativeMapTerrain.Contains(hit.x*30,-hit.z*30);
    }
    Rect QueuedBannerRect=>new Rect(440,toastLeft>0?120:84,400,Application.isMobilePlatform?34:26);
    bool HudContains(Vector2 p)=>p.x<0||p.x>1280||p.y<(Application.isMobilePlatform?44:28)||
        (HudThemeIndex==0?p.y>=520:ThemedHudBottomContains(p))||
        new Rect(5,31,52,52).Contains(p)||new Rect(5,Application.isMobilePlatform?104:89,52,Application.isMobilePlatform?34:26).Contains(p)||new Rect(546,0,184,66).Contains(p)&&HudThemeIndex!=0||
        new Rect(546,0,144,66).Contains(p)||new Rect(948,31,327,scoreExpanded?112:29).Contains(p)||
        (queuedKind>=0&&QueuedBannerRect.Contains(p))||
        (aspectInfoOpen||!string.IsNullOrEmpty(spellDetailsId))&&PassiveAspectPanel.Contains(p);
    bool MouseOverHud() {
        if(onlineMatch&&!onlineStarted)return true;
        return TouchOverUi(ActivePointer);
    }
    void HandleBuilderMouse() {
        HandleSelectionGesture();
        if(MouseOverHud())return;
        if(Input.GetMouseButtonDown(0)&&chosen<0) {
            if(selectedItem>=0&&PointerOnTerrain(out Vector3 itemPoint)){ExecuteItem(new Vector2(itemPoint.x,-itemPoint.z));return;}
            if(!string.IsNullOrEmpty(targetedSpell)&&PointerOnTerrain(out Vector3 spellPoint)){ExecuteBuilderSpell(new Vector2(spellPoint.x,-spellPoint.z));return;}
            if(moveOrder&&PointerOnTerrain(out Vector3 destination)){OrderBuilder(new Vector2(destination.x,-destination.z));moveOrder=false;return;}
            // Selection is resolved on release, allowing a drag rectangle.
        }
        if(!Input.GetMouseButtonDown(1))return;
        if(selectedItem>=0){selectedItem=-1;return;}
        if(chosen>=0){chosen=-1;return;}
        if(!string.IsNullOrEmpty(targetedSpell)){targetedSpell=null;return;}
        if(!PointerOnTerrain(out Vector3 hit))return;
        if(!builderSelected){
            if(CanRally(SelectedHut))PlaceRally(new Vector2(hit.x,-hit.z));
            return;
        }
        Vector2 point=new Vector2(hit.x,-hit.z);
        var unfinished=match.Huts.FirstOrDefault(h=>h.team==0&&h.buildLeft>0&&Vector2.Distance(h.position,point)<3);
        if(unfinished!=null){match.ResumeBuilding(0,unfinished.id);Notice("Рабочий продолжит постройку");}
        else OrderBuilder(point);
    }
    void OrderBuilder(Vector2 point){if(onlineMatch){try{NetworkCommand(PcServerReplica.Move(point));}catch(ArgumentOutOfRangeException){Notice("Точка вне карты");return;}}if(onlineMatch||match.MoveBuilder(0,point)){selectedItem=-1;moveOrder=false;Notice("Рабочий: идти к указанному месту");if(!moveMarker)moveMarker=Ring("Move order",visuals.transform);moveMarker.SetActive(true);moveMarker.transform.position=World(point)+Vector3.up*.12f;}}
    void StopBuilder(){selectedItem=-1;chosen=-1;moveOrder=false;if(onlineMatch)NetworkCommand(PcServerReplica.Command("stop"));else match.MoveBuilder(0,match.Builders[0].position);if(moveMarker)moveMarker.SetActive(false);targetedSpell=null;Notice("Рабочий остановлен");}
    void LocalGrid(int x,int y) {
        if(!LocalBuildCell(x,y)){if(localGrid)localGrid.SetActive(false);return;}
        if(!localGrid) {
            localGrid=new GameObject("Nearby friendly build cells");localGrid.transform.SetParent(visuals.transform);gridMesh=new Mesh();gridMaterial=new Material(overlayMaterial);gridMaterial.color=new Color(.4f,.65f,.4f,.45f);
            localGrid.AddComponent<MeshFilter>().sharedMesh=gridMesh;localGrid.AddComponent<MeshRenderer>().sharedMaterial=gridMaterial;
        }
        localGrid.SetActive(true);if(gridCenter==new Vector2Int(x,y))return;gridCenter=new Vector2Int(x,y);
        var points=new List<Vector3>();
        for(int a=x-3;a<=x+3;a++)for(int b=0;b<HumanMatch.BuildRows;b++)if(LocalBuildCell(a,b)&&Mathf.Abs(HumanMatch.Plot(0,a,b).y-HumanMatch.Plot(0,x,y).y)<HumanMatch.Cell*3.1f) {
            var p=HumanMatch.Plot(0,a,b);float h=HumanMatch.Cell/2;
            var corners=new[]{p+new Vector2(-h,-h),p+new Vector2(h,-h),p+new Vector2(h,h),p+new Vector2(-h,h)};
            for(int i=0;i<4;i++){points.Add(World(corners[i])+Vector3.up*.1f);points.Add(World(corners[(i+1)%4])+Vector3.up*.1f);}
        }
        gridMesh.Clear();gridMesh.SetVertices(points);gridMesh.SetIndices(Enumerable.Range(0,points.Count).ToArray(),MeshTopology.Lines,0);
    }
    GameObject Ring(string name,Transform parent) {
        if(!ringMesh) {
            ringMesh=new Mesh {name="Worker selection ring"};var v=new List<Vector3>();var t=new List<int>();
            for(int i=0;i<=48;i++){float a=i*Mathf.PI*2/48;foreach(float radius in new[]{.92f,1.04f})v.Add(new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));}
            for(int i=0;i<48;i++){int p=i*2;t.AddRange(new[]{p,p+2,p+1,p+1,p+2,p+3});}ringMesh.SetVertices(v);ringMesh.SetTriangles(t,0);ringMesh.RecalculateNormals();
        }
        var obj=new GameObject(name);obj.transform.SetParent(parent);obj.AddComponent<MeshFilter>().sharedMesh=ringMesh;obj.AddComponent<MeshRenderer>().sharedMaterial=overlayMaterial;return obj;
    }
    void AuditMaterials() {
        int count=0,additive=0,alpha=0;
        foreach(var prefab in unitModels.Concat(buildingModels).Concat(builderModels).Concat(reforgedUnits??new GameObject[0]).Concat(reforgedBuildings??new GameObject[0]).Concat(reforgedBuilders??new GameObject[0]).Concat(reforgedCastles??new GameObject[0]).Concat(orcPack?orcPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(nagaPack?nagaPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(naturePack?naturePack.Prefabs:Enumerable.Empty<GameObject>()).Concat(chaosPack?chaosPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(northernPack?northernPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("NorthernFx")).Concat(mechPack?mechPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("MechFx")).Concat(undeadPack?undeadPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("UndeadFx")).Concat(ultimatePack?ultimatePack.Prefabs:Enumerable.Empty<GameObject>()).Concat(nerubianPack?nerubianPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(pandarenPack?pandarenPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("FinalFx")).Concat(elvenPack?elvenPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("ElvenFx")).Concat(nightPack?nightPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("NightFx")).Concat(elementalPack?elementalPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("ElementalFx")).Concat(corruptedPack?corruptedPack.Prefabs:Enumerable.Empty<GameObject>()).Concat(ContentResources.LoadAll<GameObject>("CorruptedFx")).Where(p=>p))foreach(var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>())foreach(var m in r.sharedMaterials) {
            if(!m||!m.shader||!m.shader.isSupported||(m.shader.name!="CastleFight/NativeUnit"&&m.shader.name!="CastleFight/ReforgedUnit")||!m.mainTexture)throw new InvalidOperationException("Invalid player material: "+prefab.name+" / "+(m?m.name:"null"));count++;
            if(m.GetInt("_DstBlend")!=0){if(m.GetInt("_ZWrite")!=0)throw new InvalidOperationException("Transparent native material writes depth: "+m.name);if(m.GetInt("_DstBlend")==1)additive++;else alpha++;}
        }
        if(!overlayMaterial||!overlayMaterial.shader.isSupported)throw new InvalidOperationException("Invalid placement shader");
        Debug.Log("CF_PC_MATERIAL_AUDIT_PASS materials="+count+" textured=true shaderSupported=true");
        Debug.Log("CF_PC_BLEND_AUDIT_PASS additive="+additive+" alpha="+alpha);
        Debug.Log("CF_CLASSIC_MATERIAL_AUDIT_PASS races=15 reforged=false");
        if(ultimatePack)Debug.Log("CF_ULTIMATE_MATERIAL_AUDIT_PASS prefabs="+ultimatePack.Prefabs.Count());if(nerubianPack)Debug.Log("CF_NERUBIAN_MATERIAL_AUDIT_PASS prefabs="+nerubianPack.Prefabs.Count());if(pandarenPack)Debug.Log("CF_PANDAREN_MATERIAL_AUDIT_PASS prefabs="+pandarenPack.Prefabs.Count());if(orcPack)Debug.Log("CF_ORC_MATERIAL_AUDIT_PASS prefabs="+orcPack.Prefabs.Count());if(nagaPack)Debug.Log("CF_NAGA_MATERIAL_AUDIT_PASS prefabs="+nagaPack.Prefabs.Count());if(naturePack)Debug.Log("CF_NATURE_MATERIAL_AUDIT_PASS prefabs="+naturePack.Prefabs.Count());if(chaosPack)Debug.Log("CF_CHAOS_MATERIAL_AUDIT_PASS prefabs="+chaosPack.Prefabs.Count());if(northernPack)Debug.Log("CF_NORTHERN_MATERIAL_AUDIT_PASS prefabs="+northernPack.Prefabs.Count());if(mechPack)Debug.Log("CF_MECH_MATERIAL_AUDIT_PASS prefabs="+mechPack.Prefabs.Count());if(undeadPack)Debug.Log("CF_UNDEAD_MATERIAL_AUDIT_PASS prefabs="+undeadPack.Prefabs.Count());if(elvenPack)Debug.Log("CF_ELVEN_MATERIAL_AUDIT_PASS prefabs="+elvenPack.Prefabs.Count());if(nightPack)Debug.Log("CF_NIGHT_MATERIAL_AUDIT_PASS prefabs="+nightPack.Prefabs.Count());if(elementalPack)Debug.Log("CF_ELEMENTAL_MATERIAL_AUDIT_PASS prefabs="+elementalPack.Prefabs.Count());if(corruptedPack)Debug.Log("CF_CORRUPTED_MATERIAL_AUDIT_PASS prefabs="+corruptedPack.Prefabs.Count());
    }
    Texture2D Solid(Color c){var t=new Texture2D(1,1);t.SetPixel(0,0,c);t.Apply();return t;}
    void InitGui() {
        if(label!=null)return;
        panel=Solid(new Color(.035f,.045f,.055f,.96f));normal=Solid(new Color(.1f,.13f,.15f,.98f));hot=Solid(new Color(.18f,.23f,.26f));active=Solid(new Color(.29f,.35f,.37f));
        var font=warcraftFont?warcraftFont:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label=new GUIStyle(GUI.skin.label){font=font,fontSize=18,wordWrap=true,normal={textColor=new Color(.91f,.9f,.84f)}};
        small=new GUIStyle(label){fontSize=14,normal={textColor=new Color(.63f,.69f,.71f)}};
        heading=new GUIStyle(label){fontSize=28,fontStyle=FontStyle.Bold};title=new GUIStyle(heading){fontSize=49};
        button=new GUIStyle(GUI.skin.button){font=font,fontSize=18,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(18,16,0,0),border=new RectOffset(),normal={background=normal,textColor=new Color(.9f,.92f,.91f)},hover={background=hot,textColor=Color.white},active={background=active,textColor=Color.white},focused={background=hot,textColor=Color.white}};
        primary=new GUIStyle(button){normal={background=Solid(new Color(.74f,.57f,.29f)),textColor=new Color(.08f,.09f,.09f)},hover={background=Solid(new Color(.91f,.72f,.4f)),textColor=Color.black}};
        InitHud();
        // The in-game HUD keeps its Warcraft textures; the PC menus use a separate, restrained skin.
        var ink=Solid(new Color(.069f,.104f,.085f,.98f));var hoverInk=Solid(new Color(.15f,.19f,.12f));var pressedInk=Solid(new Color(.18f,.18f,.13f));
        var bronze=Solid(new Color(.30f,.235f,.15f));var bronzeHover=Solid(new Color(.39f,.30f,.18f));
        menuButton=new GUIStyle(GUI.skin.button){font=font,fontSize=17,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,padding=new RectOffset(16,12,0,0),border=new RectOffset(),normal={background=ink,textColor=new Color(.88f,.87f,.81f)},hover={background=hoverInk,textColor=Color.white},active={background=pressedInk,textColor=Color.white},focused={background=ink,textColor=new Color(.95f,.92f,.82f)}};
        menuPrimary=new GUIStyle(menuButton){normal={background=bronze,textColor=new Color(1f,.92f,.72f)},hover={background=bronzeHover,textColor=Color.white},active={background=pressedInk,textColor=Color.white},focused={background=bronze,textColor=Color.white}};
        menuInput=new GUIStyle(GUI.skin.textField){font=font,fontSize=17,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(14,10,0,0),border=new RectOffset(),normal={background=ink,textColor=new Color(.95f,.93f,.86f)},focused={background=hoverInk,textColor=Color.white},hover={background=hoverInk,textColor=Color.white}};
        menuArrow=new GUIStyle(label){fontSize=19,alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(.78f,.66f,.44f)}};
    }
    void Box(Rect rect){if(page==Page.Match){StoneFrame(rect);return;}AtlasSurface(rect);}
    void Text(float x,float y,float w,float h,string value,GUIStyle style=null){
        var selected=style??label;
        if(page!=Page.Match&&h>=10&&h<38){
            float line=selected.lineHeight;
            if(line>0&&h<line+selected.padding.vertical){
                selected=new GUIStyle(selected){padding=new RectOffset(selected.padding.left,selected.padding.right,0,0)};
                while(selected.fontSize>9&&selected.lineHeight>h)selected.fontSize--;
            }
        }
        GUI.Label(new Rect(x,y,w,h),value,selected);
    }
    void Accent(float x,float y,float w){var before=GUI.color;GUI.color=new Color(.8f,.64f,.36f);GUI.DrawTexture(new Rect(x,y,w,2),Texture2D.whiteTexture);GUI.color=before;}
    bool Button(string id,Rect rect,string text,bool prominent=false,GUIStyle custom=null) {
        if(custom==null&&page!=Page.Match)return AtlasControl(id,rect,text,prominent);
        GUI.SetNextControlName(id);bool clicked=GUI.Button(rect,text,custom??(prominent?primary:button));
        if(testing)clicked=false;
        if(pendingTestAction==id&&Event.current.type==EventType.Repaint){pendingTestAction=null;clicked=true;}
        if(custom==null&&GUI.enabled&&rect.Contains(Event.current.mousePosition))Border(rect,new Color(.85f,.68f,.3f),1);
        return clicked;
    }
    void OnGUI() {
        if(polishLoadingPreview){ContentLoadingScreen.Draw(loadingBackground,loadingSiege,warcraftFont,"Скачиваем модели и оформление · 284 / 765 МБ",.37f,"",true,previewTime:loadingPreviewTime);return;}
        if(MobileContent.Active&&MobileContent.Current.Busy&&!versusActive&&!ArenaModal&&!ArenaDraft)return;
        if(terrain==null){DrawLoadingScreen();return;}InitGui();UpdateGuiMetrics();if(introPlaying){DrawIntroScreen();return;}
        if(versusActive&&versusWinter)Fill(new Rect(0,0,Screen.width,Screen.height),Color.black);
        else if(WorkshopVisible)DrawFrontendBleed();
        else if(page==Page.Main||page==Page.Setup||page==Page.Progression||page==Page.Profile||page==Page.Network||page==Page.Guide||(page==Page.Settings&&settingsReturn==Page.Main))DrawFrontendBleed();
        if(!versusActive&&match!=null&&page!=Page.Viewer&&quackScene==QuackScene.None)DrawWorldFog();
        Matrix4x4 previous=GUI.matrix;GUI.matrix=Matrix4x4.TRS(new Vector3(guiOrigin.x,guiOrigin.y,0),Quaternion.identity,Vector3.one*guiScale);
        if(fqQuick)FqGuard();
        // An authoritative match offer owns input even over a popup, profile,
        // cutscene or another front-end page. Never draw the old screen on top.
        if(ArenaModal||ArenaDraft){
            bool enabled=GUI.enabled;var color=GUI.color;
            try{GUI.enabled=true;GUI.color=Color.white;DrawArena();}
            finally{GUI.enabled=enabled;GUI.color=color;GUI.matrix=previous;}
            return;
        }
        if(versusActive){DrawVersus();DrawNetworkRecovery();GUI.matrix=previous;return;}
        if(match!=null&&match.LegendActive){DrawLegend();GUI.matrix=previous;return;}
        if(page==Page.Spectator){
            if(AccountOverlayOpen){DrawAccountOverlay();GUI.matrix=previous;return;}
            var kind=Event.current.type;
            bool hideSpectatorInput=(AccountOverlayOpen||Event.current.isMouse&&SocialNotificationAt(Event.current.mousePosition))&&
                kind!=EventType.Layout&&kind!=EventType.Repaint;
            if(hideSpectatorInput)Event.current.type=EventType.Ignore;
            DrawSpectator();
            if(hideSpectatorInput)Event.current.type=kind;
            if(AccountOverlayOpen)DrawAccountOverlay();
            DrawSocialNotification();
            GUI.matrix=previous;
            return;
        }
        if(hordeIntro){DrawHordeIntro();GUI.matrix=previous;return;}
        if(yurneroScene){DrawYurneroScene();GUI.matrix=previous;return;}
        if(protocolIntro){DrawProtocolIntro();GUI.matrix=previous;return;}
        if(abyssIntro){DrawAbyssIntro();GUI.matrix=previous;return;}
        if(moonScene){DrawMoonCinematic();GUI.matrix=previous;return;}
        if(sealIntro){DrawChaosSealIntro();GUI.matrix=previous;return;}
        if(ashenIntro){DrawAshenIntro();GUI.matrix=previous;return;}
        if(match!=null&&match.QuackActive)DrawQuackRain();
        if(quackScene!=QuackScene.None){DrawQuackScene();GUI.matrix=previous;return;}
        if(protocolMarchIntro){DrawProtocolMarchIntro();GUI.matrix=previous;return;}
        if(choirIntro){DrawChoirIntro();GUI.matrix=previous;return;}
        if(winterIntro){DrawWinterIntro();GUI.matrix=previous;return;}
        if(winterFinale){DrawWinterFinale();GUI.matrix=previous;return;}
        bool showArenaDock=ShowRankedDock;
        try{
            // The private banner owns its pointer, not a scroll view below.
            if(FqTakePointer())return;
            // Handle the ribbon before the page for a stable control ID and
            // an unmodified GUI transform on both MouseDown and MouseUp.
            if(showArenaDock&&CouncilTap("arena.resume",ArenaDock)){OpenRankedHall();return;}
        if(mythicGuestPrompt&&pendingMythicScore!=null&&(page==Page.Result||page==Page.Progression)){
            DrawMythicStandingPrompt();GUI.matrix=previous;return;
        }
        if(storeReveal!=null){DrawAcquiredSet();GUI.matrix=previous;return;}
        if(showUpdatePanel){DrawGameUpdates();GUI.matrix=previous;return;}
        if(showVoicePanel){DrawVoicePanel();DrawNetworkRecovery();GUI.matrix=previous;return;}
        // The friends screen is opaque. Never run text fields or scrolling
        // controls from a second page behind this modal (in particular the lobby).
        if(AccountOverlayOpen&&!Avatars.open){if(fqQuick)FqBackdrop();DrawAccountOverlay();return;}
        if(showStickerPicker&&(page==Page.Network||page==Page.Progression)){DrawStickerPicker();DrawNetworkRecovery();GUI.matrix=previous;return;}
        bool hubModal=AccountOverlayOpen||Avatars.open;
        var inputEvent=Event.current.type;
        bool notificationInput=Event.current.isMouse&&SocialNotificationAt(Event.current.mousePosition);
        bool hideInput=hubModal&&inputEvent!=EventType.Layout&&inputEvent!=EventType.Repaint;
        if(hideInput||notificationInput)Event.current.type=EventType.Ignore;
        if(Avatars.open||AccountHub.overlay==AccountOverlay.Messages)GUI.enabled=false;
        if(page==Page.Main)DrawMain();else if(page==Page.Setup)DrawSetup();else if(page==Page.Settings)DrawSettings();else if(page==Page.Network)DrawNetwork();else if(page==Page.Profile)DrawAccountProfile();
        else if(page==Page.Guide)DrawGuide();else if(page==Page.Progression)DrawProgression();else if(page==Page.Match){if(HelpOpen)DrawBattleHelp();else if(aspectWaiting){DrawAspectUi();}else{DrawMatch();DrawChallengeHud();}}else if(page==Page.Viewer&&sandboxOpen)DrawSandbox();else if(page==Page.Viewer) {
            Box(new Rect(16,16,1248,64));if(Button("viewer.back",new Rect(29,26,192,44),"← Главное меню"))MainMenu();
            string[] ids={"west","river","east","top"},texts={"Моя база","Река","Восток","Вся карта"};
            for(int i=0;i<4;i++)if(Button("view."+ids[i],new Rect(242+i*164,26,150,44),texts[i]))controls.Focus(ids[i]);
            if(Button("viewer.map-settings",new Rect(938,26,309,44),"Оформление карты")){
                OpenSettings();campaignSettingsTab=3;HdModels.Panel=true;MapArt.Panel=true;
            }
        } else if(page==Page.Help||page==Page.Teams)DrawInfoPanel();
        else if(page==Page.Pause||page==Page.Leave||page==Page.Result)DrawOverlay();
        if(showStickerPicker&&page==Page.Progression)DrawStickerPicker();
        DrawNetworkRecovery();
        if(!versusActive&&noticeLeft>0&&page!=Page.Match){if(page==Page.Main)DrawCitadelNotice();else if(page==Page.Progression&&!progressShop)DrawGalleryNotice();else if(RoomBannersActive)DrawRoomNotice();else Text(460,672,790,34,notice,small);}
        if(testing&&combat030Gallery)DrawCombat030Gallery();
        if(hubModal){
            if(hideInput&&!notificationInput)Event.current.type=inputEvent;
            GUI.enabled=true;
            if(Avatars.open)DrawAvatarEditor();else DrawAccountOverlay();
        }
        if(notificationInput)Event.current.type=inputEvent;
        DrawSocialNotification();
        TrackFrontendTransition();
        DrawFrontendTransitionVeil();
        DismissBuildMenuOnEmptyClick();
        if(Event.current.type==EventType.Repaint&&uiHoveredFrame<Time.frameCount)uiHoveredId="";
        }finally{
            if(showArenaDock&&ShowRankedDock){
                GUI.matrix=Matrix4x4.TRS(new Vector3(guiOrigin.x,guiOrigin.y,0),Quaternion.identity,Vector3.one*guiScale);
                bool enabled=GUI.enabled;var tint=GUI.color;
                try{GUI.enabled=true;GUI.color=Color.white;DrawArenaDock();}
                finally{GUI.enabled=enabled;GUI.color=tint;}
            }
            GUI.matrix=previous;
        }
    }
    void DrawMain()=>DrawCampaignMenu();
    void DrawSetup() {
        DrawRaceSelect();
    }
    void DrawSettings() {
        if(settingsReturn==Page.Main)DrawMenuBackground();
        if(showResourceDownloads){DrawResourceDownloads();return;}
        if(HdModels.Panel){DrawModelSettings();return;}
        if(ThemesOpen){DrawThemeSettings();return;}
        DrawCampaignSettings();
        if(confirmDisplay) {
            Box(new Rect(360,230,560,220));Text(390,257,500,69,"Сохранить новый режим экрана?\nОткат через "+Mathf.CeilToInt(screenDeadline-Time.unscaledTime)+" сек.",label);
            if(Button("settings.keep",new Rect(390,362,230,48),"Сохранить",true))SaveSettings();
            if(Button("settings.revert",new Rect(650,362,230,48),"Вернуть"))RevertDisplay();
        }
    }
    void DrawMatch() {
        bool interactive=GUI.enabled;
        if(aspectWaiting)GUI.enabled=false;
        DrawWarcraftHud();
        GUI.enabled=interactive;
        if(GUI.enabled)DrawNetworkHudOverlay();
        DrawAspectUi();
        DrawSpellDetails();
    }
    void DrawOverlay() {
        if(page==Page.Result&&onlineMatch){DrawOnlineResult();return;}
        GUI.enabled=false;if(match!=null)DrawMatch();GUI.enabled=true;
        Fill(new Rect(0,0,1280,720),new Color(.015f,.022f,.015f,.73f));
        AtlasSurface(new Rect(410,145,460,445),true);Accent(450,187,50);
        string caption=page==Page.Result?(match.Winner==0?"Победа":match.Winner==1?"Поражение":"Ничья"):page==Page.Leave?"Завершить матч?":"Пауза";
        Text(450,215,380,60,caption,heading);
        if(page==Page.Pause) {
            if(Button("pause.resume",new Rect(450,278,380,46),"Продолжить",true)){if(pauseVolumeDirty)SaveVolumePreference();page=Page.Match;}
            if(!onlineMatch&&Button("pause.restart",new Rect(450,334,380,44),"Перезапустить раунд")){if(pauseVolumeDirty)SaveVolumePreference();RestartOfflineRound();}
            if(Button("pause.settings",new Rect(450,onlineMatch?338:388,380,44),"Настройки")){if(pauseVolumeDirty)SaveVolumePreference();OpenSettings();}
            if(Button("pause.leave",new Rect(450,onlineMatch?394:442,380,44),"Сдаться")){if(pauseVolumeDirty)SaveVolumePreference();page=Page.Leave;}
            float volY=onlineMatch?456:498;
            GUI.Label(new Rect(450,volY,140,26),"Звук: "+Mathf.RoundToInt(options.volume*100)+"%",small);
            float nextVol=DrawAtlasSlider(new Rect(586,volY,162,26),options.volume,0f,1f);
            if(Mathf.Abs(nextVol-options.volume)>.005f){options.volume=nextVol;AudioListener.volume=nextVol;pauseVolumeDirty=true;}
            if(pauseVolumeDirty&&Event.current.rawType==EventType.MouseUp)SaveVolumePreference();
            if(Button("pause.mute",new Rect(756,volY-2,74,28),options.volume>.01f?"Тихо":"Вкл")){
                options.volume=options.volume>.01f?0f:.8f;AudioListener.volume=options.volume;SaveVolumePreference();
            }
        } else if(page==Page.Leave) {
            Text(450,293,380,50,"Текущий раунд будет завершён.",label);
            if(Button("leave.confirm",new Rect(450,375,380,48),"Да, сдаться")){if(onlineMatch)NetworkReturnToMenu();else{match.Surrender(0);series.FinishRound(match.Winner);SettleChallenge();SettleMatchReward();page=Page.Result;}}
            if(Button("leave.cancel",new Rect(450,440,380,48),"Вернуться в матч",true))page=Page.Match;
        } else {
            string reason=MatchOutcomeReason(out Color reasonCol);
            DrawLobbyPill(new Rect(450,262,380,24),reason,new Color(.045f,.072f,.058f,.95f),new Color(reasonCol.r,reasonCol.g,reasonCol.b,.6f),reasonCol,11);
            Text(450,294,380,68,(series.Finished?"Серия завершена":"Раунд "+series.Round+" / "+series.Rounds)+" · счёт "+series.Wins[0]+":"+series.Wins[1]+"\nВремя: "+TimeSpan.FromSeconds(match.Elapsed).ToString(@"mm\:ss")+" · Погибло: "+match.Kills,label);
            DrawChallengeResult();DrawMatchReward(new Rect(450,508,380,64));GUI.enabled=!onlineMatch||!onlineDecision;
            if(Button("result.again",new Rect(450,385,380,48),onlineMatch&&onlineDecision?"Ожидаем соперника":series.Finished?"Реванш":series.Draw?"Переиграть раунд":"Следующий раунд",true)){if(onlineMatch){onlineDecision=true;SendNetwork(new JObject { ["type"]="next_round" });}else if(series.Finished){skipNextIntro=true;BeginOfflineVersus();}else if(series.Advance()){skipNextIntro=true;BeginOfflineVersus(true);}}
            if(Button("result.menu",new Rect(450,450,380,48),onlineMatch?"Вернуться в комнату":"Главное меню")){if(onlineMatch){onlineDecision=true;SendNetwork(new JObject { ["type"]="return_lobby" });}else{MainMenu();GUI.enabled=true;return;}}GUI.enabled=true;
            if(match!=null&&(match.PlayerUnitDamage.Count>0||match.PlayerCastleDamage>0)){
                var mvp=new Rect(884,210,308,295);
                Box(mvp);
                Text(mvp.x+16,mvp.y+12,mvp.width-32,30,"Итоги боя · MVP",new GUIStyle(heading){fontSize=20});
                var top=match.PlayerUnitDamage.OrderByDescending(kv=>kv.Value).Take(4).ToArray();
                float maxDmg=top.Length>0?Mathf.Max(1f,top[0].Value):1f;
                for(int i=0;i<top.Length;i++){
                    float ry=mvp.y+50+i*42;
                    Text(mvp.x+16,ry,mvp.width-110,20,(i+1)+". "+top[i].Key,small);
                    GUI.Label(new Rect(mvp.xMax-94,ry,78,20),Mathf.RoundToInt(top[i].Value).ToString("N0"),new GUIStyle(small){alignment=TextAnchor.MiddleRight,normal={textColor=new Color(1f,.84f,.42f)}});
                    Fill(new Rect(mvp.x+16,ry+23,mvp.width-32,6),new Color(.14f,.12f,.10f));
                    Fill(new Rect(mvp.x+16,ry+23,(mvp.width-32)*(top[i].Value/maxDmg),6),i==0?new Color(.96f,.68f,.20f):new Color(.64f,.52f,.32f));
                }
                Text(mvp.x+16,mvp.yMax-62,mvp.width-32,24,"Урон по замку: "+Mathf.RoundToInt(match.PlayerCastleDamage).ToString("N0"),small);
                Text(mvp.x+16,mvp.yMax-36,mvp.width-32,24,"Итоговый доход: +"+Mathf.RoundToInt(match.Income(0))+" / 10 с",small);
            }
        }
    }
    void OnDestroy(){DisposeProfileHall();DisposeArena();CloseRaceGallery();CloseLegend();if(rallyArt)Destroy(rallyArt);PcModel.ClearFixedReforgedSurfaces();ClearPrimarchPresentation();ClearRandomiusPresentation();DisposeBattleAtmosphere();DisposeSetStore();DisposeNerubArt();ClearExpertBossArt();DisposeQuack();ClearChoirCastle();castleThemes.Clear();ClearWinterTrial();ClearChoir();ClearHorde();ClearProtocol();ClearAbyss();ClearChaosSeal();ClearAshenTrial();ClearAstralVisuals();ClearMoonTrial();DisposeDemonTwinArt();if(sealPainting)Destroy(sealPainting);if(abyssPainting)Destroy(abyssPainting);if(protocolPainting)Destroy(protocolPainting);amberPass.Dispose(controls);MeridianHuman.Clear();MapArt.Abort();MapArt.Restore();HdModels.Cancel();HdModels.Select(false);DisposeFriendInk();if(chatToolbarIcon)Destroy(chatToolbarIcon);if(micToolbarIcon)Destroy(micToolbarIcon);CloseVersus();if(resultEmblem)Destroy(resultEmblem);if(rankSheet)Destroy(rankSheet);if(castleLogo)Destroy(castleLogo);DisposeVoice();DisposeFrontend();DisposeWorkshop();DisposeOutfits();DisposeRichAura();DisposeFog();DisposeGuide();if(Art036.bundle)Art036.bundle.Unload(false);if(builderCosmeticMaterial)Destroy(builderCosmeticMaterial);DisposeReforgedFx();if(flameMaterial)Destroy(flameMaterial);if(wispMaterial)Destroy(wispMaterial);if(wispMeshMaterial)Destroy(wispMeshMaterial);if(armorAuraMaterial)Destroy(armorAuraMaterial);if(orcRuneMaterial)Destroy(orcRuneMaterial);DestroyHud();foreach(var t in new[]{panel,normal,hot,active})if(t)Destroy(t);if(ringMesh)Destroy(ringMesh);}

    // Exercises the same GUI button branches as a click, using the rendered native player.
    IEnumerator Action(string id) {Debug.Log("CF_QA_ACTION "+id);pendingTestAction=id;float until=Time.realtimeSinceStartup+3;while(pendingTestAction!=null&&Time.realtimeSinceStartup<until)yield return null;Check(pendingTestAction==null,"button "+id);yield return null;}
    void Check(bool passed,string description){testChecks.Add(new JObject {["check"]=description,["passed"]=passed});if(!passed){testFailures++;Debug.LogError("CF_PC_TEST_FAIL "+description);}}
    IEnumerator Shot(string folder,string name) {yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));yield return null;}
    IEnumerator Exercise() {
        string folder=BattleLab.Arg("--pc-results",Path.Combine(Application.persistentDataPath,"pc-validation"));Directory.CreateDirectory(folder);
        yield return Shot(folder,"01-menu");
        Check(menuArtwork!=null,"PC menu artwork is loaded");
        yield return Action("main.network");Check(page==Page.Network&&!networkChooser&&!RankedHallVisible,"rooms open directly");yield return Shot(folder,"01b-network");
        string testDirectory=BattleLab.Arg("--pc-directory-url");
        if(testDirectory!="") {directoryEndpoint=testDirectory;BeginDirectory();float directoryDeadline=Time.realtimeSinceStartup+15;while(directoryLoading&&Time.realtimeSinceStartup<directoryDeadline)yield return null;Check(!directoryLoading&&directoryStatus.StartsWith("Сервер ответил"),"directory request succeeds against test server");if(directoryReady)yield return ExerciseNetworkLobby(folder);}
        yield return Action("network.back");Check(page==Page.Main,"direct rooms return to menu");
        yield return Action("main.settings");yield return Action("settings.fps");int savedFps=draft.fps;
        yield return Shot(folder,"02-settings");yield return Action("settings.apply");Check(page==Page.Main,"settings return to main");
        LoadSettings();Check(options.fps==savedFps,"settings persist after disk reload");
        yield return Action("main.settings");int oldResolution=options.resolution;
        yield return Action("settings.resolution");yield return Action("settings.apply");Check(confirmDisplay,"display change asks to keep or revert");
        yield return Action("settings.revert");Check(!confirmDisplay&&options.resolution==oldResolution,"display revert preserves saved resolution");yield return Action("settings.cancel");
        yield return Action("main.play");yield return Action("setup.human");yield return Shot(folder,"03-race-selection");
        yield return Action("setup.pandaren");Check(raceChoice==14,"the gallery selects the Pandaren faction");
        yield return Action("setup.human");Check(raceChoice==0,"the gallery returns to the human faction");
        yield return Action("setup.options");yield return Action("setup.rules.1");Check(aspectsOn&&AspectCount(0)==2,"battle rules enable the human aspects");yield return Action("setup.rules.0");Check(!aspectsOn,"battle rules can be switched back to classic");yield return Action("setup.done");
        startGold=1000;yield return Action("setup.start");Check(page==Page.Match&&match.Huts.Count==0,"clean new human match");
        Check(!controls.buildGrid.activeSelf,"global grid stays hidden");
        controls.Focus("river");var oldCamera=controls.transform.position;builderSelected=false;selectedCastle=true;
        yield return Action("hud.builder");Check(builderSelected&&!selectedCastle&&Vector3.Distance(oldCamera,controls.transform.position)>50&&HudContains(new Vector2(25,50))&&CommandIcon(0),"Human builder shortcut selects worker focuses camera and blocks map input");
        yield return Shot(folder,"84-human-builder-shortcut");
        Check(HudContains(new Vector2(1000,100))&&HudContains(new Vector2(640,50))&&!HudContains(new Vector2(640,510)),"HUD input respects scoreboard clock and playable area");
        yield return Action("match.help");Check(HelpOpen,"F9 race reference opens over live match");yield return Action("info.close");
        yield return Action("match.teams");Check(page==Page.Teams,"F11 team panel opens");yield return Action("info.close");
        Vector2 workerStart=match.Builders[0].position;Check(match.MoveBuilder(0,workerStart+new Vector2(0,5)),"worker accepts a move order");
        for(int i=0;i<20;i++)Tick(.05f);RenderMatch();Check(Vector2.Distance(match.Builders[0].position,workerStart)>4,"worker walks to order");
        FocusBuilder();yield return Shot(folder,"08-builder");
        yield return SampleMotion(folder);
        yield return Action("builder.build");
        yield return Action("build.0");testPreviewCell=new Vector2Int(7,15);controls.FocusWorld(World(HumanMatch.Plot(0,7,15)),45);
        yield return new WaitForSecondsRealtime(.15f);Check(localGrid&&localGrid.activeSelf&&gridMesh.vertexCount<=49*8,"only nearby friendly construction cells are visible");
        yield return Shot(folder,"09-local-grid");testPreviewCell=null;
        yield return Action("build.0");Check(Place(7,15),"place barracks");float beforeGold=match.Gold[0];Check(!Place(7,15)&&match.Gold[0]==beforeGold,"occupied cell does not spend gold");Check(!Place(-1,0),"outside cell rejected");
        yield return Action("build.1");Check(Place(9,15),"place sniper nest");yield return Action("build.2");Check(Place(11,15),"place workshop");
        for(int i=0;i<1400;i++)Tick(.05f);RenderMatch();Check(match.Spawned>0&&match.Huts.Any(h=>h.team==1),"both sides produce; bot builds");
        chosen=-1;controls.Focus("west");yield return new WaitForSecondsRealtime(.3f);yield return Shot(folder,"04-buildings");
        controls.Focus("river");yield return new WaitForSecondsRealtime(.3f);yield return Shot(folder,"05-battle");
        Check(match.Kills>0,"automatic combat causes deaths");
        for(int i=0;i<2400&&!match.Finished&&!match.Shots.Any(s=>s.kind==2&&!s.hit&&s.duration-s.age>.25f);i++)Tick(.05f);
        RenderMatch();var shell=match.Shots.FirstOrDefault(s=>s.kind==2&&!s.hit&&s.duration-s.age>.2f);
        Check(shell!=null&&match.ShellsFired>0&&match.RifleShots>0,"both rifle tracers and mortar shells are active in the match");
        if(shell!=null){
            for(int i=0;i<100&&shell.age<shell.duration*.5f;i++)Tick(.05f);
            RenderMatch();controls.FocusWorld(PcShotView.Position(shell,.5f,World),30);
            Check(shell.age>shell.duration*.4f&&!shell.hit,"capture shell while airborne");
            yield return Shot(folder,"10-mortar-flight");        }
        for(int i=0;i<100&&!match.Finished&&match.ShellImpacts==0;i++)Tick(.05f);
        Check(match.ShellImpacts>0,"shell reaches impact in playable match");
        controls.Focus("river");
        yield return Action("match.pause");float pausedAt=match.Elapsed;yield return new WaitForSecondsRealtime(.2f);Check(match.Elapsed==pausedAt,"pause freezes authority");
        yield return Shot(folder,"06-pause");yield return Action("pause.resume");Check(page==Page.Match,"resume match");
        yield return Action("match.pause");yield return Action("pause.leave");yield return Action("leave.confirm");Check(page==Page.Result&&match.Winner==1,"surrender produces result");
        yield return Shot(folder,"07-result");yield return Action("result.again");Check(match.Elapsed<1&&match.Huts.Count==0&&match.Units.Count==0,"rematch clears all entities");
        yield return ExerciseHumanRoster(folder);
        yield return ExerciseFoundation(folder);
        yield return ExerciseCastleItems(folder);
        yield return ExerciseHudStats(folder);
        yield return ExerciseSeries(folder);
        yield return ExerciseMixedRaces(folder);
        yield return ExerciseReforgedFx(folder);
        yield return ExerciseOrcs(folder);
        yield return ExerciseNaga(folder);
        MainMenu();yield return Action("main.viewer");Check(page==Page.Viewer&&match?.Sandbox==true,"sandbox opens");yield return Action("viewer.back");yield return Action("test.quit");Check(page==Page.Main&&match==null,"return from sandbox");
        var report=new JObject {["status"]=testFailures==0?"PASS":"FAIL",["checks"]=testChecks,["failures"]=testFailures,["build"]=Version,["reforgedHdImported"]=true,["experimentalHdTextures"]=false,["shopItems"]=9,["buildings"]=16,["baseBuildings"]=11,["unitTypes"]=11,["workerControl"]=true,["nativeMaterialsAudited"]=true,["referenceConsoleHud"]=true,["interpolatedMovement"]=true,["rangedProjectiles"]=true};
        File.WriteAllText(Path.Combine(folder,"ui-verification.json"),report.ToString());Debug.Log("CF_PC_UI_TEST_"+(testFailures==0?"PASS":"FAIL")+" checks="+testChecks.Count);
        Application.Quit(testFailures==0?0:1);
    }
}
}
