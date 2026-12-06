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

    void DrawReforgedMenuDownload(){
        var models=HdModels;
        if(models.Downloading&&modelPreparationRunning){
            var progress=new Rect(471,620,338,21);
            Fill(progress,new Color(.016f,.023f,.019f,.88f));
            if(models.Total>0){
                float fraction=Mathf.Clamp01((float)models.Bytes/models.Total);
                Fill(new Rect(progress.x,progress.y,progress.width*fraction,2),AtlasGold);
                Text(progress.x,progress.y+1,progress.width,progress.height,"Игровые ресурсы · "+Mathf.RoundToInt(fraction*100)+"%",
                    new GUIStyle(small){alignment=TextAnchor.MiddleCenter});
            }else Text(progress.x,progress.y,progress.width,progress.height,"Подключение для загрузки ресурсов",new GUIStyle(small){alignment=TextAnchor.MiddleCenter});
        }else if(modelPreparationAttempted&&!modelPreparationRunning&&!models.Active&&
            AtlasButton("main.resources.retry",new Rect(480,613,320,36),"Возобновить загрузку ресурсов"))PrepareReforged();
    }

    void LoadModelPreference(string json){
        HdModels.SetCache(settingsPath);MapArt.Init(settingsPath);
        try{
            string mapStyle=(string)JObject.Parse(json)["mapStyle"];
            MapArt.Preferred=mapStyle=="reforged";
            amberPreferred=mapStyle==AmberPass.Key;
        }catch(Newtonsoft.Json.JsonException){MapArt.Preferred=amberPreferred=false;}
        HdModels.Draft=true;
        HdModels.Select(true);
    }

    void DrawModelSettings(){
        if(MapArt.Panel){DrawMapArtSettings();return;}
        var models=HdModels;
        AtlasSurface(new Rect(240,66,800,588),true);
        Text(286,93,455,50,"Модели бойцов",atlasTitle);Accent(286,153,708);
        bool interactive=GUI.enabled;GUI.enabled=interactive&&!models.Busy;
        if(Button("models.map",new Rect(755,96,239,43),"Оформление карты"))MapArt.Panel=true;
        Text(286,179,708,52,"Reforged",heading);
        GUI.enabled=interactive;

        AtlasScene(3,new Rect(286,247,218,139));
        Text(520,251,474,59,"HD-модели, иконки, эффекты и снаряды.",label);
        const string detail="Пакет скачивается автоматически в главном меню. Он хранится на устройстве для следующих запусков.";
        Text(520,312,474,70,detail,small);
        {
            if(models.Total>0){
                var bar=new Rect(287,407,707,14);
                Fill(bar,new Color(.105f,.13f,.13f));Fill(new Rect(bar.x,bar.y,bar.width*Mathf.Clamp01((float)models.Bytes/models.Total),bar.height),new Color(.71f,.54f,.27f));
                Text(287,428,707,27,(models.Bytes/1048576f).ToString("F1")+" / "+(models.Total/1048576f).ToString("F1")+" МБ",small);
            }
            string status=models.ConfirmDelete?"Удалить модели, иконки и эффекты Reforged с устройства?":
                models.Status!=""?models.Status:models.Installed?"Пакет скачан":"Пакет ещё не скачан";
            Text(286,466,708,36,status,small);
            if(models.Busy){if(Button("models.stop",new Rect(644,514,350,48),"Остановить"))models.Cancel();}
            else if(models.ConfirmDelete){
                if(Button("models.keep",new Rect(286,514,330,48),"Оставить файлы"))models.ConfirmDelete=false;
                if(Button("models.delete.confirm",new Rect(644,514,350,48),"Удалить пакет")){
                    models.DeleteCache();ReleaseOptionalVortex();
                }
            }
            else if((!models.Active||!models.ArtInstalled)&&Button("models.download",new Rect(644,514,350,48),models.Active?"Скачать эффекты и иконки":"Скачать модели Reforged",true))
                PrepareReforged();
            if(match==null&&!models.Busy&&!models.ConfirmDelete&&models.HasCache&&Button("models.delete",new Rect(644,586,350,47),"Удалить пакет Reforged"))
                models.ConfirmDelete=true;
        }
        GUI.enabled=interactive&&!models.Busy;
        if(Button("models.back",new Rect(286,586,260,47),"← К настройкам")){models.Panel=false;models.ConfirmDelete=false;}
        GUI.enabled=interactive;
    }
}
}
