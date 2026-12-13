using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
// Godot aspect_picker.gd parity: an irreversible, match-scoped choice of one of the
// two race aspects at the start of every round. The simulation is frozen while the
// player chooses, the bot picks immediately, and a timeout selects the left aspect.
public sealed partial class PcGame {
    bool aspectWaiting,aspectInfoOpen;
    float aspectRemaining;
    int aspectPickBot=-1,aspectRound=1,aspectOnlinePending=-1;
    GUIStyle aspectEyebrow,aspectHeading,aspectCardTitle,aspectStyle,aspectCardStyle,aspectTimer,aspectBadgeText,aspectInfoTitle,aspectInfoText;
    GUIStyle aspectEmpty;

    void AspectBeginRound(bool enabled) {
        decreeOpened=-1;aspectOnlinePending=-1;aspectInfoOpen=false;aspectRound=series!=null?series.Round:1;
        aspectPickBot=enabled?UnityEngine.Random.Range(0,2):-1;
        aspectRemaining=30f;aspectWaiting=enabled;
        if(enabled&&match!=null)match.Aspects[1]=aspectPickBot;
        if(enabled)Debug.Log("CF_PC_ASPECT_BEGIN race="+RaceEnglish+" round="+aspectRound+" bot="+aspectPickBot);
    }
    void AspectTick(float delta) {
        if(!aspectWaiting)return;
        // In a network match the Godot server owns the countdown and the timeout pick,
        // so the client only renders the remaining seconds from its snapshots.
        if(onlineMatch)return;
        aspectRemaining=Mathf.Max(0,aspectRemaining-delta);
        if(aspectRemaining<=0f)AspectChoose(0,true);
    }
    void AspectChoose(int index,bool timeout=false) {
        if(!aspectWaiting||match==null||match.Aspects[0]>=0)return;
        if(onlineMatch) {
            if(aspectOnlinePending>=0)return;
            aspectOnlinePending=Mathf.Clamp(index,0,1);
            NetworkCommand(PcServerReplica.Aspect(aspectOnlinePending));
            Debug.Log("CF_PC_ASPECT_SENT index="+aspectOnlinePending);
            return;
        }
        match.Aspects[0]=Mathf.Clamp(index,0,1);
        if(aspectPickBot<0)aspectPickBot=UnityEngine.Random.Range(0,2);
        match.Aspects[1]=aspectPickBot;aspectWaiting=false;
        Debug.Log("CF_PC_ASPECT_PICK team=0 index="+match.Aspects[0]+" bot="+match.Aspects[1]+" left="+aspectRemaining.ToString("F1")+(timeout?" timeout":""));
    }
    bool AspectShown()=>match!=null&&page==Page.Match&&match.Aspects[0]>=0&&(match.Aspects[1]>=0||match.LastProtocol)&&!match.Finished&&AspectCount(matchRace)==2;

    void EnsureAspectStyles() {
        if(aspectEyebrow!=null)return;
        aspectEyebrow=new GUIStyle(small){fontSize=12,normal={textColor=new Color(.62f,.70f,.70f)}};
        aspectHeading=new GUIStyle(heading){fontSize=34,normal={textColor=new Color(.85f,.73f,.47f)}};
        aspectCardTitle=new GUIStyle(title){fontSize=23,alignment=TextAnchor.MiddleLeft,wordWrap=false,clipping=TextClipping.Clip};
        aspectStyle=new GUIStyle(small){fontSize=15,wordWrap=false,clipping=TextClipping.Clip,normal={textColor=new Color(.80f,.68f,.42f)}};
        aspectCardStyle=new GUIStyle(label){fontSize=14,wordWrap=true,clipping=TextClipping.Clip};
        aspectTimer=new GUIStyle(small){fontSize=14,wordWrap=true};
        aspectBadgeText=new GUIStyle(hudSmall){fontSize=13,alignment=TextAnchor.MiddleLeft,normal={textColor=new Color(.93f,.88f,.72f)}};
        aspectInfoTitle=new GUIStyle(hudSmall){fontSize=13,wordWrap=false,clipping=TextClipping.Clip,normal={textColor=new Color(.86f,.75f,.5f)}};
        aspectInfoText=new GUIStyle(hudSmall){fontSize=11,wordWrap=true,clipping=TextClipping.Clip};
        aspectEmpty=new GUIStyle(GUI.skin.button){border=new RectOffset(),padding=new RectOffset()};
        aspectEmpty.normal.background=null;aspectEmpty.hover.background=null;aspectEmpty.active.background=null;aspectEmpty.focused.background=null;
    }
    // Godot world_replica.apply_snapshot: aspects.state() is {enabled, choices, remaining}
    // in server slot order; the local side is choices[slot], the opponent 1-slot.
    void AspectOnlineApply(JObject state) {
        if(!onlineMatch||match==null)return;
        bool enabled=state!=null&&(bool?)state["enabled"]==true;
        var choices=state?["choices"] as JArray;
        if(!enabled||choices==null||choices.Count!=2){match.Aspects[0]=match.Aspects[1]=-1;aspectWaiting=false;aspectOnlinePending=-1;return;}
        int slot=Mathf.Clamp(networkSlot,0,1);
        int local=(int?)choices[slot]??-1,enemy=(int?)choices[1-slot]??-1;
        if(local<-1||local>1||enemy<-1||enemy>1)return;
        match.Aspects[0]=local;match.Aspects[1]=enemy;
        aspectRemaining=Mathf.Clamp((float?)state?["remaining"]??0f,0f,30f);
        aspectRound=series!=null?series.Round:1;
        if(!aspectWaiting&&(local<0||enemy<0))decreeOpened=-1;
        aspectWaiting=local<0||enemy<0;
        if(local>=0)aspectOnlinePending=-1;
    }
    void DrawAspectUi() {
        if(match==null)return;
        if(aspectWaiting){DrawAspectModal();return;}
        DrawPassiveAspectInfo();
    }
    static Rect CouncilAspect(int index)=>new Rect(49+index*705,122,477,486);
    static Rect CouncilAspectPick(int index)=>new Rect(125+index*705,512,325,83);
    static readonly Rect CouncilExit=new Rect(518,626,244,72);
    readonly Vector2[] decreeScroll={Vector2.zero,Vector2.zero};
    Texture2D decreePanel;
    float decreeOpened=-1;
    int decreeRace=-1,decreeRound=-1;
    void DrawAspectModal(){
        EnsureAspectStyles();EnsureCampaignStyles();
        var tint=GUI.color;var matrix=GUI.matrix;bool enabled=GUI.enabled;
        try{
            if(decreeOpened<0||decreeRace!=matchRace||decreeRound!=aspectRound){
                decreeOpened=Time.unscaledTime;decreeRace=matchRace;decreeRound=aspectRound;
                decreeScroll[0]=decreeScroll[1]=Vector2.zero;
            }
            bool accepted=match.Aspects[0]>=0,pending=!accepted&&aspectOnlinePending>=0;
            int chosen=accepted?match.Aspects[0]:aspectOnlinePending;
            int seconds=Mathf.Max(0,Mathf.CeilToInt(aspectRemaining));
            if(Event.current.type==EventType.Repaint){
                Fill(CouncilFull,new Color(.005f,.013f,.021f,.68f));
                ResultGlow(640,337,1872,1230,new Color(.007f,.010f,.019f,.88f));
                ResultGlow(640,0,2020,490,new Color(.009f,.014f,.024f,.91f));
                CouncilText(new Rect(176,16,928,60),accepted?"Аспект выбран":pending?"Выбор отправлен":"Выберите аспект",38,CouncilIvory,true);
                CouncilText(new Rect(215,76,850,31),RaceTitle(matchRace)+"   ·   Раунд "+aspectRound,18,CouncilGold);
                CouncilThread(271,70,293,CouncilGold);CouncilThread(1009,70,293,CouncilGold);
                DrawDecree(0,chosen,pending);
                DrawDecree(1,chosen,pending);
                bool urgent=seconds<=5&&chosen<0;
                var glow=urgent?CouncilRose:CouncilGold;
                ResultGlow(640,287,322,322,new Color(glow.r,glow.g*.7f,glow.b*.4f,urgent?.19f+.08f*Mathf.Sin(Time.unscaledTime*8):.105f));
                CouncilClock(287,201);
                CouncilText(new Rect(555,239,170,74),seconds.ToString(),48,glow,true);
                CouncilText(new Rect(590,309,100,28),"сек.",17,CouncilSoft);
                if(chosen<0){
                    CouncilText(new Rect(531,388,218,33),"Автовыбор",19,CouncilGold,true);
                    CouncilText(new Rect(532,424,216,70),AspectField(matchRace,0,"title"),18,CouncilIvory,false,true);
                    CouncilThread(640,512,128,CouncilGold);
                    CouncilText(new Rect(538,529,204,64),"Один выбор\nна весь раунд",16,CouncilSoft,false,true);
                }else{
                    CouncilText(new Rect(531,389,218,83),accepted?"Ждём соперника":"Ждём подтверждения",19,CouncilIvory,true,true);
                }
            }
            GUI.enabled=enabled&&page==Page.Match&&!NetworkBlocked&&!AccountOverlayOpen;
            bool exit=CouncilLink("aspect.exit",CouncilExit,"Выйти в меню");
            int selected=-1;
            bool interactive=GUI.enabled;
            for(int i=0;i<2;i++){
                var body=DecreeBody(i);
                string detail=AspectField(matchRace,i,"description");
                var style=DecreeDescriptionStyle(detail,body);
                bool scroll=style.CalcHeight(new GUIContent(detail),body.width)>body.height-3;
                // The whole card accepts a tap unless a long description needs a scroll gesture.
                GUI.enabled=interactive&&chosen<0;
                if(CouncilTap("aspect.choose"+i,scroll?CouncilAspectPick(i):CouncilAspect(i)))selected=i;
                GUI.enabled=interactive;
                if(scroll)DrawRaceDescription(body,detail,style,ref decreeScroll[i]);
                else GUI.Label(body,detail,style);
            }
            if(exit)page=Page.Leave;
            else if(selected>=0)AspectChoose(selected);
        }finally{GUI.enabled=enabled;GUI.matrix=matrix;GUI.color=tint;}
    }
    static Rect DecreeBody(int i)=>new Rect(82+i*705,356,411,154);
    GUIStyle DecreeDescriptionStyle(string text,Rect body){
        int size=17;var ink=new Color(.86f,.884f,.875f);
        var style=CouncilStyle(size,ink,false,true,TextAnchor.UpperLeft);
        var content=new GUIContent(text);
        while(style.fontSize>15&&style.CalcHeight(content,body.width)>body.height-3)
            style=CouncilStyle(--size,ink,false,true,TextAnchor.UpperLeft);
        return style;
    }
    Texture2D DecreePaper(){
        if(decreePanel)return decreePanel;
        const int size=256;
        var pixels=new Color32[size*size];
        // Faceted pennants, using a single small mask shared by both sides.
        for(int i=0;i<pixels.Length;i++){
            float x=i%size,y=i/size;
            float edge=Mathf.Min(Mathf.Min(x,size-1-x),Mathf.Min(y,size-1-y));
            edge=Mathf.Min(edge,(Mathf.Min(x,size-1-x)+Mathf.Min(y,size-1-y)-15)*.7071f);
            float light=.034f+.019f*y/size;
            float alpha=Mathf.Clamp01(edge+1);
            float glow=Mathf.Exp(-Mathf.Max(0,edge)*.28f);
            float border=edge<.9f?.27f:0;
            pixels[i]=new Color(light+.044f*glow+border,light+.019f+.041f*glow+border*.80f,light+.035f+.029f*glow+border*.50f,.948f*alpha);
        }
        decreePanel=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Council pennant",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        decreePanel.SetPixels32(pixels);decreePanel.Apply(false,true);return decreePanel;
    }
    void DrawDecree(int i,int chosen,bool pending){
        var r=CouncilAspect(i);var hit=CouncilAspectPick(i);
        float cx=r.center.x;
        bool active=chosen==i,hot=chosen<0&&CouncilHot(r);
        Color edge=i==0?CouncilGold:CouncilJade;
        var tint=GUI.color;
        float age=Time.unscaledTime-decreeOpened;
        float pulse=.57f+.23f*Mathf.Sin(age*1.95f+i*.45f);
        if(active||hot)ResultGlow(cx,r.center.y,784,767,new Color(edge.r,edge.g,edge.b,active?.30f:.18f));
        GUI.DrawTexture(r,DecreePaper());
        ResultGlow(cx,r.y+106,455,287,new Color(edge.r,edge.g,edge.b,.10f+pulse*.07f));
        var icon=AspectIcon(matchRace,i);
        float d=99+12*(1-Mathf.SmoothStep(0,1,age/.41f));
        var art=new Rect(cx-d/2,201-d/2,d,d);
        ResultGlow(cx,202,210,193,new Color(edge.r,edge.g,edge.b,.27f));
        CouncilThread(cx-115,202,151,edge);CouncilThread(cx+115,202,151,edge);
        GUI.color=chosen<0||active?Color.white:new Color(.74f,.74f,.74f,.86f);
        if(icon)GUI.DrawTexture(art,icon,ScaleMode.ScaleToFit);
        else if(RaceEmblem(matchRace))GUI.DrawTexture(art,RaceEmblem(matchRace),ScaleMode.ScaleToFit);
        GUI.color=tint;
        Border(art,edge,1);
        CouncilText(new Rect(r.x+15,263,r.width-30,45),AspectField(matchRace,i,"title"),26,CouncilIvory,true);
        CouncilText(new Rect(r.x+20,309,r.width-40,33),AspectField(matchRace,i,"style"),18,edge);
        string labelText=active?pending?"Выбор отправлен":"Аспект выбран":chosen>=0?"Выбор закрыт":"Выбрать";
        var plate=new Rect(hit.x+46,hit.y+12,hit.width-92,hit.height-24);
        if(chosen<0||active){
            ResultGlow(cx,hit.center.y,401,124,new Color(edge.r,edge.g,edge.b,hot||active?.30f:.15f));
            if(campaignChrome)DrawAtlasBar(3,plate);else Fill(plate,CouncilDark);
        }
        CouncilText(plate,labelText,20,chosen<0?hot?CouncilIvory:edge:active?CouncilGold:CouncilSoft,true);
    }
}
}
