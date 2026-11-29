using System;
using System.Collections;
using System.Collections.Generic;
using GLTFast;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleFight {
internal static class WardrobeCatalog {
    const string ResourceRoot="Wardrobe/";

    internal static byte[] Bytes(string name){
        var embedded=Resources.Load<TextAsset>(ResourceRoot+name);
        if(embedded){
            var bytes=embedded.bytes;
            Resources.UnloadAsset(embedded);
            return bytes;
        }
        if(Application.isMobilePlatform) return null;
        var path=MobileContent.Media("Frontend/Wardrobe/"+name+".bytes");
        return File.Exists(path)?File.ReadAllBytes(path):null;
    }

    internal static void Extend(JArray items){
        var embedded=Resources.Load<TextAsset>(ResourceRoot+"Catalog");
        var path=MobileContent.Media("Frontend/Wardrobe/Catalog.json");
        var text=embedded?embedded.text:!Application.isMobilePlatform&&File.Exists(path)?File.ReadAllText(path):null;
        if(text==null) return;
        foreach(var row in JObject.Parse(text)["items"].OfType<JObject>()) items.Add(row.DeepClone());
    }

    internal static bool IsWardrobeProduct(JObject row)=>row?["role"]!=null;

    internal static IEnumerable<string> Pieces(JObject row){
        if(row?["includes"] is JArray includes)
            foreach(var value in includes) yield return (string)value;
    }

    internal static int Price(JObject row,Func<string,bool> owns,Func<string,JObject> find){
        int price=(int)row["cost"];
        if(!(row["includes"] is JArray)) return price;
        int missing=Pieces(row).Where(id=>!owns(id)).Sum(id=>(int)find(id)["cost"]);
        return Math.Min(price,missing);
    }

    internal static string Rarity(JObject row){
        switch((string)row["rarity"]){
            case "legendary":return "Легендарный";
            case "epic":return "Эпический";
            default:return "Редкий";
        }
    }
}

public sealed partial class PcGame {
    const string CrimsonOutfitId="outfit_crimson_sharingan";
    const string CrimsonModelId="crimson-architect";
    const string CrimsonModelTitle="Crimson Architect";
    const string CrimsonCommandPrefix="crimson-command-";
    const float CrimsonModelScale=1.28f;
    sealed class WardrobeArt {
        public readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
        public readonly Dictionary<(Material,string),Material> materials=new Dictionary<(Material,string),Material>();
        public GameObject moonleaf;
        public GltfImport moonleafImport;
        public Material[] moonleafMaterials;
        public GameObject crimson;
        public GltfImport crimsonImport;
        public Material[] crimsonMaterials;
        public GameObject sealView;
        public Mesh sealMesh;
        public Material sealMaterial;
        public bool sealEnabled=true;
        public readonly List<Vector3> sealVertices=new List<Vector3>();
        public readonly List<Vector2> sealUvs=new List<Vector2>();
        public readonly List<int> sealIndices=new List<int>();
    }

    static readonly ConditionalWeakTable<PcGame,WardrobeArt> wardrobeArt=new ConditionalWeakTable<PcGame,WardrobeArt>();
    WardrobeArt OutfitArt=>wardrobeArt.GetValue(this,_=>new WardrobeArt());

    int WorkshopPrice(JObject row)=>WardrobeCatalog.Price(row,AccountOwns,progression.Item);

    bool WorkshopEquipped(JObject row){
        string id=(string)row["id"];
        if(!AccountOwns(id)) return false;
        if(row["includes"] is JArray)
            return WardrobeCatalog.Pieces(row).All(piece=>AccountEquipment((string)progression.Item(piece)["kind"])==piece);
        return AccountEquipment((string)row["kind"])==id;
    }

    Texture2D OutfitTexture(string name,bool atlas){
        var art=OutfitArt;
        if(art.textures.TryGetValue(name,out var texture)&&(texture||ReferenceEquals(texture,null)))return texture;
        texture=null;
        try {
            var payload=WardrobeCatalog.Bytes(name);
            if(payload!=null){
                texture=new Texture2D(2,2,TextureFormat.RGBA32,atlas){name=name,filterMode=atlas?FilterMode.Trilinear:FilterMode.Bilinear};
                if(!texture.LoadImage(payload,true)){Destroy(texture);texture=null;}
                else if(name.StartsWith(CrimsonCommandPrefix,StringComparison.Ordinal))
                    texture.hideFlags=HideFlags.DontUnloadUnusedAsset;
            }
        } catch(IOException error) {
            Debug.LogWarning("Wardrobe asset "+name+": "+error.Message);
        }
        art.textures[name]=texture;
        return texture;
    }

    void DrawOutfitImage(Rect frame,JObject row){
        string id=(string)row["id"];
        if(row["includes"] is JArray){
            var pieces=WardrobeCatalog.Pieces(row).ToArray();
            float width=frame.width*.49f;
            for(int i=0;i<pieces.Length;i++){
                var image=OutfitTexture(pieces[i]+"-preview",false);
                if(image) GUI.DrawTexture(new Rect(frame.x+i*(frame.width-width),frame.y,width,frame.height),image,ScaleMode.ScaleToFit,true);
            }
        }else{
            var image=OutfitTexture(id+"-preview",false);
            if(image) GUI.DrawTexture(frame,image,ScaleMode.ScaleToFit,true);
        }
    }

    JObject EquippedOutfit(int race,bool builder){
        if(progression==null) return null;
        string id=AccountEquipment("uniform_"+(builder?"builder":"unit")+"_"+race);
        return string.IsNullOrEmpty(id)||!AccountOwns(id)?null:progression.Item(id);
    }

    bool HasCrimsonOutfit(int race)=>race==12&&(string)EquippedOutfit(race,true)?["model"]==CrimsonModelId;

    IEnumerator PrepareWardrobeModel(int race,int generation){
        string model=(string)EquippedOutfit(race,true)?["model"];
        if(model=="moonleaf-artisan")
            yield return LoadMoonleafModel(generation);
        if(model==CrimsonModelId)yield return LoadCrimsonModel(generation);
    }

    IEnumerator LoadCrimsonModel(int generation){
        var art=OutfitArt;
        if(art.crimson)yield break;
        var data=WardrobeCatalog.Bytes(CrimsonModelId);
        if(data==null)yield break;
        var job=ImportRitualActor(data,"h075",CrimsonModelTitle,CrimsonModelScale,1.55f*CrimsonModelScale,0,true,mipmaps:true);
        while(!job.IsCompleted)yield return null;
        if(job.IsFaulted){Debug.LogWarning("Crimson outfit: "+job.Exception.GetBaseException().Message);yield break;}
        if(generation!=versusSerial||art.crimson){
            var (unused,importer,materials)=job.Result;
            ReleaseRitualArt(unused,importer,materials);
            yield break;
        }
        (art.crimson,art.crimsonImport,art.crimsonMaterials)=job.Result;
    }

    IEnumerator LoadMoonleafModel(int generation){
        var art=OutfitArt;
        if(art.moonleaf) yield break;
        var data=WardrobeCatalog.Bytes("moonleaf-artisan");
        if(data==null) yield break;
        var job=ImportRitualActor(data,"pBld","Moonleaf Artisan",1.25f,2.7f,90,false);
        while(!job.IsCompleted) yield return null;
        if(job.IsFaulted){
            Debug.LogWarning("Moonleaf outfit: "+job.Exception.GetBaseException().Message);
            yield break;
        }
        if(generation!=versusSerial||art.moonleaf){
            var (unused,importer,materials)=job.Result;
            ReleaseRitualArt(unused,importer,materials);
            yield break;
        }
        (art.moonleaf,art.moonleafImport,art.moonleafMaterials)=job.Result;
    }

    GameObject WardrobeBuilder(int race,int team){
        if(team!=0||SpectatorSceneReady||!wardrobeArt.TryGetValue(this,out var art))return null;
        switch((string)EquippedOutfit(race,true)?["model"]){
            case "moonleaf-artisan":return art.moonleaf;
            case CrimsonModelId:return art.crimson;
            default:return null;
        }
    }

    bool CrimsonSealAvailable=>matchRace==12&&!SpectatorSceneReady&&builders[0]&&
        builders[0].name.StartsWith(CrimsonModelTitle,StringComparison.Ordinal);

    Texture2D BuilderCommandArt(string action,Texture2D standard){
        if(!CrimsonSealAvailable)return standard;
        var custom=OutfitTexture(CrimsonCommandPrefix+action,false);
        return custom?custom:standard;
    }

    void DrawCrimsonSealCommand(){
        if(!CrimsonSealAvailable)return;
        var state=OutfitArt;
        string action=state.sealEnabled?"Выключить свечение":"Включить свечение";
        if(ArtButton("builder.crimson-glow",Slot(3,1),OutfitTexture("crimson-sharingan",true),"",
            action+"\nШаринган под строителем и наземными бойцами",state.sealEnabled)){
            state.sealEnabled=!state.sealEnabled;
            if(!state.sealEnabled&&state.sealView)state.sealView.SetActive(false);
        }
    }

    void RenderCrimsonSeal(){
        if(!wardrobeArt.TryGetValue(this,out var art))return;
        if(!CrimsonSealAvailable||!art.sealEnabled){
            if(art.sealView)art.sealView.SetActive(false);
            return;
        }
        if(!art.sealView){
            var texture=OutfitTexture("crimson-sharingan",true);
            var shader=Shader.Find("CastleFight/NativeUnit");
            if(!texture||!shader)return;
            art.sealView=new GameObject("Crimson Sharingan decals");
            art.sealView.transform.SetParent(visuals.transform,false);
            art.sealMesh=new Mesh{name="Shared Sharingan decals",indexFormat=IndexFormat.UInt32};
            art.sealMesh.MarkDynamic();
            art.sealView.AddComponent<MeshFilter>().sharedMesh=art.sealMesh;
            var renderer=art.sealView.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            art.sealMaterial=new Material(shader){mainTexture=texture,renderQueue=2990};
            art.sealMaterial.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            art.sealMaterial.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            art.sealMaterial.SetInt("_ZWrite",0);
            art.sealMaterial.SetFloat("_Unlit",1);
            art.sealMaterial.SetFloat("_Cutoff",.006f);
            renderer.sharedMaterial=art.sealMaterial;
        }
        float time=Time.unscaledTime;
        art.sealMaterial.SetColor("_Tint",new Color(1,.88f,.87f,.60f+.09f*Mathf.Sin(time*1.8f)));
        float angle=time*.78f, c=Mathf.Cos(angle),s=Mathf.Sin(angle);
        var horizontal=new Vector3(c,0,s);
        var vertical=new Vector3(-s,0,c);
        var vertices=art.sealVertices;var uvs=art.sealUvs;var indices=art.sealIndices;
        vertices.Clear();uvs.Clear();indices.Clear();
        void Add(Vector3 position,float radius){
            int first=vertices.Count;
            position.y+=.085f;
            var right=horizontal*radius;var front=vertical*radius;
            vertices.Add(position-right-front);vertices.Add(position-right+front);
            vertices.Add(position+right+front);vertices.Add(position+right-front);
            uvs.Add(Vector2.zero);uvs.Add(Vector2.up);uvs.Add(Vector2.one);uvs.Add(Vector2.right);
            indices.Add(first);indices.Add(first+1);indices.Add(first+2);
            indices.Add(first);indices.Add(first+2);indices.Add(first+3);
        }
        Add(builders[0].transform.position,1.75f);
        foreach(var unit in match.Units){
            if(unit.hp<=0||match.Flying(unit)||!units.TryGetValue(unit.id,out var view)||!view.gameObject.activeSelf)continue;
            Add(view.transform.position,Mathf.Clamp(view.godotHeight*.52f,1.05f,2.1f));
        }
        art.sealMesh.Clear();
        art.sealMesh.SetVertices(vertices);art.sealMesh.SetUVs(0,uvs);
        art.sealMesh.SetTriangles(indices,0,true);
        art.sealView.SetActive(true);
    }

    void ClearCrimsonSeal(){
        if(!wardrobeArt.TryGetValue(this,out var art))return;
        if(art.sealView)Destroy(art.sealView);
        if(art.sealMesh)Destroy(art.sealMesh);
        if(art.sealMaterial)Destroy(art.sealMaterial);
        art.sealView=null;art.sealMesh=null;art.sealMaterial=null;art.sealEnabled=true;
    }

    void DressBattleActor(PcModel model,int team,bool builder){
        if(!model||SpectatorSceneReady||team!=0) return;
        var item=EquippedOutfit(matchRace,builder);
        if(item!=null&&item["model"]==null) ApplyDye(model,item);
    }

    bool ApplyDye(PcModel model,JObject item){
        if(!model||model.reforged||model.raw!=(string)item["raw"]) return false;
        string id=(string)item["id"],baseTexture=(string)item["baseTexture"];
        var atlas=OutfitTexture(id,true);
        if(!atlas) return false;
        var art=OutfitArt;
        bool changed=false;
        foreach(var render in model.GetComponentsInChildren<Renderer>(true)){
            bool updated=false;
            var slots=render.sharedMaterials;
            for(int i=0;i<slots.Length;i++){
                var original=slots[i];
                if(!original||!original.mainTexture||!original.HasProperty("_Team")||original.GetFloat("_Team")>.5f
                    ||original.GetInt("_DstBlend")!=0) continue;
                var originalTexture=original.mainTexture;
                if(baseTexture!=null?originalTexture.name!=baseTexture:originalTexture.width!=256||originalTexture.height!=256) continue;
                var key=(original,id);
                if(!art.materials.TryGetValue(key,out var costume)){
                    costume=new Material(original){name=id,mainTexture=atlas};
                    art.materials.Add(key,costume);
                }
                slots[i]=costume;
                updated=true;
            }
            if(updated){render.sharedMaterials=slots;changed=true;}
        }
        return changed;
    }

    void DisposeOutfits(){
        if(!wardrobeArt.TryGetValue(this,out var art)) return;
        ClearCrimsonSeal();
        ReleaseRitualArt(art.crimson,art.crimsonImport,art.crimsonMaterials);
        ReleaseRitualArt(art.moonleaf,art.moonleafImport,art.moonleafMaterials);
        foreach(var material in art.materials.Values) if(material) Destroy(material);
        foreach(var texture in art.textures.Values) if(texture) Destroy(texture);
        wardrobeArt.Remove(this);
    }
}
}
