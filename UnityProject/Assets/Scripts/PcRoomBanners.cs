using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // All layout coordinates are relative to the same safe-area transform as War Council.
    // The painting is allowed to bleed; no title, action or hit box is anchored to the bleed.
    bool RoomBannersActive=>page==Page.Network&&!RankedHallVisible&&!showNetworkProfile&&socialTab==0
        &&(!networkChooser||networkSlot>=0&&networkRoom!=null);
    bool RbJoined=>networkSlot>=0&&networkRoom!=null;
    bool rbConditions;
    float rbBusyUntil;
    bool RbBusy=>rbBusyUntil>Time.realtimeSinceStartup;
    string rbPress="",rbEndpointDraft="";
    Vector2 rbOrigin;
    readonly struct RbLayout {
        internal readonly Rect frame,list,chat,prompt,create,profile,conditions;
        internal readonly float x,end,top,bottom,split,chatX,mid,bar,gap;
        internal RbLayout(Rect safe) {
            float w=Mathf.Min(1620,safe.width),h=Mathf.Min(850,safe.height);
            frame=new Rect(safe.center.x-w*.5f,safe.center.y-h*.5f,w,h);
            x=frame.x+36;end=frame.xMax-36;top=frame.y+8;bottom=frame.yMax-26;
            mid=frame.center.x;bar=bottom-137;
            gap=Mathf.Clamp(w*.041f,48,70);
            split=x+(end-x)*.589f;
            chatX=split+gap;
            list=new Rect(x+10,top+166,split-x-12,bottom-top-188);
            float actionX=split+gap*.59f,buttonW=end-actionX;
            create=new Rect(actionX,bottom-95,buttonW,91);
            profile=new Rect(actionX,bottom-189,buttonW,76);
            chat=new Rect(chatX+5,top+164,end-chatX-10,bar-top-254);
            prompt=new Rect(chatX,bar+50,end-chatX,85);
            conditions=new Rect(x+4,bar+7,split-x-9,127);
        }
        internal Rect Seat(int i){
            float w=(split-x-12)*.5f;
            return new Rect(x+i*(w+12),top+76,w,bar-top-84);
        }
    }
    RbLayout RoomCanvas=>new RbLayout(CitadelSafe);
    static readonly Color RbGreen=new Color(.465f,.962f,.681f);
    static readonly Color RbHoney=new Color(1,.785f,.396f);
    static readonly Color RbFaint=new Color(.736f,.808f,.805f);
    static readonly Color RbDeep=new Color(.018f,.081f,.094f,.97f);
    static readonly Color RbDim=new Color(.026f,.073f,.084f,.79f);
    static readonly Color RbLine=new Color(1,.79f,.414f,.41f);
    void ResetRoomBanners(){
        showNetworkRacePicker=networkEndpointOpen=rbConditions=false;
        rbPress=networkChat="";rbBusyUntil=0;rbChatFocus=0;
        directoryScroll=Vector2.zero;chatScroll=new Vector2(0,100000);
        if(accountKeyboardId=="network.chat.input"||accountKeyboardId=="network.endpoint.input"
            ||accountKeyboardId=="guest.name")CloseAccountKeyboard();
    }
    bool CloseRoomSheet(){
        if(showNetworkRacePicker){showNetworkRacePicker=false;return true;}
        if(rbConditions){rbConditions=false;return true;}
        if(networkEndpointOpen){networkEndpointOpen=false;CloseAccountKeyboard();return true;}
        if(accountKeyboard!=null){CloseAccountKeyboard();return true;}
        return false;
    }
    bool RoomDragArea(Vector2 p){
        if(!RoomBannersActive||rbConditions||networkEndpointOpen||showNetworkRacePicker)return false;
        var l=RoomCanvas;return (RbJoined?l.chat:l.list).Contains(p);
    }
    bool RbTap(string id,Rect rect,bool live=true){
        if(rect.width<1||rect.height<1)return false;
        var e=Event.current;
        bool active=live&&GUI.enabled&&!AccountOverlayOpen&&!Avatars.open;
        if(e.type==EventType.MouseDown&&rect.Contains(e.mousePosition)){
            rbPress=active?id:"";rbOrigin=e.mousePosition;
        }
        bool simulated=pendingTestAction==id;
        bool old=GUI.enabled;GUI.enabled=active;
        bool hit=Button(id,rect,"",false,GUIStyle.none);
        GUI.enabled=old;
        if(!active||!hit||e.type==EventType.Ignore||(!simulated&&
           (rbPress!=id||(Application.isMobilePlatform&&((e.mousePosition-rbOrigin).sqrMagnitude>18*18||
            socialTouchMoved&&RoomDragArea(rbOrigin))))))return false;
        rbPress="";PlayUiSound(UiSfx.Click);return true;
    }
    bool RbLink(string id,Rect rect,string value,int size=20,bool active=false,bool live=true){
        var color=live?(active||CouncilHot(rect)?RbHoney:CitadelIvory):RbFaint;
        CouncilText(rect,value,size,color,true);
        if(live&&CouncilHot(rect))FhDivider(rect.x+6,rect.yMax-6,rect.width-12,false);
        return RbTap(id,rect,live);
    }
    static string RbClean(string s)=>(s??"").Replace('\r',' ').Replace('\n',' ').Trim();
    void RbName(Rect rect,string text,int size,Color color,TextAnchor anchor=TextAnchor.MiddleCenter){
        if(Event.current.type!=EventType.Repaint)return;
        var style=CouncilStyle(size,color,true,false,anchor);
        GUI.Label(rect,FitAtlasLabel(RbClean(text),rect.width-3,style),style);
    }
    void RbWheel(Rect r,ref Vector2 scroll,float limit){
        var e=Event.current;
        if(e.type==EventType.ScrollWheel&&r.Contains(e.mousePosition)&&GUI.enabled&&!AccountOverlayOpen){
            scroll.y+=e.delta.y*21;e.Use();
        }
        scroll.y=Mathf.Clamp(scroll.y,0,Mathf.Max(0,limit));
        if(limit<=0)return;
        float h=Mathf.Max(45,r.height*r.height/(r.height+limit));
        FhBox(new Rect(r.xMax-3,r.y,3,r.height),new Color(.83f,.8f,.59f,.14f),1);
        FhBox(new Rect(r.xMax-4,r.y+(r.height-h)*scroll.y/limit,4,h),RbLine,2);
    }
    void DrawRoomNotice(){
        var l=RoomCanvas;
        var box=new Rect(l.mid-330,l.top+75,660,55);
        FhBox(box,RbDeep,11);FhBox(box,RbLine,11,1.3f);
        CouncilText(FhInset(box,6),notice,18,CitadelIvory,true,true);
    }
    bool RbHeader(RbLayout l,bool joined){
        var back=new Rect(l.x-5,l.top,joined?194:144,64);
        FhIcon(new Rect(back.x+5,back.y+17,30,30),28,RbHoney);
        CouncilText(new Rect(back.x+40,back.y,back.width-42,back.height),joined?"К комнатам":"Назад",22,
            CouncilHot(back)?CitadelIvory:RbHoney,true,false,TextAnchor.MiddleLeft);
        if(RbTap(joined?"network.leave":"network.back",back)){
            if(joined){StopDirectory();BeginDirectory();}else BackFromDirectory();return true;
        }
        var friends=new Rect(l.x+202,l.top+1,136,62);
        if(campaignIcons&&Event.current.type==EventType.Repaint)DrawAtlasIcon(2,new Rect(friends.x+2,l.top+15,31,34));
        int pending=HasNetworkProfile?SocialUnread+((socialState?["requests"] as JArray)?.Count(a=>(bool?)a["incoming"]==true)??0):0;
        CouncilText(new Rect(friends.x+37,friends.y,98,61),"Друзья"+(pending>0?" · "+Mathf.Min(99,pending):""),18,
            CouncilHot(friends)||pending>0?RbHoney:CitadelIvory,true);
        if(RbTap("social.tab.1",friends)){CloseAccountKeyboard();OpenSocialTab(1);return true;}
        var direct=new Rect(friends.xMax+2,l.top+1,60,62);
        if(!chatToolbarIcon)chatToolbarIcon=ToolbarGlyph(false);
        if(Event.current.type==EventType.Repaint)GUI.DrawTexture(FhSquare(direct.center,34),chatToolbarIcon,ScaleMode.ScaleToFit);
        if(RbTap("social.tab.2",direct)){CloseAccountKeyboard();OpenSocialTab(2);return true;}
        CouncilText(new Rect(l.mid-172,l.top-6,344,68),joined?"Лобби":"Комнаты",43,CitadelIvory,true);
        FhDivider(l.mid-241,l.top+62,482);
        if(joined){
            string code=RbClean((string)networkRoom["code"]);
            var roomCode=new Rect(l.end-350,l.top,217,62);
            if(code.Length>0){
                CouncilText(roomCode,"Код: "+code,23,RbHoney,true);
                if(RbTap("network.copycode",roomCode)){GUIUtility.systemCopyBuffer=code;Notice("Код комнаты скопирован");}
            }
            if(RbLink("network.back",new Rect(l.end-120,l.top,120,62),"В меню")){ExitNetworkToMenu();return true;}
        }else{
            Color c=directoryReady?RbGreen:directoryLoading?RbHoney:new Color(1,.529f,.402f);
            var conn=new Rect(l.end-231,l.top+1,231,61);
            FhBox(new Rect(conn.x+6,conn.center.y-7,14,14),c,7);
            CouncilText(new Rect(conn.x+29,conn.y,conn.width-69,conn.height),
                directoryReady?"Сервер онлайн":directoryLoading?"Подключение…":"Нет связи",19,CitadelIvory,true);
            CitadelGlyph("settings",new Rect(conn.xMax-31,conn.center.y-14,28,28),4);
            if(RbTap("network.endpoint",conn)){
                if(ArenaBusy)Notice("Сначала отмените поиск в рейтинге.");
                else {CloseAccountKeyboard();rbEndpointDraft=directoryEndpoint;networkEndpointOpen=true;}
                return true;
            }
        }
        return false;
    }
    void DrawBannerFlow(){
        FhPaintInit();
        var l=RoomCanvas;
        bool joined=RbJoined;
        bool prior=GUI.enabled;
        try{
            if(AccountOverlayOpen||Avatars.open)GUI.enabled=false;
            RbBackdrop(l,joined);
            if(showNetworkRacePicker){RbRaceSheet(l);return;}
            if(rbConditions&&joined){RbConditionSheet(l);return;}
            if(networkEndpointOpen&&!joined){RbEndpoint(l);return;}
            if(RbHeader(l,joined))return;
            if(joined)RbLobby(l);else RbDirectory(l);
        }finally{GUI.enabled=prior;}
    }
    void RbDirectory(RbLayout l){
        var view=l.list;
        bool refreshing=directoryLoading||directoryRefreshing;
        bool online=directoryReady&&!directoryLoading;
        bool live=online&&!ArenaBusy&&!RbBusy;
        bool dock=ShowRankedDock;
        float y=l.top+92;
        CouncilText(new Rect(view.x+8,y,295,58),"Список комнат",31,CitadelIvory,true,false,TextAnchor.MiddleLeft);
        string labelRefresh=directoryLoading?"Подключение…":directoryRefreshing?"Обновление…":
            !online?"Подключить":Time.realtimeSinceStartup<directoryRefreshedUntil?"Обновлено":"Обновить";
        var refresh=new Rect(view.xMax-170,y-1,170,59);
        if(dock){refresh.x=l.end-170;refresh.y=l.top+180;}
        if(RbLink("network.refresh",refresh,labelRefresh,20,true,!refreshing&&!RbBusy)){
            BeginDirectory();return;
        }
        FhDivider(view.x-3,view.y-11,view.width,false);
        int n=online?directoryRooms.Count:0;
        if(n==0){
            string title=directoryLoading?"Ищем комнаты…":online?"Пока нет открытых комнат":"Нет связи с сервером";
            string hint=directoryLoading?"Загружаем список с сервера.":online?
                (directoryCanCreate?"Создайте лобби и пригласите друга.":"Создание комнат пока недоступно."):
                "Проверьте соединение и нажмите «Подключить».";
            CouncilText(new Rect(view.x+12,view.center.y-74,view.width-24,63),title,28,CitadelIvory,true);
            CouncilText(new Rect(view.x+20,view.center.y-13,view.width-40,67),hint,20,RbFaint,false,true);
            if(!directoryLoading&&!online)CouncilText(new Rect(view.x+22,view.center.y+56,view.width-44,65),
                directoryStatus,16,RbHoney,false,true);
        }else RbRows(view,live);
        var account=l.profile;
        var badge=new Rect(account.x+11,account.center.y-31,62,62);
        if(HasNetworkProfile){
            if(Event.current.type==EventType.Repaint)DrawProfileBadge(badge);
            RbName(new Rect(badge.xMax+15,account.y+2,account.width-126,account.height-6),networkName,27,
                CouncilHot(account)?RbHoney:CitadelIvory,TextAnchor.MiddleLeft);
            DrawLobbyChevron(new Rect(account.xMax-26,account.center.y,12,8),online);
            if(RbTap("network.profile",account,online)){OpenAccountProfile();return;}
        }else{
            var input=new Rect(account.x+7,account.y+5,account.width-14,61);
            bool enabled=GUI.enabled;GUI.enabled=enabled&&online;
            networkName=RbEntry("guest.name",input,networkName,24,"Имя в игре");GUI.enabled=enabled;
            if(RbLink("network.profile",new Rect(account.x,account.y-54,account.width,52),"Войти в аккаунт",19,true,online)){
                CloseAccountKeyboard();profileName="";showNetworkProfile=true;return;
            }
        }
        if(HasNetworkProfile)FhDivider(account.x+8,account.yMax-2,account.width-16);
        string hintAction=ArenaBusy?"Идёт рейтинговый поиск":RbBusy?directoryStatus:online&&!directoryCanCreate?"Создание комнат недоступно":"";
        if(hintAction!="")CouncilText(new Rect(account.x,account.y-(HasNetworkProfile?49:111),account.width,47),
            hintAction,18,RbHoney,true,true);
        if(RbButton("network.create",l.create,"Создать лобби",live&&directoryCanCreate,true)){
            CloseAccountKeyboard();rbBusyUntil=Time.realtimeSinceStartup+9;EnterRoom("create","");
        }
    }
    void RbRows(Rect view,bool live){
        float stride=Mathf.Clamp(view.height/3.35f,122,154);
        RbWheel(view,ref directoryScroll,stride*directoryRooms.Count-view.height);
        float offset=directoryScroll.y;
        for(int i=0;i<directoryRooms.Count;i++){
            if(!(directoryRooms[i] is JObject room))continue;
            float y=view.y+i*stride-offset;
            if(y+stride<=view.y||y>=view.yMax)continue;
            string state=(string)room["state"]??"",code=(string)room["id"]??"";
            int count=(int?)room["players"]??0,cap=(int?)room["capacity"]??2;
            bool open=(bool?)room["joinable"]==true&&state!="playing"&&state!="loading"&&count<cap&&code.Length>0;
            string condition=state=="playing"?"Идёт бой":state=="loading"?"Загрузка":open?"Ждёт игрока":count>=cap?"Заполнена":"Вход закрыт";
            var tint=open?RbGreen:state=="playing"?RbHoney:RbFaint;
            var hit=new Rect(view.xMax-200,y+(stride-64)*.5f,180,64);
            var cropped=hit;cropped.yMin=Mathf.Max(view.y,hit.y);cropped.yMax=Mathf.Min(view.yMax,hit.yMax);
            bool hover=live&&open&&cropped.height>0&&CouncilHot(cropped);
            if(open&&cropped.height>=36&&RbTap("network.join."+i,cropped,live)){
                CloseAccountKeyboard();rbBusyUntil=Time.realtimeSinceStartup+9;EnterRoom("join",code);return;
            }
            if(Event.current.type!=EventType.Repaint)continue;
            GUI.BeginGroup(view);
            try{
                float cy=y-view.y+stride*.5f,w=view.width;
                if(hover)CitadelWash(new Rect(0,cy-stride*.46f,w,stride*.92f),new Color(.08f,.52f,.37f,.26f));
                RbTower(new Rect(7,cy-41,84,82),open);
                RbName(new Rect(109,cy-40,w-448,44),(string)room["host"]??"Игрок",29,CitadelIvory,TextAnchor.MiddleLeft);
                CouncilText(new Rect(110,cy+4,w-444,35),condition,21,tint,false,false,TextAnchor.MiddleLeft);
                if(campaignIcons)DrawAtlasIcon(2,new Rect(w-330,cy-19,38,38));
                CouncilText(new Rect(w-288,cy-22,75,44),count+" / "+cap,24,CitadelIvory,true);
                if(open)RbPlate(new Rect(w-200,cy-32,180,64),"Войти",live,false,hover);
                else if(state=="playing")CitadelGlyph("ranked",new Rect(w-137,cy-27,54,54),1);
                else CouncilText(new Rect(w-200,cy-32,180,64),state=="loading"?"Загрузка…":count>=cap?"Мест нет":"Закрыта",20,RbFaint);
                FhDivider(0,cy+stride*.5f-2,w-9,false);
            }finally{GUI.EndGroup();}
        }
    }
}
}
