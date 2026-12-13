using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // A reply is a view of the existing conversation, not a second inbox.
    // Social requests, drafts, history, receipts and the owner stay shared.
    bool fqQuick,fqPressedOutside,fqOtherArrival;
    float fqOpened,fqWaitingUntil;
    Page fqPage;
    SocialNotification fqWaiting,fqPressed;
    bool fqPressedClose,fqMoved;
    Vector2 fqPressedAt;
    string fqOwner="";
    static bool FqDirect(SocialNotification n)=>n!=null&&!n.HasDecision&&!n.FriendOnline;

    // Whitelist actual menus. A match, a found/draft confirmation or a
    // sensitive modal must never get a DM banner or inherit the reply editor.
    bool FqMenu=>match==null&&!onlineMatch&&!ArenaModal&&!ArenaDraft&&!versusActive&&
        (page==Page.Main||page==Page.Network||page==Page.Guide||page==Page.Profile||
         page==Page.Setup||page==Page.Progression||page==Page.Settings&&settingsReturn==Page.Main)&&
        !introPlaying&&!Avatars.open&&!showNetworkProfile&&!showVoicePanel&&!showUpdatePanel&&
        !showNetworkRacePicker&&!networkEndpointOpen&&!showStickerPicker&&!confirmDisplay&&
        (page!=Page.Network||string.IsNullOrEmpty(networkLoadError))&&
        !mythicGuestPrompt&&storeReveal==null&&purchaseConfirm==null&&!showResourceDownloads&&
        !winterIntro&&!hordeIntro&&!protocolIntro&&!protocolMarchIntro&&!choirIntro&&!abyssIntro&&
        !yurneroScene&&!moonScene&&!sealIntro&&!ashenIntro&&!winterFinale&&quackScene==QuackScene.None;
    bool FqAllowToast=>FqMenu&&FhOnline&&!AccountOverlayOpen&&string.IsNullOrEmpty(socialViewed)&&
        accountKeyboard==null&&!TouchScreenKeyboard.visible;
    void FqGuard(){
        if(fqQuick&&(!FqMenu||!FhChat||page!=fqPage||!HasNetworkProfile||
            (string)networkProfile?["id"]!=fqOwner)){
            FhClose();
        }
        bool canShow=FqAllowToast;
        if(fqPressed!=activeNotification||!canShow)fqPressed=null;
        if(canShow)return;
        // Replies received during play stay in the unread list, not in a queue
        // of old banners waiting to interrupt the next menu.
        fqWaiting=null;fqOtherArrival=false;
        if(FqDirect(activeNotification))activeNotification=null;
    }
    void FqIncoming(JToken sender,long id,string message){
        if(!FqAllowToast)return;
        var current=FqDirect(activeNotification)?activeNotification:fqWaiting;
        if(current!=null){
            // Keep the tap target stable even if a different player writes
            // between pointer-down and pointer-up. Other peers stay unread.
            if((string)current.Sender?["id"]!=(string)sender?["id"]){
                fqOtherArrival=true;return;
            }
            if(id<=current.Id)return;
            current.Id=id;current.Text=message;current.Preview=null;
            current.Count=Math.Min(current.Count+1,100);return;
        }
        fqOtherArrival=false;
        fqWaiting=new SocialNotification{Sender=sender,Id=id,Text=message};
        fqWaitingUntil=Time.realtimeSinceStartup+9f;
    }
    Rect FqToastRect{
        get{
            var safe=CitadelSafe;bool mobile=FhMobile;
            float w=Mathf.Min(safe.width-30,mobile?803:532);
            var r=new Rect(mobile?safe.center.x-w*.5f:safe.xMax-w-18,
                safe.y+(mobile?14:85),w,mobile?118:99);
            if(ShowRankedDock&&r.Overlaps(ArenaDock)){
                float left=ArenaDock.x-w-17;
                if(left>safe.x+12)r.x=left;
                else r.y=Mathf.Min(ArenaDock.yMax+12,safe.yMax-r.height-14);
            }
            return r;
        }
    }
    void FqToast(){
        var item=activeNotification;
        if(Event.current.type!=EventType.Repaint||!FqDirect(item)||!FqAllowToast)return;
        FhPaintInit();
        var r=FqToastRect;bool mobile=FhMobile;
        FhBox(new Rect(r.x-3,r.y+4,r.width+6,r.height+4),new Color(.002f,.025f,.028f,.5f),22);
        FhBox(r,new Color(.016f,.103f,.105f,.992f),19);
        FhBox(r,new Color(.979f,.81f,.46f,.92f),19,1.6f);
        float d=mobile?88:69;
        var avatar=new Rect(r.x+15,r.center.y-d*.5f,d,d);
        FhPortrait(avatar,item.Sender);
        if(fqOtherArrival)FhBox(FhSquare(new Vector2(avatar.xMax-5,avatar.y+5),14),FhGold,7);
        float side=mobile?78:50;
        var close=new Rect(r.xMax-side,r.y+4,side,r.height-8);
        var button=new Rect(close.x-(mobile?175:110),r.center.y-(mobile?34:23),mobile?175:110,mobile?68:46);
        float x=avatar.xMax+(mobile?20:13),width=button.x-x-8;
        var name=new Rect(x,r.y+(mobile?9:10),width,mobile?46:34);
        int count=item.Count;
        if(count>1){
            float badge=mobile?42:28;
            FhBadge(new Rect(name.xMax-badge-4,name.center.y-badge*.5f,badge,badge),count);
            name.width-=badge+9;
        }
        FhLabel(name,(string)item.Sender?["name"]??"Игрок",mobile?32:24,FhCream,true);
        if(item.Preview==null)item.Preview=FhPlain(item.Text??"");
        FhLabel(new Rect(x,name.yMax+1,width,mobile?45:37),item.Preview,mobile?28:18,FhMuted);
        FhButtonSkin(button,true);
        FhLabel(button,"Ответить",mobile?28:18,FhInk,true,TextAnchor.MiddleCenter);
        FhIcon(FhSquare(close.center,mobile?38:29),31,FhGold);
        float life=1-Mathf.Clamp01(notificationAge/6.5f);
        FhBox(new Rect(r.x+21,r.yMax-5,(r.width-42)*life,2),new Color(.35f,.86f,.69f),1);
        FhTap("social.toast.close",close);
        FhTap("social.toast.open",new Rect(r.x,r.y,r.width-close.width,r.height));
    }
    bool FqTakePointer(){
        var e=Event.current;
        // A nested room scroll view must not consume or transform this delta.
        if(fqQuick&&e.type==EventType.ScrollWheel){
            if(fhThreadArea.height>42)FhWheel(fhThreadArea,ref messageScroll,fhThreadMax,true);
            if(e.type!=EventType.Used)e.Use();
            return true;
        }
        if(!e.isMouse||e.button!=0||!FqDirect(activeNotification)||!SocialNotificationVisible)return false;
        var r=FqToastRect;var p=e.mousePosition;
        bool inside=r.Contains(p),close=p.x>=r.xMax-(FhMobile?78:50);
        if(e.type==EventType.MouseDown){
            fqPressed=null;
            if(!inside||GUIUtility.hotControl!=0)return false;
            fqPressed=activeNotification;fqPressedClose=close;fqPressedAt=p;fqMoved=false;
        }else if(fqPressed==null)return false;
        if((p-fqPressedAt).sqrMagnitude>400)fqMoved=true;
        var kind=e.type;
        e.Use();
        if(kind==EventType.MouseUp){
            var item=fqPressed;fqPressed=null;
            if(item==activeNotification&&!fqMoved&&inside&&close==fqPressedClose)FqActivate(item,close);
        }
        return true;
    }
    void FqActivate(SocialNotification item,bool close){
        activeNotification=null;
        PlayUiSound(UiSfx.Click);
        if(close||!FqAllowToast||item.Sender?["id"]==null)return;
        FhOpenPeer(item.Sender);
        if(!FhChat)return;
        fqPage=page;fqOwner=(string)networkProfile["id"]??"";
        fqQuick=true;fqPressedOutside=false;fqOpened=Time.realtimeSinceStartup;
        fhLayoutSource=null;
    }

    // Render the live menu below the drawer, but never replay the reply
    // event into its search, lobby chat, ready action or menu buttons.
    void FqBackdrop(){
        var e=Event.current;
        var kind=e.type;var mouse=e.mousePosition;
        var tint=GUI.color;var matrix=GUI.matrix;bool enabled=GUI.enabled;
        int tab=socialTab;
        try{
            if(kind!=EventType.Layout&&kind!=EventType.Repaint)e.type=EventType.Ignore;
            e.mousePosition=new Vector2(-9000,-9000);
            socialTab=fhSavedTab;
            switch(page){
                case Page.Main:DrawMain();break;
                case Page.Guide:DrawGuide();break;
                case Page.Profile:DrawAccountProfile();break;
                case Page.Network:DrawNetwork();break;
                case Page.Settings:DrawSettings();break;
                case Page.Setup:DrawSetup();break;
                case Page.Progression:DrawProgression();break;
            }
        }finally{
            socialTab=tab;GUI.matrix=matrix;GUI.color=tint;GUI.enabled=enabled;
            e.type=kind;e.mousePosition=mouse;
        }
    }
    void FqPalette(Rect area,bool mobile){
        FhBox(area,new Color(.016f,.084f,.087f,.986f),13);
        FhBox(area,FhLine,13,1.2f);
        int cols=mobile?12:8;
        float w=(area.width-12)/cols,h=(area.height-12)/(24/cols);
        for(int i=0;i<24;i++){
            var hit=new Rect(area.x+6+w*(i%cols),area.y+6+h*(i/cols),w,h);
            if(CouncilHot(hit))FhBox(FhInset(hit,1),new Color(.072f,.279f,.226f),8);
            FhIcon(FhSquare(hit.center,.81f*Mathf.Min(w,h)),i,Color.white);
            if(FhTap("hub.emoji."+i,hit))FhInsert(i);
        }
    }
    Rect fqPanel;
    void FqDrawer(){
        FhPaintInit();
        var safe=CitadelSafe;
        var full=new Rect(-guiOrigin.x/guiScale,-guiOrigin.y/guiScale,Screen.width/guiScale,Screen.height/guiScale);
        bool mobile=FhMobile;
        float pixels=FhKeyboardPixels();
        fhImeBottom=pixels<=0?safe.yMax:Mathf.Min(safe.yMax,(Screen.height-pixels-guiOrigin.y)/guiScale-8);
        if(fhWantPicker&&pixels<=1&&Time.realtimeSinceStartup-fhImeClosed>.08f){
            fhWantPicker=false;fhPicker=true;fhPickerTime=Time.realtimeSinceStartup;
        }
        bool typing=fhImeBottom<safe.yMax-10;
        bool picker=fhPicker&&!typing;
        float inset=mobile?13:18;
        float bottom=fhImeBottom-(typing?1:inset);
        float available=Mathf.Max(82,bottom-safe.y-(typing?0:inset));
        float w=mobile?Mathf.Min(safe.width-26,1370):Mathf.Clamp(safe.width*.39f,472,558);
        float h=Mathf.Min(available,mobile?(picker?586:467):632);
        float shown=Mathf.SmoothStep(0,1,(Time.realtimeSinceStartup-fqOpened)/.24f);
        var r=new Rect(mobile?safe.center.x-w*.5f:safe.xMax-w-inset,bottom-h,w,h);
        if(mobile&&!typing)r.y+=(1-shown)*(full.yMax-r.y);
        else if(!mobile)r.x+=(1-shown)*(full.xMax-r.x);
        fqPanel=r;
        FhBox(full,new Color(.001f,.014f,.018f,.37f*shown));
        var e=Event.current;
        if(e.type==EventType.MouseDown)fqPressedOutside=shown>=.98f&&!r.Contains(e.mousePosition);
        if(fqPressedOutside&&e.type==EventType.MouseUp){
            fqPressedOutside=false;
            if(!r.Contains(e.mousePosition)){e.Use();FhClose();return;}
        }
        FhBox(new Rect(r.x-5,r.y+4,r.width+10,r.height+4),new Color(.002f,.011f,.013f,.46f),23);
        FhBox(r,new Color(.016f,.09f,.09f,1),20);
        if(fhDusk)FhBox(FhInset(r,1.4f),new Color(1,1,1,.28f),19,0,fhDusk);
        FhBox(r,new Color(.964f,.802f,.452f,.92f),20,1.6f);

        float barHeight=mobile?(typing?70:82):56;
        float gap=mobile?(typing?8:16):14;
        float head=mobile?(typing?73:98):89;
        if(available<barHeight+head+48)head=0;
        var bar=new Rect(r.x+gap,r.yMax-gap-barHeight,r.width-gap*2,barHeight);
        // Keep input first and neutral until the player taps the field.
        FhComposer(bar,mobile);
        if(head>0){
            var close=new Rect(r.xMax-(mobile?87:58),r.y+5,mobile?81:53,head-10);
            float actionW=mobile?247:172,actionH=mobile?(typing?54:64):46;
            var open=new Rect(close.x-actionW-3,r.y+(head-actionH)*.5f,actionW,actionH);
            float d=mobile?(typing?55:76):62;
            var portrait=new Rect(r.x+(mobile?22:14),r.y+(head-d)*.5f,d,d);
            var who=fhActive??socialPlayer;
            FhPortrait(portrait,who);
            float x=portrait.xMax+(mobile?20:13);
            var name=new Rect(x,portrait.y,open.x-x-8,d*.55f);
            FhLabel(name,(string)who?["name"]??"Игрок",mobile?(typing?25:32):24,FhCream,true);
            var presence=new Rect(name.x,name.yMax,name.width,d*.45f);
            if(FhOnline)FhPresence(presence,who,mobile?(typing?18:23):17);
            else FhLabel(presence,"Нет связи",mobile?22:17,FhGold);
            FhIcon(FhSquare(close.center,mobile?40:30),31,FhGold);
            if(FhTap("reply.close",close)){FhClose();return;}
            int others=(socialState["conversations"] as JArray)?.Sum(c=>
                (string)c["player"]?["id"]==socialPeer?0:(int?)c["unread"]??0)??0;
            FhButtonSkin(open,false);
            var caption=FhInset(open,4);
            if(others>0){
                float badge=mobile?39:25;
                caption.xMax-=badge+6;
                FhBadge(new Rect(open.xMax-badge-7,open.center.y-badge*.5f,badge,badge),others);
            }
            FhLabel(caption,"Открыть чат",mobile?26:17,FhCream,true,TextAnchor.MiddleCenter);
            if(FhTap("reply.expand",open)){
                FhHidePanels();fqQuick=fqPressedOutside=false;fhLayoutSource=null;return;
            }
            FhDivider(r.x+10,r.y+head,r.width-20);
        }
        var area=new Rect(r.x+5,r.y+head+2,r.width-10,Mathf.Max(0,bar.y-r.y-head-12));
        Rect icons=default;
        if(picker){
            float ih=mobile?175:169;
            icons=new Rect(bar.x,bar.y-ih-10,bar.width,ih);
            area.yMax=icons.y-8;
        }
        fhThreadArea=area;fhListArea=default;
        if(area.height>42)FhStream(area,mobile);
        if(picker)FqPalette(icons,mobile);
        if(area.height>75)FhHintBox(area);
    }
}
}
