using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static CastleFight.PepeRules;

namespace CastleFight {
static class PepeRules {
    public static readonly Color ReedGreen = new Color(.37f, .85f, .52f);
    public const string PepeMarkId = "PTmp", PepeShieldId = "PShd", MarkImmunity = "PepeMarkImmunity",
        LilyImmunity = "PepeLilyImmunity", DeathSlime = "PSlm";
    public const float ShellAspectBonus = .20f;
}

public sealed partial class HumanMatch {
    const string PepeCannonLock="pepe_cannon_lock";
    const string PepeCastleBreach="PCrk";
    readonly float[] pepeCastleCrackedUntil=new float[2];

    bool PepeAimedShot(Unit unit,Unit target){
        if(target==null||!unit.abilities.Contains("PAim"))return false;
        return ++unit.pepeShots%(int)F(Abilities["PAim"],"count",3)==0;
    }

    bool PepeCrownStrike(Unit unit,Unit target,ref float amount,ref float stun){
        if(unit.hp<=0||!unit.abilities.Contains("PKng"))return false;
        var cfg=Abilities["PKng"];
        if(++unit.pepeCrownHits%(int)F(cfg,"count",4)!=0)return false;
        amount*=F(cfg,"multiplier",1);
        stun=Mathf.Max(stun,PepeControlTime(target,cfg));
        return true;
    }

    float PepeControlTime(Unit unit,JToken cfg){
        bool shortControl=Lines[unit.kind].armorType=="hero"||unit.abilities.Any(a=>(string)Abilities[a]?["kind"]=="resistant_skin");
        return F(cfg,shortControl?"hero_duration":"duration",F(cfg,"duration"));
    }

    void PepeRoyalRoar(Unit caster,Unit focus){
        const string id="PRoa";
        if(!caster.abilities.Contains(id)||!PepeReady(caster.spellTimers,id)||Silenced(caster))return;
        var cfg=Abilities[id];
        float radius=F(cfg,"area");
        var aim=(focus.position-caster.position).normalized;
        var targets=PepeInRange(caster.position,radius).Where(unit=>PepeGround(unit,caster.team)
            &&unit.spellResist<1&&(unit==focus||Vector2.Dot((unit.position-caster.position).normalized,aim)>=.5f))
            .OrderByDescending(unit=>unit==focus).ThenBy(unit=>(unit.position-caster.position).sqrMagnitude)
            .ThenBy(unit=>unit.id).Take((int)F(cfg,"count")).ToArray();
        if(targets.Length==0)return;
        caster.spellTimers[id]=F(cfg,"cd");
        PulseAt(caster.position,2.3f,ReedGreen,"Царский квак",.95f,"pepe-wc3:stomp",caster.id);
        foreach(var target in targets){
            DamageUnit(target,F(cfg,"power"),caster.team,"magic",true,killer:caster);
            ApplyEffect(target,"PRdb",caster.team);
        }
        SpellsCast++;
    }

    void PepeBloodied(Unit unit,float before){
        bool reserve=unit.abilities.Contains("PRes");
        string id=reserve?"PRes":"PRge";
        if((reserve?unit.pepeReserveUsed:unit.pepeRageUsed)||!unit.abilities.Contains(id))return;
        var cfg=Abilities[id];
        float threshold=unit.maxHp*F(cfg,"threshold");
        if(before<threshold||unit.hp>=threshold)return;
        if(reserve)unit.pepeReserveUsed=true;else unit.pepeRageUsed=true;
        ApplyEffect(unit,id);
        PulseAt(unit.position,1.3f,ReedGreen,(string)cfg["name"],.9f,reserve?"heal_direct":"pepe-wc3:bloodlust",unit.id);
    }

    void PepeDeathSlime(Unit unit){
        if(!unit.abilities.Contains(DeathSlime))return;
        float radius=F(Abilities[DeathSlime],"area");
        foreach(var enemy in PepeInRange(unit.position,radius)){
            if(SameSide(enemy.team,unit.team)||enemy.hp<=0||Flying(enemy)||CorruptedAirborne(enemy)||
                Invulnerable(enemy)||enemy.spellResist>=1)continue;
            ApplyEffect(enemy,DeathSlime,unit.team);
        }
        PulseAt(unit.position,radius,ReedGreen,"Болотная слизь",.85f,"pepe:"+DeathSlime);
    }

    void PepeSpikes(Unit victim,Unit attacker,float dealt,Weapon weapon){
        if(dealt<=0||weapon.type!="normal"||attacker==null||attacker.hp<=0||!victim.abilities.Contains("PSpk"))return;
        var cfg=Abilities["PSpk"];
        DamageUnit(attacker,Mathf.Min(F(cfg,"cap"),dealt*F(cfg,"power")),victim.team,"magic",true,killer:victim);
        PulseAt(victim.position,1.0f,ReedGreen,"",.65f,"pepe-wc3:defend",victim.id);
    }

    float PepeBreachArmor(Hut hut)=>hut.pepeBreachUntil>Elapsed
        ?F(Abilities[PepeCastleBreach],"armor"):0;
    float PepeCastleBreachArmor(int side)=>pepeCastleCrackedUntil[side]>Elapsed
        ?F(Abilities[PepeCastleBreach],"castle_armor"):0;

    void PepeNewArtilleryImpact(Shot shot,Hut structure,float structureBefore,Unit victim,float unitBefore){
        Vector2 center=shot.end;
        var skills=Lines[shot.line].stats["abilities"];
        var cfg=Abilities[PepeCastleBreach];
        if(shot.target==-1&&structureBefore>CastleHp[EnemySide(shot.team)]&&CastleHp[EnemySide(shot.team)]>0){
            pepeCastleCrackedUntil[EnemySide(shot.team)]=Elapsed+F(cfg,"duration");
            PulseAt(center,1.6f,Color.yellow,"Пролом",.75f,"pepe-wc3:stomp");
        } else if(structure!=null&&!SameSide(structure.team,shot.team)&&structure.hp>0&&structure.hp<structureBefore){
            structure.pepeBreachUntil=Elapsed+F(cfg,"duration");
            PulseAt(center,1.3f,Color.yellow,"Пролом",.75f,"pepe-wc3:stomp");
        }
        if(victim==null||victim.hp<=0||victim.hp>=unitBefore||!PepeGround(victim,shot.team)
            ||(victim.position-shot.end).sqrMagnitude>shot.weapon.full*shot.weapon.full
            ||!skills.Any(skill=>(string)skill=="PStn")||!PepeReady(victim.spellTimers,PepeCannonLock))return;
        var stun=Abilities["PStn"];
        victim.spellTimers[PepeCannonLock]=F(stun,"cd");
        victim.stun=Mathf.Max(victim.stun,PepeControlTime(victim,stun));
        PulseAt(victim.position,1.2f,Color.yellow,"Оглушение",.85f,"pepe-wc3:stun",victim.id);
    }

    bool PepeCanCleanse(Effect effect,int team) =>
        effect.left>0&&!SameSide(effect.sourceTeam,team)&&(bool?)effect.config?["undispellable"]!=true&&
        (effect.speed<0||effect.haste<0||effect.power<0||effect.armor<0||effect.root||F(effect.config,"dps")>0||
         (string)effect.config?["kind"] is "debuff" or "poison" or "corruption");

    bool PepeNewCast(Unit sage){
        string heal=sage.abilities.Contains("PIn2")?"PIn2":sage.abilities.Contains("PInf")?"PInf":null;
        if(heal==null||Silenced(sage))return false;
        bool Ready(string id)=>sage.abilities.Contains(id)&&HasSpell(sage,id);
        IEnumerable<Unit> Allies(JToken cfg)=>PepeInRange(sage.position,F(cfg,"range",F(cfg,"area")))
            .Where(unit=>SameSide(unit.team,sage.team)&&PepeMainFighter(unit)&&PepeVisible(unit,sage.team));
        bool Animate(string id,Unit target,string fx){
            var cfg=Abilities[id];
            sage.mana-=F(cfg,"mana");
            sage.spellTimers[id]=F(cfg,"cd");
            sage.castPause=.35f;
            sage.pose=sage.finalCastPose="Attack";
            sage.attackSerial++;
            SpellsCast++;
            PulseAt(target.position,1.3f,ReedGreen,"",.9f,fx,target.id);
            return true;
        }
        if(Ready("PRin")){
            var ally=Allies(Abilities["PRin"]).OrderBy(unit=>unit.hp/unit.maxHp).ThenBy(unit=>unit.id)
                .FirstOrDefault(unit=>unit.effects.Any(effect=>PepeCanCleanse(effect,sage.team)));
            if(ally!=null){
                var effect=ally.effects.First(e=>PepeCanCleanse(e,sage.team));
                ally.effects.Remove(effect);RefreshNerubVenomFields(ally);
                return Animate("PRin",ally,"pepe-wc3:naga_purge");
            }
        }
        if(!HasSpell(sage,heal))return false;
        var healing=Abilities[heal];
        var wounded=Allies(healing).Where(unit=>Organic(unit)&&unit.maxHp-unit.hp>=F(healing,"minimum")
             &&!unit.effects.Any(e=>e.left>0&&(e.id=="PInf"||e.id=="PIn2")))
             .OrderBy(unit=>unit==sage).ThenBy(unit=>unit.hp/unit.maxHp).ThenBy(unit=>unit.id).FirstOrDefault();
        if(wounded==null)return false;
        ApplyEffect(wounded,heal,sage.team);
        Heals++;
        return Animate(heal,wounded,"heal_direct");
    }

    static bool PepeReady(Dictionary<string,float> timers, string id) =>
        !timers.TryGetValue(id, out float left) || left <= 0;

    bool PepeAspect(int team, int side) => Aspects[team] == side &&
        teamBaseBuildings[team].Contains("pB31");

    bool PepeVisible(Unit unit, int team,bool requireVision=true) => !Hidden(unit) && !CorruptedAirborne(unit) &&
        NightCanDetect(team, unit) && (!requireVision || VisionTest == null || VisionTest(team, unit.position));

    bool PepeMainFighter(Unit unit) => unit.hp > 0 && !unit.summoned && !ElementalIllusion(unit) &&
        !Invulnerable(unit) && Lines[unit.kind].Producer && Lines[unit.kind].category != "visual";

    bool PepeGround(Unit unit, int team,bool requireVision=true) => !SameSide(unit.team,team) && !Flying(unit) &&
        PepeMainFighter(unit) && PepeVisible(unit, team, requireVision);

    bool PepeHasMark(Unit unit, int team) => unit.effects.Any(effect =>
        effect.id == PepeMarkId && effect.sourceTeam == team && effect.left > 0);

    bool PepeCanMark(Unit unit, int team) => PepeGround(unit, team) &&
        PepeReady(unit.spellTimers, MarkImmunity) && !PepeHasMark(unit, team);

    bool PepeMark(Unit unit, int team, string sourceSkill = "PTmp") {
        if (!PepeCanMark(unit, team)) return false;
        float duration = PepeAspect(team, 1) ? 7 : 5;
        unit.effects.Add(new Effect {id=PepeMarkId, group=PepeMarkId, left=duration, lifetime=duration,
            sourceTeam=team, config=(JObject)Abilities[PepeMarkId]});
        PulseAt(unit.position,1.6f,ReedGreen,"",.7f,"pepe:"+sourceSkill,unit.id);
        return true;
    }

    internal Effect PepeShield(Unit unit) => unit.effects.Find(effect => effect.id == PepeShieldId &&
        effect.left > 0 && effect.power > 0 && effect.sourceTeam == unit.team);

    void PepeGiveShield(Unit unit, float points, float seconds, string sourceSkill = "PShd") {
        var config=(JObject)Abilities[PepeShieldId];
        if(sourceSkill=="PBll"&&F(Abilities["PBll"],"break_slow")>0){
            config=(JObject)config.DeepClone();
            config["break_slow"]=Abilities["PBll"]["break_slow"].DeepClone();
        }
        unit.effects.Add(new Effect {id=PepeShieldId, group=PepeShieldId, left=seconds, lifetime=seconds,
            power=points, sourceTeam=unit.team, config=config,
            rainRelay=QuackActive&&unit.team==1&&sourceSkill=="PGSh"});
        PulseAt(unit.position, 1.2f, ReedGreen, "", .65f, "pepe:"+sourceSkill,unit.id);
    }

    void PepeProtectionFlash(Unit unit,string timer,string effect){
        if(!PepeReady(unit.spellTimers,timer))return;
        unit.spellTimers[timer]=1;
        PulseAt(unit.position,1.2f,ReedGreen,"",.65f,"pepe-wc3:"+effect,unit.id);
    }

    float PepeMitigate(Unit victim, float amount, bool spell, int team,string attack=null,bool direct=false) {
        if (SameSide(team, victim.team) || amount <= 0 || Abilities[PepeShieldId] == null) return amount;
        if(!spell&&direct&&attack=="pierce"&&victim.abilities.Contains("PWet")){
            amount*=1-F(Abilities["PWet"],"power")-(PepeAspect(victim.team,0)?ShellAspectBonus:0);
            PepeProtectionFlash(victim,"pepe_wet_fx","defend");
        }
        if(spell&&attack=="magic"&&victim.abilities.Contains("PSto"))
            PepeProtectionFlash(victim,"pepe_resist_fx","shield");
        string id = victim.abilities.Contains("PBr1") ? "PBr1" : victim.abilities.Contains("PBr2") ? "PBr2" : null;
        if (!spell && id != null && PepeReady(victim.spellTimers, id)) {
            var cfg = Abilities[id];
            amount = Mathf.Max(0, amount - F(cfg, "power"));
            victim.spellTimers[id] = F(cfg, "cd");
            PulseAt(victim.position, 1.1f, ReedGreen, "", .45f, "pepe:"+id,victim.id);
        }
        if (amount > 0 && PepeShield(victim) is Effect shield) {
            float absorbed = Mathf.Min(shield.power, amount);
            shield.power -= absorbed;
            amount -= absorbed;
            if (shield.power <= .001f){
                victim.effects.Remove(shield);
                if(F(shield.config,"break_slow")>0)PepeBellShock(victim,F(shield.config,"break_slow"));
            }
        }
        return amount;
    }

    void PepeBellShock(Unit bearer,float slow){
        var status=new JObject{["id"]="PBel",["name"]="Отзвук болотного колокола",["kind"]="debuff",
            ["duration"]=2.5f,["speed"]=-slow,["stack_group"]="pepe_bell_shock"};
        foreach(var enemy in PepeInRange(bearer.position,5).Where(u=>PepeGround(u,bearer.team)&&u.spellResist<1)
            .OrderBy(u=>(u.position-bearer.position).sqrMagnitude).Take(3).ToArray())
            ApplyEffectData(enemy,status,bearer.team);
        PulseAt(bearer.position,5,ReedGreen,"Отзвук колокола",.70f,"pepe:PBll");
    }

    void PepeChangeTeam(Unit unit) {
        unit.effects.RemoveAll(effect => effect.id == PepeMarkId || effect.id == PepeShieldId);
        unit.spellTimers.Remove(MarkImmunity);
        unit.spellTimers.Remove(LilyImmunity);
    }

    float PepeEvasion(Unit unit) => unit.abilities.Contains("PEva") && Flying(unit)
        ? F(Ranked(unit, "PEva"), "chance") : 0;

    float PepeWeaponBonus(Unit owner, Unit target, Weapon weapon) {
        string id = null;
        if (Flying(target) && weapon.air)
            id = owner.abilities.Contains("PAr1") ? "PAr1" : owner.abilities.Contains("PAr2") ? "PAr2" : null;
        else if (owner.abilities.Contains("PLea") && weapon.type == "normal" && PepeGround(target, owner.team))
            id = "PLea";
        else if (owner.abilities.Contains("PDiv") && PepeGround(target, owner.team) && PepeHasMark(target, owner.team))
            id = "PDiv";
        if (id == null || !PepeReady(owner.spellTimers, id)) return 0;
        var cfg = Ranked(owner, id);
        owner.spellTimers[id] = F(cfg, "cd");
        PulseAt(target.position, 1.45f, ReedGreen, "", .55f, "pepe:"+id,target.id);
        return F(cfg, "power");
    }

    void PepeWeaponHit(Unit owner, Unit target, Weapon weapon) {
        string markSkill = owner.abilities.Contains("PMrk") ? "PMrk" :
            owner.abilities.Contains("PMr2") ? "PMr2" : null;
        if (markSkill != null && PepeReady(owner.spellTimers, markSkill) && PepeMark(target, owner.team, markSkill))
            owner.spellTimers[markSkill] = F(Abilities[markSkill], "cd");
        if (weapon.type != "normal") return;
        if (owner.abilities.Contains("PGSh") && PepeShield(owner) == null && PepeHasMark(target, owner.team)) {
            target.effects.RemoveAll(effect => effect.id == PepeMarkId && effect.sourceTeam == owner.team);
            target.spellTimers[MarkImmunity] = 3;
            float amount = owner.abilities.Contains("PQua") ? 105 : owner.abilities.Contains("PBr2") ? 75 : 45;
            PepeGiveShield(owner, amount * (PepeAspect(owner.team, 0) ? 1.25f : 1), 3,"PGSh");
        }
        if (!owner.abilities.Contains("PQua") || !PepeReady(owner.spellTimers, "PQua")) return;
        var cfg = Abilities["PQua"];
        var victims = PepeInRange(target.position, F(cfg, "area"))
            .Where(unit => unit != target && PepeGround(unit, owner.team)).Take(3).ToArray();
        if (victims.Length == 0) return;
        owner.spellTimers["PQua"] = F(cfg, "cd");
        foreach (var unit in victims) {
            DamageUnit(unit, F(cfg, "power"), owner.team, "normal", false, false, owner);
            ApplyEffect(unit, "PQDb", owner.team);
        }
        PulseAt(target.position, F(cfg, "area"), ReedGreen, "Громовой квак", .8f,"pepe:PQua");
    }

    IEnumerable<Unit> PepeInRange(Vector2 center, float radius) => RadiusUnits035(center, radius)
        .Where(unit => (unit.position - center).sqrMagnitude <= radius * radius);

    void PepeArtilleryImpact(Shot shot) {
        if (FindUnit(shot.sourceId) is not Unit source || !SameSide(source.team,shot.team)) return;
        string id = source.abilities.Contains("PSg1") ? "PSg1" :
            source.abilities.Contains("PSg2") ? "PSg2" : null;
        if (id == null || !PepeReady(source.spellTimers, id)) return;
        var cfg = Abilities[id];
        var enemies = PepeInRange(shot.end, F(cfg, "area")).Where(unit => PepeGround(unit, shot.team))
            .OrderBy(unit => (unit.position - shot.end).sqrMagnitude).ThenBy(unit => unit.id).Take(3).ToArray();
        if (enemies.Length == 0) return;
        source.spellTimers[id] = F(cfg, "cd");
        foreach (var enemy in enemies) ApplyEffect(enemy, (string)cfg["effect"], shot.team);
        PulseAt(shot.end, F(cfg, "area"), ReedGreen, "", .65f,"pepe:"+id);
    }

    bool PepeTryHeal(Unit sage) {
        if(PepeNewCast(sage))return true;
        string heal=sage.abilities.Contains("PHe2")?"PHe2":"PHea";
        if (!sage.abilities.Contains(heal) || !PepeReady(sage.spellTimers, heal) || Silenced(sage)) return false;
        var cfg = Abilities[heal];
        float mana = F(cfg, "mana");
        if (sage.mana < mana) return false;
        var ally = PepeInRange(sage.position, F(cfg, "area"))
            .Where(unit => SameSide(unit.team, sage.team) && PepeMainFighter(unit) && PepeVisible(unit, sage.team)
                && unit.maxHp - unit.hp >= F(cfg, "minimum"))
            .OrderBy(unit => unit.hp / unit.maxHp).ThenBy(unit => unit.id).FirstOrDefault();
        if (ally == null) return false;
        sage.mana -= mana;
        sage.spellTimers[heal] = F(cfg, "cd");
        sage.castPause = .35f;
        sage.pose = sage.finalCastPose = "Attack";
        sage.attackSerial++;
        ally.hp = Mathf.Min(ally.maxHp, ally.hp + F(cfg, "power"));
        Heals++;
        SpellsCast++;
        PulseAt(ally.position, 1, ReedGreen, "", .85f, "pepe:"+heal,ally.id);
        return true;
    }

    void TickPepeBuilding(Hut building) {
        var line = Lines[building.kind];
        if (building.mana < 10 || !line.building.StartsWith("pB", StringComparison.Ordinal) || line.abilities.Length != 1) return;
        string id = line.abilities[0];
        if (id != "PHrn" && id != "PHr2" && id != "PLil" && id != "PBll" && id != "PCry" && id != "PCr2") return;
        if (!building.AutoCastEnabled(id) || !PepeReady(building.spellTimers, id)) return;
        var cfg = Abilities[id];
        float mana = F(cfg, "mana");
        if (building.mana < mana) return;
        bool global = (bool?)cfg["global"] == true;
        IEnumerable<Unit> candidates = global ? Units : PepeInRange(building.position, F(cfg, "area"));
        int count = (int)F(cfg, "count");
        string name = (string)cfg["name"];
        Vector2 center = building.position;
        switch (id) {
            case "PCry":
            case "PCr2":
                var inspired=candidates.Where(unit=>SameSide(unit.team,building.team)&&PepeMainFighter(unit)
                    &&PepeVisible(unit,building.team,!global)&&(unit.attackPoseLeft>0||unit.combatTarget>0)
                    &&!unit.effects.Any(e=>e.group=="pepe_battle_cry"&&e.left>0))
                    .OrderBy(unit=>(unit.position-building.position).sqrMagnitude)
                    .ThenBy(unit=>unit.id).Take(count).ToArray();
                if(inspired.Length==0)return;
                foreach(var unit in inspired){
                    ApplyEffect(unit,id,building.team);
                    if(PepeAspect(building.team,1)){
                        var effect=unit.effects.Find(e=>e.id==id);
                        if(effect!=null)effect.lifetime=effect.left=F(cfg,"duration")+1;
                    }
                    PulseAt(unit.position,1.05f,ReedGreen,"",.75f,"pepe-wc3:bloodlust",unit.id);
                }
                break;
            case "PHrn":
            case "PHr2":
                var marked = candidates.Where(unit => PepeCanMark(unit, building.team))
                    .OrderBy(unit => (unit.position - building.position).sqrMagnitude)
                    .ThenBy(unit => unit.id).Take(count).ToArray();
                if (marked.Length == 0) return;
                foreach (var unit in marked) PepeMark(unit, building.team);
                break;
            case "PLil":
                float radius = F(cfg, "radius");
                bool Eligible(Unit unit) => PepeGround(unit, building.team,!global) &&
                    (!global || unit.spellResist<1) && PepeReady(unit.spellTimers, LilyImmunity);
                var anchors = candidates.Where(Eligible).OrderBy(unit => (unit.position - building.position).sqrMagnitude)
                    .ThenBy(unit => unit.id).ToArray();
                Unit[] slowed = null;
                if(global)slowed=anchors.Take(count).ToArray();
                else foreach (var anchor in anchors) {
                    var cluster = PepeInRange(anchor.position, radius).Where(Eligible).Take(count).ToArray();
                    if (cluster.Length < 2) continue;
                    slowed = cluster;
                    center = anchor.position;
                    break;
                }
                if (slowed == null || slowed.Length < 2) return;
                foreach (var unit in slowed) {
                    unit.spellTimers[LilyImmunity] = 6;
                    ApplyEffect(unit, PepeAspect(building.team, 1) ? "PLD2" : "PLDb", building.team);
                    if(global)PulseAt(unit.position,1.5f,ReedGreen,"",.75f,"pepe-wc3:slow",unit.id);
                }
                break;
            case "PBll":
                var shielded = candidates.Where(unit => SameSide(unit.team, building.team) && PepeMainFighter(unit)
                    && PepeVisible(unit, building.team,!global) && (unit.attackPoseLeft > 0 || unit.combatTarget > 0)
                    && PepeShield(unit) == null).OrderBy(unit => unit.hp / unit.maxHp)
                    .ThenBy(unit => unit.id).Take(count).ToArray();
                if (shielded.Length < 2) return;
                foreach (var unit in shielded) PepeGiveShield(unit,F(cfg,"power"),6,F(cfg,"break_slow")>0?"PBll":"PShd");
                break;
        }
        building.mana -= mana;
        building.spellTimers[id] = F(cfg, "cd");
        SpellsCast++;
        PulseAt(center, id == "PLil" && !global ? F(cfg,"radius") : 2, ReedGreen, name, .9f,"pepe:"+id);
    }
}
}
