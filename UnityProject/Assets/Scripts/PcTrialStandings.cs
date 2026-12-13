using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    // The deployed challenge board has eight valid families. Ashen remains
    // playable on both difficulties, but has no board or upload contract.
    static bool GalleryBoardSupported(string id)=>!string.IsNullOrEmpty(id)&&HumanMatch.EpochalFamily(id)!=HumanMatch.AshenTrial;
    string galleryOwner;
    float galleryPostAt=-1;
    int GalleryOwnPlace=>galleryOwner==AccountHub.owner?Mathf.Max(0,mythicPlace):0;
    bool GalleryPending=>pendingMythicScore!=null&&pendingMythicScore.challenge==selectedMythicId;
    static JArray GalleryEntries(JArray entries){
        var accepted=new JArray();
        foreach(var row in entries.OfType<JObject>()){
            if(row["place"]?.Type!=JTokenType.Integer||row["race"]?.Type!=JTokenType.Integer||row["time_ms"]?.Type!=JTokenType.Integer||
                (row["comment"]!=null&&row["comment"].Type!=JTokenType.String&&row["comment"].Type!=JTokenType.Null)||
                !int.TryParse((string)row["place"],out int place)||place!=accepted.Count+1||
                !int.TryParse((string)row["time_ms"],out int ms)||ms<1000||ms>86400000||
                !int.TryParse((string)row["race"],out int race)||race<0||race>=ProgressRaces.Length||
                row["nickname"]?.Type!=JTokenType.String||string.IsNullOrWhiteSpace((string)row["nickname"]))break;
            accepted.Add(row);
            if(accepted.Count==30)break;
        }
        return accepted;
    }
    string GalleryStandingStatus=>!GalleryBoardSupported(selectedMythicId)?"Таблица для этого испытания пока недоступна":
        mythicBoardLoading?"Загружаем результаты…":!string.IsNullOrEmpty(mythicBoardError)?mythicBoardError:
        mythicLeaderboard.Count==0?"Подтверждённых результатов пока нет":"";
    static Color GalleryPlaceColor(int rank)=>rank==1?GalleryAmber:rank==2?new Color(.84f,.89f,.96f):
        rank==3?new Color(.98f,.635f,.396f):CitadelPale;
    void GalleryRankLine(float x,float y,float width,int number,JToken entry,bool mine){
        if(mine){
            ResultGlow(x+width*.47f,y+16,width*1.6f,55,new Color(.07f,.47f,.84f,.47f));
            CitadelWash(new Rect(x,y,width,1),GalleryMint);
            CitadelWash(new Rect(x,y+31,width,1),new Color(.16f,.66f,.96f,.72f));
        }
        var ink=mine?GalleryMint:CitadelIvory;
        var name=mine?"Вы":(string)entry?["nickname"];
        GalleryLabel(new Rect(x,y,46,31),number.ToString(),21,mine?GalleryMint:GalleryPlaceColor(number),true,false,TextAnchor.MiddleCenter);
        GalleryLabel(new Rect(x+65,y,width-200,31),name,21,ink,mine);
        if(entry!=null)GalleryLabel(new Rect(x+width-132,y,121,31),MythicTime((int)entry["time_ms"]),21,ink,mine,false,GalleryRight);
    }
    void GalleryPodium(TrialFrame f,JObject row){
        string id=(string)row["id"];
        bool supported=GalleryBoardSupported(id);
        float x=f.x,y=f.y+144,width=Mathf.Min(453,f.w-18);
        if(!mythicCrown)mythicCrown=MakeMythicCrown();
        if(supported)GUI.DrawTexture(new Rect(x+4,y+11,34,27),mythicCrown,ScaleMode.ScaleToFit);
        GalleryLabel(new Rect(x+(supported?49:0),y,220,47),supported?"Лидеры":"Личный результат",23,GalleryPaper,true);
        Rect open=f.OpenBoard;
        if(supported){
            GalleryLabel(open,"Вся таблица   ›",18,CouncilHot(open)?GalleryPaper:GalleryAmber,true,false,GalleryRight);
            if(CouncilTap("mythic.board.open",open)){galleryTable=true;mythicBoardPage=0;return;}
        }
        y+=47;
        CitadelWash(new Rect(x,y,width,1),CouncilGold);
        CitadelWash(new Rect(x,y,width,1),CouncilGold,true);
        y+=5;
        int mine=GalleryOwnPlace;
        string status=GalleryStandingStatus;
        if(status!=""){
            GalleryLabel(new Rect(x,y+6,width+90,40),status,18,CitadelPale);
            y+=52;
        }else{
            int top=Mathf.Min(3,mythicLeaderboard.Count);
            for(int i=0;i<top;i++){
                var leader=mythicLeaderboard[i];int number=(int)leader["place"];
                GalleryRankLine(x,y,width,number,leader,number==mine);y+=31;
            }
            if(mine>top){
                var confirmed=mine<=mythicLeaderboard.Count?mythicLeaderboard[mine-1]:null;
                GalleryRankLine(x,y+4,width,mine,confirmed,true);
            }
        }
        if(mine<=0){
            float best=AccountBest(id);
            if(best>0)GalleryLabel(new Rect(x+4,y+3,width,33),"Личный рекорд   ·   "+MythicTime(Mathf.RoundToInt(best*1000)),19,GalleryMint,true);
        }
        if(GalleryPending&&CouncilLink("mythic.board.submit",new Rect(f.play.xMax+12,f.play.y+14,232,54),"Записать время"))SubmitPendingMythicScore();
    }
    void GalleryStandings(TrialFrame f,JObject row){
        Fill(CouncilFull,GalleryDark(.63f));
        float width=Mathf.Min(970,f.safe.width-90),x=f.safe.center.x-width*.5f,y=f.safe.center.y-324;
        var card=new Rect(x-22,y-11,width+44,666);
        Fill(card,GalleryDark(.93f));Border(card,CitadelRule,1);
        if(CouncilLink("mythic.board.close",new Rect(x,y,164,58),"←   Назад")){galleryTable=false;return;}
        GalleryLabel(new Rect(x+174,y,width-348,55),expertTab?"Лидеры экспертов":"Лидеры испытания",32,GalleryPaper,true,false,TextAnchor.MiddleCenter);
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!mythicBoardLoading;
        if(CouncilLink("mythic.board.refresh",new Rect(x+width-164,y,164,58),"Обновить"))StartCoroutine(LoadMythicLeaderboard());
        GUI.enabled=enabled;
        GalleryLabel(new Rect(x,y+52,width,36),(string)row["title"],23,CouncilGold,true,false,TextAnchor.MiddleCenter);
        CouncilThread(x+width*.5f,y+98,width-40,CouncilGold);
        int pages=Mathf.Max(1,Mathf.CeilToInt(mythicLeaderboard.Count/(float)MythicRowsPerPage));
        mythicBoardPage=Mathf.Clamp(mythicBoardPage,0,pages-1);
        int mine=GalleryOwnPlace;
        string status=GalleryStandingStatus;
        bool seen=false;
        if(status!="")CouncilText(new Rect(x,y+235,width,78),status,24,CitadelIvory,true,true);
        else for(int i=0;i<MythicRowsPerPage;i++){
            int position=mythicBoardPage*MythicRowsPerPage+i;
            if(position>=mythicLeaderboard.Count)break;
            var entry=mythicLeaderboard[position];
            int rank=(int)entry["place"],race=(int)entry["race"];
            bool own=rank==mine;seen|=own;
            float line=y+112+i*104;
            var ink=own?GalleryMint:CitadelIvory;
            Fill(new Rect(x,line,width,99),own?new Color(.08f,.287f,.41f,.84f):new Color(.13f,.238f,.32f,i%2==0?.52f:.32f));
            GalleryLabel(new Rect(x+5,line+6,63,85),rank.ToString(),27,own?GalleryMint:GalleryPlaceColor(rank),true,false,TextAnchor.MiddleCenter);
            GalleryCrest(race,new Rect(x+72,line+17,62,62));
            GalleryLabel(new Rect(x+153,line+6,width-560,34),(string)entry["nickname"]+(own?"  ·  Вы":""),21,ink,true);
            GalleryLabel(new Rect(x+width-392,line+6,226,34),RaceTitle(race),17,CitadelPale,false,false,GalleryRight);
            GalleryLabel(new Rect(x+width-156,line+6,138,34),MythicTime((int)entry["time_ms"]),21,ink,true,false,GalleryRight);
            GalleryLabel(new Rect(x+153,line+41,width-173,53),(string)entry["comment"],17,CitadelPale,false,true,TextAnchor.UpperLeft);
        }
        y+=534;
        if(mythicBoardPage>0&&CouncilLink("mythic.board.prev",new Rect(x,y,162,52),"‹  Назад"))mythicBoardPage--;
        if(mythicBoardPage+1<pages&&CouncilLink("mythic.board.next",new Rect(x+width-162,y,162,52),"Вперёд  ›"))mythicBoardPage++;
        if(status=="")CouncilText(new Rect(x+170,y,width-340,52),(mythicBoardPage+1)+" / "+pages,19,CitadelPale);
        var foot=new Rect(x+width*.5f-178,y+52,356,52);
        if(GalleryPending){
            if(CouncilLink("mythic.board.submit",foot,mythicScoreSending?"Сохраняем…":"Записать своё время",true))SubmitPendingMythicScore();
        }else if(!seen&&mine>0&&status==""){
            if(mine<=mythicLeaderboard.Count){
                if(CouncilLink("mythic.board.own",foot,"Ваше место   ·   "+mine+"    ›",true))mythicBoardPage=(mine-1)/MythicRowsPerPage;
            }else CouncilText(foot,"Ваше место   ·   "+mine,21,GalleryMint,true);
        }
    }
}
}

