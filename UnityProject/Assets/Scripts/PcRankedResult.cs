using System;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace CastleFight {
public sealed partial class PcGame {
    // Start on the first visible frame. A cinematic may still own the screen
    // when the final snapshot arrives. The score may also arrive separately.
    float rankedBannerAt=-1,rankedGainAt=-1,rankedClock,rankedLastFrame;
    Texture2D rankedGlow;

    void BeginArenaResult(bool ranked){
        arenaRanked=ranked;
        arenaDelta=null;
        ResetFinale();
    }

    bool ShowRankedBanner=>arenaRanked&&onlineMatch&&!DuoBattle&&page==Page.Result&&
        match!=null&&match.Finished&&match.Winner>=0;

    // Each 100 points is a step, including V -> I. The top tier is capped.
    static bool EarnedRankStar(int points,int delta)=>
        delta>0&&points>=delta&&RankStep(points)>RankStep(points-delta);

    void ResultGlow(float x,float y,float width,float height,Color tint){
        if(!rankedGlow){
            const int n=64;
            rankedGlow=new Texture2D(n,n,TextureFormat.RGBA32,false){
                name="Arena light",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            var pixels=new Color32[n*n];
            for(int i=0;i<pixels.Length;i++){
                float a=(i%n+.5f)*2/n-1,b=(i/n+.5f)*2/n-1;
                float falloff=Mathf.Max(0,1-a*a-b*b);
                pixels[i]=new Color(1,1,1,falloff*falloff*falloff);
            }
            rankedGlow.SetPixels32(pixels);rankedGlow.Apply(false,true);
        }
        var original=GUI.color;
        GUI.color=tint;
        GUI.DrawTexture(new Rect(x-width*.5f,y-height*.5f,width,height),rankedGlow);
        GUI.color=original;
    }

    void ResultDiamond(float x,float y,float size,Color color){
        var matrix=GUI.matrix;
        // Rotate in the 1280x720 UI space before applying the display scale.
        GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,45),Vector3.one);
        Fill(new Rect(-size/2,-size/2,size,size),color);
        GUI.matrix=matrix;
    }

    // Coordinates live in the game's safe 1280 x 720 canvas. Only the atmospheric
    // scrim extends into the margins of wider screens and behind cutouts.
    static readonly Rect FinaleGames=new Rect(490,579,300,100);
    static readonly Rect FinaleStats=new Rect(245,579,216,100);
    static readonly Rect FinaleExit=new Rect(819,579,216,100);
    static readonly Color FinalePaper=new Color(1,.945f,.805f);

    void FinaleLabel(Rect area,string caption,int size,Color ink,bool bold=false){
        var style=new GUIStyle(bold?heading:label){
            fontSize=size,alignment=TextAnchor.MiddleCenter,richText=false,
            wordWrap=false,padding=new RectOffset(),normal={textColor=ink}
        };
        GUI.Label(area,FitAtlasLabel(caption,area.width-4,style),style);
    }

    // Rank is still driven exclusively by arena_score. The other modes share
    // the same art and timing, but never read last match's ranked totals.
    float finaleAt=-1;
    Texture2D finaleFeather;
    bool HasPlayerFinale=>match!=null&&match.Finished&&page==Page.Result&&
        !match.Sandbox&&!SpectatorOpen&&series!=null;
    float FinaleAge=>Mathf.Max(0,rankedClock-finaleAt);
    bool FinaleRevealed=>finaleAt>=0&&FinaleAge>=1.12f;
    bool TrialMissed=>!onlineMatch&&activeChallenge!=null&&match.Winner==0&&!match.ChallengeVictoryEligible;
    string FinaleTime{
        get{
            var t=TimeSpan.FromSeconds(match.Elapsed);
            return ((int)t.TotalMinutes).ToString("00")+":"+t.Seconds.ToString("00");
        }
    }
    void ResetFinale(){
        finaleAt=rankedBannerAt=rankedGainAt=-1;
        resultDetails=false;
        resultScroll=Vector2.zero;
    }

    void DrawBattleFinale(bool revealOnly){
        var matrix=GUI.matrix;
        var tint=GUI.color;
        bool enabled=GUI.enabled;
        try{
            EnsureCampaignStyles();
            bool ranked=ShowRankedBanner;
            bool won=match.Winner==0&&!TrialMissed,lost=match.Winner==1||TrialMissed;
            string caption=TrialMissed?"ЦЕЛЬ НЕ ВЫПОЛНЕНА":won?"ПОБЕДА":lost?"ПОРАЖЕНИЕ":"НИЧЬЯ";
            Color rim=won?new Color(.98f,.71f,.32f):lost?new Color(.86f,.22f,.22f):new Color(.58f,.79f,.92f);
            Color light=won?new Color(1,.865f,.54f):lost?new Color(1,.655f,.555f):new Color(.86f,.93f,1);
            if(Event.current.type==EventType.Repaint){
                float now=Time.unscaledTime;
                if(finaleAt<0)finaleAt=rankedClock=now;
                else rankedClock+=Mathf.Clamp(now-rankedLastFrame,0,.08f);
                rankedLastFrame=now;
                if(ranked){
                    if(rankedBannerAt<0)rankedBannerAt=finaleAt;
                    if(rankedGainAt<0&&won&&arenaDelta.HasValue&&EarnedRankStar(arenaPts,arenaDelta.Value))
                        rankedGainAt=Mathf.Max(rankedClock,rankedBannerAt+.64f);
                }
                DrawFinaleAtmosphere(rim);
                if(!resultDetails){
                    DrawFinaleCrest(caption,rim,light,won,lost);
                    if(ranked){
                        if(arenaDelta.HasValue)DrawFinaleScore(light);
                        else FinaleLabel(new Rect(250,378,780,55),"Сервер подсчитывает ПТС…",22,FinalePaper);
                    }else DrawRoundSummary(light);
                }
            }
            if(revealOnly)return;
            GUI.enabled=enabled&&!NetworkBlocked&&!AccountOverlayOpen&&!Avatars.open;
            if(!resultDetails&&!onlineMatch&&activeChallenge!=null)DrawChallengeResult();
            DrawMatchReward(new Rect(226,508,828,48));
            DrawFinaleActions(ranked,caption,light);
        }finally{
            GUI.enabled=enabled;GUI.color=tint;GUI.matrix=matrix;
        }
    }

    string FinaleReason(){
        if(DuoBattle)return ((string)activeChallenge?["title"]??"Испытание")+"  ·  "+ExpertPartyTitle;
        if(!onlineMatch&&activeChallenge!=null)return (string)activeChallenge["title"]??"Испытание";
        // Survival modes can end with both castles standing.
        return MatchOutcomeReason(out _);
    }

    string FinaleRound=>series.Rounds==1?"Итог боя":
        series.Finished?"Итог серии":"Раунд "+series.Round+" из "+series.Rounds;

    void DrawRoundSummary(Color light){
        string line=FinaleReason();
        if(onlineMatch&&onlineOpponentLeft&&!string.IsNullOrWhiteSpace(onlineOpponentLeftReason))line=onlineOpponentLeftReason;
        FinaleLabel(new Rect(156,367,968,39),line,21,FinalePaper);
        if(activeChallenge!=null||DuoBattle){
            FinaleLabel(new Rect(183,406,914,44),"Время в бою   "+FinaleTime,21,light,true);
            if(DuoBattle)FinaleLabel(new Rect(195,456,890,41),"Убийства команды   "+match.TeamKills[0],19,FinalePaper);
            return;
        }
        var a=new Rect(158,418,342,36);
        var b=new Rect(780,418,342,36);
        FinaleLabel(a,onlineMatch?ResultPlayerName(networkSlot):RaceName,22,light,true);
        FinaleLabel(b,onlineMatch?ResultPlayerName(1-networkSlot):BotRaceName,22,FinalePaper,true);
        ResultGlow(532,441,74,2,light);ResultGlow(748,441,74,2,light);
        FinaleLabel(new Rect(518,407,244,56),series.Wins[0]+" : "+series.Wins[1],40,FinalePaper,true);
        FinaleLabel(new Rect(222,462,836,38),FinaleRound+"   ·   "+FinaleTime,18,new Color(.89f,.83f,.72f));
    }

    void DrawRoundDetails(string caption,Color light){
        FinaleLabel(new Rect(160,20,960,56),caption,38,light,true);
        FinaleLabel(new Rect(126,80,1028,34),FinaleReason(),18,FinalePaper);
        ResultGlow(640,122,920,3,light);
        bool party=onlineMatch&&DuoBattle;
        string left=party?"Ваша команда":onlineMatch?ResultPlayerName(networkSlot):"Вы";
        string right=party?"Противник":onlineMatch?ResultPlayerName(1-networkSlot):"Соперник";
        FinaleLabel(new Rect(167,135,334,39),left,22,light,true);
        FinaleLabel(new Rect(779,135,334,39),right,22,new Color(.68f,.82f,.94f),true);
        if(!party){
            FinaleLabel(new Rect(167,175,334,29),RaceName,16,FinalePaper);
            FinaleLabel(new Rect(779,175,334,29),BotRaceName,16,FinalePaper);
        }
        FinaleLabel(new Rect(514,127,252,54),series.Wins[0]+" : "+series.Wins[1],35,FinalePaper,true);
        FinaleLabel(new Rect(509,173,262,34),FinaleRound+"   ·   "+FinaleTime,17,FinalePaper);
        string info="Убийства   "+match.TeamKills[0]+" : "+match.TeamKills[1]+(party?"":"       ·       Ваши постройки   "+match.Huts.Count(h=>h.team==0));
        if(!onlineMatch)info+="       ·       Погибло   "+match.Kills;
        FinaleLabel(new Rect(177,208,926,35),info,17,FinalePaper);
        var chart=new Rect(216,252,848,249);
        Fill(chart,new Color(.008f,.016f,.029f,.52f));
        if(onlineMatch){DrawOnlineStatBars(chart);return;}
        FinaleLabel(new Rect(238,257,804,34),"ЛУЧШИЕ БОЙЦЫ   ·   УРОН",16,light,true);
        var top=match.PlayerUnitDamage.OrderByDescending(row=>row.Value).Take(4).ToArray();
        if(top.Length==0)FinaleLabel(new Rect(254,344,772,44),"Нет нанесённого урона",19,FinalePaper);
        for(int i=0;i<top.Length;i++){
            float y=297+39*i;
            FinaleLabel(new Rect(226,y,265,29),top[i].Key,16,FinalePaper);
            Fill(new Rect(504,y+11,377,7),new Color(.16f,.14f,.11f));
            Fill(new Rect(504,y+11,377*top[i].Value/Mathf.Max(1f,top[0].Value),7),i==0?light:AtlasGold);
            FinaleLabel(new Rect(893,y,154,29),Mathf.RoundToInt(top[i].Value).ToString("N0"),17,light,true);
        }
        string totals="Урон по замку   "+Mathf.RoundToInt(match.PlayerCastleDamage).ToString("N0")+"      ·      Доход   +"+Mathf.RoundToInt(match.Income(0))+" / 10 с";
        FinaleLabel(new Rect(245,455,790,39),totals,17,FinalePaper);
    }

    void DrawFinaleAtmosphere(Color rim){
        float age=FinaleAge;
        var full=new Rect(-guiOrigin.x/guiScale,-guiOrigin.y/guiScale,Screen.width/guiScale,Screen.height/guiScale);
        Fill(full,new Color(.009f,.016f,.034f,resultDetails?.78f:.42f+.12f*Mathf.Clamp01(age/.5f)));
        ResultGlow(640,347,1370,1070,new Color(.005f,.008f,.018f,.86f));
        ResultGlow(640,full.yMax,full.width*3,full.height*.8f,new Color(.005f,.01f,.023f,.82f));
        ResultGlow(640,full.yMin,full.width*3,full.height*.66f,new Color(.005f,.01f,.022f,.79f));
        if(resultDetails)return;
        float pulse=1+.11f*Mathf.Sin(age*1.8f);
        ResultGlow(640,189,850*pulse,542,new Color(rim.r,rim.g*.68f,rim.b*.65f,.27f));
        // Drifting sparks frame the crest, never crossing the caption or buttons.
        for(int i=0;i<34;i++){
            float t=Mathf.Repeat(i*.381966f+age*(.083f+.015f*(i%5)),1);
            float x=640+(i%2==0?-1:1)*(134+i*43%262+Mathf.Sin(i+t*4)*14);
            float y=match.Winner==1?48+t*216:264-t*216;
            float alpha=Mathf.Sin(t*Mathf.PI)*(.18f+.11f*(i%5))*Mathf.Clamp01(age*3);
            ResultDiamond(x,y,1.2f+i%3*.77f,new Color(rim.r,rim.g,rim.b,alpha));
        }
    }

    // A single clamped feather, shaded once. Each mirrored pinion then opens
    // around its own root. No sprites, materials or render targets per frame.
    void PrepareFinaleFeather(){
        if(finaleFeather)return;
        const int W=448,H=112;
        var pixels=new Color32[W*H];
        Color edge=new Color(.18f,.077f,.03f),amber=new Color(.78f,.39f,.075f);
        Color leaf=new Color(1,.74f,.25f),white=new Color(1,.975f,.795f);
        for(int x=0;x<W;x++){
            float u=(x+.5f)/W;
            float center=.57f+.14f*Mathf.Sin(Mathf.PI*u)-.55f*u*u;
            float radius=.395f*Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Pow(u,.77f)),.75f)*(1-.32f*u);
            float spec=Mathf.Pow(Mathf.Abs(Mathf.Cos(8*u-.1f)),13);
            for(int y=0;y<H;y++){
                float d=((y+.5f)/H-center)/radius,inside=(1-Mathf.Abs(d))*radius*H;
                if(inside<=0)continue;
                float groove=1-Mathf.Clamp01(Mathf.Abs(d+.16f)*radius*H*.52f);
                float fleck=.025f*Mathf.Sin((u*2.7f+d*.19f)*113);
                float ramp=d<-.16f?.47f+.25f*spec+.14f*u-.22f*d:
                    .15f+.32f*d+.20f*spec+.2f*u;
                Color ink=Color.Lerp(amber,white,ramp+fleck);
                ink=Color.Lerp(ink,leaf,groove);
                if(inside<5)ink=Color.Lerp(edge,d<0?white:leaf,Mathf.Clamp01((inside-1.6f)*.7f));
                if(d>-.16f&&d<-.05f)ink=Color.Lerp(ink,edge,.57f);
                ink.a=Mathf.Clamp01(inside);
                pixels[(H-1-y)*W+x]=ink;
            }
        }
        finaleFeather=new Texture2D(W,H,TextureFormat.RGBA32,true){
            name="Victory · gold leaf",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};
        finaleFeather.SetPixels32(pixels);finaleFeather.Apply(true,true);
    }

    void DrawLaurelWings(float age,float y,float spark){
        PrepareFinaleFeather();
        var original=GUI.matrix;
        var tint=GUI.color;
        try{
            for(int side=-1;side<=1;side+=2){
                // The lower vanes trail the top edge by a fraction of a beat.
                for(int i=0;i<10;i++){
                    bool cover=i>=6;
                    int vane=cover?i-6:i;
                    float t=Mathf.Clamp01((age-.035f-.035f*vane-(cover?.08f:0))/.62f);
                    if(t==0)continue;
                    float open=1-Mathf.Pow(1-t,3);
                    float sweep=Mathf.Sin(Mathf.PI*t);
                    float angle=(cover?-12+vane*11:-13+vane*8.15f)
                        +(1-open)*47-5*sweep+.72f*Mathf.Sin(age*2-vane*.13f);
                    float length=(cover?173-16*vane:322-30*vane)*(.37f+.63f*open);
                    float h=cover?53-vane*3:79-vane*5;
                    float top=y+(cover?-15:-5)+vane*(cover?9:6);
                    GUI.matrix=original*Matrix4x4.TRS(new Vector3(640+side*(cover?59:70),top,0),
                        Quaternion.Euler(0,0,angle*side),Vector3.one);
                    var rect=new Rect(side==1?0:-length,-.54f*h,length,h);
                    var uv=new Rect(side==1?0:1,0,side,1);
                    GUI.color=new Color(.07f,.03f,.012f,open*.79f);
                    GUI.DrawTextureWithTexCoords(new Rect(rect.x,rect.y+4,rect.width,rect.height),finaleFeather,uv);
                    float flare=1+.22f*sweep+.13f*spark;
                    GUI.color=cover?new Color(flare,.82f*flare,.58f*flare,open):
                        new Color(flare,flare-.032f*vane,flare-.064f*vane,open);
                    GUI.DrawTextureWithTexCoords(rect,finaleFeather,uv);
                }
            }
        }finally{GUI.matrix=original;GUI.color=tint;}
    }

    void DrawFinaleCrest(string caption,Color rim,Color light,bool won,bool lost){
        float age=FinaleAge;
        float open=1-Mathf.Pow(1-Mathf.Clamp01(age/.55f),3);
        float spark=Mathf.Sin(Mathf.Clamp01((age-.12f)/.74f)*Mathf.PI);
        float y=161-23*(1-open)+1.8f*Mathf.Sin(1.6f*age);
        float width=(won?317:298)*(.77f+.23f*open)+12*spark;
        var tint=GUI.color;
        var crest=FrontendTexture(ref resultEmblem,"victory-emblem.png");
        ResultGlow(640,y,664,401,new Color(rim.r,rim.g*.75f,rim.b*.6f,.27f+.35f*spark));
        for(int sign=-1;sign<=1;sign+=2){
            float cx=640+sign*142;
            float reach=(won?263:191)*open;
            ResultGlow(cx+sign*reach*.56f,166,reach*2.24f,2.4f,rim);
            ResultDiamond(cx+sign*reach,166,5,light);
            ResultDiamond(cx+sign*(reach+14),166,2,rim);
            if(spark>0)ResultGlow(cx+sign*reach,166,62,13,new Color(1,.88f,.53f,spark));
        }
        if(won)DrawLaurelWings(age,y,spark);
        GUI.color=won?Color.white:lost?new Color(.88f,.48f,.56f):new Color(.70f,.83f,1);
        if(crest)GUI.DrawTexture(new Rect(640-width/2,y-width/3,width,width*2/3),crest,ScaleMode.ScaleToFit);
        else DrawAtlasIcon(1,new Rect(566,y-74,148,148));
        GUI.color=tint;
        float lift=(1-open)*14;
        int size=TrialMissed?51:lost?69:78;
        var titleArea=new Rect(160,263+lift,960,98);
        var shadow=titleArea;shadow.y+=4;
        FinaleLabel(shadow,caption,size,new Color(0,0,0,.91f),true);
        FinaleLabel(titleArea,caption,size,Color.Lerp(light,FinalePaper,.48f*spark),true);
    }

    void DrawFinaleScore(Color light){
        int delta=arenaDelta.Value;
        bool gain=rankedGainAt>=0;
        float t=gain?Mathf.Clamp01((rankedClock-rankedGainAt)/.48f):1;
        float burst=Mathf.Sin(t*Mathf.PI);
        // Measure the active font, then place +star after the true text edge.
        // This leaves an optical gap even mid-animation and at non-integer DPI.
        float shift=gain?43*Mathf.SmoothStep(0,1,t*1.8f):0;
        var change=new GUIContent(delta==0?"ПТС без изменений":delta.ToString("+0;-0")+" ПТС");
        var style=new GUIStyle(heading){fontSize=delta==0?26:32,alignment=TextAnchor.MiddleCenter,
            padding=new RectOffset(),wordWrap=false,normal={textColor=FinalePaper}};
        float width=Mathf.Ceil(style.CalcSize(change).x)+4;
        var points=new Rect(640-width/2-shift,364,width,52);
        GUI.Label(points,change,style);
        EnsureArenaStar();
        var tint=GUI.color;
        if(gain&&t>0){
            float alpha=Mathf.Clamp01(t*4);
            float plus=points.xMax+17;
            float cx=plus+48,cy=390+(1-t)*16,size=31+18*burst;
            ResultGlow(cx,cy,145,100,new Color(1,.62f,.085f,burst*.72f));
            var gold=new Color(1,.87f,.47f,alpha);
            Fill(new Rect(plus,389,16,3),gold);Fill(new Rect(plus+6.5f,382.5f,3,16),gold);
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTexture(new Rect(cx-size/2,cy-size/2,size,size),arenaStar);
            GUI.color=tint;
        }
        FinaleLabel(new Rect(270,421,740,34),RankName(arenaPts)+"   ·   "+arenaPts+" ПТС",20,light);
        int filled=LitRankStars(arenaPts);
        for(int i=0;i<5;i++){
            float x=640+(i-2)*33;
            bool earned=gain&&i==filled-1;
            float fill=earned?Mathf.SmoothStep(0,1,(t-.28f)*1.7f):i<filled?1:0;
            float size=earned?25+8*burst:25;
            if(earned&&burst>0)ResultGlow(x,479,62,59,new Color(1,.73f,.19f,burst*.69f));
            GUI.color=Color.Lerp(new Color(.62f,.69f,.83f,.4f),Color.white,fill);
            GUI.DrawTexture(new Rect(x-size/2,479-size/2,size,size),arenaStar);
        }
        GUI.color=tint;
    }

    void DrawFinaleStats(string caption,Color light){
        Color own=new Color(.96f,.77f,.40f),enemy=new Color(.59f,.80f,1);
        FinaleLabel(new Rect(160,24,960,58),caption,42,light,true);
        FinaleLabel(new Rect(160,84,960,30),MatchOutcomeReason(out _),15,FinalePaper);
        ResultGlow(640,117,948,3,light);
        FinaleLabel(new Rect(205,127,326,34),ResultPlayerName(networkSlot),23,own,true);
        FinaleLabel(new Rect(749,127,326,34),ResultPlayerName(1-networkSlot),23,enemy,true);
        FinaleLabel(new Rect(197,163,342,26),RaceName,16,FinalePaper);
        FinaleLabel(new Rect(741,163,342,26),BotRaceName,16,FinalePaper);
        FinaleLabel(new Rect(528,122,224,52),series.Wins[0]+" : "+series.Wins[1],36,FinalePaper,true);
        var elapsed=TimeSpan.FromSeconds(match.Elapsed);
        FinaleLabel(new Rect(520,166,240,26),((int)elapsed.TotalMinutes).ToString("00")+":"+elapsed.Seconds.ToString("00"),16,FinalePaper);
        string summary="Убийства   "+match.TeamKills[0]+" : "+match.TeamKills[1]+"       ·       Ваши постройки   "+match.Huts.Count(h=>h.team==0);
        FinaleLabel(new Rect(216,198,848,30),summary,17,FinalePaper);
        var chart=new Rect(216,233,848,248);
        Fill(chart,new Color(.008f,.016f,.029f,.59f));
        DrawOnlineStatBars(chart);
        string next=arenaDelta.HasValue?(arenaPts>=3500?"Высший ранг":"До следующей ступени "+(100-arenaPts%100)+" ПТС"):"Результат рейтинга ещё не получен";
        FinaleLabel(new Rect(216,484,848,34),next,17,light);
    }

    void DrawFinaleActions(bool ranked,string caption,Color light){
        bool enabled=GUI.enabled;
        bool party=onlineMatch&&DuoBattle;
        bool directory=ranked||(onlineMatch&&(arenaRanked||onlineOpponentLeft)&&!party);
        bool paired=onlineMatch&&!directory&&!party;
        bool waiting=onlineMatch&&!directory&&onlineDecision;
        Rect statsArea=paired?new Rect(102,579,219,100):FinaleStats;
        Rect exitArea=paired?new Rect(963,579,202,100):FinaleExit;
        bool stats=FinaleLink(party?"duo.result.stats":"result.stats",statsArea,resultDetails?"К итогу":"Статистика",true,light);
        bool exit=FinaleLink(party?"duo.result.exit":onlineMatch?"result.exit":"result.menu",exitArea,"В меню",false,light);
        GUI.enabled=enabled&&!waiting;
        string text=waiting?"Ожидание…":party?"В комнату":directory?"К списку игр":
            series.Finished?activeChallenge!=null?"Ещё раз":"Реванш":series.Draw?"Переиграть раунд":"Следующий раунд";
        bool play=FinalePlayButton(party?"duo.result.lobby":directory?"result.menu":"result.again",text);
        bool lobby=paired&&FinaleLink("result.menu",new Rect(329,579,155,100),"В комнату",false,light);
        GUI.enabled=enabled;
        if(paired){
            string other=onlineChoices.Count==2&&networkSlot>=0&&networkSlot<2?(string)onlineChoices[1-networkSlot]:null;
            string note=other=="lobby"?"Соперник хочет вернуться в комнату  ·  подтвердите любой выбор":
                other=="rematch"?"Соперник готов продолжить":waiting?"Ожидаем решения соперника…":"Для продолжения нужно согласие обоих игроков";
            FinaleLabel(new Rect(213,549,854,30),note,16,light);
        }
        if(resultDetails){
            if(ranked)DrawFinaleStats(caption,light);
            else DrawRoundDetails(caption,light);
        }
        if(exit){
            if(onlineMatch){onlineOpponentLeft=false;NetworkReturnToMenu();}
            else MainMenu();
        }else if(stats){
            resultDetails=!resultDetails;resultScroll=Vector2.zero;
        }else if(play&&directory){
            LeaveResultForDirectory();
        }else if(onlineMatch&&(play||lobby)){
            onlineDecision=true;
            SendNetwork(new JObject{["type"]=party||lobby?"return_lobby":"next_round"});
        }else if(play){
            if(series.Finished){skipNextIntro=true;BeginOfflineVersus();}
            else if(series.Advance()){skipNextIntro=true;BeginOfflineVersus(true);}
        }
    }

    bool FinalePlayButton(string id,string text){
        bool hot=GUI.enabled&&!Application.isMobilePlatform&&FinaleGames.Contains(Event.current.mousePosition);
        NotifyUiHover(id,hot);
        var plate=new Rect(500,596,280,66);
        var tint=GUI.color;
        if(Event.current.type==EventType.Repaint){
            ResultGlow(640,629,470,134,new Color(1,.62f,.18f,hot?.4f:.18f));
            GUI.color=hot?new Color(1.16f,1.13f,1.04f):Color.white;
            if(campaignChrome)DrawAtlasBar(4,plate);else Fill(plate,AtlasPaper);
            GUI.color=tint;
            FinaleLabel(plate,text,22,new Color(.105f,.055f,.023f),true);
        }
        return FinaleClick(id,FinaleGames);
    }

    bool FinaleLink(string id,Rect area,string text,bool stats,Color light){
        bool hot=GUI.enabled&&!Application.isMobilePlatform&&area.Contains(Event.current.mousePosition);
        NotifyUiHover(id,hot);
        if(Event.current.type==EventType.Repaint){
            Color ink=hot?light:stats?FinalePaper:new Color(.85f,.84f,.81f);
            if(stats){
                float x=area.center.x-(resultDetails?59:74);
                for(int i=0;i<3;i++){
                    float h=i==0?9:i==1?18:13;
                    Fill(new Rect(x+i*6,638-h,3,h),ink);
                }
            }
            var words=area;
            if(stats)words.x+=12;
            FinaleLabel(words,text,20,ink);
            if(hot||stats){
                float size=stats?168:100;
                ResultGlow(area.center.x,650,size,hot?3:2,hot?light:AtlasGold);
            }
        }
        return FinaleClick(id,area);
    }

    bool FinaleClick(string id,Rect area){
        if(!Button(id,area,"",false,GUIStyle.none)||!GUI.enabled)return false;
        PlayUiSound(UiSfx.Click);
        return true;
    }
}
}
