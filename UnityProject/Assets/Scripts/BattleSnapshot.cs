using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
    internal static class BattleSnapshot {
        static JArray Point(Vector2 p,float height=0)=>new JArray(p.x,height,p.y);
        static float Yaw(Vector2 direction)=>Mathf.Atan2(direction.x,direction.y);
        static JObject Timers(Dictionary<string,float> timers,float regen)=>new JObject{
            ["regen"]=regen,["cooldowns"]=JObject.FromObject(timers)
        };

        static JObject BuildingSpells(HumanMatch match,HumanMatch.Hut hut) {
            var info=Timers(hut.spellTimers,match.HutManaRegeneration(hut));
            if(hut.PausedAutocasts is IEnumerable<string> paused&&paused.Any())info["paused_autocasts"]=new JArray(paused);
            return info;
        }
        public static JObject Capture(HumanMatch match,int viewer,Func<Vector2,bool> visible,
            Func<HumanMatch.Hut,bool> rememberHut,bool aspects=false,float aspectTime=0,bool spectator=false){
            if(viewer<0||viewer>=match.OwnerCount)throw new ArgumentOutOfRangeException(nameof(viewer));
            bool cooperative=match.OwnerCount>2;
            var bankOwners=cooperative?new[]{viewer,1}:new[]{0,1};
            var units=new JArray();
            foreach(var b in match.Builders){
                if(!HumanMatch.SameSide(b.team,viewer)&&!visible(b.position))continue;
                var builder=new JObject{["t"]=b.team,["builder"]=true,["p"]=Point(b.position),
                        ["yaw"]=Yaw(b.direction),["a"]=new JArray(b.pose),["repair"]=b.repairing,
                        ["repair_building"]=b.repairing?b.repairBuilding:-1,
                        ["repair_unit"]=b.repairing?b.repairUnit:-1};
                if(b.team==viewer)builder["jobs"]=new JArray(b.jobs);
                units.Add(builder);
            }
            foreach(var u in match.Units){
                if(!HumanMatch.SameSide(u.team,viewer)&&(!visible(u.position)||!match.NightCanDetect(viewer,u)))continue;
                var actor=new JObject{
                    ["id"]=u.id,["r"]=match.Lines[u.kind].unit,["t"]=u.team,["p"]=Point(u.position,spectator||cooperative?match.Height(u):0),["yaw"]=Yaw(u.direction),
                    ["hp"]=new JArray(u.hp,u.maxHp),["m"]=new JArray(u.mana,u.maxMana),
                    ["stun"]=u.stun,["armor"]=u.armor+match.Stat(u,"armor"),
                    ["a"]=new JArray(u.pose,0,0,u.attackSerial),["auras"]=new JArray(u.auraIds),["abilities"]=new JArray(u.abilities),
                    ["state"]=new JObject{["invisible"]=u.nightInvisible,["panda_split"]=u.pandaSplit,
                        ["stasis"]=u.stasisLeft,["stagger"]=match.PandaStagger(u),
                        ["spell_resist"]=u.spellResist,["crit_chance"]=u.critChance,["crit_multiplier"]=u.critMultiplier,
                        ["evasion"]=u.evasion,["ability_levels"]=JObject.FromObject(u.abilityLevels)},
                    ["spell_ui"]=Timers(u.spellTimers,u.manaRegen+u.auraMana),
                    ["statuses"]=new JArray(u.effects.Where(e=>e.left>0).Select(e=>new JObject{
                        ["id"]=e.id,["code"]=e.id,["remaining"]=e.left,["lifetime"]=e.lifetime,["source_team"]=e.sourceTeam,
                        ["stack_group"]=e.group,["power"]=e.power,["armor"]=e.armor,["haste"]=e.haste,["incoming"]=e.incoming,
                        ["name"]=(string)e.config?["name"],["kind"]=(string)e.config?["kind"],
                        ["slow"]=-e.speed,["root"]=e.root,["ground"]=e.ground
                    }))
                };
                if(spectator||cooperative){
                    actor["line_raw"]=match.Lines[u.kind].building;
                    if(u.attackPoseLeft>0||u.strikeLeft>=0)actor["attack_target"]=u.attackTarget;
                }
                if(u.nerubSwallowed)actor["swallowed"]=true;
                if(match.MoonGuards.TryGetValue(u.id,out var guard))actor["moon"]=new JArray(
                    guard.shield,match.Elapsed-guard.echoAt,guard.echoSerial);
                if(cooperative)actor["damage"]=match.SnapshotWeaponPower(u);
                units.Add(actor);
            }
            var huts=new JArray(match.Huts.Where(h=>HumanMatch.SameSide(h.team,viewer)||visible(h.position)||rememberHut(h))
                .Select(h=>new JObject{["id"]=h.id,["team"]=h.team,["line_raw"]=match.Lines[h.kind].building,["p"]=Point(h.position),
                    ["rally"]=h.team==viewer&&h.rally.HasValue?Point(h.rally.Value):null,
                    ["paid"]=h.paid,["started"]=h.started,["build_left"]=h.buildLeft,["paused"]=h.paused,
                    ["hp"]=new JArray(h.hp,h.maxHp),["m"]=new JArray(h.mana),
                    ["cost"]=h.baseCost,["spent"]=h.spent,["income"]=h.income,["timer"]=h.spawnLeft,
                    ["corrosion"]=Mathf.Max(0,h.nerubCorrosionUntil-match.Elapsed),
                    ["armor"]=match.BuildingArmor(h),["a"]=new JArray(h.attackPoseLeft>0?"Attack":"Stand",0,0,h.attackSerial),
                    ["spell_ui"]=BuildingSpells(match,h)}));
            var snapshot=new JObject{
                ["type"]="snapshot",["units"]=units,["huts"]=huts,["building_autocast"]=true,["building_rally"]=true,
                ["elapsed"]=match.Elapsed,["over"]=match.Finished,["winner"]=match.Winner,
                ["castles"]=new JArray(match.CastleHp.Select((hp,side)=>new JObject{["hp"]=hp,["maxHp"]=match.CastleHealthLimit(side)})),
                ["team_overview"]=new JArray(Enumerable.Range(0,2).Select(team=>new JObject{
                    ["income"]=Enumerable.Range(0,match.OwnerCount).Where(owner=>HumanMatch.SideOf(owner)==team).Sum(owner=>match.Income(owner)),
                    ["buildings"]=match.Huts.Count(h=>HumanMatch.SideOf(h.team)==team&&h.paid&&h.hp>0),
                    ["army"]=Enumerable.Range(0,match.OwnerCount).Where(owner=>HumanMatch.SideOf(owner)==team).Sum(owner=>match.ArmyCount(owner))
                })),
                ["income_in"]=match.IncomeIn,
                ["banks"]=new JArray(bankOwners.Select(team=>Bank(match,team))),
                ["rescue"]=new JArray(bankOwners.Select(owner=>match.RescueCharges[owner])),
                ["rescue_cd"]=new JArray(bankOwners.Select(owner=>match.RescueCooldown[owner])),
                ["kills"]=new JArray(bankOwners.Select(owner=>match.TeamKills[owner])),
                ["aspects"]=new JObject{["enabled"]=aspects,["choices"]=new JArray(bankOwners.Select(owner=>match.Aspects[owner])),["remaining"]=aspectTime},
                ["north_sight"]=new JArray(match.NorthernOrbs.Where(o=>HumanMatch.SameSide(o.team,viewer)).Select(o=>new JObject{["team"]=cooperative?0:viewer,["p"]=Point(o.position)})),
                ["night_sight"]=new JArray(match.NightZones.Where(z=>HumanMatch.SameSide(z.team,viewer)&&z.age<8).Select(z=>new JObject{["team"]=cooperative?0:viewer,["p"]=Point(z.point)})),
                ["projectiles"]=new JArray(match.Shots.Where(s=>!s.hit||s.age-s.duration<=.26f).Select(s=>Projectile(match,s,visible)).Where(p=>p!=null&&visible(new Vector2((float)p["p"][0],(float)p["p"][2]))))
            };
            var pulses=match.Pulses.Where(p=>(cooperative||p.fx?.StartsWith("nerub-",StringComparison.Ordinal)==true
                ||p.fx?.StartsWith("human:",StringComparison.Ordinal)==true
                ||p.fx?.StartsWith("orc:",StringComparison.Ordinal)==true||HumanMatch.AuthoredUndeadPulse(p.fx)||HumanMatch.AuthoredElfPulse(p.fx)||HumanMatch.NorthernNaturePulse(p.fx)||HumanMatch.ElementalCorruptedPulse(p.fx)||RemainingRaceSpellArt.Pulse(p.fx)!=RaceSpellLook.None||p.fx is HumanMatch.MechFlameLineFx or "defend" or "cleave" or "heal" or "heal_direct" or "resurrect" or "resurrect_caster")
                &&visible(p.position)).Select(p=>new JObject{
                ["i"]=p.id,["p"]=Point(p.position),["r"]=p.radius,["fx"]=p.fx,["txt"]=p.text,
                ["age"]=p.age,["duration"]=p.duration,["unit"]=p.visualUnitId,
                ["source"]=p.visualSourceId>0&&visible(p.visualSourcePosition)?p.visualSourceId:-1,
                ["origin"]=p.visualSourceId>0&&visible(p.visualSourcePosition)?Point(p.visualSourcePosition):null,
                ["color"]=new JArray(p.color.r,p.color.g,p.color.b,p.color.a)
            });
            var thunder=match.Shots.Where(s=>s.weapon?.missile=="human:hammer-chain"&&visible(s.start)&&visible(s.end))
                .Select(s=>new JObject {
                    ["i"]=s.id,["p"]=Point(s.end,s.endHeight),["origin"]=Point(s.start,s.startHeight),
                    ["fx"]="human:hammer-chain",["age"]=s.age,["duration"]=s.duration,
                    ["unit"]=s.target,["color"]=new JArray(.36,.8,1,1)
                });
            var waveConfig=match.Abilities["A05M"];
            var undeadWaves=match.UndeadWaves.Select(wave=>new {wave,head=wave.origin+wave.direction*wave.distance})
                .Where(entry=>visible(entry.head)).Select(entry=>new JObject {
                    ["i"]=entry.wave.id,["p"]=Point(entry.head),["origin"]=Point(entry.head-entry.wave.direction),
                    ["r"]=Mathf.Lerp(HumanMatch.F(waveConfig,"start_width"),HumanMatch.F(waveConfig,"end_width"),
                                    entry.wave.distance/Mathf.Max(.01f,HumanMatch.F(waveConfig,"wave_length"))),
                    ["age"]=0,["duration"]=.25f,["fx"]="undead_wave",["color"]=new JArray(.57,.40,.71,1)
                });
            var elfBeams=match.Shots.Where(s=>HumanMatch.ElvenBeamPulse(s.weapon?.missile)!=null&&
                visible(s.start)&&visible(s.end)&&BeamActorVisible(s.sourceId)&&BeamActorVisible(s.target))
                .Select(s=>new JObject {
                    ["i"]=s.id,["p"]=Point(s.end,s.endHeight),["origin"]=Point(s.start,s.startHeight),
                    ["fx"]=HumanMatch.ElvenBeamPulse(s.weapon.missile),["age"]=s.age,["duration"]=s.duration,
                    ["unit"]=s.target,["color"]=new JArray(.57,.84,.83,1)
                });
            float starfallRadius=HumanMatch.F(match.Abilities["A07T"],"area");
            var starfall=match.NightZones.Where(zone=>visible(zone.point)).Select(zone=>new JObject {
                ["i"]=zone.id,["p"]=Point(zone.point),["r"]=starfallRadius,["fx"]="night:starfall:zone",
                ["age"]=zone.age,["duration"]=11,["color"]=new JArray(.58,.68,1,1)
            });
            float orbHeight=HumanMatch.F(match.Abilities["A04I"],"orbFlyHeight",10);
            var winterOrbs=match.NorthernOrbs.Where(orb=>visible(orb.position)).Select(orb=>new JObject {
                ["i"]=orb.id,["p"]=Point(orb.position,orbHeight),["r"]=1,["fx"]="north:orb",
                ["age"]=0,["duration"]=.25f,["color"]=new JArray(.4,.79,1,1)
            });
            var elementalForks=match.Shots.Where(s=>s.weapon?.missile=="elemental_fork"&&visible(s.start)&&visible(s.end))
                .Select(s=>new JObject {
                    ["i"]=s.id,["p"]=Point(s.end,s.endHeight),["origin"]=Point(s.start,s.startHeight),
                    ["fx"]="elemental:fork:beam",["age"]=s.age,["duration"]=s.duration,["color"]=new JArray(.57,.76,1,1)
                });
            var corruptedWaves=match.CorruptedWaves.Select(w=>new {wave=w,head=w.origin+w.direction*w.distance})
                .Where(e=>visible(e.head)).Select(e=>new JObject {
                    ["i"]=e.wave.id,["p"]=Point(e.head),["origin"]=Point(e.head-e.wave.direction),
                    ["r"]=HumanMatch.F(match.Abilities["A04X"],"start_width"),
                    ["fx"]="corrupted:wave:flight",["age"]=0,["duration"]=.25f,["color"]=new JArray(.58,.34,.72,1)
                });
            var nagaWaves=match.ActiveNagaWaves.Where(w=>w.visualId<0).Select(w=>{
                Vector2 point=w.origin+w.direction*w.distance;
                if(!visible(point))return null;
                var previous=point-w.direction*3;
                bool showHeading=visible(previous);
                return new JObject{["i"]=w.visualId,["p"]=Point(point),["origin"]=showHeading?Point(previous):null,
                    ["source"]=showHeading?0:-1,["age"]=0,["duration"]=.25f,["fx"]="naga-wave-front",["color"]=new JArray(.42,1,1,1)};
            }).Where(w=>w!=null);
            var kegs=match.PandaKegs.Where(k=>visible(k.point)).Select(k=>new JObject{
                ["i"]=k.id,["p"]=Point(k.point),["origin"]=Point(k.point-k.heading),
                ["fx"]="jade-keg-flight",["age"]=0,["duration"]=.25f,["color"]=new JArray(1,.8,.42,1)
            });
            var battleEffects=thunder.Concat(kegs).Concat(elfBeams).Concat(elementalForks).Concat(undeadWaves).Concat(nagaWaves)
                .Concat(corruptedWaves).Concat(starfall).Concat(winterOrbs).Concat(pulses);
            // The challenge's telegraphs take priority over incidental spell art when limiting a snapshot.
            if(match.EluneActive)battleEffects=battleEffects.OrderByDescending(row=>
                (string)row["fx"] is HumanMatch.MoonFallWarningFx or HumanMatch.MoonFallImpactFx);
            snapshot["pulses"]=new JArray(battleEffects.Take(160));
            bool BeamActorVisible(int id) {
                var actor=match.VisualUnit036(id);
                return actor==null||!match.Hidden(actor)&&match.NightCanDetect(viewer,actor);
            }
            if(match.LegendActive)snapshot["legend"]=match.LegendPacket();
            if(match.Finished)snapshot["battle_stats"]=match.FinalTotals();
        return snapshot;
        }

        static JObject Bank(HumanMatch match,int team){
            var bag=match.Inventories[team];
            return new JObject{["gold"]=match.Gold[team],["wood"]=match.Wood[team],["limit"]=match.LegendaryLimit[team],
                ["reserved_gold"]=match.ReservedGold(team),["reserved_wood"]=match.ReservedWood(team),["reserved_slots"]=match.ReservedLegendary(team),
                ["items"]=new JArray(bag.slots.Select(item=>new JObject{["id"]=item.id,["count"]=item.count,["cooldown"]=item.cooldown})),
                ["stock"]=JObject.FromObject(bag.stocks),["item_cooldowns"]=JObject.FromObject(bag.cooldowns)};
        }

        static JObject Projectile(HumanMatch match,HumanMatch.Shot shot,Func<Vector2,bool> visible){
            var rosterArt=match.RosterProjectile(shot);
            if(shot.duration<=0||shot.weapon==null||shot.kind==1&&rosterArt==null||shot.weapon.missile=="human:hammer-chain"||
                HumanMatch.ElvenBeamPulse(shot.weapon.missile)!=null)return null;
            float t=shot.kind==1?1:Mathf.Clamp01(shot.age/shot.duration);
            Vector2 p=Vector2.Lerp(shot.start,shot.end,t);
            var orcArt=HumanMatch.OrcProjectileArt(shot);
            var elfArt=match.ElfProjectileStyle(shot);
            bool authoredArc=rosterArt!=null||orcArt!=null||elfArt!=null||match.IsSoulTowerShot(shot);
            float arc=authoredArc?shot.arc*Vector2.Distance(shot.start,shot.end):shot.arc;
            float height=Mathf.Lerp(shot.startHeight,shot.endHeight,t)+4*arc*t*(1-t);
            var row=new JObject{["id"]=shot.id,["path"]=shot.weapon.missile,
                ["p"]=Point(p,height),["origin"]=visible(shot.start)?Point(shot.start,shot.startHeight):null,["relative_height"]=true,["t"]=HumanMatch.SideOf(shot.team),["impact_age"]=shot.hit?(float?)shot.duration:null,["yaw"]=Yaw(shot.end-shot.start),["born"]=match.Elapsed-shot.age};
            if(shot.fromBuilding&&row["origin"].Type!=JTokenType.Null){
                row["tower_owner"]=shot.team;
                row["tower_raw"]=match.Lines[shot.line].building;
            }
            if(rosterArt!=null) {
                row["roster_art"]=rosterArt.key;
                row["flight_duration"]=shot.duration;
                if(shot.kind==1)row["hitscan"]=true;
                if(shot.chaosSpell=="hand-stone")row["flight_cutoff"]=.72f;
            } else if(orcArt!=null) {
                row["orc_art"]=orcArt;
                row["flight_duration"]=shot.duration;
                if(visible(shot.end))row["orc_target"]=shot.target;
            }
            if(rosterArt==null&&match.IsSoulTowerShot(shot))row["soul_bolt"]=true;
            if(rosterArt==null&&elfArt!=null)row["elf_art"]=elfArt;
            var poison=match.NerubProjectileArt(shot);
            if(poison!=null)row["poison_art"]=poison;
            return row;
        }
    }
public sealed partial class HumanMatch {
    internal void ApplyDuoBossState(JObject frame,string transition){
        if(!NetworkReplica||frame==null)return;
        float left=(float?)frame["left"]??0;
        bool second=(bool?)frame["second"]==true;
        if(EluneActive){
            EluneShattered=second;
            EluneSplitPending=(bool?)frame["splitting"]==true;
            EluneQueenPending=(bool?)frame["queen_pending"]==true;
            moonNextStorm=Elapsed+left;
            moonBossSpawned=(bool?)frame["queen_spawned"]==true;
            moonQueen=FindUnit((int?)frame["queen_id"]??-1);
        }else if(ChaosSealActive){
            sealSlainDemons=5-Mathf.Clamp((int?)frame["gift_in"]??5,1,5);
            sealFinale=(bool?)frame["finale"]==true;
            SealMorphAt=(float?)frame["morph_at"]??0;
            SealCastCount=(int?)frame["casts"]??0;
            nextSeal=Elapsed+left;
            string target=(string)frame["target"];
            sealKind=target==null?-1:Array.FindIndex(Lines,line=>line.unitName==target);
            sealWarned=sealKind>=0;
            sealDemons.Clear();
            if(frame["guards"] is JArray guards)foreach(int id in guards.Values<int>()){
                var guard=FindUnit(id);
                if(guard!=null)sealDemons.Add(guard);
            }
        }else if(EternalWinter){
            WinterPhaseTwo=second;WinterCastleFrozen=(bool?)frame["frozen"]==true;
            WinterQueenFelled=(bool?)frame["defeated"]==true;
            winterBoss=FindUnit((int?)frame["queen_id"]??-1);
        }else if(FuneralChoir){
            Movement=(ChoirMovement)((int?)frame["movement"]??0);
            choirStart=Elapsed-((float?)frame["age"]??0);
            nextToll=Elapsed+left;
            ChoirRevealed=(bool?)frame["revealed"]==true;
        }else if(CursedHorde||AbyssTrialActive){
            HordeSecondStage=AbyssSecondPhase=second;
            expertCastleFallen=(bool?)frame["fallen"]==true;
            expertFinalBoss=FindUnit((int?)frame["final_id"]??-1);
        }else if(LastProtocol){
            ProtocolSecondStage=second;
            ProtocolMarch=(bool?)frame["march"]==true;
            if(frame["march_at"] is JArray at&&at.Count==2){
                ProtocolMarchPrevious=ProtocolMarchPosition;
                ProtocolMarchPosition=new Vector2((float)at[0],(float)at[1]);
            }
            ProtocolMarchStrike=(int?)frame["strike"]??0;
            protocolAttackUntil=Elapsed+((bool?)frame["attacking"]==true?.15f:0);
        }else if(QuackActive){
            quackStage=transition=="quack"?1:second?2:0;
            if(second)quackRainAt=Elapsed+left;else quackBellAt=Elapsed+left;
        }
    }

    internal JObject ChallengeBossState(){
        if(EluneActive)return new JObject{["second"]=EluneShattered,["left"]=EluneStormIn,
            ["splitting"]=EluneSplitPending,["queen_pending"]=EluneQueenPending,["queen_spawned"]=moonBossSpawned,
            ["queen_id"]=moonQueen?.id??-1};
        if(ChaosSealActive)return new JObject{["left"]=SealTimeLeft,["target"]=SealTargetName,["casts"]=SealCastCount,["gift_in"]=SealKillsUntilGift,
            ["locked"]=ChaosSealLocked,["finale"]=ChaosSealFinale,["alive"]=SealDemonsAlive,
            ["total"]=SealDemonsTotal,["guards"]=SealGuardIds(),["morph_at"]=SealMorphAt};
        if(EternalWinter)return new JObject{["left"]=WinterChainIn,["second"]=WinterPhaseTwo,
            ["frozen"]=WinterCastleFrozen,["defeated"]=WinterQueenFelled,["storm"]=WinterStormActive,
            ["queen_id"]=WinterBoss?.id??-1,["queen_hp"]=WinterBoss?.hp??0};
        if(FuneralChoir)return new JObject{["movement"]=(int)Movement,["age"]=MovementAge,["revealed"]=ChoirRevealed,
            ["left"]=ChoirTomb?ChoirFinalLeft:TollIn};
        if(CursedHorde)return new JObject{["left"]=HordeNextWaveIn,["second"]=HordeSecondStage,
            ["shamans"]=HordeShamansAlive,["rage"]=HordeAnyRage,
            ["fallen"]=ExpertCastleFallen,["final_hp"]=ExpertFinalBoss?.hp??0,["final_id"]=ExpertFinalBoss?.id??-1};
        if(AbyssTrialActive)return new JObject{["left"]=AbyssRaidIn,["second"]=AbyssSecondPhase,["warning"]=AbyssRaidWarning,
            ["fallen"]=ExpertCastleFallen,["final_hp"]=ExpertFinalBoss?.hp??0,["final_id"]=ExpertFinalBoss?.id??-1};
        if(LastProtocol)return new JObject{["left"]=ProtocolTimeLeft,["march"]=ProtocolMarch,
            ["mask"]=(ProtocolStationAlive(0)?1:0)|(ProtocolStationAlive(1)?2:0),["second"]=ProtocolSecondStage,
            ["open"]=ProtocolGatesOpen,["open_for"]=ProtocolOpenFor,["shot"]=ProtocolShotIn,["warning"]=ProtocolWarningActive,
            ["march_at"]=new JArray(ProtocolMarchPosition.x,ProtocolMarchPosition.y),["strike"]=ProtocolMarchStrike,["attacking"]=ProtocolMarchAttacking};
        if(QuackActive)return new JObject{["left"]=QuackNextWaveIn,["second"]=QuackDownpour};
        return null;
    }

}
}
