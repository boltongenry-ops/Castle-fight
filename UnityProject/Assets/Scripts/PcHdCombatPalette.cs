using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    static readonly Color AmberFire=new Color(1.16f,.76f,.58f);
    static readonly Color WinterCyan=new Color(.69f,.95f,1.14f);
    static readonly Color DeepWater=new Color(.58f,1.07f,1.09f);
    static readonly Color GreenVenom=new Color(.75f,1.15f,.64f);
    static readonly Color JadeLight=new Color(.79f,1.12f,.84f);
    static readonly Color ArcaneLilac=new Color(.99f,.79f,1.17f);
    static readonly Color GoldWard=new Color(1.14f,.95f,.72f);
    static readonly Color WornBronze=new Color(1.07f,.88f,.66f);
    static readonly Color BloodRed=new Color(1.14f,.54f,.66f);
    static readonly Color DarkSteel=new Color(.84f,.90f,1.10f);
    readonly HashSet<int> hdStyledPulses=new HashSet<int>();

    static Color HdSheetPalette(string name)=>name switch {
        "acid" or "acid_missile" or "poison"=>GreenVenom,
        "mana_aura" or "boltimpact" or "lightning_missile"=>WinterCyan,
        "shield" or "defend" or "innerfire" or "general_aura" or "devotion" or "prayer" or "resurrect" or "resurrect_caster"=>GoldWard,
        "naga_wave" or "naga_quake" or "naga_wave_impact" or "naga_purge" or "naga_charm"=>DeepWater,
        "incinerate" or "mortar_missile" or "catapult_missile" or "cannon_missile"=>AmberFire,
        "bloodlust" or "orc_damage_aura"=>BloodRed,
        "spellsteal" or "steal_missile" or "blinkin" or "blinkout"=>ArcaneLilac,
        "heal"=>JadeLight,
        _=>new Color(.97f,1.02f,1.045f)
    };

    static (string sheet,Color tint) HdLook(RaceSpellLook look)=>look switch {
        RaceSpellLook.ReefWave or RaceSpellLook.Tide=>("naga_quake",DeepWater),
        RaceSpellLook.Coral=>("naga_charm",DeepWater),
        RaceSpellLook.SeaVenom=>("poison",DeepWater),
        RaceSpellLook.HellCrack=>("stomp",AmberFire),
        RaceSpellLook.HellFire or RaceSpellLook.BrewFire=>("incinerate",AmberFire),
        RaceSpellLook.Hex=>("spellsteal",ArcaneLilac),
        RaceSpellLook.BloodSeal or RaceSpellLook.RedSmoke=>("bloodlust",BloodRed),
        RaceSpellLook.Coil or RaceSpellLook.Welding=>("boltimpact",WinterCyan),
        RaceSpellLook.Exhaust or RaceSpellLook.MetalBurst=>("cannon_missile",AmberFire),
        RaceSpellLook.Venom or RaceSpellLook.SwampSlime=>("poison",GreenVenom),
        RaceSpellLook.Paralysis=>("stun",GreenVenom),
        RaceSpellLook.Corrosion=>("acid",GreenVenom),
        RaceSpellLook.Web=>("net_missile",DarkSteel),
        RaceSpellLook.JadeHeal or RaceSpellLook.HerbalMotes=>("heal",JadeLight),
        RaceSpellLook.JadeRhythm or RaceSpellLook.BrewSplash=>("drums",JadeLight),
        RaceSpellLook.SandCyclone or RaceSpellLook.HoofDust=>("tornado",WornBronze),
        RaceSpellLook.SandSlash=>("cleave",WornBronze),
        RaceSpellLook.WarChant=>("drums",GoldWard),
        RaceSpellLook.Duckweed=>("slow",JadeLight),
        RaceSpellLook.SwampWard=>("shield",JadeLight),
        RaceSpellLook.RavenMist=>("spellsteal",DarkSteel),
        RaceSpellLook.IronWard or RaceSpellLook.BuilderWard=>("shield",GoldWard),
        RaceSpellLook.Bleeding=>("cleave",BloodRed),
        RaceSpellLook.ForgeSparks=>("boltimpact",AmberFire),
        RaceSpellLook.RisingStone=>("stomp",GoldWard),
        RaceSpellLook.Blink=>("blinkin",ArcaneLilac),
        _=>(null,Color.white)
    };

    static (string sheet,Color tint) HdSpellPalette(string id){
        var known=RemainingRaceSpellArt.Pulse(id);
        if(known!=RaceSpellLook.None)return HdLook(known);
        string key=id?.ToLowerInvariant()??"";
        if(key is "undead_cloud" or "undead_decay")return ("poison",GreenVenom);
        if(key is "human:holy" or "human:muster" or "human:reinforce")return ("prayer",GoldWard);
        if(key.Contains("raise")||key.Contains("turn")||key.Contains("resurrect"))return ("resurrect",GoldWard);
        if(key.Contains("heal")||key.Contains("mend")||key.Contains("restor")||key.Contains("prayer"))return ("heal",JadeLight);
        if(key.Contains("frost")||key.Contains("ice")||key.Contains("freeze")||key.Contains("chill"))return ("slow",WinterCyan);
        if(key.Contains("poison")||key.Contains("venom")||key.Contains("plague")||key.Contains("wound"))return ("poison",GreenVenom);
        if(key.Contains("acid")||key.Contains("corrosion"))return ("acid",GreenVenom);
        if(key.Contains("flame")||key.Contains("fire")||key.Contains("burn"))return ("incinerate",AmberFire);
        if(key.Contains("thunder")||key.Contains("lightning")||key.Contains("electric")||key.Contains("spark")||key.Contains("bolt"))return ("boltimpact",WinterCyan);
        if(key.Contains("ward")||key.Contains("armor")||key.Contains("shield")||key.Contains("guard")||key.Contains("deflect")||key.Contains("aegis"))return ("shield",GoldWard);
        if(key.Contains("curse")||key.Contains("shadow")||key.Contains("astral")||key.Contains("void")||key.Contains("steal")||key.Contains("soul")||key.Contains("hex"))return ("spellsteal",ArcaneLilac);
        if(key.Contains("blood")||key.Contains("execute")||key.Contains("bleed"))return ("bloodlust",BloodRed);
        if(key.Contains("rage")||key.Contains("roar")||key.Contains("haste")||key.Contains("frenzy")||key.Contains("chant"))return ("drums",GoldWard);
        if(key.Contains("net")||key.Contains("root")||key.Contains("snare")||key.Contains("trap"))return ("slow",JadeLight);
        if(key.Contains("blink")||key.Contains("teleport"))return (key.Contains("out")?"blinkout":"blinkin",ArcaneLilac);
        if(key.Contains("blast")||key.Contains("explod")||key.Contains("impact")||key.Contains("burst")||key.Contains("stomp"))return ("stomp",AmberFire);
        if(key.Contains("slow")||key.Contains("stun"))return ("stun",ArcaneLilac);
        return (null,Color.white);
    }

    static Color HdMissilePalette(RangedArt art,string path){
        if(art!=null)return art.shape switch {
            MissileShape.FrostBreath=>WinterCyan,
            MissileShape.Ember=>AmberFire,
            MissileShape.Venom=>GreenVenom,
            MissileShape.Arrow or MissileShape.Bolt or MissileShape.Hammer or MissileShape.Spear or MissileShape.Blade=>DarkSteel,
            _=>Color.Lerp(Color.white,art.edge,.36f)
        };
        var semantic=HdSpellPalette(path);
        return semantic.sheet!=null?semantic.tint:new Color(.94f,.99f,1.09f);
    }
}
}
