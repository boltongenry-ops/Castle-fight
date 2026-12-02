using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    IEnumerator ExerciseTierBalance(){
        string folder=BattleLab.Arg("--pc-results");
        Directory.CreateDirectory(folder);
        var human=JObject.Parse(RaceCatalog(0));
        if(BattleLab.Arg("--pc-tier-nerub-remake")=="1"){
            var nerub=JObject.Parse(RaceCatalog(13));
            HumanMatch.CheckNerubRemake(nerub,human,Check);
            HumanMatch.CheckNerubPoisons(nerub,human,Check);
            HumanMatch.CheckNerubAspectRemake(nerub,human,Check);
            MainMenu();
            yield return PrepareNerubArt(versusSerial);
            raceChoice=botRaceChoice=13;startGold=100000;NewMatch();testHoldAuthority=true;
            CheckNerubPresentation();
            var order=ConstructionKinds().Select(i=>match.Lines[i].building).ToArray();
            Check(order.SequenceEqual(new[]{"hNV1","hNW1","hNP1","hNS1","hNA1","hNX1","hNB1","hNC1","hNL1","hNT1","h008"}),
                "Six producers, specials, tower and chest in order in the normal menu");
            int siegeKind=match.Kind(HumanMatch.NerubSiegeBuilding);
            Check(MatchBuildingIcon(siegeKind)&&RaceModel(0,siegeKind,true)&&RaceModel(1,siegeKind,true)&&
                RaceModel(0,siegeKind,false)&&RaceModel(1,siegeKind,false),"The building and unit have assets on both sides");
            var hut=QaBuild(siegeKind,17,14);
            RenderMatch();
            var buildView=huts[hut.id];
            RenderMatch();
            Check(buildView==huts[hut.id],"Reused building art stays alive across render frames");
            int devourKind=match.Kind(HumanMatch.NerubDevourBuilding);
            Check(MatchBuildingIcon(devourKind)&&RaceModel(0,devourKind,false)&&RaceModel(1,devourKind,true),
                "The Devourer upgrade has building and fighter assets in the Windows player");
            Check(new[]{HumanMatch.NerubLongVenom,HumanMatch.NerubParalysis,HumanMatch.NerubSlowAttacks,HumanMatch.NerubCorrosion,HumanMatch.NerubDevour}
                .All(id=>AbilityArt(id)!=null&&VisibleUnitAbility(id)),"All four poisons and the Devourer appear in the skill card");
            Check(AspectField(13,0,"description").Contains("+50%")&&
                AspectIcon(13,0)?.name=="Aspect-nerub_queen"&&AspectIcon(13,1)?.name=="Aspect-nerub_toxin",
                "The aspect picker and passive cards use the revised copy and artwork");
            hut.nerubCorrosionUntil=match.Elapsed+6;
            CaptureNerubBattleArt(folder);
            MainMenu();OpenGuide();GuideChooseRace(13);
            int siegeEntry=guideAuthority.Kind(HumanMatch.NerubSiegeBuilding);
            Check(siegeEntry>=0&&GuideInvestment(siegeEntry)==260&&GuideIcon(siegeEntry),"The guide has the siege cocoon and its cost");
            File.WriteAllText(Path.Combine(folder,"remake-checks.json"),new JObject{
                ["checks"]=testChecks,["failures"]=testFailures
            }.ToString());
            Application.Quit(testFailures==0?0:1);
            yield break;
        }
        var races=new JArray();
        bool rosterOnly=BattleLab.Arg("--pc-tier-roster-only")=="1";
        foreach(int race in Enumerable.Range(0,18).Where(i=>i!=12)){
            var catalog=JObject.Parse(RaceCatalog(race));
            var authority=new HumanMatch(catalog);
            races.Add(new JObject{
                ["id"]=race,["name"]=(string)catalog["race"]??"Human Alliance",["reference"]=race<12,
                ["buildings"]=authority.ExportTierBuildings(),
                ["damageTable"]=rosterOnly?catalog["damageTable"]:null,
                ["aspects"]=rosterOnly?catalog["aspects"]:null,
                ["source"]=rosterOnly&&race==13?catalog:null
            });
        }
        if(rosterOnly){
            var nerub=JObject.Parse(RaceCatalog(13));
            File.WriteAllText(Path.Combine(folder,"effective-catalogs.json"),new JObject{
                ["races"]=races,["nerubCombat"]=HumanMatch.ProbeNerubBalance(nerub,human)
            }.ToString());
            Application.Quit(0);
            yield break;
        }
        var hand=JObject.Parse(RaceCatalog(BlackHand.Race));
        var siege=new JArray();
        foreach(var key in new[]{"bH11","bH12","bH13","bH14"}){
            var before=new HumanMatch(hand,500,botCatalog:human,legacyEpochal:true).ProbeCatapult(key);
            var active=new HumanMatch(hand,500,botCatalog:human).ProbeCatapult(key);
            Check((float)active["castle"]>(float)before["castle"]&&(float)active["structure"]>(float)before["structure"],key+" does more damage to the castle and a normal building through weapon release and impact");
            Check((float)before["groupOnImpact"]==0&&(float)active["groupOnImpact"]>0,key+" delivers its first shrapnel hit at impact");
            Check((int)active["fragments"]==3&&(float)active["airDamage"]==0&&(float)active["friendlyDamage"]==0,key+" splits into three shards and only hits enemies on the ground");
            if(key=="bH12")Check((bool)active["poison"],"Poison shrapnel applies its separate organic damage-over-time effect");
            if(key=="bH13")Check((float)active["thirdTick"]>(float)active["secondTick"],"Fire shrapnel has a larger final tick");
            if(key=="bH14")Check((float)active["retreatedDamage"]>0&&(bool)active["curse"],"Cursed direct hit follows a retreating target and applies the weapon damage penalty");
            siege.Add(new JObject{["building"]=key,["legacy"]=before,["standard"]=active});
        }
        foreach(var entry in new[]{(0,"h004"),(1,"h02I"),(10,"h011"),(11,"h070")}){
            var catalog=JObject.Parse(RaceCatalog(entry.Item1));
            var result=new HumanMatch(catalog,500,botCatalog:human).ProbeCatapult(entry.Item2);
            siege.Add(new JObject{["building"]=entry.Item2,["standard"]=result});
        }
        File.WriteAllText(Path.Combine(folder,"effective-catalogs.json"),new JObject{
            ["races"]=races,["siege"]=siege,["checks"]=testChecks,["failures"]=testFailures
        }.ToString());
        var centaur=JObject.Parse(RaceCatalog(15));
        var centaurChecks=Centaur030Scenarios.Run(centaur,human,(ok,name)=>{
            if(!ok)Debug.LogWarning("CF_CENTAUR_AUDIT: "+name);
        });
        var centaurWorld=new HumanMatch(centaur,botCatalog:human);
        centaurWorld.CheckCentaurRevision(new HumanMatch(centaur,botCatalog:human,legacyEpochal:true),(ok,name)=>{
            centaurChecks.Add(new JObject{["ok"]=ok,["name"]=name});
            if(!ok)Debug.LogWarning("CF_CENTAUR_AUDIT: "+name);
        });
        File.WriteAllText(Path.Combine(folder,"centaur-mechanics.json"),centaurChecks.ToString());
        yield return CheckCentaurWarcraftArt(folder);
        Application.Quit(testFailures==0&&centaurChecks.All(row=>(bool)row["ok"])?0:1);
    }

    void CheckNerubPresentation(){
        foreach(var (file,producer,extra) in new[]{
            ("Devourer",HumanMatch.NerubDevourBuilding,"Attack Slam"),("Spreader",HumanMatch.NerubSiegeBuilding,"Attack")}){
            var model=NerubModel(producer);
            Check(model&&model.name==file, file+" imported with its own template");
            if(!model)continue;
            var instance=Instantiate(model,visuals.transform);
            var view=instance.GetComponent<PcModel>();
            var skin=instance.GetComponentInChildren<SkinnedMeshRenderer>();
            Check(skin&&skin.sharedMaterials.Any(material=>material&&material.mainTexture is Texture2D texture&&texture.width>2),
                file+" has textured skinned geometry");
            var poses=new[]{"Stand","Walk","Attack","Death",extra}.Distinct().ToArray();
            Check(poses.All(pose=>view.clips.Any(clip=>clip.name==pose&&clip.length>.10f)),file+" has its own combat clips");
            var rig=view.animatedRoot.GetComponentsInChildren<Transform>();
            var attack=view.clips.First(clip=>clip.name==extra);
            attack.SampleAnimation(view.animatedRoot,0);
            var starting=rig.Select(bone=>(bone.localPosition,bone.localRotation)).ToArray();
            attack.SampleAnimation(view.animatedRoot,attack.length*.48f);
            Check(rig.Where((bone,i)=>Vector3.Distance(bone.localPosition,starting[i].Item1)>.005f||
                Quaternion.Angle(bone.localRotation,starting[i].Item2)>1f).Any(),file+" moves when its attack clip is sampled");
            if(file=="Spreader"){
                var shins=rig.Where(bone=>bone.name.StartsWith("Shin_",StringComparison.Ordinal)).ToArray();
                var walk=view.clips.First(clip=>clip.name=="Walk");
                walk.SampleAnimation(view.animatedRoot,0);
                var neutral=shins.Select(bone=>bone.localRotation).ToArray();
                var stance=view.BodyBounds();
                walk.SampleAnimation(view.animatedRoot,walk.length/2);
                Check(shins.Length==8&&shins.Where((bone,i)=>Quaternion.Angle(bone.localRotation,neutral[i])>4).Count()>=6,
                    "Eight crawler legs import and step through alternating walk poses");
                walk.SampleAnimation(view.animatedRoot,walk.length);
                Check(shins.Select((bone,i)=>Quaternion.Angle(bone.localRotation,neutral[i])).All(angle=>angle<.5f),
                    "The crawler walk loops without a jump");
                Check(stance.min.y<.12f&&stance.min.y>-.16f&&stance.size.y>3&&stance.size.y<4,
                    "The crawler feet meet the ground and the crawler retains its combat height");
                attack.SampleAnimation(view.animatedRoot,0);
                var muzzle=view.AcidMuzzle?view.AcidMuzzle.position:Vector3.zero;
                attack.SampleAnimation(view.animatedRoot,attack.length*.55f);
                Check(view.AcidMuzzle&&Vector3.Distance(view.AcidMuzzle.position,muzzle)>.12f,
                    "The acid emitter follows the hull recoil");
            }
            Destroy(instance);
        }
        int hunterKind=match.Kind("hNA1"),bladeKind=match.Kind("hNA2");
        var hunter=RaceModel(0,hunterKind,false);
        var blade=RaceModel(0,bladeKind,false)?.GetComponent<PcModel>();
        Check(hunter&&hunter==NerubModel("hNA1")&&hunter.name=="Stinger"&&RaceModel(1,hunterKind,false)==hunter&&
            new[]{"Stand","Walk","Attack","Death","Spell"}.All(pose=>hunter.GetComponent<PcModel>().clips.Any(clip=>clip.name==pose)),
            "Shadow Hunter uses the animated Stinger model on both sides");
        Check(blade&&blade.raw=="nN0C"&&NerubModel("hNA2")==null&&
            blade.clips.Any(clip=>clip.name.StartsWith("Walk",StringComparison.Ordinal))&&
            blade.clips.Any(clip=>clip.name.StartsWith("Attack",StringComparison.Ordinal)),
            "Hive Blade keeps its own classic model with walk and attack clips");
        foreach(var id in new[]{"nN0B",HumanMatch.NerubDevourUnit,HumanMatch.NerubSiegeUnit})
            Check(NerubFighterIcon(id)?.name=="Portrait-"+id,"Generated portrait "+id);
        foreach(var id in new[]{HumanMatch.NerubLongVenom,HumanMatch.NerubParalysis,HumanMatch.NerubSlowAttacks,
            HumanMatch.NerubCorrosion,HumanMatch.NerubDevour,"AUN4","AUW1"})
            Check(AbilityArt(id)?.name=="Skill-"+id,"Generated skill icon "+id);
        foreach(var id in new[]{HumanMatch.NerubDevourBuilding,HumanMatch.NerubSiegeBuilding})
            Check(MatchBuildingIcon(match.Kind(id))?.name=="Building-"+id,"Generated building icon "+id);
        var host=new GameObject("Poison FX test");
        var batch=host.AddComponent<PepeSkillFx>();
        var fingerprints=new System.Collections.Generic.HashSet<string>();
        foreach(string style in new[]{"nerub-bind","nerub-turquoise","nerub-emerald","nerub-corrosion","nerub-vat","nerub-ambush-armor"}){
            batch.Begin();
            Check(batch.Paint(style,Vector3.zero,1,.35f,17),style+" accepted by the runtime renderer");
            batch.Finish();
            var mesh=host.GetComponentInChildren<MeshFilter>()?.sharedMesh;
            Check(mesh&&mesh.vertexCount>0,style+" emits actual shader geometry");
            if(mesh&&mesh.vertexCount>0){
                var position=mesh.vertices[0];
                var color=mesh.colors32[0];
                fingerprints.Add($"{mesh.vertexCount}/{position}/{color}");
            }
        }
        Check(fingerprints.Count==6,"The four poisons, loaded siege payload and ambush armor use distinct shapes and color");
        Destroy(host);
    }

    void CaptureNerubBattleArt(string folder){
        var point=new Vector2(-136,8);
        var roles=new[]{"hNA1","hNA2",HumanMatch.NerubSiegeBuilding};
        var effects=new[]{HumanMatch.NerubParalysis,HumanMatch.NerubSlowAttacks,HumanMatch.NerubLongVenom};
        options.fogOfWar=false;
        HumanMatch.Unit crawler=null;
        for(int i=0;i<roles.Length;i++){
            var at=point+new Vector2((i-1)*6,3);
            var fighter=match.Spawn(0,match.Kind(roles[i]),at);
            fighter.direction=new Vector2(0,-1);
            if(i==0)fighter.effects.Add(new HumanMatch.Effect{id=HumanMatch.NerubAmbushArmor,left=4});
            if(roles[i]==HumanMatch.NerubSiegeBuilding)crawler=fighter;
            var target=match.Spawn(1,match.Kind("hNV1"),at-Vector2.up*6);
            target.direction=new Vector2(0,1);
            match.ApplyEffect(target,effects[i],0,i+1);
        }
        controls.FocusWorld(World(point),30);
        RenderMatch();
        var camera=Camera.main;
        var targetTexture=RenderTexture.GetTemporary(960,540,24);
        var previous=RenderTexture.active;
        var previousTarget=camera.targetTexture;
        var image=new Texture2D(960,540,TextureFormat.RGB24,false);
        try{
            camera.targetTexture=targetTexture;
            camera.Render();
            RenderTexture.active=targetTexture;
            image.ReadPixels(new Rect(0,0,960,540),0,0);
            File.WriteAllBytes(Path.Combine(folder,"nerubian-battle-art.png"),image.EncodeToPNG());
            if(crawler!=null&&units.TryGetValue(crawler.id,out var model)&&model.AcidMuzzle){
                controls.FocusWorld(model.transform.position+Vector3.up,13);
                var walk=model.clips.First(clip=>clip.name=="Walk");
                walk.SampleAnimation(model.animatedRoot,walk.length*.19f);
                var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
                var hull=skin.bones.Single(bone=>bone.name=="Hull");
                Check(skin.sharedMesh.boneWeights.Where(weight=>weight.boneIndex0==System.Array.IndexOf(skin.bones,hull))
                    .All(weight=>weight.weight0>.999f),"The crawler hull follows only its hull bone after export");
                camera.Render();
                RenderTexture.active=targetTexture;
                image.ReadPixels(new Rect(0,0,960,540),0,0);
                File.WriteAllBytes(Path.Combine(folder,"siege-crawler-in-game.png"),image.EncodeToPNG());
            }
        }finally{
            camera.targetTexture=previousTarget;
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(targetTexture);
            Destroy(image);
        }
    }

    IEnumerator CheckCentaurWarcraftArt(string folder){
        MainMenu();raceChoice=15;botRaceChoice=0;aspectsOn=false;NewMatch();
        testHoldAuthority=true;options.fogOfWar=false;
        var thrust=match.Abilities["CT18"];
        Check(ContextSkillTip("cU01","CT18",thrust).Contains("150% обычного урона")&&
            ContextSkillTip("cU11","CT18",thrust).Contains("170% обычного урона"),
            "The shared guide and battle tooltip shows total fourth-hit damage for each spear rank");
        var centre=new Vector2(-135,16);
        controls.FocusWorld(World(centre),41);
        var keys=new[]{"charge","guard","break","harpoon","cleave","thrust","needles","stomp","stunned",
            "veil","quicksand","deep-sand","heal","supplies","demolish"};
        var pulses=new HumanMatch.Pulse[keys.Length];
        for(int i=0;i<keys.Length;i++){
            var point=centre+new Vector2((i%5-2)*7,(i/5-1)*8);
            bool field=keys[i] is "quicksand" or "deep-sand" or "veil";
            match.PulseAt(point,field?6:1.5f,Color.white,"",field?6:.8f,"steppe:"+keys[i]);
            pulses[i]=match.Pulses.Last();
            pulses[i].age=field?2.45f:.26f;
        }
        string[] imported={"acid","cleave","devotion","drums","innerfire","naga_quake","tornado","net_missile"};
        int drummer=Array.FindIndex(match.Lines,line=>line.unit=="cU16");
        var performer=match.Spawn(0,drummer,centre+Vector2.up*12);
        performer.effects.Add(new HumanMatch.Effect{id="CTCR",left=8});
        RenderMatch();
        bool allRendered=pulses.All(pulse=>Art036.rendered.Contains(pulse.id));
        bool allImported=imported.All(name=>reforgedFx.TryGetValue("pepe-wc3:"+name,out var art)&&art.texture&&art.material);
        bool icon=AbilityArt(HumanMatch.CentaurSeniorHarpoon);
        Check(allRendered,"All 15 Centaur casts and impact cues render through the normal battle renderer");
        Check(allImported,"All eight Warcraft assets load into the actual battle shader in Classic mode");
        Check(icon,"The senior harpoon has the original ability icon in the fight");
        yield return Shot(folder,"centaur-warcraft-effects");
        File.WriteAllText(Path.Combine(folder,"centaur-effects.json"),new JObject{
            ["pulsesDrawn"]=allRendered,["assetsDrawn"]=allImported,["seniorHarpoonIcon"]=icon,
            ["pulseCount"]=pulses.Length,["assets"]=new JArray(imported)
        }.ToString());
    }
}

public sealed partial class HumanMatch {
    internal static void CheckNerubAspectRemake(JObject catalog,JObject human,Action<bool,string> check){
        const string brood="hNB1";
        var queen=new HumanMatch(catalog,100000,playerAspect:0,botCatalog:human){PlayerVersusPlayer=true};
        queen.Spawn(0,queen.Kind("hNV1"),Vector2.zero);
        var chamber=new Hut{id=90000,team=0,kind=queen.Kind(brood),paid=true,started=true,hp=1000,maxHp=1000,mana=20};
        queen.Huts.Add(chamber);
        queen.TickFinalBuilding(chamber);
        queen.FlushFinalBirths();
        check(queen.NerubBroodCount(0)==4&&queen.Units.Where(u=>queen.Lines[u.kind].unit=="nN04")
            .All(u=>u.maxHp==120&&u.summonLeft==20&&u.noCorpse&&u.noBounty),
            "The Queen chamber spawns four 120-HP, 20-second spiders");
        for(int i=0;i<15;i++)queen.QueueNerub(0,Vector2.zero,16);
        chamber.mana=20;chamber.spellTimers.Clear();queen.TickFinalBuilding(chamber);
        queen.FlushFinalBirths();
        check(queen.NerubBroodCount(0)==20,"The extra spider cannot bypass the brood cap");
        var toxin=new HumanMatch(catalog,100000,playerAspect:-1,botCatalog:human,alliedCatalogs:new[]{catalog}){
            PlayerVersusPlayer=true
        };
        toxin.Aspects[2]=1;
        Unit SpawnFighter(float x,int owner=1){
            var u=toxin.Spawn(owner,toxin.Kind(owner==1?"h000":"hNV1"),Vector2.right*x);
            u.armor=u.spellResist=0;u.onRoad=true;
            return u;
        }
        var victim=SpawnFighter(0);
        var immune=SpawnFighter(.3f);
        immune.spellResist=1;
        var ally=SpawnFighter(.2f,0);
        var first=SpawnFighter(1);
        var second=SpawnFighter(2);
        var third=SpawnFighter(3);
        toxin.ApplyEffect(victim,NerubLongVenom,2,23);
        toxin.ApplyEffect(victim,NerubSlowAttacks,2,24);
        toxin.TickEffects(victim,1);
        toxin.DamageUnit(victim,100000,2,"chaos",true,true);
        var venom=first.effects.SingleOrDefault(e=>e.id==NerubLongVenom);
        var weakened=first.effects.SingleOrDefault(e=>e.id==NerubSlowAttacks);
        check(venom!=null&&weakened!=null&&Mathf.Abs(F(venom.config,"dps")-18.75f)<.001f&&
            Mathf.Abs(venom.left-14)<.001f&&Mathf.Abs(weakened.left-3)<.001f&&
            Mathf.Abs(weakened.haste+.25f)<.001f,"Neurotoxin honors the third owner, carries 14s venom and 3s weakening with no second amplification");
        toxin.DamageUnit(first,100000,2,"chaos",true,true);
        check(second.effects.Any(e=>e.id==NerubSlowAttacks&&F(e.config,"aspect_hops")==2),
            "Neurotoxin transfers a second time after bypassing an immune target and a teammate");
        toxin.DamageUnit(second,100000,2,"chaos",true,true);
        check(!third.effects.Any()&&!immune.effects.Any()&&!ally.effects.Any()&&toxin.NerubTransfers==4,
            "The two-jump limit applies independently to each of the two poisons");
    }

    internal static void CheckNerubPoisons(JObject catalog,JObject human,Action<bool,string> check){
        HumanMatch New()=>new HumanMatch(catalog,100000,botCatalog:human){PlayerVersusPlayer=true};
        Unit SpawnAt(HumanMatch match,int side,string code,float x){
            var unit=match.Spawn(side,match.Kind(code),Vector2.right*x);
            unit.onRoad=true;
            return unit;
        }
        foreach(string fighter in new[]{"hNW1","hNW2","hNA1","hNA2"}){
            var game=New();
            var caster=SpawnAt(game,0,fighter,0);
            var infantry=SpawnAt(game,1,"h000",2);
            var flyer=SpawnAt(game,1,"h015",8);
            flyer.spellResist=1;
            game.TickUnit(caster,.05f);
            game.TickUnit(caster,1f);
            check(!game.Flying(flyer)&&game.Rooted(flyer)&&!game.Rooted(infantry),
                "Autocast grounds the farther magic-immune flyer before the nearby soldier / "+fighter);
        }
        var world=New();
        var weaver=SpawnAt(world,0,"hNW2",0);
        var victim=SpawnAt(world,1,"h000",5);
        victim.maxHp=victim.hp=10000;
        void Fire(Unit source,Unit target){
            world.BeginAttack(source,world.WeaponFor(source,target),target.id);
            world.Release(source);
            world.TickShots(1);
        }
        Fire(weaver,victim);
        bool firstClear=!world.Disabled(victim);
        Fire(weaver,victim);
        check(firstClear&&world.Disabled(victim)&&Mathf.Abs(victim.effects.Single(e=>e.id==NerubParalysis).left-.7f)<.001f,
            "Only the second launched shot paralyzes for 0.7 seconds");
        world.TickEffects(victim,1);
        Fire(weaver,victim);Fire(weaver,victim);
        check(!world.Disabled(victim),"Consecutive Weavers cannot lock the same target during its 10s protection");
        world.Elapsed=11;
        Fire(weaver,victim);Fire(weaver,victim);
        check(world.Disabled(victim),"Paralysis works again after the protected interval");

        world=New();
        var blade=SpawnAt(world,0,"hNA2",0);
        victim=SpawnAt(world,1,"h000",2);
        victim.maxHp=victim.hp=10000;victim.armor=0;
        world.Lines[victim.kind].armorType="normal";
        float start=victim.hp;
        Fire(blade,victim);
        check(Mathf.Abs(start-victim.hp-131)<.01f&&Mathf.Abs(world.AttackSpeed(victim)-.75f)<.01f&&world.Stat(blade,"armor")==5,
            "Blade ambushes an unmarked fighter, gets five armor and applies its attack-speed poison");
        start=victim.hp;
        Fire(blade,victim);
        check(Mathf.Abs(start-victim.hp-86)<.01f,"Ambush bonus cannot trigger again before its cooldown");
        world.TickEffects(blade,4);
        check(world.Stat(blade,"armor")==0,"Ambush armor expires after four seconds");
        world.TickEffects(victim,4);
        check(Mathf.Abs(world.AttackSpeed(victim)-1)<.01f,"Attack-speed poison expires after four seconds");

        world=New();
        var spitter=SpawnAt(world,0,"hNP2",0);
        victim=SpawnAt(world,1,"h000",4);
        victim.maxHp=victim.hp=10000;
        world.Lines[victim.kind].armorType="normal";
        Fire(spitter,victim);
        start=victim.hp;
        world.DamageUnit(spitter,10000,1,"chaos",false,true);
        world.TickEffects(victim,15);
        check(Mathf.Abs(start-victim.hp-225)<.02f&&!victim.effects.Any(e=>e.id==NerubLongVenom),
            "Long venom deals 15 damage for all 15 seconds after the shooter dies");

        world=New();
        var artillery=SpawnAt(world,0,NerubSiegeBuilding,100);
        var building=new Hut{id=80000,team=1,kind=world.Kind("h000"),paid=true,paused=true,
            position=Vector2.right*119,hp=1000,maxHp=1000};
        world.Huts.Add(building);
        world.BeginAttack(artillery,world.WeaponFor(artillery,null,true),world.HutTarget(building));
        world.Release(artillery);world.TickShots(1);
        check(building.nerubCorrosionUntil==6&&world.RestoreHutHealth(building,20)==10,
            "Direct siege hit halves building health recovery for six seconds");
        start=building.hp;
        world.DamageUnit(artillery,10000,1,"chaos",false,true);
        world.Step(6);
        check(Mathf.Abs(start-building.hp-48)<.03f&&building.nerubCorrosionUntil==0,
            "Corrosion ticks for 48 damage on a paused building after the attacker dies");

        world=New();
        int devour=world.Kind(NerubDevourBuilding);
        check(world.Lines[devour].interval==34&&world.Lines[world.Kind("hNV2")].upgrades.SequenceEqual(new[]{"hNV3",NerubDevourBuilding}),
            "Devourer is a 380-gold alternative upgrade from the Broodguard");
        var carrier=SpawnAt(world,0,NerubDevourBuilding,0);
        victim=SpawnAt(world,1,"h000",2);
        Fire(carrier,victim);
        float capturedHp=victim.hp;
        check(world.Hidden(victim)&&capturedHp>0&&world.nerubMeals.Count==1,"The Devourer swallows a live smaller fighter");
        var replica=New();
        var replication=new PcServerReplica(replica,0,(_,actor)=>Array.FindIndex(replica.Lines,line=>line.unit==actor));
        replication.Apply(BattleSnapshot.Capture(world,0,_=>true,_=>false));
        check(replica.Units.Any(u=>u.id==victim.id&&replica.Hidden(u)),"The multiplayer replica hides the swallowed victim");
        world.DamageUnit(carrier,10000,1,"chaos",false,true);
        world.ResolveNerubDevours();
        check(!world.Hidden(victim)&&victim.hp==capturedHp,"Killing the carrier releases the same fighter with the same health");
        world=New();
        carrier=SpawnAt(world,0,NerubDevourBuilding,0);
        victim=SpawnAt(world,1,"h000",2);
        Fire(carrier,victim);
        world.Elapsed=9.999f;
        world.ResolveNerubDevours();
        check(victim.hp>0&&victim.nerubSwallowed,"Digestion keeps the victim alive for the full ten seconds");
        world.Elapsed=10;
        world.ResolveNerubDevours();
        check(victim.hp<=0&&!victim.nerubSwallowed,"An undisturbed Devourer digests the captive after ten seconds");
    }
    internal static void CheckNerubRemake(JObject catalog,JObject human,Action<bool,string> check){
        // Model an existing server catalog with the earlier list of rows.
        var oldCatalog=(JObject)catalog.DeepClone();
        ((JArray)oldCatalog["lines"]).First(row=>(string)row["building"]==NerubSiegeBuilding).Remove();
        HumanMatch New()=>new HumanMatch(oldCatalog,100000,botCatalog:human){PlayerVersusPlayer=true};
        Unit Actor(HumanMatch m,int side,string code,Vector2 point){
            var actor=m.Spawn(side,m.Kind(code),point);
            actor.onRoad=true;
            return actor;
        }
        var world=New();
        int siege=world.Kind(NerubSiegeBuilding);
        check(siege>=0&&world.BaseKinds.Contains(siege)&&world.Lines[siege].cost==260&&world.Lines[siege].interval==28,
            "Old server catalog gains the sixth base producer at 260 gold and 28 seconds");
        var allied=new HumanMatch(human,100000,botCatalog:human,alliedCatalogs:new[]{oldCatalog});
        check(allied.BaseBuildingKinds(2).Contains(allied.Kind(NerubSiegeBuilding))&&
            !allied.BaseKinds.Contains(allied.Kind(NerubSiegeBuilding)),"Party ownership includes the new branch only for the Nerubian player");
        check(world.Lines[world.Kind("hNS1")].damage==38&&world.Lines[world.Kind("hNS2")].interval==32&&
            world.Lines[world.Kind("hNS2")].cost==160,"Both early cocoon tiers have the revised stats and price");
        int shrine=world.Kind("hNS1"),priest=world.Kind("hNS2"),queen=world.Kind("hNO1"),tomb=world.Kind("hNL1");
        check(world.TryBuild(0,shrine,17,14,out _),"Build the basic shrine using a normal order");
        var producer=world.Huts.Last();
        producer.paid=true;producer.hp=producer.maxHp;producer.spent=180;
        check(world.Upgrade(0,producer.id,priest,out _)&&producer.spent==340&&world.Interval(producer)==32,
            "Priest upgrade consumes the new price and resets production");
        world.Wood[0]=374;
        check(!world.Upgrade(0,producer.id,queen,out _),"Matriarch upgrade rejects 374 wood");
        world.Wood[0]=375;
        check(world.Upgrade(0,producer.id,queen,out _)&&producer.spent==620&&producer.spawnLeft==46&&
            world.LegendaryUsed(0)==1,"Matriarch upgrade takes 620 cumulative gold, 375 wood, 46s and a slot");
        world.Wood[0]=1000;
        check(world.Lines[tomb].cost==550&&world.Lines[tomb].woodCost==1000&&world.PurchaseError(0,tomb).Contains("легендар"),
            "Tomb uses its new price and competes for the same slot");

#if CF_AUTHORITY_QA
        var server=new DedicatedBattle(oldCatalog,human,500,false,false);
        var plot=Plot(0,17,14);
        var command=new JObject{["kind"]="build",["raw"]=NerubSiegeBuilding,["point"]=new JArray(plot.x,0,plot.y)};
        check((bool)server.Command(0,command)["ok"],"Dedicated battle accepts the siege order with a pre-remake catalog");
        var snapshot=server.Snapshot(0);
        check(snapshot["huts"].Any(h=>(string)h["line_raw"]==NerubSiegeBuilding),"Dedicated snapshot includes the siege building code");
        var replica=New();
        var projector=new PcServerReplica(replica,0,(team,actor)=>Array.FindIndex(replica.Lines,line=>line.unit==actor));
        projector.Apply(snapshot);
        check(projector.UnknownBuildings==0&&replica.Huts.Any(h=>replica.Lines[h.kind].building==NerubSiegeBuilding),
            "Network replica displays the new building from the authoritative snapshot");
#endif

        world=New();
        var artillery=Actor(world,0,NerubSiegeBuilding,new Vector2(102,0));
        var enemy=Actor(world,1,"h000",artillery.position+Vector2.right*3);
        var building=new Hut{id=80000,team=1,kind=world.Kind("h000"),paid=true,started=true,
            position=artillery.position+Vector2.right*18,hp=1000,maxHp=1000};
        world.Huts.Add(building);
        world.TickUnit(artillery,.05f);
        check(artillery.attackTarget==world.HutTarget(building),"Siege weapon prefers a producer in range over a closer enemy fighter");
        world.Release(artillery);world.TickShots(3);
        check(building.hp<910&&enemy.hp==enemy.maxHp,"Siege shot damages the building with no splash");

        world=New();
        var ruler=Actor(world,0,"hNO1",world.BattleCastlePosition(1)-Vector2.right*9);
        world.TickUnit(ruler,.05f);
        float castleHp=world.CastleHp[1];
        world.Release(ruler);world.TickShots(3);
        check(world.Lines[ruler.kind].weapons[0].attack=="chaos"&&
            Mathf.Abs(castleHp-world.CastleHp[1]-92.3077f)<.003f,"Matriarch projectile inflicts 92.31 damage on the +5 castle");
        var poison=Actor(world,0,"hNP2",Vector2.zero);
        artillery=Actor(world,0,NerubSiegeBuilding,Vector2.zero);
        var air=Actor(world,1,"h015",Vector2.right*4);
        var ground=Actor(world,1,"h000",Vector2.right*5);
        check(world.WeaponFor(poison,air)==null&&world.WeaponFor(poison,ground).range==475f/30&&
            world.WeaponFor(artillery,air)==null,"Ground specialists cannot acquire a flyer");
        var net=Actor(world,0,"hNW2",Vector2.zero);
        check(world.CastNerubNet(net,world.Abilities["AUW2"])&&!world.Flying(air)&&world.WeaponFor(poison,air)!=null,
            "Grounded flyers become valid targets while the net is active");
        world.BeginAttack(poison,world.WeaponFor(poison,air),air.id);world.Release(poison);
        air.effects.Clear();float flyerHp=air.hp;world.TickShots(3);
        check(air.hp==flyerHp&&world.Flying(air),"A flyer that regains flight before impact escapes the ground-only shot");
        var nearbyGround=Actor(world,1,"h000",Vector2.right*7);
        poison.nerubScatterHits=2;
        world.NerubAfterWeapon(poison,null,ground,1);
        check(!air.effects.Any(e=>e.group=="nerub_venom")&&nearbyGround.effects.Any(e=>e.group=="nerub_venom"),
            "Acid scatter still poisons nearby ground units and skips the closer airborne unit");

        world=New();
        var hunter=Actor(world,0,"hNA1",Vector2.zero);
        var close=Actor(world,1,"h000",Vector2.right*2);
        var rooted=Actor(world,1,"h000",Vector2.right*5);
        rooted.effects.Add(new Effect{root=true,left=5});
        world.TickUnit(hunter,.05f);
        check(hunter.combatTarget==close.id,"Hunter keeps the nearby threat when a distant fighter is rooted");
        check(hunter.maxHp==520&&hunter.armor==4&&
            !hunter.abilities.Contains("AUE1")&&hunter.abilities.Contains("AUW1"),
            "Hunter has 520 health and four armor with reliable ambush and its anti-air net");
        float before=hunter.hp;
        world.DamageUnit(hunter,100,1,"pierce",false);
        float unguarded=before-hunter.hp;
        world.NerubAfterWeapon(hunter,null,close,1);
        before=hunter.hp;
        world.DamageUnit(hunter,100,1,"pierce",false);
        check(world.Stat(hunter,"armor")==4&&before-hunter.hp<unguarded,
            "Basic ambush gives four armor and reduces actual incoming weapon damage");
        var broodBuilding=new Hut{id=80000,kind=world.Kind("hNB1"),position=Vector2.left*30,team=0,mana=20,paid=true};
        world.TickFinalBuilding(broodBuilding);world.FlushFinalBirths();
        var spider=world.Units.First(u=>world.Lines[u.kind].unit=="nN04");
        check(world.NerubBroodCount(0)==3&&!world.CanLeaveCorpse(spider)&&world.CanLeaveCorpse(hunter),
            "Chamber still spawns three temporary spiderlings, and ordinary Nerubians still leave corpses");
        var tombBuilding=new Hut{id=80001,kind=world.Kind("hNL1"),position=Vector2.left*30,team=0,mana=24,paid=true};
        world.TickFinalBuilding(tombBuilding);
        check(world.Pulses.Any(p=>p.fx=="nerub-area"&&p.radius==250f/30&&p.position.x>0)&&
            close.effects.Any(e=>e.id=="AUPs"),"Tomb strikes the enemy cluster and displays the actual 250-unit area");

        var regression=ProbeNerubBalance(catalog,human);
        check((bool)regression["net"]["root"]&&!(bool)regression["net"]["flyingAfter"],"Net still roots and grounds the flyer");
        check(new[]{"hNT1","hNT2"}.All(id=>(int)regression[id]["distinctTargets"]==2&&(bool)regression[id]["poisonOnBoth"]),
            "Both tower ranks still fire two poisoned shots");
        var toxin=regression["toxin"];
        check(Mathf.Abs((float)toxin[0]["poisonDamage"]-11.25f)<.01f&&
            Mathf.Abs((float)toxin[1]["poisonDamage"]-11.25f)<.01f,"Extra party slot gets the full Neurotoxin tick");
    }
    internal static JObject ProbeNerubBalance(JObject catalog,JObject human){
        HumanMatch Make(int aspect=-1,bool party=false)=>new HumanMatch((JObject)catalog.DeepClone(),
            startGold:100000,playerAspect:aspect,botCatalog:(JObject)human.DeepClone(),
            alliedCatalogs:party?new[]{(JObject)catalog.DeepClone()}:null);
        var world=Make();
        var point=new Vector2(-80,0);
        Unit Actor(int owner,string producer,Vector2 offset){
            var unit=world.Spawn(owner,world.Kind(producer),point+offset);
            unit.onRoad=true;
            return unit;
        }
        Unit Neutral(int owner,Vector2 offset){
            var unit=Actor(owner,"h000",offset);
            unit.hp=unit.maxHp=10000;unit.armor=0;
            world.Lines[unit.kind].armorType="normal";
            return unit;
        }
        Hut Tower(string code){
            var tower=new Hut{id=80000,team=0,kind=world.Kind(code),position=point,paid=true,started=true,
                hp=1000,maxHp=1000,strikeLeft=-1};
            world.Huts.Add(tower);
            return tower;
        }
        var proof=new JObject();
        var ground=Actor(1,"h000",Vector2.right*3);
        var air=Actor(1,"h015",Vector2.right*10);
        var net=Actor(0,"hNW2",Vector2.zero);
        bool flyingBefore=world.Flying(air);
        bool cast=world.CastNerubNet(net,world.Abilities["AUW2"]);
        proof["net"]=new JObject{["cast"]=cast,["flyingBefore"]=flyingBefore,["flyingAfter"]=world.Flying(air),
            ["root"]=world.Rooted(air),["groundTargetUnaffected"]=!world.Rooted(ground)};
        foreach(var code in new[]{"hNT1","hNT2"}){
            world=Make();
            var tower=Tower(code);
            var first=Neutral(1,Vector2.right*6);
            var second=Neutral(1,Vector2.right*8);
            world.TickBuilding(tower,.05f);world.TickBuilding(tower,1);
            var weapon=world.Lines[tower.kind].buildingWeapons[0];
            var damage=world.Shots.OrderByDescending(s=>s.damage).Select(s=>s.damage).ToArray();
            var targets=world.Shots.Select(s=>s.target).Distinct().Count();
            world.TickShots(2);
            proof[code]=new JObject{["distinctTargets"]=targets,["damage"]=new JArray(damage),["cooldown"]=weapon.cooldown,
                ["poisonOnBoth"]=first.effects.Any(e=>e.group=="nerub_venom")&&second.effects.Any(e=>e.group=="nerub_venom")};
        }
        var aspects=new JArray();
        foreach(int owner in new[]{0,2}){
            world=Make(party:owner==2);
            world.Aspects[owner]=1;
            var enemy=Neutral(1,Vector2.right*6);
            world.ApplyEffect(enemy,"AUN5",owner,128);
            world.TickEffects(enemy,1);
            aspects.Add(new JObject{["owner"]=owner,["poisonDamage"]=enemy.maxHp-enemy.hp});
        }
        proof["toxin"]=aspects;
        world=Make();
        var boss=Actor(0,"hNO1",Vector2.zero);
        var matriarch=world.Lines[boss.kind];
        var shell=matriarch.weapons[0];
        float before=world.CastleHp[1];
        world.ResolveAttack(boss.id,boss.team,-1,shell.damage,shell,0,true);
        proof["matriarch"]=new JObject{["weapon"]=shell.attack,["attackHitCastle"]=before-world.CastleHp[1],
            ["castleArmor"]=world.CastleArmor,["castleArmorType"]=world.CastleArmorType};
        return proof;
    }

    internal void CheckCentaurRevision(HumanMatch legacy,Action<bool,string> check){
        foreach(var (raw,step,seconds) in new[]{("c014",230,37.75f),("c005",255,27.75f),
            ("c015",300,42.75f),("c006",280,29f),("c016",320,45f)}){
            var line=Lines[Kind(raw)];
            check(line.cost==step&&Mathf.Abs(line.interval-seconds)<.001f,
                raw+" uses updated investment and the normal production formula");
        }
        var wagon=Lines[Kind("c009")];var totem=Lines[Kind("c00B")];var ancestor=Lines[Kind("c01B")];
        check(wagon.cost==300&&wagon.woodCost==420&&totem.cost==350&&totem.woodCost==450&&
            ancestor.cost==360&&ancestor.woodCost==1000&&ancestor.slots==1,
            "Both support chains use the updated gold and wood prices and the legendary totem still occupies one slot");

        var point=new Vector2(-60,0);
        Unit Fighter(string raw,int team,Vector2 position)=>Spawn(team,Array.FindIndex(Lines,l=>l.unit==raw),position);
        var ranger=Fighter("cU14",0,point);
        var flyer=Fighter("h016",1,point+Vector2.right*8);
        flyer.hp=flyer.maxHp=3000;
        BeginAttack(ranger,Lines[ranger.kind].weapons[0],flyer.id);
        Release(ranger);
        bool airborneBeforeImpact=Flying(flyer);
        var bolt=Shots.Single(shot=>shot.sourceId==ranger.id);
        TickShots(bolt.duration+.03f);
        check(airborneBeforeImpact&&!Flying(flyer)&&Rooted(flyer)&&
            flyer.effects.Any(e=>e.id==CentaurSeniorNet&&e.left==4.5f)&&ranger.spellTimers[CentaurSeniorHarpoon]==6.5f,
            "Senior harpoon grounds for 4.5 s with a 6.5 s cooldown after a real projectile impact");
        TickEffects(flyer,4.49f);
        bool stillRooted=Rooted(flyer);
        TickEffects(flyer,.02f);
        check(stillRooted&&Flying(flyer)&&!Rooted(flyer),"Senior harpoon restores flight and movement after its full duration");

        var drum=Fighter("cU16",0,point);
        var patient=Fighter("cU01",0,point+Vector2.left*17);patient.hp=100;
        var distant=Fighter("cU01",0,point+Vector2.left*19);distant.hp=100;
        TickCentaurCombat();
        check(patient.hp==170&&distant.hp==100&&Lines[Kind("c006")].weapons[0].damage==44&&Lines[drum.kind].weapons[0].damage==88,
            "Senior drummer heals out to 540, and both weapon ranks use the revised damage");

        Units.Clear();
        var target=Fighter("hfoo",1,point+Vector2.right*25);
        Hut Building(string raw)=>new Hut{kind=Kind(raw),team=0,hp=1000,paid=true,position=point,strikeLeft=-1,mana=45};
        var tower=Building("c008");var longTower=Building("c018");
        TickBuilding(tower,.05f);TickBuilding(longTower,.05f);
        check(tower.pendingWeapon==null&&longTower.attackTarget==target.id&&longTower.pendingWeapon?.range==26,
            "Only the upgraded watchtower can acquire an enemy at distance 750");
        TickBuilding(longTower,1f);
        var arrow=Shots.Last();
        float health=target.hp;
        TickShots(arrow.duration+.03f);
        check(target.hp<health,"The longer-range tower shot reaches and damages the target");

        target.position=point+Vector2.right*7;
        Huts.Add(Building("c00B"));Huts.Add(Building("c00B"));
        TickCentaur(.25f);
        check(target.effects.Count(e=>e.id=="CT16")==1&&Mathf.Abs(AttackSpeed(target)-.9f)<.001f&&
            target.effects.Any(e=>e.id=="CT16"&&e.speed==-.25f),"Overlapping normal sand fields reduce attack speed by 10% once");
        Huts.Add(Building("c01B"));health=target.hp;
        TickCentaur(.25f);
        check(target.hp<health&&target.effects.Count(e=>e.group=="centaur_quicksand")==1&&
            target.effects.Any(e=>e.id=="CT17"&&e.speed==-.4f)&&Mathf.Abs(AttackSpeed(target)-.9f)<.001f,
            "Legendary sand adds damage and keeps its stronger movement slow without stacking attack penalties");
        check(legacy.Lines[legacy.Kind("c018")].buildingWeapons[0].range==23&&legacy.Abilities[CentaurSeniorHarpoon]==null&&
            legacy.Abilities["CT24"]["senior_range"]==null&&legacy.Abilities["CT16"]["haste"]==null,
            "Legacy Epochal retains its historical tower and spell profiles");
    }

    JArray TierWeapons(Weapon[] weapons)=>new JArray(weapons.Select(w=>new JObject{
        ["type"]=w.type,["attack"]=w.attack,["damage"]=w.damage,["cooldown"]=w.cooldown,["range"]=w.range*30,
        ["air"]=w.air,["ground"]=w.ground,["structure"]=w.structure,
        ["splash"]=Mathf.Max(w.full,w.half,w.quarter)*30,["vsMedium"]=Multiplier(w.attack,"medium"),["vsFortified"]=Multiplier(w.attack,"fortified"),
        ["multipliers"]=new JObject(new[]{"light","medium","heavy","fortified","normal","hero","divine","unarmored"}.Select(type=>new JProperty(type,Multiplier(w.attack,type))))
    }));

    internal JArray ExportTierBuildings(){
        return new JArray(Enumerable.Range(0,Lines.Length).Where(i=>PlayerHasLine(i)).Select(i=>{
            var line=Lines[i];
            var abilities=line.abilities.Concat(Strings(line.stats["abilities"])).Distinct().Select(id=>Abilities[id]).Where(x=>x!=null);
            return new JObject{
                ["building"]=line.building,["name"]=line.name,["unit"]=line.unit,["unitName"]=line.unitName,
                ["base"]=BaseKinds.Contains(i),["upgrades"]=new JArray(line.upgrades),["category"]=line.category,
                ["gold"]=line.cost,["wood"]=line.woodCost,["slots"]=line.slots,["buildingHp"]=F(line.buildingStats,"hp"),
                ["hp"]=line.hp,["armor"]=line.armor,["armorType"]=line.armorType,["speed"]=line.speed*30,
                ["airborne"]=UnitConfig035(i).flying,["mana"]=F(line.stats,"max_mana"),["manaRegen"]=F(line.stats,"mana_regen"),["hpRegen"]=F(line.stats,"hp_regen"),["income"]=line.incomeRate,
                ["roster"]=new JArray(line.production.Length==0&&line.Producer?new[]{line.unit}:line.production),
                ["perWave"]=line.Producer?WaveSlots(new Hut{kind=i}):0,
                ["weapons"]=TierWeapons(line.weapons),["buildingWeapons"]=TierWeapons(line.buildingWeapons),
                ["abilities"]=new JArray(abilities.Select(a=>new JObject{
                    ["id"]=(string)a["id"],["name"]=(string)a["name"],["kind"]=(string)a["kind"],
                    ["manaCost"]=F(a,"mana"),["cooldown"]=F(a,"cd"),
                    ["description"]=(string)a["description"]
                }))
            };
        }));
    }

    internal JObject ProbeCatapult(string raw){
        int kind=Kind(raw);
        var point=new Vector2(-55,0);
        int enemy=Enumerable.Range(0,Lines.Length).First(i=>teamBuildings[1].Contains(Lines[i].building)&&Lines[i].unit=="hfoo");
        int flyer=Enumerable.Range(0,Lines.Length).First(i=>teamBuildings[1].Contains(Lines[i].building)&&UnitConfig035(i).flying);
        Unit SpawnTarget(int team,int line,Vector2 at){
            var unit=Spawn(team,line,at);
            unit.hp=unit.maxHp=2500;
            unit.armor=0;
            return unit;
        }
        void Fire(Unit source,int target,bool split){
            var weapon=Lines[source.kind].weapons.First(w=>target>=0?w.ground:w.structure);
            BeginAttack(source,weapon,target);
            Release(source);
            var shell=Shots.Last(s=>s.sourceId==source.id&&s.chaosSpell!="hand-shard");
            if(split){
                TickShots(shell.duration*.73f);
                TickShots(shell.duration*.28f);
            }else TickShots(shell.duration+.01f);
        }
        var artillery=Spawn(0,kind,point-Vector2.right*24);
        var victim=SpawnTarget(1,enemy,point);
        var group=SpawnTarget(1,enemy,point+Vector2.up*3);
        var air=SpawnTarget(1,flyer,point+Vector2.up*2);
        var ally=SpawnTarget(0,enemy,point+Vector2.down*3);
        Fire(artillery,victim.id,true);
        int fragments=Shots.Count(s=>s.chaosSpell=="hand-shard");
        BlackHandZones(0);
        float direct=victim.maxHp-victim.hp,groupImpact=group.maxHp-group.hp;
        bool poison=group.effects.Any(e=>e.id=="BHPs"),curse=victim.effects.Any(e=>e.id=="BHCr"&&e.WeaponDamageModifier<0);
        victim.position+=Vector2.right*20;
        BlackHandZones(1);
        float second=group.maxHp-group.hp-groupImpact;
        BlackHandZones(1);
        float third=group.maxHp-group.hp-groupImpact-second;
        BlackHandZones(1);
        float groupTotal=group.maxHp-group.hp;
        TickEffects(group,3);
        float poisonDamage=group.maxHp-group.hp-groupTotal;
        float retreat=victim.maxHp-victim.hp-direct;

        var castle=BattleCastlePosition(1);
        var attacker=Spawn(0,kind,castle-Vector2.right*20);
        float castleBefore=CastleHp[1];
        Fire(attacker,-1,false);
        float castleDamage=castleBefore-CastleHp[1];
        Wood[1]=10000;
        var plot=Enumerable.Range(0,768).Select(i=>(x:i%32,y:i/32)).First(p=>LegalCell(1,p.x,p.y));
        TryBuild(1,Kind("h001"),plot.x,plot.y,out _);
        var hut=Huts.Last();
        hut.paid=true;hut.hp=hut.maxHp;attacker.position=hut.position-Vector2.right*20;
        Fire(attacker,HutTarget(hut),false);
        return new JObject{
            ["unit"]=Lines[kind].unitName,["rawHit"]=Lines[kind].weapons[0].damage,
            ["directUnit"]=direct,["castle"]=castleDamage,["structure"]=hut.maxHp-hut.hp,
            ["groupOnImpact"]=groupImpact,["groupTotal"]=groupTotal,["secondTick"]=second,["thirdTick"]=third,
            ["poisonDamage"]=poisonDamage,["poison"]=poison,["curse"]=curse,["retreatedDamage"]=retreat,
            ["airDamage"]=air.maxHp-air.hp,["friendlyDamage"]=ally.maxHp-ally.hp,["fragments"]=fragments
        };
    }
}
}
