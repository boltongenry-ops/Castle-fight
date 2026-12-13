using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    enum HallTab { Main, History, Medals }
    HallTab hallTab;
    bool profileFromNetwork,hasProfileHistory;
    JObject hallStats;
    int? legacyHallPoints;
    string legacyHallRequest;
    JArray hallMatches;
    float hallMatchesDeadline;
    int hallMatchPage;
    bool hallAllMatches,profileFromLobby;
    Texture2D hallShadow;
    string hallOwner;
    float hallNextRequest,hallLastFrame,hallSwitch;
    int hallHero,hallRevision,medalPick=-1;
    LegendStage hallStage;
    AssetBundleRequest hallLoad;
    readonly string[] pinnedMedals=new string[3];
    string HallKey=>"cf.hall."+(string.IsNullOrEmpty(hallOwner)?"device":hallOwner)+".";

    void ResetHall(){
        hallTab=HallTab.Main;medalPick=-1;hallOwner=AccountMedalOwner;
        legacyHallPoints=null;legacyHallRequest=null;hallStats=null;hallMatches=null;hallAllMatches=false;hallMatchPage=0;hallNextRequest=hallMatchesDeadline=0;
        hallHero=Mathf.Clamp(PlayerPrefs.GetInt(HallKey+"hero",0),0,GalleryHeroes.Length-1);
        for(int i=0;i<3;i++)pinnedMedals[i]=PlayerPrefs.GetString(HallKey+"medal"+i,"");
        ReleaseHallHero();
    }
    void BackFromHall(){
        if(hallTab!=HallTab.Main){hallTab=HallTab.Main;medalPick=-1;return;}
        if(profileFromNetwork){page=Page.Network;ReturnToChooser();networkChooser=!profileFromLobby;profileFromNetwork=profileFromLobby=false;}
        else MainMenu();
    }
    void PinMedal(string id){
        int former=Array.IndexOf(pinnedMedals,id);
        if(former>=0)pinnedMedals[former]=pinnedMedals[medalPick];
        pinnedMedals[medalPick]=id;
        for(int i=0;i<3;i++)PlayerPrefs.SetString(HallKey+"medal"+i,pinnedMedals[i]);
        PlayerPrefs.Save();
        BackFromHall();
    }
    void RequestProfileHistory(int index){
        if(!directoryReady||!HasNetworkProfile)return;
        if(!hasProfileHistory){
            hallNextRequest=Time.realtimeSinceStartup+6;
            if(!arenaSupported||legacyHallPoints.HasValue)return;
            if(ArenaBusy){legacyHallPoints=(int?)arena?["pts"];return;}
            legacyHallRequest=AccountMedalOwner;ArenaSend("info");return;
        }
        SendNetwork(new JObject{["type"]="arena_history",["page"]=index});
        hallNextRequest=Time.realtimeSinceStartup+6;
    }
    void ReceiveProfileHistory(JObject packet){
        if((string)packet["owner"]!=AccountMedalOwner||page!=Page.Profile)return;
        hallStats=packet;hallNextRequest=Time.realtimeSinceStartup+.26f;
    }
    void ReleaseHallHero(){
        hallStage?.Dispose();hallStage=null;hallLoad=null;hallSwitch=Time.unscaledTime;
    }
    void DisposeProfileHall(){
        ReleaseHallHero();
        if(hallPainting)Destroy(hallPainting);
        if(hallMedal)Destroy(hallMedal);
        if(modePainting)Destroy(modePainting);
        if(hallShadow)Destroy(hallShadow);
    }
    void UpdateProfileHall(){
        bool visible=page==Page.Profile&&string.IsNullOrEmpty(socialViewed)&&!showNetworkProfile&&!ArenaDraft;
        if(!visible||hallTab!=HallTab.Main){
            if(hallStage!=null||hallLoad!=null)ReleaseHallHero();
            if(!visible)return;
        }
        if(hallOwner!=AccountMedalOwner)ResetHall();
        if(hallStats==null&&Time.realtimeSinceStartup>=hallNextRequest)RequestProfileHistory(0);
        if(hallTab!=HallTab.Main||AccountOverlayOpen||Avatars.open)return;
        if(hallRevision!=HdModels.Revision){ReleaseHallHero();hallRevision=HdModels.Revision;}
        float now=Time.unscaledTime;
        if(now-hallSwitch<.14f||now-hallLastFrame<1/30f)return;
        hallLastFrame=now;
        if(hallStage==null){
            try{
                GameObject hero=null;
                if(hallHero==PepeContent.Race){
                    var pack=Pack(hallHero);
                    if(!pack)pack=PepeContent.Load<PcRacePack>(PepeContent.Pack);
                    if(pack)hero=pack.units?.FirstOrDefault(x=>x&&x.GetComponent<PcModel>()?.raw==GalleryHeroes[hallHero]);
                }else if(hallHero==BlackHand.Race){
                    var job=BlackHandArt.PrepareCaptain(HdModels.Asset<Shader>("reforged-shader"));
                    if(!job.IsCompleted)return;
                    if(!job.IsFaulted)hero=BlackHandArt.Fighter(2,0,true);
                }else if(HdModels.Active){
                    if(hallLoad==null)hallLoad=HdModels.Preview(GalleryHeroes[hallHero]);
                    if(hallLoad!=null&&!hallLoad.isDone)return;
                    if(hallLoad!=null)hero=hallLoad.asset as GameObject;
                    hallLoad=null;
                }
                if(!hero&&!HdModels.Preferred)hero=MenuBuilder(hallHero);
                if(!hero){hallSwitch=now+2;return;}
                hallStage=new LegendStage(hallHero,hero,false,null,Application.isMobilePlatform?512:768,booth:3,portrait:true);
                RepairHydraUv(hallStage.actor);
            }catch(Exception e){
                hallSwitch=now+3;Debug.LogWarning("CF_PROFILE_HERO "+e.Message);return;
            }
        }
        hallStage.HallPose(now);
    }
    void ChangeHallHero(int dir){
        ReleaseHallHero();hallHero=(hallHero+dir+GalleryHeroes.Length)%GalleryHeroes.Length;
        PlayerPrefs.SetInt(HallKey+"hero",hallHero);PlayerPrefs.Save();
    }
    void HallCaption(Rect rect,string text,int size,Color color){
        var style=new GUIStyle(heading){fontSize=size,alignment=TextAnchor.MiddleLeft,wordWrap=false,
            padding=new RectOffset(),richText=false,normal={textColor=color}};
        GUI.Label(rect,FitAtlasLabel(text,rect.width-3,style),style);
    }
    string HallWaiting=>!HasNetworkProfile?"Войдите в аккаунт":!directoryReady?"Подключение…":
        !hasProfileHistory?"История арены недоступна на сервере":hallStats?["error"]!=null?"Не удалось загрузить историю":"Загружаем рейтинг…";

    void DrawProfileHall(){
        EnsureCampaignStyles();
        var art=HallArt(ref hallPainting,"ThroneHall");
        if(art)GUI.DrawTexture(new Rect(0,0,1280,720),art);
        if(hallTab==HallTab.History){DrawHallHistory();return;}
        if(hallStage!=null){
            if(!hallShadow){
                hallShadow=new Texture2D(96,32,TextureFormat.RGBA32,false);
                for(int y=0;y<32;y++)for(int x=0;x<96;x++){
                    float a=(x-47.5f)/47.5f,b=(y-15.5f)/15.5f;
                    hallShadow.SetPixel(x,y,new Color(.085f,.035f,.008f,.9f*Mathf.Pow(Mathf.Max(0,1-a*a-b*b),2)));
                }
                hallShadow.Apply(false,true);
            }
            GUI.DrawTexture(new Rect(709,535,383,82),hallShadow);
            GUI.DrawTexture(new Rect(595,42,606,606),hallStage.frame);
        }else if(HdModels.Preferred){
            var crest=RaceEmblem(hallHero);
            if(crest)GUI.DrawTexture(new Rect(794,237,208,208),crest,ScaleMode.ScaleToFit);
        }
        DrawMenuEmbers();
        Fill(new Rect(0,0,1280,80),new Color(.02f,.039f,.033f,.85f));
        Accent(35,79,1210);
        HallCaption(new Rect(45,5,403,67),"Профиль",40,AtlasIvory);
        ArenaText(new Rect(529,15,243,50),AccountCoins+" жетонов",18,AtlasGold);
        if(HasNetworkProfile)DrawFriendsShortcut(new Rect(794,16,58,50));
        if(AtlasButton("account-profile.login",new Rect(864,16,188,50),HasNetworkProfile?"Аккаунт":"Войти"))OpenAccountSignIn();
        if(AtlasButton("hall.back",new Rect(1065,16,174,50),"← Назад")){BackFromHall();return;}

        DrawProfileBadge(new Rect(48,114,128,128));
        if(HasNetworkProfile&&AtlasButton("account-profile.avatar",new Rect(43,253,139,43),"Аватар")){
            Avatars.error="";AccountHub.result="";Avatars.open=true;
        }
        HallCaption(new Rect(207,96,348,64),(string)networkProfile?["name"]??"Гость",37,AtlasIvory);
        if(((int?)hallStats?["pts"]??legacyHallPoints) is int pts){
            int rank=Division(pts);
            RankImage(new Rect(197,167,119,124),RankThresholds[Mathf.Min(5,rank)]);
            HallCaption(new Rect(326,159,230,41),RankName(pts),27,AtlasIvory);
            HallCaption(new Rect(327,201,224,40),pts+" ПТС",23,AtlasGold);
            RankStars(326,246,pts);
            HallProgress(new Rect(53,319,489,10),pts);
            ArenaText(new Rect(39,335,515,33),pts>=3500?"Высший ранг":"До следующей звезды  ·  "+(100-pts%100)+" ПТС",17,AtlasGold);
        }else{
            HallCaption(new Rect(208,162,352,46),HallWaiting,19,AtlasGold);
            HallCaption(new Rect(208,211,352,43),"Испытания  ·  "+ProfileChallenges.Count(r=>AccountCompleted((string)r["id"]))+" / "+ProfileChallenges.Length,17,AtlasIvory);
        }
        Accent(48,384,494);
        ArenaText(new Rect(46,390,500,40),"Избранные награды",24,AtlasIvory);
        DrawHallAwards();
        if(AtlasButton("hall.history",new Rect(37,639,166,53),"Арена",true,1)){
            hallTab=HallTab.History;hallAllMatches=!hasProfileHistory&&HasNetworkProfile;
            if(hallMatches==null&&HasNetworkProfile&&socialSupported){
                hallMatchesDeadline=Time.realtimeSinceStartup+18;SocialRequest("matches");
            }
        }
        if(AtlasButton("hall.awards",new Rect(211,639,208,53),"Достижения")){
            hallTab=HallTab.Medals;showAllProfileChallenges=false;profileMedalPage=0;
        }
        if(AtlasButton("hall.trials",new Rect(427,639,202,53),"Испытания")){
            hallTab=HallTab.Medals;showAllProfileChallenges=true;profileMedalPage=0;
        }
        Fill(new Rect(757,642,349,47),new Color(.01f,.025f,.02f,.86f));
        ArenaText(new Rect(759,642,345,47),RaceTitle(hallHero),18,AtlasIvory);
        if(AtlasButton("hall.prev",new Rect(691,639,60,53),"←"))ChangeHallHero(-1);
        if(AtlasButton("hall.next",new Rect(1111,639,60,53),"→"))ChangeHallHero(1);
    }
    void HallProgress(Rect r,int pts){
        Fill(r,new Color(.047f,.067f,.054f));Border(r,AtlasEdge);
        Fill(new Rect(r.x+2,r.y+2,(r.width-4)*(pts>=3500?1:pts%100/100f),r.height-4),AtlasGold);
    }
    void DrawHallAwards(){
        var available=ProfileChallenges.Where(row=>AccountCompleted((string)row["id"])).Reverse().ToList();
        if(available.Count==0){
            ArenaText(new Rect(50,464,500,50),"Победите в испытании, чтобы получить медаль",17,AtlasMuted);
            if(AtlasButton("account-profile.challenges",new Rect(143,525,306,50),"К испытаниям"))OpenProgression(false);
            return;
        }
        var medals=new JObject[3];
        for(int i=0;i<3;i++){
            medals[i]=available.Find(row=>(string)row["id"]==pinnedMedals[i]);
            if(medals[i]!=null)available.Remove(medals[i]);
        }
        for(int i=0;i<3;i++)
            if(medals[i]==null&&available.Count>0){medals[i]=available[0];available.RemoveAt(0);}
        var image=HallArt(ref hallMedal,"ThroneMedal");
        var caption=new GUIStyle(heading){fontSize=15,alignment=TextAnchor.UpperCenter,wordWrap=true,
            padding=new RectOffset(),richText=false,normal={textColor=AtlasIvory}};
        for(int i=0;i<3;i++){
            var row=medals[i];var r=new Rect(60+168*i,439,134,134);
            var prior=GUI.color;
            if(row==null)GUI.color=new Color(.53f,.59f,.61f,.28f);
            if(image)GUI.DrawTexture(r,image);
            GUI.color=prior;
            if(row==null)continue;
            string id=(string)row["id"];
            var icon=RaceEmblem(Array.IndexOf(ProgressRaces,(string)row[HumanMatch.IsEpochalTrial(id)?"opponent":"race"]));
            var face=new Rect(r.center.x-24,r.y+59,45,45);
            if(icon)GUI.DrawTexture(face,icon,ScaleMode.ScaleToFit);else DrawAtlasIcon(1,face);
            var titleBox=new Rect(r.x-14,576,162,57);
            var awardTitle=new GUIContent((string)row["title"]);
            caption.fontSize=15;
            while(caption.fontSize>11&&caption.CalcHeight(awardTitle,titleBox.width)>titleBox.height)caption.fontSize--;
            GUI.Label(titleBox,awardTitle,caption);
            if(Button("hall.pin."+i,r,"",false,GUIStyle.none)){
                for(int j=0;j<3;j++)pinnedMedals[j]=(string)medals[j]?["id"]??"";
                medalPick=i;hallTab=HallTab.Medals;profileMedalPage=0;showAllProfileChallenges=false;
            }
        }
    }
    void DrawHallMatches(){
        if(hallMatches==null){
            bool waiting=Time.realtimeSinceStartup<hallMatchesDeadline;
            ArenaText(new Rect(168,280,944,64),waiting?"Загружаем историю…":"Не удалось получить историю боёв",23,AtlasIvory);
            if(!waiting&&AtlasButton("matches.retry",new Rect(494,372,292,52),"Обновить")){
                hallMatchesDeadline=Time.realtimeSinceStartup+18;SocialRequest("matches");
            }
            return;
        }
        if(hallMatches.Count==0){
            ArenaText(new Rect(168,280,944,64),"Здесь появятся результаты сетевых боёв",23,AtlasIvory);return;
        }
        int pages=(hallMatches.Count+5)/6;
        hallMatchPage=Mathf.Clamp(hallMatchPage,0,pages-1);
        for(int n=0;n<6&&hallMatchPage*6+n<hallMatches.Count;n++){
            var row=hallMatches[hallMatchPage*6+n];float y=111+n*82;
            int outcome=(int?)row["outcome"]??((bool?)row["won"]==true?1:0);
            bool party=(string)row["mode"]=="party";
            Fill(new Rect(48,y,1184,77),new Color(.021f,.046f,.046f,.94f));
            var crest=RaceEmblem(Array.IndexOf(networkRaceNames,(string)row["race"]));
            if(crest)GUI.DrawTexture(new Rect(65,y+10,57,57),crest,ScaleMode.ScaleToFit);
            HallCaption(new Rect(150,y+6,194,36),outcome>0?"Победа":outcome<0?"Поражение":row["outcome"]==null?"Без победы":"Ничья",19,outcome>0?new Color(.53f,.91f,.52f):outcome<0?new Color(1,.51f,.42f):AtlasMuted);
            HallCaption(new Rect(150,y+39,194,29),DateTimeOffset.FromUnixTimeMilliseconds((long?)row["at"]??0).LocalDateTime.ToString("dd.MM.yyyy   HH:mm"),14,AtlasMuted);
            string rival=(string)row["opponent"]??"Гость";
            if(party)rival=(string)ProfileChallenges.FirstOrDefault(r=>(string)r["id"]==rival)?["title"]??"Expert Party";
            HallCaption(new Rect(357,y+6,648,36),rival,21,AtlasIvory);
            string race=RaceNetworkLabel((string)row["race"]);
            HallCaption(new Rect(357,y+39,648,29),party?race+"   ·   Expert Party":race+"   /   "+RaceNetworkLabel((string)row["opponent_race"]),16,AtlasGold);
            int seconds=(int?)row["duration"]??0;
            ArenaText(new Rect(1040,y+11,167,55),seconds/60+":"+ (seconds%60).ToString("00"),21,AtlasIvory);
            if(!string.IsNullOrEmpty((string)row["opponent_id"])&&Button("history.opponent."+n,new Rect(348,y,660,77),"",false,GUIStyle.none))
                OpenPlayer((string)row["opponent_id"]);
        }
        if(hallMatchPage>0&&AtlasButton("matches.prev",new Rect(412,622,86,52),"←"))hallMatchPage--;
        ArenaText(new Rect(503,622,274,52),(hallMatchPage+1)+" / "+pages,19,AtlasIvory);
        if(hallMatchPage+1<pages&&AtlasButton("matches.next",new Rect(782,622,86,52),"→"))hallMatchPage++;
    }
    void DrawHallHistory(){
        Fill(new Rect(0,0,1280,720),new Color(.01f,.025f,.033f,.74f));
        HallCaption(new Rect(49,16,600,62),hallAllMatches?"Сетевые бои":"Рейтинговая арена",37,AtlasIvory);
        if(AtlasButton("history.back",new Rect(1052,24,184,48),"← Профиль")){BackFromHall();return;}
        if(HasNetworkProfile&&hasProfileHistory&&AtlasButton("history.all",new Rect(743,24,291,48),hallAllMatches?"Рейтинговые бои":"Все сетевые бои")){
            hallAllMatches=!hallAllMatches;return;
        }
        Accent(45,90,1190);
        if(hallAllMatches){DrawHallMatches();return;}
        if(hallStats?["pts"]==null){
            ArenaText(new Rect(250,298,780,62),HallWaiting,24,AtlasIvory);
            if(HasNetworkProfile&&hasProfileHistory&&AtlasButton("history.retry",new Rect(515,378,250,51),"Обновить"))RequestProfileHistory(0);
            return;
        }
        int pts=(int)hallStats["pts"],wins=(int)hallStats["wins"],count=(int)hallStats["total"],losses=(int)hallStats["losses"];
        RankImage(new Rect(42,109,130,130),RankThresholds[Mathf.Min(5,Division(pts))]);
        HallCaption(new Rect(181,112,355,47),RankName(pts),29,AtlasIvory);
        RankStars(181,168,pts);HallProgress(new Rect(181,212,296,10),pts);
        for(int i=0;i<4;i++){
            int x=519+177*i;
            string caption=i==0?"ПТС":i==1?"Игр":i==2?"Побед":"Доля побед";
            string value=i==0?pts.ToString():i==1?count.ToString():i==2?wins.ToString():count==0?"—":Mathf.RoundToInt(100f*wins/count)+"%";
            Fill(new Rect(x,132,1,80),AtlasEdge);
            ArenaText(new Rect(x,122,175,55),value,32,AtlasGold);
            ArenaText(new Rect(x,178,175,37),caption,17,AtlasIvory);
        }
        var shade=new Color(.018f,.05f,.053f,.93f);
        var left=new Rect(43,259,651,414);var right=new Rect(711,259,526,414);
        Fill(left,shade);Border(left,AtlasEdge);Fill(right,shade);Border(right,AtlasEdge);
        HallCaption(new Rect(65,270,500,40),"История боёв",23,AtlasIvory);
        HallCaption(new Rect(731,270,485,40),"ПТС за 7 дней",23,AtlasIvory);
        Accent(65,317,609);Accent(731,317,486);
        int pageNo=(int)hallStats["page"],pages=(int)hallStats["pages"];
        int index=0;
        foreach(JObject row in hallStats["recent"]){
            float y=328+index++*54;
            int outcome=(int)row["outcome"],delta=(int)row["delta"];
            Color tone=outcome>0?new Color(.53f,.91f,.52f):outcome<0?new Color(1,.51f,.42f):AtlasMuted;
            int race=Array.IndexOf(networkRaceNames,(string)row["race"]);
            int enemy=Array.IndexOf(networkRaceNames,(string)row["enemy"]);
            if(index%2==1)Fill(new Rect(54,y,628,52),new Color(.19f,.25f,.2f,.27f));
            var icon=RaceEmblem(race);
            if(icon)GUI.DrawTexture(new Rect(65,y+7,38,38),icon,ScaleMode.ScaleToFit);
            HallCaption(new Rect(113,y,121,50),outcome>0?"Победа":outcome<0?"Поражение":"Ничья",17,tone);
            HallCaption(new Rect(240,y+2,238,24),(string)row["opponent"]??"Архив",16,AtlasIvory);
            if(enemy>=0)HallCaption(new Rect(240,y+24,238,23),RaceTitle(enemy),13,AtlasMuted);
            long? ended=(long?)row["ended"];
            if(ended.HasValue)ArenaText(new Rect(485,y,92,25),DateTimeOffset.FromUnixTimeSeconds(ended.Value).LocalDateTime.ToString("dd.MM.yy"),14,AtlasIvory);
            if((int?)row["seconds"] is int duration)ArenaText(new Rect(485,y+24,92,22),duration/60+":"+(duration%60).ToString("00"),14,AtlasMuted);
            ArenaText(new Rect(582,y,89,50),delta.ToString("+0;-0;0"),19,tone);
        }
        if(index==0)ArenaText(new Rect(70,429,600,55),"Здесь появится ваш первый рейтинговый бой",19,AtlasMuted);
        ArenaText(new Rect(143,606,446,47),pages>1?(pageNo+1)+" / "+pages:"Поражений  "+losses+"    ·    Ничьих  "+(count-wins-losses),16,AtlasMuted);
        if(Time.realtimeSinceStartup>=hallNextRequest){
            if(pageNo>0&&AtlasButton("history.prev",new Rect(63,605,73,49),"←"))RequestProfileHistory(pageNo-1);
            if(pageNo+1<pages&&AtlasButton("history.next",new Rect(599,605,73,49),"→"))RequestProfileHistory(pageNo+1);
        }
        var week=hallStats["week"].Values<int>().ToArray();
        if(week.Length!=8){
            ArenaText(new Rect(722,414,502,60),"За последние 7 дней нет боёв с датой",17,AtlasMuted);return;
        }
        int low=Mathf.Max(0,week.Min()-25),high=week.Max()+25;
        for(int i=0;i<5;i++){
            float y=357+i*52;
            Fill(new Rect(802,y,398,1),AtlasEdge);
            ArenaText(new Rect(722,y-15,76,30),Mathf.RoundToInt(Mathf.Lerp(high,low,i*.25f)).ToString(),14,AtlasMuted);
        }
        Vector2 last=default;
        for(int i=0;i<week.Length;i++){
            Vector2 point=new Vector2(802+i*(398f/7),565-208f*(week[i]-low)/(high-low));
            if(i>0&&Event.current.type==EventType.Repaint){
                var original=GUI.matrix;var diff=point-last;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(diff.y,diff.x)*Mathf.Rad2Deg,last);
                Fill(new Rect(last.x,last.y-1.6f,diff.magnitude,3.2f),AtlasGold);
                GUI.matrix=original;
            }
            Fill(new Rect(point.x-4,point.y-4,8,8),AtlasIvory);
            last=point;
        }
        ArenaText(new Rect(741,573,125,35),"7 дней назад",14,AtlasMuted);
        ArenaText(new Rect(1114,573,110,35),"Сейчас",14,AtlasMuted);
        ArenaText(new Rect(764,611,430,40),"За неделю   "+(week[7]-week[0]).ToString("+0;-0;0")+" ПТС",18,AtlasGold);
    }
}
}
