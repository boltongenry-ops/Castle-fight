using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CastleFight {
internal static class AuthoredAspectArt {
    const int Cell=96, Columns=6;
    static readonly string[] AspectIds={
        "human_defense","human_reinforce","orc_honor","orc_support","undead_army","undead_plague","elven_blood","elven_doom","night_shadow","night_vengeance","north_winter","north_rage",
        "nature_resilience","nature_forest","chaos_blood","chaos_seal","corrupted_rot","corrupted_parasite","elemental_resonance","elemental_storm","mech_armor","mech_heat","naga_depths","naga_creatures",
        "nerub_queen","nerub_toxin","centaur_spear","centaur_caravan","pandaren_resolve","pandaren_revelry","pepe_shell","pepe_ambush","blackhand_iron","blackhand_siege","ultimate_vanguard","ultimate_crossfire",
    };
    static readonly Dictionary<string,Texture2D> Icons=new Dictionary<string,Texture2D>(StringComparer.Ordinal);
    static Texture2D atlas;
    static bool attempted;

    internal static Texture2D Icon(string id) {
        if(Icons.TryGetValue(id,out var icon))return icon;
        int tile=Array.IndexOf(AspectIds,id);
        if(tile<0)return null;
        if(!attempted) {
            attempted=true;
            var resource=Resources.Load<TextAsset>("AuthoredBattleVfx/aspect-atlas");
            var external=MobileContent.Media("Frontend/aspect-atlas.png");
            byte[] data=resource?resource.bytes:File.Exists(external)?File.ReadAllBytes(external):null;
            if(data!=null) {
                atlas=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(!atlas.LoadImage(data)||atlas.width!=Cell*Columns||atlas.height!=Cell*Columns) {
                    UnityEngine.Object.Destroy(atlas);
                    atlas=null;
                }
            }
        }
        if(!atlas)return null;
        icon=new Texture2D(Cell,Cell,TextureFormat.RGB24,false) {
            name="Aspect-"+id,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
        };
        icon.SetPixels(atlas.GetPixels((tile%Columns)*Cell, (Columns-1-tile/Columns)*Cell, Cell, Cell));
        icon.Apply(false,true);
        Icons.Add(id,icon);
        if(Icons.Count==AspectIds.Length) {
            UnityEngine.Object.Destroy(atlas);
            atlas=null;
        }
        return icon;
    }
}
}
