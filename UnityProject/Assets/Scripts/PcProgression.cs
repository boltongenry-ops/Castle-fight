using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    const string ExpertPartyTitle="Expert Party";
    PcProgressionStore progression;bool progressShop,challengeSettled;Vector2 progressionScroll;string purchaseConfirm;
    JObject activeChallenge;
    bool expertDuoTab;
    int[] duoOwnerRaces;
    JObject[] duoCatalogs;
    JObject duoBoss;
    string duoTransition;
    bool DuoBattle=>duoOwnerRaces!=null;
    int NetworkViewSide=>DuoBattle?0:networkSlot;
    string expertDuoTrial="";
    int expertDuoSeats=2;
    string[] expertDuoSupported=Array.Empty<string>();
    bool ExpertDuoLobby=>networkSlot>=0&&!string.IsNullOrEmpty((string)networkRoom?["challenge"]);
    string ActiveChallengeId=>(string)activeChallenge?["id"];
    string ActiveChallengeFamily=>HumanMatch.EpochalFamily(ActiveChallengeId);
    bool ActiveExpertTrial=>HumanMatch.IsExpertTrial(ActiveChallengeId);
    int challengeReward;int[] savedChallengeSetup;
    GameObject builderCosmetic;Material builderCosmeticMaterial;
    static readonly string[] ProgressRaces={"Human Alliance","Orcish Horde","Naga Faction","Nature Force","Chaos Legions","Northern Realms","Mech Coalition","Undead Forces","Corrupted Conglomerate","Elementals' Universe","Night Elfs","Elven Union","Ultimate Builder","Nerubian Swarm","Pandaren Order","Centaur Khanates","Pepe Brotherhood","Black Hand"};
    static JObject ExpertDefinition(JObject row,string summary=null,string description=null){
        row["id"]=HumanMatch.ExpertId((string)row["id"]);
        if(summary!=null)row["summary"]=summary;
        if(description!=null)row["description"]=description;
        return row;
    }

    internal static JArray ExpertChallengeCatalog()=>new JArray(
        ExpertDefinition(WinterTrialDefinition(),"Выживите в метели и остановите Ледяную королеву.","Метель замедляет ваших бойцов, а каждые 10 секунд одного сковывает лёд. При первом падении замок вмерзает в лёд, и Вельрана уничтожает вашу армию. Остановите королеву, чтобы снова атаковать замок."),
        ExpertDefinition(ChoirDefinition(),"После падения замка пробуждается надгробие.","На 4:00 начинается Восстание. Из могил в дымке выходят гули. После подготовки десятина отнимает 6% текущего здоровья бойцов каждые 15 секунд. По призрачному некрополю промахиваются 20% атак. При 50% здоровья босса могилы откроются у вашего замка. Падение замка пробуждает надгробие. Выдержите 90 секунд общего наступления и разрушьте его."),
        ExpertDefinition(HordeDefinition(),"После гибели цитадели Каржар штурмует ваш замок.",$"Уничтожьте цитадель Кряжа. Багровый Каржар с 5000 HP появится у вашего замка. У него божественная броня и {HumanMatch.YurneroDamage} урона Хаоса за удар. Он призывает два зеркальных образа, а его вихрь наносит урон и вызывает кровотечение. Для победы нужно одолеть самого Каржара."),
        ExpertDefinition(ProtocolDefinition(),"Постройки защищены от осады и отражают урон.","Замок и постройки босса получают на 60% меньше осадного урона и отражают 40% полученного урона. Две электростанции дают замку по 35% защиты. После залпа ворота открываются на 12 с. На 7:00 Терминатор идёт к вашему замку."),
        ExpertDefinition(AbyssDefinition(),"Гидра Бездны охраняет руины трона.",$"Выдержите приливы и натиск наг. Когда трон падёт, его место займёт Гидра Бездны с 4000 HP и божественной бронёй. За атаку она выпускает до {HumanMatch.HydraTargets} ядовитых снарядов по разным целям. Каждый наносит {HumanMatch.HydraDamage} урона Хаоса и замедляет цель. Победите гидру, чтобы завершить бой."),
        ExpertDefinition(QuackDefinition()),ChaosSealExpertDefinition(),EluneExpertDefinition(),AshenExpertDefinition());

    void LoadProgression(){
        var asset=ContentResources.Load<TextAsset>("PcProgression");
        if(!asset)throw new InvalidOperationException("Missing progression catalog");
        var data=JObject.Parse(asset.text);
        ChallengeCatalog034.Extend(data);
        ChallengeCampaign038.Extend(data);
        data["mythic"]=new JArray(WinterTrialDefinition(),ChoirDefinition(),HordeDefinition(),ProtocolDefinition(),AbyssDefinition(),QuackDefinition(),ChaosSealDefinition(),EluneDefinition(),AshenDefinition());
        data["expert"]=ExpertChallengeCatalog();
        var items=(JArray)data["items"];
        items.Add(new JObject{["id"]=MemePackId,["kind"]="stickers",["title"]="Рофлопак · местные легенды",["description"]="4 стикера: наги, гриб, вышки и Терминатор. Для личного чата и сетевого боя.",["cost"]=300});
        WorkshopCatalog038.Extend(items);
        WardrobeCatalog.Extend(items);
        progression=new PcProgressionStore(data,BattleLab.Arg("--pc-profile-file",Path.Combine(Application.persistentDataPath,"pc-profile-v1.json")));
    }
    void OpenProgression(bool shop){
        progressShop=shop;progressionScroll=Vector2.zero;purchaseConfirm=null;page=Page.Progression;
        mythicTab=expertTab=expertDuoTab=false;mythicSelection=null;
        Workshop.dragFinger=-1;Workshop.dragged=false;
        if(shop)OpenWorkshop();
    }
    void BeginChallenge(JObject row,int chosenRace=-1){
        if(ArenaBusy){Notice("Отмените рейтинговый поиск перед запуском боя.");return;}
        if(row==null||!RequireReforgedModels())return;EndChallenge();
        int player=chosenRace>=0?chosenRace:Array.IndexOf(ProgressRaces,(string)row["race"]);
        int enemy=Array.IndexOf(ProgressRaces,(string)row["opponent"]);
        if(!RaceStaged(player)||!RaceStaged(enemy)){Notice("Раса пока недоступна");return;}
        savedChallengeSetup=new[]{raceChoice,botRaceChoice,matchMode,roundsChoice,startGold,difficulty,aspectsOn?1:0};
        activeChallenge=(JObject)row.DeepClone();raceChoice=player;botRaceChoice=enemy;matchMode=0;roundsChoice=1;startGold=(int?)row["start_gold"]??500;difficulty=Mathf.Clamp((int?)row["difficulty"]??1,0,2);aspectsOn=false;
        AccountHub.challengeOwner=CloudProgression?AccountHub.owner:"";
        BeginOfflineVersus();Debug.Log("CF_PC_CHALLENGE_START id="+row["id"]+" rules="+row.ToString(Newtonsoft.Json.Formatting.None));
    }
    void EndChallenge(){if(savedChallengeSetup!=null){raceChoice=savedChallengeSetup[0];botRaceChoice=savedChallengeSetup[1];matchMode=savedChallengeSetup[2];roundsChoice=savedChallengeSetup[3];startGold=savedChallengeSetup[4];difficulty=savedChallengeSetup[5];aspectsOn=savedChallengeSetup[6]==1;savedChallengeSetup=null;}activeChallenge=null;challengeSettled=false;challengeReward=0;}
    void SettleChallenge(){
        if(activeChallenge==null||challengeSettled||onlineMatch)return;
        StopBossSoundtrack();
        if(match.ChallengeVictoryEligible)try{
            string id=(string)activeChallenge["id"];
            if(string.IsNullOrEmpty(AccountHub.challengeOwner))challengeReward=progression.Complete(id,match.Elapsed);
            else AccountChallengeVictory(id,match.Elapsed);
            ShareChallengeVictory(id);
        }catch(IOException error){Notice("Не удалось сохранить награду: "+error.Message);return;}
        challengeSettled=true;CaptureMythicScore();Debug.Log("CF_PC_CHALLENGE_RESULT id="+activeChallenge["id"]+" eligible="+match.ChallengeVictoryEligible+" reward="+challengeReward);
    }
    Color CosmeticColor(JObject row){return row!=null&&ColorUtility.TryParseHtmlString("#"+(string)row["color"],out var color)?color:new Color(.38f,.45f,.43f);}
    Texture2D ProfileAvatar(){
        var identity=networkProfile??(HasEndpointToken?Avatars.ownIdentity:null);
        if(identity==null&&HasEndpointToken)return null;
        if(!string.IsNullOrEmpty((string)identity?["avatar_ref"]))return AccountAvatar(identity);
        string avatarItem=identity==null?AccountEquipment("avatar"):
            HasNetworkProfile?(string)identity["equipped"]?["avatar"]??"":(string)identity["equipped"]??"";
        var row=progression.Item(avatarItem);
        var cosmetic=row==null?null:RaceEmblem((string)row["asset"]);
        if(cosmetic)return cosmetic;
        var image=AccountAvatar(identity);
        return image?image:unitIcons.FirstOrDefault();
    }
    void DrawProfileBadge(Rect rect){
        var frame=CosmeticColor(progression.Item(AccountEquipment("frame")));
        Fill(rect,new Color(.035f,.05f,.055f));
        var inner=new Rect(rect.x+4,rect.y+4,rect.width-8,rect.height-8);
        var icon=ProfileAvatar();
        if(icon)GUI.DrawTexture(inner,icon,ScaleMode.ScaleToFit);
        else DrawAtlasIcon(3,inner);
        Border(rect,frame,3);
    }
    void DrawProgression(){
        EnsureRaceStyles();if(progressShop){DrawWorkshop();return;}
        var all=(JArray)progression.Catalog["challenges"];
        var state=Workshop;
        AtlasSurface(new Rect(20,18,1240,684));
        DrawProfileBadge(new Rect(42,34,64,64));Text(126,30,740,49,"Испытания и награды",atlasTitle);
        int experience=all.OfType<JObject>().Where(row=>AccountCompleted((string)row["id"])).Sum(ChallengeCatalog034.Experience);
        int level=ChallengeCatalog034.Level(experience);
        Text(128,77,895,27,"Ур. "+level+" · "+ChallengeCatalog034.Title(level)+"  |  "+experience+" / "+ChallengeCatalog034.Threshold(level+1)+" опыта  |  "+all.Count(row=>AccountCompleted((string)row["id"]))+" / "+all.Count+" пройдено  |  "+AccountCoins+" жетонов",small);
        if(Button("progress.back",new Rect(1074,38,164,42),ExpertDuoLobby?"Покинуть":MythicRacePicker?"← Назад":"← В меню")){
            if(ExpertDuoLobby){SendNetwork(new JObject{["type"]="leave"});networkRoom=null;networkSlot=-1;ResetRecovery();}
            else if(MythicRacePicker)mythicSelection=null;else MainMenu();
        }
        if(HasNetworkProfile)DrawFriendsShortcut(new Rect(1011,38,49,42));
        bool menuEnabled=GUI.enabled;
        GUI.enabled=menuEnabled&&!ExpertDuoLobby;
        if(Button("progress.challenges",new Rect(42,116,208,42),"Все испытания",!state.siegeOnly&&!mythicTab&&!expertDuoTab)){
            state.siegeOnly=mythicTab=expertTab=expertDuoTab=false;mythicSelection=null;progressionScroll=Vector2.zero;
        }
        if(Button("progress.siege",new Rect(260,116,180,42),"Осадные",state.siegeOnly&&!mythicTab&&!expertDuoTab)){
            state.siegeOnly=true;mythicTab=expertTab=expertDuoTab=false;mythicSelection=null;progressionScroll=Vector2.zero;
        }
        if(Button("progress.mythic",new Rect(450,116,205,42),"Эпохальные",mythicTab&&!expertTab)){expertDuoTab=false;OpenMythicTab(false);}
        if(Button("progress.expert",new Rect(665,116,160,42),"Эксперт",mythicTab&&expertTab)){expertDuoTab=false;OpenMythicTab(true);}
        GUI.enabled=menuEnabled;
        if(Button("progress.expert-duo",new Rect(835,116,194,42),ExpertPartyTitle,expertDuoTab)&&!ExpertDuoLobby){
            mythicTab=expertTab=false;mythicSelection=null;expertDuoTab=true;
            if(!directoryReady&&!directoryLoading)BeginDirectory();
        }
        GUI.enabled=menuEnabled&&!ExpertDuoLobby;
        // The set store and arsenal have their own entry points in the main menu.
        GUI.enabled=menuEnabled;
        if(expertDuoTab){DrawExpertDuo();return;}
        if(MythicRacePicker){DrawMythicRacePicker();return;}
        if(mythicTab){DrawMythicChallenges();return;}
        var rows=all.OfType<JObject>().Where(row=>!state.siegeOnly||ChallengeCampaign038.IsSiege(row)).ToArray();
        const int cardHeight=174;
        state.maxChallengeScroll=Mathf.Max(0,rows.Length*(cardHeight+10)-502);
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!state.dragged;
        progressionScroll=GUI.BeginScrollView(new Rect(40,176,1200,502),progressionScroll,new Rect(0,0,1174,rows.Length*(cardHeight+10)));
        for(int i=0;i<rows.Length;i++){
            var row=rows[i];string id=(string)row["id"];float y=i*(cardHeight+10);
            AtlasTile(new Rect(0,y,1170,cardHeight),false,false);
            AtlasScene(3,new Rect(12,y+13,102,146));
            Fill(new Rect(12,y+13,102,146),new Color(.033f,.042f,.023f,.5f));
            int a=Array.IndexOf(ProgressRaces,(string)row["race"]),b=Array.IndexOf(ProgressRaces,(string)row["opponent"]);var first=RaceEmblem(a);var second=RaceEmblem(b);
            if(first)GUI.DrawTexture(new Rect(18,y+30,52,52),first,ScaleMode.ScaleToFit);
            if(second)GUI.DrawTexture(new Rect(58,y+87,52,52),second,ScaleMode.ScaleToFit);
            Text(128,y+12,790,34,(string)row["title"],raceTitleStyle);Text(128,y+50,816,76,(string)row["description"],new GUIStyle(label){fontSize=18,wordWrap=true});
            bool done=AccountCompleted(id);
            float best=AccountBest(id);
            string summary=done?"Пройдено"+(best>0?" · лучший результат "+TimeSpan.FromSeconds(best).ToString(@"mm\:ss"):""):
                "Награда: "+row["reward"]+" жетонов · "+ChallengeCatalog034.Experience(row)+" опыта · "+((int?)row["difficulty"]==2?"сложный":"обычный")+" бот";
            Text(128,y+139,800,25,summary,small);
            if(Button("challenge."+id,new Rect(978,y+48,172,48),done?"Повторить":"Начать",!done)){
                BeginChallenge(row);
                break;
            }
        }
        GUI.EndScrollView();
        GUI.enabled=enabled;
    }

    void DrawExpertDuo(){
        if(showNetworkProfile){DrawNetworkProfile();return;}
        AtlasSurface(new Rect(42,177,514,492));
        AtlasSurface(new Rect(569,177,669,492));
        Text(66,195,464,45,"Испытание",heading);
        Text(593,195,618,45,"Команда",heading);
        bool joined=ExpertDuoLobby;
        string trial=joined?((string)networkRoom?["challenge"]??expertDuoTrial):expertDuoTrial;
        var trials=((JArray)progression.Catalog["expert"]).OfType<JObject>().ToArray();
        var selected=trials.FirstOrDefault(row=>(string)row["id"]==trial);
        int target=joined?(int?)networkRoom["party_size"]??2:expertDuoSeats;
        bool enabled=GUI.enabled;
        GUI.enabled=enabled&&(!joined||networkSlot==0);
        for(int i=0;i<trials.Length;i++){
            var row=trials[i];
            string id=(string)row["id"];
            if(!Button("duo.trial."+id,new Rect(65,252+i*39,468,35),(string)row["title"],trial==id))continue;
            if(joined)ConfigureExpertDuo(id,target);else expertDuoTrial=id;
        }
        if(Button("duo.size.2",new Rect(65,578,228,45),"2 игрока · ×2,5",target==2)){
            if(joined)ConfigureExpertDuo(trial,2);else expertDuoSeats=2;
        }
        if(Button("duo.size.3",new Rect(305,578,228,45),"3 игрока · ×4",target==3)){
            if(joined)ConfigureExpertDuo(trial,3);else expertDuoSeats=3;
        }
        GUI.enabled=enabled;
        string selectedName=selected==null?"Выберите испытание":"Выбрано: "+(string)selected["title"];
        Text(68,632,460,26,FitAtlasLabel(selectedName,460,label),label);
        Text(593,238,618,28,"У каждого своя раса и казна. Замок общий.",small);
        var roster=joined?networkRoom["players"] as JArray:null;
        for(int slot=0;slot<3;slot++){
            float y=278+slot*75;
            AtlasTile(new Rect(593,y,621,66),joined&&slot==networkSlot,false);
            var member=roster!=null&&slot<roster.Count?roster[slot] as JObject:null;
            bool occupied=member?.HasValues==true;
            int race=occupied?Array.IndexOf(networkRaceNames,(string)member["race"]):-1;
            var emblem=race>=0?RaceEmblem(race):null;
            if(emblem)GUI.DrawTexture(new Rect(607,y+8,48,48),emblem,ScaleMode.ScaleToFit);
            Text(670,y+6,346,27,FitAtlasLabel(occupied?(string)member["name"]??"Игрок":slot>=target?"Резервное место":"Свободное место",346,label),label);
            if(occupied)Text(670,y+34,346,23,race<0?"":networkRaceLabels[race],small);
            if(occupied)Text(1032,y+15,158,30,(bool?)member["ready"]==true?"Готов":"Не готов",small);
        }
        Text(593,512,622,33,FitAtlasLabel(directoryStatus,622,small),small);
        if(joined){
            bool ready=(bool?)roster?[networkSlot]?["ready"]==true;
            if(LobbyButton("duo.race",new Rect(593,558,197,47),"Выбрать расу"))ChangeRace();
            GUI.enabled=enabled&&networkSlot==0&&(roster?.Count(p=>p is JObject member&&member.HasValues)??0)<target;
            if(LobbyButton("duo.invite",new Rect(802,558,197,47),"Пригласить друга"))OpenFriendsOverlay();
            GUI.enabled=enabled;
            if(LobbyButton("duo.ready",new Rect(1010,558,204,47),ready?"Снять готовность":"Я готов",!ready))SetNetworkReady(!ready);
            if(showNetworkRacePicker)DrawNetworkRacePicker();
        }else{
            GUI.enabled=enabled&&!ArenaBusy&&directoryReady&&directoryCanCreate&&HasNetworkProfile&&selected!=null&&expertDuoSupported.Contains(trial);
            if(LobbyButton("duo.create",new Rect(593,558,342,47),"Создать комнату",true)){
                var request=PcNetworkClient.Handshake("create","",networkName,networkRaceNames[networkRace]);
                request["challenge"]=trial;request["party_size"]=target;
                SendNetwork(request);
            }
            GUI.enabled=enabled;
            if(!HasNetworkProfile&&LobbyButton("duo.sign-in",new Rect(949,558,265,47),"Войти в профиль")){
                showNetworkProfile=true;profileName=networkName;if(!directoryReady)BeginDirectory();
            }
            if(directoryReady&&expertDuoSupported.Length==0)Text(593,617,621,29,"Сервер пока не поддерживает совместные испытания.",small);
        }
    }

    void ConfigureExpertDuo(string challenge,int seats)=>SendNetwork(new JObject{
        ["type"]="coop_config",["challenge"]=challenge,["party_size"]=seats
    });

    int BattleOwnerRace(int owner)=>DuoBattle?duoOwnerRaces[owner]:owner==0?matchRace:matchBotRace;
    int NetworkPartyOwner(int slot)=>slot==0?0:slot+1;

    IEnumerator ExpertDuoVersus(JObject packet){
        var names=packet["races"] as JArray;
        var draws=packet["ultimate_loadouts"] as JArray;
        string challenge=(string)packet["challenge"];
        var rules=ExpertChallengeCatalog().OfType<JObject>().FirstOrDefault(row=>(string)row["id"]==challenge);
        if(names==null||names.Count<2||names.Count>3||networkSlot<0||networkSlot>=names.Count||rules==null||
           (string)packet["opponent"]!=(string)rules["opponent"])
            throw new InvalidDataException("Не удалось открыть совместное испытание.");
        var seats=names.Values<string>().Select(name=>Array.IndexOf(networkRaceNames,name)).ToArray();
        int a=seats[networkSlot],b=Array.IndexOf(networkRaceNames,(string)rules["opponent"]);
        if(seats.Any(race=>race<0)||b<0)throw new InvalidDataException("Неизвестная раса совместного боя.");
        int[] order=new[]{networkSlot}.Concat(Enumerable.Range(0,seats.Length).Where(slot=>slot!=networkSlot)).ToArray();
        int[] races=new[]{a,b}.Concat(order.Skip(1).Select(slot=>seats[slot])).ToArray();
        int[] owners=new[]{NetworkPartyOwner(networkSlot),1}.Concat(order.Skip(1).Select(NetworkPartyOwner)).ToArray();

        BeginVersus(a,b,true);int generation=versusSerial;
        versusNameB=(string)rules["title"];
        yield return LoadVersusArt(generation);
        if(generation!=versusSerial)yield break;
        if(MobileContent.Active){
            yield return PrepareMobileMatch(a,b);
            foreach(int race in races.Skip(2).Distinct())if(race!=a&&race!=b)yield return PrepareMobileRace(race);
            MobileContent.Current.Ready();
        }else{
            yield return PrepareDesktopMatch(a,b,generation);
            foreach(int race in races.Skip(2).Distinct())if(race!=a&&race!=b){
                yield return PandarenArt.PrepareRaces(race);
                if(race==BlackHand.Race)yield return BlackHandArt.Open(HdModels.Asset<Shader>("reforged-shader"));
                LoadDesktopRace(race);
            }
        }
        if(generation!=versusSerial)yield break;
        yield return PrepareWardrobeModel(a,generation);
        if(generation!=versusSerial)yield break;
        if(races.Any(RaceCanProduceTwins))yield return LoadDemonTwinArt(generation);
        if(races.Any(UsesNerubArt))yield return PrepareNerubArt(generation);
        if(races.Contains(PepeContent.Race))yield return LoadGreatQuackArt(generation);
        if(generation!=versusSerial)yield break;

        var playable=new JObject[races.Length];
        for(int owner=0;owner<races.Length;owner++){
            int race=races[owner];
            playable[owner]=JObject.Parse(RaceCatalog(race));
            if(race==12)ApplySpectatorUltimate(ref playable[owner],race,draws,order[owner==0?0:owner-1]);
        }
        SaveOfflineNetworkSetup();
        activeChallenge=rules;raceChoice=a;botRaceChoice=b;matchMode=0;roundsChoice=1;aspectsOn=false;
        startGold=(int?)rules["start_gold"]??500;difficulty=2;
        duoOwnerRaces=races;duoCatalogs=playable;
        series=new PcSeries(1);
        try{StartRound();}
        finally{duoCatalogs=null;}
        onlineFog=true;match.NetworkReplica=true;
        onlineReplica=new PcServerReplica(match,0,OnlineKind,owners);
        onlineMatch=true;onlineStarted=false;onlineDecision=false;
        ResetBattleSocial();
        if(match.EluneActive)yield return PrepareMoonResources(generation);
        if(match.EternalWinter)yield return PrepareWinterPresentation(generation);
        else if(match.FuneralChoir){yield return PrepareRitualGround(generation,true);yield return PrepareChoirMusic(generation);}
        else{
            if(match.CursedHorde){yield return PrepareYurneroArt(generation);yield return PrepareHordeGround(generation);}
            yield return PrepareBossSoundtrack(generation);
        }
        if(generation!=versusSerial)yield break;
        RenderMatch();versusPrepared=true;
        yield return HoldReadyVersus(generation);
        if(generation!=versusSerial)yield break;
        CloseVersus();
        StartBossSoundtrack();
        while(onlineMatch&&ChallengePresentationPlaying)yield return null;
        if(onlineMatch)SendNetwork(new JObject{["type"]="loaded"});
    }

    void DrawChallengeHud(){
        if(activeChallenge==null)return;
        if(DuoBattle&&!string.IsNullOrEmpty(duoTransition)){
            var stage=new Rect(342,132,596,53);
            AtlasSurface(stage,true);
            string line=duoTransition=="elune"?"Луна раскалывается":duoTransition=="elune-queen"?"Последняя охота Следопытки":duoTransition=="winter"?"Ледяная королева пробуждается":
                duoTransition=="horde"?"Каржар выходит на бой":"Великий Квак взывает к ливню";
            FitBossText(new Rect(stage.x+16,stage.y+5,stage.width-32,43),line,heading,23);
        }
        if(match.QuackActive){DrawQuackHud();return;}
        if(match.LastProtocol){DrawProtocolHud();return;}
        if(match.AbyssTrialActive){DrawAbyssHud();return;}
        if(match.EluneActive){DrawMoonHud();return;}
        if(match.AshenActive){DrawAshenHud();return;}
        if(match.ChaosSealActive){DrawChaosSealHud();return;}
        if(match.CursedHorde){DrawHordeHud();return;}
        if(match.FuneralChoir){DrawChoirHud();return;}
        if(match.EternalWinter){DrawWinterHud();return;}
        var strip=new Rect(210,36,661,55);
        Fill(strip,new Color(.015f,.025f,.03f,.89f));
        string titleText=(string)activeChallenge["title"];
        float survival=match.ChallengeSurvivalTime;
        float timeLimit=survival>0?survival:HumanMatch.F(activeChallenge,"max_seconds");
        if(timeLimit>0){
            string remaining=TimeSpan.FromSeconds(Mathf.Max(0,timeLimit-match.Elapsed)).ToString(@"mm\:ss");
            titleText+=(survival>0?" · удержать ещё ":" · до срока ")+remaining;
        }
        var details=new System.Collections.Generic.List<string>();
        if(activeChallenge["max_buildings"]!=null)details.Add("постройки "+match.Huts.Count(h=>h.team==0)+"/"+activeChallenge["max_buildings"]);
        if(activeChallenge["max_producers"]!=null)details.Add("производителей ≤ "+activeChallenge["max_producers"]);
        if(activeChallenge["min_upgraded_buildings"]!=null)details.Add("улучшено "+match.ChallengeUpgradedBuildings+"/"+activeChallenge["min_upgraded_buildings"]);
        if(activeChallenge["min_distinct_producers"]!=null)details.Add("ветки "+match.ChallengeProducerFamilies+"/"+activeChallenge["min_distinct_producers"]);
        float health=HumanMatch.F(activeChallenge,"min_castle_fraction");
        if(health>0)details.Add("замок ≥ "+Mathf.RoundToInt(health*100)+"%");
        if(details.Count==0&&ChallengeCampaign038.IsSiege(activeChallenge))
            details.Add("предел HP "+match.CastleHealthLimit(0).ToString("F0")+" / "+match.CastleHealthLimit(1).ToString("F0"));
        Text(221,39,630,27,titleText,small);
        if(details.Count>0)Text(221,62,630,26,string.Join(" · ",details),small);
    }
    void DrawChallengeResult(){if(activeChallenge==null)return;string result=!match.ChallengeVictoryEligible?"Условия испытания не выполнены":CurrentMythic?"Испытание пройдено":challengeReward>0?"+"+challengeReward+" жетонов · +"+ChallengeCatalog034.Experience(activeChallenge)+" опыта · ур. "+progression.MasteryLevel:"Испытание пройдено · награда уже получена";if(!challengeSettled&&match.ChallengeVictoryEligible){if(Button("challenge.retry-save",new Rect(450,345,380,32),"Повторить сохранение"))SettleChallenge();}else Text(450,345,380,35,result,small);
        if(CurrentMythic&&match.ChallengeVictoryEligible){
            if(mythicPlace>0)Text(450,512,380,30,"Ваше место · "+mythicPlace,small);
            else if(pendingMythicScore!=null&&LobbyButton("mythic.score.open",new Rect(450,509,380,39),mythicScoreSending?"Сохраняем…":"Записать в таблицу"))SubmitPendingMythicScore();
        }
    }
    void RenderBuilderCosmetic(){
        string id=progression==null?"":AccountEquipment("aura");
        if(onlineMatch||match==null||!builders[0]){
            ClearWorkshopBattle();if(builderCosmetic)builderCosmetic.SetActive(false);return;
        }
        UpdateWorkshopBattle(builders[0],id);
        if(id!="aura_jade"&&id!="aura_flame"){if(builderCosmetic)builderCosmetic.SetActive(false);return;}
        if(!builderCosmetic){builderCosmetic=Ring("Local cosmetic builder aura",visuals.transform);if(!builderCosmeticMaterial)builderCosmeticMaterial=new Material(overlayMaterial);builderCosmetic.GetComponent<Renderer>().sharedMaterial=builderCosmeticMaterial;}
        builderCosmetic.SetActive(true);var color=CosmeticColor(progression.Item(id));builderCosmeticMaterial.color=new Color(color.r,color.g,color.b,.7f);builderCosmetic.transform.position=builders[0].transform.position+Vector3.up*.13f;builderCosmetic.transform.localScale=Vector3.one*(1.15f+Mathf.Sin(Time.unscaledTime*2)*.04f);UpdateRichAura(id);
    }
}
}
