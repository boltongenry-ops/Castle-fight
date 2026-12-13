using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // All four entrances (citadel, profile, lobby, notification) share this
    // state. No additional social endpoints, identities or persisted drafts.
    bool FhMobile=>Application.isMobilePlatform||Screen.width<940;
    sealed class FhPerson{
        public JToken player,last;
        public string id;
        public int unread;
        public bool friend,publicRow;
        public JToken request;
        public string teaser;
        public float previewWidth;
        public FhShape preview;
    }
    readonly List<FhPerson> fhPeople=new List<FhPerson>();
    readonly Dictionary<string,long> fhReceipts=new Dictionary<string,long>();
    readonly Dictionary<string,string> fhSending=new Dictionary<string,string>();
    readonly Dictionary<string,long> fhReadQueue=new Dictionary<string,long>();
    bool fhRequests,fhChoose,fhFollowing=true,fhAutoSearch;
    long fhNewest,fhConfirmed;
    int fhNew;
    float fhSearchAt,fhHintUntil;
    string fhHint="",fhQuery="",fhLastSearch="",fhSendingNonce="";
    int fhSavedTab;
    JToken fhActive;
    Rect fhListArea,fhThreadArea;
    Vector2 fhListSaved;
    float fhListMax,fhThreadMax,fhImeBottom;
    bool FhChat=>AccountHub.overlay==AccountOverlay.Messages&&socialPeer!="";
    bool FhOnline=>HasNetworkProfile&&directoryReady&&socialSupported;
    bool FhCanSend=>FhOnline&&socialPeer!=""&&!fhSending.ContainsKey(socialPeer)&&socialQueue.Count<16&&
         !string.IsNullOrWhiteSpace(socialDraft)&&socialDraft.Length<=FhLimit;
    int FhRequestCount=>(socialState["requests"] as JArray)?.Count(t=>(bool?)t["incoming"]==true)??0;
    void FhHint(string message){fhHint=message??"";fhHintUntil=Time.realtimeSinceStartup+3.1f;}
    void FhHintBox(Rect area){
        if(fhHint==""||Time.realtimeSinceStartup>=fhHintUntil)return;
        float width=Mathf.Min(area.width-30,Mathf.Max(290,FhStyle(FhMobile?24:19,FhCream).CalcSize(new GUIContent(fhHint)).x+38));
        var r=new Rect(area.center.x-width*.5f,area.yMax-63,width,52);
        FhBox(r,FhNight,18);FhBox(r,FhLine,18,1.3f);
        FhLabel(FhInset(r,8),fhHint,FhMobile?24:19,FhCream,false,TextAnchor.MiddleCenter);
    }
    void FhReset(){
        if(AccountOverlayOpen)CloseAccountOverlay();
        fhDrafts.Clear();fhReceipts.Clear();fhReadQueue.Clear();fhSending.Clear();fhPeople.Clear();
        fhActive=null;fhSearchState=null;fhRowState=null;fhLayoutSource=null;fhBubbles.Clear();
        fhDraftLayout=null;fhDrawn=null;fhSendingNonce=fhHint=fhQuery=fhLastSearch=socialSearch="";
        fhChoose=fhPicker=fhWantPicker=fhRequests=fhAutoSearch=false;
        fhNew=0;fhNewest=fhConfirmed=0;fhFollowing=true;
    }
    void FhBegin(bool automatic){
        fqQuick=false;fqPressed=fqWaiting=null;fqOtherArrival=false;
        var hub=AccountHub;
        if(!AccountOverlayOpen)fhSavedTab=socialTab==3?3:0;
        if(FhChat)FhLeaveChat();
        FhHidePanels();
        hub.overlay=AccountOverlay.Friends;hub.selected=null;hub.listScroll=Vector2.zero;hub.result="";
        fhRequests=fhAutoSearch=false;fhChoose=automatic&&!FhMobile;fhHint="";
        socialTab=1;socialViewed=socialConfirm=socialPeer=socialSearch=fhQuery=fhLastSearch="";
        socialFound=new JArray();fhSearchState=null;fhRowState=null;socialDue=0;socialTouchMoved=false;
        scrollFinger=-1;fhListArea=fhThreadArea=default;
    }
    void FhLeaveChat(){
        FhSaveDraft();FhHidePanels();
        AccountHub.selected=null;AccountHub.overlay=AccountOverlay.Friends;
        socialTab=1;socialViewed=socialConfirm=socialPeer=socialDraft=initialHistoryPeer=initialHistoryError="";
        socialPlayer=null;socialMessages=new JArray();socialRead=0;socialMore=false;
        fhActive=fhLayoutSource=null;fhBubbles.Clear();fhFollowing=true;fhNew=0;fhNewest=fhConfirmed=0;fhThreadArea=default;
        fhFocus=fhRefocus=false;fhDrawn=null;fhDraftLayout=null;fhChoose=false;socialDue=0;
    }
    void FhClose(){
        fqQuick=fqPressedOutside=false;
        var hub=AccountHub;
        if(AccountOverlayOpen){
            if(FhChat)FhLeaveChat();else FhHidePanels();
            socialTab=fhSavedTab;socialViewed=socialConfirm="";
        }
        hub.overlay=AccountOverlay.Closed;hub.selected=null;hub.result="";
        socialTouchMoved=false;scrollFinger=-1;fhChoose=fhRequests=false;fhHint="";
        fhListArea=fhThreadArea=default;
        CloseAccountKeyboard();
    }
    void FhBack(){
        if(!string.IsNullOrEmpty(socialStickerPeer)){socialStickerPeer="";showStickerPicker=false;return;}
        if(FhOwnKeyboard||TouchScreenKeyboard.visible){FhReleaseInput();return;}
        if(fhPicker||fhWantPicker){fhPicker=fhWantPicker=false;return;}
        if(fqQuick){FhClose();return;}
        if(socialViewed!=""){socialViewed="";socialPlayer=fhActive as JObject;socialConfirm="";socialDue=0;return;}
        if(AccountHub.selected!=null){AccountHub.selected=null;return;}
        if(FhMobile&&FhChat){FhLeaveChat();return;}
        if(fhRequests){FhToggleRequests();return;}
        if(socialSearch!=""){FhQueryChanged("");FhReleaseInput();return;}
        CloseAccountOverlay();
    }
    void FhOpenPeer(JToken player){
        string id=(string)player?["id"]??"";
        if(id==""||id==(string)networkProfile?["id"])return;
        if(!AccountOverlayOpen)FhBegin(false);
        fhChoose=false;AccountHub.selected=null;fhHint="";
        if(fhRequests)FhToggleRequests();
        if(FhChat&&socialPeer==id){
            socialViewed=socialConfirm="";socialPlayer=player as JObject;fhActive=player;return;
        }
        FhSaveDraft();FhHidePanels();fhThreadArea=default;
        AccountHub.overlay=AccountOverlay.Messages;AccountHub.result="";
        socialTab=2;socialViewed=socialConfirm="";socialPeer=id;
        fhActive=player;socialPlayer=player as JObject;
        recentConversations.TryGetValue(id,out var recent);
        socialMessages=recent==null?new JArray():(JArray)recent.Messages.DeepClone();
        socialMore=recent?.HasMore==true;
        fhNewest=(long?)socialMessages.Last?["id"]??0;
        fhReceipts.TryGetValue(id,out socialRead);fhConfirmed=socialRead;
        FhRestoreDraft(id);
        fhLayoutSource=null;messageScroll=Vector2.zero;fhFollowing=true;fhNew=0;socialDue=0;
        initialHistoryPeer=id;initialHistoryError="";
        RequestInitialHistory();
    }
    void FhSend(){
        FhReadKeyboard();
        if(!FhCanSend)return;
        string nonce=Guid.NewGuid().ToString("N");fhSending[socialPeer]=nonce;
        SocialRequest("send",new JObject{["peer"]=socialPeer,["kind"]="text",["text"]=socialDraft.Trim(),["nonce"]=nonce});
        fhPicker=fhWantPicker=false;
        if(!Application.isMobilePlatform)fhRefocus=true;
    }
    void FhSent(JToken sent){
        string peer=(string)sent?["to"]??"",msg=(string)sent?["text"]??"";
        if(fhSending.TryGetValue(peer,out var token)&&token==(string)sent?["nonce"]){
            fhSending.Remove(peer);
            if(fhDrafts.TryGetValue(peer,out var saved)&&saved.text.Trim()==msg)fhDrafts.Remove(peer);
            if(peer==socialPeer&&socialDraft.Trim()==msg){
                socialDraft="";fhCaret=fhAnchor=0;fhDrawn=null;fhOffset=0;
                if(FhOwnKeyboard&&accountKeyboardId==FhDraftId)accountKeyboard.text="";
                else if(fhFocus)fhRefocus=true;
            }
        }
        if(!FhChat||peer!=socialPeer||sent?["id"]==null)return;
        // Acknowledge locally only after the existing service returns the nonce.
        if((long)sent["id"]>fhNewest){
            socialMessages.Add(sent.DeepClone());fhNewest=(long)sent["id"];fhLayoutSource=null;
            fhFollowing=true;fhNew=0;FhCache();
        }
    }
    void FhFailure(string action,string why){
        if(action=="send"){
            foreach(var pair in fhSending.Where(p=>p.Value==fhSendingNonce).ToList())fhSending.Remove(pair.Key);
        }
        if(AccountOverlayOpen&&action!="state"&&action!="avatar")FhHint(why);
    }
    void FhCache(){
        if(!recentConversations.ContainsKey(socialPeer)&&recentConversations.Count>=12)
            recentConversations.Remove(recentConversations.Keys.First());
        recentConversations[socialPeer]=new CachedConversation{
            Messages=new JArray(socialMessages.Skip(Math.Max(0,socialMessages.Count-50))),
            HasMore=socialMore||socialMessages.Count>50
        };
    }
    void FhHistory(JObject packet,JArray batch){
        bool older=(bool?)packet["older"]==true;
        long first=(long?)socialMessages.First?["id"]??0;
        long latest=(long?)batch.Last?["id"]??0;
        bool initial=initialHistoryPeer==socialPeer;
        initialHistoryPeer=initialHistoryError="";
        if(packet["peer"] is JObject remote){socialPlayer=remote;fhActive=remote;}
        // A send ACK can overtake a peer message that has not been polled yet.
        // Confirm only a complete history page, never the isolated outbound id.
        var known=new HashSet<long>(socialMessages.Select(m=>(long)m["id"]));
        if(!older)fhConfirmed=Math.Max(fhConfirmed,latest);
        if(!older&&!initial&&batch.All(m=>known.Contains((long)m["id"])))return;
        if(!older){
            bool invite=false;int count=0;
            foreach(var m in batch){
                if(known.Contains((long)m["id"])||(string)m["from"]!=socialPeer)continue;
                count++;
                if((string)m["kind"]=="invite"){invite=true;QueueSocialNotification(fhActive,m);}
                if(!initial&&fhFollowing&&(string)m["kind"]=="sticker"){
                    LoadStickerCatalog();
                    var item=stickerPacks.SelectMany(p=>p.items).FirstOrDefault(t=>t.id==(string)m["sticker"]);
                    if(item!=null)PreviewSticker(item);
                }
            }
            if(!fhFollowing)fhNew+=count;
            if(count>0&&!initial)PlaySocialNotification(invite?SocialChimeKind.Invite:SocialChimeKind.Message);
        }
        // Keep the first visible message in place, including the 50 -> 51 transition.
        // Cloning a newer 50-message page would otherwise evict the row being read.
        var all=socialMessages.Concat(batch).GroupBy(m=>(long)m["id"]).Select(g=>g.Last()).OrderBy(m=>(long)m["id"]).ToArray();
        socialMessages=new JArray(all.Skip(Math.Max(0,all.Length-500)));
        if(older||first==0||first>=((long?)batch.First?["id"]??long.MaxValue))
            socialMore=(bool?)packet["has_more"]==true&&socialMessages.Count<500;
        fhNewest=(long?)socialMessages.Last?["id"]??0;
        FhCache();
    }
    void FhVisibleReceipt(){
        if(!FhChat||!fhFollowing||fhConfirmed<=socialRead||Event.current.type!=EventType.Repaint||
            AccountHub.selected!=null||socialViewed!=""||showStickerPicker||!GUI.enabled)return;
        fhReceipts[socialPeer]=socialRead=fhConfirmed;
        fhReadQueue[socialPeer]=socialRead;
        FhSuppressRead(socialState["conversations"] as JArray);
        fhRowState=null;
    }
    void FhSuppressRead(JArray conversations){
        if(conversations==null)return;
        foreach(var c in conversations){
            string peer=(string)c["player"]?["id"]??"";
            if(fhReceipts.TryGetValue(peer,out long id)&&id>=((long?)c["last"]?["id"]??0))c["unread"]=0;
        }
    }
    bool FhTick(){
        if(!FhOnline||socialPending||profilePending||Time.realtimeSinceStartup<socialNext)return false;
        if(AccountOverlayOpen&&fhAutoSearch&&Time.realtimeSinceStartup>=fhSearchAt){FhSearchNow();return true;}
        if(fhReadQueue.Count<1)return false;
        var item=fhReadQueue.First();fhReadQueue.Remove(item.Key);
        SocialRequest("history",new JObject{["peer"]=item.Key,["read"]=item.Value});return true;
    }
    void FhToggleRequests(){
        FhReleaseInput();fhChoose=false;fhRequests=!fhRequests;
        if(fhRequests){fhListSaved=AccountHub.listScroll;AccountHub.listScroll=Vector2.zero;}
        else AccountHub.listScroll=fhListSaved;
        fhRowState=null;fhHint="";
    }
    void FhQueryChanged(string value){
        if(fhRequests){fhRequests=false;fhRowState=null;}
        fhChoose=false;socialSearch=value;fhQuery=value.Trim();
        fhLastSearch="";socialFound=new JArray();fhSearchState=null;
        fhAutoSearch=fhQuery.Length>=3;fhSearchAt=Time.realtimeSinceStartup+.42f;
        AccountHub.listScroll=Vector2.zero;
    }
    void FhSearchNow(){
        fhAutoSearch=false;
        if(fhQuery.Length<3){if(fhQuery.Length>0)FhHint("Для поиска по сети нужно от 3 символов");return;}
        if(!FhOnline||socialQueue.Count>=16){FhHint("Нет связи с сервисом игроков");return;}
        SocialRequest("search",new JObject{["query"]=fhQuery});
    }
    JToken fhRowState,fhSearchState;
    void FhPeople(){
        if(fhRowState==socialState&&fhSearchState==socialFound)return;
        fhRowState=socialState;fhSearchState=socialFound;fhPeople.Clear();
        var lookup=new Dictionary<string,FhPerson>();
        var requests=socialState["requests"] as JArray??new JArray();
        var friends=socialState["friends"] as JArray??new JArray();
        var conversations=socialState["conversations"] as JArray??new JArray();
        var online=socialState["playing_now"] as JArray??new JArray();
        FhPerson Add(JToken player,bool force=false){
            var id=(string)player?["id"]??"";
            if(string.IsNullOrEmpty(id)||id==(string)networkProfile?["id"])return null;
            if(lookup.TryGetValue(id,out var match))return match;
            if(!force&&fhQuery!=""&&((string)player?["name"]??"").IndexOf(fhQuery,StringComparison.OrdinalIgnoreCase)<0)return null;
            var person=new FhPerson{player=player,id=id,request=requests.FirstOrDefault(x=>(string)x["player"]?["id"]==id)};
            fhPeople.Add(person);lookup[id]=person;return person;
        }
        if(fhRequests){
            foreach(var item in requests.OrderByDescending(x=>(bool?)x["incoming"]==true))Add(item["player"],true);
            return;
        }
        foreach(var c in conversations){
            var row=Add(c["player"]);if(row==null)continue;
            row.last=c["last"];row.unread=(int?)c["unread"]??0;
        }
        foreach(var f in friends.OrderByDescending(x=>(bool?)x["online"]==true)){
            var row=Add(f);if(row==null)continue;
            row.player=f;row.friend=true;
        }
        foreach(var p in socialFound){var row=Add(p,true);if(row!=null&&!row.friend&&row.last==null)row.publicRow=true;}
        foreach(var p in online){var row=Add(p);if(row!=null&&!row.friend&&row.last==null)row.publicRow=true;}
        if(FhChat&&lookup.TryGetValue(socialPeer,out var active))fhActive=active.player;
    }
    void FhChooseInitial(){
        if(!fhChoose||FhMobile||fhRequests||fhPeople.Count==0)return;
        fhChoose=false;
        // Do not open or acknowledge an unread thread just by visiting Friends.
        var first=fhPeople.FirstOrDefault(p=>p.last!=null&&p.unread==0);
        if(first!=null)FhOpenPeer(first.player);
    }
    void FhWheel(Rect area,ref Vector2 scroll,float max,bool thread){
        var e=Event.current;
        if(GUI.enabled&&e.type==EventType.ScrollWheel&&area.Contains(e.mousePosition)){
            scroll.y=Mathf.Clamp(scroll.y+e.delta.y*25,0,max);
            if(thread)fhFollowing=max-scroll.y<12;
            e.Use();
        }
        scroll.y=Mathf.Clamp(scroll.y,0,max);
        if(max<=0)return;
        float thumb=Mathf.Max(28,area.height*area.height/(area.height+max));
        float y=area.y+(area.height-thumb)*scroll.y/max;
        FhBox(new Rect(area.xMax-5,y,3,thumb),new Color(.97f,.805f,.489f,.68f),1.5f);
    }
    void FhTouch(){
        if(Input.touchCount==0){scrollFinger=-1;return;}
        if(AccountHub.selected!=null||showStickerPicker){scrollFinger=-1;return;}
        for(int i=0;i<Input.touchCount;i++){
            var t=Input.GetTouch(i);
            if(t.phase==TouchPhase.Began&&scrollFinger<0){
                socialTouchMoved=false;var p=GuiPoint(t.position);
                scrollTarget=socialViewed!=""?(p.y>345?5:0):fhListArea.Contains(p)?3:fhThreadArea.Contains(p)?4:0;
                if(scrollTarget>0){scrollFinger=t.fingerId;socialTouchOrigin=t.position;}
            }
            if(t.fingerId!=scrollFinger)continue;
            if(t.phase==TouchPhase.Moved&&(t.position-socialTouchOrigin).sqrMagnitude>196){
                socialTouchMoved=true;float dy=t.deltaPosition.y/guiScale;
                if(scrollTarget==3)AccountHub.listScroll.y=Mathf.Clamp(AccountHub.listScroll.y+dy,0,fhListMax);
                else if(scrollTarget==4){
                    messageScroll.y=Mathf.Clamp(messageScroll.y+dy,0,fhThreadMax);
                    fhFollowing=fhThreadMax-messageScroll.y<12;
                }else matchScroll.y=Mathf.Max(0,matchScroll.y+dy);
            }
            if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled)scrollFinger=-1;
        }
    }
    void FhDraw(){
        EnsureRaceStyles();FhPaintInit();FhReadKeyboard();
        Rect safe=CitadelSafe;
        var full=new Rect(-guiOrigin.x/guiScale,-guiOrigin.y/guiScale,Screen.width/guiScale,Screen.height/guiScale);
        bool mobile=FhMobile;
        FhBox(full,FhNight);
        if(fhDusk&&Event.current.type==EventType.Repaint)
            GUI.DrawTexture(full,fhDusk,ScaleMode.ScaleAndCrop);
        FhBox(full,new Color(.006f,.031f,.034f,mobile&&!FhChat?.43f:.13f));
        if(!HasNetworkProfile){CloseAccountOverlay();return;}
        float pixels=FhKeyboardPixels();
        fhImeBottom=pixels<=0?safe.yMax:Mathf.Min(safe.yMax,(Screen.height-pixels-guiOrigin.y)/guiScale-8);
        if(fhWantPicker&&pixels<=1&&Time.realtimeSinceStartup-fhImeClosed>.08f){
            fhWantPicker=false;fhPicker=true;fhPickerTime=Time.realtimeSinceStartup;
        }
        if(!string.IsNullOrEmpty(socialViewed)){
            FhBox(new Rect(18,18,1244,684),new Color(.017f,.068f,.070f,.94f),16);
            CouncilText(new Rect(53,42,1100,60),"Профиль игрока",34,FhCream,true,false,TextAnchor.MiddleLeft);
            DrawSocialPlayer(false);
            if(socialViewed==""){socialPlayer=fhActive as JObject;socialConfirm="";}
            return;
        }
        FhPeople();FhChooseInitial();
        float left=mobile?safe.width:Mathf.Clamp(safe.width*.334f,425,512);
        var list=new Rect(safe.x,safe.y,left,safe.height);
        var chat=mobile?safe:new Rect(list.xMax,safe.y,safe.width-list.width,safe.height);
        bool input=GUI.enabled;bool card=AccountHub.selected!=null;
        JToken selected=AccountHub.selected;
        GUI.enabled=input&&!card;
        bool thread=FhChat;
        // The text field goes first so virtualised rows cannot steal its IMGUI id.
        if(thread)FhThread(chat,mobile);
        else{
            fhThreadArea=default;
            if(!mobile){
                FhBox(chat,new Color(0,.026f,.035f,.09f));
                var title=new Rect(chat.x+36,chat.y+45,chat.width-72,65);
                CouncilText(title,"Личные сообщения",40,FhCream,true);
                FhDivider(chat.x+62,chat.y+126,chat.width-124);
                string hint=fhPeople.Count>0?"Выберите собеседника слева":"Найдите друга по нику";
                FhLabel(new Rect(chat.x+30,chat.y+140,chat.width-60,48),hint,23,FhCream,false,TextAnchor.MiddleCenter);
            }
        }
        if(!mobile||!thread)FhList(list,mobile,full);
        else fhListArea=default;
        GUI.enabled=input;
        if(card&&selected!=null)FhCard(safe,full,selected,mobile);
        if(!card)FhHintBox(thread?fhThreadArea:fhListArea);
    }
    void FhList(Rect r,bool mobile,Rect screen){
        bool request=fhRequests;
        float head=mobile?111:84;
        if(!mobile){
            FhBox(new Rect(screen.x,screen.y,r.xMax-screen.x,screen.height),new Color(.012f,.046f,.044f,.971f));
            FhBox(new Rect(r.xMax-1.6f,screen.y,1.6f,screen.height),new Color(.906f,.671f,.337f,.8f));
        }else FhBox(new Rect(screen.x,screen.y,screen.width,r.y+head-screen.y),new Color(.009f,.054f,.054f,.73f));
        Rect back=new Rect(r.x+(mobile?12:5),r.y+5,mobile?118:65,head-10);
        Rect title=new Rect(back.xMax+(mobile?11:8),r.y,mobile?325:r.width-228,head);
        Rect requests=new Rect(r.xMax-(mobile?284:151),r.y+3,mobile?263:144,head-6);
        Rect search=mobile?new Rect(title.xMax+16,r.y+15,requests.x-title.xMax-40,head-30):
            new Rect(r.x+18,r.y+head+17,r.width-36,53);
        if(!request)FhSearch(search,mobile);
        FhIcon(FhSquare(back.center,mobile?79:47),28,FhGold);
        if(FhTap("account.overlay.close",back)){FhBack();return;}
        if(request){
            title.xMax=r.xMax-24;CouncilText(title,"Заявки",mobile?56:42,FhCream,true,false,TextAnchor.MiddleLeft);
        }else{
            CouncilText(title,"Друзья",mobile?58:42,FhCream,true,false,TextAnchor.MiddleLeft);
            int k=FhRequestCount;
            float b=mobile?54:31;
            FhLabel(new Rect(requests.x,requests.y,requests.width-(k>0?b+15:8),requests.height),"Заявки",mobile?37:23,
                CouncilHot(requests)?FhGold:FhCream,false,TextAnchor.MiddleRight);
            FhBadge(new Rect(requests.xMax-b-5,requests.center.y-b*.5f,b,b),k);
            if(FhTap("hub.requests",requests)){FhToggleRequests();return;}
        }
        FhDivider(r.x,r.y+head,r.width);
        float start=request||mobile?r.y+head+4:search.yMax+16;
        float bottom=mobile?Mathf.Min(r.yMax,fhImeBottom):r.yMax;
        var area=new Rect(r.x,start,r.width,Mathf.Max(1,bottom-start));
        fhListArea=area;
        float row=mobile?Mathf.Clamp((r.height-head-35)/4,120,150):request?126:Mathf.Clamp((r.height-170)/5,93,115);
        float total=row*fhPeople.Count;bool group=false;
        if(!request&&fhPeople.Any(p=>p.publicRow)&&fhQuery=="")total+=mobile?56:42;
        fhListMax=Mathf.Max(0,total-area.height+8);
        FhWheel(area,ref AccountHub.listScroll,fhListMax,false);
        FhBeginView(area);
        try{
            float y=-AccountHub.listScroll.y;
            foreach(var p in fhPeople){
                if(p.publicRow&&!group&&fhQuery==""){
                    group=true;float h=mobile?56:42;
                    FhLabel(new Rect(22,y,area.width-44,h),"Сейчас играют",mobile?28:20,FhGold,true);
                    y+=h;
                }
                if(y>area.height)break;
                if(y+row>0)FhRow(new Rect(0,y,area.width-3,row),p,mobile);
                y+=row;
            }
            if(fhPeople.Count==0){
                string line=!directoryReady?"Нет связи с сервером":!socialSupported?"Сервис друзей недоступен":
                    request?"Пока нет заявок":fhQuery==""?"Найдите друга по нику":
                    fhAutoSearch||socialPending&&socialRequest=="search"?"Ищем игроков…":
                    fhQuery.Length<3?"Введите минимум 3 символа":"Игроки не найдены";
                FhLabel(new Rect(8,28,area.width-16,62),line,mobile?35:22,FhCream,true,TextAnchor.MiddleCenter);
            }
        }finally{FhEndView();}
    }
    GUIStyle fhSearchStyle;
    void FhSearch(Rect box,bool mobile){
        FhBox(box,new Color(.018f,.068f,.071f,.92f),9);
        FhBox(box,FhGold,9,1.5f);
        float left=mobile?80:54;
        var icon=new Rect(box.x,box.y,left,box.height);
        var clear=new Rect(box.xMax-left,box.y,left,box.height);
        Rect entry=new Rect(icon.xMax+1,box.y+1,box.width-left-(socialSearch!=""?left:15)-1,box.height-2);
        int size=mobile?35:22;
        if(fhSearchStyle==null||fhSearchStyle.fontSize!=size)fhSearchStyle=new GUIStyle(FhStyle(size,FhCream));
        if(Application.isMobilePlatform){
            if(FhTap(FhFindId,entry))FhOpenKeyboard(true);
            FhLabel(entry,socialSearch,size,FhCream);
        }else{
            var e=Event.current;
            if(GUI.GetNameOfFocusedControl()==FhFindId&&e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)){
                e.Use();FhSearchNow();
            }
            GUI.SetNextControlName(FhFindId);
            string value=GUI.TextField(entry,socialSearch,24,fhSearchStyle);
            if(value!=socialSearch)FhQueryChanged(FhClean(value,24));
        }
        if(socialSearch=="")FhLabel(entry,"Поиск по нику",size,FhMuted);
        FhIcon(FhSquare(icon.center,mobile?46:32),27,FhGold);
        if(FhTap("social.search",icon)){
            if(socialSearch==""){if(Application.isMobilePlatform)FhOpenKeyboard(true);else GUI.FocusControl(FhFindId);}
            else{FhSearchNow();FhReleaseInput();}
        }
        if(socialSearch!=""){
            FhIcon(FhSquare(clear.center,mobile?36:24),31,FhGold);
            if(FhTap("hub.search.clear",clear)){FhReleaseInput();FhQueryChanged("");}
        }
    }
    void FhRow(Rect r,FhPerson p,bool mobile){
        bool request=fhRequests;
        bool selected=!request&&socialPeer==p.id&&FhChat;
        if(selected||CouncilHot(r)){
            FhBox(r,selected?Color.white:new Color(1,1,1,.43f),0,0,fhSelection);
            FhBox(new Rect(r.x+1,r.y,selected?6:3,r.height),FhGold);
        }
        FhBox(new Rect(r.x+15,r.yMax-1,r.width-27,1),FhLine);
        float diameter=mobile?Mathf.Min(r.height-13,122):request?58:Mathf.Min(84,r.height-14);
        var portrait=new Rect(r.x+(mobile?34:20),request&&!mobile?r.y+8:r.center.y-diameter*.5f,diameter,diameter);
        FhPortrait(portrait,p.player);
        float x=portrait.xMax+(mobile?30:19),cy=portrait.center.y;
        float nameW=mobile?Mathf.Min(360,r.width*.238f):r.xMax-x-(p.unread>0?66:23);
        int name=mobile?43:request?25:30,status=mobile?30:request?18:22;
        FhLabel(new Rect(x,cy-name*1.22f,nameW,name*1.33f),(string)p.player["name"]??"Игрок",name,FhCream,true);
        FhPresence(new Rect(x,cy+3,nameW,status*1.48f),p.player,status);
        string peerButton="hub.peer."+(p.publicRow?"Сейчас играют":"Друзья")+p.id;
        if(FhTap(peerButton,portrait)){FhReleaseInput();AccountHub.selected=p.player;return;}
        if(request){
            bool incoming=(bool?)p.request?["incoming"]==true;
            float w=mobile?250:Mathf.Min(188,(r.width-46)*.5f);
            float h=mobile?77:44;
            var yes=new Rect(r.xMax-w-(mobile?32:17),mobile?cy-h*.5f:r.yMax-h-6,w,h);
            var no=new Rect(yes.x-w-10,yes.y,w,h);
            if(FhAction("hub.request."+p.id,yes,incoming?"Принять":"Отменить",incoming,FhOnline,mobile?27:18))
                SocialRequest(incoming?"accept":"cancel",new JObject{["peer"]=p.id});
            if(incoming&&FhAction("hub.decline."+p.id,no,"Отклонить",false,FhOnline,mobile?27:18))
                SocialRequest("decline",new JObject{["peer"]=p.id});
            return;
        }
        float badge=mobile?60:37;
        float edge=r.xMax-(mobile?103:18);
        if(p.unread>0){FhBadge(new Rect(edge-badge,cy-badge*.5f,badge,badge),p.unread);edge-=badge+(mobile?32:12);}
        if(mobile){
            FhIcon(FhSquare(new Vector2(r.xMax-55,cy),56),29,FhGold);
            float preview=x+nameW+34;
            if(p.last!=null){
                FhLabel(new Rect(edge-153,cy-33,153,66),FhTime(p.last),31,FhMuted,false,TextAnchor.MiddleRight);
                edge-=185;
            }
            string teaser=fhDrafts.TryGetValue(p.id,out var draft)?"Черновик: "+draft.text:MessageSummary(p.last);
            if(teaser==""&&p.publicRow)teaser="Профиль игрока";
            if(teaser!=""&&edge-preview>44&&Event.current.type==EventType.Repaint){
                var box=new Rect(preview,cy-28,edge-preview,56);
                if(p.preview==null||p.teaser!=teaser||p.previewWidth!=box.width){
                    p.teaser=teaser;p.previewWidth=box.width;
                    var style=FhStyle(35,p.unread>0?Color.white:FhMuted,p.unread>0);
                    var full=FhCompose(teaser,style);
                    if(full.w>box.width){
                        float limit=box.width-style.CalcSize(new GUIContent("…")).x-1;
                        int pos=0;
                        while(pos<teaser.Length){
                            int next=FhNext(teaser,pos);
                            if(full.Caret(next)>limit)break;
                            pos=next;
                        }
                        full=FhCompose(teaser.Substring(0,pos)+"…",style);
                    }
                    p.preview=full;
                }
                var layout=p.preview;
                GUI.BeginGroup(box);
                try{layout.Paint(new Rect(0,(56-layout.line)/2,box.width,layout.line));}
                finally{GUI.EndGroup();}
            }
        }else if(p.publicRow){
            FhIcon(FhSquare(new Vector2(r.xMax-36,cy),29),29,FhGold);
        }
        var open=new Rect(portrait.xMax+1,r.y,r.xMax-portrait.xMax-1,r.height);
        if(FhTap("hub.dialogue."+p.id,open)){
            if(p.publicRow){FhReleaseInput();AccountHub.selected=p.player;}
            else OpenOverlayConversation(p.player);
        }
    }
    void FhCard(Rect safe,Rect full,JToken who,bool mobile){
        string id=(string)who?["id"]??"";
        var friend=(socialState["friends"] as JArray)?.Any(f=>(string)f["id"]==id)==true;
        var req=(socialState["requests"] as JArray)?.FirstOrDefault(t=>(string)t["player"]?["id"]==id);
        bool incoming=(bool?)req?["incoming"]==true;
        bool watch=friend&&(bool?)who?["spectate"]==true;
        float b=mobile?78:60,avatar=mobile?108:87;
        float width=mobile?670:520,height=(watch?5:4)*(b+10)+avatar+64;
        var r=new Rect(safe.center.x-width*.5f,safe.center.y-height*.5f,width,height);
        FhBox(full,new Color(0,.009f,.015f,.64f));
        FhBox(r,FhNight,18);FhBox(r,FhGold,18,1.7f);
        var face=new Rect(r.x+23,r.y+15,avatar,avatar);
        FhPortrait(face,who);
        FhLabel(new Rect(face.xMax+22,face.y,width-avatar-138,avatar*.56f),(string)who["name"]??"Игрок",mobile?39:31,FhCream,true);
        FhPresence(new Rect(face.xMax+22,face.y+avatar*.53f,width-avatar-138,avatar*.44f),who,mobile?25:20);
        var close=new Rect(r.xMax-b-10,r.y+10,b,b);
        FhIcon(FhSquare(close.center,35),31,FhGold);
        if(FhTap("hub.action.back",close)){AccountHub.selected=null;return;}
        var hit=new Rect(r.x+27,face.yMax+20,width-54,b);
        int size=mobile?28:21;
        if(FhAction("hub.action.message",hit,"Написать",true,true,size)){OpenOverlayConversation(who);return;}
        hit.y+=b+10;
        if(FhAction("hub.action.profile",hit,"Профиль",false,FhOnline,size)){
            AccountHub.selected=null;OpenPlayer(id);return;
        }
        hit.y+=b+10;
        if(FhAction("hub.action.invite",hit,networkSlot>=0?"Пригласить в комнату":"Создать комнату и пригласить",false,
            FhOnline&&(bool?)who["online"]==true&&!onlineMatch&&!ArenaBusy,size)){
            AccountHub.selected=null;InvitePlayer(id);return;
        }
        hit.y+=b+10;
        if(watch){
            if(FhAction("hub.action.watch",hit,"Смотреть испытание",false,CanStartSpectating,size)){RequestSpectator(id);return;}
            hit.y+=b+10;
        }
        if(FhAction("hub.action.add",hit,friend?"Уже в друзьях":incoming?"Принять заявку":req!=null?"Отменить заявку":"Добавить в друзья",
                    false,FhOnline&&!friend,size)){
            SocialRequest(incoming?"accept":req!=null?"cancel":"request",new JObject{["peer"]=id});AccountHub.selected=null;
        }
    }
    static DateTime FhDate(JToken m){
        long ms=(long?)m?["at"]??0;
        return ms>0&&ms<253402214400000L?DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime:DateTime.Now;
    }
    static string FhTime(JToken m){
        var at=FhDate(m);return at.ToString(at.Date==DateTime.Today?"HH:mm":"dd.MM");
    }
    sealed class FhBubble{
        public JToken msg;
        public bool own,sticker,invite,inline;
        public float top,w,h,dateY;
        public FhShape body;
        public string date,stamp;
    }
    readonly List<FhBubble> fhBubbles=new List<FhBubble>();
    JToken fhLayoutSource;
    float fhLayoutWidth,fhHeight;
    bool fhHadMore,fhWasMobile;
    DateTime fhDay;
    void FhLayout(Rect area,bool mobile){
        if(fhLayoutSource==socialMessages&&fhLayoutWidth==area.width&&fhHadMore==socialMore&&
            fhBubbles.Count==socialMessages.Count&&fhWasMobile==mobile&&fhDay==DateTime.Today)return;
        long anchor=0;float inset=0;
        if(!fhFollowing&&fhBubbles.Count>0){
            var visible=fhBubbles.FirstOrDefault(b=>b.top+b.h>=messageScroll.y);
            if(visible!=null){anchor=(long?)visible.msg["id"]??0;inset=visible.top-messageScroll.y;}
        }
        fhLayoutWidth=area.width;fhHadMore=socialMore;fhLayoutSource=socialMessages;
        fhBubbles.Clear();fhWasMobile=mobile;fhDay=DateTime.Today;
        float y=socialMore?(mobile?97:76):fqQuick?12:mobile?27:18;
        float maxWidth=Mathf.Min(area.width*(mobile?.80f:.76f),area.width-(mobile?84:132));
        if(fqQuick)maxWidth=area.width*.84f;
        float padding=fqQuick?(mobile?19:13):mobile?27:19,stampWidth=fqQuick?(mobile?86:54):mobile?116:65;
        int size=fqQuick?(mobile?28:20):mobile?38:26;
        var style=FhStyle(size,new Color(.975f,.989f,.988f),true);
        DateTime previous=DateTime.MinValue;
        foreach(var m in socialMessages){
            var date=FhDate(m);
            bool mine=(string)m["from"]==(string)networkProfile?["id"];
            string kind=(string)m["kind"]??"text";
            var row=new FhBubble{msg=m,own=mine,sticker=kind=="sticker",invite=kind=="invite",stamp=date.ToString("HH:mm")};
            if(date.Date!=previous&&(!mobile&&!fqQuick||previous!=DateTime.MinValue||date.Date!=fhDay)){
                row.dateY=y;row.date=date.Date==fhDay?"Сегодня":date.Date==fhDay.AddDays(-1)?"Вчера":date.ToString("dd.MM.yyyy");
                y+=mobile?56:51;
            }
            previous=date.Date;row.top=y;
            if(row.sticker){
                row.w=fqQuick?145:mobile?267:197;row.h=fqQuick?139:mobile?249:190;
            }else if(row.invite){
                row.w=Mathf.Min(maxWidth,mobile?596:410);
                row.h=(mobile?107:76)+(!mine?(mobile?92:62):0);
            }else{
                row.body=FhCompose((string)m["text"]??"",style,maxWidth-2*padding);
                row.inline=(mobile||fqQuick)&&row.body.h==row.body.line&&row.body.w+2*padding+stampWidth+18<maxWidth;
                row.w=Mathf.Clamp(row.body.w+2*padding+(row.inline?stampWidth+12:0),fqQuick?(mobile?168:116):mobile?278:158,maxWidth);
                row.h=fqQuick?row.body.h+(row.inline?(mobile?30:23):mobile?52:36):Mathf.Max(mobile?106:82,row.body.h+(row.inline?46:mobile?69:45));
            }
            y+=row.h+(fqQuick?(mobile?13:10):mobile?23:18);
            fhBubbles.Add(row);
            if(anchor!=0&&anchor==((long?)m["id"]??0))messageScroll.y=row.top-inset;
        }
        fhHeight=y+8;
    }
    void FhThread(Rect r,bool mobile){
        float head=mobile?131:109,barH=mobile?96:67;
        bool typing=fhImeBottom<r.yMax-10;
        if(typing){head=75;barH=74;}
        float bottom=typing?Mathf.Max(r.y+barH+18,fhImeBottom):r.yMax;
        if(bottom-r.y<225)head=0;
        float margin=mobile?27:18;
        var bar=new Rect(r.x+margin,bottom-(typing?9:mobile?22:19)-barH,r.width-margin*2,barH);
        FhComposer(bar,mobile);
        var panel=new Rect();
        var area=new Rect(r.x+4,r.y+head+1,r.width-8,Mathf.Max(1,bar.y-r.y-head-12));
        if(fhPicker&&!typing){
            if(mobile){
                float h=Mathf.Min(259,area.height*.61f);
                panel=new Rect(bar.x,bar.y-h-11,bar.width,h);
                area.yMax=panel.y-8;
            }else{
                float w=Mathf.Clamp(r.width*.326f,273,330);
                panel=new Rect(r.xMax-w-margin,area.y+10,w,area.height-12);
                area.xMax=panel.x-5;
            }
        }
        fhThreadArea=area;
        if(head>0){
            FhBox(new Rect(r.x,r.y,r.width,head),new Color(.012f,.056f,.062f,.67f));
            var back=new Rect(r.x+8,r.y+4,112,head-8);
            float d=typing?60:mobile?111:91;
            var portrait=new Rect(mobile?back.xMax+14:r.x+20,r.y+(head-d)/2,d,d);
            if(mobile){
                FhIcon(FhSquare(back.center,typing?49:78),28,FhGold);
                int elsewhere=(socialState["conversations"] as JArray)?.Sum(c=>
                    (string)c["player"]?["id"]==socialPeer?0:(int?)c["unread"]??0)??0;
                float badge=typing?30:42;
                FhBadge(new Rect(back.xMax-badge+4,back.y+3,badge,badge),elsewhere);
                if(FhTap("hub.chat.back",back)){FhBack();return;}
            }
            var who=fhActive??socialPlayer;
            FhPortrait(portrait,who);
            bool invite=networkSlot>=0;
            bool available=FhOnline&&(bool?)who?["online"]==true&&!onlineMatch&&!ArenaBusy&&
                (!invite||!string.IsNullOrEmpty((string)networkRoom?["code"]));
            float iw=mobile?357:Mathf.Min(335,r.width*.417f),ih=typing?57:mobile?81:55;
            var action=new Rect(r.xMax-iw-margin,r.y+(head-ih)*.5f,iw,ih);
            float x=portrait.xMax+(mobile?26:19),nameW=action.x-x-12;
            if(!available)nameW=r.xMax-x-24;
            var name=new Rect(x,portrait.y+(typing?-1:0),nameW,d*.593f);
            var stat=new Rect(x,portrait.y+d*.556f,nameW,d*.407f);
            CouncilText(name,(string)who?["name"]??"Игрок",typing?29:mobile?52:42,FhCream,true,false,TextAnchor.MiddleLeft);
            FhPresence(stat,who,typing?18:mobile?32:22);
            if(FhTap("dm.profile",new Rect(portrait.x,portrait.y,x+nameW-portrait.x,d))){
                FhHidePanels();AccountHub.selected=who;return;
            }
            if(available){
                FhButtonSkin(action,true);
                float ico=mobile?56:39;
                if(typing)ico=34;
                FhIcon(new Rect(action.x+17,action.center.y-ico*.5f,ico,ico),26,FhInk);
                var caption=new Rect(action.x+ico+22,action.y,iw-ico-32,ih);
                CouncilText(caption,mobile?"Пригласить":invite?"Пригласить в комнату":"Создать и пригласить",typing?23:mobile?34:22,FhInk,true);
                if(FhTap("dm.invite",action)){FhReleaseInput();InvitePlayer(socialPeer);return;}
            }
            FhDivider(r.x,r.y+head,r.width);
        }
        FhStream(area,mobile);
        if(fhPicker&&!typing)FhPalette(panel,mobile);
    }
    void FhStream(Rect area,bool mobile){
        FhLayout(area,mobile);
        fhThreadMax=Mathf.Max(0,fhHeight-area.height);
        if(fhFollowing)messageScroll.y=fhThreadMax;
        FhWheel(area,ref messageScroll,fhThreadMax,true);
        if(fhThreadMax-messageScroll.y<8){fhFollowing=true;fhNew=0;}
        if(!fhFollowing){
            var go=new Rect(area.center.x-(mobile?150:107),area.yMax-(mobile?80:63),mobile?300:214,mobile?70:54);
            if(FhTap("hub.chat.latest",go)){fhFollowing=true;fhNew=0;messageScroll.y=fhThreadMax;}
        }
        FhBeginView(area);
        try{
            float top=-messageScroll.y;
            if(socialMore&&top>-(mobile?94:73)){
                float width=Mathf.Min(area.width-58,mobile?520:349);
                Rect older=new Rect((area.width-width)/2,top+9,width,mobile?75:51);
                if(FhAction("hub.chat.older",older,"Более ранние сообщения",false,!socialPending&&FhOnline,mobile?27:20))
                    SocialRequest("history",new JObject{["peer"]=socialPeer,["before"]=(long?)socialMessages.First?["id"]??0,["older"]=true});
            }
            if(fhBubbles.Count==0){
                FhLabel(new Rect(30,area.height*.18f,area.width-60,73),ConversationEmptyText("Начните разговор"),mobile?38:26,FhCream,true,TextAnchor.MiddleCenter);
                if(initialHistoryError!=""&&FhAction("hub.chat.retry",new Rect(area.width/2-125,area.height*.18f+87,250,59),"Повторить")){
                    initialHistoryPeer=socialPeer;initialHistoryError="";RequestInitialHistory();
                }
            }
            foreach(var b in fhBubbles){
                if(b.top+top+b.h<0)continue;
                if(b.top+top-62>area.height)break;
                if(b.date!=null){
                    float cy=b.dateY+top+19;
                    FhLabel(new Rect(area.width/2-93,cy-18,186,36),b.date,mobile?23:19,FhMuted,true,TextAnchor.MiddleCenter);
                    float len=Mathf.Min(129,area.width*.19f);
                    FhBox(new Rect(area.width/2-len-78,cy,len,1.3f),new Color(.72f,.81f,.78f,.51f));
                    FhBox(new Rect(area.width/2+78,cy,len,1.3f),new Color(.72f,.81f,.78f,.51f));
                }
                if(b.top+top>area.height)continue;
                FhDrawBubble(b,top,area.width,mobile);
            }
        }finally{FhEndView();}
        if(!fhFollowing){
            var go=new Rect(area.center.x-(mobile?150:107),area.yMax-(mobile?80:63),mobile?300:214,mobile?70:54);
            FhBox(go,FhNight,go.height/2);FhBox(go,FhGold,go.height/2,1.6f);
            FhIcon(FhSquare(new Vector2(go.x+go.height*.57f,go.center.y),go.height*.57f),30,FhGold);
            FhLabel(new Rect(go.x+go.height,go.y,go.width-go.height-9,go.height),fhNew>0?"Новые: "+fhNew:"К последним",mobile?27:19,FhCream,true,TextAnchor.MiddleCenter);
        }
        if(area.height>46&&(!fqQuick||Time.realtimeSinceStartup-fqOpened>.2f))FhVisibleReceipt();
    }
    void FhDrawBubble(FhBubble b,float offset,float width,bool mobile){
        float rim=fqQuick?(mobile?21:13):mobile?44:22;
        float x=b.own?width-b.w-rim:mobile||fqQuick?rim:106;
        float y=b.top+offset;
        var rect=new Rect(x,y,b.w,b.h);
        if(!b.own&&!mobile&&!fqQuick)FhPortrait(new Rect(17,y+2,73,73),fhActive??socialPlayer);
        float radius=fqQuick?(mobile?19:13):mobile?26:17;
        FhBox(new Rect(x+1,y+4,b.w,b.h),new Color(0,0,0,.32f),radius);
        FhBox(rect,b.own?new Color(.005f,.241f,.156f,.935f):new Color(.031f,.115f,.123f,.928f),radius);
        FhBox(rect,b.own?new Color(.053f,.718f,.489f,.91f):new Color(.339f,.558f,.576f,.91f),radius,mobile?2.1f:1.35f);
        float inset=fqQuick?(mobile?19:13):mobile?27:19;
        if(b.sticker){
            LoadStickerCatalog();
            var sticker=stickerPacks.SelectMany(pack=>pack.items).FirstOrDefault(t=>t.id==(string)b.msg["sticker"]);
            if(sticker!=null)StickerImage(new Rect(x+18,y+9,b.w-36,b.h-(mobile?52:38)),sticker);
            else FhLabel(rect,"Стикер",24,FhCream,true,TextAnchor.MiddleCenter);
        }else if(b.invite){
            bool declined=!b.own&&InvitationDeclined(b.msg);
            string room=(string)b.msg["text"]??"";
            FhLabel(new Rect(x+inset,y+8,b.w-2*inset,mobile?50:34),declined?"Приглашение отклонено":"Комната "+room,mobile?33:22,FhCream,true);
            if(!b.own&&!declined){
                var join=new Rect(x+inset,y+(mobile?63:44),b.w-2*inset,mobile?75:51);
                if(FhAction("hub.chat.join."+b.msg["id"],join,"Войти в комнату",true,CanAcceptSocialInvitation,mobile?30:20))
                    AcceptSocialInvitation(room);
            }
        }else{
            float top=b.inline?(b.h-b.body.h)*.5f:fqQuick?(mobile?9:6):mobile?14:10;
            b.body.Paint(new Rect(x+inset,y+top,b.w-2*inset,b.body.h));
        }
        float stampH=fqQuick?(mobile?29:22):mobile?38:26;
        FhLabel(new Rect(rect.xMax-inset-112,rect.yMax-stampH-(fqQuick?4:b.inline?10:4),112,stampH),b.stamp,fqQuick?(mobile?20:14):mobile?27:17,
            new Color(.722f,.801f,.786f),false,TextAnchor.MiddleRight);
    }
}
}
