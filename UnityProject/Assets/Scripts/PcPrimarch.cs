using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    const string PrimarchOutfitId="outfit_vladimir_primarch";
    const string PrimarchModelTitle="Vladimirsky Primarch";
    static readonly Color PrimarchCyan=new Color(.18f,.89f,1);
    static readonly Color PrimarchAmber=new Color(1,.64f,.25f);
    static readonly Color PrimarchMint=new Color(.37f,1,.70f);

    PcModel primarchActor;
    Transform primarchNozzle;
    Vector2 primarchFrom,primarchTo,primarchRequestFrom,primarchRequestedGoal;
    float primarchLaunchAt=float.NegativeInfinity,primarchDuration,primarchWaitUntil=float.NegativeInfinity;
    bool IsPrimarch(PcModel actor)=>actor&&actor.name.StartsWith(PrimarchModelTitle,System.StringComparison.Ordinal);
    bool PrimarchEquipped=>matchRace==6&&EquippedSuite(6)?.Id==PrimarchOutfitId;

    void RecordPrimarchBlink(Vector2 from,Vector2 to) {
        float distance=Vector2.Distance(from,to);
        if(distance<.08f)return;
        primarchFrom=from;
        primarchTo=to;
        primarchLaunchAt=Time.unscaledTime;
        primarchDuration=Mathf.Clamp(.26f+distance*.0029f,.27f,.64f);
    }

    void AwaitPrimarchBlink(Vector2 to) {
        primarchRequestFrom=match.Builders[0].position;
        primarchRequestedGoal=match.InsideBase(0,to)?to:new Vector2(-4544f/30,448f/30);
        primarchWaitUntil=Time.unscaledTime+2.5f;
    }

    void ConfirmPrimarchBlink() {
        if(Time.unscaledTime>primarchWaitUntil)return;
        var worker=match.Builders[0];
        if((worker.position-primarchRequestedGoal).sqrMagnitude>.16f)return;
        primarchWaitUntil=float.NegativeInfinity;
        RecordPrimarchBlink(primarchRequestFrom,worker.position);
    }

    Vector3 PrimarchFlight(float progress) {
        float t=Mathf.Clamp01(progress);
        var point=Vector2.Lerp(primarchFrom,primarchTo,t*t*(3-2*t));
        float arc=Mathf.Clamp(Vector2.Distance(primarchFrom,primarchTo)*.12f,1.3f,7.5f);
        return World(point)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*arc);
    }

    bool PresentPrimarchFlight(PcModel actor) {
        float age=Time.unscaledTime-primarchLaunchAt;
        if(age>=primarchDuration)return false;
        float progress=age/primarchDuration;
        actor.transform.position=PrimarchFlight(progress);
        Vector2 direction=primarchTo-primarchFrom;
        actor.Face(direction,true);
        actor.transform.rotation*=Quaternion.Euler(22*Mathf.Sin(progress*Mathf.PI)-12*Mathf.Sin(progress*2*Mathf.PI),0,0);
        actor.Play("Stand Flight");
        return true;
    }

    bool TryBuilderWorkTarget(HumanMatch.Builder worker,out Vector3 target) =>
        TryBuilderWorkTarget(worker,out target,out _,out _);

    bool TryBuilderWorkTarget(HumanMatch.Builder worker,out Vector3 target,out Vector2 point,out PcModel subject) {
        target=default;
        point=default;
        subject=null;
        if(worker.pose!="Stand Work")return false;
        if(worker.repairing){
            if(worker.repairUnit>0){
                var unit=match.Units.Find(u=>u.id==worker.repairUnit&&u.hp>0);
                if(unit==null)return false;
                point=unit.position;
                units.TryGetValue(unit.id,out subject);
                target=subject?subject.transform.position+Vector3.up*subject.godotHeight*.42f:World(point)+Vector3.up*.85f;
                return true;
            }
            if(worker.repairBuilding<=0){
                int side=HumanMatch.SideOf(worker.team);
                point=match.BattleCastlePosition(side);
                subject=castleViews[side];
                target=World(point)+Vector3.up*1.9f;
                return true;
            }
        }
        int constructionJob=!worker.repairing&&worker.jobs.Count>0?worker.jobs[0]:-1;
        float nearest=3.3f*3.3f;
        HumanMatch.Hut hut=null;
        foreach(var candidate in match.Huts){
            if(worker.repairing){
                if(candidate.id==worker.repairBuilding&&candidate.hp>0){hut=candidate;break;}
                continue;
            }
            if(candidate.team!=worker.team||candidate.paid||!candidate.started||constructionJob>0&&candidate.id!=constructionJob)continue;
            float distance=(candidate.position-worker.position).sqrMagnitude;
            if(distance<nearest){nearest=distance;hut=candidate;}
        }
        if(hut==null)return false;
        point=hut.position;
        huts.TryGetValue(hut.id,out subject);
        target=World(point)+Vector3.up*(worker.repairing?1.23f:.72f);
        return true;
    }

    void RenderPrimarchEffects(BattleVfxBatch fx,Camera camera) {
        var actor=builders[0];
        if(!IsPrimarch(actor)||!actor.gameObject.activeInHierarchy)return;
        float time=Time.unscaledTime;
        float age=time-primarchLaunchAt;
        if(age<primarchDuration+.48f){
            DrawPrimarchFlight(fx,actor,age);
            if(age<primarchDuration)return;
        }
        if(!HumanScreenVisible(camera,actor.transform.position,.25f)||!TryBuilderWorkTarget(match.Builders[0],out var target))return;
        if(actor!=primarchActor){
            primarchActor=actor;
            primarchNozzle=null;
            foreach(var socket in actor.GetComponentsInChildren<Transform>())
                if(socket.name=="SynthNozzle"){primarchNozzle=socket;break;}
        }
        Vector3 muzzle=primarchNozzle?primarchNozzle.position:actor.transform.TransformPoint(new Vector3(-.50f,1.12f,.64f));
        bool repairing=match.Builders[0].repairing;
        Color beam=repairing?PrimarchMint:PrimarchCyan;
        Color material=repairing?PrimarchCyan:PrimarchAmber;
        float charge=.86f+.12f*Mathf.Sin(time*27);
        fx.Glow(muzzle,.54f,.50f,beam,.82f*charge);
        fx.Glow(muzzle,.23f,.23f,Color.white,.97f*charge);
        fx.Stroke(muzzle,target,.16f,beam,.43f*charge);
        fx.Stroke(muzzle,target,.047f,Color.white,.78f*charge);
        fx.Glow(target,.43f,.40f,material,.49f);
        fx.Ground(target-Vector3.up*(repairing?1.18f:.67f),.75f,material,.34f,1,time*.95f);
        Vector3 side=Vector3.Cross(Vector3.up,target-muzzle).normalized;
        for(int i=0;i<8;i++){
            float phase=Mathf.Repeat(time*(repairing?2.45f:1.75f)+i/8f,1);
            float dart=Mathf.Sin(phase*Mathf.PI);
            Vector3 speck=Vector3.Lerp(muzzle,target,phase)+side*Mathf.Sin(phase*15+i)*dart*.19f;
            fx.Glow(speck,.055f+dart*.049f,.073f+dart*.047f,i%3==0?material:beam,.75f,4);
        }
        fx.Rising(target,time*1.3f,material,6,.37f,.56f,.48f);
    }

    void DrawPrimarchFlight(BattleVfxBatch fx,PcModel actor,float age) {
        float progress=Mathf.Clamp01(age/primarchDuration);
        float trail=Mathf.Clamp01(1-(age-primarchDuration)/.48f);
        if(age<primarchDuration){
            Vector3 rear=-actor.transform.forward;
            for(int side=-1;side<=1;side+=2){
                var jet=actor.transform.position+Vector3.up*1.05f+rear*.25f+actor.transform.right*(side*.27f);
                var tail=jet+rear*1.45f-Vector3.up*(.6f+Mathf.Abs(.5f-progress));
                fx.Glow(jet,.25f,.31f,PrimarchCyan,.95f);
                fx.Glow(jet,.11f,.17f,Color.white,.98f);
                fx.Stroke(jet,tail,.19f,PrimarchCyan,.74f);
                fx.Stroke(jet,Vector3.Lerp(jet,tail,.72f),.06f,Color.white,.89f);
            }
        }
        Vector3 direction=World(primarchTo)-World(primarchFrom);
        direction.y=0;
        Vector3 width=Vector3.Cross(direction.normalized,Vector3.up)*.235f;
        Vector3 prior=PrimarchFlight(Mathf.Max(0,progress-.46f))+Vector3.up*.85f;
        for(int i=1;i<=12;i++){
            float t=Mathf.Lerp(Mathf.Max(0,progress-.46f),progress,i/12f);
            Vector3 point=PrimarchFlight(t)+Vector3.up*.85f;
            float intensity=trail*(i/12f);
            for(int side=-1;side<=1;side+=2)
                fx.Stroke(prior+width*side,point+width*side,.06f+intensity*.11f,PrimarchCyan,.60f*intensity);
            fx.Glow(point,.28f,.22f,i%3==0?PrimarchAmber:PrimarchCyan,.36f*intensity);
            prior=point;
        }
        float launch=Mathf.Clamp01(1-age/.26f);
        if(launch>0)fx.Ground(World(primarchFrom),1.24f+(1-launch)*.98f,PrimarchAmber,launch*.69f,1,0);
        float landing=age-primarchDuration;
        if(landing>=0){
            fx.Ground(World(primarchTo),1.14f+landing*3.5f,PrimarchCyan,trail*.72f,1,0);
            fx.Spray(World(primarchTo)+Vector3.up*.14f,landing,PrimarchAmber,9,1.8f,.42f);
        }
    }

    Dictionary<string,string> primarchSurfaceIndex;

    Texture2D PrimarchUnitArt(string raw)=>OutfitTexture("primarch-unit-"+raw,false);

    void DressPrimarchSurfaces(PcModel model,int team) {
        if(team!=0||SpectatorSceneReady||!model||model.reforged||!PrimarchEquipped)return;
        if(primarchSurfaceIndex==null){
            byte[] data=WardrobeCatalog.Bytes("primarch-texture-index");
            if(data==null)return;
            primarchSurfaceIndex=JObject.Parse(Encoding.UTF8.GetString(data)).ToObject<Dictionary<string,string>>();
        }
        foreach(var renderer in model.GetComponentsInChildren<Renderer>(true)){
            var slots=renderer.sharedMaterials;
            bool changed=false;
            for(int i=0;i<slots.Length;i++){
                var original=slots[i];
                if(!original||!original.mainTexture||!original.HasProperty("_Team")||original.GetInt("_DstBlend") is not (0 or 10))continue;
                if(!primarchSurfaceIndex.TryGetValue(model.raw+"/"+original.mainTexture.name,out var map))continue;
                var key=(original,map);
                if(!OutfitArt.materials.TryGetValue(key,out var variant)){
                    var texture=OutfitTexture(map,true);
                    if(!texture)continue;
                    texture.wrapMode=original.mainTexture.wrapMode;
                    variant=new Material(original){name=map,mainTexture=texture};
                    OutfitArt.materials.Add(key,variant);
                }
                slots[i]=variant;
                changed=true;
            }
            if(changed)renderer.sharedMaterials=slots;
        }
    }

    void ClearPrimarchPresentation() {
        primarchActor=null;
        primarchNozzle=null;
        primarchLaunchAt=primarchWaitUntil=float.NegativeInfinity;
        primarchDuration=0;
    }
}
}
