using System;
using System.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // Start on the first visible frame. A cinematic may still own the screen
    // when the final snapshot arrives. The score may also arrive separately.
    float rankedBannerAt=-1,rankedGainAt=-1,rankedClock,rankedLastFrame;
    Texture2D rankedGlow;

    void BeginArenaResult(bool ranked){
        arenaRanked=ranked;
        arenaDelta=null;
        resultScroll=Vector2.zero;
        rankedBannerAt=rankedGainAt=-1;
    }

    bool ShowRankedBanner=>arenaRanked&&onlineMatch&&!DuoBattle&&page==Page.Result&&
        match!=null&&match.Finished;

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

    void DrawRankedResult(){
        var matrix=GUI.matrix;
        var tint=GUI.color;
        bool enabled=GUI.enabled;
        try{
            EnsureCampaignStyles();
            bool won=match.Winner==0,lost=match.Winner==1;
            string caption=won?"ПОБЕДА":lost?"ПОРАЖЕНИЕ":"НИЧЬЯ";
            Color rim=won?new Color(.98f,.71f,.32f):lost?new Color(.86f,.22f,.22f):new Color(.58f,.79f,.92f);
            Color light=won?new Color(1,.865f,.54f):lost?new Color(1,.655f,.555f):new Color(.86f,.93f,1);
            if(Event.current.type==EventType.Repaint){
                float now=Time.unscaledTime;
                if(rankedBannerAt<0)rankedBannerAt=rankedClock=now;
                else rankedClock+=Mathf.Min(.08f,now-rankedLastFrame);
                rankedLastFrame=now;
                if(rankedGainAt<0&&won&&arenaDelta.HasValue&&EarnedRankStar(arenaPts,arenaDelta.Value))
                    rankedGainAt=Mathf.Max(rankedClock,rankedBannerAt+.64f);
                DrawFinaleAtmosphere(rim);
                if(!resultDetails)DrawFinaleCrest(caption,rim,light);
            }
            DrawMatchReward(new Rect(250,518,780,48));

            GUI.enabled=enabled&&!NetworkBlocked&&!AccountOverlayOpen;
            // Keep the same hit targets in both views. No input during a modal.
            bool stats=FinaleLink("result.stats",FinaleStats,resultDetails?"К итогу":"Статистика",true,light);
            bool games=FinalePlayButton();
            bool exit=FinaleLink("result.exit",FinaleExit,"В меню",false,light);
            // Resolve the fixed controls before the scroll view pushes and pops
            // a GUI clip. Their control IDs and hit coordinates stay independent
            // of the amount of statistics or the scroll position.
            GUI.enabled=enabled;
            if(resultDetails)DrawFinaleStats(caption,light);
            if(games)LeaveResultForDirectory();
            else if(exit)NetworkReturnToMenu();
            else if(stats){resultDetails=!resultDetails;resultScroll=Vector2.zero;}
        }finally{
            GUI.enabled=enabled;GUI.color=tint;GUI.matrix=matrix;
        }
    }

    void DrawFinaleAtmosphere(Color rim){
        float age=rankedClock-rankedBannerAt;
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

    void DrawFinaleCrest(string caption,Color rim,Color light){
        float age=rankedClock-rankedBannerAt;
        float open=1-Mathf.Pow(1-Mathf.Clamp01(age/.55f),3);
        float spark=Mathf.Sin(Mathf.Clamp01((age-.12f)/.74f)*Mathf.PI);
        float floatY=1.8f*Mathf.Sin(1.6f*age);
        float y=164-23*(1-open)+floatY;
        float width=324*(.77f+.23f*open)+12*spark;
        var tint=GUI.color;
        var crest=FrontendTexture(ref resultEmblem,"victory-emblem.png");
        ResultGlow(640,y,548,346,new Color(rim.r,rim.g*.75f,rim.b*.6f,.27f+.35f*spark));
        for(int sign=-1;sign<=1;sign+=2){
            float cx=640+sign*159;
            float reach=193*open;
            ResultGlow(cx+sign*reach*.56f,166,reach*2.56f,2.4f,rim);
            ResultDiamond(cx+sign*16,166,5,light);
            ResultDiamond(cx+sign*28,166,2,rim);
            ResultDiamond(cx+sign*reach,166,3,rim);
            if(spark>0)ResultGlow(cx+sign*reach,166,62,13,new Color(1,.88f,.53f,spark));
        }
        GUI.color=match.Winner==0?Color.white:match.Winner==1?new Color(.88f,.48f,.56f):new Color(.70f,.83f,1);
        if(crest)GUI.DrawTexture(new Rect(640-width/2,y-width/3,width,width*2/3),crest,ScaleMode.ScaleToFit);
        else DrawAtlasIcon(1,new Rect(566,y-74,148,148));
        GUI.color=tint;
        float lift=(1-open)*14;
        int size=match.Winner==1?69:78;
        var titleArea=new Rect(180,266+lift,920,98);
        var shadow=titleArea;shadow.y+=4;
        FinaleLabel(shadow,caption,size,new Color(0,0,0,.91f),true);
        FinaleLabel(titleArea,caption,size,Color.Lerp(light,FinalePaper,.48f*spark),true);
        if(arenaDelta.HasValue)DrawFinaleScore(light);
        else FinaleLabel(new Rect(250,378,780,55),"Сервер подсчитывает ПТС…",22,FinalePaper);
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

    bool FinalePlayButton(){
        const string id="result.menu";
        bool hot=GUI.enabled&&!Application.isMobilePlatform&&FinaleGames.Contains(Event.current.mousePosition);
        NotifyUiHover(id,hot);
        var plate=new Rect(500,596,280,66);
        var tint=GUI.color;
        if(Event.current.type==EventType.Repaint){
            ResultGlow(640,629,470,134,new Color(1,.62f,.18f,hot?.4f:.18f));
            GUI.color=hot?new Color(1.16f,1.13f,1.04f):Color.white;
            if(campaignChrome)DrawAtlasBar(4,plate);else Fill(plate,AtlasPaper);
            GUI.color=tint;
            FinaleLabel(plate,"К списку игр",22,new Color(.105f,.055f,.023f),true);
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
