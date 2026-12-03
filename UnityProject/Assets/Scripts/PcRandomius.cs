using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GLTFast;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    const string RandomiusOutfitId="outfit_artemius_randomius";
    const int RandomiusRace=12;
    internal static readonly uint[] RandomiusRaceColors={
        0xFFD269,0xF96049,0x3EF2D5,0x4DED79,0xFF8833,0x83D8FF,
        0x56A9EF,0xB889E8,0xB7ED42,0xFD698E,0x8275FF,0xFFC296,
        0xC858F8,0xD478BD,0x55C6A0,0xE5A255,0x95DE85,0xE36C9F
    };
    bool RandomiusEquipped=>matchRace==RandomiusRace&&EquippedSuite(RandomiusRace)?.Id==RandomiusOutfitId;
    bool RandomiusVisible=>!SpectatorSceneReady&&builders[0]&&builders[0].name.StartsWith("Artemius Randomius",StringComparison.Ordinal);
    static Color RandomiusRaceColor(int race) {
        uint c=RandomiusRaceColors[Mathf.Clamp(race,0,RandomiusRaceColors.Length-1)];
        return new Color((c>>16)/255f,((c>>8)&255)/255f,(c&255)/255f);
    }

    Dictionary<string,int> randomiusIconRaces;
    Vector2 randomiusBlinkFrom,randomiusBlinkTo,randomiusQueuedFrom,randomiusQueuedTo;
    int randomiusBlinkColor=-1;
    float randomiusBlinkAt=float.NegativeInfinity,randomiusWaitUntil=float.NegativeInfinity;
    readonly System.Random randomiusRandom=new System.Random();
    readonly Dictionary<int,(int serial,float at)> randomiusTowerWindups=new();
    readonly List<int> randomiusExpiredTowers=new();
    PcModel randomiusHandsOwner;
    Transform randomiusLeftHand,randomiusRightHand;
    (GameObject model,GltfImport importer,Material[] materials) randomiusIdle;
    (GameObject model,GltfImport importer,Material[] materials) randomiusWalk;
    GameObject randomiusIdleInBattle;
    PcModel randomiusWalkInBattle;

    IEnumerator LoadRandomiusIdle(int generation) {
        if(!randomiusWalk.model){
            var walkBytes=WardrobeCatalog.Bytes("randomius-walk");
            if(walkBytes!=null){
                var load=ImportRitualActor(walkBytes,"h075","Artemius Randomius · crossed walk",1,2.05f,0,false,mipmaps:true);
                while(!load.IsCompleted)yield return null;
                if(load.IsCompletedSuccessfully){
                    var walking=load.Result;
                    if(generation==versusSerial)randomiusWalk=walking;
                    else ReleaseRitualArt(walking.Item1,walking.Item2,walking.Item3);
                }else Debug.LogWarning("Randomius walk import failed");
            }
        }
        if(randomiusIdle.model)yield break;
        var data=WardrobeCatalog.Bytes("randomius-idle-reference");
        if(data==null)yield break;
        var task=ImportRitualActor(data,"h075","Artemius Randomius · idle",1,2.05f,0,false,mipmaps:true,staticPose:true);
        while(!task.IsCompleted)yield return null;
        if(task.IsFaulted){Debug.LogWarning("Randomius idle: "+task.Exception.GetBaseException().Message);yield break;}
        var result=task.Result;
        if(generation!=versusSerial||randomiusIdle.model){
            ReleaseRitualArt(result.Item1,result.Item2,result.Item3);
            yield break;
        }
        randomiusIdle=result;
    }

    void PresentRandomiusIdle(PcModel actor,string pose) {
        if(!randomiusIdle.model)return;
        if(!randomiusIdleInBattle)randomiusIdleInBattle=Instantiate(randomiusIdle.model,actor.transform,false);
        bool standing=pose=="Stand";
        bool walking=pose=="Walk"&&randomiusWalk.model;
        if(walking&&!randomiusWalkInBattle)
            randomiusWalkInBattle=Instantiate(randomiusWalk.model,actor.transform,false).GetComponent<PcModel>();
        if(randomiusWalkInBattle){
            randomiusWalkInBattle.gameObject.SetActive(walking);
            if(walking)randomiusWalkInBattle.Play("Walk",1.08f);
        }
        if(actor.animatedRoot.activeSelf==(standing||walking)){
            if(standing)actor.Play("Stand");
            actor.animatedRoot.SetActive(!standing&&!walking);
        }
        if(randomiusIdleInBattle.activeSelf!=standing)randomiusIdleInBattle.SetActive(standing);
    }

    void ReleaseRandomiusIdle() {
        ReleaseRitualArt(randomiusIdle.model,randomiusIdle.importer,randomiusIdle.materials);
        ReleaseRitualArt(randomiusWalk.model,randomiusWalk.importer,randomiusWalk.materials);
        randomiusIdle=default;
        randomiusWalk=default;
    }

    int RandomiusBuildingRace(string raw) {
        if(randomiusIconRaces==null){
            var data=WardrobeCatalog.Bytes("randomius-building-races");
            randomiusIconRaces=data==null?new Dictionary<string,int>(StringComparer.Ordinal):
                JObject.Parse(Encoding.UTF8.GetString(data)).ToObject<Dictionary<string,int>>();
        }
        return !string.IsNullOrEmpty(raw)&&randomiusIconRaces.TryGetValue(raw,out int race)?race:RandomiusRace;
    }

    Texture2D RandomiusBuildingIcon(string raw) => string.IsNullOrEmpty(raw)?null:OutfitTexture("randomius-building-"+raw,false);

    void AwaitRandomiusBlink(Vector2 point) {
        randomiusQueuedFrom=match.Builders[0].position;
        randomiusQueuedTo=match.InsideBase(0,point)?point:new Vector2(-4544f/30,448f/30);
        randomiusWaitUntil=Time.unscaledTime+2.5f;
    }

    void ConfirmRandomiusBlink() {
        if(Time.unscaledTime>randomiusWaitUntil||!RandomiusEquipped)return;
        var destination=match.Builders[0].position;
        if((destination-randomiusQueuedTo).sqrMagnitude>.16f)return;
        randomiusWaitUntil=float.NegativeInfinity;
        RecordRandomiusBlink(randomiusQueuedFrom,destination);
    }

    void RecordRandomiusBlink(Vector2 from,Vector2 to) {
        if((from-to).sqrMagnitude<.0064f)return;
        int next=randomiusRandom.Next(RandomiusRaceColors.Length-(randomiusBlinkColor>=0?1:0));
        if(randomiusBlinkColor>=0&&next>=randomiusBlinkColor)next++;
        randomiusBlinkColor=next;
        randomiusBlinkFrom=from;
        randomiusBlinkTo=to;
        randomiusBlinkAt=Time.unscaledTime;
    }

    bool RandomiusReplacesBlink(HumanMatch.Pulse pulse) =>
        RandomiusVisible&&Time.unscaledTime-randomiusBlinkAt<1.25f&&
        (pulse.fx=="ultimate:blink-in"&&(pulse.position-randomiusBlinkTo).sqrMagnitude<.01f||
         pulse.fx=="ultimate:blink-out"&&(pulse.position-randomiusBlinkFrom).sqrMagnitude<.01f);

    void ClearRandomiusPresentation() {
        randomiusTowerWindups.Clear();
        randomiusExpiredTowers.Clear();
        randomiusHandsOwner=null;
        randomiusLeftHand=randomiusRightHand=null;
        randomiusIdleInBattle=null;
        randomiusWalkInBattle=null;
        randomiusBlinkColor=-1;
        randomiusBlinkAt=randomiusWaitUntil=float.NegativeInfinity;
    }

    void RenderRandomiusMagic(BattleVfxBatch fx,Camera camera,float alpha) {
        if(!RandomiusVisible)return;
        float time=Time.unscaledTime;
        var age=time-randomiusBlinkAt;
        if(age<.87f&&randomiusBlinkColor>=0){
            var tint=RandomiusRaceColor(randomiusBlinkColor);
            DrawRandomiusPortal(fx,camera,World(randomiusBlinkFrom),tint,age,false);
            DrawRandomiusPortal(fx,camera,World(randomiusBlinkTo),tint,age,true);
        }
        var worker=match.Builders[0];
        if(TryBuilderWorkTarget(worker,out var target)&&RosterVisible(camera,target))
            DrawRandomiusWork(fx,builders[0],target,worker.repairing,time);
        if(onlineMatch)DrawRandomiusNetworkTowers(fx,camera);
        else DrawRandomiusLocalTowers(fx,camera,alpha);
        DrawRandomiusTowerWindup(fx,camera,time);
    }

    void DrawRandomiusPortal(BattleVfxBatch fx,Camera camera,Vector3 feet,Color tint,float age,bool arrived) {
        if(!RosterVisible(camera,feet+Vector3.up))return;
        float fade=Fade(age,.87f),opening=Mathf.Clamp01(age*14f);
        float radius=.59f+opening*.83f+age*.49f;
        var center=feet+Vector3.up*(arrived?1.09f:.87f);
        fx.Ground(feet,radius*1.36f,tint,.88f*fade,1,age*(arrived?2:-2));
        fx.Glow(center,1.18f,1.40f,tint,.95f*fade,0);
        fx.Glow(center,.72f,.94f,Ivory,Fade(age,.31f)*1.25f,0);
        fx.Quad(center,fx.Right*radius*.84f,fx.Up*radius*1.22f,tint,.84f*fade,1,age*4f);
        for(int i=0;i<9;i++){
            float phase=i*Mathf.PI*2/9+age*(arrived?5:-5);
            var plane=Radial(phase);
            var orbit=center+plane*radius+Vector3.up*Mathf.Sin(phase*2+age*7)*(.34f+opening*.28f);
            var tangent=(Vector3.Cross(Vector3.up,plane)+Vector3.up*.39f).normalized;
            fx.FrostShard(orbit,tangent,plane,.32f+opening*.31f,.10f,tint,.82f*fade);
        }
        fx.Spray(feet+Vector3.up*.32f,age,tint,10,3f,.62f);
    }

    void DrawRandomiusWork(BattleVfxBatch fx,PcModel actor,Vector3 target,bool repair,float time) {
        if(randomiusHandsOwner!=actor){
            randomiusHandsOwner=actor;
            randomiusLeftHand=randomiusRightHand=null;
            foreach(var joint in actor.GetComponentsInChildren<Transform>()){
                if(joint.name=="PalmL")randomiusLeftHand=joint;
                if(joint.name=="PalmR")randomiusRightHand=joint;
            }
        }
        var left=randomiusLeftHand?randomiusLeftHand.position:actor.transform.TransformPoint(new Vector3(-.44f,1.30f,.40f));
        var right=randomiusRightHand?randomiusRightHand.position:actor.transform.TransformPoint(new Vector3(.44f,1.30f,.40f));
        var source=(left+right)*.5f;
        var tint=repair?new Color(.39f,.98f,.79f):new Color(.78f,.46f,1f);
        var accent=repair?new Color(.84f,1,.77f):Gold;
        fx.Glow(left,.32f,.31f,tint,.82f);
        fx.Glow(right,.34f,.33f,accent,.88f);
        var feet=target-Vector3.up*(repair?1.18f:.68f);
        float width=repair?1.86f:1.72f;
        fx.Seal(feet,width,tint,time,.88f,8);
        fx.Ground(feet+Vector3.up*.39f,width*.94f,accent,.54f,1,-time*.73f);
        fx.Ground(feet+Vector3.up*.96f,width*.76f,tint,.48f,1,time*.81f);
        fx.Glow(target,.54f,.56f,accent,.40f);
        var aim=(target-source).normalized;
        var side=Vector3.Cross(Vector3.up,aim).normalized;
        for(int i=0;i<8;i++){
            float phase=time*(repair?2.45f:1.75f)+i*Mathf.PI*.25f;
            float u=Mathf.Repeat(time*.99f+i/8f,1);
            var aimed=Vector3.Lerp(source,target,u)+side*Mathf.Sin(phase)*Mathf.Sin(u*Mathf.PI)*.39f
                +Vector3.up*Mathf.Sin(u*Mathf.PI)*.46f;
            fx.Glow(aimed,.115f,.10f,i%2==0?accent:tint,.86f,4);
            fx.Stroke(aimed-aim*.16f,aimed,.036f,tint,.65f);
            var dir=Radial(phase);
            var orbit=feet+dir*(width*.88f+.22f*Mathf.Cos(phase*2))+Vector3.up*(.38f+1.23f*Mathf.Repeat(time*.60f+i/8f,1));
            fx.FrostShard(orbit,Vector3.up,dir,.37f,.081f,i%2==0?tint:accent,.79f);
        }
    }

    bool RandomiusDecoratesTowerShot(ProjectileTrack track) =>
        track.randomiusRace>=0&&HasAuthoredHumanFx&&RandomiusVisible;

    static readonly Color RandomiusViolet=new Color(.69f,.20f,1f);
    static readonly Color RandomiusLilac=new Color(.84f,.48f,1f);
    static Color RandomiusTowerTint(int race) => Color.Lerp(RandomiusViolet,RandomiusRaceColor(race),.18f);
    enum RandomiusMissile { Runes, Helix, Wisps }
    static RandomiusMissile RandomiusTowerShape(int race) => race switch {
        5 or 6 or 14 or 17 => RandomiusMissile.Helix,
        2 or 7 or 8 or 10 or 12 or 16 => RandomiusMissile.Wisps,
        _ => RandomiusMissile.Runes
    };

    void DrawRandomiusLocalTowers(BattleVfxBatch fx,Camera camera,float alpha) {
        int budget=40;
        foreach(var shot in match.Shots){
            if(shot.team!=0||!shot.fromBuilding||shot.duration<=0)continue;
            var from=World(shot.start)+Vector3.up*shot.startHeight;
            var to=World(shot.end)+Vector3.up*shot.endHeight;
            float age=Mathf.Max(0,shot.age-(1-alpha)*.05f);
            bool instant=shot.kind is 1 or 4;
            float flight=shot.duration;
            int race=RandomiusBuildingRace(match.Lines[shot.line].building);
            if(rosterFlights.TryGetValue(shot.id,out var flightView)){
                from=flightView.start;
                to=Vector3.Lerp(flightView.oldEnd,flightView.end,alpha);
                flight=Mathf.Lerp(flightView.oldDuration,flightView.duration,alpha);
            }
            var arc=shot.arc*Vector2.Distance(shot.start,shot.end);
            var head=instant?to:Arc(from,to,arc,Mathf.Clamp01(age/flight));
            var tail=Arc(from,to,arc,Mathf.Clamp01((age-.12f)/flight));
            if(!instant&&!shot.hit&&!match.IsSoulTowerShot(shot)&&flightView?.native){
                var body=flightView.native.GetComponentInChildren<Renderer>();
                if(body){
                    var offset=body.bounds.center-head;
                    head+=offset;
                    tail+=offset;
                }
            }
            if(DrawRandomiusTowerShot(fx,camera,from,to,head,tail,race,age,
                instant?age:shot.hit?age-flight:-1,instant,shot.id,match.IsSoulTowerShot(shot))&&--budget==0)break;
        }
    }

    void TagRandomiusTower(ProjectileTrack track,JObject packet,Vector3 origin) {
        if(!RandomiusEquipped||SpectatorSceneReady||packet["origin"] is not JArray {Count:3})return;
        int owner=(int?)packet["tower_owner"]??-1;
        string raw=(string)packet["tower_raw"];
        if(owner>=0){
            if(owner==(DuoBattle?NetworkPartyOwner(networkSlot):networkSlot)){
                track.randomiusRace=RandomiusBuildingRace(raw);
                track.randomiusOrigin=origin;
            }
            return;
        }
        if((int?)packet["t"]!=NetworkViewSide)return;
        var point=new Vector2(origin.x,-origin.z);
        foreach(var hut in match.Huts){
            if(hut.team!=0||(hut.position-point).sqrMagnitude>.035f)continue;
            var line=match.Lines[hut.kind];
            if(line.buildingWeapons.Length==0&&hut.attackPoseLeft<=0)continue;
            track.randomiusRace=RandomiusBuildingRace(line.building);
            track.randomiusOrigin=origin;
            return;
        }
    }

    void DrawRandomiusNetworkTowers(BattleVfxBatch fx,Camera camera) {
        int budget=40;
        foreach(var row in projectileTracks){
            var shot=row.Value;
            float age=projectileRender-shot.born;
            if(shot.randomiusRace<0||float.IsInfinity(age)||age<0)continue;
            var from=shot.randomiusOrigin;
            float sampleTime=Mathf.Min(projectileRender,shot.orcImpact);
            var contact=shot.motion.Sample(sampleTime).position;
            var head=contact;
            var before=shot.motion.Sample(Mathf.Max(shot.born,sampleTime-.12f)).position;
            float impact=projectileRender-shot.orcImpact;
            if(shot.hitscan){
                if(float.IsPositiveInfinity(shot.orcImpact))continue;
                contact=shot.motion.Sample(shot.orcImpact).position;
                head=contact;
                before=from;
                impact=age;
            }
            bool soul=shot.soulBolt||shot.rosterArt?.shape==MissileShape.Soul;
            if(DrawRandomiusTowerShot(fx,camera,from,contact,head,before,shot.randomiusRace,age,impact,shot.hitscan,row.Key,soul)&&--budget==0)break;
        }
    }

    void DrawRandomiusTowerWindup(BattleVfxBatch fx,Camera camera,float time) {
        foreach(var hut in match.Huts){
            if(hut.team!=0||hut.hp<=0||!hut.paid||match.Lines[hut.kind].buildingWeapons.Length==0)continue;
            if(!randomiusTowerWindups.TryGetValue(hut.id,out var state)||state.serial!=hut.attackSerial)
                randomiusTowerWindups[hut.id]=state=(hut.attackSerial,hut.attackPoseLeft>0?time:float.NegativeInfinity);
            float age=time-state.at;
            if(age>.42f||hut.attackPoseLeft<=0)continue;
            var point=World(hut.position)+Vector3.up*2.85f;
            if(!RosterVisible(camera,point))continue;
            var tint=RandomiusTowerTint(RandomiusBuildingRace(match.Lines[hut.kind].building));
            fx.Glow(point,.47f,.49f,tint,Fade(age,.42f));
            fx.Quad(point,fx.Right*(.59f+age),fx.Up*(.59f+age),tint,Fade(age,.42f),1,age*2f);
        }
        if(randomiusTowerWindups.Count>match.Huts.Count+24){
            randomiusExpiredTowers.Clear();
            foreach(var pair in randomiusTowerWindups)if(!huts.ContainsKey(pair.Key))randomiusExpiredTowers.Add(pair.Key);
            foreach(int id in randomiusExpiredTowers)randomiusTowerWindups.Remove(id);
        }
    }

    bool DrawRandomiusTowerShot(BattleVfxBatch fx,Camera camera,Vector3 from,Vector3 end,Vector3 head,Vector3 previous,
        int race,float age,float impact,bool hitscan,int seed,bool soul=false) {
        var tint=RandomiusTowerTint(race);
        bool drawn=false;
        bool launchVisible=RosterVisible(camera,from);
        if(age<.26f&&launchVisible){
            float opacity=Fade(age,.26f);
            float radius=.85f+age*4.1f;
            fx.Quad(from,fx.Right*radius,fx.Up*radius,tint,opacity*1.15f,1,age*3);
            fx.Quad(from,fx.Right*radius*.63f,fx.Up*radius*.63f,RandomiusLilac,opacity*.86f,1,-age*6);
            fx.Glow(from,1.15f,1.10f,tint,opacity*1.2f);
            drawn=true;
        }
        if(impact>=0){
            if(impact>=.32f||!RosterVisible(camera,end))return drawn;
            float opacity=Fade(impact,.32f);
            float radius=.92f+impact*7.4f;
            fx.Glow(end,1.65f,1.55f,tint,opacity*1.45f);
            fx.Glow(end,.31f,.30f,RandomiusLilac,Fade(impact,.15f));
            fx.Quad(end,fx.Right*radius,fx.Up*radius,tint,opacity,1,impact*2.7f);
            fx.Seal(end-Vector3.up*.68f,radius*.92f,tint,impact*6f,opacity,6);
            fx.Spray(end,impact,RandomiusLilac,14,6.8f,.32f);
            return true;
        }
        if(!RosterVisible(camera,head))return drawn;
        var direction=head-previous;
        if(direction.sqrMagnitude<.0001f)direction=end-from;
        if(direction.sqrMagnitude<.0001f)return drawn;
        Vector3 forward=direction.normalized;
        Vector3 side=Vector3.Cross(forward,Vector3.up).normalized;
        if(side.sqrMagnitude<.001f)side=Vector3.right;
        var dorsal=Vector3.Cross(forward,side);
        if(soul){
            DrawRandomiusSoulAura(fx,head,forward,side,dorsal,tint,age,seed);
            return true;
        }
        if(hitscan&&launchVisible)
            fx.Stroke(from,head,.24f,tint,Fade(age,.20f));
        else if((previous-head).sqrMagnitude>.03f&&RosterVisible(camera,previous)){
            fx.Stroke(previous,head,.28f,tint,.86f);
            fx.Stroke(Vector3.Lerp(previous,head,.39f),head,.035f,RandomiusLilac,.68f);
        }
        var shape=RandomiusTowerShape(race);
        DrawRandomiusMissileAura(fx,head,previous,forward,side,dorsal,shape,tint,age,seed);
        return true;
    }

}
}
