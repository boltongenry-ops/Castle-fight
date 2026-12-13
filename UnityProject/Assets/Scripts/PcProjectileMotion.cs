using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    sealed class ProjectileTrack {
        public readonly ProjectileMotion motion=new ProjectileMotion();
        public float born=float.NegativeInfinity,retire=float.PositiveInfinity;
        public string poisonArt,orcArt,elfArt;
        public float orcFlight=.1f,orcImpact=float.PositiveInfinity;
        public int orcTarget=-1;
        public bool dawnPending,dawnCast;
        public string dawnRaw;
        public int dawnSide;
        public Vector3 dawnFrom,dawnDelta;
        public bool socketPending,socketNet,sky;
        public string socketRaw;
        public int socketSide;
        public Vector3 socketFrom,socketDelta;
        public float rosterCutoff=1;
        public bool soulBolt,hitscan,checkedNative;
        public ClassicProjectileModel nativeModel;
        public int randomiusRace=-1;
        public Vector3 randomiusOrigin;
        public RangedArt rosterArt,extraTexture;
        internal bool Authored=>soulBolt||orcArt!=null&&orcArt!="fire"||HumanMatch.ReplacesElfMissile(elfArt);
        internal bool Timed=>randomiusRace>=0||rosterArt!=null||orcArt!=null||elfArt!=null||soulBolt;
    }
    readonly Dictionary<int,ProjectileTrack> projectileTracks=new Dictionary<int,ProjectileTrack>();
    readonly List<int> retiredProjectiles=new List<int>();
    float projectileLatest,projectileRender,projectileSince;bool projectileClock;
    float NetworkVisualDelay=>onlineMatch?.18f:SpectatorSceneReady?.24f:ProjectileMotion.Delay;
    float EffectClock=>projectileClock&&(onlineMatch||SpectatorSceneReady)?projectileRender:match.Elapsed;
    Vector2 PresentedNetworkActor(int id,Vector2 fallback)=>onlineMatch&&projectileClock&&onlineReplica!=null
        ?onlineReplica.ActorPosition(id,fallback,projectileRender):
        SpectatorSceneReady&&projectileClock?spectatorReplica.ActorPosition(id,fallback,projectileRender):fallback;
    Vector3 NetworkProjectilePoint(JArray p,bool relativeHeight=false){
        float x=(NetworkViewSide==1?-1:1)*(float)p[0],y=(float)p[2];
        return new Vector3(x,(float)p[1]+(relativeHeight?terrain.Height(x*30,y*30,true):0),-y);
    }
    void ClearOnlineProjectiles(){foreach(var obj in onlineProjectiles.Values)if(obj)Destroy(obj);onlineProjectiles.Clear();projectileTracks.Clear();HdModels.ShotPaths.Clear();projectileClock=false;}
    void ProjectileStamp(float stamp){
        if(!projectileClock||stamp<projectileLatest-.001f){ClearOnlineProjectiles();projectileRender=stamp-NetworkVisualDelay;projectileClock=true;}
        projectileLatest=stamp;projectileSince=0;
    }
    void UpdateOnlineProjectiles(float delta){
        if(!projectileClock)return;
        projectileSince+=delta;float desired=projectileLatest+Mathf.Min(projectileSince,.2f)-NetworkVisualDelay;
        if(Mathf.Abs(desired-projectileRender)>.5f)projectileRender=desired;
        projectileRender=Mathf.Min(projectileLatest,projectileRender+delta*Mathf.Clamp(1+(desired-projectileRender)*2,.8f,1.2f));
        if(onlineMatch)onlineReplica?.PresentPulses(projectileRender);
        else if(SpectatorSceneReady)spectatorReplica.PresentPulses(projectileRender);
        // No per-frame LINQ/list allocation for the live projectiles.
        retiredProjectiles.Clear();
        foreach(var pair in projectileTracks) {
            var track=pair.Value;
            if(projectileRender>=track.retire)retiredProjectiles.Add(pair.Key);
            if(!onlineProjectiles.TryGetValue(pair.Key,out var obj)||!obj)continue;
            var pose=DawnView(track,Mathf.Min(projectileRender,track.retire));obj.transform.SetPositionAndRotation(pose.position,pose.rotation);
            bool visible=projectileRender>=track.born&&(!onlineMatch||!onlineFog||FogVisible(new Vector2(pose.position.x,-pose.position.z)));
            if(track.rosterArt!=null&&HasAuthoredHumanFx) {
                if(visible&&!track.hitscan&&projectileRender>=track.orcImpact) {
                    var classic=track.nativeModel;
                    if(classic==null)visible=false;
                    else classic.Play(true);
                }
                if(track.rosterCutoff<1&&projectileRender<track.orcImpact&&projectileRender-track.born>=track.orcFlight*track.rosterCutoff)
                    visible=false;
            }
            bool authored=HasAuthoredHumanFx&&track.Authored;
            bool hd=false;
            if(visible&&!authored&&track.rosterArt==null&&!track.nativeModel&&
                HdArt040&&HdModels.ShotPaths.TryGetValue(pair.Key,out var path)){
                float elapsed=float.IsNegativeInfinity(track.born)?projectileRender:projectileRender-track.born;
                hd=DrawHdFlight040(null,path,pose.position,pose.rotation*Vector3.forward,elapsed);
            }
            obj.SetActive(visible&&!hd&&!authored&&(!track.sky||projectileRender-track.born>=.024f));
        }
        foreach(int id in retiredProjectiles){
            if(onlineProjectiles.TryGetValue(id,out var obj)&&obj){var classic=obj.GetComponent<ClassicProjectileModel>();if(classic&&obj.activeSelf)Destroy(obj,classic.Finish());else Destroy(obj);}
            onlineProjectiles.Remove(id);projectileTracks.Remove(id);HdModels.ShotPaths.Remove(id);
        }
    }
    bool ProjectileBorn(int id)=>!projectileTracks.TryGetValue(id,out var track)||projectileRender>=track.born;
}
}
