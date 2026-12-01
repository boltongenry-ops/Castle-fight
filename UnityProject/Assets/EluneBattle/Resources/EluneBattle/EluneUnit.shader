Shader "CastleFight/EluneUnit" {
 Properties {
  _MainTex("Original UV and alpha",2D)="white" {}
  _MoonAtlas("Silver eclipse atlas",2D)="white" {}
  _Team("Team layer",Float)=0
  _TeamColor("Team color",Color)=(.4,.4,.9,1)
  _Tint("Native object tint",Color)=(1,1,1,1)
  _NativeAlpha("Native geoset alpha",Range(0,1))=1
  _SrcBlend("Native source blend",Float)=1
  _DstBlend("Native destination blend",Float)=0
  _ZWrite("Native depth write",Float)=1
  _Unlit("Native unlit layer",Float)=.18
  _Cutoff("Native alpha cutoff",Range(0,1))=.02
 }
 SubShader {
  Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout"}
  Cull Off Blend [_SrcBlend] [_DstBlend] ZWrite [_ZWrite]
  Pass {
   Tags {"LightMode"="ForwardBase"}
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "Lighting.cginc"
   sampler2D _MainTex,_MoonAtlas;float4 _MainTex_ST;fixed4 _TeamColor,_Tint;
   float _Team,_NativeAlpha,_Unlit,_Cutoff;
   struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float3 normal:TEXCOORD1;float3 eye:TEXCOORD2;};
   v2f vert(appdata_base v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);o.normal=UnityObjectToWorldNormal(v.normal);o.eye=_WorldSpaceCameraPos-mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
   fixed4 frag(v2f i):SV_Target {
    fixed4 original=tex2D(_MainTex,i.uv);
    fixed3 skin=tex2D(_MoonAtlas,i.uv).rgb;
    float alpha=lerp(original.a,1,_Team)*_NativeAlpha*_Tint.a;clip(alpha-_Cutoff);
    fixed3 rgb=lerp(skin,lerp(_TeamColor.rgb,skin,original.a),_Team);
    float3 n=normalize(i.normal);
    fixed3 lighting=UNITY_LIGHTMODEL_AMBIENT.rgb+_LightColor0.rgb*saturate(dot(n,normalize(_WorldSpaceLightPos0.xyz)));
    float metal=saturate(min(skin.r,skin.g)*2.0-.6);
    float rim=pow(1-saturate(abs(dot(n,normalize(i.eye)))),3)*metal;
    rgb=rgb*lerp(lighting,fixed3(1,1,1),_Unlit)+rim*fixed3(.13,.18,.25);
    return fixed4(rgb*_Tint.rgb,alpha);
   }
   ENDCG
  }
 }
}
