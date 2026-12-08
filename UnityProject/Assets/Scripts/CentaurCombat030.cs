using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    sealed class CentaurHits {public int team,hits;}
    readonly Dictionary<int,CentaurHits> centaurCombatHits=new Dictionary<int,CentaurHits>();
    public int CentaurThrusts,CentaurBreaks,CentaurNeedles,CentaurRallies,CentaurStomps;
    bool CentaurVisible(Unit observer,Unit target)=>target!=null&&target.hp>0&&!SameSide(target.team,observer.team)&&!Invulnerable(target)&&!Hidden(target)&&!CorruptedAirborne(target)&&NightCanDetect(observer.team,target)&&(VisionTest==null||VisionTest(observer.team,target.position))&&(observer.team!=1||BotSeesUnit(target));
    bool CentaurCanCast(Unit unit)=>unit.hp>0&&!Invulnerable(unit)&&!Hidden(unit)&&!Disabled(unit)&&!Silenced(unit)&&unit.stun<=0&&unit.castLeft<0&&unit.castPause<=0&&unit.strikeLeft<0;
    static bool CentaurReady(Unit unit,string id)=>!unit.spellTimers.TryGetValue(id,out float left)||left<=0;
    internal static float CentaurThrustBonus(string raw)=>raw=="cU11"?.70f:.50f;
    float CentaurPhysicalBlock(Unit victim,float amount){
        if(!victim.abilities.Contains("CT19"))return amount;
        float remaining=Mathf.Min(amount,Mathf.Max(1,amount-(Lines[victim.kind].unit=="cU12"?12:7)));
        const string flash="centaur_guard_visual";
        if(remaining<amount&&CentaurReady(victim,flash)){
            victim.spellTimers[flash]=.55f;
            PulseAt(victim.position,1,Color.yellow,"",.45f,"steppe:guard",victim.id);
        }
        return remaining;
    }
    void CentaurCombatHit(Unit source,Unit target,float dealt){
        if(Finished||NetworkReplica||source==null||target==null||source.hp<=0||dealt<=0||SameSide(target.team,source.team))return;
        bool thrust=source.abilities.Contains("CT18"),crack=source.abilities.Contains("CT20"),
            storm=source.abilities.Contains("CT27")||source.abilities.Contains("CT28");
        if(!thrust&&!crack&&!storm)return;
        if(!centaurCombatHits.TryGetValue(source.id,out var state)||state.team!=source.team)centaurCombatHits[source.id]=state=new CentaurHits{team=source.team};
        int hits=++state.hits;
        // Killing blows still advance the fighter's own hit counter. They cannot
        // apply additional damage or a status to an already defeated target.
        if(target.hp<=0)return;
        if(thrust&&hits%4==0){float ratio=CentaurThrustBonus(Lines[source.kind].unit);DamageUnit(target,source.shotDamage*ratio,source.team,Lines[source.kind].weapons[0].attack,false,false,source);CentaurThrusts++;PulseAt(target.position,1.2f,new Color(1,.75f,.25f),"Выпад",.4f,"steppe:thrust",target.id);}
        if(crack&&hits%3==0&&!Invulnerable(target)&&!CorruptedAirborne(target)){
            string effect=Lines[source.kind].unit=="cU13"?"CT22":"CT21";ApplyEffect(target,effect,source.team);CentaurBreaks++;PulseAt(target.position,1.2f,new Color(.85f,.5f,.2f),"Раскол брони",.4f,"steppe:break",target.id);
        }
        if(storm&&hits%3==0&&!Invulnerable(target)&&!CorruptedAirborne(target)){
            bool elite=source.abilities.Contains("CT28");
            ApplyEffect(target,elite?"CT2A":"CT29",source.team);
            float radius=elite?10f:8.7f;
            float dmg=elite?75f:45f;
            foreach(var other in Units.Where(v=>v.id!=target.id&&CentaurVisible(source,v)&&v.spellResist<1&&(v.position-target.position).sqrMagnitude<=radius*radius)
                .OrderBy(v=>(v.position-target.position).sqrMagnitude).ThenBy(v=>v.id).Take(elite?2:1).ToArray())
                DamageUnit(other,dmg,source.team,"magic",true,false,source);
            CentaurBreaks++;
            PulseAt(target.position,2.0f,elite?new Color(1f,.35f,.2f):new Color(.35f,.75f,1f),elite?"Грозовой шквал":"Порыв бури",.55f,"steppe:needles",target.id);
        }
    }
    void TickCentaurCombat(){
        foreach(int id in centaurCombatHits.Keys.Where(id=>!Units.Any(u=>u.id==id&&u.hp>0)).ToArray())centaurCombatHits.Remove(id);
        foreach(var unit in Units.Where(CentaurCanCast).ToArray()){
            // An earlier caster in this same batch may just have stunned or
            // killed this one. Recheck before letting it execute an instant spell.
            if(!CentaurCanCast(unit))continue;
            if(unit.abilities.Contains("CT23")&&unit.mana>=25&&CentaurReady(unit,"CT23")){
                var target=Units.Where(v=>CentaurVisible(unit,v)&&!Flying(v)&&v.spellResist<1&&Vector2.Distance(v.position,unit.position)<=18).OrderBy(v=>(v.position-unit.position).sqrMagnitude).FirstOrDefault();
                if(target!=null){unit.mana-=25;unit.spellTimers["CT23"]=8;unit.castPause=.4f;float damage=Lines[unit.kind].unit=="cU15"?120:60;
                    foreach(var victim in Units.Where(v=>CentaurVisible(unit,v)&&!Flying(v)&&v.spellResist<1&&Vector2.Distance(v.position,target.position)<=5).ToArray())DamageUnit(victim,damage,unit.team,"magic",true,false,unit);
                    CentaurNeedles++;PulseAt(target.position,5,new Color(.95f,.68f,.27f),"Песчаные иглы",.65f,"steppe:needles");
                }
            }
            if(unit.abilities.Contains("CT24")&&unit.mana>=30&&CentaurReady(unit,"CT24")){
                bool senior=Lines[unit.kind].unit=="cU16";
                float range=senior?F(Abilities["CT24"],"senior_range",15):15;
                var allies=Units.Where(v=>SameSide(v.team,unit.team)&&v.hp>0&&v.hp<v.maxHp&&!Invulnerable(v)&&!Hidden(v)&&Lines[v.kind].unit!="YTct"&&(v.position-unit.position).sqrMagnitude<=range*range).OrderBy(v=>v.hp/v.maxHp).ThenBy(v=>v.id).Take(4).ToArray();
                if(allies.Length>0){unit.mana-=30;unit.spellTimers["CT24"]=8;unit.castPause=.4f;float heal=senior?70:35;foreach(var ally in allies){Heal(ally,heal,"steppe:heal");}CentaurRallies++;}
            }
            // Do not spend the .4s cast pause before a charged melee opening:
            // that pause would reset the stride and suppress the Khan's cry.
            if(unit.abilities.Contains("CT26")&&CentaurReady(unit,"CT26")&&CentaurChargeProgress(unit)<1){
                var victims=Units.Where(v=>CentaurVisible(unit,v)&&!Flying(v)&&v.spellResist<1&&Vector2.Distance(v.position,unit.position)<=6).ToArray();
                if(victims.Length>0){
                    unit.spellTimers["CT26"]=10;unit.castPause=.4f;
                    foreach(var victim in victims){
                        if(NagaShieldBlock(victim))continue;
                        DamageUnit(victim,90,unit.team,"magic",true,false,unit);
                        if(victim.hp<=0)continue;
                        float stun=Lines[victim.kind].armorType=="hero"||victim.abilities.Any(id=>(string)Abilities[id]?["kind"]=="resistant_skin")?.5f:1;
                        victim.stun=Mathf.Max(victim.stun,stun);
                        PulseAt(victim.position,1,Color.yellow,"",stun,"steppe:stunned",victim.id);
                    }
                    CentaurStomps++;PulseAt(unit.position,6,new Color(.9f,.7f,.3f),"Топот покорителя",.7f,"steppe:stomp");
                }
            }
        }
    }
}
}
