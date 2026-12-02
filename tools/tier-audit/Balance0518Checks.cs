using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    internal void CheckDigestion0518(Action<bool,string> check){
        var source=Spawn(0,Kind(NerubDevourBuilding),Vector2.zero);
        var target=Spawn(1,Kind("h000"),Vector2.right*2);float health=target.hp;
        TryNerubDevour(source,target);
        check(target.nerubSwallowed,"Devour hides a qualifying normal ground enemy");
        Elapsed=9.999f;ResolveNerubDevours();
        check(target.nerubSwallowed&&target.hp==health,"Victim remains alive until the full ten-second digestion ends");
        Elapsed=10;ResolveNerubDevours();
        check(!target.nerubSwallowed&&target.hp==0,"Victim dies exactly at ten seconds");
        var second=Spawn(1,Kind("h000"),Vector2.right);
        TryNerubDevour(source,second);
        check(!second.nerubSwallowed,"Digestion does not shorten the separate 24-second cooldown");
        Elapsed=24;TryNerubDevour(source,second);
        check(second.nerubSwallowed,"Next swallow is available after its cooldown");
        Elapsed=33.9f;source.hp=0;ResolveNerubDevours();
        check(!second.nerubSwallowed&&second.hp==second.maxHp,"Carrier death during digestion releases the victim alive");
        check(F(Abilities[NerubDevour],"duration")==10&&((string)Abilities[NerubDevour]["description"]).Contains("10 с"),"Ability duration and description agree with the actual timer");
    }
    Hut TestStructure0518(string raw,Vector2 point){
        var h=new Hut{id=nextId++,team=0,kind=Kind(raw),paid=true,hp=1000,maxHp=1000,mana=100,position=point};Huts.Add(h);return h;
    }
    internal void CheckHand0518(Action<bool,string> check){
        var marshal=Spawn(0,Kind("bH02"),Vector2.zero);var line=Lines[marshal.kind];
        check(line.hp==1450&&line.damage==130&&line.armor==11&&line.cost==385&&Mathf.Approximately(line.interval,47.5f),"Marshal has a 650-gold chain with a 47.5-second production interval");
        check(marshal.abilities.Contains("BH01")&&marshal.abilities.Contains("BHBz")&&marshal.spellResist>.69f,"Marshal keeps veteran block, Berserk and the classic legendary 70-percent magic resistance");
        float hp=marshal.hp;DamageUnit(marshal,100,1,"magic",true);
        check(Mathf.Abs(hp-marshal.hp-30)<.01f,"Classic legendary resistance reduces real magical damage to 30 percent");
        var targets=Enumerable.Range(0,5).Select(i=>Spawn(1,Kind("h000"),new Vector2(2,i*.2f))).ToArray();
        foreach(var u in targets)u.hp=u.maxHp=10000;
        BlackHandHit(marshal,targets[0]);
        check(targets.Count(u=>u.hp<10000)==4&&marshal.spellTimers["BH02"]==7,"Shield strike damages four forward targets and starts its seven-second cooldown");
        check(Lines[Kind("bH08")].hp==950&&Lines[Kind("bH08")].damage==95&&Mathf.Approximately(Lines[Kind("bH08")].interval,37.5f),"Regular executioner is separated from the legendary stat tier, with a 450-gold chain");
        check(new[]{"bH09","bH10"}.All(raw=>Lines[Kind(raw)].weapons.All(w=>w.range==20)),"Both casters can attack at 600 range instead of walking into melee");
        var palace=TestStructure0518("bH17",new Vector2(-140,30));
        var victims=Enumerable.Range(0,9).Select(i=>Spawn(1,Kind("h000"),new Vector2(70,i*.2f))).ToArray();
        foreach(var u in victims)u.hp=u.maxHp=10000;
        var immune=Spawn(1,Kind("h000"),new Vector2(70,0));immune.spellResist=1;immune.hp=immune.maxHp=10000;
        BlackHandBuilding(palace);
        check(victims.Count(u=>u.hp<10000)==8&&victims.Count(u=>u.effects.Any(e=>e.id=="BHJu"&&e.left==8))==8,"Judgment reaches a distant group, damages eight targets and applies eight-second wounds");
        check(immune.hp==10000&&immune.effects.All(e=>e.id!="BHJu"),"Judgment respects magic immunity for both damage and healing reduction");
        check(palace.spellTimers["BH17"]==24&&Lines[palace.kind].cost==600&&Lines[palace.kind].woodCost==1200,"Legendary palace uses its revised cooldown and classic-tier price");
        var wounded=victims.First(u=>u.hp<10000);float before=wounded.hp;Heal(wounded,100);
        check(Mathf.Abs(wounded.hp-before-50)<.01f,"Judgment wounds really halve healing");
        var hospital=TestStructure0518("bH16",new Vector2(-140,-30));
        var ally=Spawn(0,Kind("bH00"),new Vector2(80,0));ally.hp=100;
        BlackHandBuilding(hospital);
        check(ally.hp==175&&hospital.spellTimers["BH16"]==5&&Lines[hospital.kind].cost==275&&Lines[hospital.kind].woodCost==450,"Hospital heals a damaged ally on the far side of the map");
        var knell=TestStructure0518("bH15",new Vector2(-140,-20));
        ally.combatTarget=victims[0].id;ally.position=new Vector2(69,0);
        int count=Units.Count;BlackHandBuilding(knell);
        var reserve=Units.Skip(count).ToArray();
        check(reserve.Length==3&&reserve.All(u=>u.team==0&&u.noCorpse&&u.noBounty&&(u.position-ally.position).sqrMagnitude<30),"Black Knell deploys three temporary soldiers beside the distant allied frontline");
        check(new[]{"BH15","BH16","BH17"}.All(id=>((string)Abilities[id]["description"]).IndexOf("по всей карте",StringComparison.OrdinalIgnoreCase)>=0),"Black Hand special-building tooltips describe their actual map-wide reach");
    }
    internal void CheckCentaurReach0518(Action<bool,string> check){
        var wagon=TestStructure0518("c009",new Vector2(-140,30));
        var rider=Spawn(0,Kind("c001"),new Vector2(50,5));rider.hp-=40;
        float health=rider.hp;
        var sand=TestStructure0518("c00B",new Vector2(-140,-30));
        Spawn(1,Kind("h000"),new Vector2(60,0));
        TickCentaur(.25f);
        check(rider.hp>health&&rider.effects.Any(e=>e.id==CentaurReserve),"Distant centaur receives both wagon healing and a reserve charge");
        check(CentaurSands.Any(s=>s.point.x>40)&&sand.mana==55,"Quicksand selects a visible enemy beyond the old 900 cast radius");
        check(new[]{"CT06","CT15"}.All(id=>(bool?)Abilities[id]["global"]==true&&((string)Abilities[id]["description"]).IndexOf("по всей карте",StringComparison.OrdinalIgnoreCase)>=0),"Centaur tooltips distinguish map-wide targeting from the local sand field");
    }
    internal void CheckPandaReach0518(Action<bool,string> check){
        var gong=TestStructure0518("pG01",new Vector2(-140,30));
        var monk=Spawn(0,Kind("pB01"),new Vector2(65,0));
        monk.pandaDebts.Add(new PandaDebt{amount=100,team=1,left=10});
        bool cast=CastPanda(0,gong.position,Abilities["APGo"],building:gong);
        check(cast&&Mathf.Abs(PandaStagger(monk)-25)<.01f,"Gong clears 75 delayed damage from a distant pandaren");
        check(((string)Abilities["APGo"]["description"]).Contains("по всей карте"),"Gong no longer claims a local 900 radius");
    }
    internal JArray ExportBalance0518()=>new JArray(Lines.Select(l=>new JObject{
        ["building"]=l.building,["unit"]=l.unit,["name"]=l.unitName,["gold"]=l.cost,["wood"]=l.woodCost,
        ["slots"]=l.slots,["category"]=l.category,["seconds"]=l.interval,["hp"]=l.hp,["armor"]=l.armor,
        ["armorType"]=l.armorType,["weapons"]=new JArray(l.weapons.Select(w=>new JObject{["damage"]=w.damage,["cooldown"]=w.cooldown,["range"]=w.range*30,["attack"]=w.attack,["ground"]=w.ground,["air"]=w.air})),
        ["abilities"]=new JArray(Strings(l.stats["abilities"]).Concat(l.abilities).Distinct().Select(id=>new JObject{["id"]=id,["description"]=(string)Abilities[id]?["description"]}))
    }));
}
public sealed partial class PcGame {
    IEnumerator ExerciseBalance0518(){
        string folder=BattleLab.Arg("--pc-results"),source=BattleLab.Arg("--pc-catalog-root");Directory.CreateDirectory(folder);
        JObject Read(string file)=>JObject.Parse(File.ReadAllText(Path.Combine(source,file)));
        var human=Read("Resources/pc-human.json");var hand=BlackHand.Catalog(human.ToString());
        var nerub=Read("Nerubian032/pc-nerubian.json");var panda=Read("Structure031/pc-pandaren.json");var centaur=Read("Resources/pc-centaur.json");
        new HumanMatch(nerub,botCatalog:human).CheckDigestion0518(Check);
        var preExpanded=HumanMatch.ApplyNerubRemake(nerub);
        preExpanded["abilities"][HumanMatch.NerubDevour]["duration"]=5;
        preExpanded["abilities"][HumanMatch.NerubDevour]["description"]="Old five second digestion";
        var updatedNerub=new HumanMatch(preExpanded,botCatalog:human);
        Check(HumanMatch.F(updatedNerub.Abilities[HumanMatch.NerubDevour],"duration")==10&&
            ((string)updatedNerub.Abilities[HumanMatch.NerubDevour]["description"]).Contains("10 с")&&
            updatedNerub.Lines.Count(l=>l.building==HumanMatch.NerubDevourBuilding)==1,
            "An already-expanded older server catalog receives ten-second digestion and updated copy without duplicate rows");
        new HumanMatch(hand,botCatalog:human).CheckHand0518(Check);
        new HumanMatch(centaur,botCatalog:human).CheckCentaurReach0518(Check);
        new HumanMatch(panda,botCatalog:human).CheckPandaReach0518(Check);
        match=new HumanMatch(hand);testHoldAuthority=true;
        Check(BuildingSummary("bH17").Contains("180")&&BuildingSummary("bH17").Contains("по всей карте"),"Building summary uses actual Judgment power and global reach");
        match=new HumanMatch(panda);
        Check(BuildingSummary("pG01").Contains("очищение")&&!BuildingSummary("pG01").Contains("ускорение"),"Construction summary shows Gong purification instead of its obsolete attack-speed ability");
        match=new HumanMatch(centaur);
        Check(BuildingSummary("c009").Contains("по всей карте")&&!BuildingSummary("c009").Contains("своей базе"),"Wagon construction and card summary no longer claim base-only healing");
        var races=new JArray();
        foreach(string race in new[]{"human","orcs","naga","nature","chaos","northern","mech","undead","corrupted","elemental","night","elven"})
            races.Add(new JObject{["race"]=race,["lines"]=new HumanMatch(Read("Resources/pc-"+race+".json")).ExportBalance0518()});
        races.Add(new JObject{["race"]="blackhand",["lines"]=new HumanMatch(hand).ExportBalance0518()});
        File.WriteAllText(Path.Combine(folder,"checks.json"),new JObject{["checks"]=testChecks,["failures"]=testFailures,["races"]=races}.ToString());
        Debug.Log("CF_BALANCE0518 "+(testFailures==0?"PASS":"FAIL"));Application.Quit(testFailures==0?0:1);yield break;
    }
}
}
