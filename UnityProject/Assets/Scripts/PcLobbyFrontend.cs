using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    string directoryEndpoint=NetworkAccountStore.UnityEndpoint,directoryStatus="Подключитесь, чтобы посмотреть комнаты";
    JArray directoryRooms=new JArray(),roomMessages=new JArray();JObject networkRoom;
    Vector2 directoryScroll,chatScroll;PcNetworkClient network;
    bool networkProductionSync;
    bool networkEntryAccount,networkGuest,networkEndpointOpen;
    bool HasEndpointToken=>!string.IsNullOrEmpty(networkSessionToken)&&NetworkAccountStore.SameService(networkSessionEndpoint,directoryEndpoint.Trim());
    bool WaitingForNetworkAccount=>networkEntryAccount&&!networkGuest&&!HasNetworkProfile;
    bool directoryLoading,directoryReady,directoryCanCreate,showNetworkProfile,profilePending;
    float directoryDeadline;
    int networkSlot=-1,networkRace;string networkName="",networkChat="",connectedEndpoint="";
    string[] networkServerRaces;
    bool NetworkRaceAvailable(int index)=>index>=0&&index<networkRaceNames.Length&&(networkServerRaces??networkRaceNames.Take(15).ToArray()).Contains(networkRaceNames[index]);
    int NetworkRaceCount=>(networkServerRaces??networkRaceNames.Take(15).ToArray()).Length;
    string profileName="",profilePassword="",rememberedAccountName="";JObject networkProfile;
    bool directoryRefreshing;float directoryRefreshDeadline,directoryRefreshedUntil;
    readonly string[] networkRaceNames={"Human Alliance","Orcish Horde","Naga Faction","Nature Force","Chaos Legions","Northern Realms","Mech Coalition","Undead Forces","Corrupted Conglomerate","Elementals' Universe","Night Elfs","Elven Union","Ultimate Builder","Nerubian Swarm","Pandaren Order","Centaur Khanates","Pepe Brotherhood","Black Hand"};
    static readonly string[] networkRaceLabels=FactionDisplay.Races;
    void PollLobby() {
        if(profilePending&&profileDeadline>0&&Time.realtimeSinceStartup>profileDeadline){profilePending=false;directoryStatus="Сервис профилей не ответил. Повторите вход";}TickRecovery();UpdateSocial();if(network==null)return;
        if(directoryRefreshing&&Time.realtimeSinceStartup>=directoryRefreshDeadline){directoryRefreshing=false;directoryStatus="Список игр не обновился вовремя";}
        if(directoryLoading&&Time.realtimeSinceStartup>=directoryDeadline){network.Dispose();network=null;directoryLoading=false;directoryRefreshing=false;directoryReady=false;directoryStatus="Сервер не ответил вовремя";return;}
        var current=network;while(network==current&&current.TryRead(out JObject packet)) {
            switch((string)packet["type"]) {
                case "_status":
                    string status=(string)packet["message"]??"";
                    if(status!="Подключено к серверу"){directoryStatus=status;directoryLoading=false;}break;
                case "_disconnected":ResetRoomBanners();if(RoomBannersActive)directoryStatus="Соединение с сервером потеряно";RankedDisconnect();arenaSupported=false;if(onlineMatch&&!string.IsNullOrEmpty(recoveryToken)){RecoveryDisconnected();}else if(onlineMatch){NetworkReturnToMenu();Notice("Соединение с сервером потеряно");}else{network?.Dispose();network=null;directoryLoading=false;directoryRefreshing=false;directoryReady=false;networkSlot=-1;networkRoom=null;networkProfile=null;profilePending=false;profilePassword="";}break;
                case "production_sync":
                    int count=(int?)packet["count"]??0;
                    if(onlineMatch)Notice(count>=2?"Следующий выпуск соберёт отряд из "+count+" зданий":"Нужно хотя бы два действующих здания выпуска");
                    break;
                case "arena":ReceiveArena(packet);break;
                case "arena_history":ReceiveProfileHistory(packet);break;
                case "arena_score":ArenaScore(packet);break;
                case "directory":
                    arenaSupported=(bool?)packet["arena_supported"]==true;
                    hasProfileHistory=(bool?)packet["arena_history"]==true;
                    networkProductionSync=(int?)packet["production_sync"]==1;
                    spectatorSupported=(bool?)packet["spectator_supported"]==true;
                    expertDuoSupported=HumanMatch.Strings(packet["expert_duo"]);
                    socialSupported=(int?)packet["social_supported"]==1;directoryRooms=packet["rooms"] as JArray??new JArray();directoryReady=true;directoryLoading=false;directoryCanCreate=(bool?)packet["can_create"]??false;
                    networkServerRaces=packet["races"] is JArray roster?roster.Select(row=>(string)row).Where(name=>!string.IsNullOrEmpty(name)).ToArray():null;
                    bool wasRefreshing=directoryRefreshing;
                    directoryRefreshing=false;
                    if(wasRefreshing)directoryRefreshedUntil=Time.realtimeSinceStartup+1.6f;
                    TryAccountAuthentication();
                    directoryStatus=profilePending?"Проверяем сохранённый вход…":(wasRefreshing?"Список обновлён ("+DateTime.Now.ToString("HH:mm:ss")+")":"Подключено")+" · открытых игр: "+directoryRooms.Count;break;
                case "joined":
                    ResetRoomBanners();
                    networkChooser=false;
                    BeginArenaResult((bool?)packet["ranked"]==true);CloseArena();
                    ResetBattleSocial();networkProductionSync=(int?)packet["production_sync"]==1;recoveryToken=(string)packet["resume_token"]??"";
                    networkSlot=(int?)packet["slot"]??-1;directoryStatus="Вы в комнате";
                    if(!string.IsNullOrEmpty((string)packet["challenge"])){
                        expertDuoTrial=(string)packet["challenge"];
                        OpenProgression(false);expertDuoTab=true;showNetworkProfile=false;
                    }
                    break;
                case "lobby":rbBusyUntil=0;networkRoom=packet;roomMessages=(JArray)(packet["messages"]?.DeepClone()??new JArray());break;
                case "chat":if(packet["message"] is JObject message){roomMessages.Add(message.DeepClone());while(roomMessages.Count>40)roomMessages.RemoveAt(0);chatScroll.y=100000;if((int?)message["slot"]!=networkSlot)PlaySocialNotification(SocialChimeKind.Message);if(onlineMatch&&onlineStarted)AddBattleMessage(message);}break;
                case "profile":
                    if((string)packet["request_type"]=="profile_social"){ReceiveSocial(packet);break;}
                    socialSupported=socialSupported||(int?)packet["social_supported"]==1;profilePending=false;profilePassword="";directoryStatus=(string)packet["message"]??((bool?)packet["ok"]==true?"Профиль обновлён":"Ошибка профиля");
                    string request=(string)packet["request_type"];
                    bool succeeded=(bool?)packet["ok"]==true;
                    bool signedIn=request=="profile_auth"&&succeeded;
                    bool signedOut=request=="profile_logout"&&succeeded;
                    if(signedIn||signedOut){bool supported=socialSupported;ResetSocial();socialSupported=supported;}
                    if(signedIn){
                        networkSessionToken=(string)packet["token"]??"";
                        networkSessionEndpoint=connectedEndpoint;
                        rememberedAccountName="";
                    }
                    bool tokenRejected=request=="profile_auth"&&!succeeded&&(string)packet["action"]=="token"&&directoryStatus.StartsWith("Сессия истекла",StringComparison.Ordinal);
                    if(signedOut||tokenRejected)ClearAccountIdentity();
                    if(succeeded){
                        if(!signedOut&&packet["profile"] is JObject updated)ApplyAccountProfile(updated);
                        if(signedIn||signedOut)ProfileAuthChanged();
                        if(networkEntryAccount&&HasNetworkProfile){
                            networkEntryAccount=false;showNetworkProfile=false;
                        }
                        socialDue=0;
                    }
                    ReceiveAccountOperation(request,packet);
                    break;
                case "error":rbBusyUntil=0;directoryStatus=(string)packet["message"]??"Ошибка сервера";RankedServerError(directoryStatus);Debug.LogWarning("CF_NETWORK_SERVER_ERROR "+directoryStatus);if(onlineMatch||RoomBannersActive)Notice(directoryStatus);break;
                case "room_closed":
                    ResetRoomBanners();
                    if(arenaRanked&&onlineMatch&&page==Page.Result){ResetRecovery();break;}
                    directoryStatus=(string)packet["message"]??"Комната закрыта";
                    // A ranked forfeit during a locked cinematic sends arena_score instead
                    // of a terminal snapshot. A service outage alone is NOT a victory.
                    if(onlineMatch&&onlineStarted&&match!=null&&!DuoBattle&&page!=Page.Result&&(!arenaRanked||arenaDelta.HasValue)){
                        if(arenaRanked)ResetRecovery();
                        int winner=arenaRanked&&arenaDelta.Value<=0?1:0;
                        onlineOpponentLeft=winner==0;onlineOpponentLeftReason=directoryStatus;
                        match.Winner=winner;
                        if(series!=null&&!series.RoundFinished)series.FinishRound(winner);
                        page=Page.Result;chosen=-1;controls.buildGrid.SetActive(false);onlineDecision=false;
                    }else if(onlineMatch){string reason=directoryStatus;NetworkReturnToMenu();Notice(reason);}
                    else{networkSlot=-1;networkRoom=null;}
                    break;
                case "resumed":case "connection_hold":case "connection_restored":case "resume_rejected":RecoveryPacket(packet);break;
                case "load":NetworkLoad(packet);break;
                case "snapshot":NetworkSnapshot(packet);break;
                case "spectate_start":case "spectate_error":case "spectate_count":case "spectate_frame":case "spectate_end":
                    ReceiveSpectator(packet);break;
                case "start":if(onlineMatch){onlineStarted=true;CloseVersus();Notice("Сетевой бой начался");}break;
                case "voice_session":ReceiveVoiceSession(packet);break;
                case "emote":if(onlineMatch)ReceiveEmote(packet);break;
                case "emote_rejected":if(onlineMatch)ReceiveStickerRejection(packet);break;
                case "post_match":if(onlineMatch){onlineChoices=packet["choices"] as JArray??new JArray();Notice("Ожидаем решение соперника");}break;
                case "return_lobby":
                    ResetBattleSocial();ResetRecovery(false);socialTab=0;onlineChoices=new JArray();onlineMatch=false;onlineStarted=false;
                    onlineReplica=null;ClearMatch();ReleaseIdleRaceAssets(true);series=null;
                    if(DuoBattle){duoOwnerRaces=null;duoBoss=null;duoTransition=null;EndChallenge();OpenProgression(false);expertDuoTab=true;}else page=Page.Network;
                    directoryStatus="Вернулись в комнату";break;
            }
        }
    }
    void ApplyAccountProfile(JObject profile){
        networkProfile=profile;
        if(!HasNetworkProfile)return;
        RememberOwnAvatar(profile);
        rememberedAccountName=(string)profile["name"]??"";
        if(rememberedAccountName.Length>0)networkName=rememberedAccountName;
        networkGuest=(bool?)profile["guest"]==true;
        if((string)profile["id"]!=AccountHub.owner){AccountHub.owner=(string)profile["id"]??"";AccountHub.activity="";}
        if(!testing){
            if(NetworkAccountStore.GuestMode!=networkGuest)NetworkAccountStore.SelectMode(networkGuest);
            NetworkAccountStore.Save(networkSessionEndpoint,networkSessionToken,rememberedAccountName,networkGuest);
        }
    }

    void ClearAccountIdentity(){
        networkProfile=null;
        ClearOwnAvatarIdentity();
        AccountHub.owner="";AccountHub.activity="";CloseAccountOverlay();
        networkSessionToken=rememberedAccountName="";
        if(!testing)NetworkAccountStore.Clear(networkGuest);
    }

    async void SendNetwork(JObject packet){
        string type=(string)packet["type"]??"";
        if(type.StartsWith("profile_",StringComparison.Ordinal)&&type!="profile_activity"){
            float now=Time.realtimeSinceStartup;
            socialNext=Mathf.Max(socialNext,now+.65f);
            if(profilePending)profileDeadline=now+18;
        }
        var socket=network;
        try{if(socket!=null)await socket.SendAsync(packet);}
        catch(Exception e){
            if(socket!=network)return;
            directoryStatus="Ошибка отправки: "+e.GetBaseException().Message;
            if(type=="arena")RankedTransportFailure();
        }
    }
    void StopDirectory() {
        ResetRoomBanners();
        CloseArena();arenaSupported=false;
        CloseVersus();showNetworkRacePicker=false;networkLoadError="";failedNetworkLoad=null;networkSight.Clear();networkUnitCards.Clear();networkBuildingCards.Clear();RestoreOfflineNetworkSetup();
        ResetRecovery();ResetSocial();var previous=network;network=null;connectedEndpoint="";directoryLoading=false;directoryRefreshing=false;directoryRefreshedUntil=0;directoryReady=false;directoryCanCreate=false;networkSlot=-1;networkRoom=null;networkProfile=null;profilePending=false;showNetworkProfile=false;showStickerPicker=false;profilePassword="";directoryRooms=new JArray();roomMessages=new JArray();
        ResetBattleSocial();DisposeVoice();if(previous!=null)_=previous.LeaveAsync();
        expertDuoSupported=Array.Empty<string>();
        duoOwnerRaces=null;duoCatalogs=null;duoBoss=null;duoTransition=null;
    }
    void BeginDirectory() {
        if(directoryLoading||directoryRefreshing)return;
        if(ArenaBusy&&connectedEndpoint!=directoryEndpoint.Trim()){
            Notice("Сначала отмените поиск в рейтинге.");return;
        }
        if(network!=null&&network.Connected&&connectedEndpoint==directoryEndpoint.Trim()){
            directoryRefreshing=true;directoryRefreshDeadline=Time.realtimeSinceStartup+6f;directoryRefreshedUntil=0;
            directoryStatus="Обновляем список игр…";
            SendNetwork(PcNetworkClient.Handshake("browse","",networkName,networkRaceNames[networkRace]));
            return;
        }
        if(!Uri.TryCreate(directoryEndpoint.Trim(),UriKind.Absolute,out var uri)){directoryStatus="Введите адрес сервера wss:// или локальный ws://";return;}
        networkProfile=null;ResetSocial();AccountHub.guestAttempted=false;network?.Dispose();network=new PcNetworkClient();connectedEndpoint=directoryEndpoint.Trim();directoryLoading=true;directoryRefreshing=false;directoryRefreshedUntil=0;directoryDeadline=Time.realtimeSinceStartup+15;directoryReady=false;directoryStatus="Подключение к серверу…";directoryRooms=new JArray();
        _=network.ConnectAsync(uri);
    }
    bool directRooms;
    void BackFromDirectory(){
        if(directRooms){directRooms=false;ExitNetworkToMenu();}
        else ReturnToChooser();
    }
    void OpenNetwork(bool chooseMode=false){
        directRooms=!chooseMode&&page==Page.Main;
        rankedHall=false;
        networkChooser=chooseMode;OpenSocialTab(0);
        page=Page.Network;
        if(testing){
            string endpoint=BattleLab.Arg("--pc-directory-url");
            if(endpoint=="")return;
            directoryEndpoint=endpoint;
        }
        networkEntryAccount=!chooseMode&&!testing&&!HasNetworkProfile&&!networkGuest;
        showNetworkProfile=networkEntryAccount;
        profileName=HasEndpointToken?networkName:"";
        BeginDirectory();
    }

    void CloseNetworkAccount(){
        CloseAccountKeyboard();
        profilePassword="";
        showNetworkProfile=false;
        if(rankedHall){networkEntryAccount=false;return;}
        if(!WaitingForNetworkAccount)return;
        networkEntryAccount=false;
        StopDirectory();
        page=Page.Main;
    }

    void ContinueNetworkAsGuest(){
        if(ArenaBusy)return;
        CloseAccountKeyboard();
        bool returnToRanked=rankedHall;
        StopDirectory();
        rankedHall=returnToRanked;
        profilePassword="";
        RestoreAccountMode(true);
        if(!testing)NetworkAccountStore.SelectMode(true);
        networkEntryAccount=false;
        showNetworkProfile=false;
        BeginDirectory();
    }
    void EnterRoom(string action,string code) {
        if(ArenaBusy){Notice("Отмените рейтинговый поиск перед входом в комнату.");return;}
        if(MobileContent.Active){StartCoroutine(PrepareMobileRoom(action,code));return;}
        EnterRoomCore(action,code);
    }
    void EnterRoomCore(string action,string code){
        networkName=networkName.Trim();if(networkName.Length==0)networkName="Игрок";if(!testing){PlayerPrefs.SetString("cf-network-name",networkName);PlayerPrefs.Save();}
        SendNetwork(PcNetworkClient.Handshake(action,code,networkName,networkRaceNames[networkRace]));directoryStatus=action=="create"?"Создаём комнату…":"Входим в комнату…";
    }
    void ChangeRace(){showNetworkRacePicker=true;}
    void ChooseNetworkRace(int index){if(!NetworkRaceAvailable(index))return;networkRace=index;showNetworkRacePicker=false;if(networkSlot>=0)SendNetwork(new JObject{["type"]="race",["race"]=networkRaceNames[index]});}
    void Configure(string key,JToken value){if(networkSlot!=0||!(networkRoom?["config"] is JObject old))return;var cfg=(JObject)old.DeepClone();cfg[key]=value;SendNetwork(new JObject { ["type"]="configure",["config"]=cfg });}
    Font lobbyFont;
    void LobbyPanel(Rect r)=>AtlasSurface(r);
    bool LobbyButton(string id,Rect r,string caption,bool prominent=false) {
        bool wasEnabled=GUI.enabled;
        GUI.enabled=wasEnabled&&(!showNetworkRacePicker||id.StartsWith("network.race.",StringComparison.Ordinal));
        bool clicked=AtlasControl(id,r,caption.Replace("▾","").TrimEnd(),prominent,caption.Contains("▾"));
        GUI.enabled=wasEnabled;
        return clicked&&!(Application.isMobilePlatform&&socialTouchMoved);
    }
    void DrawNetwork() {
        EnsureCampaignStyles();
        if(RankedHallVisible){DrawRankedHall();return;}
        if(RoomBannersActive){
            if(!string.IsNullOrEmpty(networkLoadError)){DrawNetworkLoadError();return;}
            DrawBannerFlow();return;
        }
        if(!lobbyFont)lobbyFont=ContentResources.Load<Font>("PcLobby/Manrope");
        var oldLabel=label.font;var oldSmall=small.font;var oldHeading=heading.font;var oldInput=menuInput.font;
        if(lobbyFont){label.font=lobbyFont;small.font=lobbyFont;heading.font=lobbyFont;menuInput.font=lobbyFont;}
        try{DrawNetworkContent();if(showNetworkRacePicker)DrawNetworkRacePicker();if(!string.IsNullOrEmpty(networkLoadError))DrawNetworkLoadError();}finally{label.font=oldLabel;small.font=oldSmall;heading.font=oldHeading;menuInput.font=oldInput;}
    }
    void DrawLobbyPill(Rect r,string text,Color bg,Color border,Color fg,int fontSize=12){
        Fill(r,bg);
        Border(r,border,1);
        GUI.Label(r,text,new GUIStyle(small){
            fontSize=fontSize,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,
            wordWrap=false,padding=new RectOffset(),normal={textColor=fg}
        });
    }
    void DrawNetworkContent() {
        DrawMenuBackground();
        AtlasSurface(new Rect(20,14,1240,692));
        bool joined=networkSlot>=0&&networkRoom!=null;
        if(!joined&&networkChooser&&!showNetworkProfile&&(!arenaOpen||ArenaQueue)&&socialTab==0){DrawNetworkChooser();return;}
        Text(42,21,360,44,joined?"Игровая комната":"Сетевая игра",atlasTitle);
        Color dotColor=directoryReady?new Color(.28f,.85f,.42f):directoryLoading?new Color(.96f,.76f,.26f):new Color(.82f,.32f,.28f);
        string connText=directoryReady?"Сервер онлайн":directoryLoading?"Подключение…":"Нет связи";
        var pillRect=new Rect(joined?388:328,31,134,26);
        Fill(pillRect,new Color(.045f,.072f,.058f,.95f));
        Border(pillRect,new Color(dotColor.r,dotColor.g,dotColor.b,.45f),1);
        Fill(new Rect(pillRect.x+10,pillRect.y+9,8,8),dotColor);
        GUI.Label(new Rect(pillRect.x+24,pillRect.y,pillRect.width-28,pillRect.height),connText,new GUIStyle(small){fontSize=12,alignment=TextAnchor.MiddleLeft,normal={textColor=AtlasIvory}});
        if(showNetworkProfile){DrawNetworkProfile();return;}
        if(HasNetworkProfile)DrawFriendsShortcut(new Rect(632,23,48,42));
        if((joined||socialTab>0)&&LobbyButton("network.profile",new Rect(692,23,182,42),"Профиль")){
            if(HasNetworkProfile)OpenSocialTab(3);
            else{profileName="";showNetworkProfile=true;}
        }
        if(joined&&LobbyButton("network.leave",new Rect(886,23,186,42),"К списку игр")){StopDirectory();BeginDirectory();}
        if(LobbyButton("network.back",new Rect(1084,23,154,42),joined?"В меню":"← Назад")){
            if(joined)ExitNetworkToMenu();else BackFromDirectory();
        }
        Accent(42,73,1196);
        DrawSocialTabs();
        var footer=new Rect(22,670,1236,34);
        Fill(footer,new Color(.045f,.070f,.057f,.98f));
        Fill(new Rect(footer.x,footer.y,footer.width,1),AtlasEdge);
        Fill(new Rect(42,footer.y+13,8,8),dotColor);
        Text(58,footer.y+3,1160,26,directoryStatus,new GUIStyle(small){fontSize=13,normal={textColor=AtlasMuted}});
        if(showStickerPicker){DrawStickerPicker();return;}
        if(socialTab>0){DrawSocialContent();return;}
        DrawBannerFlow();
    }

    void AuthenticateProfile(string action) {
        CloseAccountKeyboard();string name=profileName.Trim();
        if(name.Length<3||name.Length>20||profilePassword.Length<6){directoryStatus="Имя: 3–20 символов, пароль: не менее 6";return;}
        if(profilePending||network==null||!network.Connected)return;
        profilePending=true;directoryStatus=action=="login"?"Выполняем вход…":"Создаём аккаунт…";
        SendNetwork(new JObject { ["type"]="profile_auth",["action"]=action,["name"]=name,["password"]=profilePassword });profilePassword="";
    }
    void DrawNetworkProfile() {
        Fill(new Rect(0,0,1280,720),new Color(0,0,0,.74f));
        AtlasSurface(new Rect(345,116,590,488),true);
        Text(384,146,512,42,HasNetworkProfile?"Профиль игрока":page==Page.Profile?"Вход в аккаунт":"Вход в сетевую игру",heading);
        Accent(384,196,512);
        bool entryCheckingToken=WaitingForNetworkAccount&&HasEndpointToken&&(directoryLoading||profilePending||!directoryReady);
        if(entryCheckingToken){
            Text(384,264,512,64,"Восстанавливаем вход в сетевой аккаунт…",label);
        }else if(!HasNetworkProfile) {
            Text(384,212,512,40,"Аккаунт сохраняет ранг, друзей, историю матчей и жетоны.",new GUIStyle(small){fontSize=14,normal={textColor=AtlasMuted}});
            Text(384,274,136,34,"Логин",label);profileName=AccountText("account.login",new Rect(520,270,376,40),profileName,20,false,"Имя аккаунта");
            Text(384,328,136,34,"Пароль",label);profilePassword=AccountText("account.password",new Rect(520,324,376,40),profilePassword,128,true,"Пароль");
            GUI.enabled=!profilePending&&directoryReady;
            if(Button("profile.login",new Rect(384,388,248,44),"Войти",true))AuthenticateProfile("login");
            if(Button("profile.register",new Rect(648,388,248,44),"Создать аккаунт"))AuthenticateProfile("register");GUI.enabled=true;
        } else {
            Text(384,218,512,30,networkGuest?"Гостевой аккаунт · ключ хранится на устройстве":"Логин: "+((string)networkProfile["login"]??(string)networkProfile["name"]),label);
            Text(384,254,512,28,"Победы: "+((int?)networkProfile["wins"]??0)+" / "+((int?)networkProfile["games"]??0)+"   ·   Жетоны: "+AccountCoins,new GUIStyle(small){fontSize=14,normal={textColor=AtlasGold}});
            Text(384,306,100,40,"Ник",label);
            if(string.IsNullOrEmpty(socialNickname))socialNickname=(string)networkProfile["name"]??"";
            socialNickname=AccountText("account.nickname",new Rect(484,306,412,42),socialNickname,24,false,"Отображаемый ник");
            GUI.enabled=!profilePending&&!socialPending&&Time.realtimeSinceStartup>=socialNext&&networkSlot<0;
            if(Button("profile.logout",new Rect(384,388,248,44),networkGuest?"Войти в аккаунт":"Выйти из аккаунта")){
                if(ArenaBusy){Notice("Сначала отмените поиск в рейтинге.");GUI.enabled=true;return;}
                if(networkGuest){SwitchFromGuest();GUI.enabled=true;return;}
                profilePending=true;SendNetwork(new JObject{["type"]="profile_logout"});
            }
            if(Button("profile.rename",new Rect(648,388,248,44),"Сохранить ник",true)){CloseAccountKeyboard();profilePending=true;SendNetwork(new JObject{["type"]="profile_update",["nickname"]=socialNickname.Trim()});}
            GUI.enabled=true;
        }
        Text(384,452,512,34,directoryStatus,new GUIStyle(small){fontSize=13,normal={textColor=AtlasMuted}});
        if(!HasNetworkProfile&&!directoryReady&&!directoryLoading&&!profilePending&&
            LobbyButton("profile.retry",new Rect(384,492,512,34),"Подключиться снова"))BeginDirectory();
        bool entry=WaitingForNetworkAccount;
        bool offerGuest=!HasNetworkProfile&&!networkGuest;
        if(offerGuest&&Button("profile.guest",new Rect(384,540,326,42),"Играть гостем"))ContinueNetworkAsGuest();
        if(Button("profile.close",new Rect(offerGuest?726:384,540,offerGuest?170:512,42),entry?"В меню":"Закрыть"))CloseNetworkAccount();
    }
    IEnumerator ExerciseNetworkLobby(string folder) {
        yield return Action("network.create");float until=Time.realtimeSinceStartup+12;
        while((networkSlot!=0||networkRoom==null)&&Time.realtimeSinceStartup<until)yield return null;
        Check(networkSlot==0&&networkRoom!=null,"network room created from UI");
        if(networkSlot!=0||networkRoom==null)yield break;
        yield return Action("network.conditions");yield return Action("network.rounds.3");yield return Action("network.conditions.close");until=Time.realtimeSinceStartup+8;
        while((int?)networkRoom?["config"]?["rounds"]!=3&&Time.realtimeSinceStartup<until)yield return null;
        Check((int?)networkRoom?["config"]?["rounds"]==3,"network round setting updates through server");
        yield return Action("network.ready");until=Time.realtimeSinceStartup+8;
        while((bool?)networkRoom?["players"]?[0]?["ready"]!=true&&Time.realtimeSinceStartup<until)yield return null;
        Check((bool?)networkRoom?["players"]?[0]?["ready"]==true,"network ready state updates through server");
        networkChat="Привет из Unity";yield return Action("network.chat");until=Time.realtimeSinceStartup+8;
        while(roomMessages.Count==0&&Time.realtimeSinceStartup<until)yield return null;
        Check(roomMessages.Count>0&&(string)roomMessages[roomMessages.Count-1]["text"]=="Привет из Unity","network room chat updates through server");
        yield return Action("network.stickers");Check(stickerPacks!=null&&stickerPacks.Count>1&&ContentResources.Load<Texture2D>(stickerPacks[0].items[0].resource)!=null,"Godot sticker catalog and classic art loaded");
        yield return Action("sticker.pack");Check(ContentResources.Load<Texture2D>(stickerPacks[stickerPack].items[0].resource)!=null,"Godot race sticker sheet loaded");yield return Shot(folder,"01c-stickers");yield return Action("sticker.close");
        yield return Action("network.leave");until=Time.realtimeSinceStartup+8;
        while(!directoryReady&&Time.realtimeSinceStartup<until)yield return null;
        Check(directoryReady&&networkSlot<0,"leaving room returns to directory");
    }
}
}
