#if UNITY_EDITOR
using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace CastleFight {
public static class SpellFieldReview {
    const string Flag="CF.SpellField";
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/CastleFightMap.unity");
        SessionState.SetBool(Flag,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static async void Review(){
        if(!SessionState.GetBool(Flag,false)||!Application.isBatchMode)return;
        SessionState.EraseBool(Flag);
        try{
            var game=UnityEngine.Object.FindAnyObjectByType<PcGame>();
            game.enabled=false;
            await Task.Yield();await Task.Yield();
            await game.CompareSpells();
            Debug.Log("FIELD_COMPLETE");EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
public sealed partial class PcGame {
    internal async Task CompareSpells(){
        string run=Environment.GetEnvironmentVariable("CF_SPELL_RUN")??"before";
        var folder=Path.GetFullPath("../../work/RallyFix/field/"+run);
        Directory.CreateDirectory(folder);
        NativeAppearance.AddOptionalProfiles(File.ReadAllText("Assets/SourceAssets/Reforged/native-appearance-hd.json"));
        var cam=Camera.main;
        controls.enabled=false;
        terrain=controls.Terrain;
        visuals=new GameObject("Field shots");
        options.fogOfWar=false;
        JObject Data(int i)=>JObject.Parse(File.ReadAllText("../../work/UnityMultiplayer/catalogs/race-"+i+".json"));
        var film=new RenderTexture(1120,630,24){antiAliasing=2};
        var pixels=new Texture2D(1120,630,TextureFormat.RGB24,false);
        cam.targetTexture=film;cam.aspect=16f/9;
        var center=new Vector2(-101,0);
        var fx=HumanFxBatch();
        if(!fx.HasRaceSpells)throw new InvalidOperationException("Spell shader unavailable");
        var mesh=fx.GetComponent<MeshFilter>().sharedMesh;
        var seen=new System.Collections.Generic.HashSet<string>();
        var clips=new[]{"undead_cloud","undead_decay","undead_soul","undead_raise","undead_frost","undead_stomp","mech:blast","mech:chain","nerub-vat","human:fire","chaos:eruption","ultimate:blink-in","battle"};
        bool towers=run.StartsWith("tower",StringComparison.Ordinal);
        bool show=run.StartsWith("show",StringComparison.Ordinal);
        if(show)clips=new[]{"bH18","vitals","mixed","mech:blast","mech:grenade","undead_cloud","undead_decay","undead_soul","undead_raise","undead_frost","chaos:erase","chaos:fist-impact","nerub:plague","naga_quake","blackhand:judgment","pepe:PQua","final:APL1:effect","ultimate:rescue","human:fire","h00G","h09T","h03Q","h01O","h05L","h014","battle"};
        int[] races={17,2,6,5,7,6,11};
        if(towers){
            clips=new[]{"bH18","h00G","h09T","h03Q","h01O","h05L","h014"};
        }
        if(towers||show){
            var library=new GameObject("Raven review model");library.SetActive(false);
            await BlackHandBuildings.PreviewRaven(library.transform);
        }
        Time.captureFramerate=30;
        for(int i=0;i<clips.Length;i++){
            string key=clips[i];
            bool battle=key=="battle";
            int tower=show?i==0?0:i>=19&&i<=24?i-18:-1:towers?i:-1;
            bool fort=tower>=0, vitals=show&&i is 1 or 2;
            foreach(var model in units.Values)if(model)Destroy(model.gameObject);
            units.Clear();
            foreach(var model in huts.Values)if(model)Destroy(model.gameObject);
            huts.Clear();
            foreach(var item in rosterFlights.Values)FinishRosterNative(item,false);
            rosterFlights.Clear();
            match=new HumanMatch(Data(fort?races[tower]:battle?9:7),botCatalog:Data(0)){PlayerVersusPlayer=true};
            HumanMatch.Unit Actor(int team,string line,float x,float y){
                int kind=match.Kind(line);
                var unit=match.Spawn(team,kind,center+new Vector2(x,y));
                unit.hp=unit.maxHp=3600;
                unit.direction=team==0?Vector2.right:Vector2.left;
                return unit;
            }
            var victim=Actor(1,fort||show&&!battle?"h000":"h072",fort?7:battle?14:show?0:2,0);
            var caster=fort||vitals?victim:Actor(0,battle?"h04E":"h055",battle?-13:show?key=="undead_soul"?-8:-23:-7,0);
            if(fort){
                var pos=center+new Vector2(tower==1||tower==2?0:-6,0);
                var hut=new HumanMatch.Hut{id=610,team=0,kind=match.Kind(key),position=pos,started=true,paid=true,hp=1500,maxHp=1500};
                match.Huts.Add(hut);
                var prefab=tower==0?BlackHandBuildings.Model(18,0):AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GeneratedReforged/"+key+"-t0.prefab");
                if(!prefab)prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GeneratedPC/"+key+"-t0.prefab");
                var view=Instantiate(prefab,visuals.transform).GetComponent<PcModel>();
                view.transform.position=World(pos);view.gameObject.SetActive(true);view.Play("Stand");
                huts.Add(hut.id,view);
                victim.effects.Add(new HumanMatch.Effect{id="review",left=8,root=true,lifetime=8});
                if(tower==1||tower==2)victim.position=victim.previous=center+new Vector2(32,0);
            }else if(vitals){
                var actors=new[]{Actor(1,"h000",-5,0),victim,Actor(1,"h000",5,0)};
                foreach(var member in actors)member.direction=Vector2.up;
                var ids=new[]{"ANVL","BHW2","A0AW"};
                for(int n=0;n<3;n++)for(int j=0;j<3;j++)
                    if(key=="mixed"?n==1||n==j:n==j)actors[n].effects.Add(new HumanMatch.Effect{id=ids[j],lifetime=3,left=3});
            }else if(!show||battle)foreach(int lane in new[]{-1,1}){
                Actor(1,"h000",battle?11:1,lane*2.7f);
                if(battle)Actor(0,"h03X",-11,lane*2.7f);
            }
            controls.FocusWorld(World(center),battle?26:fort?tower is 1 or 2?17:19:show?vitals?13:15:19);
            int steps=fort?tower==0?117:60:battle?150:vitals?84:48;
            bool slow=false;
            var missiles=new System.Collections.Generic.HashSet<string>();
            float peak=0;int maximum=0;
            for(int k=0;k<steps;k++){
                if(battle||fort){
                    int ticks=(int)((k+1)*20/30)-(int)(k*20/30);
                    if(ticks>0)match.Step(.05f);
                }else {
                    if(k==0&&!vitals){
                        bool zone=key is "undead_cloud" or "undead_decay";
                        match.PulseAt(victim.position,zone?5.4f:3.4f,Color.green,"",zone?4:key is "undead_soul" or "undead_raise"?1.1f:1,key,key is "undead_soul" or "undead_frost"?victim.id:-1,caster);
                    }
                    match.Elapsed=k/30f;
                    foreach(var pulse in match.Pulses)pulse.age=match.Elapsed;
                    match.Pulses.RemoveAll(p=>p.age>=p.duration);
                }
                if(fort){
                    foreach(var shot in match.Shots)missiles.Add(match.RosterProjectile(shot)?.key??"none");
                    if(victim.effects.Any(effect=>effect.id=="BHSl"&&effect.left>0))slow=true;
                }
                float alpha=battle||fort?Mathf.Repeat((k+1)*2f/3,1):1;
                foreach(var u in match.Units){
                    if(!units.TryGetValue(u.id,out var model)){
                        string raw=match.Lines[u.kind].unit;
                        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GeneratedReforged/"+raw+"-t"+u.team+".prefab");
                        if(!prefab)throw new Exception("Missing "+raw);
                        model=Instantiate(prefab,visuals.transform).GetComponent<PcModel>();
                        model.gameObject.SetActive(true);units.Add(u.id,model);
                    }
                    if(vitals){
                        u.position.y=-3.6f+k*.089f;
                        u.previous=u.position;
                    }
                    model.transform.position=World(Vector2.Lerp(u.previous,u.position,alpha))+Vector3.up*match.Height(u);
                    model.Face(u.direction,true);
                    model.Play(vitals?"Walk":battle||fort?u.pose:"Stand",1,u.attackSerial);
                }
                Art036.rendered.Clear();hdStyledPulses.Clear();
                RenderAuthoredHumanFx(alpha);
                foreach(var pulse in match.Pulses)if(Art036.rendered.Contains(pulse.id))seen.Add(pulse.fx);
                await Task.Yield();
                if(k==5&&!battle&&!fort&&!vitals&&!seen.Contains(key))throw new Exception("No batch entry "+key);
                if(battle&&k==20&&(units[caster.id].mantle==null||units[victim.id].mantle==null))throw new Exception("Missing in battle");
                if(k%3==0){
                    var v=mesh.vertices;
                    var tri=mesh.triangles;
                    for(int j=0;j<v.Length;j++)v[j]=cam.WorldToViewportPoint(v[j]);
                    float sum=0;
                    for(int j=0;j<tri.Length;j+=3){
                        var a=v[tri[j]];var b=v[tri[j+1]]-a;var c=v[tri[j+2]]-a;
                        sum+=Mathf.Abs(b.x*c.y-c.x*b.y)*.5f;
                    }
                    peak=Mathf.Max(peak,sum);maximum=Math.Max(maximum,v.Length);
                }
                cam.Render();var prev=RenderTexture.active;RenderTexture.active=film;
                pixels.ReadPixels(new Rect(0,0,1120,630),0,0);pixels.Apply();RenderTexture.active=prev;
                File.WriteAllBytes(Path.Combine(folder,i+"-"+k.ToString("D3")+".jpg"),pixels.EncodeToJPG(94));
            }
            if(vitals&&maximum<92)throw new Exception("Missing status mesh");
            if(fort&&tower==0&&(!slow||!missiles.Contains("hand-raven")||!missiles.Contains("hand-raven-arrow")))throw new Exception("Raven proc missing");
            if(fort)Debug.Log("TOWER "+key+" shots "+string.Join(",",missiles)+" slow "+slow+" serial "+match.Huts[0].attackSerial);
            Debug.Log("FIELD "+key+" "+peak.ToString("F4",CultureInfo.InvariantCulture)+" "+maximum+" hp "+victim.hp+" moved "+(caster.position.x-center.x));
        }
        if(show){
            var keys=new[]{
                "blackhand:bash","blackhand:bell","blackhand:berserk","blackhand:bleed","blackhand:bolt",
                "blackhand:curse","blackhand:execute","blackhand:fire","blackhand:guard","blackhand:heal",
                "blackhand:invoke","blackhand:judgment","blackhand:pike","blackhand:poison","blackhand:raven",
                "blackhand:silence","blackhand:stone","blackhand:tithe","blackhand:tithe-hit","chaos:erase",
                "chaos:eruption","chaos:eruption:warn","chaos:fist","chaos:fist-impact","chaos:gift",
                "chaos:hex","chaos:mana-burn","chaos:roar","chaos:seal","chaos:stomp",
                "cleave","corrupted:A04O:target","corrupted:A04Q:caster","corrupted:A055:caster","corrupted:A057:target",
                "corrupted:A067:special","corrupted:A0AB:caster","corrupted:A0AD:special","corrupted:A0AF:special","corrupted:death_blast:effect",
                "corrupted:incinerate_blast:effect","corrupted:parasite:trigger","corrupted:prison:effect","corrupted:rot:effect","corrupted:wave:flight",
                "defend","elemental:A043:effect","elemental:A0CU:target","elemental:A0D5:target","elemental:A0DC:target",
                "elemental:A0DY:effect","elemental:earth:crush","elemental:elemental_bolt_hit:effect","elemental:elemental_enchant_caster:effect","elemental:elemental_enchant_target:effect",
                "elemental:elemental_link_heal:effect","elemental:elemental_rain_A0D0:effect","elemental:elemental_rain_A0D1:effect","elemental:elemental_rain_A0E3:effect","elemental:elemental_resonance:trigger",
                "elemental:elemental_storm:trigger","elemental:elemental_wind_blast:effect","elemental:forge:impact","elemental:fork:beam","elven:A000:target",
                "elven:A00Y:target","elven:A010:target","elven:A018:special","elven:A08U:target","elven:A0A8:target",
                "elven:arrow_stun","elven:critical","elven:elven_blood:trigger","elven:elven_resurrect:effect","elven:evade",
                "elven:healing_beam","elven:lightning_beam","elven:mana_burn","elven:resistance","elven:spell_shield",
                "elven:tower_impact","final:APGo:effect","final:APL1:effect","final:APM1:effect","final:APM2:effect",
                "heal","heal_direct","human:blast","human:deflect","human:fire",
                "human:holy","human:muster","human:prayer","human:reinforce","jade:combo",
                "legion:curse","legion:fire","legion:stone","legion:venom","mech:blast",
                "mech:chain","mech:cleanse","mech:grenade","mech:ignite","mech:mine",
                "mech:overheat","mech:ward","naga:spawn","naga:split","naga:ward",
                "naga_charm","naga_purge","naga_quake","naga_wave_impact","nature:astral",
                "nature:claw","nature:corrosion","nature:crush","nature:dispel","nature:dodge",
                "nature:ent","nature:feedback","nature:grove","nature:heal","nature:parasite",
                "nature:poison","nature:renew","nature:sleep","nature:spirit","nature:taunt",
                "nature:web","nerub:nurse","nerub:plague","night:A07A:buff","night:A07Q:buff",
                "night:A08A:buff","night:evade","night:faerie_beam","night:faerie_heal","night:mana_burn",
                "night:moonshine_ready:effect","night:night_grant_caster:effect","night:night_grant_target:effect","night:night_starfall_hit:effect","night:night_vengeance:trigger",
                "night:resistance","night:soul_absorb","night:soul_revenge","night:starfall:zone","night:stealth_open",
                "night:tower_impact","north:blizzard","north:claw","north:crush","north:freeze",
                "north:north_howl","north:north_nova","north:north_stomp","north:orb","north:rage",
                "north:shackle","orc:acid","orc:blessing","orc:critical","orc:fire",
                "orc:honor","orc:poison","orc:resist","orc:stasis","orc:steal",
                "orc:stomp","pepe-wc3:bloodlust","pepe-wc3:defend","pepe-wc3:heal","pepe-wc3:poison",
                "pepe-wc3:rifle_impact","pepe-wc3:slow","pepe-wc3:stomp","pepe-wc3:stun","pepe:PBll",
                "pepe:PBr1","pepe:PBr2","pepe:PEva","pepe:PGSh","pepe:PHe2",
                "pepe:PHea","pepe:PHr2","pepe:PHrn","pepe:PIn2","pepe:PInf",
                "pepe:PLil","pepe:PMr2","pepe:PMrk","pepe:PQua","pepe:PRes",
                "pepe:PRin","pepe:PSg1","pepe:PSg2","pepe:PShd","pepe:PSlm",
                "pepe:PTmp","pepe:PVn2","pepe:PVnm","pepe:reed-tower","resurrect",
                "resurrect_caster","steppe:break","steppe:charge","steppe:cleave","steppe:deep-sand",
                "steppe:demolish","steppe:guard","steppe:harpoon","steppe:heal","steppe:needles",
                "steppe:quicksand","steppe:sand","steppe:stomp","steppe:stunned","steppe:supplies",
                "steppe:thrust","steppe:veil","ultimate:blink-in","ultimate:blink-out","ultimate:rescue",
                "undead_cloud","undead_decay","undead_drain","undead_execute","undead_execute_block",
                "undead_frost","undead_raise","undead_soul","undead_stomp","undead_tower",
                "undead_turn","undead_wave",
            };
            int covered=0;
            foreach(string id in keys){
                match.Pulses.Clear();
                match.PulseAt(center,2.4f,Color.green,"",1,id,match.Units[0].id,match.Units[1]);
                match.Pulses[0].age=.24f;
                Art036.rendered.Clear();hdStyledPulses.Clear();
                RenderAuthoredHumanFx(1);
                if(Art036.rendered.Contains(match.Pulses[0].id))covered++;
                else Debug.Log("FIELD_MISS "+id);
                await Task.Yield();
            }
            Debug.Log("FIELD_AUDIT "+covered+"/"+keys.Length);
            if(covered!=keys.Length)throw new Exception("Unclaimed visual events");
        }
        cam.targetTexture=null;film.Release();Destroy(pixels);Destroy(film);
    }
}
}
#endif
