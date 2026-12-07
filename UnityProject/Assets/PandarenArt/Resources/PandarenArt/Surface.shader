Shader "CastleFight/PandarenSurface" {
 Properties {
  _MainTex("Diffuse",2D)="white" {}
  _Tint("Tint",Color)=(1,1,1,1)
  _NormalMap("Normal",2D)="bump" {}
  _ORMMap("Occlusion roughness metal",2D)="white" {}
  _EmissionMap("Emission",2D)="black" {}
  _EmissionTint("Emission tint",Color)=(0,0,0,1)
  _HasNormal("Normal texture",Float)=0
  _HasORM("ORM texture",Float)=0
  _Metal("Metallic",Float)=0
  _Rough("Roughness",Float)=0.65
  _Jade("Jade polish",Float)=0
  _Runes("Rune pulse",Float)=0
  _Cutoff("Alpha cutoff",Float)=0.01
  [HideInInspector] _DstBlend("Opaque bounds inclusion",Float)=0
 }
 SubShader {
  Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
  Cull Off
  Pass {
   Tags { "LightMode"="ForwardBase" }
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "Lighting.cginc"
   #include "UnityPBSLighting.cginc"

   sampler2D _MainTex,_NormalMap,_ORMMap,_EmissionMap;
   half4 _Tint,_EmissionTint;
   half _HasNormal,_HasORM,_Metal,_Rough,_Jade,_Runes,_Cutoff;

   struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float2 armor:TEXCOORD1; };
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 normal:TEXCOORD1; float3 world:TEXCOORD2; half mask:TEXCOORD3; };
   v2f vert(appdata v){
    v2f o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.uv=v.uv;
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
    o.mask=v.armor.x;
    return o;
   }
   half4 frag(v2f i):SV_Target{
    half4 source=tex2D(_MainTex,i.uv)*_Tint;
    clip(source.a-_Cutoff);
    half3 n=normalize(i.normal);
    if(_HasNormal>.5){
      float3 p1=ddx(i.world),p2=ddy(i.world);
      float2 u1=ddx(i.uv),u2=ddy(i.uv);
      float3 tangent=p1*u2.y-p2*u1.y,bitangent=p2*u1.x-p1*u2.x;
      float inv=rsqrt(max(dot(tangent,tangent),dot(bitangent,bitangent))+1e-10);
      half3 bump=tex2D(_NormalMap,i.uv).xyz*2-1;
      n=normalize((tangent*bump.x+bitangent*bump.y)*inv+n*bump.z);
    }
    half3 orm=lerp(half3(1,1,1),tex2D(_ORMMap,i.uv).rgb,_HasORM);
    half jade=i.mask*_Jade;
    half luminance=dot(source.rgb,half3(.2126,.7152,.0722));
    half3 polished=lerp(half3(.035,.105,.067),half3(.38,.73,.50),saturate(sqrt(luminance)*1.17));
    half3 albedo=lerp(source.rgb,polished,jade*.62);
    half3 specular;
    half nonmetal;
    half3 diffuse=DiffuseAndSpecularFromMetallic(albedo,saturate(orm.b*_Metal*(1-jade*.32)+jade*.10),specular,nonmetal);
    UnityLight light;
    light.color=_LightColor0.rgb;
    light.dir=normalize(UnityWorldSpaceLightDir(i.world));
    light.ndotl=saturate(dot(n,light.dir));
    UnityIndirect indirect;
    half3 ambient=max(UNITY_LIGHTMODEL_AMBIENT.rgb,ShadeSH9(float4(n,1)));
    indirect.diffuse=(ambient+half3(.16,.17,.16))*orm.r;
    indirect.specular=UNITY_LIGHTMODEL_AMBIENT.rgb*.42*orm.r;
    half3 view=normalize(UnityWorldSpaceViewDir(i.world));
    half grazing=1-saturate(dot(view,n));
    half smoothness=1-saturate(orm.g*_Rough*(1-jade*.25));
    half3 color=UNITY_BRDF_PBS(diffuse,specular,nonmetal,smoothness,n,view,light,indirect).rgb;
    half3 emit=tex2D(_EmissionMap,i.uv).rgb;
    half runes=saturate((dot(emit,half3(.21,.72,.07))-.045)*3.3);
    // The RTS camera often sees the shadowed top of the face and shield together.
    color=lerp(color,max(color,albedo),.55+.19*jade);
    color+=albedo*.18*orm.r+emit*_EmissionTint.rgb+grazing*grazing*jade*half3(.018,.27,.095);
    color+=runes*_Runes*(.47+.39*sin(_Time.y*2.69))*half3(.035,1,.25);
    return half4(color,source.a);
   }
   ENDCG
  }
 }
 Fallback Off
}
