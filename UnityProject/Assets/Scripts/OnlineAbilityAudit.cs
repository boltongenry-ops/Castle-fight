#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    internal void CheckBlockedShot(Unit source,Unit target,Weapon weapon)=>ResolveAttack(source.id,source.team,target.id,30,weapon,1);
    internal void CheckPepeRework(Action<bool,string> check){
        int Actor(string raw)=>Array.FindIndex(Lines,line=>line.unit==raw);
        Unit SpawnTest(string raw,int team,float x,float y=0)=>Spawn(team,Actor(raw),new Vector2(x,y));
        var guard=SpawnTest("pU01",0,-130);
        var enemy=SpawnTest("hfoo",1,-127);
        float Value(string attack,bool direct){guard.hp=guard.maxHp;return DamageUnit(guard,100,1,attack,false,killer:enemy,directWeapon:direct);}
        check(Mathf.Abs(Value("pierce",true)/Value("pierce",false)-.8f)<.002f,"Guard mitigates direct piercing attacks by 20 percent");
        check(Mathf.Abs(Value("magic",true)-Value("magic",false))<.001f,"Guard retains weakness to magic weapons");
        var spikes=SpawnTest("pU12",0,-130,12);
        enemy.hp=enemy.maxHp=4000;
        float oldEnemy=enemy.hp;
        ResolveAttack(enemy.id,1,spikes.id,500,Lines[enemy.kind].weapons[0],0);
        check(Mathf.Abs(oldEnemy-enemy.hp-30)<.002f,"Upgraded guard returns up to 30 damage");

        var archer=SpawnTest("pU14",0,-120,25);
        var air=SpawnTest("h016",1,-112,25);
        air.hp=air.maxHp=4000;
        for(int i=0;i<3;i++){
            var bow=Lines[archer.kind].weapons[0];BeginAttack(archer,bow,air.id);Release(archer);
        }
        var arrows=Shots.Where(s=>s.sourceId==archer.id).ToArray();
        check(arrows.Length==3&&Mathf.Abs(arrows[2].damage/arrows[1].damage-1.5f)<.001f&&arrows[2].pepeWing,
            "Third actual arrow flies with 150 percent damage and the wing effect");
        TickShots(5);
        check(Mathf.Abs(AttackSpeed(air)-.75f)<.002f,"Wing shot slows attacks on a flying target");

        var cat=SpawnTest("pU15",0,-130,45);
        var victim=SpawnTest("hfoo",1,-115,45);
        victim.hp=victim.maxHp=4000;
        var shell=Lines[cat.kind].weapons[0];
        void Fire(int id,Vector2 point){
            var projectile=AddShot(0,cat.kind,cat.id,id,cat.position,point,108,shell,0,2);
            TickShots(projectile.duration+.2f);
        }
        Fire(victim.id,victim.position);
        check(victim.stun==1,"Direct heavy shell stuns for a second");
        victim.stun=0;Fire(victim.id,victim.position);
        check(victim.stun==0,"A second shell cannot chain its stun during immunity");
        victim.spellTimers[PepeCannonLock]=0;Fire(victim.id,victim.position+Vector2.up*3);
        check(victim.stun==0,"Splash applies damage without direct-hit stun");
        var building=new Hut{id=nextId++,kind=Kind("h000"),team=1,paid=true,hp=4000,maxHp=4000,
            position=new Vector2(-110,44)};
        Huts.Add(building);RebuildIdCache033();
        float normalArmor=BuildingArmor(building);
        Fire(HutTarget(building),building.position);
        check(Mathf.Abs(BuildingArmor(building)-normalArmor+3)<.001f,"Breach reduces ordinary building armor by three");
        Fire(HutTarget(building),building.position);
        check(Mathf.Abs(BuildingArmor(building)-normalArmor+3)<.001f,"Additional breaches refresh without stacking");
        building.pepeBreachUntil=0;
        check(BuildingArmor(building)==normalArmor,"Expired breach restores armor");
        float castleArmor=CastleArmorFor(1);
        Fire(-1,BattleCastlePosition(1));
        check(Mathf.Abs(CastleArmorFor(1)-castleArmor+1)<.001f,"Castle breach removes one armor");

        var rider=SpawnTest("pU04",0,-110,65);
        var elite=SpawnTest("pU17",0,-110,66);
        var poisoned=SpawnTest("hfoo",1,-103,65);
        poisoned.hp=poisoned.maxHp=4000;
        ResolveAttack(rider.id,0,poisoned.id,42,Lines[rider.kind].weapons[0],0);
        check(poisoned.effects.Any(e=>e.id=="PVnm"&&e.left==4),"Rider poison is a timed Warcraft-style combat effect");
        ResolveAttack(elite.id,0,poisoned.id,64,Lines[elite.kind].weapons[0],0);
        ResolveAttack(rider.id,0,poisoned.id,42,Lines[rider.kind].weapons[0],0);
        float before=poisoned.hp;
        TickEffects(poisoned,4);
        check(Mathf.Abs(poisoned.hp-before+24)<.002f,"Weaker poison cannot stack with the stronger poison or postpone its ticks");
        ResolveAttack(elite.id,0,poisoned.id,64,Lines[elite.kind].weapons[0],0);
        check(poisoned.effects.Count(e=>e.id=="PVn2")==1&&Mathf.Abs(Stat(poisoned,"speed")+.25f)<.001f,
            "Upgraded poison reduces movement by 25 percent");

        var healer=SpawnTest("pU05",0,-90,30);
        healer.hp-=185;float wounded=healer.hp;
        check(PepeTryHeal(healer)&&healer.hp==wounded&&healer.effects.Any(e=>e.id=="PInf"),"An isolated healer casts its heal on itself over time");
        TickEffects(healer,6);
        check(Mathf.Abs(healer.hp-wounded-120)<.002f,"Base infusion restores exactly 120 HP over six seconds");
        var elder=SpawnTest("pU18",0,-90,-25);
        ApplyEffect(elder,"PVnm",1);
        elder.hp-=250;elder.mana=elder.maxMana;
        check(PepeTryHeal(elder)&&elder.effects.All(e=>e.id!="PVnm")&&elder.spellTimers.ContainsKey("PRin"),"Elder cleanses poison before using separate healing");
        elder.castPause=0;
        check(PepeTryHeal(elder)&&elder.effects.Any(e=>e.id=="PIn2"&&e.power==180),"Elder applies the stronger infusion after cleansing");
        var tad=SpawnTest("pU06",0,-133,-20);
        check(!TryAutocast(tad)&&!Cast(tad,"PRge",tad.id)&&tad.effects.All(e=>e.id!="PRge"),
            "A healthy tadpole cannot autocast or directly cast Frenzied Bite");
        DamageUnit(tad,95,1);
        check(tad.hp==95&&tad.effects.All(e=>e.id!="PRge"),"Frenzied Bite requires strictly below half health");
        DamageUnit(tad,1,1);
        var rage=tad.effects.SingleOrDefault(e=>e.id=="PRge");
        check(rage!=null&&rage.left==4&&Mathf.Abs(AttackSpeed(tad)-1.4f)<.001f,"Tadpole crosses 50 percent once and gains 40 percent attack speed for 4 seconds");
        TickEffects(tad,1);DamageUnit(tad,8,1);
        check(tad.effects.Count(e=>e.id=="PRge")==1&&rage?.left==3,"Damage below the threshold cannot refresh Frenzied Bite");
        TickEffects(tad,5);tad.hp=140;DamageUnit(tad,60,1);
        check(!TryAutocast(tad)&&tad.effects.All(e=>e.id!="PRge"),"Healing the tadpole cannot reset its one-time rage");

        var king=SpawnTest("pU13",0,-135,-35);
        var focus=SpawnTest("hfoo",1,-132,-35);
        focus.hp=focus.maxHp=4000;
        var behind=SpawnTest("hfoo",1,-138,-35);
        float original=focus.hp;
        var blade=Lines[king.kind].weapons[0];
        ResolveAttack(king.id,0,focus.id,130,blade,0);
        check(Mathf.Abs(focus.hp-(original-130*ArmorFactor(focus.armor)-80))<.004f
            &&focus.effects.Any(e=>e.id=="PRdb"&&e.power==-.2f)&&behind.hp==behind.maxHp,
            "Royal roar hits the primary target for 80 spell damage, weakens weapon damage, excludes the rear");
        for(int i=0;i<3;i++)ResolveAttack(king.id,0,focus.id,130,blade,0);
        check(Mathf.Abs(focus.stun-.6f)<.001f&&king.pepeCrownHits==4,"King's fourth landed strike activates the crown stun");
        check(Mathf.Abs(DamageUnit(king,100,1)-75)<.002f,"King resists 25 percent spell damage");
        king.hp=600;DamageUnit(king,125,1);
        float low=king.hp;
        TickEffects(king,4);
        check(Mathf.Abs(king.hp-low-200)<.003f&&king.pepeReserveUsed,"King restores 200 HP over four seconds after crossing 35 percent");
        king.hp=600;DamageUnit(king,125,1);
        check(!king.effects.Any(e=>e.id=="PRes"),"Raising health cannot refresh the king's last reserve");

        var horn=new Hut{kind=Kind("pB07"),team=0,position=cat.position,mana=22,paid=true,hp=700};
        cat.combatTarget=victim.id;
        TickPepeBuilding(horn);
        check(cat.effects.Any(e=>e.id=="PCry"&&e.haste==.3f&&e.left==8)&&horn.mana==11,"Kvakophone independently boosts any allied combatant");
    }

    internal void CheckPepeSlimeAndShell(Action<bool,string> check){
        Unit SpawnTest(string raw,int team,float x,float y=0)=>Spawn(team,
            Array.FindIndex(Lines,line=>line.unit==raw),new Vector2(x,y));
        var tadpole=SpawnTest("pU06",0,-100);
        var near=SpawnTest("hfoo",1,-98);
        var edge=SpawnTest("hfoo",1,-94);
        var outside=SpawnTest("hfoo",1,-93.9f);
        var ally=SpawnTest("pU01",0,-99);
        var flyer=SpawnTest("h016",1,-99);
        var immune=SpawnTest("hfoo",1,-99,1);immune.spellResist=1;
        const string slime=PepeRules.DeathSlime;
        bool Slimed(Unit u)=>u.effects.Any(effect=>effect.id==slime);
        float attack=AttackSpeed(near),move=MoveSpeed(near),hp=near.hp;
        DamageUnit(tadpole,100,1);
        check(!Slimed(near)&&Pulses.All(p=>p.fx!="pepe:"+slime),"A living tadpole never explodes");
        DamageUnit(tadpole,100,1);
        check(Slimed(near)&&Slimed(edge)&&!Slimed(outside)&&!Slimed(ally)&&!Slimed(flyer)&&!Slimed(immune),
            "The 180-radius slime burst reaches eligible ground enemies only, including the edge");
        check(Mathf.Abs(AttackSpeed(near)-attack*.8f)<.001f&&Mathf.Abs(MoveSpeed(near)-move*.8f)<.001f
            &&near.hp==hp&&near.effects.Single(e=>e.id==slime).left==5,
            "Slime reduces actual movement and attack rates by twenty percent for five seconds without damage");
        DamageUnit(tadpole,100,1);
        check(Pulses.Count(p=>p.fx=="pepe:"+slime)==1&&Corpses.Any(c=>c.unit==tadpole),
            "Death emits one burst and leaves the normal corpse");
        TickEffects(near,3);
        var second=SpawnTest("pU06",0,-100);
        DamageUnit(second,1000,1);
        check(near.effects.Count(e=>e.id==slime)==1&&near.effects.Single(e=>e.id==slime).left==5
            &&Mathf.Abs(AttackSpeed(near)-attack*.8f)<.001f,"A second burst refreshes duration without doubling its slow");
        TickEffects(near,5);
        check(!Slimed(near)&&Mathf.Abs(AttackSpeed(near)-attack)<.001f&&Mathf.Abs(MoveSpeed(near)-move)<.001f,
            "Both slow penalties end after five seconds");

        foreach(string raw in new[]{"pU01","pU12"}){
            var guard=SpawnTest(raw,0,-130);
            float Hit(string type,bool direct){guard.hp=guard.maxHp;return DamageUnit(guard,100,1,type,false,directWeapon:direct);}
            Aspects[0]=-1;
            float unprotected=Hit("pierce",false),ordinary=Hit("pierce",true),normal=Hit("normal",true);
            Aspects[0]=0;
            float reinforced=Hit("pierce",true);
            check(Mathf.Abs(ordinary/unprotected-.8f)<.001f&&Mathf.Abs(reinforced/unprotected-.60f)<.001f
                &&Mathf.Abs(Hit("normal",true)-normal)<.001f&&Mathf.Abs(Hit("pierce",false)-unprotected)<.001f,
                raw+" stacks Shell with Wet Shell additively, from 20% to 40%, on direct piercing only");
        }
    }

    internal void CheckGlobalPepeBuildings(Action<bool,string> check){
        VisionTest=(_,point)=>point.x<0;
        Hut HutAtBase(string raw,float mana)=>new Hut{kind=Kind(raw),team=0,hp=1400,maxHp=1400,paid=true,
            position=new Vector2(-145,0),mana=mana};
        Unit Fighter(string raw,int side,Vector2 position)=>Spawn(side,
            Array.FindIndex(Lines,line=>line.unit==raw),position);
        var ground=Enumerable.Range(0,7).Select(i=>Fighter("hfoo",1,new Vector2(87+8*i,25*(i%2)-16))).ToArray();
        var air=Fighter("h016",1,new Vector2(75,7));
        var immune=Fighter("hfoo",1,new Vector2(66,11));
        immune.spellResist=1;
        var allies=Enumerable.Range(0,6).Select(i=>Fighter("pU01",0,new Vector2(70+12*i,8))).ToArray();
        foreach(var ally in allies)ally.combatTarget=ground[0].id;

        var horn=HutAtBase("pB07",22);
        TickBuilding(horn,.05f);
        check(allies.Count(ally=>ally.effects.Any(e=>e.id=="PCry"&&e.haste==.3f&&e.left==8))==3
            &&horn.mana==11,"Kvakophone boosts exactly three fighters across the map");
        foreach(var ally in allies)ally.effects.Clear();
        var doubleHorn=HutAtBase("pB16",20);
        Aspects[0]=1;
        TickBuilding(doubleHorn,.05f);
        check(allies.Count(ally=>ally.effects.Any(e=>e.id=="PCr2"&&e.haste==.3f&&e.left==9))==5,
            "Upgraded horn reaches five global targets and the aspect adds one second");
        TickBuilding(horn,12);
        check(allies.All(ally=>ally.effects.Count(e=>e.group=="pepe_battle_cry")<=1),
            "The two horns do not stack on a fighter");
        Aspects[0]=-1;

        var trap=HutAtBase("pB08",36);
        TickBuilding(trap,.05f);
        check(ground.Count(u=>u.effects.Any(e=>e.id=="PLDb"&&e.speed==-.35f&&e.haste==-.2f&&e.left==5))==6,
            "Lily slows six distant fighters without a cluster requirement or vision radius");
        check(!air.effects.Any()&&!immune.effects.Any(),"Lily preserves the air and magic immunity restrictions");
        foreach(var unit in ground){
            unit.effects.Clear();
            unit.spellTimers.Clear();
        }
        Aspects[0]=1;
        TickBuilding(trap,17);
        check(ground.Count(u=>u.effects.Any(e=>e.id=="PLD2"&&e.speed==-.4f&&e.haste==-.2f&&e.left==5))==6,
            "Lily movement slow reaches 40 percent with the aspect");
        Aspects[0]=-1;

        var bell=HutAtBase("pB09",48);
        TickBuilding(bell,.05f);
        check(allies.Count(ally=>PepeShield(ally) is Effect shield&&shield.power==145&&shield.left==6)==4
            &&Lines[bell.kind].woodCost==850&&Lines[bell.kind].cost==585,
            "Bell costs 585 gold / 850 lumber and grants four long-distance shields");

        var tower=HutAtBase("pB10",0);
        var stats=Lines[tower.kind];
        var arrows=stats.buildingWeapons.Single(w=>w.air);
        var spears=stats.buildingWeapons.Single(w=>w.ground);
        check(arrows.cooldown==.6f&&spears.cooldown==.75f&&arrows.range==29&&spears.range==29,
            "Tower changes only the anti-air firing interval");
        TickBuilding(tower,.05f);
        check(tower.attackSerial==0,"Projectile tower does not fire across the map");
        var localAir=Fighter("h016",1,new Vector2(-130,0));
        TickBuilding(tower,.05f);
        check(tower.attackTarget==localAir.id&&tower.cooldown==.6f
            &&ReferenceEquals(tower.pendingWeapon,arrows),"Tower selects the faster shot against an in-range flyer");
    }
}
public sealed partial class PcGame {
    public static void CheckOnlineArt(){
        string output=Path.GetFullPath("../../work/RallyFix/preview");
        Directory.CreateDirectory(output);
        var root=new GameObject("Spell preview"){layer=29};
        var camera=root.AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.095f,.143f,.125f);
        camera.orthographic=true;camera.orthographicSize=5.1f;
        camera.cullingMask=1<<29;
        camera.transform.position=new Vector3(0,20,-14);
        camera.transform.LookAt(Vector3.up*1.05f);
        var obj=new GameObject("Spirits"){layer=29};
        var batch=obj.AddComponent<BattleVfxBatch>();
        batch.Configure(Resources.Load<Shader>("AuthoredBattleVfx/HumanImpactLight"));
        var rt=new RenderTexture(1280,360,24){antiAliasing=4};
        var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var old=RenderTexture.active;
        camera.targetTexture=rt;
        try{
            for(int i=0;i<60;i++){
                float age=i/60f;
                batch.Begin(camera);
                if(age<.7f){
                    SpiritImpact(batch,"jade:panda_stomp",Vector3.left*13,5.1f,age,.7f,25);
                    SpiritImpact(batch,"jade:panda_brew",Vector3.left*2,5.1f,age,.7f,25);
                }
                if(age<.55f)SpiritImpact(batch,"jade:panda_gust",Vector3.right*7.5f,1.6f,age,.55f,25);
                HexWisps(batch,Vector3.right*14,2.4f,3,age*Mathf.PI/1.7f,.95f);
                batch.End();camera.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(output,i.ToString("D3")+".png"),pixels.EncodeToPNG());
            }
        }finally{
            RenderTexture.active=old;camera.targetTexture=null;rt.Release();
            DestroyImmediate(rt);DestroyImmediate(pixels);DestroyImmediate(obj);DestroyImmediate(root);
        }
        Debug.Log("CF_PREVIEW "+output);
        OnlineAbilityAudit.Run();
    }
}

public static class OnlineAbilityAudit {
    public static void Run(){
        string folder=Environment.GetEnvironmentVariable("CF_CATALOG_DIR")??"../../work/UnityMultiplayer/catalogs";
        var data=Enumerable.Range(0,18).Select(i=>JObject.Parse(File.ReadAllText(Path.Combine(folder,"race-"+i+".json")))).ToArray();
        // Deployment supplies the current Pepe file separately from the original directory.
        data[16]=JObject.Parse(File.ReadAllText("Assets/Pepe/Resources/pc-pepe.json"));
        var byName=data.ToDictionary(r=>(string)r["race"]);
        DedicatedHost.InstallLegion(byName);
        data[17]=byName["Black Hand"];
        int fail=0,checks=0;
        var missing=new HashSet<string>();
        var lost=new HashSet<string>();
        var seen=new HashSet<string>();
        var abilities=new HashSet<string>();
        void Test(bool ok,string label){
            checks++;
            if(!ok){Debug.Log("CF_AUDIT_FAIL "+label);fail++;}
        }
        void Suite(string name,Action run){
            int before=checks;
            try{run();}catch(Exception e){Debug.Log("CF_AUDIT_EXCEPTION "+name+" "+e);fail++;}
            Debug.Log("CF_AUDIT_SUITE "+name+" "+(checks-before));
        }
        PcGame.RunRallyChecks();
        Suite("ranked & pens",()=>{
            for(int race=0;race<data.Length;race++)foreach(bool legend in new[]{false,true}){
                var battle=new DedicatedBattle(data[race],data[0],5000,false,false);
                var m=battle.TestMatch;
                int kind=Array.FindIndex(m.Lines,l=>l.Producer&&(l.slots>0)==legend&&l.hp>0&&!SimulationConfig035.Get(l.stats).flying);
                if(kind<0)kind=Array.FindIndex(m.Lines,l=>l.Producer&&l.hp>0);
                if(kind<0){Test(false,"missing producer "+race);continue;}
                var center=HumanMatch.Plot(0,14,16);
                HumanMatch.Hut Wall(int x,int y){
                    var h=new HumanMatch.Hut{id=18000+m.Huts.Count,team=0,kind=kind,x=x,y=y,paid=true,started=true,
                        hp=1000,maxHp=1000,spent=120,spawnLeft=500,position=HumanMatch.Plot(0,x,y)};
                    m.Huts.Add(h);return h;
                }
                var factory=Wall(13,16);var door=Wall(15,16);Wall(14,15);Wall(14,17);
                Test(m.SetRally(0,factory.id,center),"rally "+race);
                for(int wave=0;wave<4;wave++){factory.spawnLeft=0;battle.Step(.05f);}
                var walkers=m.Units.Where(u=>!m.Flying(u)&&!u.summoned).ToArray();
                string Positions()=>string.Join(" ",walkers.Select(u=>m.Lines[u.kind].unit+"@"+(u.position-center)));
                var spawnPositions=Positions();
                if(walkers.Length==0){
                    int ground=Array.FindIndex(m.Lines,l=>l.Producer&&l.hp>0&&!SimulationConfig035.Get(l.stats).flying);
                    if(ground>=0)walkers=new[]{m.Spawn(0,ground,center)};
                }
                for(int i=0;i<100;i++)battle.Step(.05f);
                Test(walkers.Length>0&&walkers.All(u=>Mathf.Abs(u.position.x-center.x)<2.14f&&Mathf.Abs(u.position.y-center.y)<2.14f),"held "+race+" "+spawnPositions+" => "+Positions());
                m.Sell(0,door.id);
                for(int i=0;i<180;i++)battle.Step(.05f);
                Test(walkers.Any(u=>u.position.x>center.x+5),"released "+race);
                m.Surrender(1);
                Test(battle.Snapshot(0)["battle_stats"] is JArray rows&&rows.Count==2,"summary "+race);
            }
        });
        if(Environment.GetEnvironmentVariable("CF_ARENA_ONLY")=="1"){
            Debug.Log("CF_ARENA_DONE "+checks+" fail="+fail);
            if(fail>0)throw new Exception("See CF_AUDIT_FAIL");
            return;
        }
        HumanMatch Swamp()=>new HumanMatch(data[16],botCatalog:data[0]);
        Suite("pepe",()=>Swamp().CheckPepeRework(Test));
        Suite("pepe buildings",()=>Swamp().CheckGlobalPepeBuildings(Test));
        Suite("pepe slime",()=>Swamp().CheckPepeSlimeAndShell(Test));
        Suite("nerubian",()=>FinalRaceScenarios.Run("nerubian",data[13],data[0],Test));
        Suite("pandaren",()=>FinalRaceScenarios.Run("pandaren",JObject.Parse(File.ReadAllText("Assets/Structure031/pc-pandaren.json")),data[0],Test));
        Suite("ultimate",()=>FinalRaceScenarios.Run("ultimate",JObject.Parse(File.ReadAllText("Assets/Resources/pc-ultimate.json")),data[0],Test));
        Suite("immune target",()=>{
            var fight=new HumanMatch(data[14],botCatalog:data[4]);
            var serpent=fight.Spawn(0,fight.Kind("pW01"),Vector2.zero);
            var victim=fight.Spawn(1,fight.Kind("h01C"),Vector2.right);
            victim.mana=100;
            fight.ChaosGiftOutcome(victim,0,5);
            float hp=victim.hp;
            var basic=new HumanMatch.Weapon{type="missile",attack="pierce",ground=true};
            fight.CheckBlockedShot(serpent,victim,basic);
            Test(fight.Ethereal(victim)&&victim.hp==hp&&victim.mana==100&&victim.stun<=0,"astral blocks physical on-hit effects");
        });
        Suite("keg flight",()=>{
            var battle=new DedicatedBattle(data[14],data[0],5000,false,false);
            var m=battle.TestMatch;
            var keg=new HumanMatch.PandaKeg{id=1234,team=0,point=new Vector2(-60,0),heading=Vector2.right};
            m.PandaKegs.Add(keg);
            var view=new HumanMatch(data[14]){NetworkReplica=true};
            var replica=new PcServerReplica(view,1,(_,raw)=>0);
            m.Elapsed=4f;replica.Apply(battle.Snapshot(1),true);
            keg.point.x+=3;m.Elapsed=4.1f;replica.Apply(battle.Snapshot(1),true);
            replica.PresentPulses(4.05f);
            var marker=view.Pulses.FirstOrDefault(p=>p.fx=="jade-keg-flight");
            Test(marker!=null&&Mathf.Abs(marker.position.x-58.5f)<.001f&&marker.visualSourcePosition.x>marker.position.x,"mirrored barrel at half interval");
            m.PandaKegs.Clear();m.Elapsed=4.2f;replica.Apply(battle.Snapshot(1),true);
            replica.PresentPulses(4.21f);Test(view.Pulses.Count==0,"barrel removed on hit");
        });
        Suite("legendary authority",()=>{
            void Finish(HumanMatch m,int team,int kind){
                int id=900+team;
                var pos=new Vector2(team==0?-145:145,12);
                m.Huts.Add(new HumanMatch.Hut{id=id,team=team,position=pos,kind=kind,started=true,paid=false,
                    hp=1500,maxHp=1500,buildLeft=.03f,spawnLeft=30});
                var b=m.Builders[team];
                b.jobs.Add(id);b.position=b.goal=pos-Vector2.up*2.4f;
            }
            for(int i=0;i<18;i++){
                var battle=new DedicatedBattle(data[i],data[i],5000,true,false);
                var m=battle.TestMatch;
                int actor=Array.FindIndex(m.Lines,l=>l.slots>0&&l.Producer);
                int building=Array.FindIndex(m.Lines,l=>l.slots>0&&!l.Producer);
                Test(actor>=0&&building>=0,"both legendary categories "+i);
                if(actor<0||building<0)continue;
                Finish(m,0,actor);Finish(m,1,building);
                battle.Step(.05f);
                Test(m.LegendActive&&m.Reveal.kind==actor,"first reveal "+i);
                var a=new HumanMatch(data[i]){NetworkReplica=true};
                var b=new HumanMatch(data[i]){NetworkReplica=true};
                var west=new PcServerReplica(a,0,(_,raw)=>0);
                var east=new PcServerReplica(b,1,(_,raw)=>0);
                var time=m.Elapsed;
                var money=m.Gold[0];
                var timer=m.Huts[0].spawnLeft;
                for(int phase=0;phase<2;phase++){
                    var packet=battle.Snapshot(1);
                    west.Apply(battle.Snapshot(0),true);east.Apply(packet,true);
                    Test(a.LegendActive&&b.LegendActive&&a.Reveal.owner==phase&&b.Reveal.owner==1-phase&&
                        a.Reveal.kind==b.Reveal.kind&&a.Reveal.serial==phase+1&&((JObject)packet["legend"]).Count==4,"fog and mirror "+i);
                    for(int t=0;t<2;t++)Test(!(bool)battle.Command(t,new JObject{["kind"]="surrender"})["ok"],"orders locked");
                    for(int j=0;j<42;j++)battle.Step(.05f);
                    var reconnect=new HumanMatch(data[i]){NetworkReplica=true};
                    new PcServerReplica(reconnect,1,(_,raw)=>0).Apply(battle.Snapshot(1));
                    Test(reconnect.LegendActive&&Mathf.Abs(reconnect.Reveal.age-2.1f)<.001f,"resume from authority");
                    for(int j=0;j<42;j++)battle.Step(.05f);
                    Test(m.Elapsed==time&&money==m.Gold[0]&&timer==m.Huts[0].spawnLeft,"simulation fully stopped");
                }
                east.Apply(battle.Snapshot(1));west.Apply(battle.Snapshot(0));
                Test(!m.LegendActive&&!a.LegendActive&&!b.LegendActive,"both unlock "+i);
                battle.Step(.05f);Test(m.Elapsed>time,"resume "+i);
            }
        });
        Suite("legendary upgrade and party",()=>{
            var local=new HumanMatch(data[0]){PlayerVersusPlayer=true};
            local.Gold[0]=5000;local.Wood[0]=9000;
            var hut=new HumanMatch.Hut{id=601,kind=local.Kind("h038"),team=0,paid=true,started=true,hp=900,maxHp=900};
            local.Huts.Add(hut);
            Test(local.Upgrade(0,hut.id,local.Kind("h072"),out var msg)&&local.LegendActive,"legend upgrade "+msg);
            local.Step(1);Test(local.Elapsed==0&&local.LegendActive,"local time frozen");
            local.Step(3.2f);Test(!local.LegendActive,"local scene ended");
            hut.spawnLeft=.02f;local.Step(.05f);Test(!local.LegendActive,"no repeated scene on production");
            var rules=new JObject{["id"]=HumanMatch.WinterTrial};
            var battle=new DedicatedBattle(new[]{data[0],data[0],data[0]},data[5],rules);
            var team=battle.TestMatch;
            team.Gold[3]=5000;team.Wood[3]=9000;
            var h=new HumanMatch.Hut{id=602,kind=team.Kind("h038"),team=3,paid=true,started=true,hp=900,maxHp=900};
            team.Huts.Add(h);
            Test(team.Upgrade(3,h.id,team.Kind("h072"),out msg)&&team.LegendActive,"party upgrade "+msg);
            for(int i=0;i<3;i++){
                var world=new HumanMatch(data[0],botCatalog:data[5],alliedCatalogs:new[]{data[0],data[0]}){NetworkReplica=true};
                var owners=i==0?new[]{0,1,2,3}:i==1?new[]{2,1,0,3}:new[]{3,1,0,2};
                var replica=new PcServerReplica(world,0,(_,raw)=>0,owners);
                replica.Apply(battle.Snapshot(i));
                Test(world.LegendActive&&world.Reveal.owner==(i==2?0:3),"party owner "+i);
                battle.Step(.2f);replica.Apply(battle.Snapshot(i));
                Test(world.Reveal.age==team.Reveal.age&&world.Elapsed==0,"party clock "+i);
            }
        });
        // Exercise every slot-bearing entry independently, including alternate upgrade branches.
        for(int race=0;race<data.Length;race++){
            var own=data[race];
            var catalog=new HumanMatch(own,botCatalog:own);
            foreach(var entry in catalog.Lines.Where(l=>l.slots>0&&catalog.PlayerHasLine(catalog.Kind(l.building)))){
                string label=race+" "+entry.building+" "+entry.name;
                Suite("legend "+label,()=>{
                    var m=new HumanMatch(own,botCatalog:own){PlayerVersusPlayer=true};
                    int k=m.Kind(entry.building);
                    var p=new Vector2(-145,12);
                    var h=new HumanMatch.Hut{id=900,team=0,kind=k,position=p,started=true,hp=1500,maxHp=1500,buildLeft=.03f,spawnLeft=.2f};
                    m.Huts.Add(h);
                    var b=m.Builders[0];b.jobs.Add(h.id);b.position=b.goal=p-Vector2.up*2.4f;
                    m.Step(.05f);
                    Test(h.paid&&m.LegendActive&&m.Reveal.kind==k,label+" finish");
                    Test(m.LegendaryUsed(0)==entry.slots&&m.ReservedLegendary(0)==0,label+" slots");
                    float elapsed=m.Elapsed,left=h.spawnLeft;
                    for(int i=0;i<84;i++)m.Step(.05f);
                    Test(!m.LegendActive&&m.Elapsed==elapsed&&h.spawnLeft==left,label+" freeze");
                    m.Step(.25f);
                    if(entry.Producer){
                        Test(m.Units.Any(u=>u.team==0&&u.hp>0)&&h.spawnLeft>0,label+" first wave");
                        int count=m.Units.Count;
                        h.spawnLeft=.02f;m.Step(.05f);
                        Test(m.Units.Count>count&&h.spawnLeft>0&&!m.LegendActive,label+" second wave");
                    }
                    int opponent=Array.FindIndex(m.Lines,l=>l.Producer&&l.basic);
                    if(opponent<0)opponent=Array.FindIndex(m.Lines,l=>l.Producer&&l.slots==0);
                    var foe=m.Spawn(1,opponent,p+Vector2.right*6);foe.hp=foe.maxHp=30000;
                    var ally=m.Spawn(0,opponent,p-Vector2.right*5);ally.hp=ally.maxHp*.55f;
                    h.mana=m.HutManaLimit(h);
                    for(int i=0;i<600;i++)m.Step(.05f);
                    Test(m.Elapsed>29&&!m.LegendActive&&float.IsFinite(h.mana)&&float.IsFinite(h.hp)
                        &&m.Units.All(u=>float.IsFinite(u.hp)&&float.IsFinite(u.position.sqrMagnitude)),label+" combat");
                    m.Huts.Remove(h);
                    Test(m.LegendaryUsed(0)==0,label+" released");
                    Debug.Log("CF_LEGEND_ROW "+race+" | "+entry.building+" | "+entry.name+" | "+(entry.Producer?entry.unitName:"—")+" | "+entry.slots);
                });
            }
        }
        Suite("castle displays",()=>{
            Test(PcGame.CastleReadout(-10)==0&&PcGame.CastleReadout(.01f)==1&&PcGame.CastleReadout(40000)==40000,"castle HP rounding");
            var battle=new DedicatedBattle(data[0],data[0],5000,true,false);
            var view=new HumanMatch(data[0]){NetworkReplica=true};
            var replica=new PcServerReplica(view,1,(_,raw)=>0);
            battle.TestMatch.CastleHp[1]=212.3f;
            var snap=battle.Snapshot(1);
            Test((float?)snap["castles"][0]["maxHp"]==5000,"send castle limits");
            snap["castles"][1]["maxHp"]=40000;
            replica.Apply(snap,true);
            Test(PcGame.CastleReadout(view.CastleHp[0])==213&&view.ReplicaCastleMax[0]==40000&&view.ReplicaCastleMax[1]==5000,"mirror castle limits");
            ((JObject)snap["castles"][1]).Remove("maxHp");replica.Apply(snap,true);
            Test(view.ReplicaCastleMax[0]==0&&view.CastleHealthLimit(0)==5000,"old servers");
        });
        Suite("legend score",()=>{
            var clip=Resources.Load<TextAsset>("LegendChoir");
            Test(clip&&clip.bytes.Length==140160,"Castle Fight chorus asset");
            var pcm=clip.bytes;
            double power=0;
            for(int j=0;j<pcm.Length;j+=2){
                double sample=(short)(pcm[j]|pcm[j+1]<<8)/32768d;
                power+=sample*sample;
            }
            Test(Math.Sqrt(power/(pcm.Length/2))>.025,"audible choir");
            for(int race=0;race<18;race++){
                var song=LegendScore.Compose(race);
                Test(song.Length==100800&&song.All(v=>float.IsFinite(v)&&Mathf.Abs(v)<=1),"score "+race);
                if(Environment.GetEnvironmentVariable("CF_SCORE_PREVIEW")=="1"){
                    var bytes=new byte[song.Length*4];
                    Buffer.BlockCopy(song,0,bytes,0,bytes.Length);
                    File.WriteAllBytes("../../work/RallyFix/legends/mix"+race+".pcm",bytes);
                }
            }
        });
        Suite("snapshot reuse",()=>{
            var battle=new DedicatedBattle(data[0],data[0],5000,false,false);
            var auth=battle.TestMatch;
            for(int i=0;i<100;i++)auth.Spawn(i%2,auth.Kind("h000"),new Vector2(i-50,0));
            var snap=battle.Snapshot(0);
            long Measure(bool reuse){
                var view=new HumanMatch(data[0]){NetworkReplica=reuse};
                var replica=new PcServerReplica(view,0,(_,raw)=>view.Kind("h000"));
                for(int i=0;i<4;i++)replica.Apply(snap,true);
                var first=view.Units.First();
                var initial=view.Units.ToArray();var sw=System.Diagnostics.Stopwatch.StartNew();
                for(int i=0;i<20;i++)replica.Apply(snap,true);
                sw.Stop();Debug.Log("CF_APPLY_MS reuse="+reuse+" avg="+sw.Elapsed.TotalMilliseconds/20);
                Test(view.Units.Count==100&&ReferenceEquals(first,view.Units[0])==reuse,"stable replica references "+reuse);
                return initial.Where((x,i)=>!ReferenceEquals(x,view.Units[i])).Count();
            }
            long original=Measure(false),updated=Measure(true);
            Debug.Log("CF_REPLICA_REPLACE noReuse="+original+" reused="+updated);
            Test(original==100&&updated==0,"stable actor instances after 20 snapshots");
        });
        Suite("presentation",()=>{
            var battle=new DedicatedBattle(data[0],data[0],5000,false,false);
            var view=new HumanMatch(data[0]);
            var replica=new PcServerReplica(view,0,(_,raw)=>0);
            var packet=battle.Snapshot(0);
            var row=new JObject{["i"]=321,["p"]=new JArray(1,0,0),["color"]=new JArray(1,1,1,1),
                ["age"]=.1f,["duration"]=.5f,["fx"]="cleave"};
            packet["elapsed"]=2f;packet["pulses"]=new JArray(row);
            replica.Apply(packet,true);
            replica.PresentPulses(1.82f);Test(view.Pulses.Count==0,"future pulse hidden");
            replica.PresentPulses(1.95f);Test(Mathf.Abs(view.Pulses.Single().age-.05f)<.001f,"aligned impact");
            packet["elapsed"]=2.2f;row["age"]=.3f;
            replica.Apply(packet,true);
            replica.PresentPulses(2.05f);Test(Mathf.Abs(view.Pulses.Single().age-.15f)<.001f,"smooth between packets");
            packet["elapsed"]=2.4f;packet["pulses"]=new JArray();
            replica.Apply(packet,true);
            replica.PresentPulses(2.28f);Test(view.Pulses.Count==1,"buffered pulse stays until its end");
            replica.PresentPulses(2.41f);Test(view.Pulses.Count==0,"expired pulse removed");
            row=(JObject)row.DeepClone();row["i"]=-5;row["fx"]="naga-wave-front";row["age"]=0;
            row["origin"]=new JArray(0,0,0);
            packet["elapsed"]=3f;packet["pulses"]=new JArray(row);replica.Apply(packet,true);
            packet["elapsed"]=3.2f;row["p"]=new JArray(5,0,0);row["origin"]=new JArray(4,0,0);
            replica.Apply(packet,true);replica.PresentPulses(3.1f);
            var wave=view.Pulses.Single();
            Test(Mathf.Abs(wave.position.x-3)<.001f&&Mathf.Abs(wave.visualSourcePosition.x-2)<.001f,"wave centre and heading");
        });
        for(int race=0;race<data.Length;race++){
            var own=data[race];
            Suite((string)own["race"],()=>{
                var battle=new DedicatedBattle(own,data[0],5000,false,false);
                var m=battle.TestMatch;
                var mirror=new HumanMatch(own,botCatalog:data[0]){NetworkReplica=true};
                var replica=new PcServerReplica(mirror,0,(_,raw)=>Array.FindIndex(mirror.Lines,l=>l.unit==raw));
                int n=0;
                foreach(var line in m.Lines.Where(l=>m.PlayerHasLine(m.Kind(l.building))&&l.Producer&&l.category!="visual")){
                    int kind=m.Kind(line.building);
                    var unit=m.Spawn(0,kind,new Vector2(-4-n%4*2,(n/4-2)*2));
                    foreach(string id in unit.abilities){
                        abilities.Add(id);
                        if(m.Abilities[id]==null)missing.Add(line.unit+"/"+id);
                    }
                    unit.hp=unit.maxHp*.55f;
                    unit.mana=unit.maxMana;
                    n++;
                }
                for(int i=0;i<18;i++){
                    var enemy=m.Spawn(1,m.Kind(i%4==0?"h015":"h000"),new Vector2(3+i%3*2,(i/3-2)*2));
                    enemy.hp=enemy.maxHp=4000;
                }
                Test(n>0,"empty roster "+race);
                for(int i=0;i<240;i++){
                    battle.Step(.05f);
                    if(i%4!=3)continue;
                    var snap=battle.Snapshot(0);
                    replica.Apply(snap,true);replica.PresentPulses(m.Elapsed-.18f);
                    var ids=new HashSet<int>(snap["pulses"].Select(p=>(int)p["i"]));
                    foreach(var p in m.Pulses){
                        if(string.IsNullOrEmpty(p.fx))continue;
                        seen.Add(p.fx);
                        if(!ids.Contains(p.id))lost.Add(p.fx);
                    }
                    Test(m.Units.All(u=>float.IsFinite(u.hp)&&float.IsFinite(u.position.x)&&float.IsFinite(u.position.y)),"invalid actor "+race);
                }
                Test(replica.UnknownUnits==0,"unmapped actor "+race);
            });
        }
        Test(missing.Count==0,"ability references");
        Test(lost.Count==0,"network pulse coverage");
        Debug.Log("CF_AUDIT_MISSING "+string.Join(",",missing));
        Debug.Log("CF_AUDIT_DROPPED "+string.Join(",",lost));
        Debug.Log("CF_AUDIT_DONE checks="+checks+" errors="+fail+" skills="+abilities.Count+" fx="+seen.Count);
        if(fail>0)throw new Exception("See CF_AUDIT in editor log");
    }
}
}
#endif
