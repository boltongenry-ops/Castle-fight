using System;
using System.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    bool selectedCastle;int selectedItem=-1;public Texture2D castleIcon;
    Texture2D ItemArt(string id){
        var icon=AuthoredShopIcon(id);
        if(icon)return icon;
        int index=Array.IndexOf(itemIds,id);
        return index>=0?HdIcon(itemIcons[index]):null;
    }
    internal static Rect ProjectCastleShopBounds(Camera camera,Bounds bounds,float padding){
        Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);bool visible=false;
        for(int i=0;i<8;i++){
            var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            var p=camera.WorldToScreenPoint(corner);if(p.z<=camera.nearClipPlane)continue;visible=true;
            min=Vector2.Min(min,new Vector2(p.x,p.y));max=Vector2.Max(max,new Vector2(p.x,p.y));
        }
        return visible?Rect.MinMaxRect(min.x-padding,min.y-padding,max.x+padding,max.y+padding):new Rect();
    }
    bool CastleShopHit(Vector2 pointer){
        if(match==null||SpectatorSceneReady||!Camera.main)return false;
        var view=castleViews[0]?castleViews[0].gameObject:castleObjects!=null&&castleObjects.Length>0?castleObjects[0]:null;
        Bounds bounds=new Bounds(World(HumanMatch.CastlePosition(0))+Vector3.up*5,new Vector3(15,13,15));
        if(view){
            bool found=false;
            foreach(var renderer in view.GetComponentsInChildren<Renderer>()){
                if(!renderer.enabled||!(renderer is MeshRenderer||renderer is SkinnedMeshRenderer)||renderer.bounds.size.sqrMagnitude<.01f)continue;
                if(!found){bounds=renderer.bounds;found=true;}else bounds.Encapsulate(renderer.bounds);
            }
        }
        return ProjectCastleShopBounds(Camera.main,bounds,Mathf.Max(12,18*guiScale)).Contains(pointer);
    }
    void SelectCastle(bool focus=true){ClearGroupSelection();selectedCastle=true;builderSelected=false;selectedHut=selectedUnit=-1;selectedItem=chosen=-1;targetedSpell=null;moveOrder=buildMenu=showRange=false;if(focus)controls.FocusWorld(World(HumanMatch.CastlePosition(0)),48);Notice("Замок · магазин предметов. F1 — строитель");}
    void DrawCastleCard() {
        var shop=AuthoredShopIcon("castle-shop");
        if(shop||castleIcon)GUI.DrawTexture(BattlePortraitRect,shop?shop:HdIcon(castleIcon),ScaleMode.ScaleToFit);
        float healthLimit=SpectatorSceneReady?Mathf.Max(match.CastleHp[0],HumanMatch.F(spectatorChallenge,"player_castle_hp",HumanMatch.F(spectatorChallenge,"castle_hp",HumanMatch.CastleMax))):match.CastleHealthLimit(0);
        string title=SpectatorSceneReady?"Замок игрока":"Замок · магазин";
        if(CommandDeskHud){
            DrawDeskTitle(title);
            DrawDeskHealth(match.CastleHp[0],healthLimit);
        }else{
            Fill(new Rect(348,685,109,16),new Color(.07f,.14f,.03f));
            Fill(new Rect(350,687,105*Mathf.Clamp01(match.CastleHp[0]/healthLimit),12),new Color(.2f,.75f,.08f));
            GUI.Label(new Rect(348,684,109,18),Mathf.CeilToInt(match.CastleHp[0])+" / "+Mathf.CeilToInt(healthLimit),new GUIStyle(hudSmall){alignment=TextAnchor.MiddleCenter,fontSize=13});
            GUI.Label(new Rect(491,578,306,31),title,new GUIStyle(hudText){alignment=TextAnchor.MiddleCenter});
        }
        GUI.DrawTexture(new Rect(504,623,36,36),CombatIcon(true,match.CastleArmorType),ScaleMode.ScaleToFit);
        string recovery=match.NaturalCastleRecovery>0?"Восстановление: "+match.NaturalCastleRecovery.ToString("0.##")+" HP/с":"Без естественного восстановления";
        GUI.Label(new Rect(550,622,245,44),"Броня: "+match.CastleArmorFor(0)+" · "+ArmorLabel(match.CastleArmorType)+"\n"+recovery,hudSmall);
        if(new Rect(504,623,36,36).Contains(HudPointer)){hudTip=ArmorTable(match.CastleArmorType);hudTipTable=true;}
        if(SpectatorSceneReady)return;
        GUI.Label(new Rect(504,669,286,20),"Предметы получает ваш рабочий",hudSmall);GUI.Label(new Rect(504,691,286,20),"Запасы магазина пополняются со временем",new GUIStyle(hudSmall){fontSize=11});
        for(int i=0;i<match.ShopItems.Count;i++) {
            var item=match.ShopItems[i];string id=(string)item["id"];var stock=match.Stock(0,i);int col=i%3,row=i/3;var rect=Slot(col,row);string error=match.ItemPurchaseError(0,i);
            string tip=(string)item["name"]+"\n"+item["gold"]+" зол. · запас "+stock.count+" / "+item["stock_max"]+"\n"+(string)item["desc"]+(error==""?"\nНажмите, чтобы купить":"\n"+error);
            int seconds=Mathf.CeilToInt(Mathf.Max(0,stock.next-match.Elapsed));
            string counter=stock.count>0?stock.count.ToString():(seconds/60)+":"+(seconds%60).ToString("00");
            if(ArtButton("shop.buy."+id,rect,ItemArt(id),counter,tip)){if(onlineMatch)NetworkCommand(PcServerReplica.BuyItem(i));else{bool bought=match.BuyItem(0,i,out var why);Notice(bought?"Куплено: "+item["name"]:why);}}
            if(error!="")Fill(new Rect(rect.x,rect.y,rect.width,rect.height-16),new Color(0,0,0,.45f));
        }
        if(ArtButton("builder.buy-rescue",Slot(3,0),Extra("rescue"),"+",
            "Дополнительный спасительный удар\n1000 золота",artScale:ScaleMode.StretchToFill)){if(onlineMatch)NetworkCommand(PcServerReplica.Command("buy_rescue"));else Notice(match.BuyRescue(0)?"Получен дополнительный заряд":"Нужно 1000 свободного золота");}
        if(ArtButton("shop.back",Slot(3,2),CommandIcon(8),"F1","Вернуться к рабочему"))FocusBuilder();
    }
    void DrawItemInventory() {
        var bag=match.Inventories[0];string title="Инвентарь · "+bag.Used+"/6";
        if(CommandDeskHud)GUI.Label(CommandDeskInventoryTitle,title,new GUIStyle(hudSmall){alignment=TextAnchor.MiddleCenter});
        else GUI.Label(new Rect(824,560,141,21),title,hudSmall);
        int cell=0;foreach(var slot in bag.slots) {
            var item=match.ItemCatalog[slot.id];var rect=InventorySlot(cell);float cooldown=Mathf.Max(slot.cooldown,bag.cooldowns.TryGetValue(slot.id,out var shared)?shared:0);
            string tip=item["name"]+"\n"+item["desc"]+(cooldown>0?"\nПерезарядка: "+Mathf.CeilToInt(cooldown)+" с":"")+"\nNum "+(cell+1)+" · зарядов / предметов: "+slot.count;
            if(ArtButton("inventory."+cell,rect,ItemArt(slot.id),slot.count>1?slot.count.ToString():"",tip,selectedItem==cell)&&!SpectatorSceneReady)BeginItem(cell);
            if(cooldown>0){Fill(rect,new Color(0,0,0,.55f));GUI.Label(rect,Mathf.CeilToInt(cooldown).ToString(),new GUIStyle(hudSmall){alignment=TextAnchor.MiddleCenter});}cell++;
        }
    }
    void BeginItem(int index) {
        if(index<0||index>=match.Inventories[0].slots.Count)return;var slot=match.Inventories[0].slots[index];var item=match.ItemCatalog[slot.id];
        if((string)item["mode"]=="passive"){Notice("Пассивный предмет работает у рабочего: "+item["name"]);return;}
        if(Mathf.Max(slot.cooldown,match.Inventories[0].cooldowns.TryGetValue(slot.id,out var left)?left:0)>0){Notice("Предмет перезаряжается");return;}
        ClearGroupSelection();selectedItem=index;selectedCastle=false;builderSelected=true;chosen=-1;buildMenu=moveOrder=false;targetedSpell=null;Notice((string)item["mode"]=="target"?"Укажите вражеского бойца ЛКМ":"Укажите область действия ЛКМ");
    }
    void ExecuteItem(Vector2 point) {
        int target=-1;if(selectedItem>=0&&selectedItem<match.Inventories[0].slots.Count) {
            var item=match.ItemCatalog[match.Inventories[0].slots[selectedItem].id];
            if((string)item["mode"]=="target") {float best=float.MaxValue;foreach(var u in match.Units.Where(v=>v.hp>0)) {var screen=Camera.main.WorldToScreenPoint(World(u.position)+Vector3.up*(match.Height(u)+1));float distance=Vector2.Distance(ActivePointer,screen);if(screen.z>0&&distance<Mathf.Max(30,45*guiScale)&&distance<best){target=u.id;best=distance;}}}
        }
        if(onlineMatch){try{NetworkCommand(PcServerReplica.UseItem(selectedItem,Mathf.Max(0,target),point));selectedItem=-1;}catch(ArgumentOutOfRangeException){Notice("Точка вне карты");}return;}bool ok=match.UseItem(0,selectedItem,target,point,out var why);Notice(ok?"Предмет применён":why);if(ok)selectedItem=-1;
    }
}
}
