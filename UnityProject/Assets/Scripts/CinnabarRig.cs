// Client-side appearance only: clip names, all bind poses and attack clocks stay native.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
internal static partial class MeridianHuman {
    internal static bool Cinnabar(string id)=>id is "n01O" or "n02G" or "o003" or "o00F" or "o005" or "o009";
    // Reuse the rider's authored prop, including its jade crest and material.
    // The animation already collapses the attached prop after the release.
    static Mesh skyMesh;
    internal static GameObject Skythorn(Transform root){
        if(!entries.TryGetValue("o009",out var entry)||!entry.mesh||entry.teams.Count==0)return null;
        int part=Array.IndexOf(entry.profile,8);
        if(part<0)return null;
        // The throwpiece contains no team-colour map.
        var mat=entry.teams.Values.First()[part];if(!mat)return null;
        if(!skyMesh){
            var src=entry.mesh;
            var triangles=src.GetTriangles(part);
            var positions=src.vertices;var normal=src.normals;var uv=src.uv;
            var source=triangles.Distinct().ToArray();
            if(source.Length==0)return null;
            var rootIndex=src.boneWeights[source[0]].boneIndex0;
            var grip=src.bindposes[rootIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            // Axis from the Skythorn profile in the o009 rig's native bind space.
            var align=Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-.958506f,.076275f,-.274678f),Vector3.up));
            var map=new Dictionary<int,int>(source.Length);
            for(int i=0;i<source.Length;i++)map[source[i]]=i;
            for(int j=0;j<triangles.Length;j++)triangles[j]=map[triangles[j]];
            skyMesh=new Mesh{name="Cinder • Skythorn",vertices=source.Select(i=>align*(positions[i]-grip)).ToArray(),
                normals=source.Select(i=>align*normal[i]).ToArray(),uv=source.Select(i=>uv[i]).ToArray(),triangles=triangles};
            skyMesh.RecalculateBounds();
        }
        var obj=new GameObject("Cinder • handoff");
        obj.transform.SetParent(root,false);
        obj.AddComponent<MeshFilter>().sharedMesh=skyMesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
        return obj;
    }
    sealed class MotionMap {
        public string name;
        public int first,last;
    }
    sealed class CinnabarBinding {
        internal Vector3 offset,attackOffset;
        internal int bone=-1,attack=-1;
        internal MotionMap[] clips;
        internal Vector3[] samples;
        internal int targets;
        internal float[] weights;
        internal float scale=1,y;
        internal static CinnabarBinding Load(Mesh m,string raw,JObject d,SkinnedMeshRenderer skin){
            var b=new CinnabarBinding();
            b.scale=Mathf.Clamp((float?)d["displayScale"]??1,.6f,1.5f);
            b.y=Mathf.Clamp((float?)d["displayY"]??0,-1,1);
            int Index(JToken spec){
                int key=Array.FindIndex(skin.bones,t=>t.name==(string)spec["bone"]);
                Require(key>=0,"missing presentation anchor "+(string)spec["bone"]);
                return key;
            }
            if(d["socket"] is JObject attachment){
                b.bone=Index(attachment);
                b.offset=Point(attachment["offset"].Values<float>().ToArray(),0);
                if(attachment["samples"] is JArray curve)
                    b.samples=curve.Select(p=>Point(p.Values<float>().ToArray(),0)).ToArray();
            }
            if(d["attackSocket"] is JObject attack){
                b.attack=Index(attack);
                b.attackOffset=Point(attack["offset"].Values<float>().ToArray(),0);
            }
            if(raw=="o005"||raw=="o009"||d["shape"]?.Type==JTokenType.Boolean&&(bool)d["shape"]==false)return b;
            string name=raw+"Shape";
            if(!HasOrcShape(name))return b;
            var payload=new Payload(name);var h=payload.info;
            b.targets=(int)h["targets"];
            int n=(int)h["vertices"],total=(int)h["frames"];
            Require(n==m.vertexCount&&b.targets>0&&b.targets<=160&&total>0&&total<=6000,"shape dimensions");
            Require(b.samples==null||b.samples.Length==total,"socket frame count");
            b.clips=((JArray)h["clips"]).Select(c=>new MotionMap{name=(string)c["name"],first=(int)c["first"],last=(int)c["last"]}).ToArray();
            Require(b.clips.All(c=>c.first>=0&&c.last>=c.first&&c.last<total),"clip boundaries");
            var delta=new Vector3[n];
            for(int i=0;i<b.targets;i++){
                var rawDelta=payload.Floats(n*3);
                for(int j=0;j<n;j++)delta[j]=Point(rawDelta,j);
                m.AddBlendShapeFrame("Cinnabar"+i,100f,delta,null,null);
            }
            b.weights=payload.Floats(checked(total*b.targets));
            payload.End();return b;
        }
    }

    static void AttachOrc(PcModel model,SkinnedMeshRenderer skin,CinnabarBinding basis){
        if(basis==null)return;
        if(Mathf.Abs(basis.scale-1)>.0001f||Mathf.Abs(basis.y)>.0001f){
            var cs=model.transform.Find("Classic size");
            if(cs){cs.localScale*=basis.scale;cs.localPosition+=Vector3.up*basis.y;}
        }
        var joints=skin.bones;
        CinnabarRig.Bind(model,skin,basis.bone<0?null:joints[basis.bone],basis.offset,
            basis.attack<0?null:joints[basis.attack],basis.attackOffset,basis.targets,basis.weights,basis.samples,
            basis.clips?.Select(c=>new CinnabarRig.Span{name=c.name,first=c.first,last=c.last}).ToArray());
    }
}

internal sealed class CinnabarRig:MonoBehaviour {
    internal struct Span {
        public string name;
        public int first,last;
    }
    sealed class Lane {
        public AnimationState state;
        public int first,last;
    }
    Transform joint,attackJoint;
    Vector3 offset,attackOffset;
    PcModel model;
    SkinnedMeshRenderer mesh;
    Span[] spans;
    Lane[] lanes;
    int targets;float[] weight,mix,last;
    Vector3[] curve;
    internal static void Bind(PcModel owner,SkinnedMeshRenderer skin,Transform main,Vector3 start,Transform thrown,Vector3 tip,int count,float[] weights,Vector3[] samples,Span[] clips){
        var rig=owner.gameObject.AddComponent<CinnabarRig>();
        owner.cinnabar=rig;rig.model=owner;rig.mesh=skin;rig.joint=main;rig.offset=start;
        rig.attackJoint=thrown;rig.attackOffset=tip;
        rig.targets=count;rig.weight=weights;rig.curve=samples;rig.spans=clips;
        if(count>0){rig.mix=new float[count];rig.last=new float[count];}
    }
    bool Ready(){
        if(lanes!=null)return true;
        if(spans==null||!model||!model.animatedRoot)return false;
        var player=model.animatedRoot.GetComponent<Animation>();if(!player)return false;
        lanes=new Lane[spans.Length];
        for(int i=0;i<spans.Length;i++){
            var c=spans[i];var state=player[c.name];
            lanes[i]=new Lane{state=state,first=c.first,last=c.last};
        }
        return true;
    }
    void Frames(Lane lane,out int i,out int j,out float blend){
        var state=lane.state;
        bool loop=state.wrapMode==WrapMode.Loop;
        float phase=loop?Mathf.Repeat(state.normalizedTime,1):Mathf.Clamp01(state.normalizedTime);
        int intervals=lane.last-lane.first;
        // The shaman's contact curves and body corrections share the same 30 Hz
        // NLA samples, with no duplicate seam key. Other rigs use native spans.
        float p=curve==null?phase*intervals:loop?phase*(intervals+1):Mathf.Min(intervals,phase*state.length*30f);
        int k=Mathf.FloorToInt(p);i=lane.first+Mathf.Min(intervals,k);j=i==lane.last?(loop?lane.first:i):i+1;blend=p-k;
    }
    Vector3 CurrentTip(){
        if(curve==null||!Ready())return offset;
        Vector3 point=Vector3.zero;float sum=0;
        foreach(var lane in lanes){
            var state=lane.state;if(state==null||!state.enabled||state.weight<=.0001f)continue;
            Frames(lane,out int i,out int j,out float t);
            point+=Vector3.Lerp(curve[i],curve[j],t)*state.weight;sum+=state.weight;
        }
        return sum>.0001f?point/sum:offset;
    }
    internal bool TryOrigin(bool net,out Vector3 point){
        point=default;
        if(!model||!model.isActiveAndEnabled||!mesh||!mesh.enabled||!joint||model.TerminalPose)return false;
        if(!net&&attackJoint)point=attackJoint.TransformPoint(attackOffset);
        else point=joint.TransformPoint(CurrentTip());
        return (point-model.transform.position).sqrMagnitude<225;
    }
    internal void UpdatePose(){
        if(!mesh||targets<1||!Ready())return;
        Array.Clear(mix,0,mix.Length);
        foreach(var lane in lanes){
            var state=lane.state;if(state==null||!state.enabled||state.weight<=.0001f)continue;
            Frames(lane,out int i,out int j,out float t);
            i*=targets;j*=targets;
            for(int k=0;k<targets;k++)mix[k]+=Mathf.Lerp(weight[i+k],weight[j+k],t)*state.weight;
        }
        for(int k=0;k<targets;k++){
            if(Mathf.Abs(last[k]-mix[k])<.00005f)continue;
            mesh.SetBlendShapeWeight(k,100*mix[k]);last[k]=mix[k];
        }
    }
    bool initial=true;
    void LateUpdate(){
        if(mesh&&(initial||mesh.isVisible)){UpdatePose();initial=false;}
    }
}

public sealed partial class PcGame {
    // Snapshot rows do not carry a shooter id. Resolve just ONCE on the first
    // displayed sample. No probing hidden actors or guessing at overlapping units.
    static bool OrcRanged(string raw)=>raw is "n00V" or "n01O" or "n02G" or "o003" or "o00F" or "o009";
    sealed class LaunchMark {
        public Vector3 point;
    }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<HumanMatch.Shot,LaunchMark> orcMarks=
        new System.Runtime.CompilerServices.ConditionalWeakTable<HumanMatch.Shot,LaunchMark>();
    static bool OrcPoint(PcModel actor,bool net,out Vector3 point){
        point=default;
        if(!actor||!actor.reforged||!actor.isActiveAndEnabled||actor.TerminalPose||!OrcRanged(actor.raw))return false;
        if(net&&actor.raw!="n01O"&&actor.raw!="n02G")return false;
        if(actor.cinnabar)return actor.cinnabar.TryOrigin(net,out point);
        if(actor.raw!="n00V"||net)return false;
        // The base berserker keeps its stock appearance and throw attachment.
        if(!actor.legacyThrow){
            var skin=actor.animatedRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(skin)actor.legacyThrow=Array.Find(skin.bones,t=>t&&t.name=="Weapon Ref");
        }
        if(!actor.legacyThrow)return false;
        point=actor.legacyThrow.position;return true;
    }
    bool CinnabarStart(HumanMatch.Shot shot,out Vector3 point){
        point=default;
        if(shot==null||shot.reflections!=0||shot.fromBuilding||shot.kind!=3&&shot.kind!=5)return false;
        bool net=shot.kind==5;
        if(net?!HumanMatch.IsOrcNet(shot.effectId):shot.spell)return false;
        if(orcMarks.TryGetValue(shot,out var saved)){point=saved.point;return true;}
        if(shot.age>.11f||shot.hit||!units.TryGetValue(shot.sourceId,out var actor)||
           !OrcPoint(actor,net,out point))return false;
        orcMarks.Add(shot,new LaunchMark{point=point});return true;
    }
    static void QueueCinnabar(ProjectileTrack track,JObject row,Vector3 start,int side){
        string id=(string)row["roster_art"];
        bool net=(string)row["orc_art"]=="net";
        if(!OrcRanged(id)&&!net||row["t"]==null||row["tower_raw"]!=null||row["origin"] is not JArray p||p.Count!=3)return;
        int team=(int)row["t"];if(team<0||team>1)return;
        track.socketPending=true;track.socketRaw=id;track.socketNet=net;
        track.socketSide=team==(side==1?1:0)?0:1;track.socketFrom=start;
    }
    void ResolveCinnabar(ProjectileTrack track){
        track.socketPending=false;
        if(match==null||!HdModels.Active||projectileRender-track.born>.115f)return;
        Vector2 start=new Vector2(track.socketFrom.x,-track.socketFrom.z);
        if(!FogVisible(start))return;
        PcModel single=null;
        foreach(var u in match.Units){
            if(u.hp<=0||HumanMatch.SideOf(u.team)!=track.socketSide)continue;
            string raw=match.Lines[u.kind].unit;
            if(track.socketNet?raw!="n01O"&&raw!="n02G":raw!=track.socketRaw)continue;
            if((PresentedNetworkActor(u.id,u.position)-start).sqrMagnitude>.36f)continue;
            if(!units.TryGetValue(u.id,out var actor)||!actor||!actor.isActiveAndEnabled||!CanSeeUnit(u))continue;
            if(single)return;
            single=actor;
        }
        if(!single||!OrcPoint(single,track.socketNet,out var point))return;
        track.socketRaw=single.raw;
        track.socketDelta=point-track.socketFrom;
    }
    ProjectileMotion.Pose OrcViewSample(ProjectileTrack track,float stamp){
        var pose=track.motion.Sample(stamp);
        if(track.socketPending&&projectileRender>=track.born)ResolveCinnabar(track);
        if(track.socketDelta.sqrMagnitude>.000001f){
            float end=Mathf.Min(track.orcImpact,track.born+track.orcFlight);
            float progress=Mathf.Clamp01((stamp-track.born)/Mathf.Max(.001f,end-track.born));
            pose.position+=track.socketDelta*(1-progress);
        }
        return pose;
    }
    // A cold glint for the legendary troll; the native missile, net and combat
    // feedback (including critical effects) remain authoritative.
    static void CinnabarThrow(BattleVfxBatch fx,Vector3 tip,float time,bool legend,float deploy){
        Color c=legend?new Color(.43f,.78f,1):new Color(1,.54f,.17f);
        for(int i=0;i<3;i++){
            float phase=i*2.0944f+time*(legend?6.6f:4.7f);
            var d=new Vector3(Mathf.Cos(phase),Mathf.Sin(phase),Mathf.Sin(phase*.5f)*.48f);
            var p=tip+d*(.22f+.76f*deploy);
            fx.Stroke(p,p+d*.18f,.035f,c,.65f);
            fx.Glow(p,.14f,.18f,c,.53f,6);
        }
    }
    static void CinnabarFlight(BattleVfxBatch fx,Vector3 head,Vector3 tail,float time,bool legend){
        if(!legend){
            var copper=new Color(.97f,.46f,.11f);
            fx.Stroke(tail,head,.044f,copper,.56f);fx.Glow(head,.205f,.18f,copper,.36f,6);return;
        }
        var c=new Color(.39f,.79f,1);
        var middle=(head+tail)*.5f+Vector3.up*(.115f*Mathf.Sin(43*time));
        fx.Stroke(tail,middle,.041f,c,.62f);fx.Stroke(middle,head,.048f,c,.76f);
        fx.Glow(head,.29f,.22f,c,.42f,6);
    }
}
}
