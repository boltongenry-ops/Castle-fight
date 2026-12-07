using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleFight {
internal sealed class AshWeaponFire : MonoBehaviour {
    readonly struct Emitter {
        internal readonly string bone;
        internal readonly Vector3 first,last;
        internal readonly float size,rate;
        internal readonly int surface;

        internal Emitter(string bone,Vector3 first,Vector3 last,float size,float rate,int surface){
            this.bone=bone;
            this.first=first;
            this.last=last;
            this.size=size;
            this.rate=rate;
            this.surface=surface;
        }
    }

    static readonly Dictionary<string,Emitter[]> profiles=new Dictionary<string,Emitter[]>{
        ["Infantry"]=new[]{new Emitter("weapon_bind_jnt",new Vector3(-.77f,.17f,.12f),
            new Vector3(-2.57f,.40f,.39f),.58f,29,6)},
        ["Captain"]=new[]{new Emitter("weapon_bind_jnt",new Vector3(-.82f,-.04f,.02f),
            new Vector3(-2.70f,-.09f,.025f),.62f,31,8)},
        ["Archer"]=new[]{
            new Emitter("bow_lwr_limb_bind_jnt",new Vector3(.72f,-.24f,.03f),
                new Vector3(1.16f,-.51f,.20f),.40f,14,12),
            new Emitter("bow_upr_limb_bind_jnt",new Vector3(-.75f,.005f,.38f),
                new Vector3(-1.06f,-.11f,.72f),.43f,15,12)},
        ["Knight"]=new[]{
            new Emitter("weapon_02_bind_jnt",new Vector3(-2.86f,.74f,.75f),
                new Vector3(-3.96f,.94f,.94f),.56f,22,8),
            new Emitter("weapon_01_bind_jnt",new Vector3(-.77f,-.16f,.17f),
                new Vector3(-2.44f,-.57f,.64f),.54f,25,17)},
        ["Cleric"]=new[]{new Emitter("weapon_bind_jnt",new Vector3(-1.39f,-.27f,.35f),
            new Vector3(-1.75f,-.34f,.41f),.73f,27,4)}
    };

    static Material shared,eliteShared;
    static Sprite visorSprite;
    [SerializeField] ParticleSystem plume;
    [SerializeField] SpriteRenderer visor;
    [SerializeField] int surface;
    PcModel actor;
    NativeAppearance appearance;
    ParticleSystemRenderer view;

    internal static void Mount(GameObject model,string variant,int role,Texture2D flipbook,bool elite){
        if(!flipbook||!profiles.TryGetValue(variant,out var emitters))return;
        ref Material material=ref (elite?ref eliteShared:ref shared);
        if(!material){
            var shader=Shader.Find("Sprites/Default");
            if(!shader)return;
            material=new Material(shader){name=elite?"Ashen elite fire":"Blender ash weapon flame",mainTexture=flipbook};
        }
        (Color core,Color tips,float size) paint=elite?role switch {
            2=>(new Color(1,.89f,.52f),new Color(1,.35f,.07f),1.20f),
            4=>(new Color(.72f,1,.91f),new Color(.13f,.80f,.67f),1.06f),
            6=>(new Color(1,.72f,.55f),new Color(.96f,.16f,.10f),1.13f),
            _=>(new Color(.96f,.86f,1),new Color(.59f,.26f,1),1.14f)
        }:(new Color(1,.94f,.86f),new Color(1,.61f,.37f),1f);
        var bones=model.GetComponentsInChildren<Transform>(true);
        foreach(var emitter in emitters){
            var bone=System.Array.Find(bones,child=>child.name==emitter.bone);
            if(!bone)continue;
            var fire=new GameObject("Ash fire · "+emitter.bone);
            fire.transform.SetParent(bone,false);
            fire.transform.localPosition=(emitter.first+emitter.last)*.5f;
            var axis=emitter.last-emitter.first;
            fire.transform.localRotation=Quaternion.FromToRotation(Vector3.right,axis);
            var particles=fire.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;
            main.loop=true;
            main.playOnAwake=true;
            main.cullingMode=ParticleSystemCullingMode.Pause;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.startSpeed=0;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.40f,.66f);
            main.startSize=new ParticleSystem.MinMaxCurve(emitter.size*paint.size*.77f,emitter.size*paint.size*1.19f);
            main.startRotation=new ParticleSystem.MinMaxCurve(-.12f,.12f);
            main.startColor=new Color(1,1,1,.93f);
            main.maxParticles=Mathf.CeilToInt(emitter.rate*.72f);
            var emission=particles.emission;
            emission.rateOverTime=emitter.rate;
            var shape=particles.shape;
            shape.shapeType=ParticleSystemShapeType.SingleSidedEdge;
            shape.radius=axis.magnitude*.5f;
            var flow=particles.velocityOverLifetime;
            flow.enabled=true;
            flow.space=ParticleSystemSimulationSpace.World;
            flow.x=new ParticleSystem.MinMaxCurve(-.08f,.08f);
            flow.y=new ParticleSystem.MinMaxCurve(.43f,.67f);
            flow.z=new ParticleSystem.MinMaxCurve(-.08f,.08f);
            var frames=particles.textureSheetAnimation;
            frames.enabled=true;
            frames.numTilesX=4;
            frames.numTilesY=4;
            frames.animation=ParticleSystemAnimationType.WholeSheet;
            frames.frameOverTime=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,0,1,.999f));
            frames.startFrame=new ParticleSystem.MinMaxCurve(0,.40f);
            var fade=new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(paint.core,0),new GradientColorKey(paint.tips,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.98f,.16f),
                      new GradientAlphaKey(.79f,.66f),new GradientAlphaKey(0,1)});
            var color=particles.colorOverLifetime;
            color.enabled=true;
            color.color=fade;
            var renderer=fire.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.alignment=ParticleSystemRenderSpace.View;
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.pivot=new Vector3(0,.26f,0);
            var gate=fire.AddComponent<AshWeaponFire>();
            gate.plume=particles;
            gate.surface=emitter.surface;
        }
    }

    internal static void MountVisor(GameObject model,Texture2D glow){
        if(!glow)return;
        if(!visorSprite)visorSprite=Sprite.Create(glow,new Rect(0,0,glow.width,glow.height),new Vector2(.5f,.5f),glow.width,0,SpriteMeshType.FullRect);
        var bones=model.GetComponentsInChildren<Transform>(true);
        foreach(string side in new[]{"L","R"}){
            var bone=System.Array.Find(bones,child=>child.name==side+"_eye_bind_jnt");
            if(!bone)continue;
            var spark=new GameObject("Marshal visor glow "+side);
            spark.transform.SetParent(bone,false);
            spark.transform.localPosition=new Vector3(-.16f,side=="L"?.040f:-.040f,.015f);
            spark.transform.localRotation=Quaternion.LookRotation(Vector3.left,Vector3.forward);
            spark.transform.localScale=new Vector3(.19f,.15f,1);
            var glowView=spark.AddComponent<SpriteRenderer>();
            glowView.sprite=visorSprite;
            glowView.color=new Color(1,1,1,.86f);
            var gate=spark.AddComponent<AshWeaponFire>();
            gate.visor=glowView;
            gate.surface=-1;
        }
    }

    void Start(){
        actor=GetComponentInParent<PcModel>();
        appearance=actor?actor.animatedRoot.GetComponent<NativeAppearance>():null;
        view=GetComponent<ParticleSystemRenderer>();
        LateUpdate();
    }

    void LateUpdate(){
        bool showing=SurfaceActive;
        if(view&&view.enabled!=showing)view.enabled=showing;
        if(visor){
            visor.enabled=showing;
            if(showing)visor.color=new Color(1,1,1,.79f+.17f*Mathf.Sin(Time.time*2.7f));
        }
    }

    internal bool SurfaceActive{
        get{
            if(!appearance){
                if(!actor)actor=GetComponentInParent<PcModel>();
                appearance=actor?actor.animatedRoot.GetComponent<NativeAppearance>():null;
            }
            return (!actor||!actor.TerminalPose)&&(surface<0||!appearance||appearance.SurfaceVisible(surface));
        }
    }
}
}
