using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CastleFight {
// Port of scripts/network/snapshot_stream.gd, PROTOCOL 1 / build 0.6.17.
// Effects are transient; consumers own the returned clone and can retain it safely.
public sealed class SnapshotStream {
    JObject baseline; public int Sequence {get;private set;}
    public bool WaitingFull {get;private set;}
    static readonly string[] Transient={"type","seq","base","full","effects","_changes"};
    public void Reset(){baseline=null;Sequence=0;WaitingFull=false;}
    static JObject State(JObject wire) {
        var result=(JObject)wire.DeepClone();foreach(string k in Transient)result.Remove(k);return result;
    }
    static bool Merge(JObject target,JObject patch) {
        if(target==null||patch==null||!(patch["remove"] is JArray removes)||!(patch["set"] is JObject sets))return false;
        foreach(var key in removes) {
            if(key.Type!=JTokenType.String)return false;
            target.Remove((string)key);
        }
        foreach(var item in sets.Properties()) {
            if(item.Value is JObject box) {
                if(box["$"] is JObject nested) {
                    var child=target[item.Name] as JObject ?? new JObject();
                    if(!Merge(child,nested))return false;
                    target[item.Name]=child;
                }else if(box["="]!=null)target[item.Name]=box["="].DeepClone();
                else return false;
            }else target[item.Name]=item.Value.DeepClone();
        }
        return true;
    }
    public JObject Decode(JObject wire) {
        if(wire==null)return null;
        string type=(string)wire["type"];
        if(type=="snapshot") {baseline=State(wire);Sequence=(int?)wire["seq"]??0;WaitingFull=false;}
        else if(type=="snapshot_delta") {
            if(WaitingFull||baseline==null||(int?)wire["base"]!=Sequence||(int?)wire["seq"]!=Sequence+1) {WaitingFull=true;return null;}
            // Transactional update: reject a broken row without corrupting the last valid state.
            var next=(JObject)baseline.DeepClone();
            if(!(wire["patch"] is JObject patch)||!Merge(next,patch)||!(wire["tables"] is JObject tables)) {WaitingFull=true;return null;}
            foreach(var table in tables.Properties()) {
                if(!(table.Value is JObject tablePatch)||!(next[table.Name] is JArray existing)||
                    !(tablePatch["remove"] is JArray tableRemoves)||!(tablePatch["update"] is JArray tableUpdates)) {WaitingFull=true;return null;}
                var rows=new Dictionary<long,JObject>(existing.Count);
                foreach(var token in existing) {
                    if(!(token is JObject r)||!(r["id"] is JValue ridVal)||ridVal.Type!=JTokenType.Integer) {WaitingFull=true;return null;}
                    long rid=(long)ridVal;
                    if(rows.ContainsKey(rid)) {WaitingFull=true;return null;}
                    rows.Add(rid,r);
                }
                foreach(var idToken in tableRemoves) {
                    if(!(idToken is JValue idVal)||idVal.Type!=JTokenType.Integer) {WaitingFull=true;return null;}
                    rows.Remove((long)idVal);
                }
                foreach(var updateToken in tableUpdates) {
                    if(!(updateToken is JObject update)||!(update["id"] is JValue idVal)||idVal.Type!=JTokenType.Integer) {WaitingFull=true;return null;}
                    long id=(long)idVal;
                    if(update["new"] is JObject value) rows[id]=(JObject)value.DeepClone();
                    else if(rows.TryGetValue(id,out var row)&&update["patch"] is JObject rowPatch&&Merge(row,rowPatch)) {}
                    else {WaitingFull=true;return null;}
                }
                next[table.Name]=new JArray(rows.Values);
            }
            baseline=next;Sequence=(int)wire["seq"];
        } else return null;
        var result=(JObject)baseline.DeepClone();result["effects"]=wire["effects"]?.DeepClone()??new JArray();return result;
    }
}
}
