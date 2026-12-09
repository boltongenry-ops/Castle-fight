using UnityEngine;

namespace CastleFight {
    internal sealed class BattleAtmosphere {
        internal enum Weather { Clear, Rain, Snow }

        internal readonly struct Frame {
            internal readonly float hour, daylight, twilight, precipitation;
            internal readonly Weather weather;

            internal Frame(float hour, float daylight, float twilight, Weather weather, float precipitation) {
                this.hour=hour;
                this.daylight=daylight;
                this.twilight=twilight;
                this.weather=weather;
                this.precipitation=precipitation;
            }
        }

        const float HoursPerSecond=24f/480f;
        const float WeatherPeriod=145f;
        static readonly int Top=Shader.PropertyToID("_Top"), Horizon=Shader.PropertyToID("_Horizon");
        static readonly int Ground=Shader.PropertyToID("_Ground"), GroundHorizon=Shader.PropertyToID("_GroundHorizon");

        Light sun;
        Color ambient, sunColor, skyTop, skyHorizon, skyGround, skyGroundHorizon;
        Quaternion sunRotation;
        float sunIntensity, lightUpdatedAt=float.NegativeInfinity;
        Material originalSky, sky;
        bool active;
        Frame current;
        Precipitation rain, snow;

        internal bool Active=>active;
        internal Frame Current=>current;

        internal static uint Seed(string matchId, int round) {
            unchecked {
                uint hash=2166136261;
                foreach(char ch in matchId)hash=(hash^ch)*16777619;
                return (hash^(uint)round)*16777619;
            }
        }

        internal static Frame Sample(float elapsed, uint seed, bool spellSnow=false) {
            elapsed=Mathf.Max(0,elapsed);
            float hour=Mathf.Repeat(8+elapsed*HoursPerSecond,24);
            float sunrise=Ease((hour-5)/3), sunset=Ease((hour-17)/3);
            float daylight=sunrise*(1-sunset);
            float twilight=Mathf.Max(1-Mathf.Abs(hour-6.5f)/2.4f,1-Mathf.Abs(hour-18.5f)/2.4f);
            int period=Mathf.FloorToInt(elapsed/WeatherPeriod);
            uint draw=WeatherDraw(seed,period);
            float start=42+(draw&31);
            float duration=38+((draw>>6)&15);
            float age=elapsed-period*WeatherPeriod-start;
            if(spellSnow||age<0||age>=duration)
                return new Frame(hour,daylight,Mathf.Max(0,twilight),Weather.Clear,0);
            float strength=Ease(age/5)*Ease((duration-age)/7);
            return new Frame(hour,daylight,Mathf.Max(0,twilight),
                ((draw>>12)&3)==0?Weather.Snow:Weather.Rain,strength);
        }

        static float Ease(float value)=>Mathf.SmoothStep(0,1,value);

        static uint WeatherDraw(uint seed, int period) {
            unchecked {
                uint x=seed+0x9E3779B9u*(uint)(period+1);
                x=(x^(x>>16))*0x21F0AAADu;
                x=(x^(x>>15))*0x735A2D97u;
                return x^(x>>15);
            }
        }

        void CaptureLighting() {
            ambient=RenderSettings.ambientLight;
            sun=RenderSettings.sun;
            if(sun) {
                sunColor=sun.color;
                sunIntensity=sun.intensity;
                sunRotation=sun.transform.rotation;
            }
            originalSky=RenderSettings.skybox;
            if(originalSky&&originalSky.HasProperty(Top)&&originalSky.HasProperty(Horizon)&&
                originalSky.HasProperty(Ground)&&originalSky.HasProperty(GroundHorizon)) {
                sky=new Material(originalSky);
                skyTop=sky.GetColor(Top);
                skyHorizon=sky.GetColor(Horizon);
                skyGround=sky.GetColor(Ground);
                skyGroundHorizon=sky.GetColor(GroundHorizon);
                RenderSettings.skybox=sky;
            }
            active=true;
        }

        internal void Render(float elapsed, uint seed, bool spellSnow, Camera camera, Transform parent, float groundLevel) {
            var next=Sample(elapsed,seed,spellSnow);
            if(!active)CaptureLighting();
            bool changed=next.weather!=current.weather;
            current=next;
            if(changed||Mathf.Abs(elapsed-lightUpdatedAt)>=.08f) {
                ApplyLighting(current);
                lightUpdatedAt=elapsed;
            }
            if(!camera)return;
            var centerRay=camera.ViewportPointToRay(new Vector3(.5f,.5f));
            var ground=new Plane(Vector3.up,Vector3.up*groundLevel);
            if(!ground.Raycast(centerRay,out float distance))return;
            Vector3 center=centerRay.GetPoint(distance)+Vector3.up*25;
            float width=Mathf.Clamp(distance*1.62f*Mathf.Max(1,camera.aspect/1.55f),46,190);
            float depth=Mathf.Clamp(distance*1.48f,42,158);
            var extent=new Vector3(width,2,depth);

            if(current.weather==Weather.Rain)rain??=new Precipitation(false,parent);
            if(current.weather==Weather.Snow)snow??=new Precipitation(true,parent);
            rain?.Update(center,extent,current.weather==Weather.Rain?current.precipitation:0);
            snow?.Update(center,extent,current.weather==Weather.Snow?current.precipitation:0);
        }

        void ApplyLighting(Frame frame) {
            float clouds=frame.precipitation;
            bool snowing=frame.weather==Weather.Snow;
            float twilight=frame.twilight*(1-clouds*.54f);
            Color lit=Color.Lerp(new Color(.29f,.33f,.49f),ambient,frame.daylight);
            lit=Color.Lerp(lit,new Color(.47f,.38f,.37f),twilight*.43f);
            Color overcastTint=snowing?new Color(.81f,.94f,1.14f):new Color(.83f,.89f,1);
            RenderSettings.ambientLight=Color.Lerp(lit,lit*overcastTint,clouds*.72f);
            if(sun) {
                Color direct=Color.Lerp(new Color(.54f,.68f,1),sunColor,frame.daylight);
                Color sunlight=Color.Lerp(direct,new Color(1,.64f,.41f),twilight*.72f);
                sun.color=snowing?Color.Lerp(sunlight,new Color(.72f,.84f,1),clouds*.46f):sunlight;
                sun.intensity=sunIntensity*Mathf.Lerp(.48f,1,frame.daylight)*(1-clouds*.40f);
                sun.transform.rotation=Quaternion.AngleAxis(Mathf.Sin((frame.hour-12)*Mathf.PI/12)*17,Vector3.up)*sunRotation;
            }
            if(!sky)return;
            Color haze=snowing?new Color(.53f,.62f,.72f):new Color(.37f,.46f,.55f);
            SetSky(Top,skyTop,new Color(.035f,.055f,.16f),new Color(.27f,.19f,.32f),haze*.7f,.44f);
            SetSky(Horizon,skyHorizon,new Color(.12f,.18f,.34f),new Color(.95f,.50f,.29f),haze,.67f);
            SetSky(Ground,skyGround,new Color(.035f,.044f,.09f),new Color(.24f,.15f,.14f),haze*.43f,.27f);
            SetSky(GroundHorizon,skyGroundHorizon,new Color(.082f,.11f,.18f),new Color(.53f,.31f,.23f),haze*.64f,.46f);

            void SetSky(int property, Color day, Color night, Color dusk, Color overcast, float amount) {
                Color clear=Color.Lerp(Color.Lerp(night,day,frame.daylight),dusk,twilight*amount);
                sky.SetColor(property,Color.Lerp(clear,overcast,clouds*amount*Mathf.Lerp(.38f,1,frame.daylight)));
            }
        }

        internal void Clear() {
            if(!active)return;
            RenderSettings.ambientLight=ambient;
            if(sun) {
                sun.color=sunColor;
                sun.intensity=sunIntensity;
                sun.transform.rotation=sunRotation;
            }
            if(sky) {
                if(RenderSettings.skybox==sky)RenderSettings.skybox=originalSky;
                Object.Destroy(sky);
            }
            rain?.Dispose();
            snow?.Dispose();
            rain=snow=null;
            sky=originalSky=null;
            sun=null;
            active=false;
            lightUpdatedAt=float.NegativeInfinity;
        }

        sealed class Precipitation {
            readonly ParticleSystem particles;
            readonly Material material;
            readonly Texture2D texture;
            readonly float rate;

            internal Precipitation(bool flurries, Transform parent) {
                var root=new GameObject(flurries?"Battle snowfall":"Battle rain");
                root.transform.SetParent(parent,false);
                particles=root.AddComponent<ParticleSystem>();
                particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=particles.main;
                main.playOnAwake=false;
                main.simulationSpace=ParticleSystemSimulationSpace.Local;
                main.startSpeed=0;
                main.startLifetime=flurries?5.8f:1.55f;
                main.startSize=flurries?new ParticleSystem.MinMaxCurve(.20f,.52f):new ParticleSystem.MinMaxCurve(.075f,.15f);
                main.startColor=flurries?new Color(.92f,.97f,1,.9f):new Color(.63f,.79f,.95f,.64f);
                main.maxParticles=Application.isMobilePlatform?360:800;
                rate=main.maxParticles/(flurries?5.8f:1.55f)*.92f;
                var shape=particles.shape;
                shape.shapeType=ParticleSystemShapeType.Box;
                shape.rotation=Vector3.zero;
                var wind=particles.velocityOverLifetime;
                wind.enabled=true;
                wind.x=flurries?2.45f:6.4f;
                wind.y=flurries?-5.7f:-29;
                wind.z=flurries?.8f:2;
                if(flurries){
                    var noise=particles.noise;
                    noise.enabled=true;
                    noise.strength=1.15f;
                    noise.frequency=.16f;
                    noise.scrollSpeed=.45f;
                    noise.quality=ParticleSystemNoiseQuality.Low;
                }

                texture=WeatherTexture(flurries);
                material=new Material(Shader.Find("Sprites/Default")) {mainTexture=texture};
                var renderer=particles.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.renderMode=flurries?ParticleSystemRenderMode.Billboard:ParticleSystemRenderMode.Stretch;
                if(!flurries) {
                    renderer.velocityScale=.075f;
                    renderer.lengthScale=2.2f;
                }
            }

            internal void Update(Vector3 center, Vector3 extent, float strength) {
                if(strength<=0&&!particles.isPlaying)return;
                particles.transform.position=center;
                var shape=particles.shape;
                shape.scale=extent;
                var emission=particles.emission;
                emission.rateOverTime=rate*strength*Mathf.Lerp(.55f,1,Mathf.Clamp01(extent.x*extent.z/7600));
                if(strength>0&&!particles.isEmitting)particles.Play();
                else if(strength<=0&&particles.isEmitting)particles.Stop(false,ParticleSystemStopBehavior.StopEmitting);
            }

            internal void Dispose() {
                if(particles) {
                    particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                    Object.Destroy(particles.gameObject);
                }
                if(material)Object.Destroy(material);
                if(texture)Object.Destroy(texture);
            }

            static Texture2D WeatherTexture(bool snow) {
                const int size=24;
                var result=new Texture2D(size,size,TextureFormat.RGBA32,false,true) {
                    name=snow?"Soft snowflake":"Rain streak",
                    wrapMode=TextureWrapMode.Clamp,
                    filterMode=FilterMode.Bilinear
                };
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
                    var point=new Vector2((x+.5f)*2/size-1,(y+.5f)*2/size-1);
                    float falloff=snow?1-point.magnitude:Mathf.Clamp01(1-Mathf.Abs(point.x)*1.15f)*Mathf.Clamp01(1-Mathf.Abs(point.y));
                    float opacity=Ease(falloff);
                    pixels[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*opacity));
                }
                result.SetPixels32(pixels);
                result.Apply(false,true);
                return result;
            }
        }
    }
}
