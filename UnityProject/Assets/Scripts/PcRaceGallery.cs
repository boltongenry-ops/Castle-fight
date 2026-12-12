using System;
using System.IO;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // IDs in Unity order. The strip below follows AllRaceUnity (the handbook order).
    internal static readonly string[] GalleryHeroes={
        "h074","n02G","n01P","e00C","n00L","n02I","n02J","u00D","n027",
        "h03V","e004","h00W","h075","nN0D","nP0D","cU0A","pU13","bU02"
    };
    static readonly Rect GalleryRect=new Rect(38,148,816,357);
    bool galleryList,galleryDrag;
    Vector2 galleryFrom;
    float galleryOffset,galleryChanged,galleryStart,galleryAction=-10,galleryLastDraw;
    int galleryWanted=-1,galleryLoaded=-1,galleryRevision=-1,galleryDirection=1;
    LegendStage galleryStage;
    AssetBundleRequest galleryRequest;
    int galleryRequestRace=-1;
    bool GalleryVisible=>page==Page.Setup&&!galleryList&&!versusActive&&match==null;
    bool GalleryInteractive=>GalleryVisible&&!AccountOverlayOpen&&!Avatars.open&&!showUpdatePanel&&!showVoicePanel;

    void CloseRaceGallery(){
        galleryStage?.Dispose();galleryStage=null;
        galleryWanted=galleryLoaded=-1;galleryDrag=false;galleryOffset=0;
        galleryRequest=null;
    }

    void PickGallery(int race,int direction=0){
        if(!RaceStaged(race))return;
        galleryDirection=direction==0?(RaceOfUnity(race)>=RaceOfUnity(SetupPreviewRace)?1:-1):direction;
        if(choosingBotRace)botRaceChoice=race;
        else{raceChoice=race;if(matchMode==2)botRaceChoice=-1;}
        raceLoreScroll=raceRulesScroll=Vector2.zero;
    }
    void StepGallery(int direction){
        int n=AllRaceUnity.Length,index=RaceOfUnity(SetupPreviewRace);
        for(int i=1;i<=n;i++){
            int candidate=AllRaceUnity[(index+direction*i+n*2)%n];
            if(!RaceStaged(candidate))continue;
            PickGallery(candidate,direction);PlayUiSound(UiSfx.Page);return;
        }
    }

    void GalleryGesture(){
        var e=Event.current;
        if(!GalleryInteractive||!GUI.enabled){galleryDrag=false;galleryOffset=0;return;}
        if(e.type==EventType.KeyDown&&(e.keyCode==KeyCode.LeftArrow||e.keyCode==KeyCode.RightArrow)){
            StepGallery(e.keyCode==KeyCode.LeftArrow?-1:1);e.Use();return;
        }
        // Unity forwards the primary touch through IMGUI. Only start in the stage,
        // never in the adjacent scrollable rules and description.
        var area=new Rect(112,148,668,357);
        if(e.type==EventType.MouseDown&&e.button==0&&area.Contains(e.mousePosition)){
            galleryDrag=true;galleryFrom=e.mousePosition;e.Use();
        }else if(galleryDrag&&(e.type==EventType.MouseDrag||e.rawType==EventType.MouseUp)){
            Vector2 d=e.mousePosition-galleryFrom;
            galleryOffset=Mathf.Clamp(-d.x/530,-.56f,.56f);
            if(e.rawType==EventType.MouseUp){
                galleryDrag=false;galleryOffset=0;
                if(Mathf.Abs(d.x)>49&&Mathf.Abs(d.x)>Mathf.Abs(d.y)*1.25f)StepGallery(d.x<0?1:-1);
                else if(d.sqrMagnitude<100)galleryAction=Time.unscaledTime;
            }
            e.Use();
        }
    }

    Shader GalleryShader(){
        var shader=Resources.Load<Shader>("AuthoredBattleVfx/HumanImpactLight");
        if(shader)return shader;
        if(!authoredBattleShaderBundle){
            var path=MobileContent.Media("Frontend/human-effects.windows");
            if(File.Exists(path))authoredBattleShaderBundle=AssetBundle.LoadFromFile(path);
        }
        return authoredBattleShaderBundle?authoredBattleShaderBundle.LoadAsset<Shader>("human-impact"):null;
    }

    void UpdateRaceGallery(){
        if(!GalleryVisible){
            if(galleryWanted>=0||galleryStage!=null)CloseRaceGallery();
            return;
        }
        if(galleryWanted<0&&BattleLab.Arg("--pc-test")=="hero-preview")PickGallery(0);
        int race=SetupPreviewRace;
        if(!RaceStaged(race))return;
        float now=Time.unscaledTime;
        if(galleryWanted!=race||galleryRevision!=HdModels.Revision){
            galleryChanged=now;galleryWanted=race;galleryRevision=HdModels.Revision;
            galleryLoaded=-1;galleryDrag=false;galleryOffset=0;
        }
        if(galleryLoaded!=race){
            // Short debounce avoids loading intermediate characters on fast swipes.
            if(now-galleryChanged<.12f){
                galleryStage?.Studio(now-galleryStart,galleryDirection*(now-galleryChanged)*3f);
                if(Application.isMobilePlatform&&galleryStage!=null)galleryStage.camera.Render();
                return;
            }
            if(galleryStage!=null){galleryStage.Dispose();galleryStage=null;}
            try{
                if(galleryRequest!=null&&!galleryRequest.isDone)return;
                GameObject prefab=null;
                if(galleryRequest!=null&&galleryRequestRace!=race)galleryRequest=null;
                if(race==BlackHand.Race){
                    var job=BlackHandArt.PrepareCaptain(HdModels.Asset<Shader>("reforged-shader"));
                    if(!job.IsCompleted)return;
                    if(job.IsFaulted)Debug.LogWarning(job.Exception.GetBaseException().Message);
                    prefab=BlackHandArt.Fighter(2,0,true);
                }else if(race==PepeContent.Race){
                    var pack=Pack(race);
                    if(!pack)pack=PepeContent.Load<PcRacePack>(PepeContent.Pack);
                    if(pack&&pack.units!=null)foreach(var unit in pack.units)
                        if(unit&&unit.TryGetComponent<PcModel>(out var model)&&model.raw==GalleryHeroes[race]){prefab=unit;break;}
                }else if(HdModels.Active){
                    if(galleryRequest==null){
                        galleryRequest=HdModels.Preview(GalleryHeroes[race]);galleryRequestRace=race;
                        if(galleryRequest!=null)return;
                    }
                    if(galleryRequest!=null)prefab=galleryRequest.asset as GameObject;
                    galleryRequest=null;
                }
                // Never flash a Classic worker while a Reforged hero is loading.
                if(!prefab&&!HdModels.Preferred)prefab=MenuBuilder(race);
                if(prefab)galleryStage=new LegendStage(race,prefab,false,GalleryShader(),Application.isMobilePlatform?800:1120);
                if(BattleLab.Arg("--pc-test")=="hero-preview"){
                    var shown=galleryStage?.actor;
                    Debug.Log("CF_GALLERY_PREVIEW race="+race+" actor="+(shown?shown.raw:"crest")+" hd="+(shown&&shown.reforged));
                }
            }catch(Exception ex){Debug.LogWarning("CF_GALLERY "+race+" "+ex.GetBaseException().Message);}
            galleryLoaded=race;galleryStart=now;galleryAction=-10;galleryLastDraw=-1;
            if(galleryStage!=null&&Application.isMobilePlatform)galleryStage.camera.enabled=false;
        }
        float enter=1-Mathf.SmoothStep(0,1,(now-galleryStart)/.36f);
        if(galleryStage==null)return;
        if(Application.isMobilePlatform&&now-galleryLastDraw<.031f&&!galleryDrag)return;
        galleryStage.Studio(now-galleryStart,galleryOffset-galleryDirection*.63f*enter,now-galleryAction);
        if(Application.isMobilePlatform)galleryStage.camera.Render();
        galleryLastDraw=now;
    }

    void DrawRaceGallery(){
        GalleryGesture();
        var area=GalleryRect;
        Fill(area,new Color(.017f,.028f,.037f));
        int race=SetupPreviewRace;
        if(galleryStage!=null){
            GUI.DrawTexture(area,galleryStage.frame,ScaleMode.StretchToFill,false);
            float shade=galleryLoaded==race?1-Mathf.SmoothStep(0,1,(Time.unscaledTime-galleryStart)/.27f):
                Mathf.SmoothStep(0,1,(Time.unscaledTime-galleryChanged)/.12f);
            if(shade>.001f)Fill(area,new Color(.017f,.028f,.037f,shade));
        }else{
            var art=galleryLoaded==race&&!HdModels.Preferred?RaceArtworkFor(race):RaceEmblem(race);
            if(art)GUI.DrawTexture(new Rect(326,200,240,240),art,ScaleMode.ScaleToFit);
        }
        Border(area,AtlasEdge,1);
        if(AtlasControl("setup.prev",new Rect(50,298,58,56),"←"))StepGallery(-1);
        if(AtlasControl("setup.next",new Rect(784,298,58,56),"→"))StepGallery(1);
        GUI.Label(new Rect(56,158,150,29),(RaceOfUnity(race)+1).ToString("00")+"  /  "+AllRaceUnity.Length,raceOptionStyle);
        var caption=new GUIStyle(raceHeadingStyle){alignment=TextAnchor.MiddleCenter,fontSize=24,wordWrap=false};
        GUI.Label(new Rect(50,505,790,42),RaceTitle(race),caption);
        for(int i=0;i<AllRaceUnity.Length;i++){
            int choice=AllRaceUnity[i];
            var r=new Rect(40+i%9*91,550+i/9*65,83,60);
            bool enabled=RaceStaged(choice),hot=GUI.enabled&&enabled&&r.Contains(Event.current.mousePosition);
            bool selected=race==choice;
            AtlasTile(r,selected,hot);
            var icon=RaceEmblemAt(i);
            if(icon)GUI.DrawTexture(new Rect(r.center.x-25,r.center.y-25,50,50),icon,ScaleMode.ScaleToFit);
            if(selected)Fill(new Rect(r.x+15,r.yMax-3,r.width-30,3),AtlasPaper);
            string id=choosingBotRace?"setup.enemy."+choice:"setup."+SetupRaceKeys[choice];
            if(Button(id,r,"",false,raceCardStyle)&&enabled)PickGallery(choice);
            if(hot&&!Application.isMobilePlatform&&!choosingBotRace){
                GUI.Label(new Rect(402,89,222,54),AllRaceNames[i],raceSetupTitleStyle);
            }
        }
    }
}
}
