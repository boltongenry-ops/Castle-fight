Shader "CastleFight/EluneGround" {
 Properties { _MainTex("WC3 atlas",2D)="white" {} _Layer("Overlay",Float)=0 _MoonBlend("Moon transformation",Range(0,1))=0 }
 SubShader {
  Tags {"Queue"="Geometry" "RenderType"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   Tags {"LightMode"="ForwardBase"}
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "Lighting.cginc"
   sampler2D _MainTex; float _Layer,_MoonBlend;
   struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float3 normal:TEXCOORD1;float2 world:TEXCOORD2;};
   v2f vert(appdata_base v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;o.normal=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xz;return o;}
   fixed4 frag(v2f i):SV_Target {
    fixed4 c=tex2D(_MainTex,i.uv);
    c.a=lerp(1,c.a,_Layer);clip(c.a-.01);
    float grass=saturate((c.g-max(c.r,c.b)) * 8);
    float grey=dot(c.rgb,float3(.27,.57,.16));
    float3 silver=grey*float3(.67,.82,1.05);
    float vein=pow(saturate(1-abs(sin(i.world.x*.19+sin(i.world.y*.27)*2.0+sin(i.world.x*.47)*.7)))*grass,32);
    float front=smoothstep(-10,10,lerp(-220,230,_MoonBlend)-i.world.x);
    c.rgb=lerp(c.rgb,lerp(c.rgb*float3(.69,.74,.94),silver,grass)+vein*float3(.15,.20,.34),front);
    c.rgb*=UNITY_LIGHTMODEL_AMBIENT.rgb+_LightColor0.rgb*saturate(dot(normalize(i.normal),normalize(_WorldSpaceLightPos0.xyz)));
    return c;
   }
   ENDCG
  }
 }
}
