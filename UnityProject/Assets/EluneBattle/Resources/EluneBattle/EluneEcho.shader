Shader "CastleFight/EluneEcho" {
 Properties {_MainTex("Original alpha",2D)="white"{} _NativeAlpha("Geoset",Float)=1 _Tint("Tint",Color)=(.4,.34,.77,.34)}
 SubShader{
  Tags {"Queue"="Transparent+10" "RenderType"="Transparent"}
  Blend SrcAlpha One Cull Back ZWrite Off
  Pass{
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;float _NativeAlpha;
   struct v2f{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float3 eye:TEXCOORD2;};
   v2f vert(appdata_base v){v2f o;o.p=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;o.n=UnityObjectToWorldNormal(v.normal);o.eye=_WorldSpaceCameraPos-mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
   fixed4 frag(v2f i):SV_Target{float a=tex2D(_MainTex,i.uv).a*_NativeAlpha;clip(a-.15);float rim=pow(1-saturate(abs(dot(normalize(i.n),normalize(i.eye)))),1.7);return fixed4(.28,.38,.8,a*(.025+rim*.24));}
   ENDCG
  }
 }
}
