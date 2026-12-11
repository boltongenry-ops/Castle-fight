#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
namespace CastleFight {
public static class LegendPreview {
    // Batchmode entry point without -quit. Allow glTFast's editor updates before capture.
    public static async void Movie(){
        if(!Application.isBatchMode)throw new System.InvalidOperationException("Batchmode only");
        var templates=new GameObject("Legion preview");
        templates.SetActive(false);
        try{
            await BlackHandBuildings.PreviewCourt(templates.transform);
            Render();
            EditorApplication.Exit(0);
        }catch(System.Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        finally{Object.DestroyImmediate(templates);}
    }
    static void Render(){
        string path=Path.GetFullPath("../../work/RallyFix/legends");
        Directory.CreateDirectory(path);
        NativeAppearance.AddOptionalProfiles(File.ReadAllText("Assets/SourceAssets/Reforged/native-appearance-hd.json"));
        string[] raws={"h074","n02G","n01P","e00C","n02K","n02I","n02J","u00D","n027","h03V","e004","h00W","h05G","nN0D","nP0D","cU0A","pU13","bH17"};
        GameObject Model(string id)=>AssetDatabase.LoadAssetAtPath<GameObject>(id=="pU13"?"Assets/Pepe/Generated/pU13-team0.prefab":"Assets/GeneratedReforged/"+id+"-t0.prefab");
        var previous=RenderTexture.active;
        var pixels=new Texture2D(896,392,TextureFormat.RGB24,false);
        for(int race=0;race<raws.Length;race++){
            var model=race==17?BlackHandBuildings.Model(17,0):Model(raws[race]);
            if(!model)throw new FileNotFoundException(raws[race]);
            var scene=new LegendStage(race,model,race==12||race==17,Resources.Load<Shader>("AuthoredBattleVfx/HumanImpactLight"),896,race==4?Model("n02L"):null);
            try{
                var music=LegendScore.Compose(race);
                var pcm=new byte[music.Length*4];
                System.Buffer.BlockCopy(music,0,pcm,0,pcm.Length);
                File.WriteAllBytes(Path.Combine(path,race+".pcm"),pcm);
                bool video=System.Environment.GetEnvironmentVariable("CF_LEGEND_MOVIE")=="1";
                string folder=Path.Combine(path,race.ToString());
                if(video)Directory.CreateDirectory(folder);
                for(int i=0;i<(video?105:1);i++){
                    float age=video?i/25f:1.55f;
                    scene.Animate(age);
                    scene.camera.Render();RenderTexture.active=scene.frame;
                    pixels.ReadPixels(new Rect(0,0,pixels.width,pixels.height),0,0);pixels.Apply();
                    if(video)File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),pixels.EncodeToJPG(94));
                    if(!video||i==39)File.WriteAllBytes(Path.Combine(path,race+".jpg"),pixels.EncodeToJPG(94));
                }
                Debug.Log("CF_LEGEND_PREVIEW "+race+" actor="+(bool)scene.actor);
            }finally{RenderTexture.active=previous;scene.Dispose();}
        }
        Object.DestroyImmediate(pixels);
        PcGame.CheckOnlineArt();
    }
}
}
#endif
