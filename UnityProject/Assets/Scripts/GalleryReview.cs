#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    internal void ReviewStage(int race,GameObject prefab){
        CloseRaceGallery();
        page=Page.Setup;raceChoice=race;botRaceChoice=-1;
        startGold=500;roundsChoice=3;difficulty=1;
        warcraftFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/SourceAssets/pcui/WarcraftRussian.ttf");
        galleryStage=new LegendStage(race,prefab,false,GalleryShader(),1120);
        galleryStage.camera.enabled=false;
        galleryStage.Studio(1.25f,0);galleryStage.camera.Render();
        galleryLoaded=galleryWanted=race;galleryStart=Time.unscaledTime-1;
        if(!galleryStage.actor)throw new InvalidOperationException("No actor "+race);
    }
    internal void ReviewFrames(string folder,int race,bool movie){
        var rt=galleryStage.frame;
        var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;
        try{
            for(int i=0;i<(movie?90:1);i++){
                float t=movie?i/30f:1.6f;
                float offset=movie?.62f*(Mathf.SmoothStep(0,1,(t-2.7f)/.3f)-1+Mathf.SmoothStep(0,1,t/.35f)):0;
                galleryStage.Studio(t,offset,movie?t-.4f:-1);
                galleryStage.camera.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                if(movie)File.WriteAllBytes(Path.Combine(folder,"shot-"+race+"-"+i.ToString("D3")+".jpg"),pixels.EncodeToJPG(94));
                if(!movie||i==14)File.WriteAllBytes(Path.Combine(folder,"hero-"+race+".png"),pixels.EncodeToPNG());
            }
        }finally{RenderTexture.active=prev;Destroy(pixels);}
    }
    internal void ReviewGui(){
        InitGui();PrepareCampaignArtwork();UpdateGuiMetrics();
        DrawFrontendBleed();
        var prev=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(new Vector3(guiOrigin.x,guiOrigin.y,0),Quaternion.identity,Vector3.one*guiScale);
        DrawRaceSelect();
        GUI.matrix=prev;
    }
    internal void ReviewControls(){
        for(int i=0;i<AllRaceUnity.Length;i++){
            int current=AllRaceUnity[i];
            if(!RaceStaged(current))continue;
            PickGallery(current);
            StepGallery(1);StepGallery(-1);
            if(raceChoice!=current)throw new Exception("Cycle "+current);
        }
        choosingBotRace=true;int player=raceChoice;
        PickGallery(4);StepGallery(1);
        if(player!=raceChoice||botRaceChoice!=11)throw new Exception("Opponent selection");
        choosingBotRace=false;botRaceChoice=-1;
    }
}

public sealed class GalleryReview : MonoBehaviour {
    const string Flag="CastleFight.StandaloneGalleryReview";
    static string Folder=>Path.GetFullPath("../../outputs/Validation/RaceGallery");
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Batchmode only");
        Directory.CreateDirectory(Folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Flag,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){
        if(!Application.isBatchMode||!SessionState.GetBool(Flag,false))return;
        SessionState.EraseBool(Flag);
        var go=new GameObject("Gallery review");
        go.AddComponent<Camera>().cullingMask=0;
        go.AddComponent<GalleryReview>();
    }
    PcGame game;
    int index,step;
    string lastFile;
    double deadline;
    readonly int[] races={0,5,14,16,2,4,10,1,3,6,7,8,9,11,12,13,15,17};
    async void Start(){
        deadline=EditorApplication.timeSinceStartup+260;
        try{
            NativeAppearance.AddOptionalProfiles(File.ReadAllText("Assets/SourceAssets/Reforged/native-appearance-hd.json"));
            await BlackHandArt.PrepareCaptain(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ReforgedUnit.shader"));
            game=gameObject.AddComponent<PcGame>();game.enabled=false;
            game.ReviewControls();
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    void Update(){
        if(EditorApplication.timeSinceStartup>deadline){Debug.LogError("CF_GALLERY_TIMEOUT "+index);EditorApplication.Exit(1);return;}
        if(!game)return;
        try{
            if(step==0){
                if(index==races.Length){Debug.Log("CF_GALLERY_DONE 18");EditorApplication.Exit(0);return;}
                int race=races[index];
                string id=PcGame.GalleryHeroes[race];
                GameObject model=race==17?BlackHandArt.Fighter(2,0,true):AssetDatabase.LoadAssetAtPath<GameObject>(
                    race==16?"Assets/Pepe/Generated/pU13-team0.prefab":"Assets/GeneratedReforged/"+id+"-t0.prefab");
                game.ReviewStage(race,model);
                game.ReviewFrames(Folder,race,index<4);
                lastFile=Path.Combine(Folder,race+".png");
                Debug.Log("CF_GALLERY_FRAME "+race+" "+Screen.width+"x"+Screen.height);
            }
            if(step==4&&index==0)Debug.Log("CF_GALLERY_GUI "+painted);
            if(++step>9){step=0;index++;}
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    int painted;
    void OnGUI(){
        if(!game||step==0)return;
        game.ReviewGui();
        if(Event.current.type==EventType.Repaint){
            painted++;
            if(step!=4)return;
            var pixels=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);pixels.Apply();
            File.WriteAllBytes(lastFile,pixels.EncodeToPNG());Destroy(pixels);
        }
    }
}
}
#endif
