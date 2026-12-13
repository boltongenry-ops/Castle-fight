using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    string networkSessionToken="",networkSessionEndpoint="";float profileDeadline;bool socialTouchMoved;Vector2 socialTouchOrigin;int socialTab;bool socialSupported,socialPending;float socialDue,socialDeadline,socialNext;
    string socialSearch="",socialPeer="",socialDraft="",socialNickname="",socialViewed="",socialConfirm="",socialStickerPeer="";
    readonly Queue<JObject> socialQueue=new Queue<JObject>();
    JObject socialQueued=>socialQueue.Count>0?socialQueue.Peek():null;
    readonly List<JObject> sortedSocialFriends=new List<JObject>();
    string socialRequest="";JObject socialState=new JObject(),socialPlayer;JArray socialFound=new JArray(),socialMessages=new JArray(),socialMatches=new JArray();
    Vector2 socialScroll,messageScroll,matchScroll;bool socialMore;long socialRead;Texture2D rankSheet,castleLogo;
    static readonly int[] RankThresholds={0,3,10,25,50,100};
    static readonly string[] RankNames={"Ополченец","Защитник","Страж","Воевода","Хранитель цитадели","Владыка замков"};
    bool HasNetworkProfile=>networkProfile!=null&&networkProfile.HasValues;
    enum SocialChimeKind { Message, Invite, FriendRequest, FriendOnline }
    sealed class SocialNotification {
        public JToken Sender;
        public long Id;
        public int Count=1;
        public bool FriendRequest,FriendOnline;
        public string Text,Room,Preview;
        public bool Invitation=>!string.IsNullOrEmpty(Room);
        public bool HasDecision=>Invitation||FriendRequest;
        public SocialChimeKind Chime=>FriendOnline?SocialChimeKind.FriendOnline:FriendRequest?SocialChimeKind.FriendRequest:Invitation?SocialChimeKind.Invite:SocialChimeKind.Message;
    }
    sealed class NotificationHistory {
        public string Peer;
        public long Last;
        public int Unread;
    }
    readonly Queue<SocialNotification> socialNotifications=new Queue<SocialNotification>();
    readonly Dictionary<string,long> notificationSeen=new Dictionary<string,long>();
    readonly Dictionary<string,long> notificationScanned=new Dictionary<string,long>();
    readonly Queue<NotificationHistory> notificationHistory=new Queue<NotificationHistory>();
    readonly HashSet<long> declinedInvitations=new HashSet<long>();
    readonly Dictionary<string,long> friendRequestSeen=new Dictionary<string,long>();
    readonly Dictionary<string,bool> friendOnlineKnown=new Dictionary<string,bool>();
    bool friendPresenceSeeded;
    SocialNotification activeNotification;
    NotificationHistory notificationReading;
    float nextNotificationState,notificationAge;
    bool notificationDecision;
    AudioSource notificationSource;
    AudioClip notificationChime;
    readonly AudioClip[] socialChimes=new AudioClip[4];
    GUIStyle notificationName,notificationPreview,notificationKind,notificationKindOnline;
    GUIStyle socialMatchWinStyle,socialMatchLossStyle,socialMatchDateStyle,socialMatchRaceStyle,socialMatchRoundStyle;

    void ResetSocialNotifications(){
        fqPressed=fqWaiting=null;fqOtherArrival=false;
        socialNotifications.Clear();
        notificationSeen.Clear();
        notificationScanned.Clear();
        notificationHistory.Clear();
        declinedInvitations.Clear();
        friendRequestSeen.Clear();
        friendOnlineKnown.Clear();
        friendPresenceSeeded=false;
        notificationReading=null;
        activeNotification=null;
        notificationDecision=false;
        nextNotificationState=0;
    }

    void ObserveFriendPresence(JArray friends){
        if(friends==null||!HasNetworkProfile)return;
        var current=new HashSet<string>();
        foreach(var friend in friends){
            string id=(string)friend?["id"]??"";
            if(id.Length==0)continue;
            current.Add(id);
            bool online=(bool?)friend["online"]==true;
            if(friendPresenceSeeded&&friendOnlineKnown.TryGetValue(id,out bool wasOnline)&&!wasOnline&&online){
                if(socialNotifications.Count>=8)socialNotifications.Dequeue();
                socialNotifications.Enqueue(new SocialNotification{
                    Sender=friend,FriendOnline=true,Text="Зашёл в сеть · нажмите, чтобы написать"
                });
            }
            friendOnlineKnown[id]=online;
        }
        if(friendPresenceSeeded){
            foreach(string stale in friendOnlineKnown.Keys.Where(k=>!current.Contains(k)).ToArray())
                friendOnlineKnown.Remove(stale);
        }
        friendPresenceSeeded=true;
    }

    long NotificationSeen(string peer){
        if(!notificationSeen.TryGetValue(peer,out long id)){
            if(!testing)long.TryParse(PlayerPrefs.GetString(NotificationKey(peer),"0"),out id);
            notificationSeen[peer]=id;
        }
        return id;
    }
    string NotificationKey(string peer)=>"cf-notification-"+(string)networkProfile["id"]+"-"+peer;

    void ObserveSocialNotifications(JArray conversations){
        if(conversations==null||!HasNetworkProfile)return;
        foreach(var row in conversations){
            var sender=row["player"];
            string peer=(string)sender?["id"]??"";
            var last=row["last"];
            long id=(long?)last?["id"]??0;
            int unread=(int?)row["unread"]??0;
            if(peer.Length==0||unread==0||id<=NotificationSeen(peer))continue;
            if(unread==1&&(string)last["from"]==peer){
                QueueSocialNotification(sender,last);
            }else if((!notificationScanned.TryGetValue(peer,out long scanned)||scanned<id)&&
                     !notificationHistory.Any(request=>request.Peer==peer)){
                notificationHistory.Enqueue(new NotificationHistory{Peer=peer,Last=id,Unread=unread});
            }
        }
    }

    void ObserveFriendRequests(JArray requests){
        if(requests==null||!HasNetworkProfile)return;
        var pending=new HashSet<string>();
        foreach(var request in requests){
            if((bool?)request["incoming"]!=true)continue;
            var sender=request["player"];
            string peer=(string)sender?["id"]??"";
            if(peer.Length==0)continue;
            pending.Add(peer);
            long stamp=Math.Max(1,(long?)request["at"]??0);
            string key=NotificationKey(peer)+"-friend-request";
            if(!friendRequestSeen.TryGetValue(peer,out long seen)&&!testing)
                long.TryParse(PlayerPrefs.GetString(key,"0"),out seen);
            if(stamp<=seen)continue;
            friendRequestSeen[peer]=stamp;
            if(!testing)PlayerPrefs.SetString(key,stamp.ToString());
            if(socialNotifications.Count>=8)socialNotifications.Dequeue();
            socialNotifications.Enqueue(new SocialNotification{
                Sender=sender,FriendRequest=true,Text="Хочет добавить вас в друзья"
            });
        }
        if(activeNotification?.FriendRequest==true&&!pending.Contains((string)activeNotification.Sender["id"]))
            activeNotification=null;
        int count=socialNotifications.Count;
        for(int i=0;i<count;i++){
            var queued=socialNotifications.Dequeue();
            if(!queued.FriendRequest||pending.Contains((string)queued.Sender["id"]))
                socialNotifications.Enqueue(queued);
        }
    }

    bool RequestNotificationHistory(){
        if(notificationHistory.Count==0)return false;
        notificationReading=notificationHistory.Dequeue();
        SocialRequest("history",new JObject{["peer"]=notificationReading.Peer});
        return true;
    }

    void FinishNotificationHistory(NotificationHistory request,JObject packet){
        var sender=packet["peer"];
        if((bool?)packet["ok"]!=true||(string)sender?["id"]!=request.Peer||!(packet["messages"] is JArray messages))return;
        notificationScanned[request.Peer]=request.Last;
        string recipient=(string)networkProfile?["id"];
        var incoming=messages.Reverse().Where(message=>(long?)message["id"]<=request.Last&&
            (string)message["from"]==request.Peer&&(string)message["to"]==recipient).Take(request.Unread).Reverse();
        foreach(var message in incoming)QueueSocialNotification(sender,message);
    }

    void QueueSocialNotification(JToken sender,JToken message){
        if(!HasNetworkProfile)return;
        string peer=(string)sender?["id"]??"";
        long id=(long?)message?["id"]??0;
        if(peer.Length==0||(string)message?["from"]!=peer||(string)message?["to"]!=(string)networkProfile["id"]||
          id<=NotificationSeen(peer))return;
        notificationSeen[peer]=id;
        if(!testing)PlayerPrefs.SetString(NotificationKey(peer),id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        bool invite=(string)message["kind"]=="invite";
        bool reading=socialTab==2&&socialPeer==peer&&(AccountHub.overlay==AccountOverlay.Messages||page==Page.Network);
        long age=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-((long?)message["at"]??0);
        if(age>(invite?900000L:86400000L)||(!invite&&reading))return;
        if(!invite){
            FqIncoming(sender,id,MessageSummary(message));return;
        }
        string room=(string)message["text"];
        if(invite&&string.IsNullOrWhiteSpace(room))return;
        if(socialNotifications.Count>=8)socialNotifications.Dequeue();
        socialNotifications.Enqueue(new SocialNotification{Sender=sender,Id=id,Room=room,
            Text=invite?"Комната "+room:FhPlain(MessageSummary(message))});
    }

    bool SocialNotificationVisible=>activeNotification!=null&&FqAllowToast&&HasNetworkProfile&&!showNetworkProfile&&
        !Avatars.open&&!showUpdatePanel&&!showVoicePanel&&!showNetworkRacePicker&&!showStickerPicker&&
        !versusActive&&!winterIntro&&!hordeIntro&&!protocolIntro&&!protocolMarchIntro&&!choirIntro&&!abyssIntro&&
        !yurneroScene&&!moonScene&&!sealIntro&&!ashenIntro&&!winterFinale&&storeReveal==null&&
        quackScene==QuackScene.None&&!mythicGuestPrompt;
    Rect SocialNotificationRect=>FqDirect(activeNotification)?FqToastRect:new Rect(
        AccountOverlayOpen?Mathf.Max(16f,AccountOverlayRect.x-370f):895f,
        (page==Page.Match||page==Page.Teams||page==Page.Pause)?(scoreExpanded?153:69):page==Page.Spectator?87:58,
        358,notificationDecision?162:111);
    bool SocialNotificationAt(Vector2 position)=>SocialNotificationVisible&&SocialNotificationRect.Contains(position);
    bool CanAcceptSocialInvitation=>!onlineMatch&&networkSlot<0&&directoryReady&&!spectatorPreparing;
    string DeclinedInvitationKey(long id)=>"cf-invite-declined-"+(string)networkProfile?["id"]+"-"+id;

    bool InvitationDeclined(JToken message){
        long id=(long?)message["id"]??0;
        return declinedInvitations.Contains(id)||!testing&&PlayerPrefs.GetInt(DeclinedInvitationKey(id),0)==1;
    }

    void UpdateSocialNotifications(){
        FqGuard();
        if(!HasNetworkProfile||!FqAllowToast)return;
        if(fqWaiting!=null&&Time.realtimeSinceStartup>fqWaitingUntil)fqWaiting=null;
        if(fqWaiting!=null&&(activeNotification==null||activeNotification.FriendOnline)){
            activeNotification=fqWaiting;fqWaiting=null;
            notificationAge=-1;notificationDecision=false;
        }
        if(activeNotification==null&&socialNotifications.Count>0){
            activeNotification=socialNotifications.Dequeue();
            notificationAge=-1;
            notificationDecision=false;
        }
        if(!SocialNotificationVisible)return;
        if(notificationAge<0){notificationAge=0;PlaySocialNotification(activeNotification.Chime);}
        notificationAge+=Time.unscaledDeltaTime;
        if(notificationAge>(notificationDecision?22:activeNotification.HasDecision?12:activeNotification.FriendOnline?5.2f:6.5f)&&
            (fqPressed!=activeNotification||notificationAge>9f))activeNotification=null;
    }

    static AudioClip BuildSocialChime(string clipName,float[] notes,float noteStep,float decay,float duration){
        const int rate=22050;
        var samples=new float[Mathf.Max(1,Mathf.RoundToInt(rate*duration))];
        for(int i=0;i<samples.Length;i++){
            float t=i/(float)rate,sum=0;
            for(int n=0;n<notes.Length;n++){
                float nt=t-n*noteStep;
                if(nt<0)continue;
                float env=Mathf.Clamp01(nt*200f)*Mathf.Exp(-nt*decay);
                float f=notes[n];
                sum+=env*(.76f*Mathf.Sin(2*Mathf.PI*f*nt)+.24f*Mathf.Sin(4*Mathf.PI*f*nt));
            }
            float tail=Mathf.Clamp01((duration-t)*24f);
            samples[i]=Mathf.Clamp(sum*.34f*tail,-1f,1f);
        }
        var clip=AudioClip.Create(clipName,samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void PlaySocialNotification(SocialChimeKind kind=SocialChimeKind.Message){
        if(options.volume<=0)return;
        int idx=(int)kind;
        if(!socialChimes[idx]){
            socialChimes[idx]=kind switch{
                SocialChimeKind.Invite=>BuildSocialChime("Приглашение в игру",new[]{523.25f,659.25f,783.99f,1046.50f},.078f,11f,.52f),
                SocialChimeKind.FriendRequest=>BuildSocialChime("Заявка в друзья",new[]{440.00f,554.37f,659.25f},.085f,13f,.42f),
                SocialChimeKind.FriendOnline=>BuildSocialChime("Друг в сети",new[]{659.25f,987.77f},.065f,16f,.32f),
                _=>BuildSocialChime("Личное сообщение",new[]{587.33f,783.99f},.072f,18f,.28f)
            };
        }
        if(!notificationSource){
            notificationSource=gameObject.AddComponent<AudioSource>();
            notificationSource.playOnAwake=false;
            notificationSource.ignoreListenerPause=true;
        }
        notificationChime=socialChimes[idx];
        float gain=kind==SocialChimeKind.Invite?.68f:kind==SocialChimeKind.FriendOnline?.52f:.60f;
        notificationSource.PlayOneShot(socialChimes[idx],gain);
    }

    void DrawSocialNotification(){
        if(!SocialNotificationVisible)return;
        if(FqDirect(activeNotification)){FqToast();return;}
        EnsureCampaignStyles();
        if(notificationName==null){
            notificationName=new GUIStyle(atlasProfileName){fontSize=19};
            notificationPreview=new GUIStyle(label){alignment=TextAnchor.UpperLeft,padding=new RectOffset(),
                fontSize=16,wordWrap=true,richText=false,clipping=TextClipping.Clip,normal={textColor=AtlasIvory}};
            notificationKind=new GUIStyle(atlasProfileName){fontSize=13,normal={textColor=AtlasGold}};
            notificationKindOnline=new GUIStyle(notificationKind){normal={textColor=new Color(.42f,.92f,.56f)}};
        }
        var item=activeNotification;
        var box=SocialNotificationRect;
        AtlasSurface(box,true);
        Color accent=item.FriendOnline?new Color(.34f,.88f,.48f):AtlasGold;
        Fill(new Rect(box.x+2,box.y+2,3,box.height-4),accent);
        var avatarBox=new Rect(box.x+14,box.y+14,51,51);
        Fill(avatarBox,AtlasWell);
        var avatar=AccountAvatar(item.Sender);
        if(avatar)GUI.DrawTexture(avatarBox,avatar,ScaleMode.ScaleAndCrop);
        Border(avatarBox,accent,1);
        if(item.FriendOnline)Fill(new Rect(avatarBox.xMax-10,avatarBox.yMax-10,8,8),new Color(.28f,.92f,.45f));
        float left=box.x+77,width=box.width-98;
        var kindStyle=item.FriendOnline?notificationKindOnline:notificationKind;
        Text(left,box.y+9,width-32,19,item.FriendOnline?"Друг в сети":item.FriendRequest?"Заявка в друзья":item.Invitation?"Приглашение в матч":"Личное сообщение",kindStyle);
        string name=(string)item.Sender["name"]??"Игрок";
        Text(left,box.y+27,width-30,25,FitAtlasLabel(name,width-30,notificationName),notificationName);
        var preview=new Rect(left,box.y+54,width,45);
        if(item.Preview==null)item.Preview=FitNotificationPreview(item.Text,preview);
        string text=page==Page.Match&&!item.HasDecision&&!item.FriendOnline?"Новое личное сообщение":item.Preview;
        if(notificationDecision&&!item.FriendRequest&&!CanAcceptSocialInvitation)
            text=directoryReady?"Выйдите из текущей комнаты.":"Нет связи с сервером.";
        GUI.Label(preview,text,notificationPreview);
        float maxLife=notificationDecision?22:item.HasDecision?12:item.FriendOnline?5.2f:6.5f;
        Fill(new Rect(box.x+13,box.yMax-5,(box.width-26)*Mathf.Clamp01(1-notificationAge/maxLife),2),accent);
        var close=new Rect(box.xMax-49,box.y+9,40,30);
        if(AtlasControl("social.toast.close",close,"×")){activeNotification=null;return;}
        if(notificationDecision){
            float top=box.yMax-50;
            if(AtlasControl("social.toast.decline",new Rect(box.x+14,top,151,38),"Отклонить")){
                if(item.FriendRequest)RespondToFriendToast(item,false);
                else{
                    declinedInvitations.Add(item.Id);
                    if(!testing)PlayerPrefs.SetInt(DeclinedInvitationKey(item.Id),1);
                }
                activeNotification=null;
                return;
            }
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&(item.FriendRequest?directoryReady:CanAcceptSocialInvitation);
            bool accepted=AtlasControl("social.toast.accept",new Rect(box.x+174,top,170,38),
                !item.FriendRequest&&match!=null?"Принять и выйти":"Принять",true);
            GUI.enabled=enabled;
            if(accepted){
                if(item.FriendRequest)RespondToFriendToast(item,true);
                else AcceptSocialInvitation(item.Room);
            }
            return;
        }
        var body=new Rect(box.x,box.y,box.width,box.height);
        if(Button("social.toast.open",body,"",false,GUIStyle.none)){
            if(item.HasDecision){
                notificationDecision=true;
                notificationAge=0;
            }else{
                activeNotification=null;
                OpenOverlayConversation(item.Sender);
            }
        }
    }

    void RespondToFriendToast(SocialNotification item,bool accept){
        activeNotification=null;
        SocialRequest(accept?"accept":"decline",new JObject{["peer"]=(string)item.Sender["id"]});
    }

    string FitNotificationPreview(string text,Rect area){
        int length=Mathf.Min(text.Length,140);
        while(length>0){
            int count=length;
            if(count<text.Length&&char.IsHighSurrogate(text[count-1]))count--;
            string preview=count==text.Length?text:text.Substring(0,count).TrimEnd()+"…";
            if(notificationPreview.CalcHeight(new GUIContent(preview),area.width)<=area.height)return preview;
            length--;
        }
        return "…";
    }

    void AcceptSocialInvitation(string room){
        if(!CanAcceptSocialInvitation)return;
        activeNotification=null;
        CloseAccountOverlay();
        if(SpectatorOpen)LeaveSpectator();else if(match!=null)MainMenu();
        page=Page.Network;
        showNetworkProfile=networkEntryAccount=false;
        socialTab=0;
        EnterRoom("join",room);
    }
    static int RankIndex(int wins){int i=0;while(i<5&&wins>=RankThresholds[i+1])i++;return i;}
    Texture2D FrontendTexture(ref Texture2D texture,string name){if(!texture){string file=MobileContent.Media("Frontend/"+name);if(File.Exists(file)){texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.LoadImage(File.ReadAllBytes(file));texture.filterMode=FilterMode.Bilinear;}}return texture;}
    System.Collections.IEnumerator LoadMobileFrontendArt(){
        if(!Application.isMobilePlatform)yield break;
        foreach(string name in new[]{"castle-fight-logo.png","rank-emblems.png","victory-emblem.png"}){
            if(MobileContent.Active)yield return MobileContent.Current.EnsureMedia("Frontend/"+name);
            string artUrl=MobileContent.MediaRoot+"/Frontend/"+name;if(MobileContent.Active)artUrl=new Uri(artUrl).AbsoluteUri;
            using(var request=UnityEngine.Networking.UnityWebRequest.Get(artUrl)){
                yield return request.SendWebRequest();if(request.result!=UnityEngine.Networking.UnityWebRequest.Result.Success)continue;
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.LoadImage(request.downloadHandler.data);texture.filterMode=FilterMode.Bilinear;
                if(name=="rank-emblems.png"){if(rankSheet)Destroy(rankSheet);rankSheet=texture;}else if(name=="victory-emblem.png"){if(resultEmblem)Destroy(resultEmblem);resultEmblem=texture;}else{if(castleLogo)Destroy(castleLogo);castleLogo=texture;}
            }
        }
    }
    void DrawCastleLogo(Rect r){var texture=FrontendTexture(ref castleLogo,"castle-fight-logo.png");if(texture)GUI.DrawTexture(r,texture,ScaleMode.ScaleToFit);else Text(r.x,r.y+50,r.width,r.height,"CASTLE\nFIGHT",title);}
    void RankImage(Rect r,int wins){var texture=FrontendTexture(ref rankSheet,"rank-emblems.png");if(!texture)return;int i=RankIndex(wins);float split=462f/1024f;GUI.DrawTextureWithTexCoords(r,texture,new Rect((i%3)/3f,i<3?1-split:0,1/3f,i<3?split:1-split),true);}
    static string PeerStatus(JToken player){if((bool?)player?["online"]==true)return (string)player["activity"]=="playing"?"В бою":(string)player["activity"]=="room"?"В комнате":"Онлайн";long stamp=(long?)player?["last_seen"]??0;if(stamp<=0)return "Офлайн";var date=DateTimeOffset.FromUnixTimeMilliseconds(stamp).LocalDateTime;return "Офлайн · был(а) "+(date.Date==DateTime.Today?"сегодня "+date.ToString("HH:mm"):date.ToString("dd.MM HH:mm"));}
    sealed class CachedConversation {
        public JArray Messages;
        public bool HasMore;
    }
    readonly Dictionary<string,CachedConversation> recentConversations=new Dictionary<string,CachedConversation>();
    string initialHistoryPeer="", historyRequestPeer="", initialHistoryError="";

    string ConversationEmptyText(string fallback)=>initialHistoryPeer==socialPeer&&socialPeer!=""?"Загружаем сообщения…":
        initialHistoryError!=""?initialHistoryError:fallback;

    bool RequestInitialHistory(){
        if(initialHistoryPeer==""||initialHistoryPeer!=socialPeer||socialTab!=2||!directoryReady||
            !HasNetworkProfile||!socialSupported||profilePending||socialPending||socialQueued!=null||
            Time.realtimeSinceStartup<socialNext)return false;
        SocialRequest("history",new JObject{["peer"]=initialHistoryPeer,["read"]=socialRead});
        return true;
    }

    void ResetSocial(){FhReset();recentConversations.Clear();initialHistoryPeer=historyRequestPeer=initialHistoryError="";socialQueue.Clear();sortedSocialFriends.Clear();socialPending=false;socialSupported=false;socialTab=0;socialPeer=socialViewed=socialDraft=socialStickerPeer=socialConfirm="";socialState=new JObject();socialFound=new JArray();socialMessages=new JArray();socialMatches=new JArray();socialPlayer=null;socialRead=0;ResetSocialNotifications();ResetAccountAvatarRequests();}
    float SocialPollInterval=>AccountOverlayOpen||page==Page.Network?3:5;
    void SocialRequest(string action,JObject fields=null){
        if(!HasNetworkProfile){showNetworkProfile=true;directoryStatus="Войдите в аккаунт, чтобы пользоваться друзьями и сообщениями";return;}
        if(!socialSupported){directoryStatus="Социальные функции недоступны на этом сервере";return;}
        var packet=fields??new JObject();packet["type"]="profile_social";packet["action"]=action;if(socialPending||profilePending||Time.realtimeSinceStartup<socialNext){if(socialQueue.Count<16)socialQueue.Enqueue(packet);return;}socialRequest=action;
        if(action=="search")fhLastSearch=(string)packet["query"]??"";
        if(action=="send")fhSendingNonce=(string)packet["nonce"]??"";
        historyRequestPeer=action=="history"?(string)packet["peer"]??"":"";
        socialPending=true;socialDeadline=Time.realtimeSinceStartup+15;socialNext=Time.realtimeSinceStartup+.65f;SendNetwork(packet);
    }
    void UpdateSocial(){
        if(socialPending&&Time.realtimeSinceStartup>socialDeadline){
            socialPending=false;notificationReading=null;
            if(historyRequestPeer!=""&&historyRequestPeer==initialHistoryPeer){
                initialHistoryPeer="";initialHistoryError="Не удалось загрузить сообщения.";
            }
            directoryStatus="Сервис профилей не ответил. Повторите запрос";
            FhFailure(socialRequest,directoryStatus);
        }
        if(socialQueue.Count>0&&!socialPending&&!profilePending&&Time.realtimeSinceStartup>=socialNext){var next=socialQueue.Dequeue();SocialRequest((string)next["action"],next);return;}
        if(RequestInitialHistory()||FhTick())return;
        if(!directoryReady||!HasNetworkProfile||!socialSupported||socialPending||profilePending||Time.realtimeSinceStartup<socialDue||Time.realtimeSinceStartup<socialNext)return;
        if(RequestAccountAvatar()||showNetworkProfile||showStickerPicker)return;
        float now=Time.realtimeSinceStartup;
        socialDue=now+SocialPollInterval;
        if(RequestNotificationHistory())return;
        if(now>=nextNotificationState){
            nextNotificationState=now+8;
            SocialRequest("state");
            return;
        }
        if(!string.IsNullOrEmpty(socialViewed)){SocialRequest("player",new JObject{["peer"]=socialViewed});return;}
        if(socialTab==2&&string.IsNullOrEmpty(socialViewed)&&!string.IsNullOrEmpty(socialPeer))SocialRequest("history",new JObject{["peer"]=socialPeer,["read"]=socialRead});else SocialRequest("state");
    }
    void ReceiveSocial(JObject packet){
        socialPending=false;socialDue=Time.realtimeSinceStartup+SocialPollInterval;string action=(string)packet["action"]??socialRequest;
        if(notificationReading!=null&&action=="history"){
            var request=notificationReading;
            notificationReading=null;
            FinishNotificationHistory(request,packet);
            socialDue=0;
            return;
        }
        if(action=="matches"&&page==Page.Profile&&hallOwner==AccountMedalOwner){
            hallMatches=packet["matches"] as JArray;hallMatchesDeadline=0;
        }
        if(action=="avatar"){
            ReceiveAccountAvatar(packet);
            socialDue=Mathf.Max(Time.realtimeSinceStartup,socialNext);
            return;
        }
        if((bool?)packet["ok"]!=true){
            AccountHub.result=directoryStatus=(string)packet["message"]??"Не удалось выполнить запрос";
            if(action=="history"&&historyRequestPeer!=""&&historyRequestPeer==initialHistoryPeer&&
                directoryStatus!="Подождите перед следующим запросом."){
                initialHistoryPeer="";initialHistoryError="Не удалось загрузить сообщения.";
            }
            FhFailure(action,directoryStatus);
            if(action=="send"&&!AccountOverlayOpen)Notice(directoryStatus);
            return;
        }
        if(packet["friends"] is JArray){
            socialState=(JObject)packet.DeepClone();
            sortedSocialFriends.Clear();
            if(socialState["friends"] is JArray stateFriends)
                sortedSocialFriends.AddRange(stateFriends.OfType<JObject>()
                    .OrderByDescending(f=>(bool?)f["online"]==true)
                    .ThenBy(f=>(string)f["name"]));
            ObserveFriendPresence(packet["friends"] as JArray);
            ObserveFriendRequests(packet["requests"] as JArray);
            FhSuppressRead(socialState["conversations"] as JArray);
            ObserveSocialNotifications(socialState["conversations"] as JArray);
        }
        if(packet["found"] is JArray found&&(!AccountOverlayOpen||fhLastSearch==fhQuery)){socialFound=found;directoryStatus="Найдено игроков: "+found.Count;}
        if(packet["player"] is JObject player&&(string)player["id"]==socialViewed){socialPlayer=player;socialViewed=(string)player["id"]??"";socialMatches=packet["matches"] as JArray??new JArray();}
        else if(packet["matches"] is JArray matches&&socialTab==3&&string.IsNullOrEmpty(socialViewed))socialMatches=matches;
        if(packet["messages"] is JArray messages&&socialTab==2&&string.IsNullOrEmpty(socialViewed)&&(string)packet["peer"]?["id"]==socialPeer){
            FhHistory(packet,messages);
        }
        if(action=="send"){
            FhSent(packet["sent"]);
            socialDue=0;AccountHub.result=directoryStatus=(string)packet["sent"]?["kind"]=="invite"?"Приглашение отправлено":"Сообщение отправлено";
            if((string)packet["sent"]?["kind"]=="invite"){
                if(AccountOverlayOpen)FhHint(directoryStatus);else Notice(directoryStatus);
            }
        }
        if(new[]{"request","accept","decline","cancel","remove"}.Contains(action)){socialConfirm="";socialDue=0;AccountHub.result=directoryStatus=action=="request"?"Заявка отправлена":action=="accept"?"Игрок добавлен в друзья":"Список обновлён";}
    }
    void OpenSocialTab(int tab){
        if((tab==1||tab==2)&&HasNetworkProfile&&socialSupported){FhBegin(tab==1);return;}
        socialTab=tab;showNetworkProfile=false;showStickerPicker=false;socialViewed="";socialConfirm="";socialScroll=Vector2.zero;socialDue=0;showPeerMedals=false;if(tab==3&&HasNetworkProfile){socialMatches=new JArray();socialNickname=(string)networkProfile["name"]??"";SocialRequest("matches");}}
    void OpenPlayer(string id){if(string.IsNullOrEmpty(id))return;if(id==(string)networkProfile?["id"]){OpenSocialTab(3);return;}socialViewed=id;socialPlayer=null;showPeerMedals=false;socialMatches=new JArray();matchScroll=Vector2.zero;SocialRequest("player",new JObject{["peer"]=id});}
    void OpenConversation(string id)=>FhOpenPeer((socialState["friends"] as JArray)?.FirstOrDefault(f=>(string)f["id"]==id)??new JObject{["id"]=id});
    void SendDirect(string kind,string value){if(kind=="sticker"&&!CanSendSticker(value)){Notice(LockedStickerMessage(value));return;}var request=new JObject{["peer"]=socialPeer,["kind"]=kind,["nonce"]=Guid.NewGuid().ToString("N")};request[kind=="sticker"?"sticker":"text"]=value;SocialRequest("send",request);}
    int SocialUnread=>((socialState["conversations"] as JArray)??new JArray()).Sum(c=>(int?)c["unread"]??0);
    void DrawSocialTabs(){
        string[] captions={"Битвы","Друзья"+(((socialState["requests"] as JArray)?.Count(r=>(bool?)r["incoming"]==true)??0)>0?" ●":""),"Сообщения"+(SocialUnread>0?" · "+SocialUnread:"")};
        Fill(new Rect(42,81,1196,40),new Color(.045f,.072f,.058f,.92f));
        Border(new Rect(42,81,1196,40),AtlasEdge,1);
        for(int i=0;i<captions.Length;i++){
            var tabRect=new Rect(46+i*397,85,390,32);
            if(LobbyButton("social.tab."+i,tabRect,captions[i],socialTab==i))OpenSocialTab(i);
            if(socialTab==i)Fill(new Rect(tabRect.x+16,tabRect.yMax+2,tabRect.width-32,2),AtlasGold);
        }
    }
    void DrawSocialContent(){
        if(!HasNetworkProfile){LobbyPanel(new Rect(42,136,1196,518));Text(78,194,1000,43,"Друзья, личные сообщения и ранг",heading);Text(78,257,1000,60,"Войдите в сетевой аккаунт. Он общий с Godot-версией — прогресс и друзья хранятся на VPS metal.",label);if(LobbyButton("social.login",new Rect(78,351,440,52),"Войти / создать аккаунт",true)){profileName=networkName;showNetworkProfile=true;}return;}
        if(!socialSupported){Text(64,200,1100,100,"На этом сервере социальные функции ещё недоступны.",label);return;}
        if(!string.IsNullOrEmpty(socialViewed)){DrawSocialPlayer(false);return;}
        if(socialTab==1||socialTab==2){if(!AccountOverlayOpen)FhBegin(socialTab==1);}
        else DrawSocialPlayer(true);
    }
    static string MessageSummary(JToken message)=>message==null?"":(string)message["kind"]=="sticker"?"Стикер":(string)message["kind"]=="invite"?"Приглашение в комнату":((string)message["text"]??"").Replace("\n"," ");
    void DrawSocialPlayer(bool own){
        JObject player=own?networkProfile:socialPlayer;if(player==null){Text(70,230,1050,70,socialPending?"Загружаем профиль…":"Профиль не найден. Повторите запрос.",label);if(LobbyButton("player.retry",new Rect(42,145,300,48),"← Назад"))socialViewed="";return;}
        LobbyPanel(new Rect(42,145,1196,214));int wins=(int?)player["wins"]??0,rank=RankIndex(wins);
        var image=AccountAvatar(player);
        if(image){GUI.DrawTexture(new Rect(66,170,130,130),image,ScaleMode.ScaleToFit);RankImage(new Rect(147,258,59,70),wins);}
        else RankImage(new Rect(55,157,158,170),wins);
        Text(230,162,650,40,(string)player["name"]??"Игрок",heading);Text(232,211,650,31,RankNames[rank]+" · "+wins+" побед / "+((int?)player["games"]??0)+" игр",label);
        Text(232,250,650,29,own?"Ваш сетевой ранг общий с Godot-версией":AccountPeerStatus(player),small);Text(232,283,650,27,rank<5?"Следующий ранг: "+RankNames[rank+1]+" · ещё "+Mathf.Max(0,RankThresholds[rank+1]-wins)+" побед":"Достигнут высший ранг",small);
        if(!own){
            if(LobbyButton("player.back",new Rect(954,159,264,46),"← Назад")){socialViewed="";socialDue=0;return;}
            bool friend=((socialState["friends"] as JArray)??new JArray()).Any(f=>(string)f["id"]==socialViewed);
            if(LobbyButton("player.message",new Rect(954,217,264,48),"Написать",true)){OpenOverlayConversation(player);return;}
            if(!friend&&LobbyButton("player.add",new Rect(954,277,264,48),"Добавить в друзья"))SocialRequest("request",new JObject{["peer"]=socialViewed});
            if(friend&&LobbyButton("player.remove",new Rect(954,277,264,48),socialConfirm==socialViewed?"Подтвердить удаление":"Удалить из друзей")){
                if(socialConfirm==socialViewed)SocialRequest("remove",new JObject{["peer"]=socialViewed});else socialConfirm=socialViewed;
            }
        }
        else{if(LobbyButton("player.account",new Rect(954,161,264,48),"Управление аккаунтом"))showNetworkProfile=true;}
        string playerId=(string)player["id"]??"";
        if(LobbyButton("player.medals",new Rect(620,305,310,42),showPeerMedals?"История матчей":"Достижения",showPeerMedals)){
            showPeerMedals=!showPeerMedals;
            if(showPeerMedals){peerMedalPage=0;StartCoroutine(FetchPeerMedals(playerId));}
        }
        if(showPeerMedals){
            if(peerMedalsLoading)Text(46,391,1130,55,"Загружаем достижения…",label);
            else if(peerMedalsError){
                Text(46,391,780,55,"Сервер достижений временно недоступен.",label);
                if(LobbyButton("player.medals.retry",new Rect(950,391,280,42),"Повторить"))StartCoroutine(FetchPeerMedals(playerId));
            }else if(medalPeer==playerId)DrawMedalGrid(ProfileChallenges.Where(row=>peerMedals.Contains((string)row["id"])).ToArray(),370,67,ref peerMedalPage,false);
            return;
        }
        float historyTop=own?444:385;
        if(own){Text(45,374,200,32,"Ник в игре",label);socialNickname=AccountText("player.nickname.input",new Rect(242,369,670,48),socialNickname,24,false,"Ник в игре");GUI.enabled=!profilePending&&!socialPending&&Time.realtimeSinceStartup>=socialNext;if(LobbyButton("player.rename",new Rect(927,369,311,48),"Сохранить ник")){CloseAccountKeyboard();profilePending=true;socialNext=Time.realtimeSinceStartup+.65f;SendNetwork(new JObject{["type"]="profile_update",["nickname"]=socialNickname.Trim()});}GUI.enabled=true;}
        Text(46,historyTop,1150,30,"ИСТОРИЯ СЕТЕВЫХ МАТЧЕЙ · последние 100 раундов",small);matchScroll=GUI.BeginScrollView(new Rect(42,historyTop+38,1196,660-historyTop-38),matchScroll,new Rect(0,0,1160,Mathf.Max(180,socialMatches.Count*122)));
        if(socialMatchWinStyle==null){
            socialMatchWinStyle=new GUIStyle(label){fontSize=17,fontStyle=FontStyle.Bold,wordWrap=false,normal={textColor=new Color(.46f,.83f,.60f)}};
            socialMatchLossStyle=new GUIStyle(socialMatchWinStyle){normal={textColor=new Color(.91f,.48f,.42f)}};
            socialMatchDateStyle=new GUIStyle(small){fontSize=13};
            socialMatchRaceStyle=new GUIStyle(small){fontSize=15,wordWrap=true};
            socialMatchRoundStyle=new GUIStyle(small){fontSize=15};
        }
        socialMatchWinStyle.font=socialMatchLossStyle.font=label.font;
        socialMatchDateStyle.font=socialMatchRaceStyle.font=socialMatchRoundStyle.font=small.font;
        int i=0;foreach(JObject row in socialMatches){
            float y=i++*122;bool won=(bool?)row["won"]==true;var resultColor=won?new Color(.46f,.83f,.60f):new Color(.91f,.48f,.42f);
            Fill(new Rect(0,y,1155,112),new Color(.035f,.065f,.078f,.97f));Fill(new Rect(0,y+7,3,98),resultColor);
            Text(18,y+12,170,34,won?"ПОБЕДА":"ПОРАЖЕНИЕ",won?socialMatchWinStyle:socialMatchLossStyle);
            Text(18,y+53,170,49,DateTimeOffset.FromUnixTimeMilliseconds((long?)row["at"]??0).LocalDateTime.ToString("dd.MM.yyyy\nHH:mm"),socialMatchDateStyle);
            string opponent="Соперник: "+((string)row["opponent"]??"Гость");
            if(!string.IsNullOrEmpty((string)row["opponent_id"])){if(LobbyButton("match.player."+row["id"],new Rect(204,y+12,710,42),opponent))OpenPlayer((string)row["opponent_id"]);}
            else Text(210,y+14,700,36,opponent,label);
            Text(210,y+65,704,38,RaceNetworkLabel((string)row["race"])+"  /  "+RaceNetworkLabel((string)row["opponent_race"]),socialMatchRaceStyle);
            Text(944,y+16,190,30,"Раунд "+((int?)row["round"]??1),socialMatchRoundStyle);float seconds=(float?)row["duration"]??0;if(seconds>0)Text(944,y+63,190,32,TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss"),small);
        }
        if(i==0)Text(12,20,1090,95,"Новых матчей пока нет. Подробная история записывается с обновления социальных функций. Прежние победы сохранены в ранге.",label);GUI.EndScrollView();
    }
    string RaceNetworkLabel(string race){int i=Array.IndexOf(networkRaceNames,race);return i<0?(string.IsNullOrEmpty(race)?"Раса не записана":race):networkRaceLabels[i];}
}
}
