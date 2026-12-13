using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    ReforgedModelPack HdModels=>ReforgedModelPack.For(this);
    bool modelPreparationRunning,modelPreparationAttempted;

    void PrepareReforged(){
        if(modelPreparationRunning)return;
        StartCoroutine(PrepareReforgedInMenu());
    }

    IEnumerator PrepareReforgedInMenu(){
        modelPreparationRunning=modelPreparationAttempted=true;
        try{
            yield return HdModels.Download(true,BattleLab.Arg("--pc-reforged-art-source"));
        }finally{modelPreparationRunning=false;}
    }

    IEnumerator OpenPreparedMatch(){
        while(modelPreparationRunning)yield return null;
        if(page==Page.Main&&HdModels.Active)BeginOfflineVersus();
    }

    bool RequireReforgedModels(){
        if(testing||HdModels.Active&&!modelPreparationRunning)return true;
        bool retry=!modelPreparationRunning;
        if(retry)PrepareReforged();
        if(page!=Page.Main)Notice(retry?"Возобновляем загрузку игровых ресурсов.":"Загрузка игровых ресурсов ещё идёт.");
        return false;
    }

    void DrawReforgedMenuDownload(Rect slot){
        var models=HdModels;
        if(models.Downloading&&modelPreparationRunning){
            float fraction=models.Total>0?Mathf.Clamp01((float)models.Bytes/models.Total):-1;
            var progress=new Rect(slot.x,slot.y+5,slot.width,slot.height-10);
            Fill(progress,new Color(.016f,.035f,.055f,.84f));
            ContentLoadingScreen.DrawProgress(new Rect(progress.x,progress.yMax-4,progress.width,4),fraction,Time.unscaledTime);
            CouncilText(progress,fraction>=0?"Игровые ресурсы · "+Mathf.RoundToInt(fraction*100)+"%":"Подключение для загрузки ресурсов",18,AtlasIvory);
        }else if(modelPreparationAttempted&&!modelPreparationRunning&&!models.Active&&
            AtlasButton("main.resources.retry",slot,"Возобновить загрузку ресурсов"))PrepareReforged();
    }

    void LoadModelPreference(string json){
        HdModels.SetCache(settingsPath);MapArt.Init(settingsPath);
        ClassicPreferences();
        HdModels.Draft=true;
        HdModels.Select(true);
    }

    void DrawModelSettings(){
        if(MapArt.Panel){DrawMapArtSettings();return;}
        var m=HdModels;
        bool enabled=GUI.enabled;
        GUI.enabled=enabled&&!m.Busy;
        HallHeading("Модели бойцов");
        if(CouncilLink("models.back",new Rect(26,9,242,67),"←  К настройкам")){
            m.Panel=m.ConfirmDelete=false;
        }
        GUI.enabled=enabled;
        HallArt(new Rect(93,143,470,318),3,new Color(.02f,.04f,.05f,.25f));
        CouncilText(new Rect(612,152,564,70),"Reforged",40,HallGold,true,false,HallLeft);
        CouncilText(new Rect(613,234,565,84),"HD-модели бойцов, иконки, эффекты и снаряды.",24,HallIvory,false,true,HallLeft);
        CouncilText(new Rect(613,326,565,99),"Пакет скачивается автоматически в главном меню и остаётся на устройстве для следующих запусков.",20,HallIce,false,true,HallLeft);
        bool hasProgress=m.Total>0;
        if(hasProgress){
            HallMeter(489,(float)m.Bytes/m.Total);
            CouncilText(new Rect(858,509,324,74),(m.Bytes/1048576f).ToString("F1")+" / "+(m.Total/1048576f).ToString("F1")+" МБ",19,HallGold,true,false,HallRight);
        }
        string status=m.ConfirmDelete?"Удалить модели, иконки и эффекты Reforged с устройства?":
            m.Status!=""?m.Status:m.Installed?"Пакет скачан":"Пакет ещё не скачан";
        CouncilText(new Rect(94,509,hasProgress?751:1086,74),status,21,m.ConfirmDelete?HallGold:HallIce,false,true,HallLeft);
        CouncilThread(640,603,1510,HallLine);
        var right=new Rect(772,613,434,86);
        var left=new Rect(53,614,369,82);
        if(m.Busy){if(CouncilLink("models.stop",right,"Остановить"))m.Cancel();}
        else if(m.ConfirmDelete){
            if(CouncilPrimary("models.keep",left,"Оставить файлы"))m.ConfirmDelete=false;
            if(match==null&&CouncilLink("models.delete.confirm",right,"Удалить пакет")){m.DeleteCache();ReleaseOptionalVortex();}
        }else{
            if((!m.Active||!m.ArtInstalled)&&CouncilPrimary("models.download",right,m.Active?"Скачать эффекты и иконки":"Скачать модели Reforged"))PrepareReforged();
            if(match==null&&!m.Busy&&m.HasCache&&CouncilLink("models.delete",left,"Удалить пакет Reforged"))m.ConfirmDelete=true;
        }
    }

    void HallMeter(float y,float t){
        Fill(new Rect(94,y,1088,9),HallLine);
        if(t>0)Fill(new Rect(94,y,1088*Mathf.Clamp01(t),9),HallGold);
    }


}
}
