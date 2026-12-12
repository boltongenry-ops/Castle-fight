using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    static readonly Rect SetStoreShelf=new Rect(40,162,730,490);
    string storePurchasePending,storeReveal;float storeRevealAt;
    bool arsenalLegacy;
    AudioClip setRevealChime;AudioSource setRevealAudio;
    Vector2 setDetailsScroll;
    internal static bool SetProduct(JObject row){
        if(row==null)return false;
        string id=(string)row["id"],kind=(string)row["kind"];
        return WardrobeCatalog.Suite(id)!=null||id==MemePackId||kind is "frame" or "avatar";
    }
    void OpenSetStore(bool arsenal=false,string item=null){
        OpenProgression(true);Workshop.collection=arsenal;Workshop.category=2;Workshop.wardrobeFilter=0;
        arsenalLegacy=false;Workshop.item=item;setDetailsScroll=Vector2.zero;
        StartCoroutine(PreparePrimarchArt());
    }
    List<JObject> SetStoreProducts(){
        return ((JArray)progression.Catalog["items"]).OfType<JObject>()
            .Where(row=>Workshop.collection?AccountOwns((string)row["id"])&&(arsenalLegacy||SetProduct(row)):SetProduct(row))
            .OrderByDescending(row=>WardrobeCatalog.Suite((string)row["id"])!=null)
            .ThenByDescending(row=>row["model"]!=null).ToList();
    }
    Color SetEdge(JObject row)=>WardrobeCatalog.Suite((string)row?["id"])?.Edge??CosmeticColor(row);
    void DrawSetArt(Rect rect,JObject row){
        var suite=WardrobeCatalog.Suite((string)row?["id"]);
        var image=suite==null?null:OutfitTexture(suite.Key+"-store-banner",false)??OutfitTexture(suite.Key+"-shop-banner",false);
        Fill(rect,new Color(.025f,.039f,.033f,.94f));
        if(image)GUI.DrawTexture(rect,image,ScaleMode.ScaleToFit,true);
        else if(AuthoredShopIcon((string)row?["id"]) is Texture2D emblem&&emblem){
            float size=Mathf.Min(rect.width,rect.height)*.87f;
            var crest=new Rect(rect.center.x-size*.5f,rect.center.y-size*.5f,size,size);
            GUI.DrawTexture(crest,emblem,ScaleMode.ScaleToFit,true);
        }
        else if(WardrobeCatalog.IsWardrobeProduct(row))DrawOutfitImage(rect,row);
        else if(row!=null)DrawWorkshopIcon(rect,row);
    }
    void DrawMainStoreLinks(){
        if(MainNavigationButton("shop",2,"Магазин"))OpenSetStore();
        if(MainNavigationButton("arsenal",3,"Арсенал"))OpenSetStore(true);
    }
    void DrawSetStore(){
        EnsureCampaignStyles();EnsureRaceStyles();
        bool outerEnabled=GUI.enabled;GUI.enabled=outerEnabled&&purchaseConfirm==null;
        var state=Workshop;
        AtlasSurface(new Rect(20,18,1240,684));
        Text(44,34,530,48,state.collection?"Арсенал":"Магазин",atlasTitle);
        WorkshopCoin(new Rect(787,40,31,31));Text(829,34,196,45,AccountCoins+" жетонов",new GUIStyle(label){fontSize=21});
        if(AtlasButton("store.back",new Rect(1060,36,174,45),"← В меню")){MainMenu();return;}
        if(AtlasButton("store.shop",new Rect(42,103,185,43),"Магазин",!state.collection,artwork:AuthoredShopIcon("store")))OpenSetStore(false);
        if(AtlasButton("store.arsenal",new Rect(239,103,185,43),"Арсенал",state.collection,artwork:AuthoredShopIcon("arsenal")))OpenSetStore(true);
        if(state.collection){
            if(AtlasButton("arsenal.legacy",new Rect(438,103,218,43),arsenalLegacy?"Только комплекты":"Все приобретённое",arsenalLegacy)){arsenalLegacy=!arsenalLegacy;state.scrollY=0;state.item=null;}
            if(AtlasButton("arsenal.clear",new Rect(1002,103,232,43),"Снять всё"))UnequipArsenal();
        }else Text(454,109,778,33,"Легендарные облики · рамки · аватарки · стикеры",new GUIStyle(small){alignment=TextAnchor.MiddleRight});
        var rows=SetStoreProducts();
        if(!rows.Any(row=>(string)row["id"]==state.item))state.item=rows.FirstOrDefault()?["id"]?.Value<string>();
        float height=Mathf.Max(SetStoreShelf.height,Mathf.Ceil(rows.Count/3f)*228);
        state.maxScroll=height-SetStoreShelf.height;state.scrollY=Mathf.Clamp(state.scrollY,0,state.maxScroll);
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!state.dragged;
        state.scrollY=GUI.BeginScrollView(SetStoreShelf,new Vector2(0,state.scrollY),new Rect(0,0,706,height)).y;
        for(int i=0;i<rows.Count;i++){
            var row=rows[i];string id=(string)row["id"];var rect=new Rect(2+i%3*236,i/3*228,224,216);
            var edge=SetEdge(row);bool selected=state.item==id,owned=AccountOwns(id),equipped=WorkshopEquipped(row);
            AtlasSurface(rect,true);DrawSetArt(new Rect(rect.x+10,rect.y+10,204,115),row);
            var icon=AuthoredShopIcon(id);
            if(icon){
                var badge=new Rect(rect.x+13,rect.y+14,43,43);
                GUI.DrawTexture(badge,icon,ScaleMode.ScaleToFit,true);
                Border(badge,edge,1);
            }
            Fill(new Rect(rect.x+12,rect.yMax-5,rect.width-24,2),new Color(edge.r,edge.g,edge.b,selected?1:.4f));
            Text(rect.x+11,rect.y+131,202,48,(string)row["title"],new GUIStyle(label){fontSize=19,wordWrap=true,padding=new RectOffset()});
            Text(rect.x+11,rect.y+181,202,29,equipped?"Надето":owned?"В арсенале":WorkshopPrice(row)+" жетонов",new GUIStyle(small){fontSize=16,normal={textColor=owned?new Color(.62f,.83f,.51f):AtlasIvory}});
            if(Button("store.select."+id,rect,"",false,GUIStyle.none)){state.item=id;setDetailsScroll=Vector2.zero;purchaseConfirm=null;}
        }
        if(rows.Count==0){
            Text(24,62,662,48,"Здесь будут ваши комплекты",heading);
            Text(24,123,660,96,"Завершайте матчи, получайте жетоны и открывайте комплекты в магазине.",new GUIStyle(label){wordWrap=true});
        }
        GUI.EndScrollView();GUI.enabled=enabled;
        DrawSetDetails(progression.Item(state.item));
        Text(46,662,1178,28,"За завершённые игры: от 3 минут · победа и поражение · +100 за первую победу дня",new GUIStyle(small){fontSize=16,normal={textColor=AtlasMuted}});
        GUI.enabled=outerEnabled;
        if(purchaseConfirm!=null)DrawSetPurchaseConfirmation();
    }
    void DrawSetDetails(JObject row){
        var frame=new Rect(790,162,444,490);AtlasSurface(frame);
        if(row==null){Text(812,350,400,80,"Выберите комплект",new GUIStyle(heading){alignment=TextAnchor.MiddleCenter});return;}
        string id=(string)row["id"];bool owned=AccountOwns(id),equipped=WorkshopEquipped(row);
        DrawSetArt(new Rect(804,175,416,220),row);
        Text(812,406,400,58,(string)row["title"],new GUIStyle(heading){fontSize=28,wordWrap=true});
        var viewport=new Rect(811,473,403,83);var style=new GUIStyle(label){fontSize=18,wordWrap=true,padding=new RectOffset(0,5,3,7)};
        string text=(string)row["description"]??"";
        float height=Mathf.Max(viewport.height,style.CalcHeight(new GUIContent(text),378)+12);
        ScrollTextByTouch(viewport,ref setDetailsScroll,height-viewport.height);
        setDetailsScroll=GUI.BeginScrollView(viewport,setDetailsScroll,new Rect(0,0,379,height));GUI.Label(new Rect(0,0,375,height),text,style);GUI.EndScrollView();
        string race=row["race"]!=null?RaceTitle((int)row["race"]):"Украшение профиля";
        Text(812,561,400,28,FitAtlasLabel(race,400,small),small);
        bool busy=storePurchasePending!=null||HasEndpointToken&&!HasNetworkProfile||
            (string)AccountHub.operation?["type"]=="profile_cosmetic"||AccountHub.changes.Any(c=>(string)c["type"]=="profile_cosmetic");
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!busy;
        string kind=(string)row["kind"];
        string action=owned?kind=="stickers"?"Открыть стикеры":equipped?"Снять":"Надеть":"Купить · "+WorkshopPrice(row);
        if(busy)action=HasNetworkProfile?"Обновляем коллекцию…":"Подключаем профиль…";
        if(Button("store.action."+id,new Rect(812,602,400,41),action,true)){
            if(owned)EquipSet(row,!equipped);
            else if(AccountCoins>=WorkshopPrice(row))purchaseConfirm=id;
            else Notice("Недостаточно жетонов. Их можно заработать в любом режиме.");
        }
        GUI.enabled=enabled;
    }
    void EquipSet(JObject row,bool equip){
        string id=(string)row["id"];
        if(!AccountOwns(id))return;
        if((string)row["kind"]=="stickers"){OpenWorkshopStickers(id);return;}
        if(CloudProgression)QueueAccountChange(new JObject{["type"]="profile_cosmetic",["item"]=id,["action"]=equip?"equip":"unequip"});
        else progression.Equip(id,equip);
    }
    void UnequipArsenal(){
        var rows=((JArray)progression.Catalog["items"]).OfType<JObject>().Where(row=>AccountEquipment((string)row["kind"])==(string)row["id"]).ToArray();
        foreach(var row in rows)EquipSet(row,false);
        Notice(rows.Length==0?"Нет надетых украшений":"Возвращаем стандартное оформление");
    }
    void DrawSetPurchaseConfirmation(){
        var row=progression.Item(purchaseConfirm);if(row==null){purchaseConfirm=null;return;}
        Fill(new Rect(0,0,1280,720),new Color(.008f,.014f,.012f,.84f));
        AtlasSurface(new Rect(325,150,630,435),true);
        Text(358,176,564,49,SetPurchaseTitle(row),heading);
        Text(358,235,564,58,(string)row["title"],new GUIStyle(heading){fontSize=29,wordWrap=true});
        Text(358,305,564,71,"Стоимость: "+WorkshopPrice(row)+" жетонов\nБаланс после покупки: "+Mathf.Max(0,AccountCoins-WorkshopPrice(row)),new GUIStyle(label){wordWrap=true});
        Text(358,390,564,45,"Покупка сохранится в вашем арсенале.",small);
        if(Button("store.purchase.cancel",new Rect(358,475,270,54),"Отмена"))purchaseConfirm=null;
        bool enabled=GUI.enabled;GUI.enabled=enabled&&AccountCoins>=WorkshopPrice(row)&&storePurchasePending==null;
        if(Button("store.purchase.confirm",new Rect(645,475,277,54),"Подтвердить",true)){
            string id=(string)row["id"];purchaseConfirm=null;
            if(CloudProgression){storePurchasePending=id;QueueAccountChange(new JObject{["type"]="profile_cosmetic",["item"]=id,["action"]="buy"});}
            else try{if(progression.Buy(id,out var error))ShowAcquiredSet(id);else Notice(error);}catch(System.IO.IOException){Notice("Не удалось сохранить покупку");}
        }
        GUI.enabled=enabled;
    }
    void StorePurchaseReply(JObject operation,bool ok){
        if((string)operation?["type"]!="profile_cosmetic"||(string)operation["action"]!="buy")return;
        string id=(string)operation["item"];
        if(storePurchasePending!=id)return;
        storePurchasePending=null;
        if(ok&&AccountOwns(id))ShowAcquiredSet(id);else Notice(AccountHub.result);
    }
    void ShowAcquiredSet(string id){storeReveal=id;storeRevealAt=Time.unscaledTime;CloseAccountOverlay();PlaySetAcquisition();}
    void PlaySetAcquisition(){
        if(!setRevealChime){
            const int rate=22050;var samples=new float[rate];float[] notes={523.25f,659.25f,783.99f};
            for(int i=0;i<samples.Length;i++){
                float t=i/(float)rate,value=0;
                for(int n=0;n<notes.Length;n++){
                    float age=t-n*.09f;if(age<0)continue;
                    float envelope=Mathf.Min(1,age/.012f)*Mathf.Exp(-age*5.5f);
                    value+=(Mathf.Sin(age*notes[n]*2*Mathf.PI)+.22f*Mathf.Sin(age*notes[n]*4*Mathf.PI))*envelope*.15f;
                }
                samples[i]=value*Mathf.Clamp01((1-t)*10);
            }
            setRevealChime=AudioClip.Create("Set acquisition bells",samples.Length,1,rate,false);setRevealChime.SetData(samples,0);
        }
        if(!setRevealAudio){setRevealAudio=gameObject.AddComponent<AudioSource>();setRevealAudio.playOnAwake=false;setRevealAudio.spatialBlend=0;setRevealAudio.ignoreListenerPause=true;}
        setRevealAudio.PlayOneShot(setRevealChime,.65f);
    }
    void DisposeSetStore(){if(setRevealChime)Destroy(setRevealChime);if(setRevealAudio)Destroy(setRevealAudio);}

    static string SetPurchaseTitle(JObject row)=>((string)row["kind"]) switch{
        "frame"=>"Получить рамку", "avatar"=>"Получить аватарку",
        "stickers"=>"Получить стикеры", _=>"Получить комплект"
    };
    void UpdateSetPurchase(){
        if(storePurchasePending==null)return;
        if(AccountOwns(storePurchasePending)){string id=storePurchasePending;storePurchasePending=null;ShowAcquiredSet(id);}
        else if(AccountHub.operation==null&&AccountHub.changes.Count==0){storePurchasePending=null;}
    }
    static float StoreEase(float t){t=Mathf.Clamp01(t);return 1-Mathf.Pow(1-t,3);}
    void DrawAcquiredSet(){
        var row=progression.Item(storeReveal);if(row==null){storeReveal=null;return;}
        float time=Time.unscaledTime-storeRevealAt,open=StoreEase((time-.12f)/.8f);var edge=SetEdge(row);
        Fill(new Rect(0,0,1280,720),new Color(.012f,.019f,.015f,.98f));
        var pivot=new Vector2(640,314);var matrix=GUI.matrix;
        for(int i=0;i<16;i++){
            GUIUtility.RotateAroundPivot(i*22.5f+time*3,pivot);
            Fill(new Rect(637,150,6,365),new Color(edge.r,edge.g,edge.b,.035f*open));GUI.matrix=matrix;
        }
        for(int i=0;i<22;i++){
            float angle=i*2.399963f,radius=100+((i*37+time*16)%230);
            var point=pivot+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*radius;
            float alpha=(.15f+.3f*Mathf.Sin(time*1.6f+i)*Mathf.Sin(time*1.6f+i))*open;
            Fill(new Rect(point.x,point.y,2+i%2,2+i%2),new Color(edge.r,edge.g,edge.b,alpha));
        }
        Text(240,55,800,55,"ПОКУПКА СОХРАНЕНА",new GUIStyle(heading){alignment=TextAnchor.MiddleCenter,fontSize=35,normal={textColor=AtlasIvory}});
        var rect=new Rect(420-48*open,182-37*open+(1-open)*65,440+96*open,268+55*open);
        AtlasSurface(rect,true);DrawSetArt(new Rect(rect.x+8,rect.y+8,rect.width-16,rect.height-16),row);Border(rect,edge,2);
        Text(240,491,800,54,(string)row["title"],new GUIStyle(heading){alignment=TextAnchor.MiddleCenter,fontSize=32});
        Text(240,552,800,34,"Сохранён в арсенале · можно надеть или снять в любое время",new GUIStyle(small){alignment=TextAnchor.MiddleCenter});
        if(time<1.25f){if(Button("store.reveal.skip",new Rect(1093,25,154,40),"Пропустить"))storeRevealAt=Time.unscaledTime-2;return;}
        if(Button("store.reveal.arsenal",new Rect(300,622,324,52),"В арсенал")){string id=storeReveal;storeReveal=null;OpenSetStore(true,id);}
        bool stickers=(string)row["kind"]=="stickers";
        if(Button("store.reveal.equip",new Rect(646,622,334,52),stickers?"Открыть стикеры":"Надеть",true)){
            string id=storeReveal;storeReveal=null;OpenSetStore(true,id);EquipSet(row,true);
        }
    }
}
}
