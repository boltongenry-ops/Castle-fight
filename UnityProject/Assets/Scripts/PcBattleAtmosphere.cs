using System;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    readonly BattleAtmosphere atmosphere=new BattleAtmosphere();
    uint? localAtmosphereSeed;
    uint? spectatorAtmosphereSeed;

    uint LocalAtmosphereSeed()=>localAtmosphereSeed??=BattleAtmosphere.Seed(Guid.NewGuid().ToString("N"),0);

    void RenderBattleAtmosphere() {
        // These encounters direct their own lighting or precipitation.
        if(match.EluneActive||match.EternalWinter||match.FuneralChoir||match.QuackActive)return;
        uint seed=SpectatorOpen?spectatorAtmosphereSeed??BattleAtmosphere.Seed(spectatorId,0):
            onlineMatch?BattleAtmosphere.Seed((string)networkRoom?["code"]??"",series.Round):LocalAtmosphereSeed();
        atmosphere.Render(match.Elapsed,seed,match.NorthernWeather>0,Camera.main,visuals.transform,World(Vector2.zero).y);
    }

    void ClearBattleAtmosphere() {
        atmosphere.Clear();
        localAtmosphereSeed=spectatorAtmosphereSeed=null;
    }

    void DrawBattleClock(Rect rect, GUIStyle text, bool classic=false) {
        var frame=atmosphere.Current;
        int minutes=Mathf.FloorToInt(frame.hour*60);
        bool sun=frame.hour>=6&&frame.hour<18;
        string time=$"{minutes/60:00}:{minutes%60:00}";
        bool snowfall=frame.weather==BattleAtmosphere.Weather.Snow||match.NorthernWeather>0;
        string weather=snowfall?"Снег":frame.weather==BattleAtmosphere.Weather.Rain?"Дождь":"Ясно";
        Color tint=sun?new Color(1,.79f,.40f):new Color(.67f,.83f,1);
        var icon=new Rect(rect.x+3,rect.y+(rect.height-18)*.5f,18,18);
        var timeRect=new Rect(rect.x+24,rect.y,rect.width-28,rect.height);
        if(classic) {
            // The center of the classic Night Elf frame is a small oval.
            icon=new Rect(rect.x+4,rect.center.y-5,10,10);
            timeRect=new Rect(rect.x+15,rect.center.y-8,23,16);
        }
        DrawBattleClockIcon(icon,tint,sun);
        GUI.Label(timeRect,time,
            new GUIStyle(text){alignment=TextAnchor.MiddleCenter,fontSize=classic?10:13,normal={textColor=tint}});
        if(rect.Contains(Event.current.mousePosition))
            hudTip=$"Время суток {time}\nПогода · {weather}";
    }

    void DrawBattleClockIcon(Rect rect, Color tint, bool sun) {
        if(!battleClockIcons[sun?0:1])battleClockIcons[sun?0:1]=MakeBattleClockIcon(sun);
        Color saved=GUI.color;
        GUI.color=saved*tint;
        GUI.DrawTexture(rect,battleClockIcons[sun?0:1]);
        GUI.color=saved;
    }

    readonly Texture2D[] battleClockIcons=new Texture2D[2];

    static Texture2D MakeBattleClockIcon(bool sun) {
        const int size=32;
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
            var p=new Vector2(x+.5f-size*.5f,y+.5f-size*.5f);
            float radius=p.magnitude;
            float coverage;
            if(sun) {
                float ray=Mathf.Abs(Mathf.Sin(4*Mathf.Atan2(p.y,p.x)))*radius*.25f;
                coverage=Mathf.Max(6.6f-radius,Mathf.Min(1.35f-ray,Mathf.Min(radius-9,13.2f-radius)));
            }else{
                coverage=Mathf.Min(11.9f-radius,(p-new Vector2(6.3f,4.7f)).magnitude-9.2f);
            }
            pixels[y*size+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(.5f+coverage)));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        return tex;
    }

    void DisposeBattleAtmosphere() {
        ClearBattleAtmosphere();
        foreach(var icon in battleClockIcons)if(icon)Destroy(icon);
    }
}
}
