Shader "CastleFight/ChaosLava" {
    Properties {
        _MainTex("Terrain atlas", 2D) = "white" {}
        _Layer("Tile overlay", Float) = 0
        _SealFront("Eruption front", Vector) = (160,0,-10,4)
        _SealRock("Volcanic terrain atlas", 2D) = "grey" {}
        _SealRockNative("Atlas matches layer UV", Float) = 0
        _SealRockReady("Volcanic texture present", Float) = 0
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;
            sampler2D _SealRock;
            float _Layer;
            float _SealRockNative;
            float _SealRockReady;
            float4 _SealFront;

            struct Surface {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 ground : TEXCOORD2;
            };

            Surface vert(appdata_base v) {
                Surface o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.ground = mul(unity_ObjectToWorld,v.vertex).xz;
                return o;
            }

            float hash(float2 p) {
                float3 q = frac(float3(p.xyx)*.1031);
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            float noise(float2 p) {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                            lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }

            fixed4 frag(Surface i) : SV_Target {
                fixed4 tile = tex2D(_MainTex,i.uv);
                tile.a = lerp(1,tile.a,_Layer);
                clip(tile.a-.01);
                float2 world = i.ground;
                float3 light = UNITY_LIGHTMODEL_AMBIENT.rgb+_LightColor0.rgb*saturate(dot(normalize(i.normal),normalize(_WorldSpaceLightPos0.xyz)));
                float large = noise(world*.105);
                float frontDelta = length(world-_SealFront.xy)-_SealFront.z+(large-.5)*9;
                float front = 1-smoothstep(-_SealFront.w,_SealFront.w,frontDelta);
                float distanceFromKeep = _SealFront.x-world.x+(large-.5)*22;
                float corruption = 1-smoothstep(22,249,distanceFromKeep);
                float ash = front*lerp(.16,1,corruption);
                float tileLight = dot(tile.rgb,float3(.25,.62,.13));
                float2 rockUV = float2(.626,.501)+frac(world*.105)*float2(.122,.241);
                float3 rock = tex2D(_SealRock,lerp(rockUV,i.uv,_SealRockNative)).rgb;
                float3 basalt = lerp(float3(.048,.033,.030)+tileLight*float3(.30,.25,.22),
                    rock*(.66+.44*tileLight),_SealRockReady)*(.76+.47*large)*light;

                float fault = world.y+5.7*sin(world.x*.044)+(large-.5)*14;
                float bank = 1-smoothstep(2.1,lerp(7,13,corruption),abs(abs(fault)-20));
                float pool = smoothstep(.76,1,corruption)*smoothstep(.48,.71,large)*smoothstep(12,24,abs(fault));
                float bed = saturate(bank+pool)*smoothstep(.16,.76,corruption);
                float drift = frac(_Time.y*.027)*36;
                float2 flowPoint = float2(world.x*.13-drift,world.y*.24+large*.7);
                float flowing = noise(flowPoint);
                float lap = noise(float2(world.x*.13+(36-drift),world.y*.24+large*.7));
                flowing = lerp(flowing,lap,smoothstep(30,36,drift));
                float crust = noise(world*.36+large*1.3);
                float crustEdge = abs(crust-(.49+.19*(large-.5)));
                float cracks = 1-smoothstep(.018,.075,crustEdge);
                float hot = saturate(smoothstep(.18,.76,flowing)*(.63+.37*cracks)+.22*large);
                float liquid = bed*smoothstep(.28,.62,flowing+(crust-.42)*.44+bed*.10);
                float exposed = saturate(liquid+cracks*bed*.72);
                float halo = bed*(.34+.66*flowing)*(1-smoothstep(.04,.24,crustEdge));
                float3 magma = lerp(float3(.45,.056,.009),float3(1.22,.32,.018),hot);
                magma = lerp(magma,float3(1.4,.83,.29),smoothstep(.81,1,hot));
                float3 volcanic = lerp(basalt+halo*float3(.20,.034,.004),magma,exposed);
                float erupting = (1-smoothstep(0,5,abs(frontDelta)))*(.15+.85*large);
                return fixed4(lerp(tile.rgb*light,volcanic,ash)+erupting*corruption*float3(.51,.12,.014),tile.a);
            }
            ENDCG
        }
    }
}
