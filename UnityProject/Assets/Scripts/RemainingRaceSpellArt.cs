using System;

namespace CastleFight {
internal enum RaceSpellLook {
    None=-1,
    ReefWave, Tide, Coral, SeaVenom,
    HellCrack, HellFire, Hex, BloodSeal,
    Coil, Exhaust, Welding, MetalBurst,
    Venom, Paralysis, Corrosion, Web,
    BrewFire, JadeHeal, JadeRhythm, BrewSplash,
    SandCyclone, HoofDust, WarChant, SandSlash,
    Duckweed, SwampSlime, HerbalMotes, SwampWard,
    RedSmoke, RavenMist, IronWard, Bleeding,
    ForgeSparks, RisingStone, BuilderWard, Blink
}

internal static class RemainingRaceSpellArt {
    internal static RaceSpellLook Pulse(string id) {
        switch(id) {
        case "legion:venom":return RaceSpellLook.Venom;
        case "legion:fire":return RaceSpellLook.HellFire;
        case "legion:curse":return RaceSpellLook.RavenMist;
        case "legion:stone":return RaceSpellLook.HoofDust;
        case "naga_quake":case "naga:split":return RaceSpellLook.ReefWave;
        case "naga_wave_impact":case "naga-wave-front":case "naga_purge":case "naga:ward":return RaceSpellLook.Tide;
        case "naga_charm":case "naga:spawn":return RaceSpellLook.Coral;
        case "chaos:eruption:warn":case "chaos:stomp":return RaceSpellLook.HellCrack;
        case "chaos:eruption":case "chaos:fist":case "chaos:fist-impact":return RaceSpellLook.HellFire;
        case "chaos:hex":case "chaos:erase":case "chaos:mana-burn":return RaceSpellLook.Hex;
        case "chaos:roar":case "chaos:seal":case "chaos:gift":return RaceSpellLook.BloodSeal;
        case "mech:grenade":case "mech:ward":case "mech:chain":return RaceSpellLook.Coil;
        case "mech:overheat":case "mech:ignite":return RaceSpellLook.Exhaust;
        case "mech:cleanse":case "mech:mine":return RaceSpellLook.Welding;
        case "mech:blast":return RaceSpellLook.MetalBurst;
        case "nerub-strike":case "nerub-bind":return RaceSpellLook.Paralysis;
        case "nerub-corrosion":case "nerub-vat":case "nerub-devour":return RaceSpellLook.Corrosion;
        case "nerub-emerald":case "nerub-tinge":case "nerub:plague":case "nerub:nurse":return RaceSpellLook.Venom;
        case "nerub-turquoise":case "nerub-area":return RaceSpellLook.SeaVenom;
        case "steppe:veil":case "steppe:sand":case "steppe:quicksand":case "steppe:deep-sand":return RaceSpellLook.SandCyclone;
        case "steppe:charge":case "steppe:stomp":case "steppe:demolish":return RaceSpellLook.HoofDust;
        case "steppe:guard":case "steppe:heal":case "steppe:supplies":return RaceSpellLook.WarChant;
        case "steppe:harpoon":case "steppe:thrust":case "steppe:break":case "steppe:needles":case "steppe:stunned":case "steppe:cleave":return RaceSpellLook.SandSlash;
        case "pepe-wc3:slow":case "pepe:PLil":case "pepe:PBll":case "pepe:PMrk":case "pepe:PMr2":case "pepe:PTmp":return RaceSpellLook.Duckweed;
        case "pepe-wc3:poison":case "pepe:PSlm":case "pepe:PVnm":case "pepe:PVn2":case "pepe:PSg1":case "pepe:PSg2":return RaceSpellLook.SwampSlime;
        case "pepe-wc3:heal":case "pepe-wc3:bloodlust":case "pepe-wc3:stun":case "pepe:PRin":case "pepe:PHea":case "pepe:PHe2":case "pepe:PInf":case "pepe:PIn2":case "pepe:PRes":case "pepe:PHrn":case "pepe:PHr2":return RaceSpellLook.HerbalMotes;
        case "pepe-wc3:defend":case "pepe:PGSh":case "pepe:PShd":case "pepe:PBr1":case "pepe:PBr2":return RaceSpellLook.SwampWard;
        case "blackhand:bleed":case "blackhand:execute":return RaceSpellLook.Bleeding;
        case "blackhand:raven":case "blackhand:curse":case "blackhand:invoke":case "blackhand:tithe":case "blackhand:tithe-hit":return RaceSpellLook.RavenMist;
        case "blackhand:guard":case "blackhand:bash":case "blackhand:pike":case "blackhand:bolt":case "blackhand:stone":case "blackhand:heal":return RaceSpellLook.IronWard;
        case "blackhand:judgment":case "blackhand:bell":case "blackhand:silence":case "blackhand:fire":case "blackhand:berserk":return RaceSpellLook.RedSmoke;
        case "blackhand:poison":return RaceSpellLook.SeaVenom;
        case "ultimate:blink-in":case "ultimate:blink-out":return RaceSpellLook.Blink;
        case "ultimate:rescue":return RaceSpellLook.RisingStone;
        }
        if(id==null)return RaceSpellLook.None;
        if(id.StartsWith("pepe:",StringComparison.Ordinal)||id.StartsWith("pepe-wc3:",StringComparison.Ordinal))
            return RaceSpellLook.Duckweed;
        if(id.StartsWith("jade:",StringComparison.Ordinal))return id switch {
            "jade:panda_gust" or "jade:focus"=>RaceSpellLook.JadeRhythm,
            "jade:panda_stomp"=>RaceSpellLook.BrewSplash,
            _=>RaceSpellLook.BrewFire
        };
        if(!id.StartsWith("final:",StringComparison.Ordinal)||id.Length<11)return RaceSpellLook.None;
        return Status(id.Substring(6,4));
    }

    internal static RaceSpellLook Status(string id)=>id switch {
        "A007" or "A008" or "A07V"=>RaceSpellLook.Coral,
        "A00C" or "A09W"=>RaceSpellLook.SeaVenom,
        "A00B" or "A02T"=>RaceSpellLook.Tide,
        "A012" or "A0FR"=>RaceSpellLook.HellFire,
        "A05V" or "A03R"=>RaceSpellLook.BloodSeal,
        "A018" or "A01G" or "A0FZ" or "A0FS"=>RaceSpellLook.Hex,
        "A09P" or "A09R" or "A10B"=>RaceSpellLook.Coil,
        "A10A" or "A09L" or "A09S" or "A10C" or "A10D"=>RaceSpellLook.Welding,
        "A09E" or "A09F"=>RaceSpellLook.Exhaust,
        "ANVL" or "AUN4" or "AUN5" or "AUPT" or "AUAc" or "AUPs" or "ANV1" or "ANV2"=>RaceSpellLook.Venom,
        "ANVQ"=>RaceSpellLook.Paralysis,
        "ANVS"=>RaceSpellLook.SeaVenom,
        "ANVC" or "ANFH" or "ANFR"=>RaceSpellLook.Corrosion,
        "AUW1" or "AUW2" or "AUWB" or "AUMW" or "ANH1" or "ANH2" or "ANMK" or "ANCF" or "AUC2" or "AUBr" or "ANAR" or "ANSH" or "ANCH" or "NAmr"=>RaceSpellLook.Web,
        "APH2" or "APPI"=>RaceSpellLook.BrewFire,
        "APM1" or "APM2" or "APPo" or "APGd" or "APPD"=>RaceSpellLook.JadeHeal,
        "APFI" or "APPI"=>RaceSpellLook.BrewFire,
        "APGS"=>RaceSpellLook.Coil,
        "APGo" or "APL1" or "APPG" or "APPB" or "APPW" or "APW1" or "APW2"=>RaceSpellLook.JadeRhythm,
        "APH1" or "APPH" or "APSt" or "APKg" or "APS1" or "APS2"=>RaceSpellLook.BrewSplash,
        "CT11" or "CT16" or "CT17"=>RaceSpellLook.SandCyclone,
        "CT05" or "CT09" or "CT10" or "CT13" or "CTCR"=>RaceSpellLook.WarChant,
        "CT12" or "CT29" or "CT21" or "CT22"=>RaceSpellLook.SandSlash,
        "PTmp" or "PLDb" or "PLD2" or "PBel" or "PRdb" or "PWng" or "PSl1" or "PSl2" or "PQDb"=>RaceSpellLook.Duckweed,
        "PVnm" or "PVn2" or PepeRules.DeathSlime=>RaceSpellLook.SwampSlime,
        "PInf" or "PIn2" or "PRes" or "PCry" or "PCr2" or "PRge"=>RaceSpellLook.HerbalMotes,
        "PShd"=>RaceSpellLook.SwampWard,
        "BHW1" or "BHW2"=>RaceSpellLook.Bleeding,
        "BHSl" or "BHCr" or "BHTx"=>RaceSpellLook.RavenMist,
        "BHJu" or "BHKn" or "BHBz"=>RaceSpellLook.RedSmoke,
        "BHIr"=>RaceSpellLook.IronWard,
        "BHPs"=>RaceSpellLook.SeaVenom,
        _=>RaceSpellLook.None
    };

    internal static bool ReplacesLegacyStatus(string id) {
        var look=Status(id);
        return look>=RaceSpellLook.Venom&&look<=RaceSpellLook.Bleeding||id is "BHPs" or "ANVS";
    }
}
}
