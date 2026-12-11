using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
// Projects Unity's authoritative snapshots into the existing PC renderer. This class
// does not advance the simulation or authorize starting a match by itself.
public sealed class PcServerReplica {
    readonly HumanMatch world;
    readonly int slot;
    readonly int[] owners;
    readonly Func<int,string,int> unitKind;
    sealed class ActorMotion {
        public readonly ProjectileMotion Samples=new ProjectileMotion();
        public Vector2 Last;
        public int Frame;
    }
    readonly Dictionary<int,ActorMotion> actorMotion=new Dictionary<int,ActorMotion>();
    readonly List<int> expiredMotion=new List<int>();
    readonly Dictionary<int,HumanMatch.Unit> previous=new Dictionary<int,HumanMatch.Unit>();
    readonly List<HumanMatch.Unit> nextUnits=new List<HumanMatch.Unit>();
    readonly List<HumanMatch.Hut> nextHuts=new List<HumanMatch.Hut>();
    int motionFrame;
    int lastFocusSound;
    // Keep visual events on the same presentation clock as the units and shots.
    // Moving wave fronts have no birth time on the wire, only a succession of poses.
    sealed class PulseTrack {
        public HumanMatch.Pulse pulse;
        public ProjectileMotion path;
        public float born,retire;
        public int frame;
    }
    readonly Dictionary<(int,string),PulseTrack> pulseTracks=new Dictionary<(int,string),PulseTrack>();
    readonly List<(int,string)> expiredPulses=new List<(int,string)>();
    float lastPulseStamp=float.NegativeInfinity;
    void Sound(HumanMatch.Pulse pulse){
        if(pulse.fx!=HumanMatch.PandaFocusFx||pulse.id<=lastFocusSound)return;
        lastFocusSound=pulse.id;
        if(pulse.age<.25f)BattleAudio.For(world)?.Spell(pulse.fx,pulse.position);
    }
    internal void PresentPulses(float time){
        world.Pulses.Clear();
        expiredPulses.Clear();
        foreach(var pair in pulseTracks){
            var track=pair.Value;
            if(time>=track.retire){expiredPulses.Add(pair.Key);continue;}
            if(time<track.born)continue;
            var p=track.pulse;
            if(track.path!=null){
                var pos=track.path.Sample(time).position;
                var originOffset=p.visualSourcePosition-p.position;
                p.position=new Vector2(pos.x,pos.z);
                p.visualSourcePosition=p.position+originOffset;
                p.radius=pos.y;
                p.age=0;
            }else p.age=time-track.born;
            world.Pulses.Add(p);
            Sound(p);
        }
        foreach(var key in expiredPulses)pulseTracks.Remove(key);
    }
    public int UnknownUnits { get; private set; }
    public int UnknownBuildings { get; private set; }
    public bool SupportsBuildingRepair { get; private set; }
    public bool SupportsRally {get;private set;}
    public bool SupportsBuildingAutocast { get; private set; }
    public bool SupportsUnitRepair { get; private set; }
    public PcServerReplica(HumanMatch world,int slot,Func<int,string,int> unitKind,int[] owners=null) {
        this.world=world??throw new ArgumentNullException(nameof(world));
        if(slot<0||slot>1)throw new ArgumentOutOfRangeException(nameof(slot));
        this.slot=slot;this.owners=owners;this.unitKind=unitKind??throw new ArgumentNullException(nameof(unitKind));
    }
    int Team(int serverTeam)=>owners==null?(serverTeam==slot?0:1):Array.IndexOf(owners,serverTeam);
    Vector2 Point(JToken token) {
        if(!(token is JArray a)||a.Count<3)throw new FormatException("Invalid position in server snapshot");
        float x=(float)a[0],z=(float)a[2];
        if(float.IsNaN(x)||float.IsInfinity(x)||float.IsNaN(z)||float.IsInfinity(z))throw new FormatException("Non-finite server position");
        return new Vector2(slot==1?-x:x,z);
    }
    static float Number(JToken value,float fallback=0)=>(float?)value??fallback;
    static float Part(JToken row,string key,int index,float fallback=0)=>row[key] is JArray a&&a.Count>index?Number(a[index],fallback):fallback;
    static string Pose(JToken row)=>row["a"] is JArray a&&a.Count>0?((string)a[0]??"Stand"):"Stand";
    static int Serial(JToken row)=>row["a"] is JArray a&&a.Count>3?((int?)a[3]??0):0;
    public Vector2 ActorPosition(int id,Vector2 fallback,float renderTime){
        if(!actorMotion.TryGetValue(id,out var track))return fallback;
        var point=track.Samples.Sample(renderTime).position;
        return new Vector2(point.x,point.z);
    }
    void RecordActor(int id,Vector2 position,float stamp){
        if(!actorMotion.TryGetValue(id,out var track)||stamp-track.Samples.LastTime>.6f||
            (track.Last-position).sqrMagnitude>16*16){
            actorMotion[id]=track=new ActorMotion();
        }
        track.Samples.Push(new Vector3(position.x,0,position.y),Quaternion.identity,stamp);
        track.Frame=motionFrame;
        track.Last=position;
    }
    public void Apply(JObject snapshot,bool recordMotion=false) {
        if(!(snapshot?["units"] is JArray actors)||!(snapshot["huts"] is JArray structures)||!(snapshot["banks"] is JArray banks)||banks.Count!=2||!(snapshot["castles"] is JArray castles)||castles.Count!=2)
            throw new FormatException("Incomplete server snapshot");
        if(actors.Count>4096||structures.Count>2048)throw new FormatException("Server snapshot exceeds entity limits");
        SupportsRally=(bool?)snapshot["building_rally"]==true;
        SupportsBuildingAutocast=(bool?)snapshot["building_autocast"]==true;
        float stamp=Number(snapshot["elapsed"]);
        var cue=snapshot["legend"] as JObject;
        int sender=(int?)cue?["owner"]??-1;
        var lastCue=world.Reveal;
        world.ReceiveLegend(cue,sender>=0&&sender<world.OwnerCount?Team(sender):-1);
        // The entire world is immutable between two frames of one authority pause.
        if(lastCue!=null&&world.Reveal==lastCue&&stamp==world.Elapsed&&(bool?)snapshot["over"]!=true)return;
        if(recordMotion)motionFrame++;
        nextUnits.Clear();nextHuts.Clear();previous.Clear();
        foreach(var actor in world.Units)previous[actor.id]=actor;
        int unknownUnits=0,unknownBuildings=0;
        foreach(JObject row in actors.OfType<JObject>()) {
            int team=(int?)row["t"]??-1;if(team<0||team>=world.OwnerCount)continue;int local=Team(team);if(local<0)continue;
            var point=Point(row["p"]);
            string pose=Pose(row);float yaw=Number(row["yaw"]);var direction=new Vector2(Mathf.Sin(yaw)*(slot==1?-1:1),Mathf.Cos(yaw));
            if((bool?)row["builder"]==true) {
                if(recordMotion)RecordActor(-1-local,point,stamp);
                var builder=world.Builders[local];builder.previous=builder.position;builder.position=point;builder.direction=direction;builder.pose=pose;builder.repairing=(bool?)row["repair"]??false;
                builder.repairBuilding=(int?)row["repair_building"]??-1;
                builder.repairUnit=(int?)row["repair_unit"]??-1;
                if(row["jobs"] is JArray jobs){builder.jobs.Clear();builder.jobs.AddRange(jobs.Values<int>());}
                if(local==0){SupportsBuildingRepair=row["repair_building"]!=null;SupportsUnitRepair=row["repair_unit"]!=null;}
                continue;
            }
            string raw=(string)row["r"]??"";
            int kind=row["line_raw"]?.Type==JTokenType.String?world.Kind((string)row["line_raw"]):-1;
            if(kind<0||world.Lines[kind].unit!=raw)kind=unitKind(local,raw);
            if(kind<0||kind>=world.Lines.Length){unknownUnits++;continue;}
            int id=(int?)row["id"]??0;if(id<=0)continue;
            if(recordMotion)RecordActor(id,point,stamp);
            // Keep the collections on a stable actor. A polymorph or ownership change gets a clean instance.
            previous.TryGetValue(id,out var old);
            float oldHealth=old?.hp??0;
            int oldSerial=old?.attackSerial??0;
            var unit=old!=null&&old.kind==kind&&old.team==local&&world.NetworkReplica?old:
                new HumanMatch.Unit{id=id,team=local,kind=kind};
            unit.previous=old?.position??point;unit.position=point;unit.direction=direction;
            unit.pose=pose;unit.attackSerial=Serial(row);unit.hp=Part(row,"hp",0);unit.maxHp=Part(row,"hp",1,1);
            unit.mana=Part(row,"m",0);unit.maxMana=Part(row,"m",1);unit.armor=Number(row["armor"]);unit.stun=Number(row["stun"]);
            unit.abilities.Clear();unit.auraIds.Clear();unit.abilityLevels.Clear();unit.effects.Clear();
            unit.pandaDebts.Clear();unit.spellTimers.Clear();unit.pandaSplit=unit.nightInvisible=false;
            unit.stasisLeft=unit.critChance=unit.spellResist=unit.evasion=0;unit.critMultiplier=1;
            if(row["spell_ui"]?["cooldowns"] is JObject cooldowns)
                foreach(var timer in cooldowns.Properties())if(Number(timer.Value)>0)unit.spellTimers[timer.Name]=Number(timer.Value);
            unit.nerubSwallowed=(bool?)row["swallowed"]==true;
            if(row["moon"] is JArray moon&&moon.Count>=3)
                world.MoonGuards[unit.id]=new HumanMatch.MoonGuard{shield=(float)moon[0],
                    echoAt=stamp-(float)moon[1],echoSerial=(int)moon[2]};
            else world.MoonGuards.Remove(id);
            if(row["abilities"] is JArray abilities)foreach(var ability in abilities)if(ability.Type==JTokenType.String)unit.abilities.Add((string)ability);
            if(row["auras"] is JArray auras)foreach(var aura in auras)if(aura.Type==JTokenType.String)unit.auraIds.Add((string)aura);
            if(row["state"] is JObject state){
                unit.pandaSplit=(bool?)state["panda_split"]??(bool?)state["pandaren_split"]??false;unit.nightInvisible=(bool?)state["invisible"]??false;
                unit.stasisLeft=Number(state["stasis"]);
                float stagger=Number(state["stagger"]);
                if(stagger>0)unit.pandaDebts.Add(new HumanMatch.PandaDebt{amount=stagger});
                unit.spellResist=Number(state["spell_resist"]);unit.critChance=Number(state["crit_chance"]);unit.critMultiplier=Number(state["crit_multiplier"],1);unit.evasion=Number(state["evasion"]);
                if(state["ability_levels"] is JObject levels)foreach(var level in levels.Properties())unit.abilityLevels[level.Name]=(int?)level.Value??1;
            }
            if(row["statuses"] is JArray statuses)foreach(var status in statuses.OfType<JObject>()){
                var cfg=(JObject)status.DeepClone();string code=(string)cfg["code"]??(string)cfg["id"]??"";
                if(world.Abilities[code] is JObject definition)foreach(var property in definition.Properties())if(cfg[property.Name]==null||cfg[property.Name].Type==JTokenType.Null)cfg[property.Name]=property.Value.DeepClone();
                var source=(int?)status["source_team"]??team;
                unit.effects.Add(new HumanMatch.Effect{
                    id=(string)status["id"]??code,group=(string)status["stack_group"]??code,left=Number(status["remaining"]),
                    lifetime=Number(status["lifetime"]),sourceTeam=source<0?-1:Team(source),power=Number(status["power"]),
                    armor=Number(status["armor"]),haste=Number(status["haste"]),speed=-Number(status["slow"]),
                    incoming=Number(status["incoming"]),root=(bool?)status["root"]??false,ground=(bool?)status["ground"]??false,config=cfg
                });
            }
            if(old!=null){
                var line=world.Lines[kind];
                if(oldHealth>0&&unit.hp<=0)BattleAudio.For(world)?.Death(line.unit,point);
                else if(unit.attackSerial!=oldSerial&&pose.StartsWith("Attack",StringComparison.OrdinalIgnoreCase)
                    &&line.weapons.Length>0&&line.weapons[0].type=="normal")BattleAudio.For(world)?.Contact(line.unit,null,false,point);
            }
            nextUnits.Add(unit);
        }
        foreach(JObject row in structures.OfType<JObject>()) {
            int team=(int?)row["team"]??-1;if(team<0||team>=world.OwnerCount)continue;int local=Team(team);if(local<0)continue;
            int kind=world.Kind((string)row["line_raw"]??"");
            if(kind<0){unknownBuildings++;continue;}int id=(int?)row["id"]??0;if(id<=0)continue;
            Vector2 p=Point(row["p"]);int x=Mathf.RoundToInt((p.x*30-(HumanMatch.SideOf(local)==0?-6080:2112))/128);float wy=p.y*30;int y=HumanMatch.BuildRow(wy,true);
            nextHuts.Add(new HumanMatch.Hut { rally=row["rally"] is JArray ? Point(row["rally"]) : (Vector2?)null,id=id,team=local,kind=kind,x=x,y=y,position=p,paid=(bool?)row["paid"]??true,started=(bool?)row["started"]??true,buildLeft=Number(row["build_left"]),spent=(int?)row["spent"]??0,baseCost=(int?)row["cost"]??0,hp=Part(row,"hp",0),maxHp=Part(row,"hp",1,1),mana=Part(row,"m",0),income=Number(row["income"]),spawnLeft=Number(row["timer"]),paused=(bool?)row["paused"]??false,attackPoseLeft=Pose(row)=="Attack"?1f:0f,attackSerial=Serial(row),nerubCorrosionUntil=stamp+Number(row["corrosion"]) });
        }
        if(world.MoonGuards.Count>0){
            var living=new HashSet<int>(nextUnits.Where(unit=>unit.hp>0).Select(unit=>unit.id));
            foreach(int id in world.MoonGuards.Keys.Where(id=>!living.Contains(id)).ToArray())world.MoonGuards.Remove(id);
        }
        world.Units.Clear();world.Units.AddRange(nextUnits);world.Huts.Clear();world.Huts.AddRange(nextHuts);
        for(int serverTeam=0;serverTeam<2;serverTeam++) {
            int local=owners!=null?serverTeam:Team(serverTeam);var bank=banks[serverTeam];world.Gold[local]=Number(bank["gold"]);world.Wood[local]=(int?)bank["wood"]??0;world.LegendaryLimit[local]=(int?)bank["limit"]??1;world.CastleHp[local]=Number(castles[serverTeam]?["hp"],HumanMatch.CastleMax);
            world.ReplicaCastleMax[local]=Number(castles[serverTeam]?["maxHp"],0);
            world.NetworkReservedGold[local]=(int?)bank["reserved_gold"]??0;world.NetworkReservedWood[local]=(int?)bank["reserved_wood"]??0;world.NetworkReservedSlots[local]=(int?)bank["reserved_slots"]??0;
            var bag=world.Inventories[local];bag.slots.Clear();if(bank["items"] is JArray items)foreach(JObject item in items.OfType<JObject>()){string id=(string)item["id"]??"";if(world.ItemCatalog[id]!=null)bag.slots.Add(new HumanMatch.ItemSlot {id=id,count=(int?)item["count"]??1,cooldown=Number(item["cooldown"])});}
            if(bank["stock"] is JObject stocks)foreach(var entry in stocks.Properties())if(bag.stocks.TryGetValue(entry.Name,out var stock)){stock.count=(int?)entry.Value["count"]??0;stock.next=Number(entry.Value["next"]);}
            bag.cooldowns.Clear();if(bank["item_cooldowns"] is JObject cooldowns)foreach(var entry in cooldowns.Properties())bag.cooldowns[entry.Name]=Number(entry.Value);
            if(snapshot["rescue"] is JArray rescue&&rescue.Count==2)world.RescueCharges[local]=(int?)rescue[serverTeam]??0;
            if(snapshot["rescue_cd"] is JArray cooldown&&cooldown.Count==2)world.RescueCooldown[local]=Number(cooldown[serverTeam]);
            if(snapshot["kills"] is JArray kills&&kills.Count==2)world.TeamKills[local]=(int?)kills[serverTeam]??0;
        }
        if(recordMotion){
            expiredMotion.Clear();
            foreach(var pair in actorMotion)if(pair.Value.Frame!=motionFrame)expiredMotion.Add(pair.Key);
            foreach(int id in expiredMotion)actorMotion.Remove(id);
        }
        world.Elapsed=stamp;UnknownUnits=unknownUnits;UnknownBuildings=unknownBuildings;
        if(!recordMotion||stamp<lastPulseStamp-.001f||stamp-lastPulseStamp>1f){
            pulseTracks.Clear();
            world.Pulses.Clear();
            if(stamp<lastPulseStamp-.001f)lastFocusSound=0;
        }
        lastPulseStamp=stamp;
        if(snapshot["pulses"] is JArray pulses){
            foreach(var entry in pulses){
                if(!(entry is JObject row)||!(row["color"] is JArray color)||color.Count<4)continue;
                var key=((int?)row["i"]??0,(string)row["fx"]);
                if(recordMotion&&pulseTracks.TryGetValue(key,out var existing)&&existing.path==null){
                    existing.frame=motionFrame;
                    existing.retire=existing.born+existing.pulse.duration;
                    continue;
                }
                var pulse=new HumanMatch.Pulse{
                    id=(int?)row["i"]??0,position=Point(row["p"]),radius=Number(row["r"]),
                    text=(string)row["txt"],fx=(string)row["fx"],age=Number(row["age"]),duration=Number(row["duration"]),
                    visualUnitId=(int?)row["unit"]??-1,visualSourceId=(int?)row["source"]??-1,
                    visualSourcePosition=row["origin"] is JArray ? Point(row["origin"]) : Vector2.zero,
                    visualStartHeight=row["origin"] is JArray origin?Number(origin[1]):0,
                    visualEndHeight=row["p"] is JArray end?Number(end[1]):0,
                    color=new Color(Number(color[0]),Number(color[1]),Number(color[2]),Number(color[3],1))
                };
                if(!recordMotion){world.Pulses.Add(pulse);Sound(pulse);continue;}
                if(!pulseTracks.TryGetValue(key,out var track)){
                    track=new PulseTrack{born=stamp-pulse.age};
                    if(pulse.fx is "naga-wave-front" or "undead_wave" or "north:orb" or "corrupted:wave:flight" or "jade-keg-flight")
                        track.path=new ProjectileMotion();
                    pulseTracks.Add(key,track);
                }
                track.frame=motionFrame;
                track.pulse=pulse;
                track.retire=stamp+pulse.duration-pulse.age;
                track.path?.Push(new Vector3(pulse.position.x,pulse.radius,pulse.position.y),Quaternion.identity,stamp);
            }
        }
        if(recordMotion)foreach(var track in pulseTracks.Values)
            if(track.frame!=motionFrame)track.retire=Mathf.Min(track.retire,stamp);
        if((bool?)snapshot["over"]==true){int winner=(int?)snapshot["winner"]??-1;world.Winner=winner<0||owners!=null?winner:Team(winner);}
    }
    public static JObject Command(string kind,JObject data=null) {var command=data==null?new JObject():(JObject)data.DeepClone();command["kind"]=kind;return new JObject { ["type"]="command",["command"]=command };}
    // Coordinates use the local west-side view; server_commands.gd mirrors X for slot 1.
    static JArray CommandPoint(Vector2 point) {
        if(float.IsNaN(point.x)||float.IsInfinity(point.x)||float.IsNaN(point.y)||float.IsInfinity(point.y)||Math.Abs(point.x)>6144f/30||Math.Abs(point.y)>2048f/30)
            throw new ArgumentOutOfRangeException(nameof(point));
        return new JArray(point.x,0,point.y);
    }
    public static JObject Move(Vector2 point,bool queued=false)=>Command("move",new JObject { ["point"]=CommandPoint(point),["queued"]=queued });
    public static JObject Build(string raw,Vector2 point,bool queued=false) {
        if(string.IsNullOrEmpty(raw))throw new ArgumentException("A building rawcode is required",nameof(raw));
        return Command("build",new JObject { ["raw"]=raw,["point"]=CommandPoint(point),["queued"]=queued });
    }
    public static JObject Rally(int id,Vector2 point)=>
        Command("rally",new JObject{["id"]=id,["point"]=CommandPoint(point)});
    public static JObject BuildingAutocast(int id,string spell,bool enabled)=>
        Command("building_autocast",new JObject{["id"]=id,["spell"]=spell,["enabled"]=enabled});
    public static JObject BuildingAction(string kind,int id,string raw=null) {
        if(kind is not ("pause" or "upgrade" or "sell" or "nuke" or "repair_building"))throw new ArgumentException("Unknown building action",nameof(kind));
        if(id<=0)throw new ArgumentOutOfRangeException(nameof(id));
        var data=new JObject { ["id"]=id };if(kind=="upgrade"){if(string.IsNullOrEmpty(raw))throw new ArgumentException("Upgrade rawcode is required",nameof(raw));data["raw"]=raw;}return Command(kind,data);
    }
    public static JObject PauseAll(bool paused)=>Command("pause_all",new JObject { ["paused"]=paused });
    public static JObject Aspect(int index) {
        if(index<0||index>1)throw new ArgumentOutOfRangeException(nameof(index));
        return Command("aspect",new JObject { ["index"]=index });
    }
    public static JObject BuilderSpell(string spell,Vector2 point) {
        if(string.IsNullOrEmpty(spell))throw new ArgumentException("A spell is required",nameof(spell));
        return Command("builder_spell",new JObject { ["spell"]=spell,["point"]=CommandPoint(point) });
    }
    public static JObject BuyItem(int index) {if(index<0)throw new ArgumentOutOfRangeException(nameof(index));return Command("buy_item",new JObject { ["index"]=index });}
    public static JObject UseItem(int index,int target,Vector2 point) {if(index<0||target<0)throw new ArgumentOutOfRangeException();return Command("use_item",new JObject { ["index"]=index,["target"]=target,["point"]=CommandPoint(point) });}
}
}
