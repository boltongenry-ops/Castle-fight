using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    public const string EluneTrial="mythic_last_moon";
    internal const string EluneShieldSkill="ELsh",EluneEchoSkill="ELec",EluneHuntSkill="ELht",EluneRoot="ELrt";
    internal const float EluneSplitDuration=7.6f,EluneBandWidth=5.5f;
    const float MoonFallWarning=2, MoonFallRadius=8;
    internal const string MoonFallWarningFx="elune:warning", MoonFallImpactFx="elune:star";
    internal const string EluneQueenLine="elune_queen_boss";
    internal sealed class MoonGuard {
        public float shield,hitAt=-100,echoAt=-100,regenAt;
        public int echoSerial;
    }
    sealed class MoonEcho {
        public Unit source;
        public int target;
        public float due,damage;
        public Weapon weapon;
    }
    internal readonly Dictionary<int,MoonGuard> MoonGuards=new Dictionary<int,MoonGuard>();
    readonly List<MoonEcho> moonEchoes=new List<MoonEcho>();
    readonly Dictionary<int,float> moonRootReady=new Dictionary<int,float>();
    float moonNextTick,moonNextStorm=8,moonNextSweep=1,moonQueenCastAt;
    Unit moonQueen;
    bool moonBossSpawned;
    internal bool EluneActive {get;private set;}
    internal bool EluneShattered {get;private set;}
    internal bool EluneSplitPending {get;private set;}
    internal bool EluneQueenPending {get;private set;}
    internal Unit EluneQueen=>moonQueen;
    internal bool EluneCastleLocked=>EluneActive&&moonBossSpawned&&(moonQueen==null||moonQueen.hp>0);
    internal float EluneStormIn=>Mathf.Max(0,moonNextStorm-Elapsed);
    internal float EluneShieldLimit(Unit unit)=>unit.maxHp*(ExpertTrial?.30f:.24f);
    internal float EluneEchoRatio=>ExpertTrial?.55f:.45f;
    internal bool MoonEnemy(Unit unit)=>EluneActive&&unit!=null&&unit.team==1&&unit.hp>0&&
        !Invulnerable(unit)&&!Hidden(unit)&&Lines[unit.kind].unit!="YTct"&&Lines[unit.kind].speed>0;
    internal bool MoonPlayer(Unit unit)=>unit!=null&&SideOf(unit.team)==0&&unit.hp>0&&!Hidden(unit)&&
        !Invulnerable(unit)&&Lines[unit.kind].unit!="YTct";
    internal float EluneBandX(int index)=>-137+Mathf.Repeat(Elapsed*(index==0?3.3f:-2.8f)+index*137,274);
    internal bool InMoonBand(Vector2 point)=>Mathf.Abs(point.x-EluneBandX(0))<EluneBandWidth||
        Mathf.Abs(point.x-EluneBandX(1))<EluneBandWidth;
    internal bool EluneBossImmune(Unit unit)=>EluneActive&&unit==moonQueen;

    internal static JObject EluneBossCatalog(JObject original,bool expert){
        var catalog=(JObject)original.DeepClone();
        var abilities=(JObject)catalog["abilities"];
        abilities[EluneShieldSkill]=new JObject{["id"]=EluneShieldSkill,["name"]="Лунный панцирь",["kind"]="marker",
            ["card_description"]=true,["description"]=(expert?"30":"24")+"% максимального HP поглощается щитом. Через 6 с без урона щит восстанавливается за 8 с."};
        abilities[EluneEchoSkill]=new JObject{["id"]=EluneEchoSkill,["name"]="Теневое отражение",["kind"]="marker",
            ["card_description"]=true,["description"]="Отражение повторяет залп через 0,35 с и наносит "+(expert?"55":"45")+"% урона оружия. Повторные удары не вызывают способности."};
        abilities[EluneHuntSkill]=new JObject{["id"]=EluneHuntSkill,["name"]="Охота при затмении",["kind"]="marker",
            ["card_description"]=true,["description"]="Выход из тени наносит на 30% больше урона бойцу с менее чем половиной здоровья."};
        if(expert){
            var queen=(JObject)((JArray)catalog["lines"]).First(row=>(string)row["building"]=="h03E").DeepClone();
            queen["building"]=EluneQueenLine;queen["unit"]="elune_queen";
            queen["name"]=queen["unitName"]="Следопытка · Последняя луна";
            queen["base"]=queen["allowed"]=false;queen["category"]="boss";queen["slots"]=0;
            queen["upgrades"]=new JArray();queen["abilities"]=new JArray();queen["buildingStats"]=new JObject();
            var stats=queen["stats"];
            stats["hp"]=12000;stats["armor"]=12;stats["armor_type"]="hero";stats["speed"]=10;
            stats["unit_types"]="hero";stats["attack_type"]="magic";stats["hp_regen"]=0;
            stats["damage"]=230;
            foreach(var weapon in (JArray)stats["weapons"]){weapon["damage"]=230;weapon["cooldown"]=1.35f;weapon["attack_type"]="magic";}
            abilities["ELrs"]=new JObject{["id"]="ELrs",["name"]="Гнев расколотой луны",["kind"]="marker",["card_description"]=true,
                ["description"]="Каждые 12 с опутывает до 3 ближайших врагов на 2,5 с и отмечает три области звездопада. Через 2 с наносит по 130 магического урона в каждой области."};
            ((JArray)stats["abilities"]).Add("ELrs");
            ((JArray)catalog["lines"]).Add(queen);
        }
        return catalog;
    }

    void BeginElune(){
        EluneActive=ChallengeFamily==EluneTrial&&TeamNight[1];
        if(!EluneActive)return;
        foreach(var unit in Units)if(MoonEnemy(unit))CreateMoonGuard(unit);
    }

    void CreateMoonGuard(Unit unit){
        if(MoonEnemy(unit)&&!MoonGuards.ContainsKey(unit.id))MoonGuards[unit.id]=new MoonGuard{shield=EluneShieldLimit(unit)};
    }

    void StrengthenMoonSpawn(Unit unit){
        if(!MoonEnemy(unit))return;
        if(Lines[unit.kind].building!=EluneQueenLine){
            float health=ExpertTrial?1.50f:1.35f;
            unit.maxHp*=health;unit.hp*=health;unit.armor+=ExpertTrial?4:3;
            if(Lines[unit.kind].weapons.Length==1)
                unit.attackOverride=Lines[unit.kind].weapons[0].damage*(ExpertTrial?1.30f:1.20f);
        }
        Grant(unit,EluneShieldSkill);Grant(unit,EluneEchoSkill);
        if(unit.abilities.Contains("A077")||unit.abilities.Contains("A078"))Grant(unit,EluneHuntSkill);
    }

    float AbsorbMoonShield(Unit unit,float damage){
        if(!MoonEnemy(unit)||damage<=0)return damage;
        if(!MoonGuards.TryGetValue(unit.id,out var guard)){CreateMoonGuard(unit);guard=MoonGuards[unit.id];}
        guard.hitAt=Elapsed;
        guard.regenAt=Elapsed+6;
        float shielded=Mathf.Min(damage,guard.shield);
        guard.shield-=shielded;
        return damage-shielded;
    }

    float MoonOpening(Unit source,Unit target,float damage)=>MoonEnemy(source)&&source.nightInvisible&&
        target!=null&&target.hp<target.maxHp*.5f?damage*.3f:0;

    void QueueMoonEcho(Unit source,Weapon primary){
        if(!MoonEnemy(source)||moonEchoes.Count>=ArmyLimit*8)return;
        void Queue(int target){
            var weapon=primary.Copy();
            weapon.type="missile";weapon.speed=36;weapon.arc=.10f;weapon.homing=true;
            weapon.missile=@"Abilities\Weapons\MoonPriestessMissile\MoonPriestessMissile.mdl";
            weapon.full=weapon.half=weapon.quarter=0;weapon.pattern=null;
            moonEchoes.Add(new MoonEcho{source=source,target=target,due=Elapsed+.35f,damage=source.shotDamage*EluneEchoRatio,weapon=weapon});
        }
        Queue(source.attackTarget);
        foreach(string id in source.abilities){
            var cfg=Abilities[id];
            if((bool?)cfg?["projectile_barrage"]!=true)continue;
            int count=Mathf.Max(0,(int)F(cfg,"count")-1);
            foreach(var target in RadiusUnits035(source.position,F(cfg,"area"))
                .Where(u=>u.id!=source.attackTarget&&Valid(u,source.team,cfg,false)&&
                    (u.position-source.position).sqrMagnitude<=F(cfg,"area")*F(cfg,"area"))
                .OrderBy(u=>(u.position-source.position).sqrMagnitude).ThenBy(u=>u.id).Take(count))
                Queue(target.id);
            break;
        }
    }

    void TickMoonEchoes(){
        for(int i=moonEchoes.Count-1;i>=0;i--){
            var echo=moonEchoes[i];
            if(echo.due>Elapsed)continue;
            moonEchoes.RemoveAt(i);
            var source=echo.source;
            if(!MoonEnemy(source)||!TargetAlive(echo.target))continue;
            var target=FindUnit(echo.target);
            if(target!=null&&(SameSide(source.team,target.team)||WeaponFor(source,target)==null))continue;
            var start=source.position+new Vector2(.7f,1.8f);
            var shot=AddShot(source.team,source.kind,source.id,echo.target,start,TargetPosition(echo.target,source.team),
                echo.damage,echo.weapon,0,3);
            shot.chaosSpell="elune-echo";shot.nightSecondary=true;
            if(MoonGuards.TryGetValue(source.id,out var state)){state.echoAt=Elapsed;state.echoSerial++;}
        }
    }

    bool ImpactMoonEcho(Shot shot){
        if(shot.chaosSpell!="elune-echo")return false;
        var victim=FindUnit(shot.target);
        if(victim!=null&&(SameSide(victim.team,shot.team)||Hidden(victim)||Invulnerable(victim)||Flying(victim)&&!shot.weapon.air))return true;
        if(TargetAlive(shot.target))ResolveAttack(shot.sourceId,shot.team,shot.target,shot.damage,shot.weapon,0,passives:false);
        return true;
    }

    bool MoonCastleHit(int team,float damage){
        if(!EluneActive||team!=1)return false;
        if(EluneSplitPending||EluneCastleLocked)return true;
        float half=CastleHealthLimit(1)*.5f;
        if(!EluneShattered&&CastleHp[1]-damage<=half){
            CastleHp[1]=half;
            EluneSplitPending=true;
            return true;
        }
        if(ExpertTrial&&!moonBossSpawned&&CastleHp[1]-damage<=0){
            moonBossSpawned=true;EluneQueenPending=true;CastleHp[1]=1;
            return true;
        }
        return false;
    }

    internal void ReleaseMoonSplit(){
        if(!EluneSplitPending)return;
        EluneSplitPending=false;EluneShattered=true;moonNextStorm=Elapsed;
        PulseAt(CastlePosition(1),22,new Color(.67f,.7f,1),"Луна расколота",2,"elune:fracture");
    }

    internal void ReleaseMoonQueen(){
        if(!EluneQueenPending)return;
        EluneQueenPending=false;
        int kind=Kind(EluneQueenLine);
        moonQueen=Spawn(1,kind,CastlePosition(1)+new Vector2(-12,0));
        moonQueen.maxHp=moonQueen.hp=12000*BossScale;moonQueen.onRoad=true;
        MoonGuards[moonQueen.id].shield=EluneShieldLimit(moonQueen);
        moonQueen.noBounty=moonQueen.noCorpse=true;moonQueenCastAt=Elapsed+5;
        PulseAt(moonQueen.position,8,new Color(.58f,.6f,1),"Последняя охота",2,"elune:fracture",moonQueen.id);
    }

    void TickElune(float dt){
        if(!EluneActive||NetworkReplica)return;
        TickMoonEchoes();
        if(moonQueen!=null&&moonQueen.hp>0&&Elapsed>=moonQueenCastAt){
            moonQueenCastAt=Elapsed+12;
            var prey=Units.Where(u=>MoonPlayer(u)&&u.spellResist<1&&(u.position-moonQueen.position).sqrMagnitude<=1600).OrderBy(u=>(u.position-moonQueen.position).sqrMagnitude).Take(3).ToArray();
            foreach(var unit in prey){
                ApplyEffectData(unit,new JObject{["id"]=EluneRoot,["name"]="Лунные оковы",["kind"]="debuff",["duration"]=2.5f,["hero_duration"]=1.25f,["root"]=true},1);
                QueueMoonFall(unit.position,"Гнев луны");
            }
            if(prey.Length>0){moonQueen.pose="Spell";moonQueen.castPause=1;moonQueen.finalCastPose="Spell";}
        }
        if(Elapsed>=moonNextTick){
            float step=.25f;moonNextTick=Elapsed+step;
            foreach(var unit in Units){
                if(MoonEnemy(unit)){
                    if(!MoonGuards.TryGetValue(unit.id,out var guard)){CreateMoonGuard(unit);guard=MoonGuards[unit.id];}
                    if(Elapsed-guard.hitAt>=6){
                        float elapsed=Mathf.Max(0,Elapsed-Mathf.Max(guard.regenAt,guard.hitAt+6));
                        guard.shield=Mathf.Min(EluneShieldLimit(unit),guard.shield+EluneShieldLimit(unit)*elapsed/8);
                        guard.regenAt=Elapsed;
                    }
                }else if(MoonPlayer(unit)&&InMoonBand(unit.position)){
                    if(!moonRootReady.TryGetValue(unit.id,out float next)||Elapsed>=next){
                        moonRootReady[unit.id]=Elapsed+9;
                        ApplyEffectData(unit,new JObject{["id"]=EluneRoot,["name"]="Корни лунной полосы",["kind"]="debuff",
                            ["duration"]=1.35f,["hero_duration"]=.65f,["root"]=true,["physical_control"]=true,
                            ["targets"]="air,ground,enemies"},1);
                    }
                }
            }
        }
        if(Elapsed>=moonNextSweep){
            moonNextSweep=Elapsed+3;
            var alive=new HashSet<int>(Units.Where(u=>u.hp>0).Select(u=>u.id));
            foreach(int id in MoonGuards.Keys.Where(id=>!alive.Contains(id)).ToArray())MoonGuards.Remove(id);
            foreach(int id in moonRootReady.Keys.Where(id=>!alive.Contains(id)).ToArray())moonRootReady.Remove(id);
        }
        if(EluneShattered&&Elapsed>=moonNextStorm){
            var targets=Units.Where(MoonPlayer).OrderBy(u=>u.id).ToArray();
            moonNextStorm=Elapsed+(targets.Length==0?.5f:ExpertTrial?9:12);
            if(targets.Length>0){
                int count=ExpertTrial?3:2;
                var chosen=new List<Vector2>(count);
                int start=(int)(Elapsed/12)%targets.Length;
                for(int offset=0;offset<targets.Length&&chosen.Count<count;offset++){
                    var target=targets[(start+offset)%targets.Length];
                    // Once marked, the area stays fixed. An advancing army is led at its current pace.
                    var travel=(target.position-target.previous)*(MoonFallWarning/Mathf.Max(.01f,dt));
                    var point=target.position+Vector2.ClampMagnitude(travel,MoveSpeed(target)*MoonFallWarning);
                    if(chosen.Any(p=>(p-point).sqrMagnitude<MoonFallRadius*MoonFallRadius))continue;
                    chosen.Add(point);
                    QueueMoonFall(point,"Звездопад");
                }
            }
        }
        for(int i=moonFalls.Count-1;i>=0;i--){
            var fall=moonFalls[i];
            if(Elapsed<fall.at)continue;
            moonFalls.RemoveAt(i);
            foreach(var unit in RadiusUnits035(fall.point,MoonFallRadius).ToArray())
                if(MoonPlayer(unit)&&(unit.position-fall.point).sqrMagnitude<=MoonFallRadius*MoonFallRadius)
                    DamageUnit(unit,(ExpertTrial?130:90)*BossScale,1,"magic",true);
            PulseAt(fall.point,MoonFallRadius,new Color(.73f,.71f,1),"",1.15f,MoonFallImpactFx);
        }
    }
    readonly List<(Vector2 point,float at)> moonFalls=new List<(Vector2,float)>();

    void QueueMoonFall(Vector2 point,string label){
        const float maxX=6144f/30,maxY=2048f/30;
        point=new Vector2(Mathf.Clamp(point.x,-maxX,maxX),Mathf.Clamp(point.y,-maxY,maxY));
        PulseAt(point,MoonFallRadius,new Color(.68f,.61f,1),label,MoonFallWarning,MoonFallWarningFx);
        moonFalls.Add((point,Elapsed+MoonFallWarning));
    }
    float MoonBandHaste(Unit unit)=>MoonEnemy(unit)&&InMoonBand(unit.position)?.20f:0;
}
}
