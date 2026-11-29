using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
// Small platform supplement keeps the existing immutable content and PC data intact.
public static class CentaurContent {
    static AssetBundle bundle;static JObject index;
    public static IEnumerator Open(){
        if(bundle||MobileContent.Active)yield break;
        string path=MobileContent.Media("Frontend/centaur-028.windows");if(!File.Exists(path))yield break;
        var load=AssetBundle.LoadFromFileAsync(path);yield return load;bundle=load.assetBundle;
        if(!bundle)throw new InvalidDataException("Не удалось открыть ресурсы кентавров");
        index=JObject.Parse(bundle.LoadAsset<TextAsset>("Assets/Centaur028/index.json").text);
    }
    public static T Load<T>(string key) where T:UnityEngine.Object{
        string asset=(string)index?[key];return bundle&&asset!=null?bundle.LoadAsset<T>(asset):null;
    }
}
public sealed partial class PcGame {
    PcRacePack centaurPack;
    Texture2D CentaurUnitIcon(string raw)=>ContentResources.Load<Texture2D>("CentaurUnitIcon/"+raw);

    bool DrawCentaurPulse(HumanMatch.Pulse pulse,Vector3 point){
        var (art,scale,height,repeat)=pulse.fx switch{
            "steppe:charge"=>("stomp",.85f,.15f,false),
            "steppe:guard"=>("defend",.92f,.35f,false),
            "steppe:break"=>("acid",.68f,.6f,false),
            "steppe:harpoon"=>("net_missile",.62f,.75f,false),
            "steppe:cleave"=>("cleave",1.55f,1.4f,false),
            "steppe:thrust"=>("cleave",.95f,1.25f,false),
            "steppe:needles"=>("naga_quake",.90f,.5f,false),
            "steppe:stomp"=>("stomp",1.3f,.18f,false),
            "steppe:stunned"=>("stun",.70f,2f,false),
            "steppe:veil"=>("tornado",1.35f,.28f,true),
            "steppe:sand" or "steppe:quicksand"=>("stomp",.90f,.94f,true),
            "steppe:deep-sand"=>("stomp",1.18f,1.18f,true),
            "steppe:heal"=>("heal",.86f,.18f,false),
            "steppe:supplies"=>("devotion",1.25f,.25f,false),
            "steppe:demolish"=>("naga_quake",.56f,.48f,false),
            _=>(null,0f,0f,false)
        };
        return art!=null&&DrawPepeWarcraftFx(art,point+Vector3.up*height,pulse.age,scale,repeat);
    }

    void DrawCentaurStatus(HumanMatch.Effect effect,Vector3 point,float age){
        var (art,height,scale)=effect.id switch{
            "CT10"=>("bloodlust",1.5f,.7f),
            "CT11"=>("tornado",1.1f,.40f),
            "CT12" or HumanMatch.CentaurSeniorNet=>("net_missile",.65f,.78f),
            "CT16" or "CT17"=>("slow",0f,.85f),
            "CT21" or "CT22"=>("acid",.55f,.68f),
            "CTCR"=>("innerfire",.6f,.7f),
            _=>(null,0f,0f)
        };
        if(art!=null)DrawPepeWarcraftFx(art,point+Vector3.up*height,age,scale);
    }
}
}
