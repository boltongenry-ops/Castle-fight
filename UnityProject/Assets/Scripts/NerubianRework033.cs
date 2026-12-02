using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    // Runtime-only state: no change to serialized player/prefab layouts.
    Effect nerubTickingEffect;
    sealed class NerubPlagueBudget {public int used;public float until;}
    readonly Dictionary<int,NerubPlagueBudget> nerubPlagueBudgets=new Dictionary<int,NerubPlagueBudget>();
    public const int NerubBroodLimit=20;
    internal const float NerubQueenHealth=1.5f,NerubQueenLifetime=1.25f,NerubToxinDamage=1.25f,NerubToxinRadius=200f/30;
    internal const string NerubSiegeBuilding="hNX1";
    internal const string NerubSiegeUnit="nN0E";
    internal const float NerubDigestionSeconds=10;
    internal const string NerubDevourBuilding="hNX2", NerubDevourUnit="nN0F", NerubDevour="ANDE";
    internal const string NerubLongVenom="ANVL", NerubParalysis="ANVQ", NerubSlowAttacks="ANVS", NerubCorrosion="ANVC";
    internal const string NerubAmbushArmor="NAmr";
    sealed class NerubMeal { public Unit carrier,victim;public float until; }
    readonly List<NerubMeal> nerubMeals=new List<NerubMeal>();
    internal string NerubProjectileArt(Shot shot)=>shot.line<0||shot.line>=Lines.Length?null:Lines[shot.line].unit switch{
        "nN06" when shot.chaosSpell=="nerub-paralysis"=>"nerub-bind",
        "nN07"=>"nerub-tinge",
        "nN08"=>"nerub-emerald",
        NerubSiegeUnit=>"nerub-vat",
        _=>null
    };
    internal static JObject ApplyNerubRemake(JObject original){
        string race=(string)original["race"];
        if(race!="Nerubian Swarm"&&race!="Ultimate Builder")return original;
        var catalog=(JObject)original.DeepClone();
        var lines=(JArray)catalog["lines"];
        var rows=lines.OfType<JObject>().ToDictionary(row=>(string)row["building"]);
        if(race=="Nerubian Swarm"&&catalog["aspects"] is JArray aspects){
            foreach(var aspect in aspects.OfType<JObject>()){
                switch((string)aspect["id"]){
                    case "nerub_queen":
                        aspect["style"]="Выводить больше паучков";
                        aspect["description"]="Все паучки получают +50% к здоровью и живут на 25% дольше. Камера выводка выпускает 4 паучков за раз. Общий лимит — 20.";
                        break;
                    case "nerub_toxin":
                        aspect["style"]="Передавать яд после гибели цели";
                        aspect["description"]="Замедляющие яды наносят на 25% больше периодического урона. Такой яд и Ослабляющий яд при гибели цели перескакивают на ближайшего подходящего врага в радиусе 200. До двух передач с оставшимся временем.";
                        break;
                }
            }
        }
        void Weapon(JObject row,float damage,float range,string type=null,bool? air=null){
            var stats=row["stats"];
            var weapon=stats["weapons"][0];
            stats["damage"]=weapon["damage"]=damage;
            stats["range"]=weapon["range"]=range;
            if(type!=null)stats["attack_type"]=weapon["attack_type"]=type;
            if(air.HasValue){
                stats["can_air"]=weapon["can_air"]=air.Value;
                weapon["targets"]=air.Value?"air,ground,structure,enemies":"ground,structure,enemies";
            }
        }
        if(rows.TryGetValue("hNP1",out var poison))Weapon(poison,43,450f/30,air:false);
        if(rows.TryGetValue("hNP2",out var acid))Weapon(acid,78,475f/30,air:false);
        if(rows.TryGetValue("hNS1",out var keeper))Weapon(keeper,38,450f/30);
        if(rows.TryGetValue("hNS2",out var priest)){
            priest["cost"]=priest["woodReward"]=priest["buildingStats"]["cost"]=160;
            priest["seconds"]=32;
        }
        if(rows.TryGetValue("hNO1",out var matriarch)){
            matriarch["cost"]=matriarch["buildingStats"]["cost"]=280;
            matriarch["woodCost"]=375;
            matriarch["seconds"]=46;
            Weapon(matriarch,120,300f/30,"chaos",false);
            var weapon=matriarch["stats"]["weapons"][0];
            weapon["weapon_type"]="missile";
            weapon["missile"]=@"Abilities\Weapons\CryptFiendMissile\CryptFiendMissile.mdl";
            weapon["missile_speed"]=60;
            weapon["missile_homing"]=true;
        }
        if(rows.TryGetValue("hNL1",out var tomb)){
            tomb["cost"]=tomb["buildingStats"]["cost"]=550;
            tomb["woodCost"]=1000;
        }
        if(catalog["abilities"] is JObject abilities){
            foreach(string id in new[]{"AUN4","AUN5"})if(abilities[id] is JObject ability){
                string lead=id=="AUN4"?"4 урона в секунду, −8% скорости движения":
                    "9 урона в секунду, −15% скорости движения, −3 брони";
                ability["description"]="Яд на 5 с: "+lead+". Повторное попадание обновляет срок. До двух разных источников: сильнейший наносит полный урон, второй — половину. Применяются наибольшее замедление и наибольшее снижение брони.";
            }
            foreach(string id in new[]{"ANV1","ANV2"})if(abilities[id] is JObject scatter){
                scatter["targets"]="ground,enemies";
                scatter["description"]="Каждое третье попадание отравляет ещё до "+(id=="ANV1"?"1":"2")+" ближайших наземных врагов в радиусе 150.";
            }
            if(acid!=null&&abilities["AUN5"] is JObject existingVenom){
                var venom=(JObject)existingVenom.DeepClone();
                venom["id"]=NerubLongVenom;
                venom["name"]="Долгий яд";
                venom["targets"]="ground,enemies";
                venom["dps"]=15;
                venom["duration"]=15;
                venom["description"]="15 урона в секунду на 15 с. Снижает скорость движения на 15% и броню на 3. Яд продолжает действовать после гибели стрелка.";
                abilities[NerubLongVenom]=venom;
                acid["stats"]["ability"]=NerubLongVenom;
                acid["stats"]["abilities"]=new JArray(NerubLongVenom,"ANV2");
                if(abilities["ANV2"]!=null)abilities["ANV2"]["poison"]=NerubLongVenom;
            }
            if(rows.TryGetValue("hNW2",out var weaver)){
                abilities[NerubParalysis]=new JObject{
                    ["id"]=NerubParalysis,["kind"]="marker",["name"]="Парализующий яд",
                    ["duration"]=.7f,["hero_duration"]=.35f,["card_description"]=true,
                    ["description"]="Каждый второй выстрел парализует поражённого бойца на 0,7 с (устойчивых — на 0,35 с). Одна цель может получить паралич раз в 10 с."
                };
                weaver["stats"]["abilities"]=new JArray("AUW2","AUMW","ANM2",NerubParalysis);
            }
            abilities[NerubSlowAttacks]=new JObject{
                ["id"]=NerubSlowAttacks,["kind"]="marker",["name"]="Ослабляющий яд",
                ["duration"]=4,["haste"]=-.25f,["targets"]="ground,enemies",["card_description"]=true,
                ["description"]="Успешные удары снижают скорость атаки цели на 25% на 4 с. Новое попадание обновляет срок."
            };
            foreach(var (id,ambush,net,health,armor,temporaryArmor) in new[]{
                ("hNA1","AUN6","AUW1",520,4,4),("hNA2","AUN7","AUW2",900,5,5)}){
                if(!rows.TryGetValue(id,out var hunter))continue;
                var stats=hunter["stats"];
                stats["hp"]=health;
                stats["armor"]=armor;
                stats["ability"]=ambush;
                stats["abilities"]=id=="hNA2"?new JArray(ambush,net,NerubSlowAttacks):new JArray(ambush,net);
                if(abilities[ambush] is JObject config){
                    config["name"]="Засада";
                    config["guard_armor"]=temporaryArmor;
                    config["guard_duration"]=4;
                    config["description"]="Раз в 8 с попадание по бойцу добавляет "+(int)config["power"]+
                        " физического урона и даёт +"+temporaryArmor+" брони на 4 с. Срабатывает по любому вражескому бойцу.";
                }
            }
        }
        if(race=="Nerubian Swarm"&&acid!=null&&!rows.ContainsKey(NerubSiegeBuilding)){
            var siege=(JObject)acid.DeepClone();
            siege["building"]=NerubSiegeBuilding;
            siege["unit"]=NerubSiegeUnit;
            siege["production"]=new JArray(NerubSiegeUnit);
            siege["name"]="Осадный кокон";
            siege["unitName"]="Осадный ползун";
            siege["hotkey"]="T";
            siege["base"]=true;
            siege["cost"]=siege["woodReward"]=siege["buildingStats"]["cost"]=260;
            siege["seconds"]=28;
            siege["upgrades"]=new JArray();
            siege["buildingStats"]["hp"]=1200;
            var stats=siege["stats"];
            stats["hp"]=425;
            stats["armor_type"]="medium";
            stats["armor"]=3;
            stats["cost"]=260;
            stats["acquisition_range"]=800f/30;
            stats["ability"]=NerubCorrosion;
            stats["abilities"]=new JArray(NerubCorrosion);
            ((JObject)catalog["abilities"])[NerubCorrosion]=new JObject{
                ["id"]=NerubCorrosion,["kind"]="marker",["name"]="Коррозия",["duration"]=6,
                ["description"]="Прямой выстрел отравляет башню или обычную постройку на 6 с: 8 урона в секунду, регенерация и ремонт снижены на 50%. Попадания обновляют время."
            };
            Weapon(siege,80,650f/30,"siege",false);
            var weapon=stats["weapons"][0];
            stats["cooldown"]=weapon["cooldown"]=2.8f;
            weapon["missile_homing"]=true;
            weapon["missile_arc"]=.22f;
            // Append to preserve the original indices shared with existing race assets.
            lines.Add(siege);
        }
        if(race=="Nerubian Swarm"&&rows.TryGetValue("hNV2",out var guard)&&rows.TryGetValue("hNV3",out var colossus)
            &&!rows.ContainsKey(NerubDevourBuilding)){
            var devour=(JObject)colossus.DeepClone();
            devour["building"]=NerubDevourBuilding;
            devour["unit"]=NerubDevourUnit;
            devour["production"]=new JArray(NerubDevourUnit);
            devour["name"]="Гнездо пожирателя";
            devour["unitName"]="Пожиратель";
            devour["cost"]=devour["woodReward"]=devour["buildingStats"]["cost"]=180;
            devour["seconds"]=34;
            var stats=devour["stats"];
            stats["hp"]=1050;
            stats["armor"]=6;
            stats["ability"]=NerubDevour;
            stats["abilities"]=new JArray("AUN2",NerubDevour);
            Weapon(devour,84,100f/30);
            guard["upgrades"]=new JArray("hNV3",NerubDevourBuilding);
            ((JObject)catalog["abilities"])[NerubDevour]=new JObject{
                ["id"]=NerubDevour,["kind"]="marker",["name"]="Поглощение",["duration"]=NerubDigestionSeconds,["card_description"]=true,
                ["description"]="Раз в 24 с заглатывает одного обычного наземного бойца с меньшим базовым максимальным здоровьем. Переваривание длится 10 с; затем цель погибает. Если жук убит, пленник выходит с прежним здоровьем."
            };
            lines.Add(devour);
        }
        if(catalog["abilities"]?[NerubDevour] is JObject swallow){
            swallow["card_description"]=true;
            swallow["duration"]=NerubDigestionSeconds;
            swallow["description"]=$"Раз в 24 с заглатывает одного обычного наземного бойца с меньшим базовым максимальным здоровьем. Переваривание длится {NerubDigestionSeconds} с; затем цель погибает. Если жук убит, пленник выходит с прежним здоровьем.";
        }
        if(catalog["abilities"]?[NerubCorrosion] is JObject corrosion)corrosion["card_description"]=true;
        return catalog;
    }
    void NerubParalyze(Unit target,int owner){
        if(target.hp<=0||Elapsed<target.nerubParalysisUntil||!Valid(target,owner,Abilities[NerubParalysis],false))return;
        var effect=(JObject)Abilities[NerubParalysis].DeepClone();
        effect["kind"]="debuff";
        effect["disable"]=true;
        ApplyEffectData(target,effect,owner);
        target.nerubParalysisUntil=Elapsed+10;
        PulseAt(target.position,1,new Color(.65f,.45f,1),"Паралич",.6f,"nerub-strike",target.id);
    }
    void TryNerubDevour(Unit source,Unit target){
        if(target.hp<=0||Elapsed<source.nerubDevourAfter||!Organic(target)||target.summoned||Flying(target)
            ||Ethereal(target)||target==expertFinalBoss||Lines[target.kind].slots>0
            ||Lines[target.kind].armorType is "hero" or "divine"||Lines[target.kind].hp>=Lines[source.kind].hp)return;
        source.nerubDevourAfter=Elapsed+24;
        target.nerubSwallowed=true;
        target.strikeLeft=target.castLeft=-1;
        target.pendingSpell=null;
        target.combatTarget=-1;
        nerubMeals.Add(new NerubMeal{carrier=source,victim=target,until=Elapsed+NerubDigestionSeconds});
        PulseAt(source.position,1.3f,new Color(.78f,.58f,.34f),"Поглощение",.8f,"nerub-devour",source.id);
    }
    void ResolveNerubDevours(){
        for(int i=nerubMeals.Count-1;i>=0;i--){
            var meal=nerubMeals[i];
            bool released=meal.carrier.hp<=0||SameSide(meal.carrier.team,meal.victim.team);
            if(!released&&Elapsed<meal.until)continue;
            nerubMeals.RemoveAt(i);
            var victim=meal.victim;
            victim.nerubSwallowed=false;
            victim.position=victim.previous=meal.carrier.position+victim.direction*.7f;
            victim.pose="Stand";
            UnitMoved033(victim);
            if(released)PulseAt(victim.position,1.3f,Color.yellow,"Освобождён",.7f,"nerub-strike",victim.id);
            else DamageUnit(victim,victim.hp,meal.carrier.team,"chaos",false,true,meal.carrier);
        }
    }
    void StartNerubCorrosion(Hut hut,int team,int source){
        if(hut.nerubCorrosionUntil<=Elapsed)hut.nerubNextCorrosion=Elapsed+1;
        hut.nerubCorrosionUntil=Elapsed+6;
        hut.nerubCorrosionOwner=team;
        hut.nerubCorrosionSource=source;
        PulseAt(hut.position,2.5f,new Color(.83f,1,.22f),"Коррозия",.8f,"nerub-corrosion");
    }
    void TickNerubCorrosion(Hut hut){
        if(hut.nerubCorrosionUntil<=0)return;
        while(hut.hp>0&&hut.nerubNextCorrosion<=Mathf.Min(hut.nerubCorrosionUntil,Elapsed)+.0001f){
            hut.nerubNextCorrosion+=1;
            DamageHut(hut,8,"magic",hut.nerubCorrosionOwner,spell:true,sourceId:hut.nerubCorrosionSource);
        }
        if(hut.nerubCorrosionUntil<=Elapsed)hut.nerubCorrosionUntil=0;
    }
    internal float RestoreHutHealth(Hut hut,float amount){
        if(hut.hp<=0||amount<=0)return 0;
        float healed=Mathf.Clamp(hut.maxHp-hut.hp,0,amount*(hut.nerubCorrosionUntil>Elapsed?.5f:1));
        hut.hp+=healed;
        return healed;
    }
    bool NerubVenom(JToken c)=>(string)c?["stack_group"]=="nerub_venom"&&(string)c?["kind"]=="poison";
    int NerubVenomSource(Effect e)=>(int?)e.config?["nerub_source"]??0;
    Effect[] NerubVenoms(Unit u)=>u.effects.Where(e=>e.left>0&&NerubVenom(e.config)).OrderByDescending(e=>F(e.config,"dps")).ThenBy(e=>e.sourceTeam).ThenBy(NerubVenomSource).ToArray();
    bool ApplyNerubVenom(Unit u,JObject config,int side){
        if(!NerubVenom(config))return false;
        if(!Valid(u,side,config,false))return true;
        int source=(int?)config["nerub_source"]??0;
        var live=NerubVenoms(u);var previous=live.FirstOrDefault(e=>e.sourceTeam==side&&NerubVenomSource(e)==source);
        if(previous!=null&&F(previous.config,"dps")>F(config,"dps"))return true;
        if(previous==null&&live.Length>=2){var weakest=live.Last();if(F(weakest.config,"dps")>=F(config,"dps"))return true;u.effects.Remove(weakest);}
        float duration=NorthernStatusDuration(u,config,side,F(config,"duration"));
        bool shortControl=Lines[u.kind].armorType=="hero"||u.abilities.Any(a=>(string)Abilities[a]?["kind"]=="resistant_skin");
        if(shortControl)duration=NorthernStatusDuration(u,config,side,F(config,"hero_duration",F(config,"duration")));
        u.effects.RemoveAll(e=>NerubVenom(e.config)&&(e.left<=0||e.sourceTeam==side&&NerubVenomSource(e)==source));
        u.effects.Add(new Effect{id=(string)config["id"],group="nerub_venom",left=duration,lifetime=duration,dotTick=previous?.dotTick??0,sourceTeam=side,config=(JObject)config.DeepClone(),strength=F(config,"dps")});
        RefreshNerubVenomFields(u);return true;
    }
    static int CompareVenom035(Effect a,Effect b){int c=F(b.config,"dps").CompareTo(F(a.config,"dps"));if(c!=0)return c;c=a.sourceTeam.CompareTo(b.sourceTeam);return c!=0?c:((int?)a.config?["nerub_source"]??0).CompareTo((int?)b.config?["nerub_source"]??0);}
    void RefreshNerubVenomFields(Unit u){
        Effect first=null;float armor=0,slow=0;
        foreach(var e in u.effects)if(e.left>0&&NerubVenom(e.config)){
            e.armor=0;e.speed=0;float a=F(e.config,"armor"),s=F(e.config,"slow");
            if(first==null){first=e;armor=a;slow=s;}else{if(a<armor||float.IsNaN(a))armor=a;if(s>slow||float.IsNaN(slow))slow=s;if(CompareVenom035(e,first)<0)first=e;}
        }
        if(first!=null){first.armor=armor;first.speed=-slow;}
    }
    float NerubArmorOverlap(Unit u){
        int count=0;float lowest=0;double sum=0;foreach(var e in u.effects)if(e.left>0&&(NerubVenom(e.config)||e.id=="AUAc")&&e.armor<0){if(count++==0||e.armor<lowest)lowest=e.armor;sum+=e.armor;}return count<2?0:lowest-(float)sum;
    }
    float NerubPeriodicDamage(Unit u,Effect e){
        if(!NerubVenom(e.config))return F(e.config,"dps");
        int index=u.effects.IndexOf(e);if(index<0)return 0;int rank=0;
        // Include the current final tick and retain stable original-list ties.
        for(int i=0;i<u.effects.Count;i++){var other=u.effects[i];if(other==e||!NerubVenom(other.config))continue;int compare=CompareVenom035(other,e);if(compare<0||compare==0&&i<index)rank++;}
        return F(e.config,"dps")*(rank==0?1:rank==1?.5f:0);
    }
    void NerubPeriodicHit(Unit u,Effect e,float seconds){
        var previous=nerubTickingEffect;nerubTickingEffect=e;
        try{
            var c=e.config;
            float scale=e.sourceTeam==1&&(e.id is YurneroBleed or HydraVenom)?BossScale:1;
            DamageUnit(u,NerubPeriodicDamage(u,e)*seconds*scale,e.sourceTeam,(string)c["damage_type"]??"magic",true,false,null,false,(bool?)c["ignore_armor"]==true,F(c,"minimum_hp"));
        }
        finally{nerubTickingEffect=previous;}
    }
    float NerubHuntMultiplier(Unit source,Unit target){
        if(source==null||!Nerub(source)||!FinalFighter(target)||source.team==target.team)return 1;
        Effect mark=null;float strongest=0;foreach(var e in target.effects)if(e.id=="ANMK"&&e.sourceTeam==source.team&&e.left>0){float power=F(e.config,"hunt_bonus");if(mark==null||power.CompareTo(strongest)>0){mark=e;strongest=power;}}
        if(mark==null)return 1;float value=F(mark.config,"hunt_bonus")/100f;
        if(Lines[source.kind].unit=="nN04")value*=.25f;
        NerubHunts++;return 1+value;
    }
    void NerubTowerBarrage(Hut tower,Weapon weapon,int primary){
        if(Finished||NetworkReplica||tower.hp<=0||!tower.paid||tower.paused||BuildingDisabled(tower)>0||!new[]{"hNT1","hNT2"}.Contains(Lines[tower.kind].building))return;
        Unit target=null;bool barrageIndexed=false;
        if(UnitIndexReady033()) {
            float wrSqr=weapon.range*weapon.range;
            if(TryFindBestAny033(tower.position,wrSqr,tower.team,false,v=>v.id!=primary&&Lines[v.kind].unit!="YTct"&&!Hidden(v)&&!Invulnerable(v)&&!CorruptedAirborne(v)&&NightCanDetect(tower.team,v)&&(Flying(v)?weapon.air:weapon.ground)&&(!Ethereal(v)||weapon.attack=="magic"||weapon.attack=="spells"),out target))barrageIndexed=true;
        }
        if(!barrageIndexed)target=Units.Where(u=>u.id!=primary&&u.team!=tower.team&&u.hp>0&&Lines[u.kind].unit!="YTct"&&!Hidden(u)&&!Invulnerable(u)&&!CorruptedAirborne(u)&&NightCanDetect(tower.team,u)&&(Flying(u)?weapon.air:weapon.ground)&&(!Ethereal(u)||weapon.attack=="magic"||weapon.attack=="spells")&&Vector2.Distance(u.position,tower.position)<=weapon.range).OrderBy(u=>(u.position-tower.position).sqrMagnitude).FirstOrDefault();
        if(target!=null)AddShot(tower.team,tower.kind,tower.id,target.id,tower.position,target.position,weapon.damage*.6f*MechBuildingDamage(tower)*ElvenWeaponFactor(tower.team,false),weapon,0,3);
    }
    void NerubPlagueDeath(Unit dead,Effect effect){
        if(ElementalIllusion(dead)||dead.summoned||effect.sourceTeam==dead.team||effect.left<=0&&effect!=nerubTickingEffect)return;
        int cast=(int?)effect.config["nerub_plague_cast"]??0;NerubPlagueBudget budget;
        if(cast!=0&&nerubPlagueBudgets.TryGetValue(cast,out budget)){if(budget.used>=3)return;budget.used++;}
        foreach(var ally in Units.Where(u=>Nerub(u)&&u.team==effect.sourceTeam&&u.hp<u.maxHp&&Vector2.Distance(u.position,dead.position)<=350f/30).OrderBy(u=>Lines[u.kind].unit=="nN04"?1:0).ThenBy(u=>u.hp/u.maxHp).Take(2))Heal(ally,F(effect.config,"death_heal",60));
        if(Organic(dead))QueueNerub(effect.sourceTeam,dead.position,F(effect.config,"death_spawn_life",12));
    }
    void PruneNerubPlague(){foreach(var id in nerubPlagueBudgets.Where(p=>p.Value.until<Elapsed).Select(p=>p.Key).ToArray())nerubPlagueBudgets.Remove(id);}
}
}
