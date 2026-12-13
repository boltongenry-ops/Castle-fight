using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    void GalleryRecord(TrialFrame f){
        Fill(CouncilFull,GalleryDark(.68f));
        float x=f.safe.center.x-275,y=f.safe.center.y-180;
        var card=new Rect(x-22,y-20,594,410);Fill(card,GalleryDark(.92f));Border(card,CitadelRule,1);
        int xp=0,n=0,siege=0;
        var rows=GalleryRows(0);
        foreach(var row in rows)if(AccountCompleted((string)row["id"])){
            xp+=ChallengeCatalog034.Experience(row);n++;if(ChallengeCampaign038.IsSiege(row))siege++;
        }
        int level=ChallengeCatalog034.Level(xp),next=ChallengeCatalog034.Threshold(level+1);
        CouncilText(new Rect(x,y,550,47),"Ваши испытания",32,GalleryPaper,true);
        CouncilThread(x+275,y+61,454,CouncilGold);
        CouncilText(new Rect(x,y+76,550,45),"Уровень "+level+"   ·   "+ChallengeCatalog034.Title(level),26,CouncilGold,true);
        CouncilText(new Rect(x,y+125,550,40),xp+" / "+next+" опыта",21,CitadelIvory);
        Fill(new Rect(x+65,y+173,420,5),new Color(.25f,.31f,.37f,.8f));
        int from=ChallengeCatalog034.Threshold(level);
        Fill(new Rect(x+65,y+173,420*Mathf.InverseLerp(from,next,xp),5),CouncilJade);
        CouncilText(new Rect(x,y+204,550,33),"Пройдено: "+n+" / "+rows.Length+"     ·     Осадные: "+siege+" / "+GalleryRows(1).Length,20,CitadelIvory);
        CouncilText(new Rect(x,y+242,550,33),"Жетоны: "+AccountCoins,21,GalleryAmber);
        if(CouncilLink("gallery.record.close",new Rect(x+145,y+301,260,58),"←   К испытаниям",true))galleryMedals=false;
    }
    void GalleryOrdinary(TrialFrame f,JObject row){
        string id=(string)row["id"];
        int a=Array.IndexOf(ProgressRaces,(string)row["race"]),b=Array.IndexOf(ProgressRaces,(string)row["opponent"]);
        bool done=AccountCompleted(id);
        float x=f.x,y=f.y+9,w=f.w;
        GalleryCrest(a,new Rect(x-5,y,70,70));GalleryCrest(b,new Rect(x+64,y,70,70));
        var foes=a==0&&b==1?"Люди против орков":RaceTitle(a)+"  ·  "+RaceTitle(b);
        GalleryLabel(new Rect(x+146,y+1,w-146,39),foes,22,GalleryPaper,true);
        GalleryLabel(new Rect(x+147,y+39,w-147,28),((int?)row["difficulty"]??1)==2?"Сложный соперник":"Обычный соперник",17,CitadelPale);
        GalleryLabel(new Rect(x-2,y+71,w+11,61),(string)row["title"],53,GalleryPaper,true);
        string desc=(string)row["description"]??"";
        var rewardY=f.play.y-57;
        float start=y+135;
        if(id=="siege_iron_marathon"){
            GalleryLabel(new Rect(x,start,w,37),"Разрушьте вражескую крепость.",25,GalleryPaper,true);
            string hp=((int)row["castle_hp"]).ToString("#,0",System.Globalization.CultureInfo.InvariantCulture).Replace(',',' ');
            desc="У обоих замков по "+hp+" HP.\nНа старте: "+row["start_gold"]+" золота и "+row["start_wood"]+" дерева.";
            start+=41;
        }
        var detail=new Rect(x,start+2,w,Mathf.Max(52,rewardY-start-4));
        GalleryLabel(detail,desc,22,CitadelIvory,false,true,TextAnchor.UpperLeft);
        if(done){
            float best=AccountBest(id);
            GalleryLabel(new Rect(x,rewardY,w,42),"Пройдено"+(best>0?"   ·   Лучшее время   "+MythicTime(Mathf.RoundToInt(best*1000)):"   ·   Награда получена"),21,CouncilJade,true);
        }else{
            GalleryLabel(new Rect(x,rewardY,98,42),"Награда",20,CouncilGold,true);
            WorkshopCoin(new Rect(x+100,rewardY+2,37,37));
            GalleryLabel(new Rect(x+145,rewardY,139,42),row["reward"]+" жетонов",20,CitadelIvory,true);
            ResultGlow(x+299,rewardY+21,77,52,new Color(.13f,.64f,.88f,.38f));
            if(campaignIcons)DrawAtlasIcon(1,new Rect(x+278,rewardY+3,42,36));
            GalleryLabel(new Rect(x+328,rewardY,w-328,42),ChallengeCatalog034.Experience(row)+" опыта",20,CitadelIvory,true);
        }
        var action=f.play;action.width=261;
        if(CouncilPrimary("challenge."+id,action,done?"Повторить":"Начать"))BeginChallenge(row);
    }
    TrialBrief galleryBrief;
    string galleryBriefId;
    void GalleryBoss(TrialFrame f,JObject row,bool team){
        string id=(string)row["id"];
        if(galleryBriefId!=id){galleryBriefId=id;galleryBrief=BriefFor(id);}
        float x=f.x,y=f.y,w=f.w;
        GalleryLabel(new Rect(x-1,y,w+21,60),(string)row["title"],50,GalleryPaper,true);
        if(galleryBrief!=null){
            for(int i=0;i<3;i++){
                var text=galleryBrief.lines[i];
                var line=new Rect(x,y+61+i*26,w+8,26);
                GalleryLabel(line,text,20,CitadelIvory);
            }
        }
        if(team)return;
        GalleryPodium(f,row);
        if(CouncilPrimary("mythic.play."+id,f.play,"Выбрать расу"))ChooseMythicRace(row);
    }
    void GalleryParty(TrialFrame f,JObject row){
        bool joined=ExpertDuoLobby,on=GUI.enabled,host=!joined||networkSlot==0;
        string trial=GalleryPartyId;
        int target=GallerySeats;
        float x=f.x,w=Mathf.Clamp(f.w,530,600),start=f.y+145;
        if(row==null)GalleryLabel(new Rect(x,f.y,w,88),"Испытание недоступно в этой версии",25,GalleryPaper,true,true);
        GUI.enabled=on&&host&&row!=null;
        for(int count=2;count<=3;count++){
            var hit=new Rect(x+(count-2)*219,start,211,50);
            if(CouncilLink("duo.size."+count,hit,count==2?"2 игрока   ·   ×2,5":"3 игрока   ·   ×4",count==target)&&count!=target){
                if(joined)ConfigureExpertDuo(trial,count);else expertDuoSeats=count;
            }
        }
        GUI.enabled=on;
        GalleryLabel(new Rect(x,start+50,w,27),"У каждого своя раса и казна. Замок общий.",17,CitadelPale);
        var roster=joined?networkRoom?["players"] as JArray:null;
        bool canInvite=joined&&networkSlot==0&&(roster?.Count(player=>player is JObject seat&&seat.HasValues)??0)<target;
        for(int slot=0;slot<target;slot++){
            float step=f.Tall?61:46;
            float y=start+76+slot*step;
            JObject member=roster!=null&&slot<roster.Count?roster[slot] as JObject:null;
            bool present=member?.HasValues==true;
            int race=present?Array.IndexOf(networkRaceNames,(string)member["race"]):-1;
            var slotArea=new Rect(x,y,w,step);
            y+=(step-46)*.5f;
            CitadelWash(slotArea,slot==networkSlot&&joined?new Color(.13f,.43f,.57f,.69f):new Color(.18f,.31f,.38f,.4f));
            if(race>=0)GalleryCrest(race,new Rect(x+3,y+1,43,43));
            else CouncilText(new Rect(x+1,y+2,44,40),present?(slot+1).ToString():"＋",22,CouncilGold,true);
            if(present){
                bool ready=(bool?)member["ready"]==true;
                GalleryLabel(new Rect(x+51,y+1,w-210,23),((string)member["name"]??"Игрок")+(networkSlot==slot?"  ·  Вы":""),18,CitadelIvory,true);
                GalleryLabel(new Rect(x+51,y+23,w-210,21),race<0?"":networkRaceLabels[race],15,CitadelPale);
                GalleryLabel(new Rect(x+w-159,y,140,44),ready?"Готов":"Не готов",18,ready?CouncilJade:CouncilGold,true,false,GalleryRight);
            }else{
                GalleryLabel(new Rect(x+51,y,w-78,44),!joined&&slot==0?"Ваше место":"Свободное место",18,canInvite?CouncilGold:CitadelPale);
                if(canInvite&&CouncilTap("duo.invite.slot."+slot,slotArea))OpenFriendsOverlay();
            }
        }
        float bottom=f.rail.y-94-Mathf.Max(0,f.extra-75)*.26f;
        if(joined){
            bool ready=roster!=null&&networkSlot<roster.Count&&(bool?)(roster[networkSlot] as JObject)?["ready"]==true;
            if(CouncilLink("duo.race",new Rect(x,bottom,143,62),"Сменить расу"))ChangeRace();
            GUI.enabled=on&&canInvite;
            if(CouncilLink("duo.invite",new Rect(x+148,bottom,165,62),"Пригласить"))OpenFriendsOverlay();
            GUI.enabled=on;
            if(CouncilPrimary("duo.ready",new Rect(x+317,bottom-2,278,66),ready?"Снять готовность":"Я готов"))SetNetworkReady(!ready);
        }else{
            bool supported=expertDuoSupported.Contains(trial);
            GUI.enabled=on&&!ArenaBusy&&directoryReady&&directoryCanCreate&&HasNetworkProfile&&row!=null&&supported;
            if(CouncilPrimary("duo.create",new Rect(x-8,bottom-2,294,66),"Создать комнату")){
                var request=PcNetworkClient.Handshake("create","",networkName,networkRaceNames[networkRace]);
                request["challenge"]=trial;request["party_size"]=target;SendNetwork(request);
            }
            GUI.enabled=on;
            if(!HasNetworkProfile&&CouncilLink("duo.sign-in",new Rect(x+300,bottom,225,62),"Войти в профиль")){
                showNetworkProfile=true;profileName=networkName;if(!directoryReady)BeginDirectory();
            }
        }
        string status=!joined&&directoryReady&&!expertDuoSupported.Contains(trial)?"Сервер пока не поддерживает это испытание.":directoryStatus;
        GalleryLabel(new Rect(x+121,f.rail.y-32,w-107,28),status,15,CitadelPale);
    }
}
}
