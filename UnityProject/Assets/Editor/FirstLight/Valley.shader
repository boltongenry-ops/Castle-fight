Shader "Hidden/CF/FirstLight" {
Properties { _MainTex("Atlas",2D)="white"{} _Mode("Mode",Float)=0 _Tone("Tone",Color)=(1,1,1,1) }
SubShader { Pass {
Cull Off
CGPROGRAM
#pragma target 3.5
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _Tone;
float _Mode,_FilmTime,_Storm;
float4 _Flash,_Spots[64];
int _CastCount;
struct v2f {float4 pos:SV_POSITION; float3 wp:TEXCOORD0; float3 norm:TEXCOORD1; float2 uv:TEXCOORD2;};
v2f vert(appdata_base v){
 v2f o;
 if(_Mode==4) {
    float a=_FilmTime*4+unity_ObjectToWorld[0].w*.4+7*v.texcoord.y+v.texcoord.x;
    v.vertex.z+=v.texcoord.y*(.24*sin(a)+.11*sin(1.7*a));
    v.vertex.x+=.45*v.texcoord.y*v.texcoord.y;
 }
 o.pos=UnityObjectToClipPos(v.vertex);o.wp=mul(unity_ObjectToWorld,v.vertex).xyz;
 o.uv=v.texcoord;o.norm=UnityObjectToWorldNormal(v.normal);return o;
}
float hash(float2 p){float3 p3=frac(p.xyx*.1031);p3+=dot(p3,p3.yzx+33.33);return frac((p3.x+p3.y)*p3.z);}
float n(float2 p){
 float2 a=floor(p),f=frac(p); f=f*f*(3-2*f);
 return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
}
float fb(float2 p){float f=0;float w=.53;for(int i=0;i<6;i++){f+=n(p)*w;p=mul(float2x2(1.61,1.31,-1.31,1.61),p)+3.7;w*=.496;}return f;}
float3 haze(float3 c,float d,float sun){
 float3 m=lerp(float3(.29,.335,.425),float3(1,.56,.27),sun);
 return lerp(c,m,1-exp(-max(0,d-8)*.0085));
}
float4 frag(v2f i):SV_Target{
 float3 p=i.wp;float3 D=normalize(p-_WorldSpaceCameraPos);
 float dist=length(p-_WorldSpaceCameraPos);
 float3 L=normalize(float3(-.69,.195,.72));
 float s=saturate(dot(L,D)),sun=pow(s,5);
 float3 amber=float3(1,.49,.15);
 if(_Mode==0){
    float h=max(.01,D.y);
    float2 uv=D.xz/(h+.09)+float2(.018*_FilmTime,0);
    float c=fb(uv*1.65+fb(uv*.74)*1.8);
    float shade=fb(uv*1.65+fb(uv*.74)*1.8+L.xz*.19);
    float3 sky=lerp(float3(.045,.095,.2),float3(.88,.52,.34),exp(-h*4.8));
    sky+=sun*amber*(.35+.7*exp(-h*3));
    float3 cloud=lerp(float3(.075,.085,.16),float3(.43,.285,.28),exp(-h*2.7));
    cloud+=max(0,c-shade)*float3(1,.56,.38)*2.1;
    cloud+=(.35+.65*sun)*float3(1,.43,.14)*pow(saturate(1-c),3);
    sky=lerp(sky,cloud,smoothstep(.285,.68,c)*smoothstep(.0,.13,h));
    sky+=pow(s,46)*float3(.94,.31,.06)*.57+pow(s,450)*float3(1,.65,.25)*.74;
    sky+=smoothstep(.99934,.9996,s)*float3(1.4,1.22,1);
    sky*=1-_Storm*.32;
    return float4(sky,1);
 }
 float3 N=normalize(i.norm);float3 col;
 float light=saturate(dot(N,L));
 if(_Mode==6){
    float y=i.uv.y;
    float hgt=mul(unity_WorldToObject,float4(p,1)).y;
    float sx=mul(unity_WorldToObject,float4(p,1)).x;
    float front=step(mul(unity_WorldToObject,float4(p,1)).z,.002);
    float band=.42+.47*smoothstep(-.32,.23,hgt)+.21*exp(-abs(hgt+.07)*35);
    float shine=exp(-abs(sx-hgt*1.3-(_FilmTime-30.56)*5)*2.3);
    return float4(lerp(float3(.14,.047,.015),band*float3(1.33,1,.48)+float3(.08,.084,.085)+shine*.92,front),1);
 }
 if(_Mode==1){
    float2 x=p.xz*float2(.76,1.22);x.y+=.024*n(x*7);
    x.x+=hash(floor(x.yy))*.51;
    float2 edge=.5-abs(frac(x)-.5);
    float seam=min(edge.x,edge.y);
    float dirt=fb(x*3.1), wet=n(x*.47+dirt*.88);
    float rock=smoothstep(.012,.06,seam);
    float grain=n(x*28);
    float v=.08+(.11+.13*hash(floor(x)))*rock+.15*(dirt-.5)+.07*(grain-.5);
    col=v*float3(.81,.91,1.04);
    col=lerp(col, float3(.19,.148,.13)*(.4+1.3*dirt),smoothstep(6,11,abs(p.z)+dirt*2));
    float3 R=reflect(D,normalize(float3(.085*(grain-.5),1,.13*(dirt-.5))));
    col+=pow(saturate(dot(R,L)),30)*amber*(.24+.83*wet)*rock;
    col+=float3(.28,.35,.46)*pow(1-abs(D.y),5)*(.35+wet);
    float oc=0;
    for(int j=0;j<_CastCount;j++){
       float2 v=(p.xz-_Spots[j].xy)*_Spots[j].z;
       oc=max(oc,saturate(1-dot(v,v))*_Spots[j].w);
    }
    col*=1-oc;
 }else if(_Mode==2){
    float g=fb(p.xz*.42+p.y*.23);
    col=lerp(float3(.046,.039,.08),float3(.33,.31,.34),g)*(.5+light*.83);
    col+=light*amber*.19;
    col+=float3(.27,.29,.34)*smoothstep(16,23,p.y+6*g)*smoothstep(.28,.81,N.y);
 }else if(_Mode==3){
    float3 a=tex2D(_MainTex,i.uv).rgb;
    col=a*(float3(.51,.55,.69)+float3(1,.76,.49)*light);
    col+=pow(1-abs(dot(N,D)),3)*light*amber*.4;
 }else if(_Mode==4){
    float2 q=i.uv;
    float x=abs(q.x-.5);
    float trim=min(min(q.x,1-q.x),min(q.y,1-q.y));
    float badge=abs(x+abs(q.y-.49)*1.37-.27);
    float crest=step(badge,.035)+step(x,.029)*step(abs(q.y-.5),.31);
    col=lerp(_Tone.rgb,float3(.96,.63,.24),saturate(crest+step(trim,.035)));
    col*=.76+.25*cos(q.y*7+q.x+_FilmTime*4+unity_ObjectToWorld[0].w*.4)+.07*n(q*120);
 }else{
    col=_Tone.rgb*(.62+light*.75)*(.74+.32*n(p.xy*8+p.z*8));
 }
 col+=_Flash.w*float3(1,.53,.17)/(1+.44*dot(p-_Flash.xyz,p-_Flash.xyz));
 return float4(haze(col,dist,sun),1);
}
ENDCG
} }
}
