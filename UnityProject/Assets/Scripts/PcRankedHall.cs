using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // The rank page is navigation, not ownership of a gateway queue slot.
    // Only its explicit cancel action, a terminal server response or a lost
    // connection releases the queue. A profile visit and Back do not.
    bool rankedHall,rankedRequest,rankedCancelling,rankedAccepting,rankedRules;
    string rankedIssue="";
    double rankedSince=-1,rankedAckBy,rankedLastState;
    float rankedOpenedAt;
    bool RankedHallVisible=>rankedHall&&page==Page.Network&&!showNetworkProfile&&networkSlot<0;
    bool RankedSearchActive=>arenaOpen&&(ArenaQueue||rankedRequest||rankedCancelling);
    bool RankedCanSearch=>RankedHallVisible&&arenaOpen&&!ArenaBusy&&ArenaPhase=="idle"&&
        arena?["pts"]?.Type==JTokenType.Integer&&HasNetworkProfile&&directoryReady&&arenaSupported&&
        network!=null&&network.Connected&&!SpectatorOpen&&spectatorRequestDeadline==0&&!onlineMatch;
    int RankedSeconds=>rankedSince<0?0:(int)Math.Max(0,Time.realtimeSinceStartupAsDouble-rankedSince);
    string RankedTime{
        get{
            int total=RankedSeconds;
            return (total/60).ToString("00",CultureInfo.InvariantCulture)+":"+
                (total%60).ToString("00",CultureInfo.InvariantCulture);
        }
    }

    void ResetRankedSession(){
        ClearRankedPortraits();
        rankedHall=rankedRequest=rankedCancelling=rankedAccepting=rankedRules=false;
        rankedIssue="";rankedSince=-1;rankedAckBy=rankedLastState=0;
    }
    void OpenRankedHall(){
        if(ArenaModal||ArenaDraft||onlineMatch||networkSlot>=0||SpectatorOpen)return;
        if(!RankedSearchActive&&!RankedHallVisible)CloseArena();
        CloseAccountOverlay();CloseAccountKeyboard();OpenSocialTab(0);
        showNetworkRacePicker=networkChooser=networkEndpointOpen=showNetworkProfile=false;
        networkEntryAccount=false;directRooms=false;
        page=Page.Network;rankedHall=true;rankedRules=false;rankedOpenedAt=Time.unscaledTime;
        if(RankedSearchActive)return;
        if(!directoryReady&&!directoryLoading)ConnectRanked();
        UpdateRankedHall();
    }
    void ConnectRanked(){
        if(testing){
            string address=BattleLab.Arg("--pc-directory-url");
            if(address=="")return;
            directoryEndpoint=address;
        }
        BeginDirectory();
    }
    void BackFromRankedHall(){
        if(rankedRules){rankedRules=false;return;}
        rankedHall=false;
        if(!ArenaBusy)CloseArena();
        ExitNetworkToMenu();
    }
    void RankedDisconnect(){
        bool keep=rankedHall&&page==Page.Network;
        bool lost=ArenaBusy;
        CloseArena();
        if(!lost&&!keep)return;
        rankedHall=keep;
        string why=lost?"Связь потеряна. Поиск остановлен.":"Нет связи с сервером.";
        if(keep)rankedIssue=why;
        else Notice(why);
    }
    void RankedTransportFailure(){
        if(!arenaOpen||onlineMatch||networkSlot>=0)return;
        // An unacknowledged search must not become a hidden second request.
        // Dropping this socket lets the gateway discard the original slot.
        RankedDisconnect();
        bool keep=rankedHall;string why=rankedIssue;
        StopDirectory();
        rankedHall=keep;rankedIssue=why;
    }
    void RankedServerError(string message){
        if(!arenaOpen)return;
        if(rankedHall)rankedIssue=message;
        else if(RankedSearchActive)Notice(message);
    }
    void UpdateRankedHall(){
        if(rankedHall&&(page!=Page.Network||networkSlot>=0))rankedHall=false;
        if(!rankedHall&&arenaOpen&&!ArenaBusy){CloseArena();return;}
        double now=Time.realtimeSinceStartupAsDouble;
        if(arenaOpen&&((rankedAckBy>0&&now>=rankedAckBy)||
            ((ArenaQueue||ArenaModal)&&now-rankedLastState>30))){
            RankedTransportFailure();return;
        }
        // Never start or silently resume a search when visiting the page.
        // Ask for the authoritative points only once, after authentication.
        if(!RankedHallVisible||arenaOpen||!directoryReady||!arenaSupported||
            network==null||!network.Connected||!HasNetworkProfile)return;
        arenaOpen=true;rankedAckBy=now+15;
        ArenaSend("info");
    }
    void StartRankedSearch(){
        if(!RankedCanSearch||!RequireReforgedModels())return;
        rankedIssue="";rankedRequest=true;rankedRules=false;
        rankedSince=Time.realtimeSinceStartupAsDouble;
        rankedAckBy=rankedSince+15;
        ArenaSend("search");
    }
    void CancelRankedSearch(){
        if(rankedCancelling||rankedAccepting||(!RankedSearchActive&&!ArenaModal))return;
        rankedCancelling=true;rankedAckBy=Time.realtimeSinceStartupAsDouble+15;
        ArenaSend("cancel");ArenaSound(5);
    }
    void ApplyRankedUpdate(string prev,JObject packet){
        double now=Time.realtimeSinceStartupAsDouble;
        rankedLastState=now;
        if(prev=="found"&&!ArenaModal)ClearRankedPortraits();
        if(ArenaPhase=="idle"){
            string message=(string)packet["message"]??"";
            rankedAccepting=rankedCancelling=rankedRequest=false;
            rankedAckBy=0;rankedSince=-1;
            if(!rankedHall){CloseArena();if(message!="")Notice(message);return;}
            if(message!="")rankedIssue=message;
            else if(prev!="idle")rankedIssue="";
            return;
        }
        if((string)packet["mode"] is string mode)arenaRandom=mode=="random";
        rankedRequest=false;rankedIssue="";if(ArenaPhase!=prev)rankedRules=false;
        if(ArenaQueue){
            // elapsed is a whole-second sample sent about once a second.
            // Keep the earlier anchor to avoid rewinding on every packet.
            double start=now-Math.Max(0,(double?)packet["elapsed"]??0);
            rankedSince=rankedSince<0||prev=="found"?start:Math.Min(rankedSince,start);
            rankedAccepting=false;
            if(!rankedCancelling)rankedAckBy=0;
            return;
        }
        if(ArenaModal){
            if(OfferReady(packet,(int?)packet["slot"]??0))
                rankedAccepting=false;
            if(!rankedAccepting&&!rankedCancelling)rankedAckBy=0;
            return;
        }
        if(ArenaDraft){
            rankedHall=rankedAccepting=rankedCancelling=false;
            rankedSince=-1;rankedAckBy=0;
        }
    }

    // Only reserve a dock where the host has genuine free space. On other
    // pages the queue continues silently and the offer still takes priority.
    Rect rankedHomeDock=new Rect(990,112,252,60);
    void DrawHomeRankedSearch(Rect anchor){rankedHomeDock=anchor;}
    Rect ArenaDock=>page==Page.Main?rankedHomeDock:networkChooser?
        new Rect(975,78,252,56):new Rect(384,132,260,56);
    bool ShowRankedDock=>RankedSearchActive&&!RankedHallVisible&&!ArenaModal&&!ArenaDraft&&
        !AccountOverlayOpen&&!Avatars.open&&!showNetworkProfile&&!showNetworkRacePicker&&
        !showVoicePanel&&!showUpdatePanel&&!showStickerPicker&&!networkEndpointOpen&&
        (page==Page.Main||page==Page.Network&&networkSlot<0&&socialTab==0);

    static readonly Rect LadderBack=new Rect(32,13,170,67);
    static readonly Rect LadderRules=new Rect(1040,13,206,67);
    static readonly Rect LadderMain=new Rect(443,577,394,95);
    static readonly Rect LadderFixed=new Rect(380,465,252,66);
    static readonly Rect LadderRandom=new Rect(648,465,252,66);
    static readonly Rect LadderCancel=new Rect(488,573,304,94);
    static readonly Rect LadderAccept=new Rect(344,505,325,94);
    static readonly Rect LadderDecline=new Rect(700,505,230,94);
    static readonly Color LadderGold=new Color(1,.817f,.485f);
    static readonly Color LadderIvory=new Color(1,.955f,.834f);
    static readonly Color LadderSoft=new Color(.79f,.838f,.85f);
    static readonly Color LadderMint=new Color(.54f,.925f,.836f);
    static readonly Color LadderRose=new Color(1,.704f,.578f);
    Texture2D rankedCurtain,rankedOrbit,rankedChip,rankedEmblem;
    int rankedEmblemTier=-1;
    void ReleaseRankedArt(){
        if(rankedCurtain)Destroy(rankedCurtain);
        if(rankedOrbit)Destroy(rankedOrbit);
        if(rankedChip)Destroy(rankedChip);
        if(rankedEmblem)Destroy(rankedEmblem);
    }
    static Texture2D RankedTexture(string name,int width,int height,Color32[] pixels){
        var tex=new Texture2D(width,height,TextureFormat.RGBA32,false){
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,name=name,
            hideFlags=HideFlags.HideAndDontSave};
        tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
    }
    void DrawArenaDock(){
        Rect r=ArenaDock;
        bool hot=CouncilHot(r);
        if(Event.current.type==EventType.Repaint){
            if(!rankedChip){
                const int w=128,h=32;var px=new Color32[w*h];
                for(int i=0;i<px.Length;i++){
                    float u=(i%w+.5f)/w,v=(i/w+.5f)/h;
                    float a=Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*7)*Mathf.SmoothStep(0,1,Mathf.Min(v,1-v)*4);
                    px[i]=new Color(.013f,.058f,.082f,a*.95f);
                }
                rankedChip=RankedTexture("Ranked search ribbon",w,h,px);
            }
            GUI.DrawTexture(r,rankedChip);
            CouncilText(new Rect(r.x+18,r.y,r.width-113,r.height),"Поиск игры",19,hot?LadderIvory:LadderSoft);
            CouncilText(new Rect(r.xMax-95,r.y,76,r.height),RankedTime,20,LadderGold,true);
            ResultGlow(r.center.x,r.yMax-6,r.width*.97f,2.4f,hot?LadderGold:LadderMint);
        }
    }
    void RankedBackdrop(){
        if(Event.current.type!=EventType.Repaint)return;
        if(!rankedCurtain){
            const int w=160,h=96;var px=new Color32[w*h];
            for(int i=0;i<px.Length;i++){
                float x=(i%w+.5f)/w*2-1,y=(i/w+.5f)/h;
                float shade=Mathf.Exp(-x*x*7.7f);
                float low=1-Mathf.SmoothStep(0,1,y*1.6f);
                float edge=Mathf.SmoothStep(0,1,Mathf.Abs(y-.52f)*2);
                px[i]=new Color(.014f,.043f,.074f,Mathf.Clamp(.36f+shade*.36f+edge*.2f+low*.18f,.18f,.97f));
            }
            rankedCurtain=RankedTexture("Ranked hall dusk",w,h,px);
        }
        var original=GUI.color;
        if(ArenaModal){
            GUI.color=Color.white;
            if(campaignMap)GUI.DrawTexture(CouncilFull,campaignMap,ScaleMode.ScaleAndCrop);
            else Fill(CouncilFull,new Color(.03f,.05f,.08f));
        }
        GUI.color=Color.white;
        GUI.DrawTexture(CouncilFull,rankedCurtain);
        GUI.color=original;
    }
    void RankedHalo(float cy,float diameter,bool moving){
        if(Event.current.type!=EventType.Repaint)return;
        if(!rankedOrbit){
            const int n=384;var px=new Color32[n*n];
            for(int i=0;i<px.Length;i++){
                float x=i%n-191.5f,y=i/n-191.5f;
                float d=Mathf.Sqrt(x*x+y*y),theta=Mathf.Atan2(y,x);
                float glint=Mathf.Pow(Mathf.Abs(Mathf.Cos(theta)),18);
                float line=Mathf.Clamp01(1.37f-Mathf.Abs(d-165));
                float echo=Mathf.Clamp01(1.2f-Mathf.Abs(d-175));
                float haze=Mathf.Exp(-Mathf.Abs(d-165)*.18f);
                px[i]=new Color(1,.734f+.23f*glint,.347f+.34f*glint,
                    (.56f+.43f*glint)*(line+echo*.65f+glint*haze*.54f));
            }
            rankedOrbit=RankedTexture("Ranked constellation",n,n,px);
        }
        var matrix=GUI.matrix;var tint=GUI.color;
        try{
            float now=Time.unscaledTime;
            ResultGlow(640,cy,diameter*2.35f,diameter*1.82f,new Color(.28f,.61f,.93f,moving?.34f:.23f));
            ResultGlow(640,cy,diameter*1.32f,diameter*1.32f,new Color(1,.62f,.22f,.13f+.05f*Mathf.Sin(now*2)));
            GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(640,cy,0),Quaternion.Euler(0,0,now*(moving?43:6)),Vector3.one);
            GUI.DrawTexture(new Rect(-diameter/2,-diameter/2,diameter,diameter),rankedOrbit);
            if(moving){
                for(int i=0;i<2;i++){
                    float x=diameter*.430f*(i==0?-1:1);
                    ResultGlow(x,0,65,65,new Color(1,.65f,.2f,.45f));
                    ResultDiamond(x,0,9,LadderIvory);
                }
            }
        }finally{GUI.matrix=matrix;GUI.color=tint;}
    }
    // The rank atlas contains a faint rectangular matte in every cell.
    // Cache one cell for the large presentation only. Preserve its RGB,
    // UV extent and opaque artwork; the profile keeps the original atlas.
    void RankedCrest(Rect rect,int tier){
        var atlas=FrontendTexture(ref rankSheet,"rank-emblems.png");
        if(!atlas||!atlas.isReadable){
            RankImage(rect,RankThresholds[tier]);return;
        }
        if(!rankedEmblem||rankedEmblemTier!=tier){
            int width=atlas.width/3,split=Mathf.RoundToInt(atlas.height*(462f/1024f));
            int height=tier<3?split:atlas.height-split;
            var cell=atlas.GetPixels(tier%3*width,tier<3?atlas.height-split:0,width,height);
            for(int i=0;i<cell.Length;i++){
                float a=cell[i].a;
                cell[i].a=a*Mathf.SmoothStep(0,1,(a-.46f)/.41f);
            }
            if(rankedEmblem)Destroy(rankedEmblem);
            rankedEmblemTier=tier;
            rankedEmblem=new Texture2D(width,height,TextureFormat.RGBA32,false){
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,
                name="Ranked insignia",hideFlags=HideFlags.HideAndDontSave};
            rankedEmblem.SetPixels(cell);rankedEmblem.Apply(false,true);
        }
        GUI.DrawTexture(rect,rankedEmblem);
    }
    void RankedMedallion(float cy,float size,bool moving){
        if(Event.current.type!=EventType.Repaint)return;
        float age=Mathf.Max(0,Time.unscaledTime-rankedOpenedAt);
        float intro=Mathf.SmoothStep(.92f,1,age/.46f);
        size*=intro;
        RankedHalo(cy,size*1.24f,moving);
        if(arena?["pts"]?.Type==JTokenType.Integer){
            int tier=Mathf.Min(RankThresholds.Length-1,Division(arenaPts));
            float height=size*(tier<3?462/512f:562/512f);
            float y=cy+Mathf.Sin(Time.unscaledTime*1.33f)*2.1f;
            RankedCrest(new Rect(640-size/2,y-height/2,size,height),tier);
        }else DrawAtlasIcon(1,new Rect(640-size*.285f,cy-size*.285f,size*.57f,size*.57f));
    }
    void RankedStars(float cy){
        if(Event.current.type!=EventType.Repaint)return;
        EnsureArenaStar();
        var tint=GUI.color;
        int n=LitRankStars(arenaPts);
        for(int i=0;i<5;i++){
            int x=640+(i-2)*43;
            if(i<n)ResultGlow(x,cy,64,63,new Color(1,.59f,.14f,.22f));
            GUI.color=i<n?Color.white:new Color(.65f,.76f,.89f,.32f);
            GUI.DrawTexture(new Rect(x-15,cy-15,30,30),arenaStar);
        }
        GUI.color=tint;
    }
    void DrawRankedHall(){
        var matrix=GUI.matrix;var tint=GUI.color;bool enabled=GUI.enabled;
        try{
            EnsureRaceStyles();RankedBackdrop();
            bool search=RankedSearchActive;
            if(CouncilLink("arena.exit",LadderBack,"←  Назад")){BackFromRankedHall();return;}
            CouncilText(new Rect(300,10,680,68),"Рейтинг   ·   1 × 1",26,LadderIvory,true);
            if(CouncilLink("arena.rules",LadderRules,rankedRules?"Закрыть":"Правила",rankedRules)){
                rankedRules=!rankedRules;return;
            }
            if(rankedRules){DrawRankedRules();return;}
            if(search){DrawRankedSearch();return;}
            RankedMedallion(194,199,false);
            bool known=arena?["pts"]?.Type==JTokenType.Integer&&HasNetworkProfile;
            if(known){
                CouncilText(new Rect(220,306,840,63),RankName(arenaPts),44,LadderIvory,true);
                RankedStars(384);
                string next=arenaPts>=3500?"Высший ранг":"До звезды  "+(100-arenaPts%100)+" ПТС";
                CouncilText(new Rect(256,409,768,39),arenaPts.ToString("N0",CultureInfo.GetCultureInfo("ru-RU"))+" ПТС     ·     "+next,22,LadderGold);
                if(Event.current.type==EventType.Repaint){
                    float value=arenaPts>=3500?1:arenaPts%100/100f;
                    Fill(new Rect(444,456,392,3),new Color(.73f,.74f,.79f,.32f));
                    Fill(new Rect(444,456,392*value,3),LadderGold);
                    ResultGlow(444+392*value,457,34,14,new Color(1,.77f,.35f,.48f));
                }
            }else{
                string title=!directoryReady?(directoryLoading?"Подключение…":"Нет связи"):
                    !arenaSupported?"Арена недоступна":!HasNetworkProfile?(profilePending?"Вход…":"Сетевая дуэль"):"Загружаем рейтинг…";
                CouncilText(new Rect(163,323,954,72),title,37,LadderIvory,true);
                string hint=!directoryReady?(directoryLoading?"Ждём ответ сервера":"Подключитесь, чтобы узнать свой ранг"):
                    !arenaSupported?"На этом сервере доступно только лобби":
                    !HasNetworkProfile?"Войдите в профиль или играйте гостем":"Проверяем очки и звёзды";
                CouncilText(new Rect(150,397,980,42),hint,20,LadderSoft);
            }
            if(CouncilLink("arena.fixed",LadderFixed,"Выбор рас",!arenaRandom))arenaRandom=false;
            if(CouncilLink("arena.random",LadderRandom,"Случайные расы",arenaRandom))arenaRandom=true;
            CouncilText(new Rect(165,526,950,44),arenaRandom?"По одному запрету, затем две разные расы по жребию":"По одному запрету, затем выбираете расу по очереди",18,LadderSoft);
            if(RankedCanSearch){
                if(CouncilPrimary("arena.search",LadderMain,"Найти соперника"))StartRankedSearch();
            }else if(!directoryReady&&!directoryLoading){
                if(CouncilPrimary("arena.retry",LadderMain,"Подключиться")){rankedIssue="";ConnectRanked();}
            }else if(directoryReady&&arenaSupported&&!HasNetworkProfile&&!profilePending){
                if(CouncilPrimary("arena.login",LadderMain,"Войти в профиль")){
                    networkEntryAccount=true;showNetworkProfile=true;
                    profileName=HasEndpointToken?networkName:"";rankedIssue="";
                }
            }else if(directoryReady&&!arenaSupported){
                if(CouncilPrimary("arena.rooms",LadderMain,"Открыть комнаты")){CloseArena();OpenNetwork();directRooms=true;}
            }else CouncilText(LadderMain,profilePending?"Проверяем вход…":"Подключение…",21,LadderSoft);
            if(!string.IsNullOrEmpty(rankedIssue))CouncilText(new Rect(90,670,1100,38),rankedIssue,17,LadderRose);
        }finally{GUI.matrix=matrix;GUI.color=tint;GUI.enabled=enabled;}
    }
    void DrawRankedRules(){
        RankedMedallion(178,156,false);
        CouncilText(new Rect(180,281,920,54),"Правила дуэли",33,LadderIvory,true);
        CouncilText(new Rect(138,345,1004,49),"Победа  +25 ПТС     ·     Поражение  −50 ПТС",23,LadderGold,true);
        CouncilText(new Rect(138,400,1004,41),"Счёт не опускается ниже нуля. Ничья не меняет рейтинг.",18,LadderSoft);
        CouncilText(new Rect(120,450,1040,41),"Каждые 100 ПТС открывают ступень. Высший ранг — от 3 500 ПТС.",18,LadderSoft);
        CouncilText(new Rect(95,505,1090,52),arenaRandom?
            "После двух запретов сервер выдаёт разные расы по жребию.":
            "Каждый запрещает одну расу. Затем вы выбираете расу по очереди.",20,LadderIvory);
        if(CouncilLink("arena.rules.close",new Rect(458,583,364,81),RankedSearchActive?"Вернуться к поиску":"Вернуться на арену",true))rankedRules=false;
    }
    void DrawRankedSearch(){
        RankedMedallion(216,225,true);
        CouncilText(new Rect(210,362,860,63),"Поиск игры",39,LadderIvory,true);
        CouncilText(new Rect(270,419,740,77),RankedTime,48,LadderGold,true);
        CouncilText(new Rect(125,504,1030,48),(arenaRandom?"Случайные расы":"Выбор рас")+
            "    ·    "+RankName(arenaPts)+"    ·    "+arenaPts+" ПТС",20,LadderSoft);
        if(!rankedCancelling){
            if(CouncilPrimary("arena.cancel",LadderCancel,"Отменить"))CancelRankedSearch();
        }else CouncilText(LadderCancel,"Отменяем поиск…",21,LadderIvory);
        CouncilText(new Rect(112,668,1056,38),string.IsNullOrEmpty(rankedIssue)?
            "Можно вернуться в меню. Поиск продолжится.":rankedIssue,17,LadderSoft);
    }
    // The local side is always left, irrespective of the shuffled draft slot.
    // The remote side accepts a public, built-in portrait asset only; no lookup
    // by display name and no account/image identifier over this channel.
    sealed class RankedPortrait {
        public Texture2D source,muted,lit;
        public bool fallback;
        public void Clear(){
            if(muted)UnityEngine.Object.Destroy(muted);
            if(lit)UnityEngine.Object.Destroy(lit);
            source=muted=lit=null;fallback=false;
        }
    }
    readonly RankedPortrait[] rankedPortraits={new RankedPortrait(),new RankedPortrait()};
    void ClearRankedPortraits(){foreach(var item in rankedPortraits)item.Clear();}
    Texture2D RankedPublicPortrait(string id,out Vector3 fit){
        fit=new Vector3(.5f,.5f,.824f);
        if(string.IsNullOrEmpty(id))return null;
        int index;
        if(id=="avatar_pandaren"||id=="avatar_nerubian"){
            var row=progression?.Item(id);
            if(row==null)return null;
            index=Array.IndexOf(AllRaceIds,(string)row["asset"]);
        }else{
            int template=Array.IndexOf(AvatarTemplates,id);
            if(template<0)return null;
            index=RaceOfUnity(AvatarTemplateRaces[template]);
        }
        if(index<0||index>=AllRaceIds.Length)return null;
        // Reuse the council's optical centres and complete human eagle.
        if(AllRaceIds[index]=="human"){
            var eagle=CouncilEagle();
            if(eagle){fit=new Vector3(129f/256,121f/256,.778f);return eagle;}
        }
        if(index<CouncilOptics.Length){
            var o=CouncilOptics[index];
            fit=new Vector3(o.x,o.y,.409f/o.z);
        }
        return RaceEmblemAt(index);
    }
    Texture2D RankedPortraitSource(int index,int slot,out Vector3 fit){
        fit=new Vector3(.5f,.5f,.824f);
        if(index==slot&&networkProfile!=null){
            if(!string.IsNullOrEmpty((string)networkProfile["avatar_ref"])){
                var custom=CachedAccountAvatar((string)networkProfile["avatar_ref"]);
                if(custom)fit.z=.954f;
                return custom;
            }
            string item=(string)networkProfile["equipped"]?["avatar"];
            var local=RankedPublicPortrait(!string.IsNullOrEmpty(item)?item:(string)networkProfile["avatar"],out fit);
            if(local)return local;
        }
        if(!(arena?["portraits"] is JArray ids)||ids.Count!=2||index<0||index>=2||ids[index].Type!=JTokenType.String)return null;
        return RankedPublicPortrait((string)ids[index],out fit);
    }
    static bool OfferReady(JObject packet,int slot)=>packet?["ready"] is JArray ready&&
        ready.Any(x=>x.Type==JTokenType.Integer&&(int)x==slot);
    // Uploaded owner portraits and bundled icons can be non-readable in Unity.
    // Sample one small copy per side once per offer and never edit the originals.
    static Color32[] ReadRankedPortrait(Texture2D source,bool fallback,int width){
        if(!source)return null;
        var prior=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(width,width,0,RenderTextureFormat.ARGB32);
        Texture2D copy=null;
        try{
            var uv=fallback?AtlasUv(AtlasIconCuts[3],1983,793):new Rect(0,0,1,1);
            Graphics.Blit(source,rt,uv.size,new Vector2(uv.x,1-uv.yMax));
            RenderTexture.active=rt;
            copy=new Texture2D(width,width,TextureFormat.RGBA32,false);
            copy.ReadPixels(new Rect(0,0,width,width),0,0,false);
            return copy.GetPixels32();
        }finally{
            RenderTexture.active=prior;RenderTexture.ReleaseTemporary(rt);
            if(copy)UnityEngine.Object.Destroy(copy);
        }
    }
    void PrepareRankedPortrait(RankedPortrait pair,Texture2D icon,Vector3 fit){
        bool fallback=!icon;
        if(!icon)icon=campaignIcons;
        if(pair.lit&&pair.muted&&pair.source==icon&&pair.fallback==fallback)return;
        pair.Clear();pair.source=icon;pair.fallback=fallback;
        const int n=224;
        Color32[] art=ReadRankedPortrait(icon,fallback,n);
        var color=new Color32[n*n];var muted=new Color32[n*n];
        for(int i=0;i<color.Length;i++){
            float x=(i%n+.5f)*2/n-1,y=(i/n+.5f)*2/n-1,d=Mathf.Sqrt(x*x+y*y);
            if(d>1)continue;
            float v=1-d;
            Color bg=new Color(.049f+.056f*v,.094f+.12f*v,.132f+.15f*v);
            float tx=x/(2*fit.z)+fit.x,ty=y/(2*fit.z)+1-fit.y;
            if(art!=null&&tx>=0&&tx<1&&ty>=0&&ty<1){
                int u=(int)(tx*n),w=(int)(ty*n);
                Color pixel=art[w*n+u];
                bg=Color.Lerp(bg,pixel,pixel.a);
            }
            float rim=Mathf.Clamp01(1.62f-Mathf.Abs(d-.956f)*n*.5f);
            float echo=Mathf.Clamp01(1.4f-Mathf.Abs(d-.989f)*n*.5f);
            float light=.55f+.45f*Mathf.Cos((x-y)*2.1f);
            Color lit=Color.Lerp(bg,new Color(1,.65f+.25f*light,.31f+.3f*light),rim+.47f*echo);
            lit.a=Mathf.Clamp01((1-d)*n*.5f);
            float grey=.027f+.71f*(.213f*bg.r+.715f*bg.g+.072f*bg.b);
            var low=Color.Lerp(new Color(grey,grey,grey),new Color(.57f,.65f,.7f),rim+.4f*echo);
            low.a=lit.a;color[i]=lit;muted[i]=low;
        }
        pair.lit=RankedTexture("Accepted portrait",n,n,color);
        pair.muted=RankedTexture("Waiting portrait",n,n,muted);
    }
    void DrawOfferPlayer(int side,int slot){
        int index=side==0?slot:1-slot;
        bool ok=OfferReady(arena,index);
        float x=side==0?400:880;
        if(Event.current.type==EventType.Repaint){
            var pair=rankedPortraits[side];
            var icon=RankedPortraitSource(index,slot,out var fit);
            PrepareRankedPortrait(pair,icon,fit);
            var tint=GUI.color;
            try{
                if(ok){
                    float beat=.37f+.05f*Mathf.Sin(3.2f*Time.unscaledTime);
                    ResultGlow(x,378,284,251,new Color(1,.7f,.28f,beat));
                }
                GUI.color=Color.white;
                GUI.DrawTexture(new Rect(x-61,317,122,122),ok?pair.lit:pair.muted);
            }finally{GUI.color=tint;}
        }
        CouncilText(new Rect(x-130,438,260,32),side==0?"Вы":"Соперник",20,LadderIvory,true);
        CouncilText(new Rect(x-130,471,260,32),ok?"Принял":"Ожидание",18,ok?LadderMint:LadderSoft,ok);
    }
    void DrawRankedFound(int slot,int left){
        RankedBackdrop();
        float t=Mathf.Clamp01((Time.unscaledTime-arenaFound)/.38f);
        float y=132+16*(1-Mathf.SmoothStep(0,1,t));
        RankedMedallion(y,148,true);
        CouncilText(new Rect(155,221,970,81),"Матч найден",48,LadderIvory,true);
        DrawOfferPlayer(0,slot);DrawOfferPlayer(1,slot);
        if(Event.current.type==EventType.Repaint){
            ResultGlow(640,376,285,163,new Color(.95f,.6f,.2f,.09f));
            ResultGlow(505,377,86,1.8f,new Color(1,.82f,.47f,.63f));
            ResultGlow(775,377,86,1.8f,new Color(1,.82f,.47f,.63f));
        }
        CouncilText(new Rect(534,329,212,87),left+" с",45,LadderGold,true);
        CouncilText(new Rect(523,410,234,37),"Подтверждение",18,LadderSoft);
        bool ready=OfferReady(arena,slot);
        if(ready||rankedAccepting||rankedCancelling){
            CouncilText(new Rect(238,505,804,94),rankedCancelling?"Отказываемся…":ready?"Ждём соперника":"Подтверждаем…",23,LadderMint,true);
            return;
        }
        if(CouncilPrimary("arena.yes",LadderAccept,"Принять")){
            rankedAccepting=true;rankedAckBy=Time.realtimeSinceStartupAsDouble+18;
            ArenaSound(3);ArenaSend("accept");return;
        }
        if(CouncilLink("arena.no",LadderDecline,"Отказаться"))CancelRankedSearch();
    }
}
}
