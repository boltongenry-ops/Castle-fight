using UnityEngine;
using static UnityEngine.Mathf;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
internal static class VitalArt {
    static readonly Vector3 U=Vector3.up;
    static readonly Color Blood=new Color(.89f,.013f,.029f);
    static readonly Color Clot=new Color(.29f,.007f,.031f);
    static readonly Color Sap=new Color(.034f,1,.25f);
    static readonly Color Toxin=new Color(.69f,1,.022f);

    internal static bool Venom(string key)=>key is "A020" or "A038" or "A00C" or "A09W" or "A0AO" or "A0AP" or "A0AT"
        or "A0FE" or "A05Q" or "A05S" or "ANVL" or "ANVS" or "AUN4" or "AUN5" or "AUPT" or "AUPs"
        or "BHPs" or "PVnm" or "PVn2" or "expert_venom";
    internal static bool Wound(string key)=>key is "BHW1" or "BHW2" or "expert_bleed" or "grave_bleed";
    internal static bool Renewal(string key)=>key is "A0AW" or "A0AX" or "A0C0" or "A0C1" or "ANH1" or "ANH2";

    // Two short, staggered casts of fluid. Positions are sampled at emission,
    // so a running unit leaves the spray behind. No per-particle game objects.
    internal struct Stream {
        internal Vector3 origin,floor;
        internal float start,seen;
        internal int tag,seed;
    }
    internal struct Fluid {internal Stream a,b;}
    static float Noise(int index){
        uint v=unchecked((uint)index*747796405u+2891336453u);
        v=unchecked(((v>>((int)(v>>28)+4))^v)*277803737u);
        return ((v>>22)^v)*(1f/4294967296f);
    }

    internal static void Bead(BattleVfxBatch fx,Vector3 p,Vector3 velocity,float size,float stretch,Color tint,Color shade,float alpha){
        var longAxis=velocity.normalized;
        var width=Vector3.Cross(longAxis,Vector3.Cross(fx.Right,fx.Up)).normalized;
        var normal=width*size;
        var round=longAxis*size;
        var tip=p-longAxis*stretch;
        fx.Surface(tip,p+normal*.84f,p-normal*.84f,shade,alpha);
        fx.Surface(tip+round*.2f,p+normal*.5f,p-normal*.37f,tint,alpha);
        fx.Quad(p,normal*1.25f,round*1.32f,shade,alpha,6,0);
        fx.Quad(p+fx.Up*(size*.15f),normal,round*1.07f,tint,alpha,6,0);
        fx.Glow(p+(fx.Up-fx.Right)*(size*.32f),size*.44f,size*.36f,Ivory,alpha*.94f);
    }

    // Stains are irregular sets of overlapping streaks in the plane of the floor.
    static void Stain(BattleVfxBatch fx,Vector3 contact,Vector3 dir,float s,Color baseColor,Color edge,float a,int seed){
        if(a<.03f)return;
        var side=Vector3.Cross(dir,U);
        var q=contact+U*.093f;
        fx.Quad(q,dir*(s*.87f),side*(s*.52f),baseColor,a,6,0);
        for(int j=0;j<4;j++){
            float v=Noise(seed+37*j);
            var ray=Radial(j*2.39996f+seed*.061f);
            var reach=q+ray*(s*(.19f+v*.34f));
            fx.Quad(reach,dir*s*(.42f+.18f*v),side*s*(.34f-.11f*v),j%2==0?baseColor:edge,a,6,0);
            var tiny=reach+ray*(s*(.52f+v*.62f));
            fx.Quad(tiny,dir*s*(.087f+.14f*v),side*s*(.054f+.063f*v),baseColor,a,6,0);
        }
        fx.Quad(q+side*s*.12f,dir*(s*.28f),side*s*.063f,edge,a*.82f,6,0);
    }

    internal static void Emit(BattleVfxBatch fx,Vector3 body,Vector3 floor,float height,float clock,float power,
                              int owner,string poison,bool deep,ref Fluid state){
        bool blood=poison==null;
        float rate=blood?(deep?1.54f:1.28f):poison=="ANVL"?.91f:1.10f;
        int n=Application.isMobilePlatform?5:8;
        StreamFx(fx,ref state.a,body,floor,height,clock*rate,owner,poison,deep,power,n);
        StreamFx(fx,ref state.b,body,floor,height,clock*rate+.47f,owner+193,poison,deep,power*.94f,n-1);
    }
    static void StreamFx(BattleVfxBatch fx,ref Stream state,Vector3 body,Vector3 floor,float h,float clock,
                         int owner,string poison,bool deep,float power,int n){
        bool blood=poison==null;
        bool marine=poison is "A00C" or "A09W" or "ANVS" or "expert_venom";
        bool tar=poison is "PVnm" or "PVn2" or "A0FE";
        float w=Clamp(h*.38f,.76f,1.81f);
        if(state.tag!=owner||state.seen==0||clock-state.start>=1||clock<state.seen||clock-state.seen>.25f||
           (state.origin-body).sqrMagnitude>144){
            bool fresh=state.tag!=owner||state.seen==0||clock-state.seen>.25f||clock<state.seen;
            state.start+=Floor(clock-state.start);
            if(fresh)state.start=clock-Noise(owner)*.44f;
            state.seed=unchecked(owner*359+FloorToInt(clock)*293);
            state.origin=body;
            state.floor=floor;
            state.tag=owner;
        }
        state.seen=clock;
        float t=clock-state.start;
        var shade=blood?Clot:marine?new Color(.01f,.26f,.18f):new Color(.124f,.25f,.008f);
        var pigment=blood?Blood:marine?new Color(.05f,.91f,.64f):tar?new Color(.38f,.94f,.038f):Toxin;
        var seed=state.seed;
        float angle=(owner%2==0?.1f:PI)+Noise(seed)*1.31f-.86f;
        var axis=Radial(angle);
        var emitter=state.origin+axis*w*.51f+U*(h*(.57f+Noise(seed+2)*.14f));
        var basePoint=state.floor+axis*w*(blood?1.24f:1.03f);
        if(t>.39f){
            float wet=Clamp01((t-.39f)*6)*Min(1,(1-t)*4)*power;
            Stain(fx,basePoint,axis,w*(blood?.67f:.58f)*(.75f+t*.42f),shade,Color.Lerp(shade,pigment,blood?.63f:.74f),wet,seed);
            if(!blood){
                for(int j=0;j<4;j++){
                    float tick=Repeat((t-.39f)*2.1f+.24f*j,1);
                    var v=basePoint+Radial(j*2.4f)*w*(.19f+tick*.39f)+U*(.12f+tick*tick*(.43f+j*.14f));
                    float size=(.072f+j*.014f)*(1-.55f*tick);
                    fx.Glow(v,size*3,size*3,pigment,wet*Sin(PI*tick)*.91f);
                    fx.Glow(v,size,size,pigment,wet*Sin(PI*tick),6);
                }
            }
        }
        for(int i=0;i<n;i++){
            int index=seed+47*i;
            float v=Noise(index+3),jitter=Noise(index+5);
            float progress=(t-v*(blood?.135f:.26f))/(.42f+.18f*jitter);
            if(progress<=0||progress>=1)continue;
            var fan=Radial(angle+(jitter-.5f)*(blood?1.59f:1.17f));
            var to=state.floor+fan*w*(blood?.88f+.94f*v:.89f+.53f*v)+U*.099f;
            float arc=(blood?.94f:1.76f)+Noise(index+7)*(deep?2.61f:2.26f);
            var at=Vector3.Lerp(emitter,to,progress)+U*(arc*progress*(1-progress));
            var velocity=to-emitter+U*(arc*(1-2*progress));
            float alpha=power*Clamp01(progress*12)*Clamp01((1-progress)*11);
            float size=Clamp(h*.033f,.06f,.127f)*(i==0?1.35f:.38f+.51f*jitter)*(blood?.95f:tar?1.53f:1.32f);
            float stretch=Min(.63f,velocity.magnitude*(i==0?.12f:.06f)+size);
            var color=Color.Lerp(pigment,shade,v*.53f);
            if(i<3)Bead(fx,at,velocity,size,stretch,color,shade,alpha);
            else fx.Quad(at,fx.Right*size,velocity.normalized*(stretch*.46f),color,alpha,6,0);
            if(!blood&&i<3)fx.Glow(at,size*2.46f,size*2.79f,pigment,.38f*alpha);
            if(i<3&&progress>.68f){
                float spread=(progress-.68f)*3.125f;
                var kick=to+fan*w*.32f*spread+U*(.12f+.94f*spread*(1-spread));
                fx.Glow(kick,size*.64f,size*.61f,pigment,alpha,6);
                fx.Glow(kick-fan*.38f+U*.16f,size*.32f,size*.38f,pigment,alpha,6);
            }
            if(i==0){
                var last=at;
                for(int j=1;j<=6;j++){
                    float f=Max(0,progress-j*.052f);
                    var q=Vector3.Lerp(emitter,to,f)+U*(arc*f*(1-f));
                    float width=size*(.72f-j*.086f);
                    var side=Vector3.Cross(last-q,Vector3.Cross(fx.Right,fx.Up)).normalized;
                    fx.Quad((last+q)*.5f,side*width,(last-q)*.71f,color,alpha,5,0);
                    if(f==0)break;
                    last=q;
                }
            }
        }
    }

    // Brief splashes on objects without a persistent status track.
    internal static void Poisoned(BattleVfxBatch fx,Vector3 body,float h,float clock,float power){
        float w=Clamp(h*.41f,.84f,2.1f);
        for(int i=0;i<6;i++){
            float u=Repeat(clock+i*.618f,1);
            var d=Radial(i*2.39996f);
            var v=body+d*w*(.83f+.29f*u)+U*(.12f+h*(.48f+i%3*.15f)*(1-u*u));
            Bead(fx,v,d*.29f-U*(.73f+u),.103f,.21f+.36f*u,Toxin,new Color(.12f,.29f,.015f),power*Sin(u*PI));
        }
    }

    internal static void Renew(BattleVfxBatch fx,Vector3 p,float h,float clock,float strength,bool mechanical=false,bool reef=false){
        float w=Clamp(h*.43f,.85f,2.04f);
        var mint=new Color(.39f,1,.54f);
        var gleam=new Color(.85f,1,.61f);
        for(int i=0;i<3;i++){
            float life=Repeat(clock*.86f+i/3f,1);
            float angle=clock*2.04f+2.0944f*i;
            float glow=strength*Sin(PI*life);
            var last=p+Radial(angle)*w+U*(.12f+h*life);
            fx.Glow(last,.31f,.42f,Sap,glow);
            if(reef)SpellMotion.Drop(fx,last,U,mint,.09f,glow);
            else if(mechanical)fx.Spray(last,life*.33f,Green,3,1.3f,.35f);
            else fx.Quad(last,fx.Right*.099f,(U+Radial(angle+1.57f)*.7f)*.226f,Sap,glow,10,angle);
            for(int j=1;j<=7;j++){
                float b=Max(0,life-j*.049f);
                var d=Radial(angle-(life-b)*3.27f);
                var v=p+d*w*(1+.21f*(life-b))+U*(.12f+h*b);
                float brightness=glow*(1-j*.118f);
                fx.Stroke(last,v,.22f,Sap,brightness*.76f);
                fx.Stroke(last,v,.069f,mint,brightness);
                last=v;
                if(b==0)break;
            }
        }
        for(int i=0;i<(Application.isMobilePlatform?7:12);i++){
            float f=Repeat(clock*(.71f+i%4*.11f)+i*.618f,1);
            var d=Radial(i*2.39996f+f*.79f);
            var v=p+d*w*(.96f+.38f*f)+U*(.12f+h*f);
            float brightness=Sin(PI*f)*strength;
            fx.Glow(v,.116f,.24f,Sap,brightness);
            fx.Glow(v,.048f,.098f,gleam,brightness);
        }
    }
}
}
