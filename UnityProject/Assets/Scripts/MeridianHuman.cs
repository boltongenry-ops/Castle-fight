using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace CastleFight {
// An appearance delta, not a second animation system. Each instance keeps the
// native imported bones, bind matrices, clips, sockets and team-specific shader.
// Only the local render mesh on a clone is changed; never modify a bundle asset.
internal static partial class MeridianHuman {
    const string Title="Meridian/";
    sealed class Surface {
        internal int slot;
        internal bool native,dawn,orc;
        internal string[] maps;
    }
    sealed class Entry {
        internal Mesh mesh;
        internal int[] profile;
        internal Motion motion;
        internal CinnabarBinding binding;
        internal Surface[] surfaces;
        internal readonly Dictionary<int,Material[]> teams=new Dictionary<int,Material[]>();
    }
    static readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
    static readonly Dictionary<Mesh,int[]> maps=new Dictionary<Mesh,int[]>();
    static readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
    static readonly List<Material> created=new List<Material>();
    static readonly HashSet<string> reported=new HashSet<string>();
    internal static string Warning {get;private set;}
    internal static bool Supports(string id)=>id is
        "hfoo" or "h03A" or "hrif" or "h05C" or "h0A2" or "h074" or "h00C" or "n005" or
        "h03B" or "h03C" or "h016" or "hmtm" or "h000" or "h003" or "h004" or "h015" or "h037" or
        "h00K" or "h010" or "h001" or "h006" or "h008" or "h05G" or "h039" or "h0A1" or "h05D" or
        "h038" or "h072" or "hcas" or "o002"||Cinnabar(id)||Dawn(id);
    internal static bool Profile(Mesh m,out int[] indices)=>maps.TryGetValue(m,out indices);
    internal static void Clear(){
        if(skyMesh)Object.Destroy(skyMesh);skyMesh=null;
        foreach(var entry in entries.Values)if(entry.mesh)Object.Destroy(entry.mesh);
        foreach(var material in created)if(material)Object.Destroy(material);
        foreach(var tex in textures.Values)if(tex)Object.Destroy(tex);
        dawnIcon=null;entries.Clear();created.Clear();maps.Clear();textures.Clear();reported.Clear();Warning=null;
    }
    internal static void Report(string raw,Exception e){
        if(!reported.Add(raw))return;
        Warning="Не загружена обновлённая модель: "+raw+". Проверьте файлы клиента.";
        Debug.LogError("CF_MERIDIAN_FAILED "+raw+" "+e);
    }
    static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    static bool HasOrcShape(string name)=>name is "n01OShape" or "n02GShape" or "o003Shape" or "o00FShape";
    static byte[] Read(string name,bool dawn=false,bool orc=false){
        string folder=dawn?"Dawnwatch":orc?"Cinnabar":"MeridianHuman";
        Require(!string.IsNullOrEmpty(name)&&name.Length<=40&&name.All(c=>char.IsLetterOrDigit(c)),"asset id");
        var asset=Resources.Load<TextAsset>(folder+"/"+name);
        if(asset){
            var data=asset.bytes;Resources.UnloadAsset(asset);return data;
        }
        // Desktop loose-content player: same bytes as the player's Resources bundle.
        if(!Application.isMobilePlatform){
            string path=MobileContent.Media("Frontend/"+folder+"/"+name+".bytes");
            if(File.Exists(path))return File.ReadAllBytes(path);
        }
        throw new FileNotFoundException("Missing local Meridian item "+name);
    }
    static Texture2D Texture(string name,bool linear,bool dawn=false,bool orc=false){
        string key=(dawn?"D":orc?"O":"")+(linear?"L":"C")+name;
        if(textures.TryGetValue(key,out var tex)&&tex)return tex;
        var encoded=Read(name,dawn,orc);
        // Tiny palette cells have intentional hard borders. Never average
        // unrelated adjacent enamel swatches in the final mip levels.
        bool palette=encoded.Length>=24&&encoded[16]==0&&encoded[17]==0&&encoded[18]==0&&encoded[19]<=128;
        tex=new Texture2D(2,2,TextureFormat.RGBA32,!palette,linear){
            name=(dawn?"Dawnwatch/":orc?"Cinnabar/":Title)+name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=2
        };
        if(!ImageConversion.LoadImage(tex,encoded,true)){Object.Destroy(tex);throw new InvalidDataException("texture "+name);}
        textures[key]=tex;return tex;
    }
    static Material Paint(Material source,Surface surface,Shader shader,Color team){
        var m=surface.native?new Material(source):new Material(shader);
        created.Add(m);
        var ids=surface.maps;
        m.name=(surface.dawn?"Dawnwatch/":surface.orc?"Cinnabar/":Title)+ids[0];m.mainTexture=Texture(ids[0],false,surface.dawn,surface.orc);
        m.SetColor("_TeamColor",team);
        // Keep authored team dye and surface detail while limiting grey indirect highlights.
        // ReforgedUnit blends toward the dyed albedo, after applying the team mask.
        // Emissive surfaces retain most of their glow; spell materials are untouched.
        if(!surface.native&&(surface.dawn||surface.orc)&&m.HasProperty("_Unlit"))
            m.SetFloat("_Unlit",ids[3].Length==0?.48f:.20f);
        if(!surface.native){
            m.SetFloat("_Cutoff",.32f);m.SetFloat("_NativeAlpha",1);
            m.SetInt("_ZWrite",1);m.SetInt("_SrcBlend",(int)BlendMode.One);m.SetInt("_DstBlend",(int)BlendMode.Zero);
            m.renderQueue=(int)RenderQueue.AlphaTest;
        }
        if(ids[1].Length>0){m.SetTexture("_NormalMap",Texture(ids[1],true,surface.dawn,surface.orc));m.SetFloat("_HasNormal",1);}
        if(ids[2].Length>0){m.SetTexture("_ORMMap",Texture(ids[2],true,surface.dawn,surface.orc));m.SetFloat("_HasORM",1);}
        if(ids[3].Length>0)m.SetTexture("_EmissionMap",Texture(ids[3],false,surface.dawn,surface.orc));
        if(ids[4].Length>0)m.SetTexture("_TeamMask",Texture(ids[4],true,surface.dawn,surface.orc));
        return m;
    }
    static Material[] Dress(Entry entry,Material[] sources,int team,Shader shader,Color color){
        if(entry.teams.TryGetValue(team,out var ready))return ready;
        var mats=new Material[entry.surfaces.Length];
        for(int i=0;i<mats.Length;++i){
            var surf=entry.surfaces[i];
            var source=surf.native?sources[surf.slot]:null;
            mats[i]=surf.maps==null?source:Paint(source,surf,shader,color);
        }
        return entry.teams[team]=mats;
    }

    // Decode once per model. The release geometry is already in Unity axes.
    sealed class Payload {
        public readonly JObject info;
        readonly byte[] data;
        int offset;
        public Payload(string id){
            var bytes=Read(id,Dawn(id),Cinnabar(id)||HasOrcShape(id));
            Require(bytes.Length>=8&&BitConverter.ToUInt32(bytes,0)==0x3148524dU,"format MRH1");
            int count=BitConverter.ToInt32(bytes,4);
            Require(count>0&&count<=(id.EndsWith("Shape",StringComparison.Ordinal)?134217728:32000000),"entry length");data=new byte[count];
            using(var src=new MemoryStream(bytes,8,bytes.Length-8,false))
            using(var zip=new DeflateStream(src,CompressionMode.Decompress)){
                for(int pos=0;pos<count;){int n=zip.Read(data,pos,count-pos);Require(n>0,"truncated entry");pos+=n;}
            }
            int size=BitConverter.ToInt32(data,0);Require(size>0&&size<count-4,"metadata");
            info=JObject.Parse(System.Text.Encoding.UTF8.GetString(data,4,size));offset=size+4;
            Require((string)info["raw"]==id,"id mismatch");
        }
        public void End(){Require(offset==data.Length,"trailing data");}
        T[] Block<T>(int n,int size){
            int bytes=checked(n*size);Require(n>=0&&bytes<=data.Length-offset,"invalid array length");
            var list=new T[n];Buffer.BlockCopy(data,offset,list,0,bytes);offset+=bytes;return list;
        }
        public int[] Indices(int count)=>Block<int>(count,4);
        public ushort[] Bones(int count)=>Block<ushort>(count,2);
        public float[] Floats(int count)=>Block<float>(count,4);
    }
    static T[] Grow<T>(T[] input,int length){var result=new T[length];if(input!=null)Array.Copy(input,result,input.Length);return result;}
    static Vector3 Point(float[] a,int i)=>new Vector3(a[3*i],a[3*i+1],a[3*i+2]);
    static Entry Create(string raw,SkinnedMeshRenderer skin){
        var payload=new Payload(raw);var d=payload.info;
        bool citadel=raw=="Citadel",unit=(string)d["kind"]=="unit";
        var basis=skin?skin.sharedMesh:null;
        int old=unit?basis.vertexCount:0,slots=unit?basis.subMeshCount:0;
        if(!citadel){
            Require(basis&&basis.isReadable&&basis.vertexCount==(int)d["expectedVertices"],"unrecognized HD mesh");
            Require(skin.bones.Select(b=>b.name).SequenceEqual(d["joints"].Values<string>()),"native joint order");
            var tri=(JArray)d["expectedTriangles"];
            Require(basis.subMeshCount==tri.Count,"HD surface count");
            for(int i=0;i<tri.Count;++i)Require(basis.GetIndexCount(i)==3*(int)tri[i],"HD index count");
        }
        int count=(int)d["vertices"],length=(int)d["indices"],total=checked(old+count);
        Require(count>0&&count<=300000&&length>0&&length<1700000,"unexpected geometry");
        var vp=payload.Floats(3*count);var vn=payload.Floats(3*count);var vt=payload.Floats(2*count);
        var ji=payload.Bones(4*count);var w=payload.Floats(4*count);var ix=payload.Indices(length);
        var positions=Grow(unit?basis.vertices:null,total);
        var normals=Grow(unit?basis.normals:null,total);
        var uv=Grow(unit?basis.uv:null,total);
        var weights=citadel?null:Grow(unit?basis.boneWeights:null,total);
        for(int j=0;j<count;++j){
            int i=old+j,k=j*4;
            positions[i]=Point(vp,j);normals[i]=Point(vn,j);uv[i]=new Vector2(vt[2*j],vt[2*j+1]);
            if(!citadel)weights[i]=new BoneWeight{
                boneIndex0=ji[k],boneIndex1=ji[k+1],boneIndex2=ji[k+2],boneIndex3=ji[k+3],
                weight0=w[k],weight1=w[k+1],weight2=w[k+2],weight3=w[k+3]
            };
        }
        int edits=(int?)d["edits"]??0;
        if(edits>0){
            var keys=payload.Indices(edits);var oldPos=payload.Floats(3*edits);
            var revised=payload.Floats(3*edits);var newNormals=payload.Floats(3*edits);
            for(int k=0;k<edits;++k){
                int j=keys[k];Require(j>=0&&j<old&&(positions[j]-Point(oldPos,k)).sqrMagnitude<.000004f,"native shape mismatch");
                positions[j]=Point(revised,k);normals[j]=Point(newNormals,k);
            }
        }
        payload.End();
        var parts=(JArray)d["parts"];
        var entry=new Entry{surfaces=new Surface[slots+parts.Count]};
        var mesh=new Mesh{name=(Dawn(raw)?"Dawnwatch/":Title)+raw,indexFormat=total>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        entry.mesh=mesh;
        mesh.vertices=positions;mesh.normals=normals;mesh.uv=uv;
        if(!citadel){mesh.bindposes=basis.bindposes;mesh.boneWeights=weights;}
        mesh.subMeshCount=entry.surfaces.Length;
        for(int i=0;i<slots;++i){
            entry.surfaces[i]=new Surface{native=true,slot=i};
            var orig=basis.GetTriangles(i);
            // The final cloak, staff and face replace old geometry, as do
            // the champion's former insignia. Only their indexed faces go.
            if(d["remove"]?[i.ToString()] is JArray cut&&cut.Count>0){
                int dst=0,next=0;
                for(int tri=0;tri<orig.Length/3;++tri){
                    if(next<cut.Count&&(int)cut[next]==tri){++next;continue;}
                    for(int j=0;j<3;++j)orig[dst++]=orig[3*tri+j];
                }
                Require(next==cut.Count,"native face mask");Array.Resize(ref orig,dst);
            }
            mesh.SetTriangles(orig,i,false);
        }
        if(unit&&d["base"] is JArray paint)foreach(var row in paint)
            entry.surfaces[(int)row["slot"]].maps=row["maps"].Values<string>().ToArray();
        for(int i=0;i<ix.Length;++i){Require(ix[i]>=0&&ix[i]<count,"delta index");ix[i]+=old;}
        for(int j=0;j<parts.Count;++j){
            var row=parts[j];int i=slots+j;
            entry.surfaces[i]=new Surface{slot=(int)row["slot"],dawn=Dawn(raw),orc=Cinnabar(raw),maps=row["maps"].Values<string>().ToArray()};
            mesh.SetTriangles(ix,(int)row["start"],(int)row["count"],i,false);
        }
        mesh.RecalculateBounds();
        entry.profile=entry.surfaces.Select(s=>s.slot).ToArray();
        if(Cinnabar(raw)){
            Require((string)d["kind"]=="replace"&&slots==0&&old==0,"Cinnabar appearance type");
            Require(entry.profile.All(k=>k>=0&&k<basis.subMeshCount),"Cinnabar animation slot");
            entry.binding=CinnabarBinding.Load(mesh,raw,d,skin);
        }
        if(Dawn(raw)){
            Require((string)d["kind"]=="replace"&&slots==0&&old==0,"Dawnwatch appearance type");
            Require(entry.profile.All(k=>k>=0&&k<basis.subMeshCount),"Dawnwatch animation slot");
            entry.motion=DawnData(raw,d,skin,mesh);
        }
        if(!citadel)maps[mesh]=entry.profile;
        return entry;
    }
    // Reserve hcas for an explicitly human player. Other races use the same
    // old model as a neutral base in clients without a custom castle atlas.
    internal static bool Bind(PcModel model){
        string id=model.raw;
        if(!model.reforged||!Supports(id)||model.appearanceKey!=id+"_ref"||reported.Contains(id))return false;
        try{
            var skin=model.animatedRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Require(skin&&skin.sharedMesh,"missing native skeleton");
            if(maps.ContainsKey(skin.sharedMesh))return true;
            if(!entries.TryGetValue(id,out var entry))entries[id]=entry=Create(id,skin);
            var original=skin.sharedMaterials;
            var donor=original.FirstOrDefault(m=>m&&m.HasProperty("_TeamColor"));
            Require(donor,"missing team material");
            Color color=donor.GetColor("_TeamColor");
            var palette= Dress(entry,original,color.r>color.b?1:0,donor.shader,color);
            var bounds=skin.localBounds;
            skin.sharedMesh=entry.mesh;skin.sharedMaterials=palette;
            bounds.Expand(bounds.size*(entry.motion!=null||entry.binding!=null?.45f:.15f));skin.localBounds=bounds;
            DawnwatchRig.Attach(model,skin,entry.motion);
            AttachOrc(model,skin,entry.binding);
            if(id=="h0A1"){
                // Its stock appearance is a composite: four effect-prefabs
                // stand in for the hidden primary rig. Keep just the real rig.
                foreach(var fx in model.GetComponentsInChildren<PcModel>(true))
                    if(fx!=model&&fx.raw!=null&&fx.raw.StartsWith("fx_",StringComparison.Ordinal))fx.gameObject.SetActive(false);
                var facing=skin.GetComponentsInParent<Transform>(true).First(t=>t.name=="Facing");
                facing.localScale=Vector3.one*.55f;
                skin.enabled=true;
            }
            return true;
        }catch(Exception e){Report(id,e);return false;}
    }
    internal static bool Citadel(int team,ReforgedModelPack pack,GameObject target){
        const string id="Citadel";
        if(reported.Contains(id))return false;
        try{
            if(!entries.TryGetValue(id,out var entry))entries[id]=entry=Create(id,null);
            // Reuse the versioned HD shader from the same package as the actors.
            var stock=pack.Model("hcas",team);
            var donor=stock.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterials.First(m=>m&&m.HasProperty("_TeamColor"));
            var palette=Dress(entry,null,team,donor.shader,donor.GetColor("_TeamColor"));
            target.GetComponent<MeshRenderer>().sharedMaterials=palette;
            target.GetComponent<MeshFilter>().sharedMesh=entry.mesh;
            return true;
        }catch(Exception e){Report(id,e);return false;}
    }
    internal static string TakeWarning(){
        var message=Warning;Warning=null;return message;
    }
}
}

