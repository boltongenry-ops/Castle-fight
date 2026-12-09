using System;
using System.IO;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    readonly BattleAtmosphere atmosphere=new BattleAtmosphere();
    uint? localAtmosphereSeed;
    uint? spectatorAtmosphereSeed;

    uint LocalAtmosphereSeed()=>localAtmosphereSeed??=BattleAtmosphere.Seed(Guid.NewGuid().ToString("N"),0);

    void RenderBattleAtmosphere() {
        // These encounters direct their own lighting or precipitation.
        if(match.EluneActive||match.EternalWinter||match.FuneralChoir||match.QuackActive||match.AshenActive)return;
        uint seed=SpectatorOpen?spectatorAtmosphereSeed??BattleAtmosphere.Seed(spectatorId,0):
            onlineMatch?BattleAtmosphere.Seed((string)networkRoom?["code"]??"",series.Round):LocalAtmosphereSeed();
        atmosphere.Render(match.Elapsed,seed,match.NorthernWeather>0,Camera.main,visuals.transform,World(Vector2.zero).y);
    }

    void ClearBattleAtmosphere() {
        atmosphere.Clear();
        localAtmosphereSeed=spectatorAtmosphereSeed=null;
    }

    const int ClockDiscSize=64;
    const int ClockSubpixels=8;
    static readonly Rect ClassicClockDisc=new Rect(618,12,44,32);
    // Faction frames have a circular opening at (800,44) in the 1600px atlas.
    // The panorama overlaps the inside lip so filtering cannot expose the world.
    static readonly Rect FactionClockDisc=new Rect(617.6f,12.8f,44.8f,44.8f);
    static readonly Vector2[] FactionClockTicks=BuildFactionClockTicks();
    static Vector2[] BuildFactionClockTicks(){
        var sockets=new Vector2[8];
        for(int i=0;i<sockets.Length;i++){
            float angle=i*Mathf.PI/4;
            sockets[i]=FactionClockDisc.center+new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*28f;
        }
        return sockets;
    }
    // Positions of the eight insets in the classic Night Elf console bezel.
    static readonly Vector2[] ClassicClockTicks={
        new Vector2(641,6),new Vector2(662,12),new Vector2(669,28),new Vector2(662,42),
        new Vector2(641,47),new Vector2(618,42),new Vector2(611,28),new Vector2(618,12)
    };
    Texture2D clockDisc,clockTickGlow;
    Color32[] clockPanorama,clockDiscPixels;
    int clockPanoramaWidth,clockPanoramaHeight;
    int lastClockScroll=int.MinValue;
    bool clockPanoramaLoaded;

    void DrawBattleClock(Rect rect) {
        var frame=atmosphere.Current;
        float hour=atmosphere.Active?frame.hour:12;
        if(Event.current.type==EventType.Repaint){
            if(!clockPanoramaLoaded)LoadClockPanorama();
            if(clockDisc){
                UpdateClockDisc(hour);
                GUI.DrawTexture(rect,clockDisc);
            }else if(timeIndicator)GUI.DrawTexture(rect,timeIndicator);
        }
        if(atmosphere.Active&&rect.Contains(Event.current.mousePosition)){
            int minutes=Mathf.FloorToInt(hour*60);
            bool snowfall=frame.weather==BattleAtmosphere.Weather.Snow||match.NorthernWeather>0;
            string weather=snowfall?"Снег":frame.weather==BattleAtmosphere.Weather.Rain?"Дождь":"Ясно";
            hudTip=$"Время суток {minutes/60:00}:{minutes%60:00}\nПогода · {weather}";
        }
    }

    static float ClockTickProgress(float hour)=>Mathf.Repeat(hour-6,12)*ClassicClockTicks.Length/12f;

    void DrawClassicClockTicks(float hour) {
        if(Event.current.type!=EventType.Repaint)return;
        if(!clockTickGlow)clockTickGlow=CreateClockTickGlow();
        float progress=ClockTickProgress(hour);
        var saved=GUI.color;
        var tint=hour>=6&&hour<18?new Color(1,.81f,.31f):new Color(.47f,.74f,1);
        for(int i=0;i<ClassicClockTicks.Length&&i<progress;i++){
            var point=raceHudReady?FactionClockTicks[i]:ClassicClockTicks[i];
            tint.a=Mathf.Clamp01((progress-i)*80);
            GUI.color=saved*tint;
            float halfWidth=raceHudReady?3.5f:4.5f;
            GUI.DrawTexture(new Rect(point.x-halfWidth,point.y-3.5f,2*halfWidth,7),clockTickGlow);
        }
        GUI.color=saved;
    }

    static Texture2D CreateClockTickGlow() {
        const int size=16;
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){
            name="Clock bezel light",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave
        };
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            var p=new Vector2(x+.5f-size*.5f,y+.5f-size*.5f);
            float radius=p.magnitude;
            float glow=Mathf.Max(Mathf.Clamp01((4-radius)/1.8f),.35f*Mathf.Clamp01((7.5f-radius)/3.5f));
            pixels[y*size+x]=new Color32(255,255,255,(byte)(255*glow));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false,true);
        return tex;
    }

    void LoadClockPanorama() {
        clockPanoramaLoaded=true;
        var embedded=Resources.Load<TextAsset>("ClassicDayNight");
        byte[] bytes=embedded?embedded.bytes:null;
        if(embedded)Resources.UnloadAsset(embedded);
        if(bytes==null&&!Application.isMobilePlatform){
            var path=Path.Combine(Application.streamingAssetsPath,"Frontend","ClassicDayNight.png");
            if(File.Exists(path))bytes=File.ReadAllBytes(path);
        }
        if(bytes==null)return;

        var panorama=new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!panorama.LoadImage(bytes)||panorama.width<ClockDiscSize||panorama.height<ClockDiscSize){
            Destroy(panorama);
            return;
        }
        clockPanorama=panorama.GetPixels32();
        clockPanoramaWidth=panorama.width;
        clockPanoramaHeight=panorama.height;
        Destroy(panorama);

        clockDisc=new Texture2D(ClockDiscSize,ClockDiscSize,TextureFormat.RGBA32,false){
            name="Classic day and night dial",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave
        };
        clockDiscPixels=new Color32[ClockDiscSize*ClockDiscSize];
        float radius=ClockDiscSize*.5f;
        for(int y=0;y<ClockDiscSize;y++)for(int x=0;x<ClockDiscSize;x++){
            var point=new Vector2(x+.5f-radius,y+.5f-radius);
            clockDiscPixels[y*ClockDiscSize+x].a=(byte)(255*Mathf.Clamp01(radius-.5f-point.magnitude));
        }
    }

    void UpdateClockDisc(float hour) {
        // Noon is at the panorama seam and midnight is in its center.
        // Sampling farther left moves the panorama to the right inside the bezel.
        float center=Mathf.Repeat((12-hour)*clockPanoramaWidth/24f,clockPanoramaWidth);
        int scroll=Mathf.RoundToInt(center*ClockSubpixels);
        if(scroll==lastClockScroll)return;
        lastClockScroll=scroll;
        int left=scroll/ClockSubpixels-ClockDiscSize/2+clockPanoramaWidth;
        float blend=(scroll%ClockSubpixels)/(float)ClockSubpixels;
        int bottom=(clockPanoramaHeight-ClockDiscSize)/2;
        for(int y=0;y<ClockDiscSize;y++){
            int row=(bottom+y)*clockPanoramaWidth;
            for(int x=0;x<ClockDiscSize;x++){
                int offset=y*ClockDiscSize+x;
                int from=(left+x)%clockPanoramaWidth;
                var color=Color32.Lerp(clockPanorama[row+from],clockPanorama[row+(from+1)%clockPanoramaWidth],blend);
                color.a=clockDiscPixels[offset].a;
                clockDiscPixels[offset]=color;
            }
        }
        clockDisc.SetPixels32(clockDiscPixels);
        clockDisc.Apply(false);
    }

    void DisposeBattleAtmosphere() {
        ClearBattleAtmosphere();
        if(clockDisc)Destroy(clockDisc);
        if(clockTickGlow)Destroy(clockTickGlow);
    }
}
}
