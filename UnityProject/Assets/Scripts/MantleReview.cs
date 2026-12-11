#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace CastleFight {
// Isolated capture with actual play-mode shaders, animation clips and equipment.
public sealed class MantleReview:MonoBehaviour {
    const string Flag="CastleFight.MantleCapture";
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Batchmode only");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Flag,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){
        if(!Application.isBatchMode||!SessionState.GetBool(Flag,false))return;
        SessionState.EraseBool(Flag);
        new GameObject("Legend capture").AddComponent<MantleReview>();
    }
    async void Start(){
        try{
            NativeAppearance.AddOptionalProfiles(File.ReadAllText("Assets/SourceAssets/Reforged/native-appearance-hd.json"));
            await BlackHandArt.PrepareCaptain(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ReforgedUnit.shader"));
            for(int i=0;i<19;i++){
                int race=i==18?6:i;
                string id=i==18?"n024":i==4?"n02K":PcGame.GalleryHeroes[i];
                GameObject Load(string key)=>AssetDatabase.LoadAssetAtPath<GameObject>(key=="pU13"?"Assets/Pepe/Generated/pU13-team0.prefab":"Assets/GeneratedReforged/"+key+"-t0.prefab");
                var prefab=race==17?BlackHandArt.Fighter(2,0,true):Load(id);
                if(!prefab)throw new FileNotFoundException(id);
                GameObject pair=null;
                if(i==4){
                    prefab=(await PcGame.ImportRitualActor(Resources.Load<TextAsset>("WinterBattle/DemonTwinWarrior").bytes,id,id,1,4.1f,0,true,mipmaps:true)).Item1;
                    pair=(await PcGame.ImportRitualActor(Resources.Load<TextAsset>("WinterBattle/DemonTwinSorcerer").bytes,"n02L","n02L",1,4,0,true,mipmaps:true)).Item1;
                }
                var scene=new LegendStage(race,prefab,false,Resources.Load<Shader>("AuthoredBattleVfx/HumanImpactLight"),1024,pair);
                try{await scene.CaptureMantles(i);}finally{scene.Dispose();}
                await System.Threading.Tasks.Task.Yield();
            }
            Debug.Log("MANTLE_COMPLETE");EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
internal sealed partial class LegendStage {
    internal async System.Threading.Tasks.Task CaptureMantles(int index){
        var folder=Path.GetFullPath("../../work/RallyFix/mantles/"+index);
        Directory.CreateDirectory(folder);
        camera.enabled=false;
        var pixels=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false);
        var old=RenderTexture.active;

        var subjects=twin?new[]{actor,twin}:new[]{actor};
        var origins=subjects.Select(a=>a.transform.parent.position).ToArray();
        var walks=subjects.Select(a=>a.clips.FirstOrDefault(c=>c&&c.name.StartsWith("Walk",StringComparison.OrdinalIgnoreCase))??a.StandClip()).ToArray();
        foreach(var body in subjects){
            foreach(var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=true;
            var anim=body.animatedRoot.GetComponent<Animation>();
            anim.Stop();anim.enabled=false;
        }
        try{
            Debug.Log("MANTLE "+index+" "+actor.raw+" "+walks[0].name);
            bool full=Environment.GetEnvironmentVariable("CF_MANTLE_VIDEO")=="1";
            for(int k=0;k<(full?84:36);k++){
                float t=k/30f;
                var delta=Vector3.forward*t*3.85f;
                float angle=.19f+1.12f*SmoothStep(0,1,t/2.5f);
                if(twin)angle*=.48f;
                if(index==17)angle*=-1;
                var aim=target+delta-Vector3.forward*(.98f*SmoothStep(0,1,t/1.1f));
                camera.fieldOfView=index is 2 or 4 or 13 or 16?31.5f:27.3f;
                camera.transform.position=aim+new Vector3(Sin(angle)*10.4f,1.35f+2.6f*SmoothStep(0,1,t/2.55f),Cos(angle)*10.4f);
                camera.transform.LookAt(aim);
                rim.transform.position=O+delta+new Vector3(2,3,-2);
                for(int j=0;j<subjects.Length;j++){
                    var a=subjects[j];a.transform.parent.position=origins[j]+delta;
                    var clip=walks[j];clip.SampleAnimation(a.animatedRoot,Repeat(t+.17f*j,clip.length));
                }
                fx.Begin(camera);
                fx.Glow(aim+camera.transform.forward*4,9,6,Tint,.28f);
                fx.Ground(O+delta,9,new Color(.2f,.25f,.31f),.73f,0);
                fx.Ground(O+delta,3,Tint,.31f,0);
                for(int j=0;j<subjects.Length;j++){
                    var a=subjects[j];
                    var p=O+delta+(twin?Vector3.right*(j==0?-1.26f:1.26f):Vector3.zero);
                    fx.Ground(p,1.45f,Color.black,.9f,7,0);
                    if(index==12)LegendMantle.Draw(a,a.raw,fx,p,2*(target.y-O.y),t,showcase:true);
                    else fx.QueueLegend(a,a.raw,p,2*(target.y-O.y),t,null);
                }
                fx.FinishBattle();
                await System.Threading.Tasks.Task.Yield();
                if(!full&&k!=3&&k!=34)continue;
                camera.Render();RenderTexture.active=frame;
                pixels.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(folder,k.ToString("D3")+".jpg"),pixels.EncodeToJPG(96));
            }
        }finally{
            RenderTexture.active=old;Object.Destroy(pixels);

        }
    }
}
}
#endif
