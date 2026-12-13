using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    const TextAnchor GalleryLeft=TextAnchor.MiddleLeft,GalleryRight=TextAnchor.MiddleRight;
    static readonly Color GalleryPaper=new Color(1f,.933f,.784f);
    static readonly Color GalleryAmber=new Color(1f,.807f,.314f);
    void GalleryLabel(Rect r,string value,int size,Color ink,bool bold=false,bool wrap=false,TextAnchor anchor=GalleryLeft){
        if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(value))return;
        if(size>=20)CouncilText(new Rect(r.x+1,r.y+1.6f,r.width,r.height),value,size,new Color(0,0,0,.81f),bold,wrap,anchor);
        CouncilText(r,value,size,ink,bold,wrap,anchor);
    }
    Texture2D galleryMobileKeep;
    void GalleryPainting(JObject row,Rect r,bool boss){
        if(row==null){Fill(r,CitadelShade);return;}
        string id=(string)row["id"];
        if(boss){DrawGalleryBoss(id,r);return;}
        string art;
        switch(id){
            case "siege_iron_marathon":art="keep";break;
            case "siege_deep_bastion":art=HumanMatch.AbyssTrial;break;
            case "siege_no_rest":art=HumanMatch.WinterTrial;break;
            case "siege_broken_gate":art=HumanMatch.EluneTrial;break;
            case "siege_steel_watch":art=HumanMatch.ProtocolTrial;break;
            case "siege_living_wall":case "siege_steppe_reserve":art="grove";break;
            case "siege_before_dawn":art=HumanMatch.ChoirTrial;break;
            case "siege_prism":art=HumanMatch.ChaosSealTrial;break;
            case "siege_jade_stock":art=HumanMatch.ProtocolTrial;break;
            case "siege_lanterns":art=HumanMatch.EluneTrial;break;
            case "siege_ultimate_keep":art="keep";break;
            default:
                switch(Array.IndexOf(ProgressRaces,(string)row["opponent"])){
                    case 1:art=HumanMatch.HordeTrial;break;
                    case 2:art=HumanMatch.AbyssTrial;break;
                    case 5:art=HumanMatch.WinterTrial;break;
                    case 6:art=HumanMatch.ProtocolTrial;break;
                    case 7:case 8:art=HumanMatch.ChoirTrial;break;
                    case 10:case 11:art=HumanMatch.EluneTrial;break;
                    case 4:case 9:art=HumanMatch.ChaosSealTrial;break;
                    case 16:art=HumanMatch.QuackTrial;break;
                    case 17:art=HumanMatch.AshenTrial;break;
                    case 0:case 12:art="keep";break;
                    default:art="grove";break;
                }break;
        }
        if(art=="keep"||art=="grove"){
            if(art=="keep"&&Application.isMobilePlatform&&!galleryMobileKeep)
                galleryMobileKeep=Resources.Load<Texture2D>("CampaignMenu/SiegeBackdrop");
            var painted=art=="keep"?(loadingBackground?loadingBackground:galleryMobileKeep):campaignMap;
            if(!painted)painted=campaignMap?campaignMap:menuArtwork;
            if(painted)GUI.DrawTexture(r,painted,ScaleMode.ScaleAndCrop);else Fill(r,CitadelShade);
        }else DrawGalleryBoss(art,r);
    }
    void GalleryScene(TrialFrame f,JObject row,int tab){
        if(Event.current.type!=EventType.Repaint)return;
        var full=CouncilFull;
        GalleryPainting(row,full,tab>=2);
        // Navy scrim: opaque behind type, transparent on the focal subject.
        float edge=f.x+f.w*.56f;
        Fill(new Rect(full.x,full.y,edge-full.x,full.height),GalleryDark(.90f));
        CitadelWash(new Rect(edge,full.y,f.w*.9f,full.height),GalleryDark(.90f));
        if(!citadelShade)citadelShade=CitadelGradient(true);
        var before=GUI.color;
        GUI.color=new Color(1,1,1,.60f);GUI.DrawTexture(full,citadelShade);GUI.color=before;
        float bottom=f.rail.y-109;
        WinterGradient(new Rect(full.x,bottom,full.width,full.yMax-bottom),false,GalleryDark(1));
        var top=new Rect(full.x,full.y,full.width,f.safe.y-full.y+162);
        GUI.color=GalleryDark(.8f);GUI.DrawTextureWithTexCoords(top,winterShadeY,new Rect(0,1,1,-1));GUI.color=before;
    }
    bool GalleryHeader(TrialFrame f,int tab){
        float cx=f.safe.center.x,sy=f.safe.y;
        string caption=ExpertDuoLobby?"←  Покинуть":MythicRacePicker?"←  Назад":"←  В меню";
        GalleryLabel(f.back,caption,23,CouncilHot(f.back)?GalleryAmber:GalleryPaper,true,false,TextAnchor.MiddleCenter);
        if(CouncilTap("progress.back",f.back)){
            if(MythicRacePicker)mythicSelection=null;else GalleryLeave();
            return true;
        }
        GalleryLabel(new Rect(cx-162,sy,324,52),"Испытания",37,GalleryPaper,true,false,TextAnchor.MiddleCenter);
        for(int sign=-1;sign<=1;sign+=2){
            float cap=cx+sign*142;
            CitadelWash(new Rect(sign<0?cap-139:cap,sy+27,139,1.5f),CouncilGold,sign<0);
            if(Event.current.type==EventType.Repaint)ResultDiamond(cap,sy+27,3,CouncilGold);
        }
        bool was=GUI.enabled;GUI.enabled=was&&!ExpertDuoLobby;
        var all=GalleryRows(0);
        int completed=0,experience=0;
        foreach(var row in all)if(AccountCompleted((string)row["id"])){completed++;experience+=ChallengeCatalog034.Experience(row);}
        var info=new Rect(f.safe.xMax-294,sy+1,158,f.Tall?60:52);
        GalleryLabel(info,"Ур. "+ChallengeCatalog034.Level(experience)+"  ·  "+completed+" / "+all.Length,17,CouncilHot(info)?GalleryAmber:CitadelIvory,false,false,TextAnchor.MiddleCenter);
        if(CouncilTap("progress.record",info)){galleryMedals=true;GUI.enabled=was;return true;}
        var bank=new Rect(info.xMax,info.y,HasNetworkProfile?73:116,info.height);
        WorkshopCoin(new Rect(bank.x+2,bank.center.y-12,24,24));
        GalleryLabel(new Rect(bank.x+30,bank.y,bank.width-32,bank.height),HasNetworkProfile?AccountCoins.ToString():CitadelCurrency(AccountCoins),17,CouncilHot(bank)?GalleryAmber:CitadelIvory);
        if(CouncilTap("progress.shop",bank)){GUI.enabled=was;OpenProgression(true);return true;}
        GUI.enabled=was;
        if(HasNetworkProfile)DrawFriendsShortcut(new Rect(f.safe.xMax-61,sy+1,58,info.height));
        GUI.enabled=was&&!ExpertDuoLobby;
        for(int i=0;i<5;i++){
            var hit=f.Tab(i);
            bool active=i==tab;
            GalleryLabel(hit,GalleryNames[i],active?23:21,active?GalleryAmber:CouncilHot(hit)?CouncilGold:GalleryPaper,true,false,TextAnchor.MiddleCenter);
            if(active)CouncilThread(hit.center.x,hit.yMax-4,hit.width*.97f,GalleryAmber);
            if(CouncilTap(GalleryActions[i],hit)){
                GUI.enabled=was;if(!active||MythicRacePicker)GalleryChooseTab(i);return true;
            }
        }
        GUI.enabled=was;return false;
    }
    void GalleryCarousel(TrialFrame f,int tab,JObject[] rows,int index){
        bool was=GUI.enabled;
        GUI.enabled=was&&(!ExpertDuoLobby||networkSlot==0)&&!Workshop.dragged&&Time.frameCount>gallerySuppress;
        int first=GalleryFirst(index,rows.Length);
        for(int sign=-1;sign<=1;sign+=2){
            Rect side=f.Arrow(sign);
            GalleryLabel(side,sign<0?"‹":"›",53,CouncilHot(side)?GalleryAmber:GalleryPaper,false,false,TextAnchor.MiddleCenter);
            if(CouncilTap(sign<0?"gallery.prev":"gallery.next",side))GalleryShift(sign*GalleryWindow);
        }
        for(int col=0;col<GalleryWindow&&first+col<rows.Length;col++){
            var row=rows[first+col];string id=(string)row["id"];
            bool active=first+col==index;
            var tile=f.Tile(col);bool hot=CouncilHot(tile);
            if(Event.current.type==EventType.Repaint){
                if(active)ResultGlow(tile.center.x,tile.center.y,tile.width*1.35f,tile.height*1.45f,new Color(1,.66f,.19f,.8f));
                GalleryPainting(row,tile,tab>=2);
                WinterGradient(new Rect(tile.x,tile.y+tile.height*.27f,tile.width,tile.height*.73f),false,GalleryDark(1));
                WinterGradient(new Rect(tile.x,tile.yMax-49,tile.width,49),false,new Color(0,0,0,.8f));
                if(!active&&!hot)Fill(tile,new Color(0,0,0,.14f));
                Border(tile,active?GalleryAmber:hot?CouncilGold:new Color(.65f,.73f,.74f,.60f),active?2:1);
                if(active){ResultDiamond(tile.center.x,tile.y,7,GalleryAmber);ResultDiamond(tile.center.x,tile.y,4,GalleryPaper);}
                if(tab<2){
                    GalleryCrest(Array.IndexOf(ProgressRaces,(string)row["race"]),new Rect(tile.x+6,tile.y+6,44,44));
                    if(AccountCompleted(id)){
                        var badge=new Rect(tile.xMax-40,tile.y+4,36,36);
                        Fill(badge,GalleryDark(.79f));CouncilText(badge,"✓",21,CouncilJade,true);
                    }
                }
                GalleryLabel(new Rect(tile.x+7,tile.yMax-43,tile.width-14,37),(string)row["title"],20,active?GalleryPaper:CitadelIvory,true,false,TextAnchor.MiddleCenter);
            }
            if(CouncilTap((tab==4?"duo.trial.":tab>=2?"challenge.":"gallery.card.")+id,tile))GallerySelect(tab,row);
        }
        GUI.enabled=was;
        var marker=new Rect(f.rail.x,f.rail.y-36,124,32);
        GalleryLabel(marker,(first+1)+" – "+Mathf.Min(rows.Length,first+GalleryWindow)+"   /   "+rows.Length,15,CitadelPale);
    }
    void GalleryCrest(int race,Rect frame){
        if(Event.current.type!=EventType.Repaint||race<0)return;
        int original=RaceOfUnity(race);
        if(original>=0&&original<AllRaceUnity.Length)
            CouncilSeal(original,frame.center,Mathf.Min(frame.width,frame.height),CouncilGold,CouncilGold,false);
    }
    void DrawGalleryNotice(){
        var s=CitadelSafe;var text=new Rect(s.xMax-501,s.y+119,480,66);
        CitadelWash(new Rect(text.x-90,text.y,text.width+110,text.height),GalleryDark(.97f),true);
        GalleryLabel(text,notice,18,CitadelIvory,true,true,GalleryRight);
    }
}
}

