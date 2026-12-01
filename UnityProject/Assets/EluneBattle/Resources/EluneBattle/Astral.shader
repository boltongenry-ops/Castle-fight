Shader "CastleFight/Astral" {
 Properties {_MainTex("Original alpha",2D)="white"{} _NativeAlpha("Geoset",Float)=1}
 SubShader{
  Tags {"Queue"="Transparent+5" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha Cull Back ZWrite Off
  Pass{
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;float _NativeAlpha;
   struct v2f{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float3 eye:TEXCOORD2;float height:TEXCOORD3;};
   v2f vert(appdata_base v){v2f o;o.p=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;o.n=UnityObjectToWorldNormal(v.normal);float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;o.eye=_WorldSpaceCameraPos-w;o.height=w.y;return o;}
   fixed4 frag(v2f i):SV_Target{fixed4 skin=tex2D(_MainTex,i.uv);float a=skin.a*_NativeAlpha;clip(a-.2);float rim=pow(1-saturate(abs(dot(normalize(i.n),normalize(i.eye)))),1.4);float wave=.5+.5*sin(i.height*4-_Time.y*3);return fixed4(lerp(skin.rgb*.28,float3(.32,1,.66),.72)+rim*float3(.3,.7,.5),a*(.36+rim*.35+wave*.06));}
   ENDCG
  }
 }
}
