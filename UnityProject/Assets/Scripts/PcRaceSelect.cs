using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
// Battle setup: keep the selection visible, edit the rules in one sheet.
// Race names, tags and lore are copied from the Godot menu_style.gd tables.
public sealed partial class PcGame {
    static readonly string[] AllRaceIds={"chaos","elf","corrupted","human","orc","naga","northern","nightelf","undead","mechanical","nature","elementals","builder","nerubian","pandaren","centaur","pepe","blackhand"};
    static readonly string[] AllRaceTags={"Демоны · разрушение","Стрелки · чародеи","Скверна · проклятия","Пехота · артиллерия","Воины · шаманы","Глубины · морская магия","Лёд · северные воины","Охотницы · лунная магия","Некромантия · нежить","Машины · взрывчатка","Друиды · лесные создания","Четыре стихии","Случайные линии всех рас","Паутина · панцирь · яд","Выдержка · настои · три духа","Разгон · пески · поддержка","Ряска · щиты · засада","Пехота · проклятия · осада"};
    static readonly string[] AllRaceLore={
        "Демоны, огонь и разрушительная магия Хаоса.",
        "Стрелки, чародеи и древнее мастерство эльфов.",
        "Порождения скверны и тёмные заклинания.",
        "Пехота, рыцари, артиллерия и небесные грифоны.",
        "Сила воинов, шаманская магия и крылатые виверны.",
        "Воины глубин и магия морских ведьм.",
        "Северные воины и сковывающая сила льда.",
        "Лунная магия, охотницы и хранители леса.",
        "Армии мёртвых, некромантия и проклятия.",
        "Механизмы, взрывчатка и военные изобретения.",
        "Лесные создания, друиды и сила живой природы.",
        "Стихии камня, пламени, воздуха и воды.",
        "Каждый раунд — случайная смесь рас: по одной линии каждого тира, особые здания, башня и легендарная постройка. Набор сохраняется до конца раунда.",
        "Панцирный передний ряд, паутина против летунов и разъедающий яд. Хранители лечат рой, матриарх укрепляет строй.",
        "Выдержка, очищающие настои и хмельная магия. Монахи поддерживают передний ряд, а три духа меняют ход сражения.",
        "Лагеря автоматически выпускают кентавров. После разгона они усиливают первый удар, змеи ветра бьют молниями с неба, тотемы замедляют врагов, барабанщицы поддерживают армию, а обоз лечит раненых. Модели: Maximal, Ujimasa Hojo, Mephestrial и Filip95; иконки: Villagerino.",
        "Латники прикрывают передовую, лучники сдерживают вражеский воздух. Стрекозы отравляют врагов, катапульты пробивают броню построек, знахари лечат и очищают бойцов.","Легионеры и капитаны держат строй, лучники пробивают ряды, рыцари вскрывают передовую, пепельные гидры господствуют в небе, клирики лечат союзников, а кузня выпускает осадных големов."};
    // Unity race index (0 humans, 1 orcs, 2 naga, 3 nature) where the race is staged.
    static readonly int[] AllRaceUnity={4,11,8,0,1,2,5,10,7,6,3,9,12,13,14,15,PepeContent.Race,BlackHand.Race};
    static readonly string[] AllRaceNames=AllRaceUnity.Select(race=>FactionDisplay.Races[race]).ToArray();
    int matchMode;bool aspectsOn;Vector2 raceLoreScroll;
    bool choosingBotRace;
    (int race,bool list,bool enemy) raceLoreView=(-1,false,false);
    const float RaceGridNameHeight=48, RaceGridTagHeight=22;
    const float RaceGridCardWidth=(816f-2*8)/3, RaceGridLabelWidth=RaceGridCardWidth-84;
    static readonly Rect RaceListHeading=new Rect(883,337,353,62);
    readonly JArray[] raceAspects=new JArray[MobileContent.RaceResources.Length];
    readonly Dictionary<string,Texture2D> raceEmblemCache=new Dictionary<string,Texture2D>();
    readonly Dictionary<string,Texture2D> aspectIconCache=new Dictionary<string,Texture2D>();
    GUIStyle raceCardStyle,raceNameStyle,raceNameLocked,raceTagStyle,raceTitleStyle,raceSetupTitleStyle;

    int RequiredWins=>roundsChoice/2+1;
    bool RaceStaged(int race)=>race>=0&&race<MobileContent.RaceResources.Length&&(race!=PepeContent.Race||PepeContent.Available);
    int RaceOfUnity(int unity)=>Array.IndexOf(AllRaceUnity,unity);

    JArray AspectOptions(int race) {
        if(race<0||race>=raceAspects.Length)return null;
        if(raceAspects[race]!=null)return raceAspects[race];
        try {
            string text=RaceCatalog(race);
            var data=text==null?null:JObject.Parse(text);
            raceAspects[race]=(JArray)(data?["aspects"]??new JArray());
            if(race==PepeContent.Race&&data?["abilities"]?["PWet"]!=null)
                AuthoredRaceBalance.ApplyPepeAspects(raceAspects[race]);
        } catch(Exception error) {Debug.LogWarning("Aspect catalog: "+error.Message);raceAspects[race]=new JArray();}
        return raceAspects[race];
    }
    int AspectCount(int race)=>AspectOptions(race)?.Count??0;
    string AspectField(int race,int index,string field){
        if(index<0||index>=AspectCount(race))return "";
        var aspect=AspectOptions(race)[index];
        return FactionDisplay.Name((string)aspect[field])??"";
    }
    string AspectId(int race,int index)=>AspectField(race,index,"id");
    Texture2D AspectIcon(int race,int index) {
        string id=AspectId(race,index);if(string.IsNullOrEmpty(id))return null;
        var authored=AuthoredAspectArt.Icon(id);
        if(authored)return authored;
        if(race==BlackHand.Race&&index>=0&&index<2)return BlackHandUi.Aspect(index);
        if(race==13){
            var nerub=NerubIcon("Aspect-"+id);
            if(nerub)return nerub;
        }
        var hd=HdModels.Icon(ReforgedModelPack.IconAddress("Aspect-"+id));
        if(hd)return hd;
        if(!aspectIconCache.TryGetValue(id,out var texture)){texture=ContentResources.Load<Texture2D>("Aspect-"+id);aspectIconCache[id]=texture;}
        return texture;
    }
    Texture2D RaceEmblemAt(int godot) {
        if(godot<0||godot>=AllRaceIds.Length)return null;
        string id=AllRaceIds[godot];
        var crest=AuthoredIcon("FactionEmblems",id,"FactionEmblem-");
        if(crest)return crest;
        if(AllRaceUnity[godot]==BlackHand.Race)return BlackHandUi.Emblem();
        if(!raceEmblemCache.TryGetValue(id,out var texture)){texture=ContentResources.Load<Texture2D>("RaceIcon-"+id);raceEmblemCache[id]=texture;}
        return texture;
    }
    Texture2D RaceEmblem(int race) {
        int godot=race>=0&&race<MobileContent.RaceResources.Length?RaceOfUnity(race):-1;
        return RaceEmblemAt(godot);
    }
    Texture2D RaceEmblem(string id)=>RaceEmblemAt(Array.IndexOf(AllRaceIds,id));
    string RaceTitle(int race){int godot=race>=0&&race<MobileContent.RaceResources.Length?RaceOfUnity(race):-1;return godot<0?"Раса":AllRaceNames[godot];}

    void LoadMatchRules() {
        if(testing)return;
        raceChoice=Mathf.Clamp(PlayerPrefs.GetInt("cf-race",raceChoice),0,MobileContent.RaceResources.Length-1);
        botRaceChoice=Mathf.Clamp(PlayerPrefs.GetInt("cf-bot-race",botRaceChoice),-1,MobileContent.RaceResources.Length-1);
        matchMode=Mathf.Clamp(PlayerPrefs.GetInt("cf-match-mode",0),0,3);
        aspectsOn=PlayerPrefs.GetInt("cf-aspects",0)==1;
        roundsChoice=PlayerPrefs.GetInt("cf-rounds",1);
        if(roundsChoice!=1&&roundsChoice!=3&&roundsChoice!=5&&roundsChoice!=7)roundsChoice=1;
        startGold=PlayerPrefs.GetInt("cf-gold",250);if(startGold!=250&&startGold!=500&&startGold!=1000)startGold=250;
        difficulty=Mathf.Clamp(PlayerPrefs.GetInt("cf-difficulty",1),0,2);
    }
    void SaveMatchRules() {
        if(testing)return;
        PlayerPrefs.SetInt("cf-race",raceChoice);PlayerPrefs.SetInt("cf-bot-race",botRaceChoice);
        PlayerPrefs.SetInt("cf-match-mode",matchMode);PlayerPrefs.SetInt("cf-aspects",aspectsOn?1:0);
        PlayerPrefs.SetInt("cf-rounds",roundsChoice);PlayerPrefs.SetInt("cf-gold",startGold);
        PlayerPrefs.SetInt("cf-difficulty",difficulty);PlayerPrefs.Save();
    }
    int RandomStagedRace(int avoid) {
        var pool=Enumerable.Range(0,MobileContent.RaceResources.Length).Where(r=>RaceStaged(r)&&r!=12&&r!=avoid).ToArray();
        if(pool.Length==0)pool=Enumerable.Range(0,MobileContent.RaceResources.Length).Where(r=>RaceStaged(r)&&r!=12).ToArray();
        return pool.Length==0?0:pool[UnityEngine.Random.Range(0,pool.Length)];
    }

    void EnsureRaceStyles() {
        if(raceCardStyle!=null)return;
        var blank=new GUIStyle(GUI.skin.button){font=label.font,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(0,0,0,0),border=new RectOffset(),clipping=TextClipping.Clip};
        blank.normal.background=null;blank.hover.background=null;blank.active.background=null;blank.focused.background=null;
        raceCardStyle=blank;
        raceNameStyle=new GUIStyle(label){fontSize=15,wordWrap=true,clipping=TextClipping.Clip,alignment=TextAnchor.MiddleLeft,normal={textColor=new Color(.93f,.91f,.84f)}};
        raceNameLocked=new GUIStyle(raceNameStyle){normal={textColor=new Color(.55f,.58f,.56f)}};
        raceTagStyle=new GUIStyle(small){fontSize=12,padding=new RectOffset(),alignment=TextAnchor.MiddleLeft,wordWrap=false,clipping=TextClipping.Clip,normal={textColor=new Color(.66f,.74f,.71f)}};
        raceTitleStyle=new GUIStyle(label){fontSize=22,fontStyle=FontStyle.Bold,wordWrap=true,clipping=TextClipping.Clip,normal={textColor=new Color(.85f,.73f,.47f)}};
        raceSetupTitleStyle=new GUIStyle(raceTitleStyle){fontSize=20,alignment=TextAnchor.MiddleCenter,padding=new RectOffset()};
    }

    // War council and aspect selection share the same safe 1280 x 720 canvas.
    // The backdrop bleeds past the safe area. Input and text never do.
    bool councilRules;
    static readonly Color CouncilDark=new Color(.013f,.024f,.037f);
    static readonly Color CouncilGold=new Color(1,.824f,.475f);
    static readonly Color CouncilIvory=new Color(1,.949f,.814f);
    static readonly Color CouncilSoft=new Color(.781f,.819f,.806f);
    static readonly Color CouncilJade=new Color(.48f,.891f,.849f);
    static readonly string[] CouncilModes={"Выбор рас","Случайные расы","Зеркальная битва","Полигон"};
    static readonly string[] CouncilLevels={"Спокойный","Обычный","Активный"};
    static readonly string[] CouncilRules={"Классика","Аспекты"};
    static readonly string[] CouncilRounds={"1","3","5","7"};
    static readonly string[] CouncilGoldValues={"250","500","1 000"};
    static readonly Rect CouncilRulesHit=new Rect(82,596,756,92);
    static readonly Rect CouncilStart=new Rect(876,597,318,90);
    static readonly Rect CouncilLayout=new Rect(1007,11,240,68);
    static readonly Rect CouncilBack=new Rect(33,11,162,68);
    static readonly Rect CouncilDone=new Rect(500,580,280,88);
    static Rect CouncilChoice(int row,int col,int count){
        float stride=766f/count;
        return new Rect(365+col*stride,131+row*76,stride-8,68);
    }
    Rect CouncilFull=>new Rect(-guiOrigin.x/guiScale,-guiOrigin.y/guiScale,Screen.width/guiScale,Screen.height/guiScale);
    bool CanPickOpponent=>matchMode==0||matchMode==3;
    const string CouncilManual="Выбрать вручную";
    static string[] SetupRaceKeys=>VersusKeys;
    int SetupPreviewRace=>choosingBotRace&&CanPickOpponent&&botRaceChoice>=0?botRaceChoice:raceChoice;

    bool CouncilHot(Rect r)=>GUI.enabled&&!Application.isMobilePlatform&&r.Contains(Event.current.mousePosition);
    bool CouncilTap(string id,Rect area){
        NotifyUiHover(id,CouncilHot(area));
        if(!Button(id,area,"",false,GUIStyle.none)||!GUI.enabled)return false;
        PlayUiSound(UiSfx.Click);return true;
    }
    // Never mutate a cached style when fitting a long name. Styles are shared
    // across Repaint, input and measurement, including the aspect screen.
    readonly Dictionary<(int,Color32,bool,bool,TextAnchor),GUIStyle> councilStyles=
        new Dictionary<(int,Color32,bool,bool,TextAnchor),GUIStyle>();
    GUIStyle CouncilStyle(int size,Color ink,bool bold=false,bool wrap=false,TextAnchor align=TextAnchor.MiddleCenter){
        var key=(size,(Color32)ink,bold,wrap,align);
        if(councilStyles.TryGetValue(key,out var style))return style;
        return councilStyles[key]=new GUIStyle(bold?heading:label){fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
            wordWrap=wrap,richText=false,alignment=align,padding=new RectOffset(),clipping=TextClipping.Clip,
            normal={textColor=ink}};
    }
    void CouncilText(Rect r,string text,int size,Color color,bool bold=false,bool wrap=false,TextAnchor align=TextAnchor.MiddleCenter){
        if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(text))return;
        var st=CouncilStyle(size,color,bold,wrap,align);
        var caption=new GUIContent(text);
        while(st.fontSize>13&&(wrap?st.CalcHeight(caption,r.width)>r.height-1:st.CalcSize(caption).x>r.width-4))
            st=CouncilStyle(--size,color,bold,wrap,align);
        GUI.Label(r,caption,st);
    }
    void CouncilClock(float cy,float diameter){
        // Rotate locally, then apply the existing DPI and safe-area matrix.
        var old=GUI.matrix;
        try{
            GUI.matrix=old*Matrix4x4.TRS(new Vector3(640,cy,0),Quaternion.Euler(0,0,Time.unscaledTime*18),Vector3.one)
                *Matrix4x4.Translate(new Vector3(-640,-cy,0));
            ArenaClock(cy,diameter,false);
        }finally{GUI.matrix=old;}
    }
    void CouncilThread(float x,float y,float w,Color ink){
        if(Event.current.type!=EventType.Repaint)return;
        ResultGlow(x,y,w,2.5f,ink);
        ResultDiamond(x,y,4.5f,ink);
    }
    bool CouncilLink(string id,Rect r,string title,bool active=false){
        bool hot=CouncilHot(r);
        var ink=active?CouncilGold:hot?CouncilIvory:CouncilSoft;
        CouncilText(r,title,19,ink,active);
        if(active||hot)CouncilThread(r.center.x,r.center.y+20,r.width*.85f,ink);
        return CouncilTap(id,r);
    }
    bool CouncilPrimary(string id,Rect r,string caption){
        bool hot=CouncilHot(r);
        if(Event.current.type==EventType.Repaint){
            var old=GUI.color;
            ResultGlow(r.center.x,r.center.y,r.width*1.48f,r.height*1.65f,new Color(1,.67f,.21f,hot?.44f:.21f));
            GUI.color=hot?new Color(1.14f,1.12f,1.06f):Color.white;
            var plate=new Rect(r.x+8,r.y+10,r.width-16,r.height-20);
            if(campaignChrome)DrawAtlasBar(4,plate);else Fill(plate,AtlasPaper);
            GUI.color=old;
            CouncilText(plate,caption,24,new Color(.126f,.063f,.029f),true);
        }
        return CouncilTap(id,r);
    }
    string CouncilSummary(){
        string rounds=roundsChoice==1?"1 раунд":roundsChoice+(roundsChoice==3?" раунда":" раундов");
        string rules=aspectsOn&&AspectCount(raceChoice)==2?"Аспекты":"Классика";
        string economy=matchMode==3?"Без лимита ресурсов":(startGold==1000?"1 000":startGold.ToString())+" золота";
        return rules+"   ·   "+rounds+"   ·   "+economy+"   ·   "+CouncilLevels[difficulty];
    }
    void SetCouncilMode(int value){
        matchMode=value;
        if(!CanPickOpponent)choosingBotRace=false;
        galleryDrag=false;galleryOffset=0;
        raceLoreScroll=Vector2.zero;
    }
    void DrawRaceSelect(){
        EnsureRaceStyles();EnsureCampaignStyles();
        bool enabled=GUI.enabled;
        var matrix=GUI.matrix;var tint=GUI.color;
        try{
            if(!CanPickOpponent)choosingBotRace=false;
            var view=(SetupPreviewRace,galleryList,choosingBotRace);
            if(raceLoreView!=view){raceLoreView=view;raceLoreScroll=Vector2.zero;}
            if(Event.current.type==EventType.Repaint){
                Fill(CouncilFull,CouncilDark);
                if(campaignMap&&(galleryList||matchMode==1)){
                    GUI.color=new Color(1,1,1,.165f);
                    GUI.DrawTexture(CouncilFull,campaignMap,ScaleMode.ScaleAndCrop);
                    GUI.color=tint;
                }
                ResultGlow(640,635,2470,756,new Color(.002f,.009f,.016f,.95f));
                if(!galleryList)DrawCouncilStage();
                DrawMenuEmbers();
            }
            if(councilRules){DrawCouncilRules();return;}
            if(CouncilLink("setup.back",CouncilBack,"←  Назад")){MainMenu();return;}
            bool layout=CouncilLink("setup.layout",CouncilLayout,galleryList?"Показать героя":"Список рас");
            CouncilText(new Rect(325,13,630,59),matchMode==1?"Случайные расы":choosingBotRace?"Раса противника":"Выбор расы",32,CouncilIvory,true);
            CouncilThread(640,76,450,CouncilGold);
            // Resolve fixed controls ahead of scroll views (which rebase event coordinates).
            bool options=CouncilTap("setup.options",CouncilRulesHit);
            bool start=CouncilPrimary("setup.start",CouncilStart,"Начать битву");
            if(galleryList)DrawCouncilList();else DrawRaceGallery();
            bool hot=CouncilHot(CouncilRulesHit);
            CouncilThread(640,586,1610,new Color(.95f,.74f,.38f,.8f));
            CouncilText(new Rect(91,602,560,30),"УСЛОВИЯ БОЯ   ·   "+CouncilModes[matchMode].ToUpperInvariant(),15,CouncilGold,true,false,TextAnchor.MiddleLeft);
            CouncilText(new Rect(91,634,607,41),CouncilSummary(),20,CouncilIvory,false,false,TextAnchor.MiddleLeft);
            CouncilText(new Rect(702,601,132,82),"Изменить",17,hot?CouncilIvory:CouncilGold);
            CouncilThread(768,661,128,hot?CouncilIvory:CouncilGold);
            if(layout){galleryList=!galleryList;galleryDrag=false;galleryOffset=0;}
            else if(options){councilRules=true;galleryDrag=false;galleryOffset=0;}
            else if(start)BeginOfflineVersus();
        }finally{GUI.enabled=enabled;GUI.matrix=matrix;GUI.color=tint;}
    }

    int CouncilRow(int row,string id,string labelText,string[] values,int current,bool available=true){
        float y=131+row*76;
        CouncilText(new Rect(137,y,212,68),labelText,20,available?CouncilIvory:CouncilSoft,true,false,TextAnchor.MiddleLeft);
        bool before=GUI.enabled;GUI.enabled=before&&available;
        int result=current;
        for(int i=0;i<values.Length;i++){
            var rect=CouncilChoice(row,i,values.Length);
            bool selected=i==current,hot=CouncilHot(rect);
            if(Event.current.type==EventType.Repaint){
                if(selected||hot)ResultGlow(rect.center.x,rect.center.y,rect.width*1.3f,85,new Color(.98f,.65f,.17f,selected?.27f:.12f));
                CouncilText(rect,values[i],19,selected?CouncilGold:hot?CouncilIvory:CouncilSoft,selected);
                if(selected)CouncilThread(rect.center.x,rect.yMax-9,Mathf.Min(170,rect.width),CouncilGold);
            }
            if(CouncilTap("setup."+id+"."+i,rect))result=i;
        }
        GUI.enabled=before;
        return result;
    }
    void DrawCouncilRules(){
        Fill(CouncilFull,new Color(.006f,.013f,.024f,.88f));
        ResultGlow(640,200,1600,950,new Color(.095f,.161f,.181f,.50f));
        CouncilText(new Rect(318,44,644,56),"Условия боя",36,CouncilIvory,true);
        CouncilThread(640,114,1310,CouncilGold);
        int mode=CouncilRow(0,"mode","Режим",CouncilModes,matchMode);
        if(mode!=matchMode)SetCouncilMode(mode);
        bool hasAspects=AspectCount(raceChoice)==2;
        int rule=CouncilRow(1,"rules","Правила",CouncilRules,aspectsOn&&hasAspects?1:0,hasAspects);
        if(hasAspects)aspectsOn=rule==1;
        roundsChoice=1+2*CouncilRow(2,"rounds","Раунды",CouncilRounds,roundsChoice/2);
        int gold=CouncilRow(3,"gold","Золото",CouncilGoldValues,startGold==250?0:startGold==500?1:2);
        startGold=gold==0?250:gold==1?500:1000;
        difficulty=CouncilRow(4,"difficulty","Сложность",CouncilLevels,difficulty);
        CouncilThread(640,510,1310,CouncilGold);
        string summary="До "+RequiredWins+(RequiredWins==1?" победы":" побед")+"   ·   Армия до 160   ·   Один спасательный удар на сторону за раунд";
        string note=matchMode==1?"Расы для обеих сторон разыгрываются заново каждый раунд.":matchMode==3?
            "Полигон: запас золота и дерева не ограничен.":matchMode==2?"Противник играет вашей расой.":!hasAspects?
            "У этой расы пока нет аспектов.":aspectsOn?"Аспекты: "+AspectField(raceChoice,0,"title")+"  /  "+AspectField(raceChoice,1,"title"):
            "Расы можно выбрать отдельно для каждой стороны.";
        CouncilText(new Rect(110,519,1060,29),summary,17,CouncilIvory);
        CouncilText(new Rect(110,550,1060,29),note,16,CouncilSoft);
        if(CouncilPrimary("setup.done",CouncilDone,"Готово"))councilRules=false;
    }

    void DrawRaceDescription(Rect viewport,string text,GUIStyle style,ref Vector2 scroll) {

        var caption=new GUIContent(text);
        if(style.CalcHeight(caption,viewport.width)<=viewport.height-3){
            scroll=Vector2.zero;
            GUI.Label(viewport,caption,style);
            return;
        }
        var wrapped=CouncilStyle(style.fontSize,style.normal.textColor,false,true,TextAnchor.UpperLeft);
        float width=viewport.width-20;
        float height=Mathf.Max(viewport.height,wrapped.CalcHeight(new GUIContent(text),width)+5);
        ScrollTextByTouch(viewport,ref scroll,height-viewport.height);
        scroll=GUI.BeginScrollView(viewport,scroll,new Rect(0,0,width,height),false,height>viewport.height);
        GUI.Label(new Rect(0,0,width,height),text,wrapped);GUI.EndScrollView();
    }
    string OpponentLabel() {
        if(matchMode==1)return "Случайная раса";
        if(matchMode==2)return RaceTitle(raceChoice);
        if(botRaceChoice<0)return "Та же раса";
        return RaceTitle(botRaceChoice);
    }
    static GameObject FirstModel(GameObject[] models)=>models!=null&&models.Length>0?models[0]:null;
}
}
