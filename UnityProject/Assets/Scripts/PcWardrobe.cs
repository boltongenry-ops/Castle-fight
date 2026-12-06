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
    internal sealed class BuilderSuite {
        internal readonly string Id,Key,Model,ModelTitle,Title,Raw,Aura;
        internal readonly int Race;
        internal readonly float Height;
        internal readonly Color Edge,Glow;
        internal readonly (string Key,string Label)[] Stickers;
        internal BuilderSuite(string id,string key,string model,string modelTitle,string title,string raw,int race,float height,
            string aura,Color edge,Color glow,params (string Key,string Label)[] stickers){
            Id=id;Key=key;Model=model;ModelTitle=modelTitle;Title=title;Raw=raw;Race=race;Height=height;
            Aura=aura;Edge=edge;Glow=glow;Stickers=stickers;
        }
    }
    internal static readonly BuilderSuite[] Suites={
        new BuilderSuite("outfit_artemius_randomius","randomius","randomius-builder","Artemius Randomius","Артёмиус Рандомиус","h075",12,2.05f,
            "randomius-aura",new Color(.74f,.48f,1),new Color(.88f,.66f,1),("forge","Сейчас построим"),("portal","Куда меня занесло?"),("prism","Сила стихий"),("cheers","Высший класс!")),
        new BuilderSuite("outfit_vladimir_primarch","primarch","primarch-builder","Vladimirsky Primarch","Владимирский Примарх","h06P",6,2.0f,
            "primarch-aura",new Color(.31f,.83f,.95f),new Color(.65f,.92f,1),("synth","Материал готов"),("gear","Починим"),("boost","На тяге!"),("victory","Готов к бою")),
        new BuilderSuite("outfit_crimson_sharingan","crimson","crimson-architect","Crimson Architect","Алый Архитектор","h075",12,1.984f,
            "crimson-sharingan",new Color(.99f,.51f,.16f),new Color(1,.88f,.87f),("smirk","Ухмылка"),("sarcasm","Ну конечно"),("cool","Крутость"),("applause","Браво")),
        new BuilderSuite("outfit_arthur_orcs","arthur","arthur-builder","Arthur Among Orcs","Свой среди чужих","h019",1,1.79f,
            "arthur-aura",new Color(.98f,.61f,.24f),new Color(1,.93f,.67f),("wink","Свой!"),("plan","Это стратегия"),("surprise","Ой…"),("cheers","ГГ!")),
        new BuilderSuite("outfit_tundra_north","tundra","tundra-builder","Tundra the Builder","Тундра","h017",5,1.82f,
            "tundra-aura",new Color(.57f,.83f,1),new Color(.74f,.92f,1),("wink","Подмигивание"),("frost","Холодный взгляд"),("kiss","Ледяной поцелуй"),("victory","Лёд тронулся"))
    };
    internal static BuilderSuite Suite(string item){
        foreach(var suite in Suites)if(suite.Id==item)return suite;
        return null;
    }
    internal static BuilderSuite StickerSuite(string sticker){
        if(string.IsNullOrEmpty(sticker))return null;
        int separator=sticker.IndexOf('_');
        if(separator<0)return null;
        foreach(var suite in Suites)
            if(separator==suite.Key.Length&&string.CompareOrdinal(sticker,0,suite.Key,0,separator)==0)return suite;
        return null;
    }

    internal static byte[] Bytes(string name){
        var embedded=Resources.Load<TextAsset>(ResourceRoot+name);
        if(embedded){
            var bytes=embedded.bytes;
            Resources.UnloadAsset(embedded);
            return bytes;
        }
        if(Application.isMobilePlatform) return null;
        var path=MobileContent.Media("Frontend/Wardrobe/"+name+".bytes");
        return File.Exists(path)?File.ReadAllBytes(path):PrimarchArtPackage.Bytes(name)??RandomiusArtPackage.Bytes(name);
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
        public readonly Dictionary<string,(GameObject model,GltfImport importer,Material[] materials)> suiteModels=
            new Dictionary<string,(GameObject,GltfImport,Material[])>();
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
                else if(name.Contains("-command-")||name.StartsWith("arthur-building-",StringComparison.Ordinal)||
                    name.StartsWith("tundra-building-",StringComparison.Ordinal)||name.StartsWith("primarch-building-",StringComparison.Ordinal))
                    texture.hideFlags=HideFlags.DontUnloadUnusedAsset;
            }
        } catch(IOException error) {
            Debug.LogWarning("Wardrobe asset "+name+": "+error.Message);
        }
        if(texture||!PrimarchArtPackage.Contains(name)&&!RandomiusArtPackage.Contains(name))art.textures[name]=texture;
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

    WardrobeCatalog.BuilderSuite EquippedSuite(int race){
        var pack=WardrobeCatalog.Suite((string)EquippedOutfit(race,true)?["id"]);
        return pack?.Race==race?pack:null;
    }
    WardrobeCatalog.BuilderSuite BattleBuilderSuite(){
        if(SpectatorSceneReady||!builders[0])return null;
        foreach(var suite in WardrobeCatalog.Suites)
            if(matchRace==suite.Race&&builders[0].name.StartsWith(suite.ModelTitle,StringComparison.Ordinal))return suite;
        return null;
    }
    Texture2D OutfitVersusArt(int race){
        var pack=EquippedSuite(race);
        return pack==null?null:OutfitTexture(pack.Key+"-versus",false);
    }
    Texture2D OutfitBuildingArt(string raw){
        var pack=BattleBuilderSuite();
        if(pack==null||pack.Key=="crimson"||string.IsNullOrEmpty(raw))return null;
        return OutfitTexture(pack.Key+"-building-"+raw,false);
    }

    IEnumerator PrepareWardrobeModel(int race,int generation){
        string model=(string)EquippedOutfit(race,true)?["model"];
        if(model=="moonleaf-artisan")
            yield return LoadMoonleafModel(generation);
        if(model==CrimsonModelId)yield return LoadCrimsonModel(generation);
        else if(EquippedSuite(race) is WardrobeCatalog.BuilderSuite suite)yield return LoadBuilderSuite(suite,generation);
    }

    IEnumerator LoadBuilderSuite(WardrobeCatalog.BuilderSuite suite,int generation){
        var art=OutfitArt;
        if(suite.Id==RandomiusOutfitId){yield return AwaitRandomiusArt();yield return LoadRandomiusIdle(generation);}
        if(art.suiteModels.TryGetValue(suite.Id,out var existing)&&existing.model)yield break;
        if(suite.Id==PrimarchOutfitId)yield return AwaitPrimarchArt();
        var data=WardrobeCatalog.Bytes(suite.Model);
        if(data==null)yield break;
        var job=ImportRitualActor(data,suite.Raw,suite.ModelTitle,1,suite.Height,0,true,mipmaps:true);
        while(!job.IsCompleted)yield return null;
        if(job.IsFaulted){Debug.LogWarning(suite.ModelTitle+": "+job.Exception.GetBaseException().Message);yield break;}
        var result=job.Result;
        if(generation!=versusSerial||art.suiteModels.TryGetValue(suite.Id,out existing)&&existing.model){
            ReleaseRitualArt(result.Item1,result.Item2,result.Item3);yield break;
        }
        art.suiteModels[suite.Id]=result;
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
            default:
                var suite=EquippedSuite(race);
                return suite!=null&&art.suiteModels.TryGetValue(suite.Id,out var model)?model.model:null;
        }
    }

    bool CrimsonSealAvailable=>matchRace==12&&!SpectatorSceneReady&&builders[0]&&
        builders[0].name.StartsWith(CrimsonModelTitle,StringComparison.Ordinal);

    Texture2D BuilderCommandArt(string action,Texture2D standard){
        var pack=BattleBuilderSuite();
        if(pack==null)return standard;
        var custom=OutfitTexture(pack.Key+"-command-"+action,false);
        return custom?custom:standard;
    }

    void DrawCrimsonSealCommand(){
        var pack=BattleBuilderSuite();
        if(pack==null)return;
        var state=OutfitArt;
        string action=state.sealEnabled?"Выключить свечение":"Включить свечение";
        if(ArtButton("builder."+pack.Key+"-glow",Slot(3,1),OutfitTexture(pack.Aura,true),"",
            action+(pack.Id==RandomiusOutfitId?"\nРуническая печать под Артёмиусом":pack.Id==PrimarchOutfitId?"\nРеакторное кольцо под Примархом":"\nСвечение под строителем и наземными бойцами"),state.sealEnabled)){
            state.sealEnabled=!state.sealEnabled;
            if(!state.sealEnabled&&state.sealView)state.sealView.SetActive(false);
        }
    }

    void RenderCrimsonSeal(){
        if(!wardrobeArt.TryGetValue(this,out var art))return;
        var pack=BattleBuilderSuite();
        if(pack==null||!art.sealEnabled){
            if(art.sealView)art.sealView.SetActive(false);
            return;
        }
        if(!art.sealView){
            var texture=OutfitTexture(pack.Aura,true);
            var shader=Shader.Find("CastleFight/NativeUnit");
            if(!texture||!shader)return;
            art.sealView=new GameObject(pack.Title+" · свечение");
            art.sealView.transform.SetParent(visuals.transform,false);
            art.sealMesh=new Mesh{name="Builder aura decals",indexFormat=IndexFormat.UInt32};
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
        var glow=pack.Glow;glow.a=.60f+.09f*Mathf.Sin(time*1.8f);
        art.sealMaterial.SetColor("_Tint",glow);
        float angle=time*(pack.Key=="tundra"?-.56f:.78f), c=Mathf.Cos(angle),s=Mathf.Sin(angle);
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
        if(pack.Id!=PrimarchOutfitId||Time.unscaledTime-primarchLaunchAt>=primarchDuration)
            Add(builders[0].transform.position,1.75f);
        if(pack.Id!=PrimarchOutfitId&&pack.Id!=RandomiusOutfitId)foreach(var unit in match.Units){
            if(pack.Key!="crimson"&&unit.team!=0)continue;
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

    readonly Dictionary<Material,Material> heraldryMaterials=new Dictionary<Material,Material>();

    void DressReforgedArt(PcModel model){
        if(!model||!model.reforged)return;
        string shieldTexture=model.raw switch{
            "hfoo"=>"Human_Footman_Shield_Diffuse_diff",
            "h03A"=>"Human_Captain_Shield_Diffuse_diff",
            "h016"=>"Human_GryphonRider_Shield_Diffuse_diff",
            "h00U"=>"Human_Spellbreaker_Shield_Diffuse_diff",
            "n006"=>"Human_BloodElfLieutenant_Shield_Diffuse_diff",
            "n01Y"=>"Human_HighElfDragonhawkRider_Shield_Diffuse_diff",
            "o005"=>"Orc_GromHellscream_Flag_Diffuse_diff",
            "u002"=>"Undead_SkeletonWarrior_Shield_Diffuse_diff",
            _=>null
        };
        string bodyKey=model.raw is "hrif" or "h0A2"?"h05C":model.raw;
        foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var materials=renderer.sharedMaterials;
            bool changed=false;
            for(int i=0;i<materials.Length;i++){
                var original=materials[i];
                if(!original||!original.mainTexture||original.shader.name!="CastleFight/ReforgedUnit")continue;
                if(!heraldryMaterials.TryGetValue(original,out var replacement)){
                    string name=original.mainTexture.name;
                    bool shield=shieldTexture!=null&&name.StartsWith(shieldTexture,StringComparison.OrdinalIgnoreCase);
                    Texture2D texture;
                    if(shield)texture=AuthoredIcon("ReforgedHeraldry",model.raw+"-shield","ReforgedHeraldry-",true);
                    else{
                        string key=name.IndexOf("Main2_Diffuse",StringComparison.OrdinalIgnoreCase)>=0?bodyKey+"-crew":bodyKey;
                        bool body=name.IndexOf("Main_Diffuse",StringComparison.OrdinalIgnoreCase)>=0||key!=bodyKey;
                        if(name.IndexOf("Garithos",StringComparison.OrdinalIgnoreCase)>=0)
                            body=name.IndexOf("rider_main",StringComparison.OrdinalIgnoreCase)>=0;
                        if(bodyKey=="h074"&&!body){
                            string piece=name.IndexOf("Hair_Diffuse",StringComparison.OrdinalIgnoreCase)>=0?"hair":
                                name.IndexOf("Cape_Diffuse",StringComparison.OrdinalIgnoreCase)>=0?"cape":
                                name.IndexOf("Sword_Diffuse",StringComparison.OrdinalIgnoreCase)>=0?"sword":null;
                            if(piece!=null){key=bodyKey+"-"+piece;body=true;}
                        }
                        texture=body?AuthoredIcon("ReforgedPaint",key,"ReforgedPaint-",true):null;
                    }
                    if(texture){
                        replacement=new Material(original){mainTexture=texture};
                        if(bodyKey=="h074")replacement.SetTexture("_EmissionMap",Texture2D.blackTexture);
                        if(shield){
                            var normal=AuthoredIcon("ReforgedHeraldry",model.raw+"-normal","ReforgedHeraldry-",true,true);
                            if(normal)replacement.SetTexture("_NormalMap",normal);
                        }
                    }
                    heraldryMaterials.Add(original,replacement);
                }
                if(!replacement)continue;
                materials[i]=replacement;
                changed=true;
            }
            if(changed)renderer.sharedMaterials=materials;
        }
    }

    void DressBattleActor(PcModel model,int team,bool builder){
        RepairHydraUv(model);
        DressReforgedArt(model);
        DressFactionPaint(model,team,builder);
        if(!model||SpectatorSceneReady||team!=0) return;
        var item=EquippedOutfit(matchRace,builder);
        if(item!=null&&item["model"]==null&&ApplyDye(model,item))return;
        if(!builder)DressPrimarchSurfaces(model,team);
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
        ClearFactionPaint();
        foreach(var material in heraldryMaterials.Values)if(material)Destroy(material);
        heraldryMaterials.Clear();
        if(!wardrobeArt.TryGetValue(this,out var art)) return;
        ClearCrimsonSeal();
        ReleaseRitualArt(art.crimson,art.crimsonImport,art.crimsonMaterials);
        ReleaseRitualArt(art.moonleaf,art.moonleafImport,art.moonleafMaterials);
        ReleaseRandomiusIdle();
        foreach(var model in art.suiteModels.Values)ReleaseRitualArt(model.model,model.importer,model.materials);
        foreach(var material in art.materials.Values) if(material) Destroy(material);
        foreach(var texture in art.textures.Values) if(texture) Destroy(texture);
        wardrobeArt.Remove(this);
    }
}
}
