using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    const string CentaurReserve="CTCR";
    internal const string CentaurSeniorHarpoon="CT30", CentaurSeniorNet="CT31";
    static readonly Newtonsoft.Json.Linq.JObject SpareCharge=new Newtonsoft.Json.Linq.JObject{
        ["id"]=CentaurReserve,["name"]="Запасной натиск",["kind"]="buff",["duration"]=48
    };
    sealed class CentaurStride {public int team;public float running,quiet,after;public Vector2 point;}
    public sealed class CentaurCloud {public int team;public Vector2 point;public float left=5;}
    public sealed class CentaurSand {public int team,rank;public Vector2 point;public float left=6;}
    readonly bool[] centaurTeam=new bool[MaximumOwners];
    readonly Dictionary<int,CentaurStride> centaurStrides=new Dictionary<int,CentaurStride>();
    readonly HashSet<int> centaurProtected=new HashSet<int>();
    float centaurTick,centaurHealing;
    public readonly List<CentaurCloud> CentaurClouds=new List<CentaurCloud>();
    public readonly List<CentaurSand> CentaurSands=new List<CentaurSand>();
    public int CentaurCharges,CentaurNets,CentaurCasts,CentaurHeals,CentaurSandCasts;
    void InitCentaur(string first,string second){centaurTeam[0]=first=="Centaur Khanates";centaurTeam[1]=second=="Centaur Khanates";}
    public bool IsCentaur(int team)=>ValidOwner(team)&&centaurTeam[team];
    public float CentaurChargeProgress(Unit u)=>u!=null&&centaurStrides.TryGetValue(u.id,out var s)&&s.team==u.team&&Elapsed>=s.after?Mathf.Clamp01(s.running/(u.auraIds.Contains("CT05")?2:3)):0;
    void ObserveCentaurStride(Unit u,Vector2 before,float dt){
        if(!u.abilities.Contains("CT01")||u.hp<=0)return;
        if(!centaurStrides.TryGetValue(u.id,out var s)||!SameSide(s.team,u.team))centaurStrides[u.id]=s=new CentaurStride{team=u.team,point=before};
        bool controlled=u.stun>0||Disabled(u)||Rooted(u)||u.castPause>0||u.castLeft>=0;
        float traveled=Vector2.Distance(before,u.position);
        if(controlled){s.running=0;s.quiet=0;}
        else if(u.pose=="Walk"&&traveled>Mathf.Max(.0001f,dt*.5f)&&traveled<=Mathf.Max(1,MoveSpeed(u)*dt*1.5f)){s.running+=dt;s.quiet=0;}
        else if((s.quiet+=dt)>.35f)s.running=0;
        s.point=u.position;
    }
    void CentaurOpening(Unit u){
        if(!centaurStrides.TryGetValue(u.id,out var stride)||stride.team!=u.team)return;
        if(CentaurChargeProgress(u)<1){
            var reserve=u.effects.Find(effect=>effect.id==CentaurReserve&&effect.left>0&&SameSide(effect.sourceTeam,u.team));
            if(reserve==null||stride.after<=0||Elapsed<stride.after)return;
            u.effects.Remove(reserve);
        }
        var s=stride;s.running=0;s.quiet=0;s.after=Elapsed+6;
        u.shotDamage*=IsCentaur(u.team)&&Aspects[u.team]==0?1.6f:1.4f;CentaurCharges++;
        PulseAt(u.position,1.8f,new Color(.95f,.75f,.3f),"Натиск",.45f,"steppe:charge");
        if(u.abilities.Contains("CT02"))ApplyEffect(u,"CT13",u.team);
        if(u.abilities.Contains("CT07"))foreach(var ally in Units.Where(v=>v.hp>0&&SameSide(v.team,u.team)&&!Invulnerable(v)&&!Hidden(v)&&Vector2.Distance(v.position,u.position)<=15).OrderBy(v=>(v.position-u.position).sqrMagnitude).Take(8))ApplyEffect(ally,"CT10",u.team);
    }
    void CentaurAfterWeapon(Unit source,Unit target,float dealt){
        CentaurCombatHit(source,target,dealt);
        if(source==null||target==null||SameSide(source.team,target.team)||dealt<=0||source.hp<=0||target.hp<=0||!Flying(target)||target.spellResist>=1||Invulnerable(target)||!NightCanDetect(source.team,target))return;
        bool senior=source.abilities.Contains(CentaurSeniorHarpoon);
        string skill=senior?CentaurSeniorHarpoon:"CT03";
        if(!source.abilities.Contains(skill)||!CentaurReady(source,skill))return;
        source.spellTimers[skill]=F(Abilities[skill],"cd",8);
        if(NagaShieldBlock(target))return;
        ApplyEffect(target,senior?CentaurSeniorNet:"CT12",source.team);CentaurNets++;
        PulseAt(target.position,1.3f,Color.yellow,senior?"Усиленный гарпун":"Гарпун",.5f,"steppe:harpoon",target.id);
    }
    float CentaurMissChance(Unit source,Weapon weapon)=>weapon.type=="normal"?Mathf.Clamp01(source.effects.Where(e=>e.left>0&&e.id!="CT11").Sum(e=>F(e.config,"miss"))):MissChance(source);
    void TickCentaur(float dt){
        if(Finished||NetworkReplica||!Enumerable.Range(0,OwnerCount).Any(IsCentaur))return;
        foreach(var cloud in CentaurClouds)cloud.left-=dt;CentaurClouds.RemoveAll(v=>v.left<=0);
        foreach(var sand in CentaurSands)sand.left-=dt;CentaurSands.RemoveAll(s=>s.left<=0);
        centaurTick-=dt;centaurHealing-=dt;if(centaurTick>0)return;centaurTick=.25f;
        foreach(var h in Huts.Where(h=>h.paid&&h.hp>0&&!h.paused&&BuildingDisabled(h)<=0&&Lines[h.kind].abilities.Contains("CT15")).ToArray()){
            if(!h.AutoCastEnabled("CT15")||h.spellTimers.TryGetValue("CT15",out float after)&&after>0||h.mana<45)continue;
            bool deep=Lines[h.kind].building=="c01B";
            var victim=Units.Where(u=>!SameSide(u.team,h.team)&&u.hp>0&&!Flying(u)&&u.spellResist<1&&!Invulnerable(u)&&!Hidden(u)&&NightCanDetect(h.team,u)&&(VisionTest==null||VisionTest(h.team,u.position))&&(h.team!=1||BotSeesUnit(u))&&((bool?)Abilities["CT15"]?["global"]==true||Vector2.Distance(u.position,h.position)<=30))
                .OrderBy(u=>CentaurSands.Any(s=>SameSide(s.team,h.team)&&s.left>1&&s.rank>=(deep?2:1)&&(s.point-u.position).sqrMagnitude<=36)?1:0)
                .ThenBy(u=>(u.position-h.position).sqrMagnitude).ThenBy(u=>u.id).FirstOrDefault();
            if(victim==null)continue;h.mana-=45;h.spellTimers["CT15"]=12;
            CentaurSands.Add(new CentaurSand{team=h.team,rank=deep?2:1,point=victim.position});if(CentaurSands.Count>64)CentaurSands.RemoveAt(0);CentaurSandCasts++;
            PulseAt(victim.position,6,new Color(.68f,.48f,.19f),deep?"Глубокие пески":"Зыбучие пески",6,deep?"steppe:deep-sand":"steppe:quicksand");
        }
        var sandBurns=new Dictionary<int,int>();
        foreach(var sand in CentaurSands.Where(s=>s.rank==2))foreach(var victim in Units.Where(u=>!SameSide(u.team,sand.team)&&u.hp>0&&!Flying(u)&&u.spellResist<1&&!Invulnerable(u)&&!Hidden(u)&&Vector2.Distance(sand.point,u.position)<=6).OrderBy(u=>(u.position-sand.point).sqrMagnitude).Take((int)F(Abilities["CT15"],"legendary_count",8)))sandBurns.TryAdd(victim.id,sand.team);
        foreach(var u in Units.Where(u=>u.hp>0&&!Invulnerable(u)&&!Hidden(u)).ToArray()){
            if(IsCentaur(u.team)&&Aspects[u.team]==1&&(Lines[u.kind].unit??"").StartsWith("cU")&&!centaurProtected.Contains(u.id)&&Units.Any(v=>CentaurVisible(u,v)&&(v.position-u.position).sqrMagnitude<=100)){
                centaurProtected.Add(u.id);ApplyEffect(u,"CT09",u.team);
            }
            if(Flying(u)||u.spellResist>=1)continue;
            int rank=CentaurSands.Where(s=>!SameSide(s.team,u.team)&&Vector2.Distance(s.point,u.position)<=6).Select(s=>s.rank).DefaultIfEmpty(0).Max();
            if(rank>0)ApplyEffect(u,rank==2?"CT17":"CT16",EnemySide(u.team));
            if(sandBurns.TryGetValue(u.id,out int sandOwner))DamageUnit(u,F(Abilities["CT15"],"legendary_dps",24)*.25f,sandOwner,"magic",true);
        }
        centaurProtected.RemoveWhere(id=>!Units.Any(u=>u.id==id&&u.hp>0));
        foreach(int id in centaurStrides.Keys.Where(id=>!Units.Any(v=>v.id==id&&v.hp>0)).ToArray())centaurStrides.Remove(id);
        TickCentaurCombat();
        foreach(var witch in Units.Where(v=>CentaurCanCast(v)&&v.abilities.Contains("CT04")&&v.mana>=35).ToArray()){
            if(witch.spellTimers.TryGetValue("CT04",out float left)&&left>0)continue;
            var target=Units.Where(v=>CentaurVisible(witch,v)&&v.spellResist<1&&Lines[v.kind].weapons.Any(w=>w.type!="normal")&&Vector2.Distance(v.position,witch.position)<=18).OrderBy(v=>(v.position-witch.position).sqrMagnitude).FirstOrDefault();
            if(target==null)continue;witch.mana-=35;witch.spellTimers["CT04"]=10;witch.castPause=.5f;
            CentaurClouds.Add(new CentaurCloud{team=witch.team,point=target.position});if(CentaurClouds.Count>32)CentaurClouds.RemoveAt(0);CentaurCasts++;PulseAt(target.position,6,new Color(.78f,.62f,.32f),"Песчаная завеса",5,"steppe:veil");
        }
        foreach(var u in Units)if(u.hp>0&&u.spellResist<1&&!Invulnerable(u)&&Lines[u.kind].weapons.Any(w=>w.type!="normal")&&CentaurClouds.Any(c=>!SameSide(c.team,u.team)&&Vector2.Distance(c.point,u.position)<=6))ApplyEffect(u,"CT11",EnemySide(u.team));
        if(centaurHealing<=0){centaurHealing=2;var healed=new HashSet<int>();for(int team=0;team<OwnerCount;team++)if(IsCentaur(team)){
            var supplies=Huts.Where(h=>h.team==team&&h.paid&&h.hp>0&&!h.paused&&BuildingDisabled(h)<=0&&Lines[h.kind].building=="c009").ToArray();
            foreach(var u in Units.Where(v=>SameSide(v.team,team)&&!healed.Contains(v.id)&&v.hp>0&&v.hp<v.maxHp&&!Invulnerable(v)&&!Hidden(v)&&((bool?)Abilities["CT06"]?["global"]==true||InsideBase(team,v.position))).OrderBy(v=>v.hp/v.maxHp).Take(Math.Min(ArmyLimit,supplies.Length*5))){healed.Add(u.id);Heal(u,8,"steppe:heal");CentaurHeals++;}
            if(F(Abilities["CT06"],"reserve_duration")>0)foreach(var wagon in supplies)RestockCentaurCharge(wagon);
        }}
    }

    void RestockCentaurCharge(Hut wagon){
        const string ability="CT06";
        if(wagon.spellTimers.TryGetValue(ability,out float wait)&&wait>0)return;
        var riders=Units.Where(u=>SameSide(u.team,wagon.team)&&u.hp>0&&!u.summoned&&u.abilities.Contains("CT01")&&
            !u.effects.Any(effect=>effect.id==CentaurReserve&&effect.left>0)&&
            ((bool?)Abilities[ability]?["global"]==true||(u.position-wagon.position).sqrMagnitude<=24*24)).OrderBy(u=>(u.position-wagon.position).sqrMagnitude).Take(3).ToArray();
        if(riders.Length==0)return;
        foreach(var rider in riders)ApplyEffectData(rider,SpareCharge,wagon.team);
        wagon.spellTimers[ability]=F(Abilities[ability],"cd",16);
        PulseAt(wagon.position,3,new Color(.93f,.69f,.28f),"Запасной натиск",.8f,"steppe:supplies");
    }
}
}
