using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace CastleFight {
public sealed partial class PcGame {
    AssetBundle classicProjectileBundle;JObject classicProjectileIndex;readonly Dictionary<string,GameObject> classicProjectilePrefabs=new Dictionary<string,GameObject>();
    IEnumerator LoadClassicProjectiles(){
        if(MobileContent.Active){yield return MobileContent.Current.EnsurePrefix("ClassicMissiles","Классические снаряды");var text=ContentResources.Load<TextAsset>("ClassicMissiles/index");if(text)classicProjectileIndex=JObject.Parse(text.text);}
        else {string path=MobileContent.Media("Frontend/classic-missiles.windows");if(File.Exists(path)){var operation=AssetBundle.LoadFromFileAsync(path);yield return operation;classicProjectileBundle=operation.assetBundle;if(classicProjectileBundle)classicProjectileIndex=JObject.Parse(classicProjectileBundle.LoadAsset<TextAsset>("Assets/ClassicProjectiles/runtime.json").text);}}
        if(classicProjectileIndex!=null)Debug.Log("CF_CLASSIC_PROJECTILES_READY weapons="+((JObject)classicProjectileIndex["weapons"]).Count+" paths="+((JObject)classicProjectileIndex["paths"]).Count);
    }
    static string ProjectilePath(string value){value=(value??"").Replace('/','\\').ToLowerInvariant();return value.EndsWith(".mdl")||value.EndsWith(".mdx")?value.Substring(0,value.Length-4):value;}
    GameObject ClassicProjectile(string key,int team){
        if(string.IsNullOrEmpty(key)||classicProjectileIndex==null)return null;string id=key+"-t"+team;
        if(classicProjectilePrefabs.TryGetValue(id,out var result))return result;
        result=MobileContent.Active?ContentResources.Load<GameObject>("ClassicMissiles/"+id):classicProjectileBundle?classicProjectileBundle.LoadAsset<GameObject>("Assets/ClassicProjectiles/Prefabs/"+id+".prefab"):null;
        if(result)classicProjectilePrefabs[id]=result;return result;
    }
    GameObject ClassicWeaponMissile(HumanMatch.Shot shot)=>ClassicProjectile(ClassicWeaponKey(shot),shot.team);

    readonly Dictionary<(Material,int),Material> projectileSurfaces=new Dictionary<(Material,int),Material>();
    MaterialPropertyBlock projectileGlowBlock;

    void PolishProjectile(GameObject instance,RangedArt art) {
        if(art==null)return;
        // The shaman's separate HD emitter shares the RGB-only green falloff sheet.
        if(HdModels.Active&&art.key=="o003"&&instance.name.StartsWith("fx_1ffb9317c2f7-",StringComparison.Ordinal))
            PcModel.PrepareReforgedSurfaces(instance,"fx_1ffb9317c2f7");
        if(HumanFx.projectileEnergy&&art.shape is MissileShape.FrostBreath or MissileShape.Ember)
            SoftenProjectileGlow(instance,art.shape==MissileShape.FrostBreath?.45f:.62f);
        var shader=HumanFx.projectileSurface;
        if(!shader||!shader.isSupported||!HumanFx.projectileMaterials||!art.ForgedBody)return;
        int tile=art.SurfaceTile;
        foreach(var renderer in instance.GetComponentsInChildren<Renderer>()) {
            if(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer))continue;
            var materials=renderer.sharedMaterials;
            bool changed=false;
            for(int i=0;i<materials.Length;i++) {
                var source=materials[i];
                if(!source||source.shader.name!="CastleFight/NativeUnit")continue;
                int blend=(int)source.GetFloat("_DstBlend");
                if(blend!=(int)BlendMode.Zero&&blend!=(int)BlendMode.OneMinusSrcAlpha)continue;
                if(blend!=0&&art.shape is not (MissileShape.Hammer or MissileShape.Shell))continue;
                var key=(source,tile);
                if(!projectileSurfaces.TryGetValue(key,out var polished)) {
                    polished=new Material(source) {shader=shader,name=source.name+" (polished)",renderQueue=source.renderQueue};
                    polished.SetTexture("_ProjectileMaterials",HumanFx.projectileMaterials);
                    polished.SetFloat("_SurfaceTile",tile);
                    projectileSurfaces.Add(key,polished);
                }
                materials[i]=polished;
                changed=true;
            }
            if(changed)renderer.sharedMaterials=materials;
        }
    }

    void SoftenProjectileGlow(GameObject instance,float strength) {
        foreach(var renderer in instance.GetComponentsInChildren<Renderer>()) {
            if(renderer is ParticleSystemRenderer) {
                var source=renderer.sharedMaterial;
                if(!source||!source.HasProperty("_TintColor"))continue;
                var color=source.GetColor("_TintColor");
                color.a*=strength;
                projectileGlowBlock??=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(projectileGlowBlock);
                projectileGlowBlock.SetColor("_TintColor",color);
                renderer.SetPropertyBlock(projectileGlowBlock);
                continue;
            }
            var materials=renderer.sharedMaterials;
            bool changed=false;
            for(int i=0;i<materials.Length;i++) {
                var source=materials[i];
                if(!source||source.shader.name!="CastleFight/NativeUnit"||source.GetFloat("_DstBlend")!=(float)BlendMode.One)continue;
                var key=(source,-Mathf.RoundToInt(strength*100));
                if(!projectileSurfaces.TryGetValue(key,out var softened)) {
                    softened=new Material(source) {name=source.name+" (soft glow)"};
                    var tint=source.GetColor("_Tint");
                    tint.a*=strength;
                    softened.SetColor("_Tint",tint);
                    projectileSurfaces.Add(key,softened);
                }
                materials[i]=softened;
                changed=true;
            }
            if(changed)renderer.sharedMaterials=materials;
        }
    }
    string ClassicWeaponKey(HumanMatch.Shot shot){
        if(classicProjectileIndex==null||shot.weapon==null||shot.line<0||shot.line>=match.Lines.Length||!string.IsNullOrEmpty(shot.chaosSpell))return null;
        string missile=shot.weapon.missile??"";
        // Barrage is ordinary weapon damage with different native missile art.
        // Resolve its original art through the same billboard/Death adapter.
        if(missile=="elven:A015")return (string)classicProjectileIndex["paths"]?[ProjectilePath((string)match.Abilities["A015"]?["fields"]?["amat"])];
        if(missile.Contains(":")&&!missile.StartsWith("res:",StringComparison.Ordinal))return null;
        string raw=shot.sourceId>=0&&match.VisualUnit036(shot.sourceId) is HumanMatch.Unit unit?match.Lines[unit.kind].unit:null;
        var line=match.Lines[shot.line];if(raw==null)raw=shot.sourceId<0||string.IsNullOrEmpty(line.unit)||line.buildingWeapons.Contains(shot.weapon)||match.Huts.Any(h=>h.id==shot.sourceId)?line.building:line.unit;
        var list=raw==line.building?line.buildingWeapons:line.weapons;int slot=list==null?-1:Array.IndexOf(list,shot.weapon);
        string key=(string)classicProjectileIndex["weapons"]?[raw+"_"+(slot>=0?slot+1:1)];
        string configured=(string)classicProjectileIndex["paths"]?[ProjectilePath(shot.weapon.missile)];
        // The immutable native index predates authored races' projectile changes.
        // A current explicit art path takes precedence for those races.
        bool authored=raw!=null&&(raw.StartsWith("cU",StringComparison.Ordinal)||raw.StartsWith("nP",StringComparison.Ordinal)||raw.StartsWith("nN",StringComparison.Ordinal)||raw.StartsWith("pU",StringComparison.Ordinal)||raw.StartsWith("bU",StringComparison.Ordinal));
        return authored?configured??key:key??configured;
    }
    GameObject RosterNativePrefab(RangedArt art,string path,int team) {
        if(art==null||art.JadeTowerFire&&HumanFx.batch&&HumanFx.batch.HasRaceSpells)return null;
        // These effects use the existing handcrafted art and ammunition colors.
        if(art.key is "hand-raven" or "hand-raven-arrow" or "hand-shard" or "hand-pierce" or "bU12" or "bU13" or "bU14")
            return null;
        team=HumanMatch.SideOf(team);
        if(path?.StartsWith("elemental:",StringComparison.Ordinal)==true) {
            LoadElementalArt();
            string visual=(string)elementalFxIndex["visuals"]?[path.Substring(10)]?["missile"]?[0]?["key"];
            return HdGeometry040(visual,team)??ElementalFx(visual,team);
        }
        if(path?.StartsWith("corrupted:",StringComparison.Ordinal)==true) {
            LoadCorruptedArt();
            string visual=(string)corruptedFxIndex["visuals"]?[path.Substring(10)]?["missile"]?[0]?["key"];
            return HdGeometry040(visual,team)??CorruptedFx(visual,team);
        }
        if(path=="centaur:axe")return ContentResources.Load<GameObject>("CentaurFx/cAxe-"+team);
        if(path=="elven:A015")path=(string)match.Abilities["A015"]?["fields"]?["amat"];
        var raw=art.key;
        int split=raw.IndexOf('.');
        int slot=1;
        if(split>=0&&int.TryParse(raw.Substring(split+1),out int parsed)){
            slot=parsed+1;
            raw=raw.Substring(0,split);
        }
        var original=ProjectilePath(path);
        string configured=(string)classicProjectileIndex?["paths"]?[original];
        string indexed=(string)classicProjectileIndex?["weapons"]?[raw+"_"+slot];
        bool revised=raw.StartsWith("cU",StringComparison.Ordinal)||raw.StartsWith("nP",StringComparison.Ordinal)
            ||raw.StartsWith("nN",StringComparison.Ordinal)||raw.StartsWith("pU",StringComparison.Ordinal)
            ||raw.StartsWith("bU",StringComparison.Ordinal);
        string key=revised?configured??indexed:indexed??configured;
        var hd=HdGeometry040(HdMissileKey040(path)??key,team);
        return hd?hd:ClassicProjectile(key,team);
    }

    GameObject ClassicOnlineMissile(JObject row){
        string path=(string)row["path"]??"";string key=(string)classicProjectileIndex?["paths"]?[ProjectilePath(path)];
        if(key==null&&path.StartsWith("native:",StringComparison.Ordinal))key=path.Substring(7);
        int team=((int?)row["t"]??0)==networkSlot?0:1;
        var hd=HdGeometry040(HdMissileKey040(path)??key,team);
        return hd?hd:ClassicProjectile(key,team);
    }
}
}
