using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // IDs in Unity order. The strip below follows AllRaceUnity (the handbook order).
    internal static readonly string[] GalleryHeroes={
        "h074","n02G","n01P","e00C","n00L","n02I","n02J","u00D","n027",
        "h03V","e004","h00W","h075","nN0D","nP0D","cU0A","pU13","bU02"
    };
    bool galleryList,galleryDrag;
    Vector2 galleryFrom;
    float galleryOffset,galleryChanged,galleryStart,galleryAction=-10,galleryLastDraw;
    int galleryWanted=-1,galleryLoaded=-1,galleryRevision=-1,galleryDirection=1;
    LegendStage galleryStage;
    AssetBundleRequest galleryRequest;
    int galleryRequestRace=-1;
    bool GalleryVisible=>page==Page.Setup&&!galleryList&&matchMode!=1&&!versusActive&&match==null;
    bool GalleryInteractive=>GalleryVisible&&!councilRules&&!AccountOverlayOpen&&!Avatars.open&&!showUpdatePanel&&!showVoicePanel;

    void CloseRaceGallery(){
        galleryStage?.Dispose();galleryStage=null;
        galleryWanted=galleryLoaded=-1;galleryDrag=false;galleryOffset=0;
        galleryRequest=null;
    }

    void PickGallery(int race,int direction=0){
        if(matchMode==1||!RaceStaged(race))return;
        galleryDirection=direction==0?(RaceOfUnity(race)>=RaceOfUnity(SetupPreviewRace)?1:-1):direction;
        if(choosingBotRace)botRaceChoice=race;
        else raceChoice=race;
        raceLoreScroll=Vector2.zero;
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
        var area=CouncilHeroSwipe;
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
        if(page!=Page.Setup)councilRules=false;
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
                if(prefab){
                    galleryStage=new LegendStage(race,prefab,false,GalleryShader(),Application.isMobilePlatform?800:1120);
                    RepairHydraUv(galleryStage.actor);
                }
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

    Texture2D councilVignette;
    static readonly Rect CouncilHero=new Rect(144,16,992,434);
    static readonly Rect CouncilHeroSwipe=new Rect(423,80,434,332);
    static readonly Rect CouncilPrev=new Rect(347,192,76,95),CouncilNext=new Rect(857,192,76,95);
    static readonly Rect CouncilArmy=new Rect(32,94,311,211),CouncilEnemy=new Rect(937,94,311,211);
    static readonly Rect CouncilSame=new Rect(966,355,252,71);
    static Rect CouncilCrest(int i)=>new Rect(209+i%9*96,441+i/9*70,94,68);
    static Rect CouncilListTile(int i)=>new Rect(38+i%3*(RaceGridCardWidth+8),94+i/3*81,RaceGridCardWidth,77);
    static readonly Rect CouncilListArmy=new Rect(874,94,178,69),CouncilListEnemy=new Rect(1059,94,185,69);
    static readonly Rect CouncilListSame=new Rect(912,486,302,77);
    static readonly Rect CouncilManualHit=new Rect(492,463,296,85);
    static readonly Color CouncilRose=new Color(1,.651f,.48f);

    // FactionEmblems, in AllRaceIds order: optical centre (image-space Y down)
    // and full alpha radius including bilinear footprint, in texture units.
    // Precomputed from the supplied 192 px art: no GPU readback on a phone.
    static readonly Vector3[] CouncilOptics={
        new Vector3(0.501791f,0.524635f,0.588035f), // chaos
        new Vector3(0.455923f,0.484966f,0.622794f), // elf
        new Vector3(0.486842f,0.520596f,0.517877f), // corrupted
        new Vector3(0.520982f,0.478009f,0.496728f), // human
        new Vector3(0.521708f,0.537841f,0.468363f), // orc
        new Vector3(0.488430f,0.488385f,0.499112f), // naga
        new Vector3(0.499990f,0.458535f,0.523765f), // northern
        new Vector3(0.500408f,0.561050f,0.540319f), // nightelf
        new Vector3(0.505445f,0.514564f,0.554382f), // undead
        new Vector3(0.513091f,0.524327f,0.462564f), // mechanical
        new Vector3(0.499932f,0.549197f,0.525476f), // nature
        new Vector3(0.508439f,0.492439f,0.514956f), // elementals
        new Vector3(0.526402f,0.571313f,0.568649f), // builder
        new Vector3(0.501549f,0.533246f,0.586711f), // nerubian
        new Vector3(0.481714f,0.514945f,0.540794f), // pandaren
        new Vector3(0.492256f,0.495096f,0.532745f), // centaur
        new Vector3(0.500768f,0.506953f,0.469239f), // pepe
        new Vector3(0.496543f,0.506652f,0.452299f), // blackhand
    };
    Texture2D councilSeal;
    Texture2D CouncilMedallion(){
        if(councilSeal)return councilSeal;
        const int size=192;
        var pixels=new Color32[size*size];
        for(int i=0;i<pixels.Length;i++){
            float dx=(i%size+.5f)*2/size-1,dy=(i/size+.5f)*2/size-1;
            float radius=Mathf.Sqrt(dx*dx+dy*dy);
            float alpha=Mathf.Clamp01((1-radius)*size*.5f);
            float rim=Mathf.Clamp01(1.45f-Mathf.Abs(radius-.965f)*43);
            float value=Mathf.Lerp(.069f+.075f*(1-radius),.886f+.105f*dy-.032f*dx,rim);
            pixels[i]=new Color(value,value,value,alpha*(.925f+.075f*rim));
        }
        councilSeal=new Texture2D(size,size,TextureFormat.RGBA32,true){
            name="War council medallion",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Trilinear,hideFlags=HideFlags.HideAndDontSave
        };
        councilSeal.SetPixels32(pixels);councilSeal.Apply(true,true);return councilSeal;
    }
    // ReforgedIconArt/crests.png: this first design is off the regular 6x3
    // grid. Its old tile lost 35 columns of feathers and two rows of tail.
    // Keep a local, native-resolution mask (including all four halo arcs).
    // It is independent of the shared visual pack and other screens.
    Texture2D councilEagle;
    bool councilEagleChecked;
    Texture2D CouncilEagle(){
        if(councilEagleChecked)return councilEagle;
        councilEagleChecked=true;
        // Match AuthoredIcon's precedence: loose art, the installed Windows
        // visual pack, then packaged Resources on mobile.
        byte[] data=null;
        if(!Application.isMobilePlatform){
            const string key="Frontend/FactionEmblems/human.png";
            string path=Path.Combine(Application.streamingAssetsPath,key);
            if(!File.Exists(path))path=MobileContent.Media(key);
            if(File.Exists(path))data=File.ReadAllBytes(path);
        }
        if(data==null){
            var asset=Resources.Load<TextAsset>("FactionEmblems/human");
            if(!asset)return null;
            data=asset.bytes;
            Resources.UnloadAsset(asset);
        }
        // Leave a custom or subsequently corrected visual pack in control.
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            if(BitConverter.ToString(hash.ComputeHash(data)).Replace("-","")!=
                "3D509B6361B9964A31E15D1B376486296FC20B1EF085D08744EF44C174336ED0")return null;
        }
        const int edge=256;
        byte[] alpha;
        using(var stream=new MemoryStream(Convert.FromBase64String(CouncilEagleMask),false))
        using(var reader=new BinaryReader(new DeflateStream(stream,CompressionMode.Decompress)))
            alpha=reader.ReadBytes(edge*edge);
        if(alpha.Length!=edge*edge)return null;
        var pixels=new Color32[alpha.Length];
        for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(243,204,132,alpha[i]);
        councilEagle=new Texture2D(edge,edge,TextureFormat.RGBA32,true){
            name="Council eagle",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,
            hideFlags=HideFlags.HideAndDontSave
        };
        councilEagle.SetPixels32(pixels);
        councilEagle.Apply(true,true);
        return councilEagle;
    }
    void CouncilSeal(int index,Vector2 center,float diameter,Color rim,Color ink,bool framed=true){
        var icon=RaceEmblemAt(index);
        if(!icon)return;
        var eagle=AllRaceIds[index]=="human"?CouncilEagle():null;
        if(eagle)icon=eagle;
        var tint=GUI.color;
        try{
            if(framed){
                GUI.color=rim;
                GUI.DrawTexture(new Rect(center.x-diameter*.5f,center.y-diameter*.5f,diameter,diameter),CouncilMedallion());
            }
            // Preserve the complete silhouette. Hover/selection change light, never scale.
            // The completed eagle has a different optical centre. On the two
            // large seals the wing span is 60% of the unchanged hit-independent
            // diameter, leaving both pointed tips clear of the rim.
            var fit=eagle?new Vector3(129f/256,121f/256,0):
                icon.width==192&&icon.height==192&&index<CouncilOptics.Length
                ?CouncilOptics[index]:new Vector3(.5f,.5f,.708f);
            float scale=diameter*(eagle?(diameter>=86?.66f:.74f):.414f/fit.z);
            float width=scale*icon.width/Mathf.Max(icon.width,icon.height);
            float height=scale*icon.height/Mathf.Max(icon.width,icon.height);
            GUI.color=ink;
            GUI.DrawTexture(new Rect(center.x-fit.x*width,center.y-fit.y*height,width,height),icon,ScaleMode.StretchToFill);
        }finally{GUI.color=tint;}
    }
    static readonly Color CouncilBronze=new Color(.61f,.49f,.31f,.85f);
    void DrawCouncilStage(){
        // Center cut of the existing 16:7 studio, not a stretched screenshot.
        if(matchMode!=1&&galleryStage!=null&&galleryStage.race==SetupPreviewRace&&galleryLoaded==SetupPreviewRace){
            if(!councilVignette){
                const int n=128;var pixels=new Color32[n*n];
                for(int i=0;i<pixels.Length;i++){
                    float dx=Mathf.Abs((i%n+.5f)*2/n-1),dy=Mathf.Abs((i/n+.5f)*2/n-1);
                    float edge=Mathf.Max(Mathf.InverseLerp(.26f,.79f,dx),Mathf.InverseLerp(.76f,.995f,dy));
                    pixels[i]=new Color(CouncilDark.r,CouncilDark.g,CouncilDark.b,Mathf.SmoothStep(0,1,edge));
                }
                councilVignette=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Council curtain",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                councilVignette.SetPixels32(pixels);councilVignette.Apply(false,true);
            }
            GUI.DrawTexture(CouncilHero,galleryStage.frame,ScaleMode.StretchToFill,false);
            GUI.DrawTexture(CouncilHero,councilVignette);
            float shade=1-Mathf.SmoothStep(0,1,(Time.unscaledTime-galleryStart)/.28f);
            if(shade>.001f)Fill(CouncilHero,new Color(CouncilDark.r,CouncilDark.g,CouncilDark.b,shade));
        }else{
            ResultGlow(640,245,656,484,new Color(1,.59f,.12f,.29f));
            CouncilClock(243,362);
            if(matchMode==1)CouncilText(new Rect(512,109,256,244),"?",143,CouncilGold,true);
            else{
                CouncilSeal(RaceOfUnity(SetupPreviewRace),new Vector2(640,243),230,CouncilGold,Color.white,false);
            }
        }
        ResultGlow(180,204,693,630,new Color(.94f,.603f,.15f,choosingBotRace?.05f:.147f));
        ResultGlow(1100,204,693,630,new Color(.9f,.23f,.14f,choosingBotRace?.17f:.065f));
    }

    void CouncilPickSide(bool enemy){
        choosingBotRace=enemy&&CanPickOpponent;
        galleryOffset=0;galleryDrag=false;raceLoreScroll=Vector2.zero;
    }
    void CouncilPickRace(int race){
        if(matchMode==1)return;
        if(!RaceStaged(race)){Notice("Эта раса ещё не перенесена в Unity");return;}
        PickGallery(race);
    }
    string CouncilFactionKey(int race)=>choosingBotRace?"setup.enemy."+race:"setup."+SetupRaceKeys[race];
    int CouncilOpponent=>matchMode==2||botRaceChoice<0?raceChoice:botRaceChoice;
    string CouncilLore(int race)=>race==BlackHand.Race&&LocalLegion?BlackHand.LegionLore:AllRaceLore[RaceOfUnity(race)];

    void DrawCouncilSide(bool enemy){
        var hit=enemy?CouncilEnemy:CouncilArmy;float cx=hit.center.x;
        bool active=enemy==choosingBotRace;
        bool can=!enemy||CanPickOpponent;
        bool same=enemy&&(matchMode==2||botRaceChoice<0);
        int race=enemy?CouncilOpponent:raceChoice;
        bool hot=can&&CouncilHot(hit);
        var accent=enemy?CouncilRose:CouncilGold;
        var ink=active||hot?CouncilIvory:CouncilSoft;
        if(Event.current.type==EventType.Repaint){
            if(active||hot)ResultGlow(cx,137,218,152,new Color(accent.r,accent.g*.8f,accent.b,.23f));
            CouncilSeal(RaceOfUnity(race),new Vector2(cx,137),86,active||hot?accent:CouncilBronze,
                active||hot?Color.white:new Color(.98f,.85f,.76f,.86f));
            CouncilText(new Rect(cx-150,187,300,29),enemy?"ПРОТИВНИК":"ВАША АРМИЯ",16,accent,true);
            if(active||hot)CouncilThread(cx,221,231,accent);
            CouncilText(new Rect(cx-148,226,296,76),RaceTitle(race),24,ink,true,true);
            string role=same&&!active?"Та же раса":AllRaceTags[RaceOfUnity(race)];
            CouncilText(new Rect(cx-162,303,324,32),role,17,accent);
            if(!active&&can){
                CouncilText(new Rect(cx-154,343,308,51),enemy?"Сменить расу":"Выбрать армию",18,hot?CouncilIvory:CouncilSoft);
                CouncilThread(cx,390,150,accent);
            }else if(!can&&matchMode==2&&enemy){
                CouncilText(new Rect(cx-154,340,308,58),"Зеркальная битва",17,CouncilSoft);
            }
        }
        if(can&&CouncilTap(enemy?"setup.enemy":"setup.army",hit))CouncilPickSide(enemy);
        if(!active&&can&&CouncilTap(enemy?"setup.edit-enemy":"setup.edit-army",new Rect(cx-154,337,308,72)))CouncilPickSide(enemy);
        if(enemy&&active&&can&&CouncilLink("setup.enemy.same",CouncilSame,"Та же раса",botRaceChoice<0)){
            botRaceChoice=-1;raceLoreScroll=Vector2.zero;
        }
    }

    void DrawRaceGallery(){
        if(matchMode==1){
            CouncilText(new Rect(237,397,806,52),"Обе армии определятся в начале каждого раунда",21,CouncilIvory);
            if(CouncilLink("setup.manual",CouncilManualHit,CouncilManual,true))SetCouncilMode(0);
            return;
        }
        GalleryGesture();
        DrawCouncilSide(false);DrawCouncilSide(true);
        if(CouncilLink("setup.prev",CouncilPrev,"←"))StepGallery(-1);
        if(CouncilLink("setup.next",CouncilNext,"→"))StepGallery(1);
        int preview=SetupPreviewRace;
        int hover=-1;
        for(int i=0;i<AllRaceUnity.Length;i++){
            int race=AllRaceUnity[i];var r=CouncilCrest(i);
            bool active=preview==race,available=RaceStaged(race),hot=available&&CouncilHot(r);
            if(hot)hover=i;
            if(Event.current.type==EventType.Repaint){
                Color accent=choosingBotRace?CouncilRose:CouncilGold;
                if(active||hot)ResultGlow(r.center.x,r.center.y,111,95,new Color(accent.r,accent.g*.86f,accent.b*.59f,active?.60f:.26f));
                var ink=!available?new Color(.5f,.51f,.54f,.46f):active||hot?Color.white:new Color(.90f,.89f,.87f,.86f);
                CouncilSeal(i,r.center,59,active?accent:hot?CouncilIvory:CouncilBronze,ink);
            }
            if(CouncilTap(CouncilFactionKey(race),r))CouncilPickRace(race);
        }
        if(hover>=0&&Event.current.type==EventType.Repaint){
            ResultGlow(640,405,557,73,new Color(.002f,.007f,.012f,.94f));
            CouncilText(new Rect(393,387,494,34),AllRaceNames[hover],17,CouncilIvory,true);
        }
        if(!choosingBotRace)DrawRaceDescription(new Rect(36,341,303,82),CouncilLore(preview),CouncilStyle(15,CouncilSoft,false,true,TextAnchor.UpperCenter),ref raceLoreScroll);
    }

    void DrawCouncilList(){
        int preview=SetupPreviewRace;
        bool random=matchMode==1;
        if(!random){
            if(CouncilLink("setup.army",CouncilListArmy,"Ваша армия",!choosingBotRace))CouncilPickSide(false);
            bool was=GUI.enabled;GUI.enabled=was&&CanPickOpponent;
            if(CouncilLink("setup.enemy",CouncilListEnemy,"Противник",choosingBotRace))CouncilPickSide(true);
            GUI.enabled=was;
            if(choosingBotRace&&CouncilLink("setup.enemy.same",CouncilListSame,"Та же раса",botRaceChoice<0))botRaceChoice=-1;
        }else{
            CouncilText(new Rect(881,203,355,92),"Случайные расы",25,CouncilGold,true,true);
            CouncilText(new Rect(885,295,343,98),"Обе армии определятся в начале каждого раунда.",19,CouncilIvory,false,true);
            if(CouncilLink("setup.manual",CouncilListSame,CouncilManual,true))SetCouncilMode(0);
        }
        for(int i=0;i<AllRaceIds.Length;i++){
            var rect=CouncilListTile(i);
            int race=AllRaceUnity[i];bool available=RaceStaged(race);
            bool selected=!random&&available&&race==preview;
            bool hot=!random&&CouncilHot(rect)&&available;
            if(Event.current.type==EventType.Repaint){
                if(selected||hot){
                    ResultGlow(rect.center.x,rect.center.y,rect.width*1.68f,rect.height*1.7f,new Color(.98f,.57f,.15f,selected?.33f:.17f));
                    Fill(new Rect(rect.x,rect.y+8,3,rect.height-16),CouncilGold);
                }
                CouncilSeal(i,new Vector2(rect.x+36,rect.center.y),54,selected||hot?CouncilGold:CouncilBronze,
                    available?Color.white:new Color(1,1,1,.38f));
                GUI.Label(new Rect(rect.x+72,rect.y+3,RaceGridLabelWidth,RaceGridNameHeight),AllRaceNames[i],available?raceNameStyle:raceNameLocked);
                GUI.Label(new Rect(rect.x+72,rect.y+51,RaceGridLabelWidth,RaceGridTagHeight),available?AllRaceTags[i]:"Перенос впереди",raceTagStyle);
            }
            if(!random&&CouncilTap(CouncilFactionKey(race),rect))CouncilPickRace(race);
        }
        if(random)return;
        preview=SetupPreviewRace;
        if(Event.current.type==EventType.Repaint){
            var portrait=RaceArtworkFor(preview);
            if(portrait)GUI.DrawTexture(new Rect(928,171,259,164),portrait,ScaleMode.ScaleToFit);
            else CouncilSeal(RaceOfUnity(preview),new Vector2(1057.5f,253),157,CouncilGold,Color.white);
            GUI.Label(RaceListHeading,RaceTitle(preview),raceSetupTitleStyle);
        }
        DrawRaceDescription(new Rect(900,401,324,69),CouncilLore(preview),CouncilStyle(16,CouncilSoft,false,true,TextAnchor.UpperCenter),ref raceLoreScroll);
    }

    // Deflated bottom-up coverage from the stock atlas, x=78, y=51, 256x256.
    // Pack as a local resource like ClassicWispBody040 so the existing Windows
    // visual bundle and the offline mobile project use the same complete tile.
    const string CouncilEagleMask=
        "7Z1/aE7fH8DPQvPJQp+tbdlCCJEttMm0ybJPplkImViE0GdCJkIIsUy2EKFNCPmIkK3Rh0yItU8m1izTiNCm0bZszXrOt3vvc+8959xzzj331+Px" +
        "fZ7XX8+Pc8+953nuPed93j8BCBMmTJgwYcKECRMmTJgwYcKE8ZaM3ND+hRtegVAmCXYlgRDmBITXQegyrAdC30QQsuyFEMJzIFSJ/iaNvyMRhCgr" +
        "pOFDWApCk4gXyvjfg9BkvjJ8CAtBSFKpjr8GhCIT1OFDmA1CkN36+C+C0CPyjT7+zwNAyJGrDx/CjSDkOIuO/ykINYZ8R8cP00GIsQobPjwFQoyH" +
        "+PibQWgxER8+hAtASLGZHP81EFJUk+Nv6QdCU/ZVWQJCiLXG8Z8HIcR14/hDaQWI+2wcvy8NhAxZxuGHlBZkK2385eB3J+mtoDXvEm38z8SOvV0M" +
        "gpOUZxAWiTWtpY3/Ux+hYyHs2RsBgo4EWZtXK9R2ZAdt/HCqyLEZctPdIMgo8Y8hRqRxDnX4cKXIsaeUtj1BZTefp/2hedTvB1HtHiT7RE71RW39" +
        "JGh0ZoPv6mMoo7bY1jgLfbuJPv6T2DFnVtF6ikPaF4CgoAAdw1tqk6i3sC5Ff7uLPv4LyBHb4VdqT+vRAx4HwTw44Ck+iL7UVlcghJe1d3vMxr+g" +
        "nSUO3MAPmQt+MdnkIFLZ2q4fM1Gzt5Gz/q+j5M2x2hjnI3HMxeCY9nU2UdvFfZK/PKq8204f/ylUNcIwihoO+kjMrQHlqeDwNW13faz0Zg19/EfQ" +
        "Pkvo/UxqMByGTa2BJAFXYUMIr0aaPSc90m09mz7+XQCAeP9K2jOM1dOMt7bWTfeZQl5Hc5qIwmstAJPp418NQJr6uorT1eqfxIEPwC9gHnn56wRX" +
        "yS0gXpkNSGaC5dprvnj3D3Fk60AQaDYQl1BtcgkD9Ad3KfiXNvz22CXCyqDp3cTBzMfFI3Za1l4e1BtvOk4bf9sJ/bX5/uYqcXRgtUf78JM3xJsf" +
        "kvQDCtMjINjpz4rCHBA4DuGnPiZ00Bnx8auSEBdyFpkBftHwF4odNcUnPP5osR7v4UdN/CU3/7cRoscJ3wCXRHsswo+bAAI/89eJH5jSIzb8n9HW" +
        "XegUAuFJOhc7I09OMUCd9p0pgif3okd2ey8HJNu7U2USyN0ble8O/Ei+AI+JwC71jFOrN3sbJEzU10A6EmHbrytWj+7/ynz47VY7HYQJFqeBl5Sh" +
        "p7pj/XhMfUXHuhkoHjs+H3jHYvREL2x0MNCweSXxjbbe63isB+H12NkP/c5WF1vMxm9pQVHRts0Sb4BXvEPO0sFUdXAZ3Mwffu9IW90uQPs4BLzh" +
        "NHqSIebt+0ZRPtzGH7+uJNZB5NpIofvKG2fKqUKnuKJbwF79Rfk+9gNv+D00CW7fS+3l4Sms8yKbZ9jmiV2gDTnDBlajHKhthe9/709rwTB+KPxD" +
        "O2IEvK2+3Nst5FEmtH+0CPoDVzBbXYND/a8K4b/YNwknlZk9mncDJMtNZt/EO23TzIo74WTmqVs81QlPQnr/xm72AU5XXiS0wLv4V2X+0TG0/7pE" +
        "sRluITtV9WGXOW5i6UhHLa4/Ae+FNtoztC1BEYQtuGliGXwewXJ+8pMpfZ8Ke1OI+x9C/7LwlWEWlClFejoA3GWjWN/LtE3oPUNYz1IIV5GBLziK" +
        "8H4G/kgz7PLny6/GQgg5F/mfZ7qAgUjPrznt1kEIt8mvpNg+/DHeBf0zwhDWNlBWJPX7BuFm9LhISW2wWn5ZwTSwyoxG+qoGboKaXXkGt5VSgzHS" +
        "K3mng93HzzQXF6r7l6pKkcwq9QaxI097wnly1zaPHMpRd939pkE93/4AADwnhVl567OeJwSuAZpxUHmJeMrLT0S79Eo0qqBZzJ1KCH+gqgRn/gEA" +
        "9GmV2rwfAMBtufVy7ZsYeXlaytkF1CMqrc5oXOzwSXd9lbmH1XBExaaf2yno9mIev2m53KhlDFioNNdEwEfSux7/ypGA6Sz8+B/6UcqPod7mjzW3" +
        "ktMCVjZUxeZeWLF8LyuYpeuIUfyTfuapU4bi1ZrzUn6jSQRHjMPXplXFOPZFflSG+Kf0uSBOcTLqMLtW+QZUWAzcF33GmzVWTXtX7vtf1G7N3fOS" +
        "1E1gG1aFrep3qer/d2Hn+S7l5X+5p7rY+yPWFIjNog5QbkHB3fk1yAZZkwwWUESdUApJRXmPj+YjRafebe+gRORCzN0bJQmIwesYTrNDxErJgO5f" +
        "iII4l9wHLuv8RNTdqBCGUYZuB+NaCAu+tGZqnGf18cnaYuWGUbgPcnqO7KXBcO4gTdqosG5U27LugCRrOtZT7obqiHXH2ODX4j/eNOzLXmVryHSt" +
        "saTb1QPLewXs8uK9Qao+w9Q5QKUBV4fJ0gz9wcJ/Gx1EKhS0ippICwIM0zu7J3rMIllQNfBRVY0YTJe+WQLu0e9o6jQaibpzzEPgFMRXc5LwQYMK" +
        "dTtRW5X2MH+bDsA4tc1MdGxr/R/GZiLb47qsjXc0x/Lq9YJ3HwAA8cfWTudc591k6bjMveev3fzn9Jb0KAB0v6ZNaz8W4I78eOzLs89XXmMRsYNS" +
        "Vu45VrJjviW1OHJrEZoky0gaBz/YptwaqZ3IWEspdmTF3y26BvnEVNIT+tOeA7ccfH1OuhmG+urUzSbUqVDRjKxCFWOaytcOSOdMhbkYrS5ZlhMw" +
        "Z6WbEXGY3wKEvbG4N48z2T1VdzXa6aijJNfik6eijwB8bRBwKm6i795i4qATx2xnK8AB/Q9yOeEDH6du/fp1w1FO+tE3U4/cj/jm0KHoe22Tqj9e" +
        "fpWTU7Wvtj23ySJL4+90GtVQ74otDPH1cuxZZcH9028IccdW3fiHG718cHpBIJpt9jFgza2Mhi5y+a1uDvc+LgRn5wsPv835yeJbLKhMBLb+9jvR" +
        "uSg6ftGNjtgK6A+6cpakRyiu14QBqA2Vg2W3OhpHXRCBdRf7Vg9cZ1lwrOu2njZ2KJUZh61v/SVyzm6YTp90T4qMn662H5i+4qQcPCfIDDv7dgK/" +
        "krrjxS1rHkWvIKy/sFo2gxI0mQ+f5lWZvLHiLYTHLV3E9n/VLYe03bJFJ/xad27djOH9bK0bX2+tH8P5Vxh0GdQcU4sfd1u+ByXiUpYV33n7036c" +
        "+OrZQ+0ZUZP9m522m0tN4qYMZBEH5N7stuMWrhGdvNKNuZtC/9FZK3YdOXFsf8H8JPIOOaaNp5YwwxL7fhMted5DpjFncPKctXuPnTl9dNvydCsT" +
        "gzuM3X76+Tf9pn11aS0+yyIuHncxl60R3Cgg3Gab85i1I0zdeqtZN5L5Gu+eHQsCSqoh9Ln1UjYjSKZ3B/LFHO7f3zZYb9n3OMMrflRRHXlcx+6A" +
        "p49baHTiuDuXajOH8M5gTsQ8hq6vTEbsWBAu0z4fW2IIu4bnkZ8tYMSeM15+ZRY9v+cH7RlAbmkamoF5DpYjR4uHHXoU0yPJdCvOUYEnH3WJ9VMe" +
        "S7sBlLh3yZOIjN0maKGnR1WVb8sR9waVJocqTgcMkxzSCD7k0Ve6HPnT1WJ7n7/xD/3id5TiXYPz+M9fNnxjBCLUC1oMJn18cmlhywbKVTdCMjMC" +
        "AFmNlPa/OnEu7Q+tla01t8iPswAYZXx6CT5QQpt9bL9hVr6NX5gHQVLfzTY+whB2TxDRgqaRQZ1+t1EsX7b7Pm72wWJPVP4GINbg5FYLis3HXzjY" +
        "8NFiAKKIWGeF4EgChujadPZRctzCu9TEdzjPVMcxHQDiaI8+I0WQRwyZsnRH8dFjpUV7CrLH4dt7aj6bUvO5XpB6EPPRdPixSbM3FJddvHzx/LGd" +
        "S9JcTofRJ/3gI8xhqfF60YLh+vc7aJe3IU4o3Nec1X3RwDOKSjJm1v4HeDKEztrDM11bF5OLDfK2RE/l5gncXV2h8QGwRR4uShHm+D8XXqKnk/lY" +
        "7srzkUJN1unn4ZaRFG8eFTJJi030fSaCX6ubUvqJd3lLncbBTOb5c0r4Tio+zdQJyjsU74j5FPkT56WjMIBBRKYPOickNddwGEikiMCIVapbMZfr" +
        "NgKK/RRQ9jc0fh5OoMtBXvFDCjURiKVX2G7zIWCk6aPxrfBPltufFySADJN9NCexpjDjJ87ZefFZs1jamre5cnRSQJhjpkXU+PSsrDB3mlBiXRZ9" +
        "U1eeqaEn7MU5WWC6uXGHS3NEBIuulxc2zHBLBhixroIbtyzTLvIruYCAWPHl/hYHZm8qUWtuEj7rwcqPR1tc8HumELuFE5kQLDQXeVlRd3alS0Kd" +
        "N/ieCvqI22fKPfE8ZgGm+6ZjvyER0u4QzpvBQe91eu5hD0hVojuDiuqA/PcqaUE2E74UTELoHvnmAkHAaHPgmy9G/6HJ07Nzc3Oy0pKHq66QJRYy" +
        "enqKln+zb1xSxl+zsqanjotzzx6amF1U/RGd8bpeV57ctGhcXzDuDgwCqtMBiEpafPDigyYkbrT9adnGKeIhMwwiMq8yhfqOquWTMKf1X8P5GXNK" +
        "axiZJbuurXAiCY4uabOjmgoo7Ui8L5VbdteF4RT79m/JKzupgQfoDpS/Pw2W74E5/nj7/xcqE+3nefz/wEIo7FDTLI2/IxWivoyZHl2Ar6XuOtWS" +
        "hPBi171mr3bYTQI5C9nhxw5pPp8vRWLF8FfMrgRJ6JhZZqzy4QY/RDQjcgonl+m4rGWC4ltUtNRio/a5ZDzF6JrocpyWED1HI6iBKUawsg/5PMue" +
        "TdrNjEHmDtqWuYxn7NrPaUqklVwnmDDdAs38wLqRrp9QdfzTSDS6b7JT6rq/v+DGw0aYZKe1Tq2xSh3bB4hSPZJwBHSBE5zxX6Ad4Ov9+dOuwo9W" +
        "1ZuI/NfppnmtsFKh2IcdyoZ4rLW/e3KtZFv+3KnjE6MHREYOShg7NWf55oOnbz3/aGF5VjwhSVg+kNWipbLZ/Gx9ce/qyd3rFmZOGjNixPCRY5Kn" +
        "ZS8pPHqr9r2uq3kTyU9v/e7Gjgx+QEHy2itCMxORzXaQf/ldymjOSKoreAc0lRdw4yAS/9pZ8RlJQGHkDoRNxxeYl5UctfiInM3ODEOqvu2VhdPj" +
        "AYimL2zdrEh1MT+yxpIF5nucuPyzddBHj6+Me7Tc1FEgYqox9oCJJMvh7Iew5XEaow4GO6+ouGG9uWyuqc4rqtRm9diJh+qcbrh2wl4Ii/S4QhR2" +
        "fFdfK6eFDXsdJ72hkHqYntSICT1dzglDbjuNq+yTc1ImU2kvddf6HVVsXR2iR6ygRDLTw/HGbyz7aEpHkfHxs0mGHT/GVsZzmMJcPnnxjdyk6Sxq" +
        "XLGI5VKdT005yOqPUfyXX/Oun61rgK/9ycjtM1UgYpcKe6vNEn98PPMt1QVWgFr73n9q3V5bvGfbnwazflKWXEIrt+hUBnUxXp8KL3sXK73fVyxB" +
        "YAQzCalFvicHImMLATfvGn3917PAScQRwrMTpaCSddsqZoYlLtO4XbPspu1KkJxEFZFwSiByhI3VOl2SW70zZ0a6KB6fOSU3e8pkMI6p2mo7NX9o" +
        "BACZL8gcQMLJU6gQpSjMSXLm5NTCWP2XPWrr7IU9b/iehN2URPPMoglivLbmCepUDcisjTWusrOzx87E7VQR9BUJ1zFllsOTEaVfMNZ9hz4bSaA4" +
        "eaXF+JwQuOFz03RHm8bA0sQB50ap/0SyN5P53qnUmO6G+OmiMoVCF/DqKcB0Pm5/705epT5ct6Z3B8aMum52KZ/NvI8E9jNqJLyKv6ACh63xs89w" +
        "DWdiXmJsnXvbuflRAGSau33pyziL8Qbpope4dqVwAoLprw4rpTs8uRDNIovhE7H/sRJ0vD4wiUwuzALN98GESITxZSwA2z9xZ1CBEDN/qp9FD+hf" +
        "V5pfVh+qoPlyY5z4NGzqadAve++lC7gM+EAWGGK0CIo9tOOMkcEGnqh7iFVN9iRhiqrp8x4tg5CA3+8Js0yRqVeNcSI10uIUvUbRLzZcYU2fMwUm" +
        "Ts0RNpGyf+kYbaHQk8I9PTf5UKW4CYfPK8x+3xHXqItHZ68qFTVxldBx+6wI+/PqrO4EyMIsJ5DE26b3fpVAJpLNSD59KiVmPcw300LXII4uo8hS" +
        "EnydWH+sbbdSr8yYU5dGT6lgitQJO2otLHs0orDc6Ua+oY4ukQcsCAGomuUT7lJOzT+h8V7NYC/EoPWs/9Anlq44cjtXBPPhZXq2o0l3uEESuuNX" +
        "C7GGc12d66wnoohfe4OSEPaJf5kRYDXXHkE8icg9wMsimKG1Wkl8w1OBP7EbZx+fs6P89qMXTe/eNze9enKjeKk1J8XlPF8q4pr6ax6NTZzHVH2u" +
        "dltYeavxYo0BJe+78PYBjH5mWsFsgLLHuBkrLhI/chRb65wlbE2KofjP4h6TVMay1uPHNHFv2Bq3g0xtsIIZdWvc8Mse7Y39eXpZyvTAUr28dSNP" +
        "sQuwFmZKrbp06YFhJnN9IFdoIRnH6N7SiucpUdfEDSpH2UmjBtBrXNAdMW85rNDgLumtjEQBRrLgdUYnoy4I5yzuIGfXXw41sWwLrQJ7qkGzYFkZ" +
        "VgyCj2F1djYTplAUSm9sJ5T2FloWKqe5ISl7Ps9jLW0zQqsd5Vr9I4M2qNHl1GJezwLOKsBt5pWpDEbGkt4qbXolYed//88ZIOghoxY3OuiLSMT5" +
        "KKjWfMEp66Wo2YdCPSULa/AzDt8VYrUVLYHnNGOLPMedL7M2KGbWBBxY70L2KyJU5esIVquE50KGBZfp+wT+YCubLyNX/tF2cnDEoMgu/7VBniPf" +
        "YbU9vWe8nH2iKkLEwGjXDVKpxG7izqWqRnodViyzRr7fWtA+TWDqptqSBNBLiR9mNUlsoMTuec8p06AJAHJ8TksAaimHmRumAkwDeY8VWOIyWJlQ" +
        "dn03zYenw+az2WkqQVSiFwLhd0fJNkVZQii+mdpnzWXEWvUelTj/0bzyMaQx3Lw8vWPOi8t30y2VzWb8fHyTMemW94Xu9u8ai0knF+7YMpQ5YJ+t" +
        "UymB0IVWlY9VTEHBOaOrLHqaTPNRistb2UsyZ352uHyn/YJzJpSQu/FW06o3M+wXlDssKDumGRTwrc6K7jJYYgjOraKp9whyJYOOrfOVix74pzEX" +
        "baO9KYfDzCeGk+AOsiz+tjv+q7BOtOkRSuCFqwnZplLyi4sutvtsjv8hFC9Cm2e8PPiQrNhlm8wKo1PWc1p5PTp1FEOQAP+SNnAew2geZ082uiER" +
        "rnhMiT4/YqGD0UdsXYaW3F+MAsoPAD+ddqgxm7DfqNOF8F1AK18IMoHuIvKq1LaDwPgdD6neiMWO89p5Qx49rKOn5rCNu2Da7qd0R9vbXoT3usMf" +
        "zJTxr8pXWJALRy8pY0UfvXZtVvWEofTYdon2mjNrUkzv3Li/Nl+uZTr2tG+2V5AzgCT9w/wFIOxpfnBqF/P+zd517tl7XnDI4cAXurRBukmAB1Mc" +
        "N3ENPebhzspdMng1Y4hSngh6sVMjvXKVkd+G8YfYrmkl1rMONh+wEr4VFMRsYKWIZupjWamxKlYIbPSCkKyjVO88pkZpI611/W4v8/l7TPS8c9/F" +
        "N27GQnINxzKCfsEzIX7pGVxx4WPKw1n44BtLcoJU0LXIwKyD1bog/4FZjxtJddV1/0DGb2FtF2VMfvkLxWjVYJZ978v90gW/zVJvgT5jcraee9DC" +
        "TnMx6M3LG8X5k70p3hIs8JKwRgXIghYmTJgwYcKECRMmTJgwYcKECSX+Bw==";
}
}
