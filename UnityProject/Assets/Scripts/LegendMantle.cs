using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
// Per-view state. No particle objects, materials, simulation events or replicated state.
internal sealed class LegendMantle {
    enum Motif { None, Dawn, Thunder, Tide, Grove, Cinder, Rift, Ice, Furnace, Coil,
        Souls, Blight, Wildfire, Moon, Sun, Forge, Venom, Jade, Sand, Rain, Ash }
    internal static bool Has(string id)=>Theme(id)!=Motif.None;
    static Motif Theme(string id)=>id switch {
        "h074"=>Motif.Dawn, "n02G"=>Motif.Thunder, "n01P"=>Motif.Tide,
        "e00C"=>Motif.Grove, "n02K"=>Motif.Cinder, "n02L"=>Motif.Rift,
        "n02I"=>Motif.Ice, "n02J"=>Motif.Furnace, "n024"=>Motif.Coil,
        "u00D"=>Motif.Souls, "n027"=>Motif.Blight, "h03V"=>Motif.Wildfire,
        "e004"=>Motif.Moon, "h00W"=>Motif.Sun, "nN0D"=>Motif.Venom,
        "nP0D"=>Motif.Jade, "cU0A"=>Motif.Sand, "pU13"=>Motif.Rain,
        "bU02"=>Motif.Ash, _=>Motif.None
    };
    static readonly Vector3 U=Vector3.up;
    static readonly Color[] hues={
        Color.black,Gold,new Color(.22f,.7f,1),new Color(.06f,.89f,1),new Color(.61f,1,.12f),
        new Color(1,.15f,.022f),new Color(.72f,.19f,1),new Color(.37f,.85f,1),
        new Color(1,.41f,.045f),new Color(.34f,.59f,1),new Color(.08f,1,.55f),
        new Color(1,.05f,.37f),new Color(1,.235f,.014f),new Color(.57f,.57f,1),
        new Color(1,.77f,.26f),new Color(.36f,.61f,1),new Color(.69f,.22f,1),
        new Color(.05f,1,.66f),new Color(1,.58f,.22f),new Color(.56f,1,.085f),new Color(1,.24f,.064f)
    };
    readonly Motif motif;
    readonly Color tint,core;
    readonly Transform root,head,left,right,heelL,heelR;
    readonly Transform[] eyes;
    // The custom n02G irises are on the face paint, not the forest troll's original eye surface.
    // Keep the eye joints and all other skins intact. Resolve local anchors once per loaded view.
    readonly Vector3[] trapperEyes;
    struct Stamp {internal float birth;internal Vector3 point,side;internal int seed;}
    readonly Stamp[] prints=new Stamp[12];
    int written;
    float last=-10,travel;
    Vector3 previous;
    LegendMantle(PcModel body,Motif kind){
        motif=kind;tint=hues[(int)kind];core=Color.Lerp(tint,Color.white,.72f);
        root=body.transform;
        var bones=root.GetComponentsInChildren<Transform>(true);
        eyes=new Transform[kind==Motif.Tide?6:2];
        if(kind==Motif.Thunder&&body.reforged&&body.raw=="n02G"&&body.appearanceKey=="n02G_ref"&&body.animatedRoot){
            var skin=body.animatedRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(skin&&skin.sharedMesh&&MeridianHuman.Profile(skin.sharedMesh,out _))
                trapperEyes=new Vector3[2];
        }
        int n=0;
        foreach(var b in bones){
            switch(b.name){
            case "bone_head":case "Bone_Head":head=b;break;
            case "Hand Left Ref":case "Hand_l":case "Bone_Hand_L":left=b;break;
            case "Hand Right Ref":case "Hand_r":case "Bone_Hand_R":right=b;break;
            case "Foot Left Ref":case "Foot_l":case "Bone_Foot_L":heelL=b;break;
            case "Foot Right Ref":case "Foot_r":case "Bone_Foot_R":heelR=b;break;
            case "L_eye_bind_jnt":case "R_eye_bind_jnt":
            case "leftHead_L_eye_bind_jnt":case "leftHead_R_eye_bind_jnt":
            case "rightHead_L_eye_bind_jnt":case "rightHead_R_eye_bind_jnt":
                if(n<eyes.Length){
                    if(trapperEyes!=null)trapperEyes[n]=b.name=="L_eye_bind_jnt"
                        ?new Vector3(-.206141f,-.013413f,-.035433f)
                        :new Vector3(-.167783f,-.068253f,-.031267f);
                    eyes[n++]=b;
                }
                break;
            }
        }
    }
    internal static void Draw(PcModel body,string id,BattleVfxBatch fx,Vector3 feet,float height,
                              float time,HumanMatch.Unit unit=null,bool showcase=false){
        // The gallery also exhibits a builder and the Chaos representative.
        var kind=showcase&&id=="h075"?Motif.Forge:showcase&&id=="n00L"?Motif.Rift:Theme(id);
        if(kind==Motif.None)return;
        if(unit!=null)foreach(var e in unit.effects)
            if(e.left>0&&(e.id=="A018"||(string)e.config?["code"] is "AOhx" or "AOhex")){
                body.mantle?.Reset();return;
            }
        if(body.mantle==null||body.mantle.motif!=kind)body.mantle=new LegendMantle(body,kind);
        var m=body.mantle;
        float s=Clamp(height/3.5f,.64f,1.52f);
        m.Accents(fx,time,s);
        if(!showcase)m.Track(fx,feet,s,time);
    }
    internal void Reset(){last=-10;written=0;travel=0;}
    void Accents(BattleVfxBatch fx,float t,float s){
        var f=root.forward;
        float pulse=.91f+.09f*Sin(t*4.6f);
        var camera=Vector3.Cross(fx.Up,fx.Right);
        float front=SmoothStep(0,1,(Vector3.Dot(camera,f)+.12f)*2.8f);
        if(front>0&&eyes[0]&&eyes[1]&&motif!=Motif.Ash){
            var eyeL=trapperEyes==null?eyes[0].position:eyes[0].TransformPoint(trapperEyes[0]);
            var eyeR=trapperEyes==null?eyes[1].position:eyes[1].TransformPoint(trapperEyes[1]);
            float d=Clamp(Vector3.Distance(eyeL,eyeR),.048f*s,.24f*s);
            float r=Clamp(d*.69f,.068f*s,.144f*s);
            foreach(var b in eyes){
                if(!b)continue;
                var at=trapperEyes==null?b.position:(b==eyes[0]?eyeL:eyeR);
                var p=at+camera*(.46f*r)+f*(.36f*r);
                fx.Glow(p,r*2.9f,r*2.1f,tint,.66f*front*pulse);
                fx.Glow(p,r*.86f,r*.54f,core,1.7f*front);
                fx.Glow(p,r*3.6f,r*.17f,tint,.8f*front);
                if(motif is Motif.Moon or Motif.Souls or Motif.Blight or Motif.Wildfire or Motif.Thunder or Motif.Jade){
                    // Two tapering filaments stream up from the outside of the eyes.
                    var outwards=(at-(eyeL+eyeR)*.5f).normalized;
                    var start=p;
                    for(int i=1;i<=7;i++){
                        float v=i/7f;
                        var end=p+s*v*(outwards*.2f-f*(.09f+.45f*v)+U*(.17f+.07f*Sin(v*6-t*5)));
                        fx.Stroke(start,end,s*(.064f-.059f*v),tint,front*(1-v*.92f));
                        start=end;
                    }
                }
            }
        }
        // The golems have no eye joints. Light the vents and moving fists instead.
        if(motif is Motif.Furnace or Motif.Coil or Motif.Venom or Motif.Wildfire or Motif.Rift or Motif.Cinder or Motif.Souls or Motif.Sun or Motif.Jade or Motif.Thunder){
            for(int i=0;i<2;i++){
                var hand=i==0?left:right;
                if(!hand)continue;
                var p=hand.position;
                if(motif is Motif.Coil or Motif.Furnace)p+=(p-root.position-U*(p.y-root.position.y)).normalized*.2f*s;
                fx.Glow(p,.63f*s,.65f*s,tint,pulse*.68f);
                for(int j=0;j<3;j++){
                    float a=t*(i==0?3:-3)+j*2.0944f;
                    var ray=Radial(a)*.225f+U*(.185f*Sin(a*1.6f));
                    var q=p+ray*s;
                    if(motif is Motif.Wildfire or Motif.Cinder or Motif.Furnace)
                        fx.Glow(q+U*s*.13f,.19f*s,.32f*s,tint,.82f,9,t+j);
                    else if(motif is Motif.Coil or Motif.Thunder){
                        if(j==0)fx.Lightning(p,q+U*.51f*s,t,.86f,6,.76f*s);
                    }else{
                        fx.Glow(q,.078f*s,.092f*s,core,1);
                        fx.Glow(q,.18f*s,.19f*s,tint,.66f);
                    }
                }
            }
        }
        if(motif==Motif.Rain&&head){
            // Tiny golden droplets orbit the crown, never paint over the frog's face.
            for(int i=0;i<5;i++){
                var p=head.position+s*(Radial(i*1.2566f+t)*.56f+U*(.48f+.1f*Sin(t*3+i)));
                fx.Glow(p,.09f*s,.115f*s,Gold,1.32f);
            }
        }
    }

    void Track(BattleVfxBatch fx,Vector3 feet,float s,float t){
        var delta=feet-previous;
        float dist=delta.magnitude;
        // Never bridge two sightings, a network correction, a respawn or a blink.
        if(t<last||t-last>.24f||dist>2.25f*s){Reset();dist=0;}
        last=t;previous=feet;
        bool stream=motif is Motif.Wildfire or Motif.Souls or Motif.Rift or Motif.Tide or Motif.Cinder;
        float spacing=s*(stream?.39f:.72f);
        travel+=dist;
        if(dist>.0001f)while(travel>=spacing){
            travel-=spacing;
            var side=Vector3.Cross(U,delta).normalized;
            var p=feet-delta*(travel/dist);
            if(!stream){
                // Plant on the lower animated foot. Keep the terrain elevation, not
                // the height of the boot or of the animated body's origin.
                var foot=heelL&&heelR?(heelL.position.y<heelR.position.y?heelL:heelR):null;
                if(foot&&travel<.15f*s){
                    var shift=foot.position-feet;shift.y=0;
                    p+=Vector3.ClampMagnitude(shift,.4f*s);
                }else p+=side*((written%2==0?1:-1)*.25f*s);
            }
            prints[written%prints.Length]=new Stamp{point=p,side=side,birth=t,seed=written};
            written++;
        }
        int count=Min(written,Application.isMobilePlatform?8:prints.Length);
        float life=motif==Motif.Ice?1.64f:1.19f;
        for(int i=0;i<count;i++){
            var mark=prints[(written-1-i)%prints.Length];
            float age=(t-mark.birth)/life;
            if(age>=1)break;
            Trace(fx,mark,t,age,s);
        }
    }

    void Trace(BattleVfxBatch fx,Stamp mark,float t,float age,float s){
        float seed=(mark.seed%97)*2.39996f;
        float power=(1-age)*SmoothStep(0,1,.28f+age*12);
        float phase=t+seed;
        var p=mark.point;var x=mark.side;var back=Vector3.Cross(U,x);
        var q=p+U*.082f;
        fx.Ground(p,s*(.63f+.31f*age),tint,.74f*power,0);
        void Spark(Vector3 pt,float size){
            fx.Glow(pt,size*s,size*s,core,1.58f*power);
            fx.Glow(pt,3*size*s,2*size*s,tint,.64f*power);
        }
        switch(motif){
        case Motif.Wildfire:case Motif.Cinder:case Motif.Ash:case Motif.Furnace:{
            bool hot=motif is Motif.Wildfire or Motif.Cinder;
            float heat=hot?1:.53f;
            fx.Ground(p,.44f*s,new Color(.19f,.037f,.014f),.92f*power,7,seed);
            for(int j=0;j<(hot?3:2);j++){
                float a=seed+j*2.1f;
                var basePoint=q+Radial(a)*s*.21f;
                float h=s*heat*(.48f+.18f*Sin(t*8+a))*(1-age*.59f);
                fx.Quad(basePoint+U*h*.79f,fx.Right*(.32f*s*heat),U*h+back*h*.42f,tint,power,9,phase+j);
                fx.Glow(basePoint+U*h*.34f,.25f*s,.42f*s,Gold,power*.54f);
                var coal=basePoint+s*(U*age*(1.15f+.6f*Sin(a))+x*Sin(a+t*4)*age*.55f);
                Spark(coal,.045f);
            }
            break;
        }
        case Motif.Ice:{
            fx.Ground(p,s*(.44f+age*.3f),Cyan,power,13,seed);
            float freeze=SmoothStep(0,1,age*8)*(1-age*age);
            for(int j=-1;j<=1;j++){
                var d=(U+x*(j*.72f)+back*.38f).normalized;
                fx.FrostShard(q+x*(j*.115f*s),d,back,s*freeze*(j==0?.64f:.4f),s*.094f,tint,power);
            }
            Spark(q+U*freeze*.57f*s,.095f);break;
        }
        case Motif.Rain:case Motif.Tide:{
            fx.Ground(p,s*(.29f+age*1.23f),motif==Motif.Tide?Cyan:Green,power,1,phase*.24f);
            for(int j=0;j<4;j++){
                float a=seed+j*1.57f;
                var arc=q+s*(Radial(a)*(.1f+age*.8f)+U*Max(0,age*(.73f-age))*(3+Sin(a)));
                fx.Glow(arc,.062f*s,.104f*s,core,power,6);
                if(j==0)Spark(arc,.09f);
            }
            break;
        }
        case Motif.Blight:case Motif.Grove:case Motif.Jade:{
            for(int j=0;j<3;j++){
                float angle=seed+j*2.094f+age*2.2f;
                var stem=Radial(angle);
                var leaf=q+(stem*(.15f+age*.45f)+U*age*(.83f+.52f*Cos(angle)))*s;
                var up=(U+stem*Sin(angle*2.3f)).normalized;
                fx.Quad(leaf,Vector3.Cross(up,stem)*.105f*s,up*.215f*s,Color.Lerp(tint,core,j*.32f),power,10,phase);
                Spark(leaf+up*.13f*s,.052f);
            }
            if(motif==Motif.Blight)fx.Glow(q+U*.22f*s,.57f*s,.56f*s,Purple,power*.87f,7,phase);
            if(motif==Motif.Jade)fx.Ground(p,.75f*s,Green,power*.62f,1,phase);
            break;
        }
        case Motif.Thunder:case Motif.Coil:case Motif.Venom:{
            for(int j=-1;j<=1;j+=2){
                var tip=q+s*(x*j*(.26f+age*.46f)+back*(.4f+Sin(seed+j)*.28f));
                if(motif==Motif.Venom){
                    var mid=(q+tip)*.5f+U*(.6f*s*age);
                    fx.Stroke(q,mid,.031f*s,tint,power);
                    fx.Stroke(mid,tip,.028f*s,core,power);
                    fx.Glow(mid,.19f*s,.18f*s,Purple,power,2,phase);
                }else if(age<.58f)fx.Lightning(q,tip,t,Min(1,(.58f-age)*4),6,.81f*s);
                Spark(tip,.09f);
            }
            if(motif==Motif.Coil)fx.Ground(p,(.25f+age)*s,Cyan,power*.75f,1,phase);
            break;
        }
        case Motif.Souls:case Motif.Rift:case Motif.Moon:{
            var wisp=q+s*(x*Sin(phase*3)*age*.44f+U*age*(.82f+.39f*Sin(seed)));
            fx.Glow(wisp,.45f*s,.56f*s,tint,power*.75f,7,phase);
            if(motif==Motif.Moon){
                if(mark.seed%4==0)fx.Glow(wisp,.22f*s,.22f*s,core,power,12);
                else fx.Glow(wisp,.34f*s,.22f*s,core,power*.85f,11,phase);
            }
            else fx.Glow(wisp,.17f*s,.39f*s,tint,power*.85f,9,phase);
            Spark(wisp,.073f);break;
        }
        case Motif.Sand:
            fx.Glow(q+s*(back*.43f+U*.57f)*age,s*(.43f+age*.6f),s*(.33f+.52f*age),tint,power*.84f,7,phase);
            for(int j=0;j<5;j++)Spark(q+s*(Radial(seed+j)*age*.76f+U*age*(1-age)*(1+Sin(seed+j))),.044f);
            break;
        default: // Sunlit steps and motes
            for(int j=0;j<4;j++){
                float a=seed+j*1.57f;
                var light=q+s*(Radial(a)*(.11f+age*.45f)+U*age*(.74f+.54f*Sin(a)));
                fx.Glow(light,.075f*s,.38f*s,tint,power*.64f);
                Spark(light,.072f);
            }
            if(motif==Motif.Dawn)fx.Glow(q+U*s*age,.54f*s,.31f*s,Gold,power,11,phase);
            break;
        }
    }
}
}
