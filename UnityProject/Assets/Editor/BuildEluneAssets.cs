using System.IO;
using UnityEditor;
using UnityEngine;
public static class BuildEluneAssets {
 public static void Windows(){
  const string destination="Builds/EluneBattle";
  Directory.CreateDirectory(destination);
  var result=BuildPipeline.BuildAssetBundles(destination,new[]{new AssetBundleBuild{
   assetBundleName="elune-ground.windows",assetNames=new[]{"Assets/EluneBattle/Resources/EluneBattle/EluneGround.shader","Assets/EluneBattle/Resources/EluneBattle/EluneUnit.shader"}
  }},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,BuildTarget.StandaloneWindows64);
  if(!result)throw new System.InvalidOperationException("Elune ground shader bundle failed");
  Debug.Log("CF_ELUNE_SHADER_READY");
 }
}
