Shader "CastleFight/EluneDisk" {
 Properties {_MainTex("Moon",2D)="white" {} _Eclipse("Eclipse",Range(0,1))=0}
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;float _Eclipse;
   struct v2f{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   v2f vert(appdata_base v){v2f o;o.p=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;return o;}
   fixed4 frag(v2f i):SV_Target{
    fixed4 moon=tex2D(_MainTex,i.uv);float2 p=i.uv-.5;
    float r=length(p);
    float umbra=1-smoothstep(.426,.442,length(p-float2(lerp(1.1,0,_Eclipse),.012)));
    float halo=exp(-abs(r-.434)*95)*saturate(_Eclipse*1.8)*.65;
    float3 lit=moon.rgb*float3(.92,.96,1.06)*(1-umbra*.985);
    lit+=halo*float3(.20,.29,.55);
    return fixed4(lit,max(moon.a,halo*.7));
   }
   ENDCG
  }
 }
}
