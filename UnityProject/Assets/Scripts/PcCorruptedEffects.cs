using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    JObject corruptedFxIndex;
    readonly Dictionary<string,GameObject> corruptedFxPrefabs=new Dictionary<string,GameObject>();
    readonly Dictionary<string,PcModel> corruptedAttachments=new Dictionary<string,PcModel>();
    readonly HashSet<string> corruptedWanted=new HashSet<string>();
    void LoadCorruptedArt(){if(corruptedFxIndex!=null)return;var asset=ContentResources.Load<TextAsset>("corrupted-fx-index");corruptedFxIndex=asset?JObject.Parse(asset.text):new JObject();}
    GameObject CorruptedFx(string key,int team){if(string.IsNullOrEmpty(key))return null;string id=key+"-"+team;if(!corruptedFxPrefabs.TryGetValue(id,out var prefab)){prefab=ContentResources.Load<GameObject>("CorruptedFx/"+id);corruptedFxPrefabs[id]=prefab;}return prefab;}
    void ResolveCorruptedDefaultColors(){LoadCorruptedArt();if(!(corruptedFxIndex["defaultWhite"] is JObject defaults))return;foreach(var p in defaults.Properties())for(int team=0;team<2;team++){var prefab=CorruptedFx(p.Name,team);if(!prefab)continue;foreach(var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>())foreach(int i in (JArray)p.Value){var m=skin.sharedMaterials[i];if(m&&!m.mainTexture)m.mainTexture=Texture2D.whiteTexture;}}}
    GameObject CorruptedMissile(HumanMatch.Shot shot){if(match==null)return null;LoadCorruptedArt();string key=null;if((shot.weapon?.missile??"").StartsWith("corrupted:"))key=(string)corruptedFxIndex["visuals"]?[shot.weapon.missile.Substring(10)]?["missile"]?[0]?["key"];else {string raw=shot.sourceId>=0?match.Units.FirstOrDefault(u=>u.id==shot.sourceId) is HumanMatch.Unit u?match.Lines[u.kind].unit:null:null;key=(string)corruptedFxIndex["weapons"]?[raw+"_1"];if(key==null&&shot.line>=0&&shot.line<match.Lines.Length)key=(string)corruptedFxIndex["weapons"]?[match.Lines[shot.line].building+"_1"]??(string)corruptedFxIndex["weapons"]?[match.Lines[shot.line].unit+"_1"];}return CorruptedFx(key,shot.team);}
    void PlaceCorrupted(HashSet<string> wanted,string id,string key,int team,Vector3 point,Vector2 direction=default,float elapsed=-1){if(TryPlaceHdArt040(id,key,team,point,direction,elapsed)){MarkHdPulse040(id);return;}var prefab=CorruptedFx(key,team);if(!prefab)return;wanted.Add(id);if(!corruptedAttachments.TryGetValue(id,out var model)||!model||model.raw!=key){
            if(model){model.gameObject.SetActive(false);Destroy(model.gameObject);}
            model=Instantiate(prefab,visuals.transform).GetComponent<PcModel>();if(!model.particleOnly&&model.clips.Length>0)model.Play(model.clips.Any(c=>c.name.StartsWith("Stand"))?"Stand":model.clips[0].name);corruptedAttachments[id]=model;}model.transform.position=point;if(direction.sqrMagnitude>0)model.Face(direction);}
    void CorruptedBuff(HashSet<string> wanted,string prefix,PcModel view,int team,string ability) {
        if(!(corruptedFxIndex["visuals"]?[ability]?["buff"] is JArray layers))return;
        for(int i=0;i<layers.Count;i++) {
            var art=layers[i];
            string id=prefix+"-"+ability+"-"+i;
            PlaceCorrupted(wanted,id,(string)art["key"],team,RaceEffectAnchor(view,(string)art["attach"],corruptedFxIndex,false));
            if(ability is "A04M" or "A051" or "A053" or "A058"&&corruptedAttachments.TryGetValue(id,out var effect)&&effect) {
                var line=match.Lines.FirstOrDefault(l=>l.building==view.raw||l.unit==view.raw);
                float native=line==null?1:HumanMatch.F(line.building==view.raw?line.buildingStats:line.stats,"model_scale",1);
                effect.transform.localScale=Vector3.one*native/Mathf.Max(.001f,view.animatedRoot.transform.localScale.x);
            }
        }
    }

    void RenderCorruptedEffects() {
        LoadCorruptedArt();
        var wanted=corruptedWanted;
        wanted.Clear();
        foreach(var u in match.Units)if(u.hp>0&&units.TryGetValue(u.id,out var view)&&ShowUnitArt036(u,view)) {
            view.transform.position+=Vector3.up*match.CorruptedLift(u);
            foreach(string ability in u.abilities)
                if(ability is "A053" or "A058")CorruptedBuff(wanted,"innate-"+u.id,view,u.team,ability);
            foreach(string ability in u.auraIds)
                if(ability!="A05F"||!u.auraIds.Contains("A05G"))CorruptedBuff(wanted,"status-"+u.id,view,u.team,ability);
            foreach(var effect in u.effects)
                if(effect.left>0&&!u.auraIds.Contains(effect.id))
                    CorruptedBuff(wanted,"status-"+u.id,view,u.team,effect.id=="corrupted_impale_air"?"A0AF":effect.id);
            int aspect=match.Aspects[u.team];
            if(match.TeamCorrupted[u.team]&&aspect>=0&&aspect<AspectCount(BattleOwnerRace(u.team))&&match.HasCorruptedAura(u)) {
                var art=AspectOptions(BattleOwnerRace(u.team))[aspect]["visual"]?["buff"];
                PlaceCorrupted(wanted,"aspect-"+u.id,(string)art?["key"],u.team,view.transform.position);
            }
        }
        foreach(var h in match.Huts)if(huts.TryGetValue(h.id,out var view)){
            foreach(string ability in match.Lines[h.kind].abilities.Where(id=>id=="A04M"||id=="A051"))CorruptedBuff(wanted,"building-"+h.id,view,h.team,ability);
            int i=0;foreach(var row in corruptedFxIndex["decorations"]?[match.Lines[h.kind].building] as JArray??new JArray()){string raw=(string)row[0];foreach(var art in corruptedFxIndex["visuals"]?["corrupted_decor_"+raw]?["effect"] as JArray??new JArray()){var point=view.transform.TransformPoint(new Vector3((float)row[2]/30,raw=="h04J"?-20f/30:raw=="h09Z"?50f/30:0,-(float)row[3]/30));string id="decor-"+h.id+"-"+i++;PlaceCorrupted(wanted,id,(string)art["key"],h.team,point);if(corruptedAttachments.TryGetValue(id,out var effect)){effect.transform.rotation=view.transform.rotation*Quaternion.Euler(0,90-(float)row[1],0);var profile=corruptedFxIndex["decorProfiles"]?[raw];effect.transform.localScale=Vector3.one*HumanMatch.F(profile,"scale",1);var tint=(JArray)profile?["tint"];if(tint!=null)foreach(var renderer in effect.GetComponentsInChildren<SkinnedMeshRenderer>())for(int m=0;m<renderer.sharedMaterials.Length;m++){var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block,m);block.SetColor("_Tint",new Color((float)tint[0],(float)tint[1],(float)tint[2],(float)tint[3]));renderer.SetPropertyBlock(block,m);}}}}
        }
        foreach(var wave in match.CorruptedWaves){string key=(string)corruptedFxIndex["visuals"]?["A04X"]?["missile"]?[0]?["key"];PlaceCorrupted(wanted,"wave-"+wave.id,key,wave.team,World(wave.origin+wave.direction*wave.distance)+Vector3.up,wave.direction);}
        foreach(var pulse in match.Pulses){if(!ShowLegacyPulse036(pulse))continue;if(!(pulse.fx??"").StartsWith("corrupted:"))continue;var split=pulse.fx.Split(':');if(split.Length!=3)continue;int i=0;var key=split[1]=="death_blast"?"incinerate_blast":split[1];
            if(key is "rot" or "parasite" or "wave") {
                string artKey=key=="rot"?"fx_c71c2a84f3cc":key=="parasite"?"fx_9980c2dc9e44":"fx_6adaf7eee981";
                var heading=key=="wave"?pulse.position-pulse.visualSourcePosition:Vector2.zero;
                string id="pulse-"+pulse.id+"-0";
                PlaceCorrupted(wanted,id,artKey,0,World(pulse.position)+Vector3.up*(key=="wave"?1:0),heading,elapsed:pulse.age);
                MarkPulse036(pulse.id,wanted,id);
                continue;
            }
            JArray art=corruptedFxIndex["visuals"]?[key]?[split[2]] as JArray;
            if(art==null)continue;foreach(var row in art){string id="pulse-"+pulse.id+"-"+i++;PlaceCorrupted(wanted,id,(string)row["key"],0,World(pulse.position),elapsed:pulse.age);MarkPulse036(pulse.id,wanted,id);}}
        foreach(string id in corruptedAttachments.Keys.Where(id=>!wanted.Contains(id)).ToArray()){if(corruptedAttachments[id])Destroy(corruptedAttachments[id].gameObject);corruptedAttachments.Remove(id);}
    }
    void AuditCorruptedParticles(){int count=0;foreach(var prefab in ContentResources.LoadAll<GameObject>("CorruptedFx"))foreach(var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>()){var material=renderer.sharedMaterial;if(!material||!material.shader||!material.shader.isSupported||!material.mainTexture)throw new InvalidOperationException("Invalid Corrupted particle material: "+prefab.name);count++;}Debug.Log("CF_CORRUPTED_PARTICLE_AUDIT_PASS materials="+count);}
    void ClearCorruptedViews(){corruptedAttachments.Clear();}
}
}
