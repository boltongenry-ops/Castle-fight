using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace CastleFight {

internal sealed class AmberPass {
    internal const string Title="Янтарный перевал";
    internal const string Key="amber-pass";
    readonly List<Renderer> hidden=new List<Renderer>();
    readonly List<ParticleSystem> paused=new List<ParticleSystem>();
    readonly List<Object> owned=new List<Object>();
    readonly Dictionary<MeshRenderer,Material> originalSurfaces=new Dictionary<MeshRenderer,Material>();
    internal readonly AllianceCitadels Citadels=new AllianceCitadels();
    internal Texture2D Overview {get;private set;}
    internal GameObject PropsRoot {get;private set;}
    internal bool Visible=>PropsRoot&&originalSurfaces.Count>0; // HD may cover the procedural props while the style remains active.
    internal int DrawBatches {get;private set;}
    internal int ReplacedPlacements {get;private set;}
    internal int SurfaceLayers=>originalSurfaces.Count;
    Texture originalWater;

    static Texture2D Texture(string name,bool repeat,bool mipmaps,string extension=".jpg"){
        byte[] bytes=null;
        var asset=Resources.Load<TextAsset>("AmberPass/"+name);
        if(asset){
            bytes=asset.bytes;
            Resources.UnloadAsset(asset);
        }else if(!Application.isMobilePlatform){
            var file=MobileContent.Media("Frontend/AmberPass/"+name+extension);
            if(File.Exists(file))bytes=File.ReadAllBytes(file);
        }
        if(bytes==null)return null;
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,mipmaps){
            name="Amber Pass "+name,wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp,
            filterMode=mipmaps?FilterMode.Trilinear:FilterMode.Bilinear,anisoLevel=mipmaps?2:1
        };
        if(ImageConversion.LoadImage(texture,bytes,true))return texture;
        Object.Destroy(texture);
        return null;
    }

    internal Texture2D Preview(){
        if(!Overview)Overview=Texture("Overview",false,false);
        return Overview;
    }

    internal bool Show(NativeMapCamera camera){
        if(Visible)return true;
        if(!camera||camera.Terrain==null||!camera.sceneryRoot)return false;
        try{
            var parent=camera.sceneryRoot.transform.parent;
            var ground=parent.Cast<Transform>().Where(t=>t.name.StartsWith("Terrain",StringComparison.Ordinal))
                .SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>(true))
                .Where(r=>r.name.StartsWith("Ground ",StringComparison.Ordinal)).ToArray();
            if(ground.Length==0)return false;
            var tiles=new Texture2D[9];
            foreach(var renderer in ground){
                if(!int.TryParse(renderer.name.Substring(7),out int id))continue;
                int tile=id%tiles.Length;
                if(!tiles[tile]){
                    tiles[tile]=Texture("Ground"+tile,false,true,".png");
                    if(!tiles[tile])throw new InvalidDataException("Ground "+tile);
                    owned.Add(tiles[tile]);
                }
                var material=new Material(renderer.sharedMaterial){
                    name="Amber Pass ground "+id,mainTexture=tiles[tile]
                };
                owned.Add(material);
                originalSurfaces.Add(renderer,renderer.sharedMaterial);
                renderer.sharedMaterial=material;
            }
            var water=Texture("Water",false,false,".png");
            if(!water)throw new InvalidDataException("Water");
            owned.Add(water);
            originalWater=camera.waterMaterial.mainTexture;
            camera.waterMaterial.mainTexture=water;

            PropsRoot=new GameObject("Amber Pass — scenery");
            PropsRoot.transform.SetParent(parent,false);
            DrawBatches=BuildScenery(camera.sceneryRoot,PropsRoot.transform);
            Preview();
            foreach(var r in camera.sceneryRoot.GetComponentsInChildren<Renderer>(true))Hide(r);
            foreach(var system in camera.sceneryRoot.GetComponentsInChildren<ParticleSystem>()){
                if(!system.isPlaying)continue;
                system.Pause();
                paused.Add(system);
            }
            Debug.Log("CF_AMBER_PASS_READY ground layers="+SurfaceLayers+" placements="+ReplacedPlacements+" batches="+DrawBatches);
            return true;
        }catch(Exception error){
            Debug.LogWarning("CF_AMBER_PASS_FALLBACK "+error.Message);
            Hide(camera);
            return false;
        }
    }

    void Hide(Renderer renderer){
        if(!renderer||!renderer.enabled)return;
        renderer.enabled=false;
        hidden.Add(renderer);
    }

    internal void Hide(NativeMapCamera camera){
        foreach(var renderer in hidden)if(renderer)renderer.enabled=true;
        foreach(var system in paused)if(system)system.Play(false);
        hidden.Clear();paused.Clear();
        foreach(var pair in originalSurfaces)if(pair.Key)pair.Key.sharedMaterial=pair.Value;
        originalSurfaces.Clear();
        if(camera&&camera.waterMaterial&&originalWater)camera.waterMaterial.mainTexture=originalWater;
        originalWater=null;
        if(PropsRoot){PropsRoot.SetActive(false);Object.Destroy(PropsRoot);}
        PropsRoot=null;
        DrawBatches=ReplacedPlacements=0;
        foreach(var asset in owned)if(asset)Object.Destroy(asset);
        owned.Clear();
    }

    internal void Dispose(NativeMapCamera camera){
        Hide(camera);
        Citadels.Clear();
        if(Overview)Object.Destroy(Overview);
        Overview=null;
    }

    static Bounds LocalFootprint(Transform model){
        var box=new Bounds();
        bool found=false;
        foreach(var renderer in model.GetComponentsInChildren<Renderer>(true)){
            if(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer))continue;
            if(renderer.name.StartsWith("Team ",StringComparison.Ordinal))continue;
            var mesh=renderer.localBounds;
            if(mesh.size.sqrMagnitude<=.00001f)continue;
            var transform=model.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
            for(int i=0;i<8;i++){
                var p=transform.MultiplyPoint3x4(mesh.center+Vector3.Scale(mesh.extents,
                    new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                if(!found){box=new Bounds(p,Vector3.zero);found=true;}
                else box.Encapsulate(p);
            }
        }
        return found?box:new Bounds(Vector3.up*.39f,new Vector3(.82f,.86f,.82f));
    }

    internal void BuildRemaining(GameObject scenery,Transform parent,HashSet<string> skipped)=>BuildScenery(scenery,parent,skipped);
    int BuildScenery(GameObject scenery,Transform parent,HashSet<string> skipped=null){
        var needles=new Batch("Alpine pines",Texture("Needles",true,true),new Color(.97f,1.15f,1.05f));
        var meadow=new Batch("Ferns and amber flowers",needles.Tex,new Color(1.43f,1.58f,.73f));
        var reed=new Batch("Sedges and water plants",needles.Tex,new Color(.90f,1.45f,1.11f));
        var bark=new Batch("Wood and timbers",Texture("Bark",true,true),new Color(1.10f,1.02f,.86f));
        var rock=new Batch("Basalt outcrops and foundations",Texture("Basalt",true,true),new Color(1.26f,1.18f,1.08f));
        var pale=new Batch("Dressed sandstone",rock.Tex,new Color(1.63f,1.37f,1.12f));
        var tiles=Texture("Tiles",true,true);
        var iron=new Batch("Bronze and terracotta",tiles,new Color(.89f,.78f,.62f));
        var light=new Batch("Amber lantern glass",null,new Color(1f,.60f,.18f));
        var water=new Batch("Fish and water accents",null,new Color(.32f,.59f,.61f));
        var blue=new Batch("Blue pennants",Texture("WestPennant",false,true),Color.white,animated:true);
        var red=new Batch("Red pennants",Texture("EastPennant",false,true),Color.white,animated:true);
        var batches=new[]{needles,meadow,reed,bark,rock,pale,iron,light,water,blue,red};
        foreach(var tex in new[]{needles.Tex,bark.Tex,rock.Tex,iron.Tex,blue.Tex,red.Tex})if(tex)owned.Add(tex);
        var footprints=new Dictionary<string,Bounds>(StringComparer.Ordinal);
        var first=new int[batches.Length];
        foreach(var placement in scenery.GetComponentsInChildren<NativePlacement>(true)){
            string key=placement.modelKey??"";
            if(placement.invisiblePathBlocker||key.Contains("losblocker")||skipped?.Contains(key)==true)continue;
            if(!footprints.TryGetValue(key,out var source)){
                source=LocalFootprint(placement.transform);
                footprints.Add(key,source);
            }
            var rng=new System.Random(17989+placement.sourceIndex);
            for(int i=0;i<batches.Length;i++)first[i]=batches[i].Count;
            var origin=Vector3.zero;
            bool gate=key.StartsWith("zsas_",StringComparison.Ordinal);
            if(gate)Gateway(pale,rock,iron);
            else if(key.Contains("wall")) Wall(origin,pale,rock,iron);
            else if(key.Contains("tree")) Tree(origin,3.8f,rng,bark,needles);
            else if(key.Contains("shrub")||key.Contains("bush")||key.Contains("viny")) Scrub(origin,1,rng,needles);
            else if(key.Contains("flower")||key.Contains("shroom")) Flora(origin,rng,meadow,iron,key.Contains("shroom"));
            else if(key.Contains("lilyp")||key.Contains("lilly")) Pad(origin,reed:reed,flower:meadow,rng:rng);
            else if(key.Contains("cattail")||key.Contains("seaweed")||key.Contains("riverrush")||key.Contains("corn"))
                Rushes(origin,rng,reed,meadow);
            else if(key.Contains("geyser")||key.Contains("fish")&&!key.Contains("fire")) Fish(origin,rng,water);
            else if(key.Contains("torch")||key.Contains("brazier")||key.Contains("fire")||key.Contains("lotz"))
                Lantern(origin,bark,iron,light);
            else if(key.Contains("banner")) Pennant(origin,bark,iron,placement.transform.position.x<0?blue:red);
            else if(key.Contains("barricade")){
                for(int i=-2;i<=2;i++)
                    bark.Box(new Vector3(i*.43f,0,0),new Vector3(.35f,.86f+Mathf.Abs(i)*.07f,.42f));
                iron.Box(Vector3.up*.39f,new Vector3(2.26f,.14f,.48f));
            }else if(key.Contains("bird")){
                pale.Roof(origin,1.87f,.62f,.34f);
                rock.Rings(new Vector3(0,.14f,0),new[]{0f,.7f,1f},new[]{.73f,1f,.32f},.41f,.19f,6,0,rng,.1f,.63f);
            }else if(key.Contains("treasure")){
                for(int i=0;i<5;i++)
                    iron.Box(new Vector3(Next(rng,-.44f,.44f),i*.10f,Next(rng,-.39f,.39f)),
                        new Vector3(.49f,.12f,.34f));
            }else if(key.Contains("corpse")||key.Contains("skull")||key.Contains("impaled")){
                pale.Rings(new Vector3(.26f,.1f,0),new[]{0f,.64f,1f},new[]{.72f,1f,.68f},.29f,.42f,7,0,rng,.1f,1);
                pale.Box(new Vector3(-.25f,0,0),new Vector3(.68f,.13f,.19f));
            }
            else if(key.Contains("arch")){
                pale.Box(new Vector3(-.8f,0,0),new Vector3(.55f,1.95f,.65f));
                pale.Box(new Vector3(.8f,0,0),new Vector3(.55f,1.95f,.65f));
                rock.Roof(new Vector3(0,1.92f,0),2.37f,.87f,.49f);
            }else if(key.Contains("column")||key.Contains("statue")||key.Contains("obilisk")||key.Contains("totem")||key.Contains("grave"))
                Milestone(origin,pale,iron);
            else if(key.Contains("crate")||key.Contains("barrel")||key.Contains("box")||key.Contains("plank")||
                key.Contains("panel")||key.Contains("pier")||key.Contains("ship")||key.Contains("junk")){
                bark.Box(origin,new Vector3(1.9f,.77f,1.24f));
                iron.Box(Vector3.up*.55f,new Vector3(1.94f,.13f,1.31f));
                bark.Box(new Vector3(.38f,.76f,.06f),new Vector3(.82f,.55f,.81f));
            }else if(key.Contains("stump")||key.Contains("remains")){
                bark.Rings(origin,new[]{0f,.65f,1f},new[]{1f,.70f,.57f},.65f,.92f,8,0,rng,.22f,1);
                pale.Rings(Vector3.up*.90f,new[]{0f,1f},new[]{.56f,.54f},.66f,.04f,8,0,rng,.13f,1);
            }else{
                Stone(origin,1.2f,rng,rock);
                if(key.Contains("rubble")||key.Contains("single")||key.Contains("double"))
                    Stone(new Vector3(.56f,0,.68f),.63f,rng,pale);
            }
            if((gate||key.Contains("wall")||key.Contains("arch"))&&source.size.z>source.size.x){
                var cross=Matrix4x4.Rotate(Quaternion.Euler(0,90,0));
                for(int i=0;i<batches.Length;i++)batches[i].Fit(first[i],cross);
            }
            FitPlacement(batches,first,source,placement.transform.localToWorldMatrix);
            ReplacedPlacements++;
        }
        var shader=Shader.Find("CastleFight/NativeMapProp");
        int count=0;
        foreach(var batch in batches)if(batch.Put(parent,shader,owned))count++;
        return count;
    }

    static void FitPlacement(Batch[] batches,int[] starts,Bounds footprint,Matrix4x4 transform){
        var authored=new Bounds();
        bool exists=false;
        for(int i=0;i<batches.Length;i++)batches[i].Accumulate(starts[i],ref authored,ref exists);
        if(!exists)return;
        var factor=new Vector3(
            Mathf.Max(.12f,footprint.size.x)/Mathf.Max(.08f,authored.size.x),
            Mathf.Max(.11f,footprint.size.y)/Mathf.Max(.08f,authored.size.y),
            Mathf.Max(.12f,footprint.size.z)/Mathf.Max(.08f,authored.size.z));
        var anchor=new Vector3(footprint.center.x,footprint.min.y,footprint.center.z);
        var pivot=new Vector3(authored.center.x,authored.min.y,authored.center.z);
        var matrix=transform*Matrix4x4.Translate(anchor)*Matrix4x4.Scale(factor)*Matrix4x4.Translate(-pivot);
        for(int i=0;i<batches.Length;i++)batches[i].Fit(starts[i],matrix);
    }

    static void Wall(Vector3 p,Batch stone,Batch darker,Batch metal){
        darker.Box(p,new Vector3(3.1f,.35f,1f));
        for(int row=0;row<3;row++)for(int i=0;i<3;i++){
            float x=-1.05f+i*1.05f+(row==1?.056f:0);
            float ridge=row==1?.925f:.875f;
            stone.Box(p+new Vector3(x,.31f+row*.355f,0),new Vector3(1.025f,.342f,ridge));
        }
        for(int i=0;i<3;i++){
            float x=-1.05f+i*1.05f;
            darker.Box(p+new Vector3(x,1.36f,0),new Vector3(1.02f,.17f,1.02f));
            if(i!=1)stone.Box(p+new Vector3(x,1.52f,0),new Vector3(.65f,.20f,.91f));
        }
        foreach(float x in new[]{-1.42f,1.42f}){
            stone.Box(p+new Vector3(x,.26f,0),new Vector3(.43f,1.48f,1.05f));
            darker.Box(p+new Vector3(x,1.73f,0),new Vector3(.51f,.11f,1.16f));
        }
    }

    static void Gateway(Batch stone,Batch basalt,Batch metal){
        const float spring=1.84f;
        foreach(float side in new[]{-1f,1f}){
            float x=1.38f*side;
            basalt.Box(new Vector3(x,0,0),new Vector3(.72f,.28f,.86f));
            for(int layer=0;layer<4;layer++)
                stone.Box(new Vector3(x,.26f+layer*.35f,0),new Vector3(.56f,.342f,.68f));
            basalt.Box(new Vector3(x,1.61f,0),new Vector3(.64f,.24f,.75f));
        }
        for(int i=0;i<12;i++){
            float a=(i+.028f)*Mathf.PI/12,b=(i+.972f)*Mathf.PI/12;
            var slab=i==5||i==6?basalt:stone;
            slab.Voussoir(spring,1.10f,1.66f,a,b,.37f);
        }
        metal.Box(new Vector3(0,3.31f,-.41f),new Vector3(.26f,.26f,.13f));
    }

    static void Flora(Vector3 p,System.Random rng,Batch leaves,Batch tips,bool mushroom){
        for(int i=0;i<3;i++){
            var at=p+new Vector3(Next(rng,-.75f,.75f),0,Next(rng,-.75f,.75f));
            float height=Next(rng,.21f,.68f);
            leaves.Rings(at,new[]{0f,1f},new[]{.66f,.22f},.12f,height,4,0,rng,.14f,1);
            tips.Rings(at+Vector3.up*height,new[]{0f,.52f,1f},new[]{.68f,1f,.12f},mushroom?.24f:.17f,
                mushroom?.18f:.09f,6,0,rng,.18f,1);
        }
    }

    static void Pad(Vector3 p,Batch reed,Batch flower,System.Random rng){
        reed.Rings(p,new[]{0f,1f},new[]{1f,.84f},1,.11f,9,0,rng,.24f,1);
        flower.Rings(p+new Vector3(.13f,.10f,.06f),new[]{0f,.68f,1f},new[]{.61f,1f,.18f},.24f,.21f,7,0,rng,.21f,1);
    }

    static void Rushes(Vector3 p,System.Random rng,Batch leaf,Batch seed){
        for(int i=0;i<6;i++){
            float h=Next(rng,.47f,1.4f);
            var point=p+new Vector3(Next(rng,-.65f,.65f),0,Next(rng,-.58f,.58f));
            leaf.Rings(point,new[]{0f,.5f,1f},new[]{1f,.6f,.10f},.07f,h,4,0,rng,.22f,1);
            if(i%2==0)seed.Rings(point+Vector3.up*h*.79f,new[]{0f,.5f,1f},new[]{.79f,1f,.46f},.088f,h*.19f,5,0,rng,.14f,1);
        }
    }

    static void Fish(Vector3 at,System.Random rng,Batch water){
        water.Rings(at,new[]{0f,.49f,1f},new[]{.24f,1f,.24f},.56f,.18f,7,0,rng,.20f,.30f);
        water.Roof(at+new Vector3(-.59f,.03f,0),.40f,.48f,.10f);
    }

    static void Lantern(Vector3 point,Batch wood,Batch bronze,Batch glass){
        wood.Box(point,new Vector3(.22f,1.52f,.21f));
        bronze.Box(point+Vector3.up*.08f,new Vector3(.34f,.13f,.33f));
        bronze.Box(point+Vector3.up*1.42f,new Vector3(.42f,.16f,.42f));
        glass.Box(point+Vector3.up*1.57f,new Vector3(.30f,.37f,.30f));
        foreach(float x in new[]{-.155f,.155f})foreach(float z in new[]{-.155f,.155f})
            bronze.Box(point+new Vector3(x,1.55f,z),new Vector3(.052f,.46f,.052f));
        bronze.Box(point+Vector3.up*1.94f,new Vector3(.47f,.09f,.47f));
        bronze.Roof(point+Vector3.up*2.02f,.50f,.50f,.23f);
    }

    static void Pennant(Vector3 at,Batch pole,Batch fittings,Batch fabric){
        pole.Box(at,new Vector3(.13f,2.54f,.13f));
        pole.Box(at+new Vector3(.52f,2.28f,0),new Vector3(1.18f,.085f,.086f));
        fittings.Box(at+new Vector3(0,.1f,0),new Vector3(.23f,.21f,.23f));
        fittings.Box(at+new Vector3(0,2.33f,0),new Vector3(.18f,.15f,.18f));
        fittings.Roof(at+new Vector3(0,2.48f,0),.21f,.21f,.19f);
        fittings.Box(at+new Vector3(1.1f,2.25f,0),new Vector3(.09f,.12f,.12f));
        foreach(float x in new[]{.20f,.90f})
            pole.Box(at+new Vector3(x,2.18f,0),new Vector3(.08f,.13f,.068f));
        fabric.Cloth(at+new Vector3(.15f,2.22f,-.031f),.82f,1.28f);
    }

    static float Next(System.Random rng,float min,float max)=>min+(float)rng.NextDouble()*(max-min);

    static void Stone(Vector3 at,float size,System.Random rng,Batch rock){
        float yaw=Next(rng,0,Mathf.PI*2);
        rock.Rings(at-Vector3.up*.29f,new[]{0f,.19f,.57f,1f},new[]{.62f,1f,.88f,.35f},size,
            size*Next(rng,.54f,1.16f),7,yaw,rng,.27f,.76f);
    }

    static void Tree(Vector3 at,float height,System.Random rng,Batch bark,Batch needles){
        float yaw=Next(rng,0,Mathf.PI*2);
        bark.Rings(at,new[]{0f,.35f,1f},new[]{1f,.67f,.14f},height*.046f,height*.94f,6,yaw,rng,.14f,1);
        for(int i=0;i<5;i++){
            float start=.17f+i*.145f;
            float radius=height*(.26f-i*.038f)*Next(rng,.94f,1.07f);
            var offset=new Vector3(Next(rng,-.12f,.12f),height*start,Next(rng,-.12f,.12f));
            needles.Rings(at+offset,new[]{0f,.13f,.46f,1f},new[]{.71f,1f,.62f,.06f},radius,height*.28f,
                11,yaw+i*.68f,rng,.37f,.91f);
            if(i>=4)continue;
            for(int limb=0;limb<4;limb++){
                float angle=yaw+i*.65f+limb*Mathf.PI*.5f+Next(rng,-.15f,.15f);
                float length=radius*Next(rng,.86f,1.36f);
                needles.Bough(at+offset+Vector3.up*(height*.091f),angle,length,radius*.42f);
            }
        }
    }

    static void Scrub(Vector3 at,float width,System.Random rng,Batch batch){
        for(int i=0;i<2;i++)
            batch.Rings(at+new Vector3(Next(rng,-width*.4f,width*.4f),0,Next(rng,-width*.4f,width*.4f)),
                new[]{0f,.37f,1f},new[]{.76f,1f,.14f},width*.7f,width*Next(rng,.47f,.87f),7,
                Next(rng,0,Mathf.PI*2),rng,.29f,1);
    }

    static void Milestone(Vector3 p,Batch stone,Batch metal){
        stone.Box(p-Vector3.up*.1f,new Vector3(1.02f,.37f,1.02f));
        stone.Box(p+Vector3.up*.24f,new Vector3(.69f,1.42f,.77f));
        metal.Box(p+Vector3.up*1.54f,new Vector3(.84f,.14f,.91f));
        stone.Roof(p+Vector3.up*1.64f,.87f,.82f,.41f);
    }

    sealed class Batch{
        readonly string name;
        readonly Color tint;
        readonly List<Vector3> pos=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> index=new List<int>();
        internal readonly Texture2D Tex;
        readonly bool animated;
        internal int Count=>pos.Count;

        internal void Accumulate(int first,ref Bounds bounds,ref bool exists){
            for(int i=first;i<pos.Count;i++){
                if(!exists){bounds=new Bounds(pos[i],Vector3.zero);exists=true;}
                else bounds.Encapsulate(pos[i]);
            }
        }

        internal void Fit(int first,Matrix4x4 transform){
            for(int i=first;i<pos.Count;i++)pos[i]=transform.MultiplyPoint3x4(pos[i]);
        }

        internal Batch(string name,Texture2D texture,Color tint,bool animated=false){
            this.name=name;Tex=texture;this.tint=tint;this.animated=animated;
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u,float v){
            int p=pos.Count;
            pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
            uv.Add(Vector2.zero);uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,v));uv.Add(new Vector2(0,v));
            index.Add(p);index.Add(p+1);index.Add(p+2);index.Add(p);index.Add(p+2);index.Add(p+3);
        }

        internal void Bough(Vector3 stem,float angle,float length,float width){
            var forward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var cross=new Vector3(-forward.z,0,forward.x);
            var middle=stem+forward*(length*.56f);
            var shoulder=middle+Vector3.up*(width*.41f);
            var tip=stem+forward*length-Vector3.up*(width*.22f);
            Quad(stem,middle-cross*width,tip,shoulder,1,1);
            Quad(shoulder,tip,middle+cross*width,stem,1,1);
        }

        internal void Cloth(Vector3 top,float width,float length){
            const int columns=12,rows=12;
            int first=pos.Count;
            for(int y=0;y<=rows;y++)for(int x=0;x<=columns;x++){
                float u=x/(float)columns,v=y/(float)rows;
                float tail=.72f+.28f*(1-Mathf.Abs(2*u-1));
                pos.Add(top+new Vector3(width*u,-length*v*tail,.065f*Mathf.Sin(u*15.7f)*v));
                uv.Add(new Vector2(u,1-v*tail));
                if(y==rows||x==columns)continue;
                int p=first+y*(columns+1)+x;
                index.Add(p);index.Add(p+1);index.Add(p+columns+2);
                index.Add(p);index.Add(p+columns+2);index.Add(p+columns+1);
            }
        }

        internal void Rings(Vector3 origin,float[] levels,float[] radii,float width,float height,
            int sides,float yaw,System.Random rng,float variation,float squash){
            var rings=new Vector3[levels.Length,sides];
            var bulge=new float[sides];
            for(int i=0;i<sides;i++)bulge[i]=Next(rng,1-variation,1+variation);
            for(int level=0;level<levels.Length;level++)for(int i=0;i<sides;i++){
                float angle=yaw+i*Mathf.PI*2/sides;
                float r=width*radii[level]*bulge[i]*Next(rng,.86f,1.14f);
                float drop=level==1?Next(rng,-.057f,.057f)*height:0;
                rings[level,i]=origin+new Vector3(Mathf.Cos(angle)*r,height*levels[level]+drop,Mathf.Sin(angle)*r*squash);
            }
            for(int layer=0;layer<levels.Length-1;layer++)for(int i=0;i<sides;i++){
                int next=(i+1)%sides;
                Quad(rings[layer,next],rings[layer,i],rings[layer+1,i],rings[layer+1,next],1,1);
            }
            int top=levels.Length-1;
            var peak=origin+Vector3.up*(height*levels[top]);
            for(int i=0;i<sides;i++)Quad(rings[top,(i+1)%sides],rings[top,i],peak,peak,1,1);
        }

        internal void Voussoir(float spring,float inner,float outer,float a,float b,float depth){
            var i1=new Vector3(Mathf.Cos(a)*inner,spring+Mathf.Sin(a)*inner,-depth);
            var i2=new Vector3(Mathf.Cos(b)*inner,spring+Mathf.Sin(b)*inner,-depth);
            var o1=new Vector3(Mathf.Cos(a)*outer,spring+Mathf.Sin(a)*outer,-depth);
            var o2=new Vector3(Mathf.Cos(b)*outer,spring+Mathf.Sin(b)*outer,-depth);
            var back=Vector3.forward*(depth*2);
            Quad(o2,o1,i1,i2,1,1);
            Quad(i2+back,i1+back,o1+back,o2+back,1,1);
            Quad(o1,o2,o2+back,o1+back,1,1);
            Quad(i2,i1,i1+back,i2+back,1,1);
            Quad(i1,o1,o1+back,i1+back,1,1);
            Quad(o2,i2,i2+back,o2+back,1,1);
        }

        internal void Box(Vector3 origin,Vector3 size){
            float x=size.x/2,z=size.z/2,h=size.y;
            var a=origin+new Vector3(-x,0,-z);var b=origin+new Vector3(x,0,-z);
            var c=origin+new Vector3(x,0,z);var d=origin+new Vector3(-x,0,z);
            var up=Vector3.up*h;
            Quad(b,a,a+up,b+up,size.x/2,h/2);Quad(c,b,b+up,c+up,size.z/2,h/2);
            Quad(d,c,c+up,d+up,size.x/2,h/2);Quad(a,d,d+up,a+up,size.z/2,h/2);
            Quad(a+up,d+up,c+up,b+up,size.x/2,size.z/2);
        }

        internal void Roof(Vector3 origin,float width,float depth,float height){
            float x=width/2,z=depth/2;
            var l=origin+new Vector3(-x,0,-z);var r=origin+new Vector3(x,0,-z);
            var l2=origin+new Vector3(-x,0,z);var r2=origin+new Vector3(x,0,z);
            var front=origin+new Vector3(0,height,-z);var back=origin+new Vector3(0,height,z);
            Quad(l,l2,back,front,depth/1.6f,width/1.6f);
            Quad(front,back,r2,r,depth/1.6f,width/1.6f);
            Quad(l,front,r,r,width/1.6f,height/1.6f);
            Quad(r2,back,l2,l2,width/1.6f,height/1.6f);
        }

        internal bool Put(Transform parent,Shader shader,List<Object> owned){
            if(pos.Count==0)return false;
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetTriangles(index,0);mesh.RecalculateNormals();
            if(!animated)mesh.UploadMeshData(true);
            var material=new Material(shader){name=name,mainTexture=Tex?Tex:Texture2D.whiteTexture,color=tint};
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            if(animated){
                go.AddComponent<AmberBannerWind>().Setup(mesh);
                material.SetFloat("_Unlit",.19f);
            }
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            owned.Add(mesh);owned.Add(material);
            return true;
        }
    }
}

public sealed partial class PcGame {
    readonly AmberPass amberPass=new AmberPass();
    bool amberPreferred,amberDraft;

    IEnumerator ApplyMapBase(){
        while(MapArt.Busy)yield return null;
        if(amberPreferred){
            MapArt.Restore();
            if(!amberPass.Show(controls)){
                Notice("Янтарный перевал не загрузился");
                yield break;
            }
            yield break;
        }
        amberPass.Hide(controls);
        yield return MapArt.Apply(controls);
    }

    string MapEditionLabel=>amberDraft?AmberPass.Title:MapArt.Draft?"Reforged":"Классическая";
}
}
