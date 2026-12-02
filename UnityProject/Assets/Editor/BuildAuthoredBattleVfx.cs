using System;
using System.IO;
using UnityEditor;

public static class BuildAuthoredBattleVfx {
    // The Windows scripts-only player loads the same shader from the Frontend supplement.
    // Android and full Windows builds can read the shader directly from Resources.
    public static void Windows() {
        var directory=Environment.GetEnvironmentVariable("CF_AUTHORED_VFX_OUTPUT");
        if(string.IsNullOrEmpty(directory))
            directory=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../AuthoredBattleVfx"));
        Directory.CreateDirectory(directory);
        const string asset="Assets/Resources/AuthoredBattleVfx/HumanImpactLight.shader";
        const string manifest="Assets/Resources/AuthoredBattleVfx/manifest.txt";
        const string astral="Assets/EluneBattle/Resources/EluneBattle/Astral.shader";
        const string projectile="Assets/Resources/AuthoredBattleVfx/ProjectileSurface.shader";
        const string materialAtlas="Assets/Resources/AuthoredBattleVfx/ProjectileMaterials.png";
        const string energyAtlas="Assets/Resources/AuthoredBattleVfx/ProjectileEnergy.png";
        const string classicSpells="Assets/Resources/AuthoredBattleVfx/ClassicSpells.png";
        const string wildSpells="Assets/Resources/AuthoredBattleVfx/WildSpells.png";
        const string frontierSpells="Assets/Resources/AuthoredBattleVfx/FrontierSpells.png";
        const string guardContour="Assets/Resources/AuthoredBattleVfx/GuardContour.shader";
        var request=new AssetBundleBuild {
            assetBundleName="human-effects.windows",
            assetNames=new[]{asset,manifest,astral,projectile,materialAtlas,energyAtlas,classicSpells,wildSpells,frontierSpells,guardContour},
            addressableNames=new[]{"human-impact","human-vfx-version","battle-astral","projectile-surface","projectile-materials","projectile-energy",
                "classic-spells","wild-spells","frontier-spells","guard-contour"}
        };
        if(!BuildPipeline.BuildAssetBundles(directory,new[]{request},
            BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode
            |BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.StandaloneWindows64))
            throw new InvalidOperationException("Battle VFX shader bundle build failed.");
    }
}
