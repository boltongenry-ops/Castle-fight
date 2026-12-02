Shader "CastleFight/ProjectileSurface" {
    Properties {
        _MainTex("Base skin", 2D)="white" {}
        _ProjectileMaterials("Material details", 2D)="gray" {}
        _SurfaceTile("Material tile", Float)=0
        _HDTexture("HD surface", 2D)="white" {}
        _HDPresent("Uses HD surface", Float)=0
        _Team("Team layer", Float)=0
        _TeamColor("Team color", Color)=(0.1,0.3,0.95,1)
        _Tint("Tint", Color)=(1,1,1,1)
        _NativeAlpha("Geoset alpha", Range(0,1))=1
        _SrcBlend("Source blend", Float)=1
        _DstBlend("Destination blend", Float)=0
        _ZWrite("Depth write", Float)=1
        _Cutoff("Alpha cutoff", Range(0,1))=.02
    }
    SubShader {
        Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout"}
        Cull Off
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _ProjectileMaterials, _HDTexture;
            float4 _MainTex_ST;
            fixed4 _TeamColor,_Tint;
            float _SurfaceTile,_NativeAlpha,_Team,_Cutoff,_HDPresent,_HumanHD;

            struct Varyings {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float3 world:TEXCOORD2;
            };

            Varyings vert(appdata_base input) {
                Varyings output;
                output.pos=UnityObjectToClipPos(input.vertex);
                output.uv=TRANSFORM_TEX(input.texcoord,_MainTex);
                output.normal=UnityObjectToWorldNormal(input.normal);
                output.world=mul(unity_ObjectToWorld,input.vertex).xyz;
                return output;
            }

            float4 frag(Varyings input):SV_Target {
                float4 original=tex2D(_MainTex,input.uv);
                float alpha=lerp(original.a,1,_Team)*_NativeAlpha*_Tint.a;
                clip(alpha-_Cutoff);
                original.rgb=lerp(original.rgb,tex2D(_HDTexture,input.uv).rgb,_HDPresent*_HumanHD);
                float3 baseColor=lerp(original.rgb,lerp(_TeamColor.rgb,original.rgb,original.a),_Team);
                float2 cell=float2(fmod(_SurfaceTile,4),2-floor(_SurfaceTile/4));
                float2 uv=frac(input.uv*1.73);
                float3 layer=tex2D(_ProjectileMaterials,(cell+lerp(.03,.97,uv))/float2(4,3)).rgb;
                float grain=dot(layer,float3(.299,.587,.114));
                float3 normal=normalize(input.normal+float3(.0001,.0001,.0001));
                float3 view=normalize(_WorldSpaceCameraPos-input.world);
                normal*=dot(normal,view)<0?-1:1;
                float key=.71+.29*saturate(dot(normal,normalize(float3(-.48,.76,-.38))));
                float gleam=pow(saturate(dot(normal,normalize(view+float3(-.25,.84,-.38)))),12);
                float3 surface=baseColor*lerp(1,grain*1.15+.40,.37);
                surface=lerp(surface,layer*lerp(.53,1.24,max(max(baseColor.r,baseColor.g),baseColor.b)),.24);
                float spec=gleam*(.12+grain*.14)*smoothstep(.10,.60,grain);
                return float4((surface*key+spec*float3(.83,.91,1))*_Tint.rgb,alpha);
            }
            ENDCG
        }
    }
}
