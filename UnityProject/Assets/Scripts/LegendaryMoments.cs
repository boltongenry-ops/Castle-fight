using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    // Measured in authority ticks, independent of the frozen simulation clock.
    public const float LegendSeconds=4.2f;
    internal sealed class Legend {
        internal int serial,owner,kind;
        internal float age;
    }
    readonly Queue<Legend> pendingLegends=new Queue<Legend>();
    int legendSerial;
    internal Legend Reveal { get; private set; }
    public bool LegendActive=>Reveal!=null&&!Finished;

    void AnnounceLegend(Hut h) {
        if(NetworkReplica||!h.paid||Lines[h.kind].slots<=0)return;
        var cue=new Legend{serial=++legendSerial,owner=h.team,kind=h.kind};
        if(Reveal==null)Reveal=cue;
        else pendingLegends.Enqueue(cue);
    }
    internal void AdvanceLegend(float dt) {
        if(NetworkReplica||!LegendActive||dt<=0)return;
        Reveal.age+=dt;
        if(Reveal.age+.0001f>=LegendSeconds)
            Reveal=pendingLegends.Count>0?pendingLegends.Dequeue():null;
    }
    internal JObject LegendPacket()=>new JObject{
        ["seq"]=Reveal.serial,["owner"]=Reveal.owner,
        ["raw"]=Lines[Reveal.kind].building,["age"]=Reveal.age
    };
    internal void ReceiveLegend(JObject cue,int owner) {
        if(cue==null||owner<0||owner>=OwnerCount){Reveal=null;return;}
        int seq=(int?)cue["seq"]??0;
        if(seq<=0||seq<legendSerial||seq==legendSerial&&Reveal==null)return;
        if(seq>legendSerial){
            legendSerial=seq;
            Reveal=new Legend{serial=seq,owner=owner,kind=Kind((string)cue["raw"])};
        }
        Reveal.age=Mathf.Clamp((float?)cue["age"]??0,Reveal.age,LegendSeconds);
    }
}
}
