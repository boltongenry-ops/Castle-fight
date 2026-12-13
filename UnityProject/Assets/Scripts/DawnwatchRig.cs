// Dawnwatch • local Reforged presentation on the original battle skeletons.
using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
internal static partial class MeridianHuman {
    internal static bool Dawn(string key)=>key is "n022" or "n023" or "h07B" or "h00W" or "h00U" or "n006" or "n00Y" or "e005" or "n01Y";
    internal sealed class Motion {
        internal struct Span {
            internal string name;
            internal int first,last;
        }
        internal sealed class Socket {
            internal int joint;
            internal Vector3 offset;
            internal Vector3[] samples;
        }
        internal float displayScale=1,displayY,rate=1;
        internal Span[] clips;
        internal Socket attack,cast;
        internal int channels;
        internal float[] mix;
        internal float[][] visibility;
    }
    static Texture2D dawnIcon;
    internal static Texture2D DawnPortrait(){
        if(dawnIcon)return dawnIcon;
        try{return dawnIcon=Texture("HawkAureole",false,true);}
        catch(Exception ex){if(reported.Add("HawkAureole"))Debug.LogWarning("CF_DAWN_ICON "+ex.Message);return null;}
    }
    // Dense MRH1 deltas are streamed in one shape at a time: no complete
    // uncompressed copy of the morph set or managed arrays per actor.
    static JObject ReadCorrections(string raw,Motion motion,Mesh mesh){
        var id=raw+"Shape";
        var data=Read(id,true);
        Require(data.Length>=8&&BitConverter.ToUInt32(data,0)==0x3148524dU,"Dawnwatch shape header");
        using var source=new MemoryStream(data,8,data.Length-8,false);
        using var stream=new DeflateStream(source,CompressionMode.Decompress);
        using var reader=new BinaryReader(stream);
        int hlen=reader.ReadInt32();Require(hlen>0&&hlen<1048576,"Dawnwatch shape metadata");
        var meta=JObject.Parse(System.Text.Encoding.UTF8.GetString(reader.ReadBytes(hlen)));
        int n=(int)meta["vertices"],k=(int)meta["targets"],f=(int)meta["frames"];
        Require((string)meta["raw"]==id&&n==mesh.vertexCount&&k>0&&k<=256&&f>0&&f<=12000,"Dawnwatch shape identity");
        long count=4L+hlen+4L*k*(3L*n+f);
        Require(count==BitConverter.ToInt32(data,4)&&count<=268435456,"Dawnwatch shape size");
        int length=12*n;var bytes=new byte[Math.Max(length,4*f*k)];
        void Transfer(float[] output){
            int size=4*output.Length;
            for(int i=0;i<size;){int got=stream.Read(bytes,i,size-i);Require(got>0,"Dawnwatch curve truncated");i+=got;}
            Buffer.BlockCopy(bytes,0,output,0,size);
        }
        var delta=new Vector3[n];var xyz=new float[3*n];
        for(int i=0;i<k;i++){
            Transfer(xyz);
            for(int j=0;j<n;j++)delta[j]=Point(xyz,j);
            mesh.AddBlendShapeFrame("Dawn"+i,100f,delta,null,null);
        }
        motion.channels=k;motion.mix=new float[f*k];Transfer(motion.mix);
        Require(stream.ReadByte()==-1,"Dawnwatch curve remainder");
        return meta;
    }
    static Motion DawnData(string raw,JObject header,SkinnedMeshRenderer skin,Mesh mesh){
        var result=new Motion{
            displayScale=Mathf.Clamp((float?)header["displayScale"]??1,.5f,1.8f),
            displayY=Mathf.Clamp((float?)header["displayY"]??0,-3,3)};
        var parts=(JArray)header["parts"];
        bool hasShape=(bool?)header["dawnShape"]??false;
        var meta=hasShape?ReadCorrections(raw,result,mesh):header;
        var clips=meta["clips"] as JArray;
        result.clips=clips==null?Array.Empty<Motion.Span>():clips.Select(c=>new Motion.Span{name=(string)c["name"],first=(int)c["first"],last=(int)c["last"]}).ToArray();
        int frames=result.clips.Length==0?0:1+result.clips.Max(c=>c.last);
        Require(result.clips.All(c=>c.first>=0&&c.last>=c.first&&c.last<12000)&&(!hasShape||frames==(int)meta["frames"]),"Dawnwatch clip bounds");
        var bones=skin.bones;
        Motion.Socket Anchor(JToken spec){
            if(!(spec is JObject))return null;
            int k=Array.FindIndex(bones,b=>b&&b.name==(string)spec["bone"]);
            Require(k>=0,"Dawnwatch joint: "+(string)spec["bone"]);
            var a=new Motion.Socket{joint=k,offset=Point(spec["offset"].Values<float>().ToArray(),0)};
            if(spec["samples"] is JArray samples&&samples.Count>0){
                Require(samples.Count==frames,"Dawnwatch socket curve");
                a.samples=samples.Select(v=>Point(v.Values<float>().ToArray(),0)).ToArray();
            }
            return a;
        }
        result.attack=Anchor(header["socket"]);result.cast=Anchor(header["castSocket"]);
        if(raw=="n022"||raw=="n023"){
            float release=(float?)header["attackReleaseFrame"]??(raw=="n022"?20:21);
            result.rate=release/(30f*.72f);
        }
        for(int i=0;i<parts.Count;i++)if(parts[i]["visibility"] is JArray values){
            result.visibility??=new float[parts.Count][];
            Require(values.Count==frames&&frames>0,"Dawnwatch visibility curve");
            result.visibility[i]=values.Values<float>().ToArray();
        }
        return result;
    }
}
internal sealed class DawnwatchRig:MonoBehaviour {
    sealed class Lane {
        internal AnimationState state;
        internal int first,last;
    }
    MeridianHuman.Motion links;
    SkinnedMeshRenderer skin;
    Transform[] bones;
    PcModel owner;
    Lane[] lanes;
    float[] mix,last;
    bool initial=true;
    struct Rest {
        internal Vector3 position,scale;
        internal Quaternion rotation;
    }
    Rest[] restBones;
    // Death can key extra channels (notably all four wheels of the
    // ballista). Stand need not key them. Restore only this skin's joints
    // when an actor is reused; leave world position/facing to the presenter.
    internal void ResetRig(){
        if(restBones==null)return;
        for(int i=0;i<restBones.Length;i++){
            bones[i].localPosition=restBones[i].position;
            bones[i].localRotation=restBones[i].rotation;
            bones[i].localScale=restBones[i].scale;
        }
    }
    internal bool HasVisibility=>links.visibility!=null;
    internal float AttackRate=>links.rate;
    internal static void Attach(PcModel actor,SkinnedMeshRenderer renderer,MeridianHuman.Motion m){
        if(m==null)return;
        var a=actor.gameObject.AddComponent<DawnwatchRig>();
        a.owner=actor;a.links=m;a.skin=renderer;a.bones=renderer.bones;actor.dawn=a;
        a.restBones=a.bones.Select(b=>new Rest{position=b.localPosition,rotation=b.localRotation,scale=b.localScale}).ToArray();
        if(m.channels>0){a.mix=new float[m.channels];a.last=new float[m.channels];}
        var basis=actor.transform.Find("Classic size");
        if(basis){basis.localScale*=m.displayScale;basis.localPosition+=Vector3.up*m.displayY;}
    }
    bool Ready(){
        if(lanes!=null)return true;
        if(!owner||!owner.animatedRoot)return false;
        var anim=owner.animatedRoot.GetComponent<Animation>();if(!anim)return false;
        lanes=new Lane[links.clips.Length];
        for(int i=0;i<lanes.Length;i++){
            var clip=links.clips[i];
            lanes[i]=new Lane{state=anim[clip.name],first=clip.first,last=clip.last};
        }
        return true;
    }
    static void Sample(Lane lane,out int i,out int j,out float k){
        var state=lane.state;
        bool loop=state.wrapMode==WrapMode.Loop;
        int n=lane.last-lane.first;
        float frame=loop?Mathf.Repeat(state.normalizedTime,1)*Mathf.Min(n+1,state.length*30f):Mathf.Clamp(state.time*30f,0,n);
        int index=Mathf.FloorToInt(frame);
        i=lane.first+Mathf.Min(index,n);j=i==lane.last?(loop?lane.first:i):i+1;k=frame-index;
    }
    internal bool Visible(int index,AnimationState state,out float value){
        value=1;
        if(links.visibility==null||index<0||index>=links.visibility.Length||links.visibility[index]==null||!Ready())return false;
        foreach(var lane in lanes)if(lane.state==state){
            Sample(lane,out var i,out var j,out var t);
            value=links.visibility[index][t>.9999f?j:i];
            if(value>.5f&&state.weight<.999f&&(owner.raw=="n022"||owner.raw=="n023")){
                // A stowed arrow may still be under the character while the
                // preceding animation is blended out. Never show that transit.
                foreach(var prev in lanes){
                    if(prev==lane||prev.state==null||!prev.state.enabled||prev.state.weight<=.001f)continue;
                    Sample(prev,out int a,out int b,out float u);
                    if(prev.state.name.StartsWith("Attack",StringComparison.Ordinal)||links.visibility[index][u>.9999f?b:a]<.5f){value=0;break;}
                }
            }
            return true;
        }
        return false;
    }
    internal bool Point(bool cast,out Vector3 point){
        point=default;
        if(!owner||!owner.isActiveAndEnabled||!skin||!skin.enabled||owner.TerminalPose)return false;
        var anchor=cast?links.cast??links.attack:links.attack;
        if(anchor==null||!bones[anchor.joint])return false;
        var offset=anchor.offset;
        if(anchor.samples!=null&&Ready()){
            float weight=0;var sample=Vector3.zero;
            foreach(var lane in lanes){
                var state=lane.state;if(state==null||!state.enabled||state.weight<=.0001f)continue;
                Sample(lane,out var i,out var j,out var t);
                sample+=Vector3.Lerp(anchor.samples[i],anchor.samples[j],t)*state.weight;
                weight+=state.weight;
            }
            if(weight>.0001f)offset=sample/weight;
        }
        point=bones[anchor.joint].TransformPoint(offset);
        return (point-owner.transform.position).sqrMagnitude<324;
    }
    internal void UpdatePose(){
        if(!skin||links.channels<1||!Ready())return;
        Array.Clear(mix,0,mix.Length);
        foreach(var lane in lanes){
            var state=lane.state;if(state==null||!state.enabled||state.weight<=.0001f)continue;
            Sample(lane,out var i,out var j,out var t);
            i*=mix.Length;j*=mix.Length;
            for(int k=0;k<mix.Length;k++)mix[k]+=Mathf.Lerp(links.mix[i+k],links.mix[j+k],t)*state.weight;
        }
        for(int k=0;k<mix.Length;k++){
            if(Mathf.Abs(mix[k]-last[k])<.00001f)continue;
            skin.SetBlendShapeWeight(k,100*mix[k]);last[k]=mix[k];
        }
    }
    void LateUpdate(){if(skin&&(initial||skin.isVisible)){UpdatePose();initial=false;}}
}
public sealed partial class PcGame {
    // All coordinates below are presentation only. In particular a returning
    // glaive is born at the preceding victim, not at the original caster.
    // The Reforged ballista missile asset omits Classic's 90-degree
    // Facing node: it is authored nose along -X, not along Unity's +Z.
    // Only alter the instance's mesh child, not movement or the shared prefab.
    static bool DawnBolt(string key,ClassicProjectileModel model)=>key=="e005"&&model&&model.geometry&&
        model.key=="fx_34456e8eac75"&&model.geometry.transform.parent==model.transform;
    internal static void FitDawnBolt(string key,ClassicProjectileModel model){
        if(!DawnBolt(key,model))return;
        var body=model.geometry.transform;
        body.localRotation=Quaternion.Euler(0,90,0);
        body.localScale=Vector3.one*.543f;
    }
    bool DawnArrow(string key,ClassicProjectileModel model)=>
        (key=="n022"||key=="n023")&&model&&model.geometry&&model.key=="fx_57860be9e4be"&&HdModels.Active;
    bool DawnShaft(string key,ClassicProjectileModel model)=>DawnBolt(key,model)||DawnArrow(key,model);
    void FitDawnArrow(string key,ClassicProjectileModel model){
        if(!DawnArrow(key,model))return;
        // Anchor at the painted tip. In these two animation sets the
        // physical arrow lengths immediately before release are different.
        float length=key=="n022"?1.38583f:1.76492f;
        float scale=length/1.99229f;
        var body=model.geometry.transform;
        body.localScale=new Vector3(scale,key=="n022"?.46f:.51f,scale);
        body.localPosition=Vector3.back*(1.68583f*scale);
        model.UsePalette(new Color(1.47f,1.27f,.92f));
    }
    static bool DawnRanged(string raw)=>raw is "n022" or "n023" or "h07B" or "h00W" or "h00U" or "e005" or "n01Y";
    sealed class DawnLaunch { internal Vector3 point; }
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<HumanMatch.Shot,DawnLaunch> dawnMarks=
        new System.Runtime.CompilerServices.ConditionalWeakTable<HumanMatch.Shot,DawnLaunch>();
    static bool DawnPoint(PcModel actor,bool cast,out Vector3 point){
        point=default;
        return actor&&actor.reforged&&actor.dawn&&actor.dawn.Point(cast,out point);
    }
    bool DawnStart(HumanMatch.Shot shot,out Vector3 point){
        point=default;
        if(shot==null||shot.reflections!=0||shot.nightSeen!=null||shot.nightSecondary||shot.fromBuilding||shot.spell||
           shot.kind!=3&&shot.kind!=2&&shot.kind!=4||shot.line<0||shot.line>=match.Lines.Length)return false;
        string raw=match.Lines[shot.line].unit;
        if(!DawnRanged(raw))return false;
        string key=shot.weapon?.missile;
        bool healing=shot.kind==4&&key=="elven_beam:HWPB"&&(raw=="h00W"||raw=="h07B");
        if(shot.kind==4&&!healing)return false;
        if(dawnMarks.TryGetValue(shot,out var saved)){point=saved.point;return true;}
        if(shot.age>.11f||shot.hit&&!healing||!FogVisible(shot.start)||
           !units.TryGetValue(shot.sourceId,out var actor)||!actor||actor.raw!=raw)return false;
        bool cast=healing||key=="elven:A08U"&&raw=="n01Y"||key=="elven:A010"&&raw=="h00W";
        if(!DawnPoint(actor,cast,out point))return false;
        dawnMarks.Add(shot,new DawnLaunch{point=point});return true;
    }
    Vector3 DawnSample(HumanMatch.Shot shot,float fraction){
        var point=PcShotView.Position(shot,fraction,World);
        return DawnStart(shot,out var launch)?point+(launch-World(shot.start)-Vector3.up*shot.startHeight)*(1f-fraction):point;
    }
    // Snapshot rows carry no shooter id. Resolve only the first visible sample
    // with an unambiguous owner, never a hidden or already-impacted flight.
    static void QueueDawn(ProjectileTrack track,JObject row,Vector3 start,int side){
        string id=(string)row["roster_art"];
        bool cast=(string)row["elf_art"]=="solar";
        if(cast)id="n01Y";
        else if((string)row["elf_art"]=="phoenix"&&(string)row["path"]=="elven:A010"){id="h00W";cast=true;}
        if(!DawnRanged(id)||row["t"]==null||row["tower_raw"]!=null||row["origin"] is not JArray p||p.Count!=3)return;
        int team=(int)row["t"];if(team<0||team>1)return;
        track.dawnPending=true;track.dawnRaw=id;track.dawnCast=cast;
        track.dawnSide=team==(side==1?1:0)?0:1;track.dawnFrom=start;
    }
    void ResolveDawn(ProjectileTrack track){
        track.dawnPending=false;
        if(match==null||!HdModels.Active||projectileRender-track.born>.115f||projectileRender>=track.orcImpact)return;
        Vector2 start=new Vector2(track.dawnFrom.x,-track.dawnFrom.z);
        if(!FogVisible(start))return;
        PcModel single=null;
        foreach(var u in match.Units){
            if(u.hp<=0||HumanMatch.SideOf(u.team)!=track.dawnSide||match.Lines[u.kind].unit!=track.dawnRaw)continue;
            if((PresentedNetworkActor(u.id,u.position)-start).sqrMagnitude>.36f)continue;
            if(!units.TryGetValue(u.id,out var actor)||!actor||!actor.isActiveAndEnabled||!CanSeeUnit(u))continue;
            if(single)return;
            single=actor;
        }
        if(!single||!DawnPoint(single,track.dawnCast,out var point))return;
        track.dawnDelta=point-track.dawnFrom;
    }
    ProjectileMotion.Pose DawnView(ProjectileTrack track,float stamp){
        var pose=OrcViewSample(track,stamp);
        if(track.dawnPending&&projectileRender>=track.born)ResolveDawn(track);
        if(track.dawnDelta.sqrMagnitude>.000001f){
            float end=Mathf.Min(track.orcImpact,track.born+track.orcFlight);
            float progress=Mathf.Clamp01((stamp-track.born)/Mathf.Max(.001f,end-track.born));
            pose.position+=track.dawnDelta*(1-progress);
        }
        return pose;
    }
}
}
