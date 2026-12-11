#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    public static void RunRallyChecks(){
        int checks=0,errors=0;
        void Verify(bool ok,string name){
            checks++;
            if(!ok)errors++;
            Debug.Log("CF_RALLY "+(ok?"OK ":"FAIL ")+name);
        }
        JObject Read(string file)=>JObject.Parse(File.ReadAllText("Assets/"+file));
        var human=Read("Resources/pc-human.json");
        var chaos=Read("Nerubian033/pc-chaos.json");
        var panda=Read("Structure031/pc-pandaren.json");
        var centaur=Read("Resources/pc-centaur.json");
        int serial=15000;
        HumanMatch.Hut Hut(HumanMatch m,int team,int x,int y,string raw="h000"){
            var h=new HumanMatch.Hut{id=serial++,team=team,x=x,y=y,kind=m.Kind(raw),started=true,paid=true,
                hp=1000,maxHp=1000,position=HumanMatch.Plot(team,x,y),spawnLeft=500,spent=120};
            m.Huts.Add(h);
            return h;
        }
        for(int side=0;side<2;side++){
            var battle=new DedicatedBattle(human,human,5000,false,false);
            var m=battle.TestMatch;
            int x=side==0?14:17,sign=side==0?1:-1,y=16;
            var center=HumanMatch.Plot(side,x,y);
            var producer=Hut(m,side,x-sign,y);
            var door=Hut(m,side,x+sign,y);
            Hut(m,side,x,y+1);Hut(m,side,x,y-1);
            var local=new Vector2(center.x*sign,center.y);
            var cmd=(JObject)PcServerReplica.Rally(producer.id,local)["command"];
            Verify(!(bool)battle.Command(1-side,cmd)["ok"],"reject rival "+side);
            Verify((bool)battle.Command(side,cmd)["ok"],"rally order "+side);
            var mirror=new HumanMatch(human);
            var replica=new PcServerReplica(mirror,side,(_,raw)=>Array.FindIndex(mirror.Lines,l=>l.unit==raw));
            replica.Apply(battle.Snapshot(side));
            Verify(replica.SupportsRally&&mirror.Huts.First(h=>h.id==producer.id).rally?.x<0,"replica flag "+side);
            Verify(!((JArray)battle.Snapshot(1-side)["huts"]).Any(h=>h["rally"] is JArray),"private order "+side);
            for(int i=0;i<3;i++){producer.spawnLeft=0;battle.Step(.05f);}
            Verify(m.Units.Count==3&&m.Units.All(u=>(u.position-center).magnitude<2),"spawn in pen "+side);
            for(int i=0;i<120;i++)battle.Step(.05f);
            Verify(m.Units.All(u=>(u.position-center).magnitude<2),"closed pen "+side);
            Verify(m.Units.Select(u=>u.position).Distinct().Count()==3,"separate launch positions "+side);
            m.Sell(side,door.id);
            for(int i=0;i<150;i++)battle.Step(.05f);
            Verify(m.Units.All(u=>(u.position.x-center.x)*sign>10),"release after sale "+side);
            Verify(m.SetRally(side,producer.id,producer.position)&&!producer.rally.HasValue,"reset "+side);
            var path=new HumanMatch(human);
            for(int i=0;i<5;i++)Hut(path,side,x,y+i-2);
            var walker=path.Spawn(side,path.Kind("h000"),center-Vector2.right*sign*8);
            bool collision=false;
            for(int i=0;i<200;i++){
                path.TickUnit(walker,.05f);
                collision|=path.Huts.Any(h=>Mathf.Abs(walker.position.x-h.position.x)<2.13f&&Mathf.Abs(walker.position.y-h.position.y)<2.13f);
            }
            Verify(!collision&&(walker.position.x-center.x)*sign>10,"detour around wall "+side);
        }
        var blocked=new HumanMatch(human){PlayerVersusPlayer=true};
        var factory=Hut(blocked,0,14,16);
        Hut(blocked,0,13,16);Hut(blocked,0,14,15);Hut(blocked,0,14,17);var wall=Hut(blocked,0,15,16);
        factory.spawnLeft=0;blocked.Step(.05f);
        Verify(blocked.Spawned==0&&factory.spawnLeft==0,"surrounded producer waits");
        blocked.Sell(0,wall.id);blocked.Step(.05f);
        Verify(blocked.Spawned==1,"ready release");
        var sync=new HumanMatch(human){PlayerVersusPlayer=true};
        var ready=Hut(sync,0,14,16);var other=Hut(sync,0,16,16);
        ready.spawnLeft=other.spawnLeft=0;
        Verify(sync.SetRally(0,ready.id,ready.position+Vector2.down*4),"choose exit before obstruction");
        var obstruction=Hut(sync,0,14,15);obstruction.paused=true;
        Verify(sync.SynchronizeProduction(0)==2,"synchronise producers");
        sync.Step(.05f);
        Verify(sync.Spawned==0&&ready.spawnLeft==0&&other.spawnLeft==0,"wave waits together");
        sync.Sell(0,obstruction.id);sync.Step(.05f);
        Verify(sync.Spawned==2,"wave released together");
        var catalogs=new Dictionary<string,JObject>{{"Human Alliance",human},{"Black Hand",BlackHand.Catalog(human.ToString())}};
        DedicatedHost.InstallLegion(catalogs);
        var legion=catalogs["Black Hand"];
        var net=new DedicatedBattle(legion,human,500,false,false).TestMatch;
        Verify(net.Lines[net.Kind("bH07")].unitName.Contains("гидра")&&net.Lines[net.Kind("bH11")].weapon=="normal"&&
            (string)net.Abilities["BH09"]["kind"]=="heal","server Legion roster");
        var party=new HumanMatch(human,botCatalog:chaos,alliedCatalogs:new[]{legion});
        var ally=Hut(party,2,14,16,"bH03");
        Verify(!party.SetRally(0,ally.id,ally.position)&&party.SetRally(2,ally.id,ally.position+Vector2.right*4),"Party owner");
        Infernal033Scenarios.Run(chaos,human,Verify);
        var curses=new HumanMatch(chaos,botCatalog:human);
        var first=curses.Spawn(0,curses.Kind("h01C"),Vector2.zero);
        var second=curses.Spawn(0,curses.Kind("h01C"),Vector2.up);
        var close=curses.Spawn(1,curses.Kind("h000"),Vector2.right*4);
        var far=curses.Spawn(1,curses.Kind("h000"),Vector2.right*7);
        first.mana=second.mana=100;
        curses.TickUnit(first,.05f);curses.TickUnit(second,.05f);
        Verify(first.spellTarget==close.id&&second.spellTarget==far.id,"separate curse targets during windup");
        curses.TickUnit(first,1);curses.TickUnit(second,1);
        first.spellTimers["A01G"]=0;first.mana=100;
        Verify(close.effects.Any(e=>e.id=="A01G")&&!curses.Cast(first,"A01G",close.id)&&first.mana==100,"no repeat curse");
        close.effects.Clear();
        Verify(curses.Cast(first,"A01G",close.id),"curse after dispel");
        var astral=new HumanMatch(chaos,botCatalog:human);
        var runner=astral.Spawn(0,astral.Kind("h007"),Vector2.zero);
        var ghost=astral.Spawn(1,astral.Kind("h000"),Vector2.right);
        var speed=astral.MoveSpeed(runner);var old=astral.MoveSpeed(ghost);
        runner.combatTarget=ghost.id;
        astral.TickUnit(runner,.05f);
        Verify(runner.strikeLeft>=0,"physical windup before astral");
        astral.ChaosGiftOutcome(ghost,0,5);
        astral.TickUnit(runner,.05f);
        Verify(astral.Ethereal(ghost)&&Mathf.Abs(astral.MoveSpeed(ghost)-old*.2f)<.01f&&
            runner.combatTarget!=ghost.id&&runner.position.x>speed*.049f,"astral does not impede physical pursuer");
        var ui=new GameObject("Guide QA");ui.SetActive(false);
        var game=ui.AddComponent<PcGame>();
        foreach(bool legacy in new[]{true,false}){
            var m=new HumanMatch(panda,botCatalog:centaur,legacyEpochal:legacy,alliedCatalogs:new[]{legion});
            var fighter=m.Spawn(0,m.Kind("pB01"),Vector2.zero);
            foreach(string raw in new[]{"pW01","pW02","c003","c013","bH07","bH08"}){
                int kind=m.Kind(raw);
                var flyer=m.Spawn(1,kind,Vector2.right);
                Verify(m.Flying(flyer)&&m.WeaponFor(fighter,flyer)==null,raw+" air immunity to brawler, legacy="+legacy);
                game.guideAuthority=m;game.guideActors.Clear();game.guideEntry=kind;game.guideUnit=true;
                var text=game.GuideEntryText();
                Verify(text.Contains("Летающий боец")&&text.Contains("Цели:")&&text.Contains((string)m.Abilities[HumanMatch.Strings(m.Lines[kind].stats["abilities"])[0]]["name"]),raw+" guide");
            }
            var victim=m.Units[1];victim.effects.Add(new HumanMatch.Effect{ground=true,left=3,config=new JObject()});
            m.TickUnit(fighter,.05f);float health=victim.hp;
            Verify(fighter.strikeLeft>=0,"can attack grounded flyer");
            victim.effects.Clear();m.TickUnit(fighter,1);
            Verify(victim.hp==health,"release after takeoff");
        }
        var split=new HumanMatch(panda,botCatalog:human);
        var master=split.Spawn(0,split.Kind("pL01"),Vector2.zero);
        master.hp=master.maxHp*.5f;master.mana=125;
        Verify(split.Cast(master,"APL1"),"master splits");
        var spirits=split.PandaSplits.Single().spirits;
        var enemy=split.Spawn(1,split.Kind("h000"),Vector2.right*2);
        enemy.hp=enemy.maxHp=10000;
        foreach(var spirit in spirits){
            split.TickUnit(spirit,.05f);split.TickUnit(spirit,1f);
        }
        for(int i=0;i<14;i++)split.Step(.05f);
        Verify(enemy.stun>0,"Earth stuns");
        Verify(enemy.effects.Any(e=>e.id=="APFI"),"Fire ignites");
        Verify(enemy.effects.Any(e=>e.id=="APGS"),"Storm slows");
        Verify(spirits.All(v=>v.spellTimers.Any(pair=>pair.Value>0)),"spirit cooldowns");
        game.guideAuthority=split;game.guideActors.Clear();game.guideEntry=master.kind;game.guideUnit=true;
        var card=game.GuideEntryText();
        Verify(card.Contains("Разлом земли")&&card.Contains("Искры очага")&&card.Contains("Шквальный разряд"),"split description");
        Debug.Log("CF_RALLY_DONE checks="+checks+" errors="+errors);
        if(errors!=0)throw new Exception("See CF_RALLY FAIL in the editor log");
    }
}
}
#endif
