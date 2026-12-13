using System.Collections;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // Lives entirely inside the existing preparation barrier. In particular, do
    // not tell the gateway "loaded" until steering is back on the local worker.
    sealed class ArrivalFlight {
        public HumanMatch owner;
        public int serial;
        public float time;
        public bool landed;
    }
    const float ArrivalDuration=2.36f;
    ArrivalFlight arrival;
    bool ArrivalShowing=>arrival!=null&&versusActive&&arrival.serial==versusSerial&&arrival.owner==match;
    bool ArrivalBuilder=>match!=null&&match.Builders.Length>0&&match.Builders[0]!=null&&match.Builders[0].team==0&&builders[0]&&controls;
    bool ArrivalReady=>versusPrepared&&page==Page.Match&&activeChallenge==null&&!DuoBattle&&!SpectatorOpen&&!sandboxOpen&&!Sandbox
        &&!versusWinter&&!ArenaModal&&!ArenaDraft&&!NetworkBlocked&&!AccountOverlayOpen
        &&(!MobileContent.Active||!MobileContent.Current.Busy)&&ArrivalBuilder&&!match.Finished&&!match.LegendActive
        &&match.Elapsed==0&&match.TickCount==0&&match.Units.Count==0&&match.Huts.Count==0
        &&(versusNetwork?onlineMatch&&!onlineStarted&&!recoveryActive&&network!=null&&network.Connected&&onlineReplica!=null&&(networkSlot==0||networkSlot==1):!onlineMatch);
    bool CanBeginArrival(int generation)=>versusActive&&generation==versusSerial&&arrival==null&&ArrivalReady&&BattleFlyInEnabled;

    static float ArrivalEase(float a,float b,float time){
        float u=Mathf.Clamp01((time-a)/(b-a));
        return u*u*u*(10+u*(6*u-15));
    }
    bool ArrivalSkip()=>Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Return)
        ||Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)||Input.GetMouseButtonDown(2)||Input.mouseScrollDelta.sqrMagnitude>0
        ||Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.RightArrow)||Input.GetKeyDown(KeyCode.Home)
        ||Input.touchCount>0&&Input.GetTouch(0).phase==TouchPhase.Began;
    IEnumerator BattleArrival(int generation){
        if(!CanBeginArrival(generation))yield break;
        var flight=arrival=new ArrivalFlight{owner=match,serial=generation};
        controls.InputBlocked=true;controls.EdgePan=false;
        UpdateFog(true);ApplyFogViews();
        while(ArrivalShowing&&arrival==flight&&ArrivalReady&&flight.time<ArrivalDuration){
            if(ArrivalSkip())break;
            PoseArrival(flight.time/ArrivalDuration);
            yield return null;
            flight.time+=Mathf.Min(.10f,Time.unscaledDeltaTime);
        }
        if(!ArrivalShowing||arrival!=flight)yield break;
        flight.landed=true;LandArrival();
        // Keep the tap or Escape in the preparation frame, not in the live HUD.
        yield return null;
    }
    // PcServerReplica mirrors network slot 1 into local team 0; never aim by
    // remote slot or by the static home coordinates used for the menu preview.
    void LandArrival(){
        if(page!=Page.Match||!controls)return;
        controls.ResetOpeningDrag();
        if(!ArrivalBuilder){controls.FocusMatchStart(StartCamera(options).Distance);controls.GameplayViewport(true);return;}
        controls.FocusWorld(World(match.Builders[0].position),NativeMapCamera.MatchStartDistance*StartCamera(options).Distance);
        controls.GameplayViewport(true);
    }
    void EndArrival(){
        if(ArrivalShowing)LandArrival(); // reconcile the first server snapshot
        arrival=null;
    }
    void PoseArrival(float t){
        float travel=ArrivalEase(.29f,.975f,t),drop=ArrivalEase(-.23f,.65f,t);
        Vector3 aim=Vector3.Lerp(World(Vector2.zero),World(match.Builders[0].position),travel);
        aim.z+=11*Mathf.Sin(travel*Mathf.PI);
        float pitch=56+27*(1-drop);
        float yaw=-9*(1-ArrivalEase(.12f,.93f,t));
        float zoom=Mathf.Lerp(Mathf.Lerp(143,89,drop),NativeMapCamera.MatchStartDistance*StartCamera(options).Distance,ArrivalEase(.49f,1,t));
        var rot=Quaternion.Euler(pitch,yaw,0);
        controls.transform.SetPositionAndRotation(aim-rot*Vector3.forward*zoom,rot);
        controls.GameplayViewport(true,ArrivalEase(.57f,1,t));
    }

    // Only the empty map is established; ApplyFogViews still culls unknown
    // actors throughout. Restore the screen mask before reaching the worker.
    void DrawArrivalFog(){
        float opacity=arrival.landed?1:ArrivalEase(.62f,.93f,arrival.time/ArrivalDuration);
        if(opacity<=0)return;
        var before=GUI.color;
        GUI.color=new Color(before.r,before.g,before.b,before.a*opacity);
        DrawWorldFog();GUI.color=before;
    }

    const string ArrivalText="БОЙ НАЧИНАЕТСЯ";
    readonly GUIContent[] arrivalGlyphs=new GUIContent[ArrivalText.Length];
    readonly float[] arrivalX=new float[ArrivalText.Length];
    GUIStyle arrivalGold,arrivalHint;
    void InitArrivalLettering(){
        arrivalGold=new GUIStyle(heading){fontSize=66,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),
            wordWrap=false,richText=false,clipping=TextClipping.Overflow,normal={textColor=Color.white}};
        arrivalHint=new GUIStyle(label){fontSize=16,alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white}};
        float width=0;
        for(int i=0;i<ArrivalText.Length;i++){
            var glyph=arrivalGlyphs[i]=new GUIContent(ArrivalText[i].ToString());
            float advance=ArrivalText[i]==' '?28:arrivalGold.CalcSize(glyph).x;
            arrivalX[i]=width+.5f*advance;width+=advance+4;
        }
        for(int i=0;i<arrivalX.Length;i++)arrivalX[i]-=(width-4)*.5f;
    }
    void DrawBattleArrival(){
        if(arrival.landed){
            if(versusNetwork&&!onlineStarted&&!NetworkBlocked){
                ResultGlow(640,703,2000,310,new Color(.006f,.009f,.019f,.88f));
                DrawVersusLoading(new Color(.96f,.75f,.39f));
            }
            return;
        }
        if(Event.current.type!=EventType.Repaint)return;
        if(arrivalGold==null)InitArrivalLettering();
        float t=arrival.time/ArrivalDuration,open=ArrivalEase(-.01f,.16f,t),fade=1-ArrivalEase(.48f,.686f,t);
        var full=new Rect(-guiOrigin.x/guiScale,-guiOrigin.y/guiScale,Screen.width/guiScale,Screen.height/guiScale);
        var old=GUI.color;
        float vignette=1-ArrivalEase(.49f,.95f,t);
        Fill(full,new Color(.012f,.02f,.042f,.32f*vignette+.68f*(1-open)));
        ResultGlow(640,full.yMax,full.width*3,430,new Color(.005f,.009f,.019f,.91f*vignette));
        ResultGlow(640,full.yMin,full.width*3,395,new Color(.005f,.009f,.019f,.91f*vignette));
        if(fade>0){
            float opacity=open*fade;
            float y=342-17*(1-fade);
            ResultGlow(640,y,1500,350,new Color(.005f,.01f,.018f,.94f*opacity));
            ResultGlow(640,y,1270,221,new Color(.035f,.017f,.008f,.73f*opacity));
            float length=364*ArrivalEase(.008f,.34f,t);
            var gold=new Color(1,.765f,.373f,opacity);
            for(int side=-1;side<=1;side+=2){
                float sy=y+side*56;
                ResultGlow(640,sy,length*2.7f,30,new Color(1,.56f,.15f,.44f*opacity));
                Fill(new Rect(640-length,sy-.5f,length*2,1.2f),new Color(.98f,.7f,.28f,.61f*opacity));
                ResultDiamond(640,sy,7,gold);
                ResultDiamond(640,sy,3,new Color(.16f,.075f,.024f,opacity));
                ResultDiamond(640-16,sy,2.4f,gold);ResultDiamond(640+16,sy,2.4f,gold);
                float point=640+length*side;
                ResultGlow(point,sy,96,55,new Color(1,.66f,.2f,.81f*opacity));
                ResultDiamond(point,sy,3.8f,new Color(1,.94f,.7f,opacity));
            }
            float glint=1260*ArrivalEase(.15f,.557f,t)-630;
            for(int i=0;i<arrivalX.Length;i++){
                if(ArrivalText[i]==' ')continue;
                float offset=arrivalX[i],k=ArrivalEase(.006f,.207f,t-Mathf.Abs(offset)*.000185f);
                float alpha=k*fade;
                float gx=640+offset*(1+.21f*(1-k)+.13f*(1-fade));
                float gy=y+13*(1-k);
                var rect=new Rect(gx-52,gy-48,104,96);
                float light=Mathf.Clamp01(1-Mathf.Abs(offset-glint)/122);
                if(light>.01f)ResultGlow(gx,gy,146,101,new Color(1,.65f,.14f,light*.4f*alpha));
                GUI.color=new Color(.01f,.01f,.02f,.96f*alpha);rect.y+=4;GUI.Label(rect,arrivalGlyphs[i],arrivalGold);
                GUI.color=new Color(.53f,.278f,.094f,alpha);rect.y-=2;GUI.Label(rect,arrivalGlyphs[i],arrivalGold);
                GUI.color=new Color(1,.839f+light*.16f,.53f+light*.43f,alpha);rect.y-=2;GUI.Label(rect,arrivalGlyphs[i],arrivalGold);
                GUI.color=old;
            }
        }
        GUI.color=new Color(1,.93f,.77f,.81f*open*vignette);
        GUI.Label(new Rect(375,660,530,38),Application.isMobilePlatform?"Коснитесь экрана, чтобы пропустить":"Пробел  ·  Пропустить",arrivalHint);
        GUI.color=old;
    }
}
}

