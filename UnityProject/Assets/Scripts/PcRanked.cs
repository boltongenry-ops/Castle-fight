using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    bool arenaOpen,arenaSupported,arenaRanked,arenaRandom;
    int arenaPts=1000,arenaHover=-1;
    int? arenaDelta;
    float arenaCurtain=-10,arenaFound=-10;
    Texture2D arenaDial,arenaShade;
    void ArenaAtmosphere(Rect area,bool waiting){
        if(Event.current.type!=EventType.Repaint)return;
        float t=Time.unscaledTime;
        var old=GUI.color;
        if(campaignCards){
            GUI.color=new Color(.69f,.56f,.42f,waiting?.69f:.37f);
            GUI.DrawTextureWithTexCoords(area,campaignCards,new Rect(.012f,.28f+.026f*Mathf.Sin(.24f*t),.304f,.45f));
        }
        GUI.color=old;
        if(!arenaShade){
            arenaShade=new Texture2D(256,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<256;i++){
                float dark=.22f+.72f*Mathf.Pow(Mathf.Sin(Mathf.PI*i/255),2);
                arenaShade.SetPixel(i,0,new Color(.015f,.025f,.034f,dark));
            }
            arenaShade.Apply(false,true);
        }
        GUI.DrawTexture(area,arenaShade);
        DrawMenuEmbers();
        for(int i=0;i<94;i++){
            float y=Mathf.Repeat(i*61.47f+t*(14+i%41),636);
            float x=Mathf.Repeat(i*417.83f+Mathf.Sin(i+t*.83f)*33,1170);
            float w=i%4+1;
            var center=new Vector2(54+x,670-y);
            var matrix=GUI.matrix;GUIUtility.RotateAroundPivot(t*62f+i*28f,center);
            Fill(new Rect(center.x,center.y,w,w*1.72f),i%4==0?new Color(.98f,.48f,.12f,.8f*Mathf.Sin(y*.0049f)):new Color(.008f,.009f,.012f,.88f));
            GUI.matrix=matrix;
        }
    }
    void ArenaClock(float center,float size,bool rotate){
        if(Event.current.type!=EventType.Repaint)return;
        if(!arenaDial){
            const int n=384;
            arenaDial=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var colors=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float a=x-191.5f,b=y-191.5f,r=Mathf.Sqrt(a*a+b*b),theta=Mathf.Atan2(b,a);
                float notch=Mathf.Repeat(theta/Mathf.PI*60+.5f,1)-.5f;
                float alpha=.69f*Mathf.Exp(-Mathf.Abs(r-148)*.093f)+.28f*Mathf.Exp(-r*.014f);
                if(Mathf.Abs(r-148)<2||Mathf.Abs(r-122)<1.2f||r>128&&r<142&&Mathf.Abs(notch)<.084f)alpha=1;
                float pulse=Mathf.Pow(Mathf.Max(0,Mathf.Cos(theta*2)),32);
                colors[y*n+x]=new Color(1,.63f+.31f*pulse,.21f+.58f*pulse,alpha*(.6f+.4f*pulse));
            }
            arenaDial.SetPixels32(colors);arenaDial.Apply(false,true);
        }
        var matrix=GUI.matrix;
        if(rotate)GUIUtility.RotateAroundPivot(Time.unscaledTime*62,new Vector2(640,center));
        GUI.DrawTexture(new Rect(640-size/2,center-size/2,size,size),arenaDial);
        GUI.matrix=matrix;
    }
    void ArenaWipe(){
        float t=(Time.unscaledTime-arenaCurtain)/.94f;
        if(t<0||t>=1||Event.current.type!=EventType.Repaint)return;
        for(int i=0;i<64;i++){
            float a=Mathf.Clamp01(1.47f*t-i*.007f);
            float h=690*(1-Mathf.SmoothStep(0,1,a));
            float x=26+19.2f*i;
            Fill(new Rect(x,18,19.5f,h),new Color(.012f,.014f,.017f));
            Fill(new Rect(x,18+h,19.5f,2),new Color(.91f,.38f,.12f,1-a));
            for(int j=0;j<3;j++){
                float s=Mathf.Repeat(i*.61f+j*.347f+t*1.5f,1);
                Fill(new Rect(x+10*s,18+h+72*s,7,10),new Color(0,0,0,(1-s)*(1-t)));
            }
        }
    }
    JObject arena;
    float arenaAt,arenaLastRender;
    readonly LegendStage[] podiums=new LegendStage[2];
    readonly int[] podiumRace={-1,-1};
    readonly AudioClip[] fanfares=new AudioClip[6];
    AudioSource arenaAudio;
    string ArenaPhase=>(string)arena?["phase"]??"idle";
    bool ArenaQueue=>arenaOpen&&ArenaPhase=="queue";
    bool ArenaDraft=>arenaOpen&&ArenaPhase is "ban" or "pick" or "reveal";
    bool ArenaModal=>arenaOpen&&ArenaPhase=="found";
    bool ArenaBusy=>RankedSearchActive||ArenaDraft||ArenaModal;
    static readonly string[] Divisions={"Рекрут","Оруженосец","Страж","Рыцарь","Барон","Маршал","Властелин","Бессмертный"};
    static int Division(int pts)=>Mathf.Clamp(pts/500,0,Divisions.Length-1);
    static string RankName(int pts)=>Divisions[Division(pts)]+(pts>=3500?"":"  "+new[]{"I","II","III","IV","V"}[(pts/100)%5]);
    Texture2D arenaStar;
    static int RankStep(int pts)=>Mathf.Clamp(pts,0,3500)/100;
    static int LitRankStars(int pts)=>pts>=3500?5:RankStep(pts)%5+1;
    void EnsureArenaStar(){
        if(!arenaStar){
            const int n=80;
            arenaStar=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            for(int i=0;i<n*n;i++){
                float a=i%n-39.5f,b=i/n-39.5f;
                float sector=Mathf.PI*.4f;
                float t=Mathf.Abs(Mathf.Repeat(Mathf.Atan2(a,b)+sector*.5f,sector)-sector*.5f);
                float edge=39f/(Mathf.Cos(t)+2.96f*Mathf.Sin(t));
                pixels[i]=new Color(1,.74f+.22f*b/40,.28f+.24f*b/40,Mathf.Clamp01(edge-Mathf.Sqrt(a*a+b*b)));
            }
            arenaStar.SetPixels32(pixels);arenaStar.Apply(false,true);
        }
    }
    void RankStars(float x,float y,int pts){
        EnsureArenaStar();
        var prev=GUI.color;
        int filled=LitRankStars(pts);
        for(int i=0;i<5;i++){
            GUI.color=i<filled?Color.white:new Color(.65f,.73f,.84f,.36f);
            GUI.DrawTexture(new Rect(x+34*i,y,25,25),arenaStar);
        }
        GUI.color=prev;
    }
    void ArenaSend(string action,int race=-1){
        SendNetwork(new JObject{["type"]="arena",["action"]=action,["key"]=(string)arena?["key"],
            ["mode"]=arenaRandom?"random":"fixed",["race"]=race>=0?networkRaceNames[race]:""});
    }
    void ArenaScore(JObject packet){
        // One settlement per ranked room. Replayed snapshots cannot restart the reveal.
        if(!arenaRanked||arenaDelta.HasValue||packet?["pts"]?.Type!=JTokenType.Integer||
           packet["delta"]?.Type!=JTokenType.Integer)return;
        int points=(int)packet["pts"],change=(int)packet["delta"];
        if(points<0||change>points)return;
        arenaPts=points;arenaDelta=change;
    }
    void ReceiveArena(JObject packet){
        if(!arenaOpen){
            if(page==Page.Profile&&!hasProfileHistory&&legacyHallRequest!=null&&legacyHallRequest==AccountMedalOwner&&(string)packet["phase"]=="idle"){
                legacyHallPoints=(int?)packet["pts"];legacyHallRequest=null;
            }
            return;
        }
        string prev=ArenaPhase;int turn=(int?)arena?["turn"]??-1;
        arena=packet;arenaAt=Time.unscaledTime;arenaPts=(int?)packet["pts"]??arenaPts;
        ApplyRankedUpdate(prev,packet);
        if(!arenaOpen)return;
        if(prev=="found"&&ArenaPhase=="ban"){
            arenaCurtain=Time.unscaledTime;
            if(confirmDisplay)RevertDisplay();
            CloseAccountKeyboard();CloseAccountOverlay();Avatars.open=false;
            purchaseConfirm=null;storeReveal=null;showStickerPicker=showNetworkProfile=showVoicePanel=false;
            showUpdatePanel=networkEndpointOpen=showNetworkRacePicker=false;
            CloseRaceGallery();CloseGuide();EndChallenge();OpenSocialTab(0);networkChooser=false;page=Page.Network;
        }
        if(prev!="found"&&ArenaPhase=="found"){
            arenaFound=Time.unscaledTime;CloseAccountKeyboard();
        }
        if(prev!=ArenaPhase||turn!=((int?)packet["turn"]??-1)){
            arenaHover=-1;
            ArenaSound(ArenaPhase switch {"found"=>1,"ban"=>2,"pick"=>3,"reveal"=>4,"queue"=>0,_=>5});
        }
    }
    void ArenaSound(int id){
        if(options.volume<=0)return;
        if(!arenaAudio){arenaAudio=gameObject.AddComponent<AudioSource>();arenaAudio.playOnAwake=false;arenaAudio.spatialBlend=0;}
        if(!fanfares[id]){
            const int hz=24000;
            float[] notes=id switch {1=>new[]{196f,294,392,587.33f},2=>new[]{164.81f,110},3=>new[]{293.66f,440},4=>new[]{146.83f,220,293.66f,369.99f,440,587.33f},5=>new[]{220f},_=>new[]{196f,246.94f}};
            var samples=new float[(int)((.96f+notes.Length*.116f)*hz)];
            for(int i=0;i<samples.Length;i++){
                float t=i/(float)hz,v=0;
                for(int n=0;n<notes.Length;n++){
                    float a=t-n*.116f;if(a<0)break;
                    float p=6.283185f*notes[n]*a;
                    v+=Mathf.Min(1,a*90)*Mathf.Exp(-4.6f*a)*(.32f*Mathf.Sin(p)+.13f*Mathf.Sin(p*2.003f)+.05f*Mathf.Sin(p*3.94f));
                }
                samples[i]=Mathf.Clamp(v+Mathf.Sin(370*t+17*(1-Mathf.Exp(-38*t)))*Mathf.Exp(-11*t)*.46f,-1,1)*Mathf.Min(1,(samples.Length-i)/500f);
            }
            fanfares[id]=AudioClip.Create("Arena "+id,samples.Length,1,hz,false);
            fanfares[id].SetData(samples,0);
        }
        arenaAudio.PlayOneShot(fanfares[id],.68f);
    }
    void CloseArena(){
        arena=null;arenaOpen=false;arenaHover=-1;ResetRankedSession();
        for(int i=0;i<2;i++){podiums[i]?.Dispose();podiums[i]=null;podiumRace[i]=-1;}
    }
    void DisposeArena(){CloseArena();ReleaseRankedArt();if(rankedGlow)Destroy(rankedGlow);if(arenaStar)Destroy(arenaStar);if(arenaDial)Destroy(arenaDial);if(arenaShade)Destroy(arenaShade);foreach(var clip in fanfares)if(clip)Destroy(clip);}
    int ArenaRace(int slot){
        var picks=arena?["picks"] as JArray;
        if(picks!=null&&slot<picks.Count)return Array.IndexOf(networkRaceNames,(string)picks[slot]);
        return slot==((int?)arena?["turn"]??-1)?arenaHover:-1;
    }
    void UpdateArena(){
        UpdateRankedHall();
        if(!arenaOpen||!ArenaDraft)return;
        float now=Time.unscaledTime;if(now-arenaLastRender<1f/30)return;
        arenaLastRender=now;
        for(int i=0;i<2;i++){
            int race=ArenaRace(i);
            if(race<0&&(ArenaPhase=="ban"||ArenaPhase=="pick"))race=i==0?0:1;
            if(podiumRace[i]!=race){
                podiums[i]?.Dispose();podiums[i]=null;podiumRace[i]=race;
                if(race<0||race>=GalleryHeroes.Length)continue;
                try{
                    GameObject hero=null;
                    if(race==BlackHand.Race){
                        var task=BlackHandArt.PrepareCaptain(HdModels.Asset<Shader>("reforged-shader"));
                        if(!task.IsCompleted){podiumRace[i]=-1;continue;}
                        if(!task.IsFaulted)hero=BlackHandArt.Fighter(2,0,true);
                    }else if(race==PepeContent.Race){
                        var pack=Pack(race);
                        if(!pack)pack=PepeContent.Load<PcRacePack>(PepeContent.Pack);
                        if(pack)hero=pack.units.FirstOrDefault(x=>x&&x.GetComponent<PcModel>()?.raw==GalleryHeroes[race]);
                    }else if(HdModels.Active)hero=HdModels.Model(GalleryHeroes[race],0);
                    if(!hero)hero=MenuBuilder(race);
                    if(hero){
                        podiums[i]=new LegendStage(race,hero,false,GalleryShader(),Application.isMobilePlatform?624:896,booth:i+1);
                        RepairHydraUv(podiums[i].actor);
                        podiums[i].camera.enabled=false;
                    }
                }catch(Exception e){Debug.LogWarning("CF_ARENA_MODEL "+e.Message);}
            }
            var stage=podiums[i];if(stage==null)continue;
            stage.Studio(now+i*2,0,ArenaPhase=="reveal"?now-arenaAt:-1);
            stage.camera.Render();
        }
    }
    void ArenaText(Rect rect,string caption,int size,Color color){
        var style=new GUIStyle(heading){alignment=TextAnchor.MiddleCenter,fontSize=size,normal={textColor=color},richText=false};
        GUI.Label(rect,FitAtlasLabel(caption,rect.width-4,style),style);
    }
    void DrawArena(){
        EnsureCampaignStyles();
        DrawArenaPage();
        ArenaWipe();
    }
    void DrawArenaPage(){
        string phase=ArenaPhase;
        float age=Time.unscaledTime-arenaAt;
        bool found=phase=="found",show=phase=="reveal";
        int slot=(int?)arena?["slot"]??0,turn=(int?)arena?["turn"]??-1;
        int left=Mathf.CeilToInt(Mathf.Max(0,((float?)arena?["left"]??0)-age));
        var gold=AtlasGold;var ivory=AtlasIvory;
        var coal=new Color(.025f,.035f,.043f);
        if(!found){
            Fill(new Rect(30,22,1220,676),coal);
            ArenaAtmosphere(new Rect(30,22,1220,676),false);
            DrawAtlasIcon(1,new Rect(58,41,43,43));
            ArenaText(new Rect(108,40,162,43),arenaPts+" ПТС",23,gold);
            ArenaText(new Rect(340,40,600,43),"РЕЙТИНГОВАЯ АРЕНА   ·   1 × 1",24,gold);
            Accent(52,97,1176);
        }
        if(found){DrawRankedFound(slot,left);return;}
        string title=show?"В бой":(turn==slot?"Ваш ход":"Ход соперника")+(phase=="ban"?"   ·   Запрет расы":"   ·   Выбор расы");
        ArenaText(new Rect(190,108,900,44),title+"    "+left+" с",29,ivory);
        for(int i=0;i<2;i++){
            float x=64+i*608+(i==0?-1:1)*(show?54:15)*(1-Mathf.SmoothStep(0,1,age/.48f));
            var panel=new Rect(x,164,544,show?410:224);
            Fill(panel,new Color(.046f,.06f,.068f,.95f));
            int race=ArenaRace(i);
            if(podiums[i]!=null){
                float h=panel.height-34,w=h*16/7;
                float visible=Mathf.Min(1,panel.width/w);
                float aspect=Mathf.Min(1,w/panel.width);
                GUI.DrawTextureWithTexCoords(new Rect(x,166,panel.width,h),podiums[i].frame,new Rect(.5f-visible/2,.5f-aspect/2,visible,aspect),false);
            }else DrawAtlasIcon(1,new Rect(x+235,panel.center.y-54,74,74));
            Border(panel,i==turn?gold:AtlasEdge,2);
            ArenaText(new Rect(x+8,panel.yMax-35,528,33),(string)arena["names"][i]+(slot==i?" (вы)":"")+"   ·   "+RankName((int)arena["scores"][i])+"   ·   "+arena["scores"][i]+" ПТС",18,ivory);
            ArenaText(new Rect(x,panel.yMax+2,544,38),race>=0?RaceTitle(race):i<arena["bans"].Count()?"Запрет  ·  "+RaceTitle(Array.IndexOf(networkRaceNames,(string)arena["bans"][i])):"Ожидание",18,gold);
        }
        ArenaText(new Rect(603,show?331:240,74,66),"VS",30,gold);
        if(show){
            float progress=Mathf.Clamp01(1-(((float?)arena["left"]??4)-age)/4);
            Fill(new Rect(260,656,760,3),AtlasEdge);
            Fill(new Rect(260,656,760*progress,3),gold);
            return;
        }
        var blocked=arena["bans"].Values<string>().Concat(arena["picks"].Values<string>()).ToArray();
        for(int i=0;i<AllRaceUnity.Length;i++){
            int race=AllRaceUnity[i];
            var r=new Rect(120+i%9*117,439+i/9*77,104,70);
            bool locked=blocked.Contains(networkRaceNames[race])||!NetworkRaceAvailable(race);
            AtlasTile(r,arenaHover==race,!locked&&r.Contains(Event.current.mousePosition));
            var icon=RaceEmblemAt(i);
            if(icon)GUI.DrawTexture(new Rect(r.center.x-28,r.y+7,56,56),icon,ScaleMode.ScaleToFit);
            if(locked){Fill(r,new Color(.04f,0,0,.72f));ArenaText(r,"×",36,new Color(1,.38f,.24f));}
            else if(turn==slot&&Button("arena.race."+race,r,"",false,GUIStyle.none)){arenaHover=race;ArenaSound(0);}
        }
        if(turn==slot&&arenaHover>=0){
            if(AtlasButton("arena.lock",new Rect(356,606,568,56),(phase=="ban"?"Запретить  ·  ":"Выбрать  ·  ")+RaceTitle(arenaHover),true))ArenaSend(phase,arenaHover);
        }else ArenaText(new Rect(120,606,1040,54),turn==slot?"Нажмите на герб расы":"Соперник выбирает расу…",20,ivory);
    }
}
}
