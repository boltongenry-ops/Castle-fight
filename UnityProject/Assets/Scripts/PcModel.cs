using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace CastleFight {
public sealed class PcModel : MonoBehaviour {
    internal bool DemonicTwinSkin {get;set;}
    internal Transform AcidMuzzle {get;private set;}
    public bool reforged,particleOnly;public string appearanceKey;public GameObject animatedRoot;public string raw,animationProperties;public AnimationClip[] clips;public float godotHeight,visualScale=1;
    Animation player;NativeAppearance appearance;string pose;int previousAttack=-1;
    internal bool TerminalPose=>pose!=null&&pose.StartsWith("Death",StringComparison.Ordinal);
    AnimationState rosterSpell;
    public bool SetEffectTint(Color? tint){
        if(!appearance)return false;
        appearance.SetEffectTint(tint);
        return true;
    }
    bool restorePose;
    internal void SampleEchoPose(PcModel source,float attackAge){
        if(!player||!source||!source.player)return;
        string requested=attackAge>=0?"Attack":source.pose?.StartsWith("Attack")==true?"Stand":source.pose??"Stand";
        var clip=Choose(requested);if(!clip)return;
        var state=player[clip.name];
        if(pose!=requested){pose=requested;player.Play(clip.name);if(appearance)appearance.SetClip(clip.name);}
        player.Play(clip.name);
        float time=attackAge>=0?attackAge:source.player[source.Choose(requested)?.name??clip.name]?.time??0;
        state.time=attackAge>=0?Mathf.Min(time,clip.length):Mathf.Repeat(time,Mathf.Max(.01f,clip.length));
        player.Sample();player.Stop();
    }
    static float RosterScale(string id){
        switch(id){
            case "bU00": case "bU01": case "bU03": case "pU01": case "pU15": return 1.16f;
            case "bU02": case "bU04": case "bU07": case "nP0E": case "nP0F": case "pU02": case "pU14": return 1.25f;
            case "bU05": case "bU09": case "bU10": case "bU11": case "bU12": case "bU13": case "bU14": case "pU05": case "pU18": case "nP0G": return 1.4f;
            case "bU06": case "bU08": case "pU03": return 1.22f;
            case "pU04": case "pU17": return 1.8f;
            case "pU06": return .50f;
            case "nP07": case "nP08": case "nP0B": case "nP0C": case "cU06": case "cU16": return 1.12f;
            case "cU05": case "cU15": return 1.08f;
            case "o003": case "o00F": return 0.84f;
            case "o009": return 0.76f;
            default:return 1f;
        }
    }
    Material soulHalo;
    void PrepareSoulTower(){
        // The classic ziggurat carries its radial glow on Plane03/Plane05 (surface 3).
        var skin=animatedRoot.GetComponentInChildren<SkinnedMeshRenderer>();
        if(!skin)return;
        var materials=skin.sharedMaterials;
        if(materials.Length<=3||!materials[3]||!materials[3].HasProperty("_DstBlend"))return;
        soulHalo=new Material(materials[3]);
        soulHalo.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.One);
        soulHalo.SetInt("_ZWrite",0);
        materials[3]=soulHalo;
        skin.sharedMaterials=materials;
    }
    void OnDestroy(){if(soulHalo)Destroy(soulHalo);}
    void Awake() {
        if(raw==HumanMatch.NerubSiegeUnit&&animatedRoot)
            AcidMuzzle=animatedRoot.transform.Find("Siege Crawler rig/Hull/AcidMuzzle");
        float rosterScale=appearanceKey!=null&&appearanceKey.StartsWith("yalorol-",StringComparison.Ordinal)?
            raw switch {"bU00"=>.88f,"bU01"=>.90f,"bU02"=>.97f,"bU03"=>.89f,"bU04"=>.95f,
                "bU06"=>1.46f,"bU10"=>1.46f,_=>RosterScale(raw)}:RosterScale(raw);
        if(rosterScale!=1f){transform.localScale*=rosterScale;godotHeight*=rosterScale;}
        if(particleOnly||appearanceKey=="blackhand"&&clips.Length==0)return;
        foreach(var animator in GetComponentsInChildren<Animator>())animator.enabled=false;
        player=animatedRoot.GetComponent<Animation>();if(!player)player=animatedRoot.AddComponent<Animation>();
        foreach(var clip in clips)player.AddClip(clip,clip.name);
        player.cullingType=reforged?AnimationCullingType.BasedOnRenderers:AnimationCullingType.AlwaysAnimate;
        if(reforged)foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=raw is "bU07" or "bU08" or "nP0B" or "nP0C" or "cU03" or "cU13";
        if(appearanceKey!="pepe"&&appearanceKey!="blackhand"&&appearanceKey!=PandarenArt.Appearance&&appearanceKey!=PandarenArt.CentaurAppearance&&
            appearanceKey!=PcGame.NerubWeaverAppearance&&appearanceKey!=BlackHandArt.WorkerAppearance){
            appearance=animatedRoot.AddComponent<NativeAppearance>();
            appearance.Configure(string.IsNullOrEmpty(appearanceKey)?raw:appearanceKey,player);
        }
        if(!reforged&&ClassicWispBody040.IsWisp(raw))gameObject.AddComponent<ClassicWispBody040>();
        if(raw=="h01O"&&!reforged)PrepareSoulTower();
        Play("Stand");
    }
    void OnDisable(){
        restorePose=true;
        SampleRosterSpell(null,0);
    }
    internal void SampleRosterSpell(string requested,float age){
        if(!player)return;
        var state=string.IsNullOrEmpty(requested)||!player.GetClip(requested)?null:player[requested];
        if(state!=null&&age>=state.length)state=null;
        if(rosterSpell!=null&&rosterSpell!=state)rosterSpell.enabled=false;
        rosterSpell=state;
        if(state==null)return;
        state.layer=1;
        state.wrapMode=WrapMode.ClampForever;
        state.speed=0;
        state.enabled=true;
        state.time=Mathf.Max(0,age);
        state.weight=Mathf.Min(Mathf.Clamp01(age/.07f),Mathf.Clamp01((state.length-age)/.13f));
    }
    internal void PlayStride(string requested,float movementSpeed,float stride){
        if(!player||!player.isActiveAndEnabled)return;
        AnimationClip clip=Choose(requested);
        if(!clip)return;
        float cyclesPerSecond=Mathf.Min(raw=="h00C"?2.95f:3.40f,
            Mathf.Max(0,movementSpeed)/(stride*Mathf.Max(.01f,transform.localScale.x)));
        PlayClip(requested,clip,clip.length*cyclesPerSecond,0);
    }

    public void Play(string requested,float speed=1,int attackSerial=0) {
        if(particleOnly||!player||!player.isActiveAndEnabled)return;var clip=Choose(requested);
        if(!clip)return;
        if(requested=="Spell"&&appearanceKey==PandarenArt.CentaurAppearance&&(raw is "cU06" or "cU16"))
            speed=clip.length/.4f;
        PlayClip(requested,clip,speed,attackSerial);
    }

    void PlayClip(string requested,AnimationClip clip,float speed,int attackSerial){
        player[clip.name].speed=speed;
        bool once=requested.StartsWith("Attack")||requested.StartsWith("Spell")||requested.StartsWith("Birth"),terminal=requested.StartsWith("Death");
        if(!restorePose&&pose==requested&&(!once||attackSerial==previousAttack))return;
        previousAttack=attackSerial;pose=requested;player[clip.name].wrapMode=terminal||once?WrapMode.ClampForever:WrapMode.Loop;
        if(once)player[clip.name].time=0;
        if(restorePose){
            restorePose=false;
            player.Play(clip.name);
            player.Sample();
        }else if(player.isPlaying)player.CrossFade(clip.name,.12f);else player.Play(clip.name);
        if(appearance)appearance.SetClip(clip.name);
        if(!reforged&&ClassicWispBody040.IsWisp(raw)&&TryGetComponent<ClassicWispBody040>(out var wisp))
            wisp.SetClip(clip.name,!terminal&&!once);
    }
    static string[] Tokens(string value)=>(value??"").ToLowerInvariant().Split(new[]{' ', '-',','},StringSplitOptions.RemoveEmptyEntries);
    AnimationClip Choose(string requested) {
        var required=Tokens(requested);var properties=Tokens(animationProperties);
        var candidates=raw is "h074" or "h03C" or "h03B"?clips.Where(c=>c.name!="Spell Prayer"&&c.name!="Spell Raise"):clips;
        return candidates.Select(c=>new {clip=c,parts=Tokens(c.name)}).Where(v=>required.All(v.parts.Contains))
            .OrderByDescending(v=>properties.Count(v.parts.Contains)*100-v.parts.Count(p=>!int.TryParse(p,out _)&&!required.Contains(p)&&!properties.Contains(p))*10).Select(v=>v.clip).FirstOrDefault()
            ??candidates.FirstOrDefault(c=>c.name.StartsWith(requested.Split(' ')[0],StringComparison.OrdinalIgnoreCase));
    }
    public void SamplePose(){if(player)player.Sample();}
    public AnimationClip StandClip()=>Choose("Stand");
    public float ClassicHeight=>reforged&&godotHeight>0?godotHeight:appearance?appearance.AuthoredHeight*animatedRoot.transform.localScale.x:0;
    public bool HeadBounds(out Bounds result) {
        result=new Bounds();bool found=false;
        foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>()) {
            var headBones=skin.bones.Select((b,i)=>new {b,i}).Where(v=>v.b&&(v.b.name.ToLowerInvariant().Contains("head")||v.b.name.ToLowerInvariant().Contains("hd_anim"))&&!v.b.name.ToLowerInvariant().Contains("mount")&&!v.b.name.ToLowerInvariant().StartsWith("ride_")&&!v.b.name.ToLowerInvariant().Contains("horse")&&!v.b.name.ToLowerInvariant().Contains("gryphon")&&!v.b.name.ToLowerInvariant().Contains("ref")&&!v.b.name.ToLowerInvariant().Contains("over")).Select(v=>v.i).ToHashSet();
            if(headBones.Count==0)continue;var weights=skin.sharedMesh.boneWeights;var baked=new Mesh();skin.BakeMesh(baked,godotHeight>0);var vertices=baked.vertices;
            for(int i=0;i<vertices.Length&&i<weights.Length;i++) {var w=weights[i];float influence=(headBones.Contains(w.boneIndex0)?w.weight0:0)+(headBones.Contains(w.boneIndex1)?w.weight1:0)+(headBones.Contains(w.boneIndex2)?w.weight2:0)+(headBones.Contains(w.boneIndex3)?w.weight3:0);if(influence<.4f)continue;var point=BoundsVertex(skin,vertices[i]);if(!found){result=new Bounds(point,Vector3.zero);found=true;}else result.Encapsulate(point);}
            if(Application.isPlaying)Destroy(baked);else DestroyImmediate(baked);
        }
        return found;
    }
    public Bounds BodyBounds() {
        bool found=false;var result=new Bounds(transform.position,Vector3.zero);
        foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>())if(skin.enabled) {
            var baked=new Mesh();skin.BakeMesh(baked,godotHeight>0);var vertices=baked.vertices;var mats=skin.sharedMaterials;
            for(int s=0;s<baked.subMeshCount;s++) {
                if(appearanceKey!="pepe"&&appearanceKey!="blackhand"&&s<mats.Length&&mats[s].GetInt("_DstBlend")!=0)continue;if(godotHeight>0&&appearance&&!appearance.SurfaceVisible(s))continue;
                foreach(int index in baked.GetTriangles(s)){var point=BoundsVertex(skin,vertices[index]);if(!found){result=new Bounds(point,Vector3.zero);found=true;}else result.Encapsulate(point);}
            }
            Destroy(baked);
        }
        if(found)return result;
        foreach(var renderer in GetComponentsInChildren<Renderer>())if(renderer.enabled){
            if(!found){result=renderer.bounds;found=true;}else result.Encapsulate(renderer.bounds);
        }
        return result;
    }
    // Actor-relative axes in world units. Animation samples include the rider, wings, and tail.
    internal void SampleNetPose(Mesh scratch,List<Vector3> vertices,List<int> indices,HashSet<int> visible,
                                Renderer[] renderers,OrcNetFit sample,float floor) {
        sample.Begin(floor-transform.position.y);
        var toActor=Matrix4x4.TRS(transform.position,transform.rotation,Vector3.one).inverse;
        foreach(var renderer in renderers) {
            if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
            if(renderer is SkinnedMeshRenderer skin&&skin.sharedMesh) {
                skin.BakeMesh(scratch,godotHeight>0);
                scratch.GetVertices(vertices);
                var materials=skin.sharedMaterials;
                visible.Clear();
                for(int s=0;s<scratch.subMeshCount;s++) {
                    if(s<materials.Length&&!NetBodyMaterial(materials[s]))continue;
                    if(godotHeight>0&&appearance&&!appearance.SurfaceVisible(s))continue;
                    scratch.GetTriangles(indices,s);
                    foreach(int i in indices)visible.Add(i);
                }
                foreach(int i in visible)sample.Include(toActor.MultiplyPoint3x4(BoundsVertex(skin,vertices[i])));
            } else if(renderer is MeshRenderer rigid&&NetBodyMaterial(rigid.sharedMaterial)
                      &&rigid.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh) {
                var meshBounds=filter.sharedMesh.bounds;
                var toLocal=toActor*rigid.localToWorldMatrix;
                for(int i=0;i<8;i++) {
                    var offset=Vector3.Scale(meshBounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    sample.Include(toLocal.MultiplyPoint3x4(meshBounds.center+offset));
                }
            }
        }
    }

    static bool NetBodyMaterial(Material material)=>material&&
        (!material.HasProperty("_DstBlend")||material.GetInt("_DstBlend")!=(int)UnityEngine.Rendering.BlendMode.One);

    Vector3 BoundsVertex(SkinnedMeshRenderer skin,Vector3 point){
        // The tadpole's baked vertices already include its imported scale.
        if(raw!="pU06"&&(appearanceKey=="pepe"||appearanceKey=="blackhand"||reforged&&godotHeight>0))
            return skin.transform.TransformPoint(point);
        return skin.transform.position+skin.transform.rotation*point;
    }

    public void Face(Vector2 direction,bool instant=false) {
        if(direction.sqrMagnitude<.001f)return;
        // The source Godot actor faces local +Z; glTFast preserves that axis.
        var rotation=Quaternion.LookRotation(new Vector3(direction.x,0,-direction.y));
        transform.rotation=instant?rotation:Quaternion.RotateTowards(transform.rotation,rotation,720*Time.unscaledDeltaTime);
    }
}
}
