using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    static readonly Rect SetStoreShelf=new Rect(38,144,740,520);
    string storePurchasePending,storeReveal;float storeRevealAt;
    int storeTab;
    float shelfAt,previewAt;
    string previewId;
    static readonly string[] storeTabs={"Все","Комплекты","Аватары","Рамки","Стикеры","Прочее"};
    static int StoreGroup(JObject row){
        if(WardrobeCatalog.Suite((string)row["id"])!=null)return 1;
        switch((string)row["kind"]){
            case "avatar":return 2;
            case "frame":return 3;
            case "stickers":return 4;
            default:return 5;
        }
    }
    AudioClip setRevealChime;AudioSource setRevealAudio;
    Vector2 setDetailsScroll;
    internal static bool SetProduct(JObject row){
        if(row==null)return false;
        string id=(string)row["id"],kind=(string)row["kind"];
        return WardrobeCatalog.Suite(id)!=null||id==MemePackId||kind is "frame" or "avatar";
    }
    void OpenSetStore(bool arsenal=false,string item=null){
        OpenProgression(true);Workshop.collection=arsenal;Workshop.category=2;Workshop.wardrobeFilter=0;
        storeTab=0;shelfAt=Time.unscaledTime;previewId=null;Workshop.scrollY=0;Workshop.item=item;setDetailsScroll=Vector2.zero;
        StartCoroutine(PreparePrimarchArt());
    }
    List<JObject> SetStoreProducts(){
        return ((JArray)progression.Catalog["items"]).OfType<JObject>()
            .Where(row=>Workshop.collection?AccountOwns((string)row["id"]):SetProduct(row))
            .OrderByDescending(row=>WardrobeCatalog.Suite((string)row["id"])!=null)
            .ThenByDescending(row=>row["model"]!=null).ToList();
    }
    Color SetEdge(JObject row)=>WardrobeCatalog.Suite((string)row?["id"])?.Edge??CosmeticColor(row);
    void DrawSetArt(Rect rect,JObject row,bool preview=false){
        var suite=WardrobeCatalog.Suite((string)row?["id"]);
        var image=suite==null?null:OutfitTexture(suite.Key+"-store-banner",false)??OutfitTexture(suite.Key+"-shop-banner",false);
        if(preview&&StoreGroup(row) is 2 or 3){
            var box=new Rect(rect.center.x-110,rect.center.y-110,220,220);
            var portrait=new Rect(box.x+22,box.y+22,176,176);
            var avatar=StoreGroup(row)==2?AuthoredShopIcon((string)row["id"])??RaceEmblem((string)row["asset"]):ProfileAvatar();
            var frame=StoreGroup(row)==3?row:progression.Item(AccountEquipment("frame"));
            if(avatar)GUI.DrawTexture(portrait,avatar,ScaleMode.ScaleToFit,true);
            else DrawAtlasIcon(3,portrait);
            var rim=frame==null?null:AuthoredShopIcon((string)frame["id"]);
            if(rim)GUI.DrawTexture(box,rim,ScaleMode.ScaleToFit,true);
            else Border(box,frame==null?CitadelGold:CosmeticColor(frame),2);
            return;
        }
        if(image)GUI.DrawTexture(rect,image,preview?ScaleMode.ScaleToFit:ScaleMode.ScaleAndCrop,true);
        else if(AuthoredShopIcon((string)row?["id"]) is Texture2D emblem&&emblem){
            float size=Mathf.Min(rect.width,rect.height)*.98f;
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
        DrawCitadelWorld(new CitadelLayout(CitadelSafe));
        Fill(CouncilFull,new Color(.008f,.063f,.059f,.63f));
        CouncilText(new Rect(360,8,560,60),state.collection?"Арсенал":"Магазин",43,CitadelIvory,true);
        CouncilThread(640,73,1180,CitadelGold);
        if(CouncilLink("store.back",new Rect(30,14,132,48),"← Назад")){
            GUI.enabled=outerEnabled;MainMenu();return;
        }
        if(CouncilLink(state.collection?"store.shop":"store.arsenal",new Rect(174,14,152,48),state.collection?"Магазин":"Арсенал")){
            GUI.enabled=outerEnabled;OpenSetStore(!state.collection);return;
        }
        WorkshopCoin(new Rect(1032,22,32,32));
        CouncilText(new Rect(1070,11,166,54),CitadelCurrency(AccountCoins),24,CitadelGold,true);
        var rows=SetStoreProducts();
        float x=38;
        for(int i=0;i<storeTabs.Length;i++){
            int tab=i;
            if(i!=0&&!rows.Any(r=>StoreGroup(r)==tab))continue;
            float w=i==0?80:i==1?154:119;
            var area=new Rect(x,86,w,46);
            if(storeTab==i||CouncilHot(area)){
                Fill(area,new Color(.72f,.42f,.09f,storeTab==i?.36f:.16f));
                Border(area,CitadelGold,1);
            }
            if(CouncilLink("store.tab."+i,area,storeTabs[i],storeTab==i)&&storeTab!=i){
                storeTab=i;state.scrollY=0;state.item=null;shelfAt=Time.unscaledTime;
            }
            x+=w+5;
        }
        if(state.collection&&CouncilLink("arsenal.clear",new Rect(1060,85,172,46),"Снять всё"))UnequipArsenal();
        if(storeTab!=0){
            if(rows.Any(r=>StoreGroup(r)==storeTab))rows.RemoveAll(r=>StoreGroup(r)!=storeTab);
            else storeTab=0;
        }
        if(!rows.Any(row=>(string)row["id"]==state.item))state.item=(string)rows.FirstOrDefault()?["id"];
        bool compact=storeTab==2||storeTab==3||state.collection&&storeTab==0;
        int columns=compact?5:3;
        float pitch=720f/columns,step=compact?172:260;
        float height=Mathf.Max(SetStoreShelf.height,Mathf.Ceil(rows.Count/(float)columns)*step);
        state.maxScroll=height-SetStoreShelf.height;state.scrollY=Mathf.Clamp(state.scrollY,0,state.maxScroll);
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!state.dragged;
        state.scrollY=GUI.BeginScrollView(SetStoreShelf,new Vector2(0,state.scrollY),new Rect(0,0,720,height)).y;
        for(int i=0;i<rows.Count;i++){
            float y=i/columns*step;
            if(y+step<state.scrollY||y>state.scrollY+520)continue;
            var row=rows[i];string id=(string)row["id"];
            float t=Mathf.SmoothStep(0,1,(Time.unscaledTime-shelfAt-.028f*Mathf.Min(i,6))/.22f);
            var rect=new Rect(5+i%columns*pitch,y+5+12*(1-t),pitch-12,step-13);
            bool selected=state.item==id,owned=AccountOwns(id),equipped=WorkshopEquipped(row),hot=CouncilHot(rect);
            var old=GUI.color;GUI.color=old*new Color(1,1,1,.35f+.65f*t);
            Fill(rect,new Color(.015f,.065f,.058f,.95f));
            DrawSetArt(new Rect(rect.x+3,rect.y+3,rect.width-6,compact?94:153),row);
            if(selected||hot){
                float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*3);
                ResultGlow(rect.center.x,rect.yMax-4,rect.width,32,new Color(1,.63f,.15f,.25f+.23f*pulse));
                Border(new Rect(rect.x-2,rect.y-2,rect.width+4,rect.height+4),new Color(1,.7f,.28f,.3f+.35f*pulse),2);
            }
            Border(rect,selected||hot?CitadelGold:new Color(.65f,.54f,.32f,.65f),selected?2:1);
            string title=(string)row["title"];
            if(compact)title=FitAtlasLabel(title,rect.width-10,CouncilStyle(14,CitadelIvory,true));
            CouncilText(new Rect(rect.x+4,rect.yMax-(compact?62:89),rect.width-8,compact?39:51),title,compact?14:19,CitadelIvory,true,!compact);
            string price=WorkshopPrice(row).ToString();
            float cy=rect.yMax-(compact?14:22);
            if(!owned)WorkshopCoin(new Rect(rect.center.x-45,cy-10,20,20));
            CouncilText(new Rect(rect.x+(owned?0:10),cy-14,rect.width,28),equipped?"Надето":owned?"В арсенале":price,compact?14:18,equipped?Color.white:CitadelGold,true);
            GUI.color=old;
            if(CouncilTap("store.select."+id,rect))state.item=id;
        }
        if(rows.Count==0)CouncilText(new Rect(26,146,660,122),"В арсенале пока пусто. Откройте магазин, чтобы выбрать первый комплект.",24,CitadelIvory,true,true);
        GUI.EndScrollView();GUI.enabled=enabled;
        if(previewId!=state.item){previewId=state.item;previewAt=Time.unscaledTime;setDetailsScroll=Vector2.zero;}
        if(state.item!=null)DrawSetDetails(progression.Item(state.item));
        CouncilThread(640,674,1190,CitadelGold);
        CouncilText(new Rect(40,678,1200,36),state.collection?"В коллекции · "+rows.Count:"Жетоны за матчи от 3 минут   ·   +100 за первую победу дня",17,CitadelPale);
        GUI.enabled=outerEnabled;
        if(purchaseConfirm!=null)DrawSetPurchaseConfirmation();
    }
    void DrawSetDetails(JObject row){
        if(row==null)return;
        string id=(string)row["id"];bool owned=AccountOwns(id),equipped=WorkshopEquipped(row);
        float blend=Mathf.SmoothStep(0,1,(Time.unscaledTime-previewAt)/.28f);
        ResultGlow(1016,268,545,420,SetEdge(row)*new Color(1,1,1,.44f));
        var old=GUI.color;GUI.color=old*new Color(1,1,1,blend);
        DrawSetArt(new Rect(788+18*(1-blend),140,450,250),row,true);
        GUI.color=old;
        CouncilText(new Rect(784,392,462,68),(string)row["title"],28,CitadelIvory,true,true);
        CouncilThread(1014,464,432,CitadelGold);
        var viewport=new Rect(811,473,403,83);var style=new GUIStyle(label){fontSize=18,wordWrap=true,padding=new RectOffset(0,5,3,7)};
        string text=(string)row["description"]??"";
        float height=Mathf.Max(viewport.height,style.CalcHeight(new GUIContent(text),378)+12);
        ScrollTextByTouch(viewport,ref setDetailsScroll,height-viewport.height);
        setDetailsScroll=GUI.BeginScrollView(viewport,setDetailsScroll,new Rect(0,0,379,height));GUI.Label(new Rect(0,0,375,height),text,style);GUI.EndScrollView();
        string race=row["race"]!=null?RaceTitle((int)row["race"]):storeTabs[StoreGroup(row)];
        if(StoreGroup(row) is 2 or 3){
            string name=HasNetworkProfile?(string)networkProfile["name"]:AtlasAccountName;
            race=string.IsNullOrEmpty(name)?"Мой профиль":name;
        }
        Text(812,561,400,28,FitAtlasLabel(race,400,small),small);
        bool busy=storePurchasePending!=null||HasEndpointToken&&!HasNetworkProfile||
            (string)AccountHub.operation?["type"]=="profile_cosmetic"||AccountHub.changes.Any(c=>(string)c["type"]=="profile_cosmetic");
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!busy;
        string kind=(string)row["kind"];
        string action=owned?kind=="stickers"?"Открыть стикеры":equipped?"Снять":"Надеть":"Купить · "+WorkshopPrice(row);
        if(busy)action=HasNetworkProfile?"Обновляем коллекцию…":"Подключаем профиль…";
        if(CouncilPrimary("store.action."+id,new Rect(804,590,422,76),action)){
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
        var panel=new Rect(325,150,630,435);
        Fill(panel,new Color(.016f,.067f,.058f,.99f));Border(panel,CitadelGold,1);
        CouncilThread(640,231,565,CitadelGold);
        Text(358,176,564,49,SetPurchaseTitle(row),heading);
        Text(358,235,564,58,(string)row["title"],new GUIStyle(heading){fontSize=29,wordWrap=true});
        Text(358,305,564,71,"Стоимость: "+WorkshopPrice(row)+" жетонов\nБаланс после покупки: "+Mathf.Max(0,AccountCoins-WorkshopPrice(row)),new GUIStyle(label){wordWrap=true});
        Text(358,390,564,45,"Покупка сохранится в вашем арсенале.",small);
        if(CouncilLink("store.purchase.cancel",new Rect(358,475,270,54),"Отмена"))purchaseConfirm=null;
        bool enabled=GUI.enabled;GUI.enabled=enabled&&AccountCoins>=WorkshopPrice(row)&&storePurchasePending==null;
        if(CouncilPrimary("store.purchase.confirm",new Rect(645,465,277,74),"Подтвердить")){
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
