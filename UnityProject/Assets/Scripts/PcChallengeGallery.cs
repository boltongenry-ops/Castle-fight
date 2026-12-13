using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    const int GalleryWindow=5;
    static readonly string[] GalleryNames={"Все испытания","Осадные","Эпохальные","Эксперт",ExpertPartyTitle};
    static readonly string[] GalleryActions={"progress.challenges","progress.siege","progress.mythic","progress.expert","progress.expert-duo"};
    readonly string[] galleryFocus=new string[2];
    readonly int[] trialWindowOffset=new int[5];
    JObject[][] galleryLists;
    bool galleryTable,galleryMedals;
    int gallerySuppress=-1;
    int GalleryTab=>expertDuoTab?4:mythicTab?(expertTab?3:2):Workshop.siegeOnly?1:0;
    int GallerySeats=>ExpertDuoLobby?Mathf.Clamp((int?)networkRoom["party_size"]??2,2,3):expertDuoSeats;
    string GalleryPartyId=>ExpertDuoLobby?(string)networkRoom["challenge"]:expertDuoTrial;
    bool GalleryBlocked=>AccountOverlayOpen||mythicGuestPrompt||showNetworkProfile||showNetworkRacePicker||
        showStickerPicker||ArenaModal||ArenaDraft||versusActive;
    static Color GalleryDark(float alpha)=>new Color(.008f,.034f,.062f,alpha);
    static Color GalleryMint=>new Color(.483f,.876f,1);
    readonly struct TrialFrame {
        internal readonly Rect safe,rail,back,play;
        internal readonly float x,y,w,gap,extra;
        internal bool Tall=>safe.height>=800;
        internal Rect OpenBoard=>new Rect(x+Mathf.Min(453,w-18)-187,y+(Tall?137:141),187,Tall?60:52);
        internal TrialFrame(Rect bounds){
            safe=bounds;
            x=safe.x+Mathf.Clamp(safe.width*.03f,29,60);w=Mathf.Clamp(safe.width*.444f,480,630);
            float h=Mathf.Clamp(safe.height*.185f,102,148);
            float edge=safe.height>=800?64:52;
            rail=new Rect(safe.x+edge,safe.yMax-h-21,safe.width-2*edge,h);gap=12;
            back=new Rect(safe.x+15,safe.y+1,158,safe.height>=800?60:52);
            extra=rail.y-safe.y-564;
            y=safe.y+105+Mathf.Max(0,extra)*.32f;
            play=new Rect(x-8,rail.y-130-Mathf.Max(0,extra)*.32f,288,84);
        }
        internal Rect Tab(int index){
            float step=Mathf.Min(206,(safe.width-144)/5f);
            return new Rect(safe.center.x+step*(index-2.5f),safe.y+(Tall?62:54),step,Tall?62:52);
        }
        internal Rect Tile(int col){
            float stride=(rail.width+gap)/GalleryWindow;
            return new Rect(rail.x+stride*col,rail.y,stride-gap,rail.height);
        }
        internal Rect Arrow(int direction)=>new Rect(direction<0?safe.x:rail.xMax,rail.y,rail.x-safe.x,rail.height);
    }
    void ResetGallery(){
        Workshop.siegeOnly=false;galleryTable=galleryMedals=false;gallerySuppress=-1;
        galleryFocus[0]=galleryFocus[1]=null;Array.Clear(trialWindowOffset,0,trialWindowOffset.Length);
    }
    JObject[] GalleryRows(int tab){
        if(galleryLists==null){
            JObject[] Catalog(string key)=>((JArray)progression.Catalog[key]).OfType<JObject>().ToArray();
            var all=Catalog("challenges");var expert=Catalog("expert");
            galleryLists=new[]{all,all.Where(row=>ChallengeCampaign038.IsSiege(row)).ToArray(),Catalog("mythic"),expert,expert};
        }
        return galleryLists[tab];
    }
    int GalleryIndex(int tab,JObject[] rows){
        string id=tab==4?GalleryPartyId:tab>=2?selectedMythicId:galleryFocus[tab];
        int i=Array.FindIndex(rows,row=>(string)row["id"]==id);
        if(i<0&&tab==4&&!ExpertDuoLobby&&rows.Length>0)expertDuoTrial=(string)rows[0]["id"];
        // Never silently relabel a room with an unknown trial as the first available boss.
        return i<0&&tab==4&&ExpertDuoLobby?-1:Mathf.Max(0,i);
    }
    int GalleryFirst(int index,int length){
        int tab=GalleryTab,first=trialWindowOffset[tab];
        if(index<first||index>=first+GalleryWindow)first=index/GalleryWindow*GalleryWindow;
        return trialWindowOffset[tab]=Mathf.Clamp(first,0,Mathf.Max(0,length-GalleryWindow));
    }
    void GallerySelect(int tab,JObject row){
        string id=(string)row["id"];
        if(tab<2)galleryFocus[tab]=id;
        else if(tab!=4)SelectMythicTrial(id);
        else if(!ExpertDuoLobby)expertDuoTrial=id;
        else if(networkSlot==0&&id!=GalleryPartyId)ConfigureExpertDuo(id,GallerySeats);
    }
    void GalleryShift(int by){
        if(GalleryBlocked||galleryTable||galleryMedals||MythicRacePicker||ExpertDuoLobby&&networkSlot!=0)return;
        int tab=GalleryTab;
        var rows=GalleryRows(tab);
        int index=GalleryIndex(tab,rows);
        if(index<0||rows.Length<2)return;
        int next=index+by;
        if(Math.Abs(by)==GalleryWindow){
            int start=GalleryFirst(index,rows.Length);
            next=by>0?(start+5>=rows.Length?0:start+5):(start==0?rows.Length-1:start-1);
        }else next=(next+rows.Length)%rows.Length;
        GallerySelect(tab,rows[next]);
    }
    void GalleryChooseTab(int tab){
        if(ExpertDuoLobby)return;
        mythicSelection=null;galleryTable=galleryMedals=false;progressionScroll=Vector2.zero;
        Workshop.siegeOnly=tab==1;expertDuoTab=tab==4;
        if(tab==2||tab==3)OpenMythicTab(tab==3);
        else {
            mythicTab=expertTab=false;
            if(tab==4&&!directoryReady&&!directoryLoading)BeginDirectory();
        }
    }
    void GalleryLeave(){
        if(ExpertDuoLobby){SendNetwork(new JObject{["type"]="leave"});networkRoom=null;networkSlot=-1;ResetRecovery();}
        MainMenu();
    }
    bool CloseChallengeOverlay(){
        if(progressShop)return false;
        if(galleryTable||galleryMedals){galleryTable=galleryMedals=false;return true;}
        if(expertDuoTab&&showNetworkRacePicker){showNetworkRacePicker=false;return true;}
        if(ExpertDuoLobby){GalleryLeave();return true;}
        return false;
    }
    void UpdateGalleryTouch(){
        var s=Workshop;
        if(GalleryBlocked||galleryTable||galleryMedals||MythicRacePicker){s.dragFinger=-1;return;}
        var geometry=new TrialFrame(CitadelSafe);
        for(int i=0;i<Input.touchCount;i++){
            var touch=Input.GetTouch(i);
            if(touch.phase==TouchPhase.Began&&s.dragFinger<0&&geometry.rail.Contains(GuiPoint(touch.position))){
                s.dragFinger=touch.fingerId;s.dragStart=touch.position;s.dragged=false;
            }
            if(touch.fingerId!=s.dragFinger)continue;
            var delta=(touch.position-s.dragStart)/guiScale;
            if(touch.phase==TouchPhase.Moved&&delta.sqrMagnitude>144)s.dragged=true;
            if(touch.phase!=TouchPhase.Ended&&touch.phase!=TouchPhase.Canceled)continue;
            s.dragFinger=-1;
            if(s.dragged||delta.sqrMagnitude>144)gallerySuppress=Time.frameCount+1;
            s.dragged=false;
            if(touch.phase==TouchPhase.Ended&&Mathf.Abs(delta.x)>Mathf.Max(35,Mathf.Abs(delta.y)))
                GalleryShift(delta.x<0?GalleryWindow:-GalleryWindow);
        }
    }
    void GalleryKeys(TrialFrame f){
        var e=Event.current;
        if(!GUI.enabled||GalleryBlocked||galleryTable||galleryMedals||MythicRacePicker||GUIUtility.hotControl!=0)return;
        if(e.type==EventType.ScrollWheel&&f.rail.Contains(e.mousePosition)){
            float d=Mathf.Abs(e.delta.x)>Mathf.Abs(e.delta.y)?e.delta.x:e.delta.y;
            if(Mathf.Abs(d)>.01f){GalleryShift(d>0?1:-1);e.Use();}
        }else if(e.type==EventType.KeyDown){
            if(e.keyCode==KeyCode.RightArrow||e.keyCode==KeyCode.LeftArrow){GalleryShift(e.keyCode==KeyCode.RightArrow?1:-1);e.Use();}
            else if(e.keyCode==KeyCode.PageDown||e.keyCode==KeyCode.PageUp){GalleryShift(e.keyCode==KeyCode.PageDown?5:-5);e.Use();}
            else if((e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)&&GalleryTab!=4){
                var rows=GalleryRows(GalleryTab);
                if(rows.Length>0){var row=rows[GalleryIndex(GalleryTab,rows)];e.Use();if(mythicTab)ChooseMythicRace(row);else BeginChallenge(row);}
            }
        }
    }
    void DrawProgression(){
        EnsureRaceStyles();if(progressShop){DrawWorkshop();return;}
        var f=new TrialFrame(CitadelSafe);
        var color=GUI.color;var matrix=GUI.matrix;bool on=GUI.enabled;
        try{
            if(expertDuoTab&&showNetworkProfile){DrawNetworkProfile();return;}
            GalleryKeys(f);
            if(page!=Page.Progression||versusActive)return;
            int tab=GalleryTab;
            var rows=GalleryRows(tab);
            if(rows.Length==0){if(CouncilLink("progress.back",f.back,"← В меню"))GalleryLeave();return;}
            int index=GalleryIndex(tab,rows);
            var row=index<0?null:rows[index];
            GalleryScene(f,MythicRacePicker?mythicSelection:row,tab);
            if(galleryTable&&mythicTab&&row!=null){GalleryStandings(f,row);return;}
            if(galleryMedals){GalleryRecord(f);return;}
            bool pickerOpen=expertDuoTab&&showNetworkRacePicker;
            GUI.enabled=on&&!pickerOpen;
            if(GalleryHeader(f,tab))return;
            if(MythicRacePicker){DrawMythicRacePicker();return;}
            if(row!=null){
                if(tab<2)GalleryOrdinary(f,row);
                else GalleryBoss(f,row,tab==4);
            }
            if(tab==4)GalleryParty(f,row);
            if(page!=Page.Progression||versusActive||MythicRacePicker||galleryTable)return;
            GalleryCarousel(f,tab,rows,index);
            GUI.enabled=on;
            if(pickerOpen)DrawNetworkRacePicker();
        }finally{GUI.color=color;GUI.enabled=on;if(GUI.matrix!=matrix)GUI.matrix=matrix;}
    }
}
}

