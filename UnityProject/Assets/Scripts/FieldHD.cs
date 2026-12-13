using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace CastleFight {
// A client-only visual layer over the original arena. No prefab,
// NativePlacement, navigation, fog, terrain arrays or colliders are modified.
internal sealed class FieldHD {
    sealed class Prop {internal Mesh mesh;internal Material skin;internal int keep;}
    readonly Dictionary<string,Prop> models=new Dictionary<string,Prop>(StringComparer.Ordinal);
    readonly List<Object> owned=new List<Object>();
    readonly List<MeshRenderer> hidden=new List<MeshRenderer>();
    readonly Dictionary<MeshRenderer,Material[]> preserve=new Dictionary<MeshRenderer,Material[]>();
    readonly Dictionary<MeshRenderer,Material> surfaces=new Dictionary<MeshRenderer,Material>();
    readonly Texture2D[] tiles=new Texture2D[10];
    readonly AmberPass remainder=new AmberPass();
    readonly Dictionary<Material,Material> transparent=new Dictionary<Material,Material>();
    GameObject root,amber;
    Material water;Texture waterOriginal;
    internal int Placements {get;private set;}
    internal int Surfaces=>surfaces.Count;
    internal long TextureStorage {
        get {
            long bytes=0;
            foreach(var asset in owned){
                if(!(asset is Texture2D tex))continue;
                for(int l=0;l<tex.mipmapCount;l++)bytes+=4L*Mathf.Max(1,tex.width>>l)*Mathf.Max(1,tex.height>>l);
            }
            return bytes;
        }
    }
    internal bool Visible=>root&&root.activeSelf;
    internal string Edition {get;private set;}
    internal bool Wet=>water;
    internal static bool Available=>Application.isMobilePlatform||File.Exists(MobileContent.Media("Frontend/FieldHD/objects.cfh"));
    static int ReadInt(BinaryReader b,int min,int max){
        int n=b.ReadInt32();
        if(n<min||n>max)throw new InvalidDataException("FieldHD: count");
        return n;
    }
    static byte[] ReadBlock(BinaryReader b,int max){
        int n=ReadInt(b,1,max);
        if(n>b.BaseStream.Length-b.BaseStream.Position)throw new EndOfStreamException();
        return b.ReadBytes(n);
    }
    static BinaryReader Open(string name){
        byte[] bytes;
        if(Application.isMobilePlatform){
            var asset=UnityEngine.Resources.Load<TextAsset>("FieldHD/"+name);
            if(!asset)throw new FileNotFoundException(name);
            bytes=asset.bytes;UnityEngine.Resources.UnloadAsset(asset);
        }else{
            string path=MobileContent.Media("Frontend/FieldHD/"+name+".cfh");
            var info=new FileInfo(path);
            if(!info.Exists||info.Length>104857600)throw new InvalidDataException("FieldHD missing: "+name);
            bytes=File.ReadAllBytes(path);
        }
        if(bytes.Length<44||bytes.Length>104857600||BitConverter.ToUInt32(bytes,0)!=0x44484643||BitConverter.ToInt32(bytes,4)!=3)
            throw new InvalidDataException("FieldHD: header "+name);
        using(var hash=SHA256.Create()){
            byte[] digest=hash.ComputeHash(bytes,40,bytes.Length-40);
            for(int i=0;i<32;i++)if(bytes[i+8]!=digest[i])throw new InvalidDataException("FieldHD: integrity "+name);
        }
        return new BinaryReader(new MemoryStream(bytes,40,bytes.Length-40,false));
    }
    static void End(BinaryReader b){if(b.BaseStream.Position!=b.BaseStream.Length)throw new InvalidDataException("FieldHD: trailing data");}
    Texture2D Texture(BinaryReader b,string name,bool animated=false,bool repeat=false,bool cutout=false){
        var bytes=ReadBlock(b,40*1024*1024);
        int Dimension(int i)=>(bytes[i]<<24)|(bytes[i+1]<<16)|(bytes[i+2]<<8)|bytes[i+3];
        int max=Application.isMobilePlatform?1024:4096;
        if(bytes.Length<25||BitConverter.ToUInt32(bytes,0)!=0x474e5089||Dimension(16)<1||Dimension(16)>max||Dimension(20)<1||Dimension(20)>max)
            throw new InvalidDataException("FieldHD: PNG "+name);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,!animated){
            name="Field HD · "+name,wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp,
            filterMode=animated?FilterMode.Bilinear:FilterMode.Trilinear,anisoLevel=animated?1:2};
        owned.Add(tex);
        if(!ImageConversion.LoadImage(tex,bytes,!cutout))throw new InvalidDataException("FieldHD: texture "+name);
        tex.name="Field HD · "+name;
        if(cutout){
            // Preserve coverage in distance mips without leaking zero alpha through
            // the colour target. NativeMapProp's standard comparison is .02.
            // LoadImage may report either ARGB32 or RGBA32 depending on the graphics API.
            for(int mip=0;mip<tex.mipmapCount;mip++){
                var px=tex.GetPixels32(mip);
                byte threshold=(byte)(mip==0?128:178);
                for(int j=0;j<px.Length;j++){
                    var value=px[j];
                    if(value.a==0||value.a==255)continue;
                    value.a=value.a>=threshold?(byte)255:(byte)0;
                    px[j]=value;
                }
                tex.SetPixels32(px,mip);
            }
            tex.Apply(false,true);
        }
        return tex;
    }
    Mesh Geometry(BinaryReader b,int number){
        int vc=ReadInt(b,3,65535),tc=ReadInt(b,3,360000);
        if(tc%3!=0||vc*32+tc*2>b.BaseStream.Length-b.BaseStream.Position)throw new InvalidDataException("FieldHD: mesh length");
        var p=new Vector3[vc];var n=new Vector3[vc];var uv=new Vector2[vc];var t=new int[tc];
        for(int i=0;i<vc;i++){
            p[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            n[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            uv[i]=new Vector2(b.ReadSingle(),b.ReadSingle());
            if(!(p[i].sqrMagnitude<30000&&n[i].sqrMagnitude<2&&uv[i].sqrMagnitude<65536))
                throw new InvalidDataException("FieldHD: invalid vertex");
        }
        for(int i=0;i<tc;i++){int j=b.ReadUInt16();if(j>=vc)throw new InvalidDataException("FieldHD: invalid index");t[i]=j;}
        var mesh=new Mesh{name="Field HD · "+number};owned.Add(mesh);
        mesh.vertices=p;mesh.normals=n;mesh.uv=uv;mesh.triangles=t;mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }
    internal IEnumerator Prepare(NativeMapCamera camera,AmberPass activeAmber,string edition){
        Edition=edition;
        if(!camera||!camera.sceneryRoot||!camera.waterMaterial)throw new InvalidDataException("FieldHD: missing map");
        var shader=Shader.Find("CastleFight/NativeMapProp");
        // On mobile the original arena lives in an asset bundle. Reuse its
        // exact supported prop shader if it isn't registered by name.
        if(MobileContent.Active&&(!shader||!shader.isSupported)){
            shader=camera.sceneryRoot.GetComponentsInChildren<MeshRenderer>(true)
                .SelectMany(r=>r.sharedMaterials).Where(m=>m&&m.shader)
                .Select(m=>m.shader).FirstOrDefault(s=>s.name=="CastleFight/NativeMapProp"&&s.isSupported);
        }
        if(!shader)throw new InvalidDataException("FieldHD: shader");
        using(var b=Open(edition)){
            int count=ReadInt(b,10,10);
            for(int i=0;i<count;i++){
                int index=ReadInt(b,0,9);if(tiles[index])throw new InvalidDataException("FieldHD: duplicate tile");
                tiles[index]=Texture(b,edition+"/"+index,index==9);
                yield return null;
            }
            End(b);
        }
        if(MobileContent.Active)MobileContent.Current.Stage("A3","Загружаем декорации карты…");
        using(var b=Open("objects")){
            var skins=new Material[ReadInt(b,0,32)];
            for(int i=0;i<skins.Length;i++){
                int category=ReadInt(b,1,3);
                Texture2D tex;
                if(category==1){
                    using(var leaves=Open("grove-"+edition)){
                        tex=Texture(leaves,"grove-"+edition,false,true,true);
                        End(leaves);
                    }
                }else tex=Texture(b,"props/"+i,false,true);
                if(category==2) {tex.mipMapBias=Application.isMobilePlatform?-.32f:-.62f;tex.anisoLevel=4;}
                skins[i]=new Material(shader){name="Field HD · skin "+i,mainTexture=tex,enableInstancing=true};
                owned.Add(skins[i]);yield return null;
            }
            var meshes=new Mesh[ReadInt(b,0,256)];
            for(int i=0;i<meshes.Length;i++){
                meshes[i]=Geometry(b,i);
                if(i%12==11)yield return null;
            }
            int count=ReadInt(b,131,131);
            Material forest=null,wall=null;
            for(int i=0;i<count;i++){
                var key=Encoding.ASCII.GetString(ReadBlock(b,99));
                if(key.Contains("losblocker"))throw new InvalidDataException("FieldHD: blocked key");
                var mesh=meshes[ReadInt(b,0,meshes.Length-1)];
                var skin=skins[ReadInt(b,0,skins.Length-1)];
                if(key.StartsWith("attr_",StringComparison.Ordinal)||key.StartsWith("attc_",StringComparison.Ordinal)||key.StartsWith("ltlt_",StringComparison.Ordinal)){
                    if(!forest){
                        float scale=edition=="classic"?1.44f:1f;
                        forest=new Material(skin){color=new Color(scale,scale,scale,1)};
                        owned.Add(forest);
                    }
                    skin=forest;
                }else if(key.Contains("ruinswall")&&edition!="classic"){
                    if(!wall){
                        wall=new Material(skin){color=edition=="amber-pass"?new Color(1.08f,.80f,.85f,1):new Color(.89f,.865f,.74f,1)};
                        owned.Add(wall);
                    }
                    skin=wall;
                }
                if(edition==AmberPass.Key&&key=="zsas_0_"){
                    skin=new Material(skin){color=new Color(1.02f,.73f,.69f,1)};
                    owned.Add(skin);
                }
                models.Add(key,new Prop{mesh=mesh,skin=skin,keep=ReadInt(b,0,int.MaxValue)});
            }
            End(b);
        }
        if(MobileContent.Active)MobileContent.Current.Stage("A4","Расставляем объекты карты…");
        root=new GameObject("Field HD · "+edition);root.SetActive(false);
        var scenery=camera.sceneryRoot;
        root.transform.SetParent(scenery.transform,false);
        if(activeAmber.Visible&&models.Count>0){
            // Preserve the procedural non-mesh accents instead of replacing their
            // particle-only source records with invented static geometry.
            amber=activeAmber.PropsRoot;
            remainder.BuildRemaining(scenery,root.transform,new HashSet<string>(models.Keys));
        }
        foreach(var p in scenery.GetComponentsInChildren<NativePlacement>(true)){
            if(!p||p.invisiblePathBlocker||!models.TryGetValue(p.modelKey??"",out var model))continue;
            var t=p.transform;
            var obj=new GameObject("HD "+p.modelKey);
            obj.transform.SetParent(root.transform,false);
            obj.transform.SetPositionAndRotation(t.position,t.rotation);
            obj.transform.localScale=t.localScale;
            obj.AddComponent<MeshFilter>().sharedMesh=model.mesh;
            var mr=obj.AddComponent<MeshRenderer>();mr.sharedMaterial=model.skin;mr.shadowCastingMode=ShadowCastingMode.Off;
            mr.receiveShadows=false;mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(!amber){
                foreach(var old in p.GetComponentsInChildren<MeshRenderer>(true)){
                    if(!old.enabled||!old.gameObject.activeInHierarchy)continue;
                    if(model.keep!=0&&!old.name.StartsWith("Reforged ",StringComparison.Ordinal)){
                        var saved=old.sharedMaterials;
                        if(saved.Length>1){preserve.Add(old,saved);continue;}
                    }
                    hidden.Add(old);
                }
            }
            Placements++;
            if(Placements%120==0)yield return null;
        }
        if(Placements!=1242)throw new InvalidDataException("FieldHD: incompatible placement set");
    }
    internal void Activate(NativeMapCamera camera){
        var terrain=camera.sceneryRoot.transform.parent.Cast<Transform>().Where(t=>t.name.StartsWith("Terrain",StringComparison.Ordinal));
        foreach(var group in terrain)foreach(var r in group.GetComponentsInChildren<MeshRenderer>(true)){
            if(!r.name.StartsWith("Ground ",StringComparison.Ordinal)||!int.TryParse(r.name.Substring(7),out int id)||id<0||id>=18)continue;
            var tex=tiles[id%9];if(!tex)continue;
            var source=r.sharedMaterial;
            var copy=new Material(source){name="Field HD · "+r.name,mainTexture=tex};
            owned.Add(copy);surfaces.Add(r,source);r.sharedMaterial=copy;
        }
        if(Surfaces!=17)throw new InvalidDataException("FieldHD: incompatible terrain");
        if(tiles[9]){
            water=camera.waterMaterial;waterOriginal=water.mainTexture;water.mainTexture=tiles[9];
        }
        foreach(var r in hidden)if(r)r.enabled=false;
        foreach(var item in preserve){
            var r=item.Key;var key=r.GetComponentInParent<NativePlacement>().modelKey;
            int keep=models[key].keep;var copy=(Material[])item.Value.Clone();
            for(int i=0;i<copy.Length;i++){
                if((keep&(1<<i))!=0)continue;
                if(!transparent.TryGetValue(copy[i],out var empty)){
                    empty=new Material(copy[i]);
                    owned.Add(empty);empty.SetFloat("_NativeAlpha",0);transparent.Add(copy[i],empty);
                }
                copy[i]=empty;
            }
            r.sharedMaterials=copy;
        }
        if(amber)amber.SetActive(false);
        root.SetActive(true);
        Debug.Log("CF_FIELD_HD_READY "+Edition+" surfaces="+Surfaces+" props="+Placements+" water="+Wet);
    }
    internal void Restore(){
        if(root){root.SetActive(false);Object.Destroy(root);}root=null;
        if(amber)amber.SetActive(true);amber=null;
        foreach(var r in hidden)if(r)r.enabled=true;
        foreach(var p in preserve)if(p.Key)p.Key.sharedMaterials=p.Value;
        foreach(var p in surfaces)if(p.Key)p.Key.sharedMaterial=p.Value;
        if(water)water.mainTexture=waterOriginal;water=null;waterOriginal=null;
        remainder.Hide(null);
        foreach(var obj in owned)if(obj)Object.Destroy(obj);
        owned.Clear();hidden.Clear();preserve.Clear();surfaces.Clear();models.Clear();transparent.Clear();
        Array.Clear(tiles,0,tiles.Length);Placements=0;
    }
}

public sealed partial class PcGame {
    FieldHD fieldHd,fieldPreparing;
    bool enteringField=true,fieldRetry,fieldFailure;
    internal bool ClassicReady=>fieldHd!=null&&fieldHd.Visible&&fieldHd.Edition=="classic"&&fieldHd.Surfaces==17&&fieldHd.Placements==1242&&fieldHd.Wet;
    void ReleaseField(){
        fieldHd?.Restore();fieldHd=null;
        fieldPreparing?.Restore();fieldPreparing=null;
    }
    void ClassicPreferences(){
        // Local art only. Leave simulation, trial overlays and model choices alone.
        options.fieldHD=true;
        amberPreferred=amberDraft=MapArt.Preferred=MapArt.Draft=MapArt.Panel=false;
        if(draft!=null)draft.fieldHD=true;
    }
    void KeepClassicPreferences(){
        if(!File.Exists(settingsPath))return;
        try{
            var json=Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(settingsPath));
            if((string)json["mapStyle"]=="classic"&&(bool?)json["fieldHD"]==true)return;
            json["mapStyle"]="classic";json["fieldHD"]=true;
            string temp=settingsPath+".field."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temp,json.ToString());
            File.Replace(temp,settingsPath,null);
        }catch(Exception e){Debug.LogWarning("CF_CLASSIC_PREF "+e.GetType().Name);}
    }
    void DrawFieldProblem(){
        float scale=Mathf.Max(.44f,Mathf.Min(Screen.width/860f,Screen.height/460f));
        var old=GUI.matrix;var tint=GUI.color;var enabled=GUI.enabled;GUI.enabled=true;
        GUI.matrix=Matrix4x4.identity;GUI.color=new Color(.025f,.032f,.037f,1);
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.width*.5f,Screen.height*.5f),Quaternion.identity,Vector3.one*scale);
        GUI.color=Color.white;
        var title=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=31,wordWrap=true};
        title.normal.textColor=new Color(1,.83f,.52f);
        GUI.Label(new Rect(-382,-153,764,66),"Не удалось открыть карту HD",title);
        var body=new GUIStyle(title){fontSize=19};
        body.normal.textColor=Color.white;
        GUI.Label(new Rect(-335,-83,670,95),Application.isMobilePlatform?
            "Не все файлы карты доступны. Повторите попытку. Если ошибка повторится, обновите клиент.":
            "Проверьте подключение и свободное место. Для входа в игру нужны все файлы карты.",body);
        var button=new GUIStyle(GUI.skin.button){fontSize=20,fontStyle=FontStyle.Bold};
        if(GUI.Button(new Rect(-294,57,351,63),Application.isMobilePlatform?"Повторить":"Загрузить ещё раз",button))fieldRetry=true;
        if(GUI.Button(new Rect(85,57,209,63),"Закрыть",button))Application.Quit();
        GUI.enabled=enabled;GUI.matrix=old;GUI.color=tint;
    }
    // A clipped, missing or partially downloaded layer is not a playable map.
    // Retry just the current delivery; cached base versions remain untouched.
    IEnumerator EnsureClassicField(){
        ClassicPreferences();
        while(!ClassicReady){
            if(MobileContent.Active)MobileContent.Current.Stage("A2","Подготовка карты Classic HD…");
            yield return ApplyMapEdition();
            if(ClassicReady)break;
            ReleaseField();fieldFailure=true;fieldRetry=false;
            Debug.LogWarning("CF_FIELD_RETRY_REQUIRED");
            var overlay=MobileContent.Current;
            if(overlay)overlay.FieldPrompt=true;
            try{while(!fieldRetry)yield return null;}
            finally{if(overlay)overlay.FieldPrompt=false;}
            fieldFailure=false;
            if(!Application.isMobilePlatform){
                yield return DesktopRefreshAssets.Open(value=>refreshArtProgress=value,true);
                refreshArtProgress=-1;
            }
        }
        KeepClassicPreferences();enteringField=false;
        if(MobileContent.Active)MobileContent.Current.Stage("A5","Готовим модели и меню…");
    }
    IEnumerator ApplyMapEdition(){
        if(ClassicReady||match!=null)yield break;
        ClassicPreferences();ReleaseField();
        while(MapArt.Busy)yield return null;
        yield return ApplyMapBase();
        fieldPreparing=new FieldHD();
        var stream=fieldPreparing.Prepare(controls,amberPass,"classic");
        try{
            while(true){
                bool more;
                try{
                    more=stream.MoveNext();
                    if(!more){
                        fieldPreparing.Activate(controls);
                        fieldHd=fieldPreparing;fieldPreparing=null;
                    }
                }catch(Exception e){Debug.LogWarning("CF_FIELD_INVALID "+e.Message);break;}
                if(!more)break;
                yield return stream.Current;
            }
        }finally{
            (stream as IDisposable)?.Dispose();
            fieldPreparing?.Restore();fieldPreparing=null;
        }
    }
}
}
