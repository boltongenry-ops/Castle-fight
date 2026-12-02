Shader "CastleFight/Prototype/ImpactLight"
{
    Properties {
        _Tint ("Tint", Color) = (1,1,1,1)
        _ProjectileEnergy ("Projectile energy", 2D) = "black" {}
        _ProjectileMaterials ("Projectile materials", 2D) = "gray" {}
        _ClassicSpells ("Classic race spells", 2D) = "black" {}
        _WildSpells ("Swarm, jade, and steppe spells", 2D) = "black" {}
        _FrontierSpells ("Swamp, legion, and builder spells", 2D) = "black" {}
        [HideInInspector] _RaceSpellGeometry ("Race spell geometry", Float) = 1
        _TideDeepColor ("Deep tide color", Color) = (.034,.166,.275,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 data : TEXCOORD1; float4 tint : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 data : TEXCOORD1; float3 world : TEXCOORD2; float4 tint : COLOR; };
            fixed4 _Tint;
            fixed4 _TideDeepColor;
            sampler2D _ProjectileEnergy, _ProjectileMaterials;
            sampler2D _ClassicSpells, _WildSpells, _FrontierSpells;
            Varyings vert(Input v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.data = v.data;
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.tint = v.tint * _Tint;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3.0-2.0*f);
                return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x),
                            lerp(hash(i+float2(0,1)), hash(i+1.0), f.x), f.y);
            }

            float4 tideSurface(Varyings i,bool wake)
            {
                float2 uv=i.uv;
                float time=i.data.y;
                float border=smoothstep(.018,.19,uv.x)*smoothstep(.018,.19,1-uv.x);
                float flow=noise(float2(uv.x*16.5+time*.56,uv.y*8.4-time*2.9));
                float comb=noise(float2(uv.x*40.+flow*1.1-time*.44,uv.y*26.+time*4.4));
                float fibers=abs(comb-.50);
                float cells=1.0-smoothstep(.028,.14,fibers);
                float3 foamWhite=float3(.81,.94,.98);
                if(wake)
                {
                    float along=smoothstep(.02,.35,uv.y)*smoothstep(.02,.105,1-uv.y);
                    float swash=exp(-abs(uv.y-(.89+.026*sin(uv.x*41+time*3.1)))*49.0);
                    float ripples=smoothstep(.30,.87,flow)*cells*.36;
                    float foam=saturate(swash*(.29+.70*flow)+ripples);
                    float opacity=i.tint.a*border*along*(.31+.46*foam);
                    float3 water=_TideDeepColor.rgb*lerp(.83,1.18,flow);
                    return float4(lerp(water,foamWhite,foam)*opacity,opacity);
                }

                float3 normal=normalize(cross(ddy(i.world),ddx(i.world))+float3(0,.0001,0));
                if(normal.y<0)normal=-normal;
                float3 view=normalize(_WorldSpaceCameraPos-i.world);
                float grazing=pow(1-saturate(abs(dot(normal,view))),2.8);
                float light=saturate(dot(normal,normalize(float3(-.44,.78,.39))));
                float crestCenter=.588+sin(uv.x*33.5+time*4.2)*.030+(flow-.5)*.048;
                float crest=exp(-abs(uv.y-crestCenter)*14.0);
                float skirt=exp(-abs(uv.y-(.89+(comb-.5)*.075))*31.0);
                float falling=smoothstep(.59,.77,uv.y)*smoothstep(.02,.16,1-uv.y);
                float foam=saturate(crest*(.59+.66*flow)*(.68+.32*cells)+skirt*cells*.82+falling*cells*flow*.63);
                float rills=smoothstep(.57,.84,comb)*(.35+.65*flow);
                float colorLight=.27*light+.21*grazing+.33*flow+.18*crest+.19*rills;
                float3 water=lerp(_TideDeepColor.rgb,float3(.22,.62,.78),saturate(colorLight));
                float opacity=border*i.tint.a*smoothstep(.015,.24,uv.y)*smoothstep(.004,.045,1-uv.y);
                opacity*=.68+.21*foam;
                return float4(lerp(water,foamWhite,foam)*opacity,opacity);
            }
            float4 raceSpell(Varyings i)
            {
                float2 p=i.uv*2-1;
                float mode=floor(i.data.y);
                float phase=frac(i.data.y)*6.283185;
                float2 motion=float2(cos(phase),sin(phase));
                float a=saturate(i.tint.a);
                float3 tint=i.tint.rgb;
                if(mode>6.5) // Windblown sand on a curved surface.
                {
                    float2 uv=i.uv;
                    float2 wave=motion*float2(.75,.28);
                    float grain=noise(float2(uv.x*14,uv.y*5.2)+wave);
                    float sheets=noise(float2(uv.x*4.4,uv.y*4.7)+float2(wave.x,-wave.y)+grain*.19);
                    float ends=smoothstep(.04,.34,uv.x)*(1-smoothstep(.67,.96,uv.x));
                    float altitude=smoothstep(.01,.20,uv.y)*(1-smoothstep(.53,1,uv.y));
                    float dust=smoothstep(.28,.83,sheets*.68+grain*.32);
                    float opacity=a*ends*altitude*dust*(.94-.36*uv.y);
                    float light=.48+.51*smoothstep(.21,.83,sheets*.7+grain*.3);
                    return float4(tint*light*opacity,opacity);
                }
                if(mode>5.5) // A hot core with soft light around it.
                {
                    float d=dot(p,p);
                    float core=exp(-d*13);
                    float light=(.39*exp(-d*4.8)+.94*core)*(1-smoothstep(.54,1,d))*a;
                    return float4(lerp(tint,float3(1,.98,.89),core*.83)*light,light*.24);
                }
                if(mode>4.5) // Silk or thin ionised gas between two points in space.
                {
                    float width=.38+.25*sin(p.x*7+phase);
                    float filament=exp(-p.y*p.y*23)*(1-smoothstep(.72,1,abs(p.x)));
                    float opacity=filament*a;
                    return float4(tint*(.48+width)*opacity,opacity*.79);
                }
                if(mode>3.5) // Camera-facing rim of a real ellipsoid.
                {
                    float angle=i.uv.x*6.283185;
                    float latitude=lerp(.39,3.011593,i.uv.y);
                    float3 normal=float3(sin(latitude)*cos(angle),-cos(latitude),sin(latitude)*sin(angle));
                    float3 view=normalize(_WorldSpaceCameraPos-i.world);
                    float facing=abs(dot(normal,view));
                    float rim=pow(saturate(1-facing),1.85);
                    float grain=noise(i.world.xz*1.6+i.world.y*.6+motion*.32);
                    float current=exp(-abs(frac(i.world.y*.64+phase*.15915+grain*.19)-.5)*15);
                    float opacity=a*(.07+.54*rim+.095*current);
                    float3 edge=tint*1.22+float3(.10,.19,.25);
                    float3 light=lerp(tint*.78,edge,saturate(rim+current*.16));
                    return float4(light*opacity,opacity);
                }
                if(mode>2.5) // Tapered flame. Its shape folds as it climbs.
                {
                    float h=i.uv.y;
                    float flutter=noise(float2(p.x*2.7,h*4.2)+motion*.72);
                    float center=sin(h*7.8+phase)*h*.26+(flutter-.5)*h*.56;
                    float spread=max(.045,(1-h)*(.59+.34*flutter));
                    float across=(p.x-center)/spread;
                    float flame=exp(-across*across)*smoothstep(.0,.13,h)*(1-smoothstep(.41,1,h));
                    float core=saturate((flame-.38)*1.8)*(1-smoothstep(.12,.61,h));
                    float opacity=flame*a;
                    return float4(lerp(tint*.61,lerp(tint,1,.74),core)*opacity*1.52,opacity*.62);
                }
                if(mode>1.5) // Shaded droplets and fragments with a small highlight.
                {
                    float grain=noise(p*4.5);
                    float d=length(p+float2((grain-.5)*.11,.05*p.x));
                    float body=(1-smoothstep(.52,.88,d))*a;
                    float gloss=exp(-dot(p+float2(.26,-.30),p+float2(.26,-.30))*8.2);
                    return float4(lerp(tint*.34,lerp(tint,1,.58),.25+.75*gloss)*body,body*.92);
                }

                float broad=noise(p*2.63+motion*.57);
                float folds=noise(p*6.79-motion*.79+broad*.8);
                float d=length(p*float2(1,mode<.5?1:.92));
                float density=smoothstep(.08,.70,1-d+(broad-.5)*.51+(folds-.5)*.22);
                float edge=(1-smoothstep(.64,1,d));
                float light=smoothstep(.22,.80,broad+folds*.29+p.y*.14);
                if(mode<.5) // Broken up wet patches, dust and embers seen from above.
                {
                    float patch=density*edge*(.23+.77*folds)*a;
                    float highlight=smoothstep(.65,.94,broad*.58+folds*.42)*.65;
                    float3 ground=lerp(tint*.14,lerp(tint,.94,.33),light*.48+highlight);
                    return float4(ground*patch,patch);
                }
                float opacity=density*edge*(.43+.57*broad)*a;
                float litFold=smoothstep(.38,.93,light);
                float3 scatter=lerp(tint*.32,lerp(tint,1,.42),.22+.78*litFold);
                return float4(scatter*opacity*(1+litFold*.24),opacity);
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv*2.0-1.0;
                float r = length(p);
                float style = i.data.x;
                float phase = i.data.y;
                float intensity;
                if(style>83.5)return tideSurface(i,style>84.5);
                if(style>47.5)return raceSpell(i);
                if (style > 31.5)
                {
                    float tile=style-32;
                    float2 cell=float2(fmod(tile,4),2-floor(tile/4));
                    float2 atlasUV=(cell+lerp(.03,.97,frac(i.uv))) / float2(4,3);
                    float3 pattern=tex2D(_ProjectileMaterials,atlasUV).rgb;
                    return float4(i.tint.rgb*lerp(.62,1.30,dot(pattern,float3(.299,.587,.114))),i.tint.a);
                }
                if (style > 16.5)
                {
                    float tile=style-17;
                    float2 cell=float2(fmod(tile,4),2-floor(tile/4));
                    float2 sampleUV=float2(lerp(i.uv.x,1-i.uv.x,phase),i.uv.y);
                    float3 energy=tex2D(_ProjectileEnergy,(cell+lerp(.01,.99,sampleUV))/float2(4,3)).rgb;
                    float envelope=smoothstep(0,.15,i.uv.x)*smoothstep(0,.15,1-i.uv.x)
                        *smoothstep(0,.12,i.uv.y)*smoothstep(0,.12,1-i.uv.y);
                    energy=max(0,energy-.034)*lerp(float3(1,1,1),i.tint.rgb,.60);
                    return float4(energy*i.tint.a*envelope,0);
                }
                if (style > 14.5)
                {
                    float rough=noise(p*13.0);
                    float ridge=noise(p*4.2+rough*.13);
                    float angle=atan2(p.y,p.x);
                    float breaks=abs(sin(angle*3.5+ridge*2.2+r*2.8));
                    float crevice=(1.0-smoothstep(.02,.24,breaks))*(.32+.68*rough);
                    float loose=smoothstep(.53,.86,rough)*(.25+.75*ridge);
                    float fade=(1.0-smoothstep(.58,1.0,r))*smoothstep(.0,.11,r);
                    float opacity=(crevice*.98+loose*.57)*fade*i.tint.a;
                    return float4(i.tint.rgb*(.25+.75*ridge)*opacity,opacity);
                }
                if (style > 13.5)
                {
                    float t = saturate(phase);
                    float2 curl = float2(noise(p*3.1+t*.48),noise(p*2.8-t*.71+.71))-.5;
                    float billow = noise((p+curl*.30)*4.4+float2(-t*1.7,t*.25));
                    float density = (1.0-smoothstep(.15,.99,length(p+curl*.39))) *
                                    smoothstep(.08,.84,billow+p.y*.13);
                    float shade = .61+.39*billow;
                    float opacity = density*i.tint.a;
                    return float4(i.tint.rgb*shade*opacity,opacity);
                }
                if (style > 12.5)
                {
                    float2 flow=float2(noise(p*4.8+.93),noise(p*4.8+1.81))-.5;
                    float crystals = noise((p+flow*.18)*12.0);
                    float frostLine=.64+.15*(noise(p*5.7)-.5);
                    float rim=exp(-abs(r-frostLine)*(12.0+crystals*8.0));
                    float frozen = (1.0-smoothstep(.1,.98,r))*smoothstep(.31,.90,crystals);
                    float alpha = (frozen*.78+rim*.81)*i.tint.a;
                    return float4(lerp(i.tint.rgb*.67,i.tint.rgb,crystals)*alpha,alpha);
                }
                if (style > 11.5)
                {
                    float rim = (1.0-smoothstep(.72,.79,r)) *
                                smoothstep(.60,.71,length(p-float2(.35,.19)));
                    return float4(i.tint.rgb*rim*i.tint.a,0.0);
                }
                if (style > 10.5)
                {
                    float flap = sin(phase*8.6);
                    float wing = abs(p.x)/(.85+.10*flap);
                    float sweep = p.y-wing*wing*(.43+.19*flap);
                    float edge = (.35+.15*sin(wing*8.7))*(1.0-wing*.9);
                    float feathers = .58+.42*pow(abs(sin((sweep+wing*.88)*15.0)),.72);
                    float plume = exp(-abs(sweep+.13+wing*.32)*7.0) *
                                  (1.0-smoothstep(.70,1.0,wing)) * feathers;
                    plume *= 1.0-smoothstep(edge,edge+.21,abs(sweep+.12+wing*.32));
                    float body = exp(-p.x*p.x*39.0)*exp(-abs(p.y-.20)*2.65);
                    float alpha = max(plume,body)*(1.0-smoothstep(.73,1.0,r))*i.tint.a;
                    return float4(i.tint.rgb*alpha,0.0);
                }
                if (style > 9.5)
                {
                    float lift=(p.y+1.0)*.5;
                    float curve=.19*sin(lift*3.14);
                    float width=.65*pow(max(0.0,sin(lift*3.14)),.79);
                    float leaf=(1.0-smoothstep(width*.77,width+.04,abs(p.x-curve))) *
                               smoothstep(.0,.13,lift)*(1.0-smoothstep(.85,1.0,lift));
                    float vein=exp(-abs(p.x-curve)*15.0);
                    float alpha=leaf*i.tint.a;
                    return float4(i.tint.rgb*alpha*(.70+.30*vein),alpha);
                }
                if (style > 8.5)
                {
                    float lift=(p.y+1.0)*.5;
                    float bend=sin(phase*5.2+lift*6.8)*lift*.31;
                    float flicker=noise(float2((p.x-bend)*3.2,lift*4.4-phase*2.7));
                    float spread=max(.045,(1.0-lift)*(.55+.35*flicker));
                    float tongue=exp(-abs(p.x-bend)*abs(p.x-bend)/(spread*spread)) *
                                 smoothstep(.03,.24,lift)*(1.0-smoothstep(.66,1.0,lift));
                    float alpha=tongue*(.49+.51*flicker)*i.tint.a;
                    return float4(i.tint.rgb*alpha,0.0);
                }
                if (style > 7.5)
                {
                    // A small wingbeat silhouette carried in the moving ground mist.
                    float flap = sin(phase*9.5+abs(p.x)*1.6);
                    float x = abs(p.x)/(0.87+flap*0.10);
                    float sweep = p.y-flap*x*x*0.30;
                    float upper = 0.12 + 0.27*sin(x*3.1) - 0.16*x*x;
                    float lower = -0.15 + 0.12*x + 0.17*sin(x*9.42)*sin(x*9.42);
                    float membrane = (1.0-smoothstep(0.82,1.0,x)) *
                                     (1.0-smoothstep(upper-0.045,upper+0.045,sweep)) *
                                     smoothstep(lower-0.06,lower+0.04,sweep);
                    float body = 1.0-smoothstep(0.66,1.0,length(p*float2(7.7,2.4)));
                    float alpha = max(membrane,body)*i.tint.a;
                    return float4(i.tint.rgb*alpha,alpha);
                }
                if (style > 6.5)
                {
                    // Feathered drifting volume, with independently lit folds.
                    float2 drift = float2(phase*0.35,-phase*0.27);
                    float broad = noise(p*1.78 + drift);
                    float fine = noise(p*4.3 - drift*0.76);
                    float density = saturate(1.0-dot(p,p)+(broad-0.56)*0.43+(fine-0.55)*0.16);
                    float edge = 1.0-smoothstep(0.63,1.0,r);
                    float alpha = density*density*edge*(0.43+0.57*broad)*i.tint.a;
                    float lighting = 0.51+0.51*smoothstep(0.22,0.87,broad+0.17*p.y);
                    return float4(i.tint.rgb*lighting*alpha,alpha);
                }
                if (style > 5.5)
                {
                    float knot = (1.0-smoothstep(0.55,0.96,r))*i.tint.a;
                    return float4(i.tint.rgb*knot,knot);
                }
                if (style > 4.5)
                {
                    float rope = (1.0-smoothstep(.61,.99,abs(p.y)))
                                 * (1.0-smoothstep(.84,1.0,abs(p.x)))*i.tint.a;
                    return float4(i.tint.rgb*rope,rope);
                }
                if (style > 3.5)
                {
                    // Continuous strokes for lightning and shield engravings.
                    float edge = 1.0-smoothstep(0.82,1.0,abs(p.x));
                    float core = exp(-p.y*p.y*24.0);
                    float halo = exp(-p.y*p.y*5.0);
                    intensity = edge*(0.78*core+0.22*halo);
                }
                else if (style < 0.5)
                {
                    // Soft glare, sparks and reflected light.
                    intensity = exp(-dot(p,p)*5.5) * (1.0-smoothstep(0.65,1.0,r));
                }
                else if (style < 1.5)
                {
                    // A broken leading edge, with softer light on both sides.
                    float angle = atan2(p.y,p.x);
                    float ripple = sin(angle*13.0+phase*7.0)*0.024 + sin(angle*27.0)*0.014;
                    float d = abs(r - 0.76 + ripple);
                    intensity = (0.30*exp(-d*d*170.0) + 0.72*exp(-d*d*3100.0))
                              * (0.62+0.38*sin(angle*11.0+phase*5.0));
                }
                else
                {
                    // Shared procedural puff. No sprite textures or square edge.
                    float2 q = p*3.3 + float2(phase*2.8,-phase*1.6);
                    float n = noise(q)*0.72 + noise(q*2.07)*0.28;
                    intensity = saturate((1.0-r*1.1 + (n-0.54)*0.73)*2.3)
                              * (1.0-smoothstep(0.62,1.0,r));
                    if (style < 2.5)
                    {
                        float hot = saturate((intensity-0.34)*1.5);
                        return float4(i.tint.rgb * (hot*0.88+intensity*0.32)*i.tint.a, 0.0);
                    }
                    return float4(i.tint.rgb*intensity*i.tint.a, intensity*i.tint.a);
                }
                return float4(i.tint.rgb*intensity*i.tint.a, 0.0);
            }
            ENDCG
        }
    }
}
