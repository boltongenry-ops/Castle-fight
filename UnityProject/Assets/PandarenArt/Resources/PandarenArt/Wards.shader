Shader "CastleFight/PandarenWards" {
 Properties {
  [HideInInspector] _MainTex("Compatibility texture",2D)="white" {}
  _Tint("Jade color",Color)=(.03,.90,.23,1)
  _Power("Glow intensity",Float)=1
  _Rate("Pulse rate",Float)=1
  _Crests("Traveling pulses",Float)=1
  _Phase("Phase shift",Float)=0
  [HideInInspector] _DstBlend("Additive bounds exclusion",Float)=1
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off ZWrite Off Blend SrcAlpha One
  Pass {
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   half4 _Tint;
   half _Power,_Rate,_Crests,_Phase;
   struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float2 kind:TEXCOORD1; float2 fade:TEXCOORD2; };
   struct v2f { float4 pos:SV_POSITION; half2 uv:TEXCOORD0; half3 detail:TEXCOORD1; };
   v2f vert(appdata v){
    v2f o;
    float4 world=mul(unity_ObjectToWorld,v.vertex);
    if(v.kind.x>.375 && v.kind.x<.625)
      world.y+=sin(_Time.y*4.7+v.kind.y*6.0-v.uv.x*4.2)*v.uv.x*v.uv.x*.027;
    o.pos=mul(UNITY_MATRIX_VP,world);
    o.uv=v.uv;
    o.detail=half3(v.fade.x, v.kind.x*4, v.kind.y);
    return o;
   }
   half4 frag(v2f i):SV_Target{
    half alpha=1,power=_Power;
    half3 tint=_Tint.rgb;
    if(i.detail.y>2.5){
      half arc=i.uv.x*6.283185*_Crests-(_Time.y*_Rate+_Phase);
      half crest=pow(.5+.5*cos(arc),4.7);
      half edge=pow(saturate(1-abs(i.uv.y*2-1)),1.65);
      alpha=edge*(.29+.71*crest);
      power*=.54+1.05*crest;
    }else if(i.detail.y>.5){
      alpha=i.detail.x;
      if(i.detail.y>1.5)power*=(.57+.43*sin(_Time.y*_Rate+_Phase-i.uv.x*3.14+i.detail.z))*1.12;
    }else{
      tint=half3(.18,1,.34);
      power*=1.88;
    }
    return half4(tint*power,alpha*_Tint.a);
   }
   ENDCG
  }
 }
 Fallback Off
}
