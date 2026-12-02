using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
internal enum MissileShape {
    Arrow, Bolt, Spear, Axe, Blade, Slug, Rocket, Shell, Boulder, Ember, Ice, Spark, Spore, Seed, Skull, Wisp,
    Water, Venom, Wind, Soul, Orb, Net, FrostBreath, Hammer
}

internal sealed class RangedArt {
    internal readonly string key;
    internal readonly MissileShape shape;
    internal readonly Color main,edge;
    internal readonly float length,width,spin;
    internal readonly int signature;
    internal bool JadeTowerFire=>key is "pT01" or "pT02";
    internal bool JadeTowerAscended=>key=="pT02";
    internal int SurfaceTile=>shape switch {
        MissileShape.Arrow or MissileShape.Bolt=>key.StartsWith("b",StringComparison.Ordinal)?1:3,
        MissileShape.Spear=>key=="n011"?9:0,
        MissileShape.Axe=>1,
        MissileShape.Hammer=>8,
        MissileShape.Shell or MissileShape.Rocket=>2,
        MissileShape.Boulder=>10,
        _=>0
    };
    internal int EnergyTile=>shape switch {
        MissileShape.Ice or MissileShape.FrostBreath=>0,
        MissileShape.Ember=>1,
        MissileShape.Spark=>2,
        MissileShape.Venom=>3,
        MissileShape.Water=>4,
        MissileShape.Wind or MissileShape.Net=>5,
        MissileShape.Arrow or MissileShape.Bolt or MissileShape.Spear or MissileShape.Axe or MissileShape.Blade or MissileShape.Hammer=>6,
        MissileShape.Orb=>7,
        MissileShape.Seed or MissileShape.Spore=>8,
        MissileShape.Soul or MissileShape.Skull or MissileShape.Wisp=>9,
        MissileShape.Boulder=>10,
        _=>11
    };
    internal bool ForgedBody=>shape is MissileShape.Arrow or MissileShape.Bolt or MissileShape.Spear or MissileShape.Axe
        or MissileShape.Hammer or MissileShape.Blade or MissileShape.Shell or MissileShape.Rocket ||shape==MissileShape.Boulder&&key!="elemental:A0DC";
    static readonly Dictionary<string,RangedArt> All=Build();

    RangedArt(string key,MissileShape shape,Color main,Color edge,uint seed) {
        this.key=key;
        this.shape=shape;
        this.main=Color.Lerp(main,edge,(seed%7)*.043f);
        this.edge=edge;
        length=.85f+(seed%13)*.045f;
        width=.81f+(seed/13%13)*.05f;
        spin=.68f+(seed/169%11)*.086f;
        signature=(int)(seed/1859%4);
    }

    internal static RangedArt Find(string key)=>key!=null&&All.TryGetValue(key,out var art)?art:null;
    internal static RangedArt Weapon(string raw,int slot)=>string.IsNullOrEmpty(raw)?null:
        Find(slot==0?raw:raw+"."+slot);

    // Spell and item missiles retain their dedicated presenter and use the same texture atlas.
    internal static RangedArt ExtraTexture(string path,string effect=null,int kind=0) {
        if(kind==5)return Find("A0AR");
        if(kind==6)return Find("n019");
        if(kind==7)return Find("n01P");
        if(effect is "twins_blast" or "hell_fist")return Find("n001");
        var known=Find(path);
        if(known!=null)return known;
        if(string.IsNullOrEmpty(path))return Find("n005");
        if(path.IndexOf("fire",StringComparison.OrdinalIgnoreCase)>=0||path.IndexOf("flame",StringComparison.OrdinalIgnoreCase)>=0)
            return Find("n001");
        if(path.IndexOf("frost",StringComparison.OrdinalIgnoreCase)>=0||path.IndexOf("ice",StringComparison.OrdinalIgnoreCase)>=0)
            return Find("n014");
        if(path.IndexOf("acid",StringComparison.OrdinalIgnoreCase)>=0||path.IndexOf("poison",StringComparison.OrdinalIgnoreCase)>=0)
            return Find("n01P");
        if(path.IndexOf("lightning",StringComparison.OrdinalIgnoreCase)>=0)return Find("o003");
        if(path.IndexOf("GyroCopter",StringComparison.OrdinalIgnoreCase)>=0)return Find("n02J.1");
        if(path=="final:panda_keg")return Find("nP06");
        return Find("n005");
    }

    static Dictionary<string,RangedArt> Build() {
        var all=new Dictionary<string,RangedArt>(StringComparer.Ordinal);
        // Each token binds one in-game weapon and determines its material, silhouette, geometry and trail.
        Add("c88b45","ffe2a1","Slug:hrif h05C h05C.1|Shell:hmtm h001 h0A2|Hammer:h016|Orb:n005|Bolt:h006");
        Add("8f5143","ffba55","Axe:n00V n01O n02G o00B o008 o006|Spark:o003|Orb:o00F|Spear:o009|Boulder:o001|Spear:o000 o000.1");
        Add("5b9c68","dcff9e","Soul:h01O|Skull:u005 u009 u00D|Wisp:u001|Arrow:n00D|Ember:n01L|Orb:u00A u003");
        Add("5971bb","b5e3fc","FrostBreath:u000");
        Add("de7f36","fff18c","Spark:h014|Orb:h07B h00W|Ember:h00U|Arrow:n022 n023|Bolt:e005|Wisp:n01Y");
        Add("7769c4","dce4ff","Wisp:h073 e000|Seed:e007 e00J|Blade:e002|Arrow:e001 e003 e004 elune_queen");
        Add("4cace1","dbfaff","Ice:n014 h03Q winter_queen|FrostBreath:n010|Orb:n015|Spark:o00A|Spear:n011|Axe:n02I");
        Add("5a9a37","e5fd8c","Seed:n026 e009|Spore:n028|Venom:n02A|Spear:e006|Wisp:e00C|Boulder:n02D|Soul:e00G|Orb:e00G.1");
        Add("bc2b24","ffb05b","Blade:n00A z000|Ember:n001 n02K n02K.1|Soul:n008|Spark:n02L n02L.1");
        Add("91378f","f995df","Blade:n01J|Shell:n01F n01E|Wind:n01D n01B|Orb:n019 n01A");
        Add("408d62","d6ff80","Venom:h04I");
        Add("2ca7d6","d5ffff","Water:h02W h02W.1 h02X h02X.1 h02Y h02Y.1|Wind:o00C o00D o00E|Blade:o00D.1 o00E.1");
        Add("f16928","fff998","Ember:h02Z h03V h030 h030.1");
        Add("6a7ceb","f1d0ff","Spark:h03P h03R h061");
        Add("b0805a","ffe795","Ember:z002 h098|Slug:h06Q h06Q.1 h06R n02J|Rocket:h06R.1 n02J.1|Shell:h06T h06S h099 z003");
        Add("4cacff","c7faeb","Spark:h05L");
        Add("17bcb0","c9fff1","Spear:n00H|Water:n004 n00S|Boulder:n007");
        Add("80ac28","eaffb2","Venom:n01P n01Q n01Q.1 n01R n01R.1 expert_hydra");
        Add("9a7739","f7e3ab","Bolt:nN05 nN06|Spore:nN09|Soul:nN0A|Net:hNT1 hNT2");
        Add("9a9d22","e6ff55","Venom:nN07 nN08 nN0E|Spore:nN0D");
        Add("c57243","ffdfa3","Axe:cU03 cU13|Spear:cU04 cU14|Spore:cU05|Wind:cU15|Orb:cU06|Spark:cU16|Arrow:c008 c018");
        Add("41966a","ddffb4","Arrow:nP03 nP04|Wisp:nP07 nP08|Wind:nP0B nP0G|Spark:nP0C nP0G.1");
        Add("f26716","ffe0a2","Ember:pT01");
        Add("ec501b","fff1b1","Ember:pT02");
        Add("b56f22","ffce58","Ember:nP05 nP0F nP0F.1|Shell:nP06");
        Add("4e8d30","dcff84","Arrow:pU02 pU14 pU04|Spear:pB10.1|Bolt:pB10 pU17|Seed:pU05|Spore:pU18|Shell:pU03 pU15");
        Add("592e30","e7bc9a","Bolt:bU03 bU04 bU04.1|Ember:bU09|Soul:bU10|Boulder:bU11|Ember:bU13|Arrow:bH18");
        Add("69872a","e3ff66","Venom:bU12");
        Add("613b9e","d6acf7","Wisp:bU14");
        Add("348ca9","f0fbff","Ice:north_frost:A04J north_frost:A04L|Spark:north_spell:A080|Ice:north_spell:A082 north_spell:A083 north_spell:A0AK");
        Add("b3c9b0","ffffed","Net:A0AR A0AS");
        Add("6a7ceb","e3f6ff","Spark:elemental:A0D5");
        Add("ab875a","ffdc91","Boulder:elemental:A0DC");
        Add("7652b3","e2d4fb","Soul:corrupted:A04Z corrupted:A069");
        Add("792336","eeba73","Bolt:hand-pierce|Boulder:hand-shard|Arrow:hand-raven|Arrow:hand-raven-arrow");
        return all;

        void Add(string core,string accent,string list) {
            ColorUtility.TryParseHtmlString("#"+core,out var a);
            ColorUtility.TryParseHtmlString("#"+accent,out var b);
            foreach(string role in list.Split('|')) {
                int separator=role.IndexOf(':');
                var shape=(MissileShape)Enum.Parse(typeof(MissileShape),role.Substring(0,separator));
                foreach(string id in role.Substring(separator+1).Split(' ')) {
                    uint hash=2166136261;
                    foreach(char c in id)hash=unchecked((hash^c)*16777619);
                    all.Add(id,new RangedArt(id,shape,a,b,hash));
                }
            }
        }
    }
}

public sealed partial class HumanMatch {
    internal RangedArt RosterProjectile(Shot shot) {
        if(shot.kind==5)return RangedArt.Find(shot.effectId);
        if(shot.kind!=1&&shot.kind!=2&&shot.kind!=3||shot.weapon==null||shot.spell)return null;
        switch(shot.weapon.missile) {
            case "elven:A000":case "elven:A010":case "elven:A08U":
            case "human:hammer-chain":
                return null;
        }
        switch(shot.chaosSpell) {
            case "twins_blast":case "hell_fist":return null;
            case "hand-shard":
                return RangedArt.Find(shot.donorId==1?"bU12":shot.donorId==2?"bU13":shot.donorId==3?"bU14":"hand-shard");
            case "hand-pierce":case "hand-raven":case "hand-raven-arrow":
                return RangedArt.Find(shot.chaosSpell);
        }
        return RangedArt.Find(shot.chaosSpell)??RangedArt.Find(shot.weapon.missile)??shot.weapon.presentation;
    }

    static Weapon[] RangedWeapons(JToken data,string raw) {
        if(data is not JArray rows)return Array.Empty<Weapon>();
        var weapons=new Weapon[rows.Count];
        for(int i=0;i<weapons.Length;i++) {
            var weapon=Weapon.Read(rows[i]);
            if(weapon.type!="normal")weapon.presentation=RangedArt.Weapon(raw,i);
            weapons[i]=weapon;
        }
        return weapons;
    }
}
}
