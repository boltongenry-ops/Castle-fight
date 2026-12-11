Shader "Hidden/CF/FilmStock" {
Properties { _MainTex("Scene",2D)="white"{} }
SubShader{ Pass{ ZWrite Off ZTest Always Cull Off
CGPROGRAM
#pragma vertex vert_img
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;float4 _MainTex_TexelSize; float _Burn,_Fade,_FilmTime;
float4 frag(v2f_img i):SV_Target{
 float2 q=i.uv;float2 xy=q-.5;
 float3 c=tex2D(_MainTex,q).rgb;
 float3 bloom=0;
 for(int k=0;k<12;k++){
    float2 u=float2(cos(k*2.40),sin(k*2.40))*(k+1);
    bloom+=max(0,tex2D(_MainTex,q+_MainTex_TexelSize.xy*u).rgb-.71);
 }
 c+=bloom*.071;
 c=(c-.37)*1.08+.37;
 c+=float3(.024,.043,.073)*saturate(1-c.r*2.2);
 c*=1-.83*dot(xy,xy);
 float title=smoothstep(28.55,28.96,_FilmTime);
 c*=1-title*.59*(1-smoothstep(.03,.16,abs(xy.y)))*(1-smoothstep(.32,.68,c.r)*smoothstep(.26,.65,c.g));
 c+=_Burn*float3(1,.8,.54);
 c+=.013*(frac(sin(dot(q,float2(342.3,273.8))+_FilmTime)*4733.9)-.5);
 return float4(saturate(c)*_Fade,1);
}
ENDCG
} }
}
