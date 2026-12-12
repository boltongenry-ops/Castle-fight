using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    // The local test field owns a separate simulation. No sandbox commands are accepted over the network.
    internal static JObject SandboxMix(JObject first,JObject[] sources){
        var mixed=(JObject)first.DeepClone();
        var rows=(JArray)mixed["lines"];
        var seen=new HashSet<string>(rows.Select(row=>(string)row["building"]));
        foreach(var source in sources)foreach(var row in (JArray)source["lines"])
            if(seen.Add((string)row["building"]))rows.Add(row.DeepClone());
        foreach(var key in new[]{"abilities","mechRepairValues","mechPayloads","elementalBuildings"})
            mixed[key]=MergeOwnerData(sources,key);
        return mixed;
    }
    internal void SandboxOwner(int side,JObject data)=>ConfigureOwner(side,data);
    internal bool SandboxLine(int side,int kind)=>teamBuildings[side].Contains(Lines[kind].building);
    internal void SandboxHut(int side,int kind,Vector2 point){
        var line=Lines[kind];
        float life=Mathf.Max(1,F(line.buildingStats,"hp",1000));
        var hut=new Hut{id=nextId++,team=side,kind=kind,x=-1,y=-1,position=point,
            started=true,paid=true,hp=life,maxHp=life,mana=F(line.buildingStats,"start_mana"),
            baseCost=line.cost,spent=line.cost,income=line.cost*line.incomeRate,spawnLeft=Mathf.Max(1,line.interval)};
        Huts.Add(hut);
    }
}
public sealed partial class PcGame {
    enum SandPanel { Map, Field, Catalog, Changing, Loading, Confirm, Clear }
    SandPanel sandPanel;
    bool sandboxOpen,sandPaused,sandBuildings;
    int sandSide,sandPage,sandKind=-1,sandBatch,sandSpeed=1,sandFinger=-1;
    Vector2 sandOrigin;
    bool sandDragged;
    readonly int[] sandRaces={0,0};
    readonly int[] sandCounts={1,3,5,10};
    readonly float[] sandRates={.25f,1,2};
    int[] sandChoices=Array.Empty<int>();
    bool SandboxBlocked=>sandboxOpen&&page==Page.Viewer&&sandPanel!=SandPanel.Field&&sandPanel!=SandPanel.Map;
    bool SandboxHeld=>sandPanel!=SandPanel.Field||sandPaused||AccountOverlayOpen;
    bool SandboxUi(Vector2 p)=>SandboxBlocked||p.y<87||p.y>620||sandKind>=0&&new Rect(310,550,660,78).Contains(p)||SocialNotificationAt(p)||AccountOverlayOpen;

    void OpenSandbox(){
        if(ArenaBusy){Notice("Отмените поиск перед входом в тест.");return;}
        if(!RequireReforgedModels())return;
        sandRaces[0]=sandRaces[1]=0;
        sandboxOpen=true;page=Page.Viewer;
        try{CreateRound(true);}
        catch(Exception ex){Debug.LogException(ex);MainMenu();Notice("Не удалось загрузить тестовую карту.");}
    }
    void SandboxBack(){
        sandFinger=-1;
        if(sandPanel==SandPanel.Loading)return;
        if(sandPanel==SandPanel.Clear||sandPanel==SandPanel.Changing||sandPanel==SandPanel.Confirm){sandPanel=SandPanel.Field;return;}
        if(sandPanel==SandPanel.Catalog){sandPanel=SandPanel.Field;return;}
        if(sandPanel==SandPanel.Map){sandPanel=SandPanel.Field;return;}
        if(sandPanel==SandPanel.Field&&sandKind>=0){sandKind=-1;return;}
        if(sandPanel==SandPanel.Field){sandPanel=SandPanel.Confirm;return;}
        MainMenu();
    }
    void ResetSandboxField(){
        var next=new HumanMatch(HumanMatch.SandboxMix(sandOwners[0],sandData.Values.ToArray()),botCatalog:sandOwners[1]);
        next.SandboxOwner(0,sandOwners[0]);next.SandboxOwner(1,sandOwners[1]);
        next.Sandbox=next.PlayerVersusPlayer=true;
        match=next;accumulator=0;sandKind=-1;noticeLeft=0;
        // Recreate views and audio as ids start again at one in a fresh simulation.
        ResetModelViews();ClearOnlineProjectiles();
        foreach(var shot in projectiles.Values)if(shot)Destroy(shot.gameObject);
        projectiles.Clear();Art036.casts.Clear();Art036.hutTeams.Clear();Art036.unitKinds.Clear();
        ClearHumanEffects();ClearNorthernViews();ClearMechViews();ClearUndeadViews();ClearCorruptedViews();
        ClearElementalViews();ClearNightViews();ClearElvenViews();ClearFinalViews();
        TrimSandboxPacks(-1);
        var previous=visuals.GetComponent<BattleAudio>();
        if(previous){previous.enabled=false;Destroy(previous);}
        visuals.AddComponent<BattleAudio>().Bind(match,World,FogVisible);
        sandPanel=SandPanel.Field;
    }
    void EnterSandbox(){
        page=Page.Viewer;sandPanel=SandPanel.Field;noticeLeft=0;
        match.Sandbox=match.PlayerVersusPlayer=true;builderSelected=false;
        match.SandboxOwner(0,sandOwners[0]);match.SandboxOwner(1,sandOwners[1]);
        sandBatch=0;sandSide=0;sandPage=0;sandKind=sandFinger=-1;sandSpeed=1;
        sandPaused=false;sandBuildings=false;
        controls.FocusWorld(World(new Vector2(-48,0)),31);
    }
    void SandboxCatalog(int side,bool buildings){
        sandSide=side;sandBuildings=buildings;sandPage=0;sandPanel=SandPanel.Catalog;sandKind=sandFinger=-1;
        sandChoices=Enumerable.Range(0,match.Lines.Length).Where(i=>{
            var line=match.Lines[i];
            return match.SandboxLine(side,i)&&line.category!="visual"&&
                (buildings?!string.IsNullOrEmpty(line.name):line.Producer&&line.hp>0&&!string.IsNullOrEmpty(line.unitName));
        }).Select(i=>!buildings&&match.Lines[i].unit=="u00F"?Array.FindIndex(match.Lines,l=>l.unit=="h030"):i)
          .Where(i=>i>=0).GroupBy(i=>buildings?match.Lines[i].building:match.Lines[i].unit)
          .Select(group=>group.First()).ToArray();
    }
    void SandboxPlace(Vector2 point){
        if(!sandboxOpen||match?.Sandbox!=true||sandKind<0||sandPanel!=SandPanel.Field)return;
        if(sandBuildings){
            if(match.Huts.Count>=96){Notice("На поле уже 96 построек.");return;}
            if(match.Huts.Any(h=>(h.position-point).sqrMagnitude<HumanMatch.Cell*HumanMatch.Cell)){
                Notice("Слишком близко к соседней постройке.");return;
            }
            match.SandboxHut(sandSide,sandKind,point);
        }else{
            int count=sandCounts[sandBatch];
            if(match.Units.Count+count>240){Notice("На поле можно поставить до 240 бойцов.");return;}
            for(int i=0;i<count;i++){
                int col=i/5,rows=Math.Min(5,count-col*5);
                var offset=new Vector2((sandSide==0?-1:1)*col*2.35f,(i%5-(rows-1)*.5f)*2.35f);
                var pos=point+offset;
                if(NativeMapTerrain.Contains(pos.x*30,pos.y*30))match.Spawn(sandSide,sandKind,pos);
            }
        }
        noticeLeft=0;
    }
    void UpdateSandbox(){
        if(sandPanel!=SandPanel.Field||AccountOverlayOpen||showUpdatePanel){sandFinger=-1;return;}
        if(Input.GetKeyDown(KeyCode.Space))sandPaused=!sandPaused;
        if(Input.GetMouseButtonDown(1))sandKind=-1;
        if(!SandboxHeld){
            accumulator+=Mathf.Min(.2f,Time.unscaledDeltaTime)*sandRates[sandSpeed];
            while(accumulator>=.05f){
                match.Step(.05f);accumulator-=.05f;
                match.CastleHp[0]=match.CastleHp[1]=HumanMatch.CastleMax;
                match.Winner=-2;
            }
        }
        if(sandKind<0)return;
        if(!Application.isMobilePlatform){
            if(Input.GetMouseButtonDown(0)&&!SandboxUi(GuiPoint(Input.mousePosition))&&PointerOnTerrain(out var point))
                SandboxPlace(new Vector2(point.x,-point.z));
            return;
        }
        if(Input.touchCount!=1){sandFinger=-1;return;}
        var touch=Input.GetTouch(0);
        if(touch.phase==TouchPhase.Began){
            sandOrigin=touch.position;sandDragged=false;
            sandFinger=SandboxUi(GuiPoint(touch.position))?-1:touch.fingerId;
        }
        if(touch.fingerId!=sandFinger)return;
        if((touch.position-sandOrigin).magnitude>12*guiScale)sandDragged=true;
        if(touch.phase==TouchPhase.Ended&&!sandDragged&&!SandboxUi(GuiPoint(touch.position))){
            touchPointer=touch.position;explicitTouchPointer=true;
            try{if(PointerOnTerrain(out var p))SandboxPlace(new Vector2(p.x,-p.z));}
            finally{explicitTouchPointer=false;sandFinger=-1;}
        }
    }

    readonly JObject[] sandOwners=new JObject[2];
    readonly Dictionary<int,JObject> sandData=new Dictionary<int,JObject>();
    readonly HashSet<int> sandLoaded=new HashSet<int>();
    JObject SandboxCatalogs(JObject first,JObject second){
        sandOwners[0]=first;sandOwners[1]=second;
        sandData.Clear();sandLoaded.Clear();
        sandLoaded.Add(matchRace);sandLoaded.Add(matchBotRace);
        for(int race=0;race<networkRaceNames.Length;race++){
            if(!RaceStaged(race)||race==12)continue;
            sandData[race]=race==matchRace?first:race==matchBotRace?second:JObject.Parse(RaceCatalog(race));
        }
        // Merge only data. Rendering bundles are fetched when the corresponding faction is selected.
        return HumanMatch.SandboxMix(first,sandData.Values.Concat(new[]{first,second}).ToArray());
    }
    void ReleaseSandbox(){
        sandboxOpen=false;sandData.Clear();sandLoaded.Clear();sandOwners[0]=sandOwners[1]=null;
    }
    int SandboxModelRace(int current,string raw){
        if(current!=12&&raceIndices[current].ContainsKey(raw))return current;
        foreach(int race in sandLoaded)if(race!=12&&raceIndices[race].ContainsKey(raw))return race;
        return sandLoaded.Contains(12)&&raceIndices[12].ContainsKey(raw)?12:current;
    }
    void TrimSandboxPacks(int keep){
        bool removed=false;
        foreach(int race in sandLoaded.ToArray()){
            if(race==0||race==keep||race==sandRaces[0]||race==sandRaces[1])continue;
            var rows=raceIndices[race];
            if(match.Units.Any(u=>rows.ContainsKey(match.Lines[u.kind].building))||
               match.Huts.Any(h=>rows.ContainsKey(match.Lines[h.kind].building))||match.Corpses.Count!=0||match.Shots.Count!=0)continue;
            sandLoaded.Remove(race);AssignPack(race,null);
            removed=true;
        }
        if(removed)SweepRaceAssets();
    }
    IEnumerator ChangeSandboxRace(int side,int race){
        sandKind=sandFinger=-1;
        if(sandRaces[side]==race){SandboxCatalog(side,false);yield break;}
        int gen=versusSerial;
        sandPanel=SandPanel.Loading;
        TrimSandboxPacks(race);
        if(raceAssetSweep!=null&&!raceAssetSweep.isDone)yield return raceAssetSweep;
        if(!sandboxOpen||gen!=versusSerial)yield break;
        if(!sandLoaded.Contains(race)||race==12){
            if(MobileContent.Active){
                MobileContent.Current.Begin("Загрузка расы");
                if(!sandLoaded.Contains(race))yield return PrepareMobileRace(race);
                if(race==12)yield return PrepareUltimateDraw034(side==0?12:0,side==1?12:0);
                MobileContent.Current.Ready();
            }else{
                yield return PandarenArt.PrepareRaces(race);
                if(race==BlackHand.Race)yield return BlackHandArt.Open(HdModels.Asset<Shader>("reforged-shader"));
                if(gen!=versusSerial)yield break;
                LoadDesktopRace(race);
            }
            if(gen!=versusSerial)yield break;
            if(RaceCanProduceTwins(race))yield return LoadDemonTwinArt(gen);
            if(UsesNerubArt(race))yield return PrepareNerubArt(gen);
            if(race==PepeContent.Race&&!greatQuackTemplate)yield return LoadGreatQuackArt(gen);
            if(gen!=versusSerial)yield break;
            sandLoaded.Add(race);
            int i=0;
            foreach(var row in (JArray)JObject.Parse(RaceCatalog(race))["lines"])
                raceIndices[race][(string)row["building"]]=i++;
        }
        if(!sandboxOpen||gen!=versusSerial||match==null)yield break;
        if(race==12){
            var original=JObject.Parse(RaceCatalog(12));
            var draw=new UltimateLoadout((JArray)original["ultimateSlots"],n=>UnityEngine.Random.Range(0,n));
            var picks=MobileContent.Active?MobileUltimate034.For(this).draw[side]:draw.Draw();
            ultimateRoundLoadouts[side]=picks;
            sandOwners[side]=draw.Playable(original,picks);
        }else sandOwners[side]=sandData[race];
        match.SandboxOwner(side,sandOwners[side]);
        sandRaces[side]=race;
        if(side==0)matchRace=race;else matchBotRace=race;
        if(builders[side]){Destroy(builders[side].gameObject);builders[side]=null;}
        SandboxCatalog(side,false);
    }

    void SandLabel(Rect r,string value,int size,Color color){
        var style=new GUIStyle(heading){fontSize=size,alignment=TextAnchor.MiddleCenter,wordWrap=true,richText=false,
            padding=new RectOffset(),normal={textColor=color}};
        var content=new GUIContent(value);
        while(style.fontSize>13&&style.CalcHeight(content,r.width)>r.height)style.fontSize--;
        GUI.Label(r,content,style);
    }
    bool SandTile(Rect r,string key,string title,Texture2D icon,bool selected=false){
        bool over=r.Contains(Event.current.mousePosition);
        Fill(r,selected?new Color(.25f,.2f,.092f,.99f):over?new Color(.114f,.17f,.12f):new Color(.029f,.065f,.052f,.97f));
        Border(r,selected?AtlasGold:over?AtlasIvory:AtlasEdge,selected?2:1);
        if(icon)GUI.DrawTexture(new Rect(r.x+10,r.center.y-27,54,54),icon,ScaleMode.ScaleToFit);
        SandLabel(new Rect(r.x+69,r.y+4,r.width-78,r.height-8),title,r.width<360?17:19,selected?AtlasGold:AtlasIvory);
        return Button(key,r,"",false,GUIStyle.none);
    }
    void DrawSandbox(){
        EnsureCampaignStyles();
        if(sandPanel==SandPanel.Map){
            AtlasSurface(new Rect(12,13,1256,71));
            if(AtlasButton("test.return",new Rect(26,22,191,51),"← К тесту")){sandPanel=SandPanel.Field;controls.FocusWorld(World(new Vector2(-48,0)),31);}
            string[] ids={"west","river","east","top"},titles={"Моя база","Река","Восток","Вся карта"};
            for(int i=0;i<4;i++)if(AtlasButton("view."+ids[i],new Rect(225+i*165,22,160,51),titles[i]))controls.Focus(ids[i]);
            if(AtlasButton("viewer.map-settings",new Rect(895,22,352,51),"Оформление карты")){
                OpenSettings();campaignSettingsTab=3;HdModels.Panel=true;MapArt.Panel=true;
            }
            return;
        }
        if(sandPanel==SandPanel.Field){DrawSandboxField();return;}
        Fill(new Rect(0,0,1280,720),new Color(.005f,.015f,.013f,.55f));
        if(sandPanel==SandPanel.Confirm||sandPanel==SandPanel.Clear){
            bool quit=sandPanel==SandPanel.Confirm;
            AtlasSurface(new Rect(312,236,656,244));
            SandLabel(new Rect(325,256,630,65),quit?"Завершить тест и выйти в меню?":"Убрать все отряды и постройки?",28,AtlasIvory);
            if(AtlasButton("test.continue",new Rect(344,375,256,62),"Отмена"))sandPanel=SandPanel.Field;
            if(AtlasButton(quit?"test.quit":"test.reset",new Rect(675,375,256,62),quit?"В меню":"Очистить",true)){
                if(quit)MainMenu();else ResetSandboxField();
            }
            return;
        }
        if(sandPanel==SandPanel.Loading){
            AtlasSurface(new Rect(393,301,494,99));
            SandLabel(new Rect(400,311,480,78),"Загружаем модели…",26,AtlasIvory);return;
        }
        AtlasSurface(new Rect(34,21,1212,671));
        if(sandPanel==SandPanel.Catalog){DrawSandCatalog();return;}
        if(AtlasButton("test.tofield",new Rect(60,40,186,51),"← На поле")){SandboxBack();return;}
        SandLabel(new Rect(281,34,720,63),"Смена расы",34,AtlasIvory);
        Accent(62,103,1153);
        for(int side=0;side<2;side++){
            if(SandTile(new Rect(68+side*580,117,564,74),"test.side."+side,(side==0?"Союзники   ·   ":"Противники   ·   ")+RaceTitle(sandRaces[side]),RaceEmblem(sandRaces[side]),side==sandSide))
                sandSide=side;
        }
        for(int i=0;i<AllRaceUnity.Length;i++){
            int race=AllRaceUnity[i];
            if(!RaceStaged(race))continue;
            if(!SandTile(new Rect(68+i%3*387,204+i/3*66,371,60),"test.race."+race,RaceTitle(race),RaceEmblem(race),race==sandRaces[sandSide]))continue;
            StartCoroutine(ChangeSandboxRace(sandSide,race));return;
        }
        SandLabel(new Rect(75,610,1130,57),"Выберите расу. Бойцы и постройки на поле сохранятся.",20,AtlasMuted);
    }
    void DrawSandCatalog(){
        int race=sandRaces[sandSide];
        if(AtlasButton("test.cancel",new Rect(61,42,172,54),"← На поле")){SandboxBack();return;}
        SandLabel(new Rect(248,34,720,66),(sandSide==0?"Союзники":"Противники")+"   ·   "+RaceTitle(race),27,AtlasIvory);
        if(AtlasButton("test.change",new Rect(967,42,245,54),"Сменить расу")){sandPanel=SandPanel.Changing;return;}
        Accent(62,107,1153);
        if(AtlasButton("test.units",new Rect(66,124,269,51),"Бойцы",true,-1,!sandBuildings))SandboxCatalog(sandSide,false);
        if(AtlasButton("test.huts",new Rect(348,124,269,51),"Постройки",true,-1,sandBuildings))SandboxCatalog(sandSide,true);
        SandLabel(new Rect(643,122,562,55),sandBuildings?"Постройки действуют без выпуска войск":"Выберите бойца и укажите точку на карте",18,AtlasMuted);
        const int per=15;
        for(int i=0;i<per&&sandPage*per+i<sandChoices.Length;i++){
            int kind=sandChoices[sandPage*per+i];var line=match.Lines[kind];
            Texture2D icon=null;
            if(raceIndices[race].TryGetValue(line.building,out int row))
                icon=sandBuildings?HdIcon(CatalogBuildingIcon(race,row,line.building)):GroupIcon(kind,race,sandSide);
            if(SandTile(new Rect(66+i%3*387,194+i/3*79,372,72),"test.item."+i,sandBuildings?line.name:line.unitName,icon)){
                sandKind=kind;sandPanel=SandPanel.Field;return;
            }
        }
        int pages=Math.Max(1,(sandChoices.Length+per-1)/per);
        if(sandPage>0&&AtlasButton("test.prev",new Rect(68,605,190,55),"← Назад"))sandPage--;
        if(sandPage+1<pages&&AtlasButton("test.next",new Rect(1013,605,190,55),"Дальше →"))sandPage++;
        SandLabel(new Rect(267,605,744,55),"Всего  "+sandChoices.Length+(pages>1?"      ·      Страница  "+(sandPage+1)+" / "+pages:""),19,AtlasGold);
    }

    void SandHp(Vector3 pos,float fraction,int team){
        var pt=Camera.main.WorldToScreenPoint(pos);if(pt.z<=0)return;
        var p=GuiPoint(pt);if(p.y<80||p.y>620||p.x<0||p.x>1280)return;
        Fill(new Rect(p.x-24,p.y,48,7),Color.black);
        Fill(new Rect(p.x-23,p.y+1,46*Mathf.Clamp01(fraction),5),team==0?new Color(.31f,.9f,.38f):new Color(1,.21f,.1f));
    }
    void DrawSandboxField(){
        if(Event.current.type==EventType.Repaint){
            foreach(var u in match.Units)if(u.hp>0&&units.TryGetValue(u.id,out var view)&&view&&view.gameObject.activeInHierarchy)
                SandHp(view.transform.position+Vector3.up*(Mathf.Max(2,view.godotHeight>0?view.godotHeight:view.ClassicHeight)+.6f),u.hp/u.maxHp,u.team);
            foreach(var h in match.Huts)if(h.hp>0)SandHp(World(h.position)+Vector3.up*6,h.hp/h.maxHp,h.team);
        }
        AtlasSurface(new Rect(12,9,1256,70));
        if(AtlasButton("viewer.back",new Rect(24,18,151,51),"← В меню")){sandPanel=SandPanel.Confirm;return;}
        if(AtlasButton("test.map",new Rect(187,18,154,51),"Карта")){sandPanel=SandPanel.Map;return;}
        SandLabel(new Rect(350,16,254,51),"Песочница",27,AtlasIvory);
        if(AtlasButton("test.pause",new Rect(617,18,202,51),sandPaused?"Продолжить":"Пауза",true,-1,sandPaused))sandPaused=!sandPaused;
        if(AtlasButton("test.speed",new Rect(830,18,131,51),new[]{"× 0,25","× 1","× 2"}[sandSpeed]))sandSpeed=(sandSpeed+1)%3;
        if(AtlasButton("test.clear",new Rect(972,18,278,51),"Очистить поле")){sandPanel=SandPanel.Clear;return;}
        AtlasSurface(new Rect(12,628,1256,84));
        for(int i=0;i<2;i++){
            float x=i==0?26:906;
            if(SandTile(new Rect(x,636,348,67),"test.switch."+i,RaceTitle(sandRaces[i]),RaceEmblem(sandRaces[i]))){
                sandSide=i;sandPanel=SandPanel.Changing;sandKind=-1;return;
            }
            var summon=new Rect(i==0?382:649,641,249,59);
            if(AtlasButton("test.add."+i,summon,i==0?"+ Союзник":"+ Противник",true,-1,sandKind>=0&&sandSide==i)){
                SandboxCatalog(i,false);return;
            }
            Fill(new Rect(summon.x+17,701,215,3),i==0?new Color(.38f,.84f,.46f):new Color(1,.28f,.12f));
        }
        if(sandKind>=0){
            AtlasSurface(new Rect(315,554,650,69));
            var l=match.Lines[sandKind];
            SandLabel(new Rect(329,558,432,60),(sandSide==0?"Союзник":"Противник")+"   ·   "+(sandBuildings?l.name:l.unitName),18,AtlasIvory);
            if(!sandBuildings&&AtlasButton("test.count",new Rect(767,562,100,51),"× "+sandCounts[sandBatch]))sandBatch=(sandBatch+1)%sandCounts.Length;
            if(AtlasButton("test.stop",new Rect(875,562,76,51),"×"))sandKind=-1;
        }else if(match.Units.Count==0&&match.Huts.Count==0){
            Fill(new Rect(234,546,812,67),new Color(.018f,.039f,.028f,.93f));
            SandLabel(new Rect(239,550,802,58),"Нажмите на герб, чтобы сменить расу. Выберите бойца и коснитесь поля.\nПоставьте врага рядом, и они вступят в бой.",18,AtlasIvory);
        }
    }
}
}
