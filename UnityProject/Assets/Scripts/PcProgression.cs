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
        ExpertDefinition(QuackDefinition(),description:"В половине случаев вместо вашего бойца выходит противник. После первого падения замок врага оживает, ваша армия исчезает и начинается ливень. На поле могут оставаться до 30 Великих Кваков. Спасительный взрыв теперь бьёт по своим. Снова разрушьте замок."),ChaosSealExpertDefinition(),EluneExpertDefinition(),AshenExpertDefinition());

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
        if(!shop)ResetGallery();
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
    // The benefit and the place use separate rows. A failed side objective
    // must not be presented as a completed challenge or a claimed reward.
    string TrialConditionNote(){
        float limit=HumanMatch.F(activeChallenge,"max_seconds",float.MaxValue);
        if(match.Elapsed>limit)return "Время вышло  ·  лимит "+TimeSpan.FromSeconds(limit).ToString(@"mm\:ss");
        float hp=HumanMatch.F(activeChallenge,"min_castle_fraction"),shield=match.CastleHealthLimit(0);
        if(hp>0&&match.CastleHp[0]<shield*hp)
            return "Прочность замка  ·  "+Mathf.FloorToInt(100*Mathf.Max(0,match.CastleHp[0])/Mathf.Max(1,shield))+"% из необходимых "+Mathf.RoundToInt(100*hp)+"%";
        float upgrades=HumanMatch.F(activeChallenge,"min_upgraded_buildings");
        if(match.ChallengeUpgradedBuildings<upgrades)return "Улучшено построек  ·  "+match.ChallengeUpgradedBuildings+" из "+upgrades;
        float families=HumanMatch.F(activeChallenge,"min_distinct_producers");
        if(match.ChallengeProducerFamilies<families)return "Ветки войск  ·  "+match.ChallengeProducerFamilies+" из "+families;
        return "Условия испытания не выполнены";
    }

    void DrawChallengeResult(){
        if(activeChallenge==null||onlineMatch)return;
        if(!match.ChallengeVictoryEligible){
            FinaleLabel(new Rect(203,454,874,42),TrialConditionNote(),21,FinalePaper);
            return;
        }
        if(!challengeSettled){
            if(Button("challenge.retry-save",new Rect(450,451,380,54),"Повторить сохранение"))SettleChallenge();
            return;
        }
        if(CurrentMythic){
            if(mythicPlace>0)FinaleLabel(new Rect(260,451,760,50),"Ваше место в таблице  ·  "+mythicPlace,21,FinalePaper);
            else if(pendingMythicScore!=null){
                if(LobbyButton("mythic.score.open",new Rect(450,451,380,54),mythicScoreSending?"Сохраняем…":"Записать в таблицу"))SubmitPendingMythicScore();
            }else FinaleLabel(new Rect(260,451,760,50),"Испытание пройдено",21,FinalePaper);
        }else{
            string reward=challengeReward>0?"+"+challengeReward+" жетонов  ·  +"+ChallengeCatalog034.Experience(activeChallenge)+" опыта  ·  ур. "+progression.MasteryLevel:
                "Испытание пройдено  ·  награда уже получена";
            FinaleLabel(new Rect(183,454,914,42),reward,20,FinalePaper);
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
