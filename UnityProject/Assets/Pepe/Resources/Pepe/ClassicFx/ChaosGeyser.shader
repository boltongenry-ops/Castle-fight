Shader "CastleFight/ChaosGeyser" {
    Properties {
        _Mode("Ground or plume", Float) = 0
        _Vent("Strength, phase, seed, warning", Vector) = (1,0,0,0)
    }
    SubShader {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Surface { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            float _Mode;
            float4 _Vent;

            Surface vert(Input v){
                Surface o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                return o;
            }

            float hash(float2 p){
                float3 q=frac(p.xyx*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            float noise(float2 p){
                float2 cell=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                    lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }

            float4 ground(float2 uv){
                float2 p=uv*2-1;
                float r=length(p);
                float rough=noise(p*7+_Vent.z);
                float center=1-smoothstep(.05,.33,r+(rough-.5)*.17);
                float heat=(1-smoothstep(.15,.83,r))*(.48+.52*rough);
                float edge=smoothstep(.19,.38,r)*(1-smoothstep(.56,.85,r));
                float fissure=(1-smoothstep(.023,.069,abs(rough-.51)))*edge;
                float3 rgb=lerp(float3(.53,.10,.015),float3(1,.72,.20),max(center,fissure*.64));
                return float4(rgb,saturate(.53*heat+.92*center+.78*fissure)*_Vent.x);
            }

            float4 plume(float2 uv){
                float y=uv.y;
                float x=uv.x*2-1;
                float drift=_Vent.y;
                float surge=noise(float2(x*3+_Vent.z,y*7-drift*3.8));
                float detail=noise(float2(x*8+_Vent.z,y*15-drift*6.6));
                float wind=sin(y*9-drift*3+_Vent.z)*y*.18;
                float width=lerp(.18,.67,smoothstep(.02,.85,y));
                float edge=abs(x-wind)+(surge-.48)*.31;
                float shape=1-smoothstep(width*.42,width+.15,edge);
                float cover=shape*(1-smoothstep(.70,1,y));
                float rising=smoothstep(0,.115,y)*(1-smoothstep(_Vent.x*.74+.09,_Vent.x*.74+.25,y));
                float core=(1-smoothstep(.055,width*.78,edge))*(1-smoothstep(.34,.8,y));
                float fire=saturate(core*.91+surge*.36+detail*.31-y*.52);
                float3 rgb=lerp(float3(.15,.095,.080),float3(.98,.20,.014),smoothstep(.20,.54,fire));
                rgb=lerp(rgb,float3(1,.70,.16),smoothstep(.49,.83,fire));
                rgb=lerp(rgb,float3(1,.97,.74),smoothstep(.79,1,fire));
                float alpha=saturate(cover*(.25+surge*.70+core*1.10)*(.72+.46*detail)*rising)*_Vent.x;
                return float4(rgb,alpha);
            }

            float4 frag(Surface i):SV_Target{
                return _Mode<.5?ground(i.uv):plume(i.uv);
            }
            ENDCG
        }
    }
}
