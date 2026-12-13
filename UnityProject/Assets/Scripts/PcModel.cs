using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using BlendMode=UnityEngine.Rendering.BlendMode;
namespace CastleFight {
public sealed class PcModel : MonoBehaviour {
    internal bool DemonicTwinSkin {get;set;}
    internal bool HdWispHidden;
    internal DawnwatchRig dawn;
    internal CinnabarRig cinnabar;
    internal Transform legacyThrow;
    internal LegendMantle mantle;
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
    static float RosterScale(string id,bool hd){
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
            case "o009": return hd?0.62f:0.76f;
            // Elementals: normalize classic & HD sizes (HD water elementals h02W/h02X are fixed on Classic size below)
            case "h02W": return hd?1.00f:1.32f;
            case "h02X": return hd?1.00f:1.12f;
            case "h02Y": return hd?1.00f:0.95f;
            case "o00C": return hd?1.00f:1.95f;
            case "o00D": return hd?0.84f:1.50f;
            case "o00E": return hd?0.78f:1.45f;
            case "h03N": return hd?0.88f:0.52f;
            case "h02Z": return hd?1.00f:0.65f;
            case "h030": return hd?1.00f:0.85f;
            case "h03V": return hd?1.08f:1.22f;
            case "h03P": return hd?1.00f:0.92f;
            case "h03R": return hd?0.88f:0.80f;
            case "h051": return 1.00f;
            // Cross-race readability: bring abnormally tiny/giant units into sensible bounds
            case "n00T": return 1.95f;
            case "nN04": return hd?1.65f:1.15f;
            case "n025": return 1.55f;
            case "n00U": case "n01N": return 1.65f;
            case "o001": return 1.45f;
            case "n01W": return 1.50f;
            case "n004": return 1.35f;
            case "n01V": return 1.25f;
            case "n017": case "n00I": return 1.22f;
            case "n01S": return 1.20f;
            case "h016": return hd?0.84f:1.45f;
            case "n01Q": case "n01R": return hd?0.78f:0.82f;
            case "n01P": return hd?0.90f:0.88f;
            default:return 1f;
        }
    }
    Material soulHalo;
    static readonly Dictionary<(Material source,bool glow),Material> fixedReforgedSurfaces=new Dictionary<(Material,bool),Material>();
    public static void ClearFixedReforgedSurfaces(){
        foreach(var mat in fixedReforgedSurfaces.Values)
            if(mat){if(Application.isPlaying)Destroy(mat);else DestroyImmediate(mat);}
        fixedReforgedSurfaces.Clear();
    }
    static Material FixReforgedMaterial(Material src,string raw){
        if(!src||!src.mainTexture||!src.HasProperty("_DstBlend"))return src;
        string tex=src.mainTexture.name??"";
        // Both authored billboards keep their falloff in RGB, not alpha. The Incubus
        // uses a black diffuse and a team-colour mask; its separate shadow is not a glow.
        bool glow=(raw=="fx_1ffb9317c2f7"&&tex=="Green_Glow3_diff"&&src.GetInt("_DstBlend")==(int)BlendMode.OneMinusSrcAlpha)||
            (raw=="h04I"&&tex=="material03_diff"&&src.HasProperty("_TeamMask")&&
             src.GetTexture("_TeamMask")?.name=="material03_team"&&src.GetInt("_DstBlend")==(int)BlendMode.Zero);
        if(fixedReforgedSurfaces.TryGetValue((src,glow),out var cached)&&cached)return cached;
        bool hide=tex.IndexOf("_Normal_diff",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("BlankAdditive",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("Ensnare_Diffuse_emis",StringComparison.OrdinalIgnoreCase)>=0;
        bool additive=glow||!hide&&src.GetInt("_DstBlend")==0&&(
            tex.IndexOf("WaterIntense",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("FountainWater_Emis",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("Green_Glow",StringComparison.OrdinalIgnoreCase)>=0);
        bool alphaWater=!hide&&!additive&&src.GetInt("_DstBlend")==0&&(
            tex.IndexOf("WaterSpray",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("FountainWater_Diff",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("WaterFall",StringComparison.OrdinalIgnoreCase)>=0||
            tex.IndexOf("FountainDefiled",StringComparison.OrdinalIgnoreCase)>=0);
        if(!hide&&!additive&&!alphaWater)return src;
        var clone=new Material(src){name=src.name+" (fixed)",hideFlags=HideFlags.HideAndDontSave};
        if(hide){
            if(clone.HasProperty("_Cutoff"))clone.SetFloat("_Cutoff",2f);
            if(clone.HasProperty("_NativeAlpha"))clone.SetFloat("_NativeAlpha",0f);
            clone.SetInt("_ZWrite",0);
        }else if(additive){
            clone.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            clone.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.One);
            clone.SetInt("_ZWrite",0);
            if(clone.HasProperty("_Unlit"))clone.SetFloat("_Unlit",glow?1f:.68f);
            clone.renderQueue=glow?3001:3000;
        }else{
            clone.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            clone.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            clone.SetInt("_ZWrite",0);
            if(clone.HasProperty("_NativeAlpha")&&tex.IndexOf("WaterSpray",StringComparison.OrdinalIgnoreCase)<0)
                clone.SetFloat("_NativeAlpha",.72f);
            clone.renderQueue=3000;
        }
        return fixedReforgedSurfaces[(src,glow)]=clone;
    }
    internal static void PrepareReforgedSurfaces(GameObject instance,string raw){
        foreach(var r in instance.GetComponentsInChildren<Renderer>(true)){
            var mats=r.sharedMaterials;
            bool changed=false;
            for(int i=0;i<mats.Length;i++){
                var next=FixReforgedMaterial(mats[i],raw);
                if(next!=mats[i]){mats[i]=next;changed=true;}
            }
            if(changed)r.sharedMaterials=mats;
        }
    }
    void PrepareSoulTower(){
        // The classic ziggurat carries its radial glow on Plane03/Plane05 (surface 3).
        var skin=animatedRoot.GetComponentInChildren<SkinnedMeshRenderer>();
        if(!skin)return;
        var materials=skin.sharedMaterials;
        if(materials.Length<=3||!materials[3]||!materials[3].HasProperty("_DstBlend"))return;
        soulHalo=new Material(materials[3]);
        soulHalo.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.One);
        soulHalo.SetInt("_ZWrite",0);
        soulHalo.renderQueue=3000;
        materials[3]=soulHalo;
        skin.sharedMaterials=materials;
    }
    void OnDestroy(){if(soulHalo)Destroy(soulHalo);}
#if UNITY_EDITOR
    internal void InitializeLegendPreview(){
        if(!Application.isPlaying&&!player)Awake();
    }
#endif
    void Awake() {
        if(raw==HumanMatch.NerubSiegeUnit&&animatedRoot)
            AcidMuzzle=animatedRoot.transform.Find("Siege Crawler rig/Hull/AcidMuzzle");
        float rosterScale=appearanceKey!=null&&appearanceKey.StartsWith("yalorol-",StringComparison.Ordinal)?
            raw switch {"bU00"=>.88f,"bU01"=>.90f,"bU02"=>.97f,"bU03"=>.89f,"bU04"=>.95f,
                "bU06"=>1.46f,"bU10"=>1.46f,_=>RosterScale(raw,reforged)}:RosterScale(raw,reforged);
        if(rosterScale!=1f){transform.localScale*=rosterScale;godotHeight*=rosterScale;visualScale*=rosterScale;}
        if(reforged&&(raw=="h02W"||raw=="h02X"||raw=="h02Y")){
            var classicSize=transform.Find("Classic size");
            float targetScale=raw=="h02W"?.50f:raw=="h02X"?.47f:.49f;
            if(classicSize)classicSize.localScale=Vector3.one*targetScale;
            godotHeight=raw=="h02W"?3.2f:raw=="h02X"?3.9f:4.5f;
            visualScale=targetScale;
        }
        if(reforged&&(raw=="h051"||raw=="h06B")){
            var classicSize=transform.Find("Classic size");
            if(classicSize){classicSize.localScale=Vector3.one*(raw=="h051"?1.1f:.65f);classicSize.localPosition=new Vector3(0,1.1f,0);}
            godotHeight=2.8f;
            visualScale=1f;
        }
        if(reforged){
            var cs=transform.Find("Classic size");
            if(cs){
                switch(raw){
                    case "YTct": cs.localScale=Vector3.one*.16f;cs.localPosition=new Vector3(0,.58f,0);godotHeight=2.5f;visualScale=.16f;break;
                    case "e000": cs.localScale=Vector3.one*.58f;cs.localPosition=new Vector3(0,-.42f,0);break;
                    case "n01Y": cs.localScale=Vector3.one*.76f;break;
                    case "h04I": cs.localScale=Vector3.one*.68f;cs.localPosition=new Vector3(0,.62f,0);break;
                    case "o00F": cs.localScale=Vector3.one*.72f;break;
                    case "h00N": cs.localScale=new Vector3(1.12f,1.35f,1.12f);godotHeight=6.2f;break;
                    case "h00Y": case "h012": case "h05E":
                        var p=cs.localPosition;cs.localPosition=new Vector3(p.x,p.y*.38f,p.z);break;
                }
            }
            PrepareReforgedSurfaces(gameObject,raw);
            if(raw!="hcas")MeridianHuman.Bind(this);
        }
        if(particleOnly||appearanceKey=="blackhand"&&clips.Length==0)return;
        foreach(var animator in GetComponentsInChildren<Animator>())animator.enabled=false;
        player=animatedRoot.GetComponent<Animation>();if(!player)player=animatedRoot.AddComponent<Animation>();
        foreach(var clip in clips)player.AddClip(clip,clip.name);
        player.cullingType=reforged?AnimationCullingType.BasedOnRenderers:AnimationCullingType.AlwaysAnimate;
        if(reforged)foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=raw is "bU07" or "bU08" or "nP0B" or "nP0C" or "cU03" or "cU13";
        if(appearanceKey!="pepe"&&appearanceKey!="blackhand"&&appearanceKey!=PandarenArt.Appearance&&appearanceKey!=PandarenArt.CentaurAppearance&&
            appearanceKey!=PcGame.NerubWeaverAppearance&&appearanceKey!=BlackHandArt.WorkerAppearance){
            appearance=animatedRoot.AddComponent<NativeAppearance>();
            appearance.dawn=dawn;
            appearance.Configure(string.IsNullOrEmpty(appearanceKey)?raw:appearanceKey,player);
        }
        if(!reforged&&ClassicWispBody040.IsWisp(raw))gameObject.AddComponent<ClassicWispBody040>();
        if(raw=="h01O"&&!reforged)PrepareSoulTower();
        Play("Stand");
    }
    internal bool PrepareHumanCastle(){
        if(raw!="hcas"||!appearance||!MeridianHuman.Bind(this))return false;
        appearance.Configure(appearanceKey,player);
        var idle=StandClip();if(idle)appearance.SetClip(idle.name);
        return true;
    }
    void OnDisable(){
        mantle?.Reset();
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
        if(dawn&&requested.StartsWith("Attack",StringComparison.Ordinal))speed*=dawn.AttackRate;
        player[clip.name].speed=speed;
        bool once=requested.StartsWith("Attack")||requested.StartsWith("Spell")||requested.StartsWith("Birth"),terminal=requested.StartsWith("Death");
        if(!restorePose&&pose==requested&&(!once||attackSerial==previousAttack))return;
        if(dawn&&!terminal&&(restorePose||TerminalPose)){
            player.Stop();dawn.ResetRig();player[clip.name].time=0;restorePose=true;
        }
        previousAttack=attackSerial;pose=requested;player[clip.name].wrapMode=terminal||once?WrapMode.ClampForever:WrapMode.Loop;
        if(once)player[clip.name].time=0;
        if(restorePose){
            restorePose=false;
            player.Play(clip.name);
            player.Sample();
        }else if(player.isPlaying){
            // The ballista releases after 100 ms. Its firing clip needs to
            // take over the shaft before that, rather than after 120 ms.
            float fade=dawn&&raw=="e005"&&requested.StartsWith("Attack")?.034f:.12f;
            player.CrossFade(clip.name,fade);
        }else player.Play(clip.name);
        if(appearance)appearance.SetClip(clip.name);
        if(!reforged&&ClassicWispBody040.IsWisp(raw)&&TryGetComponent<ClassicWispBody040>(out var wisp))
            wisp.SetClip(clip.name,!terminal&&!once);
    }
    static readonly char[] TokenSeparators={' ','-',','};
    static string[] Tokens(string value)=>(value??"").ToLowerInvariant().Split(TokenSeparators,StringSplitOptions.RemoveEmptyEntries);
    Dictionary<string,AnimationClip> chosenClips;
    (AnimationClip clip,string[] parts)[] tokenizedClips;
    string[] cachedProperties;
    void EnsureTokenizedClips(){
        if(tokenizedClips!=null)return;
        cachedProperties=Tokens(animationProperties);
        if(clips==null||clips.Length==0){tokenizedClips=Array.Empty<(AnimationClip,string[])>();return;}
        bool filterPriest=raw is "h074" or "h03C" or "h03B";
        var list=new List<(AnimationClip,string[])>(clips.Length);
        for(int i=0;i<clips.Length;i++){
            var c=clips[i];
            if(!c)continue;
            if(filterPriest&&(c.name=="Spell Prayer"||c.name=="Spell Raise"))continue;
            list.Add((c,Tokens(c.name)));
        }
        tokenizedClips=list.ToArray();
    }
    AnimationClip Choose(string requested) {
        string key=requested??"";
        chosenClips??=new Dictionary<string,AnimationClip>(StringComparer.Ordinal);
        if(chosenClips.TryGetValue(key,out var cached))return cached;
        EnsureTokenizedClips();
        var required=Tokens(key);
        AnimationClip best=null;int bestScore=int.MinValue;
        for(int i=0;i<tokenizedClips.Length;i++){
            var entry=tokenizedClips[i];var parts=entry.parts;
            bool ok=true;
            for(int r=0;r<required.Length;r++){if(Array.IndexOf(parts,required[r])<0){ok=false;break;}}
            if(!ok)continue;
            int propMatches=0;
            for(int p=0;p<cachedProperties.Length;p++)if(Array.IndexOf(parts,cachedProperties[p])>=0)propMatches++;
            int extra=0;
            for(int j=0;j<parts.Length;j++){
                var part=parts[j];
                if(!int.TryParse(part,out _)&&Array.IndexOf(required,part)<0&&Array.IndexOf(cachedProperties,part)<0)extra++;
            }
            int score=propMatches*100-extra*10;
            if(best==null||score>bestScore){best=entry.clip;bestScore=score;}
        }
        if(best==null){
            int space=key.IndexOf(' ');
            string prefix=space>=0?key.Substring(0,space):key;
            for(int i=0;i<tokenizedClips.Length;i++)
                if(tokenizedClips[i].clip.name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){best=tokenizedClips[i].clip;break;}
        }
        chosenClips[key]=best;
        return best;
    }
    public void SamplePose(){if(player)player.Sample();}
    // Showcase copies run from the authoritative scene clock, including on reconnect.
    internal void SampleLegendPose(float age,bool building){
        if(!player)return;
        var idle=Choose("Stand");
        if(!idle)return;
        var accent=building?null:Choose("Spell")??Choose("Attack");
        float progress=Mathf.Clamp01((age-.52f)/1.88f);
        float weight=accent?Mathf.SmoothStep(0,1,Mathf.Min(progress,1-progress)*6):0;
        var baseState=player[idle.name];
        baseState.wrapMode=WrapMode.Loop;
        baseState.enabled=true;baseState.speed=0;baseState.weight=1-weight;
        baseState.time=Mathf.Repeat(age*.83f,Mathf.Max(.01f,idle.length));
        if(accent){
            var action=player[accent.name];
            action.wrapMode=WrapMode.ClampForever;
            action.enabled=weight>0;action.speed=0;action.weight=weight;
            action.time=progress*accent.length;
        }
        player.cullingType=AnimationCullingType.AlwaysAnimate;
        player.Sample();
        var current=weight>.5f?accent:idle;
        if(appearance&&pose!=current.name){pose=current.name;appearance.SetClip(current.name);}
    }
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
            var baked=new Mesh();
            try {
                skin.BakeMesh(baked,godotHeight>0);var vertices=baked.vertices;var mats=skin.sharedMaterials;
                for(int s=0;s<baked.subMeshCount;s++) {
                    if(appearanceKey!="pepe"&&appearanceKey!="blackhand"&&s<mats.Length&&mats[s]!=null&&mats[s].HasProperty("_DstBlend")&&mats[s].GetInt("_DstBlend")!=0)continue;if(godotHeight>0&&appearance&&!appearance.SurfaceVisible(s))continue;
                    foreach(int index in baked.GetTriangles(s)){var point=BoundsVertex(skin,vertices[index]);if(!found){result=new Bounds(point,Vector3.zero);found=true;}else result.Encapsulate(point);}
                }
            } finally {if(Application.isPlaying)Destroy(baked);else DestroyImmediate(baked);}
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
