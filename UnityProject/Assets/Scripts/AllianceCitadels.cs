using System;
using System.Collections;
using System.IO;
using GLTFast;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace CastleFight {
internal sealed class AllianceCitadels {
    readonly Side[] sides={new Side(),new Side()};
    GltfImport importer;
    Mesh mesh;
    internal bool Ready=>mesh;

    sealed class Side {
        public GameObject model;
        public Material material;
        public Texture2D atlas;
        public Renderer[] originals;
        public int race=-1;public bool meridian;
    }

    static byte[] Read(string name,string extension){
        var resource=Resources.Load<TextAsset>("AllianceCitadels/"+name);
        if(resource){
            var bytes=resource.bytes;
            Resources.UnloadAsset(resource);
            return bytes;
        }
        if(Application.isMobilePlatform)return null;
        string path=MobileContent.Media("Frontend/AllianceCitadels/"+name+extension);
        return File.Exists(path)?File.ReadAllBytes(path):null;
    }

    internal IEnumerator Load(GameObject[] anchors,NativeMapTerrain terrain){
        if(Ready)yield break;
        var bytes=Read("Citadel",".glb");
        if(bytes==null)yield break;
        var pending=new GltfImport();
        var task=pending.LoadGltfBinary(bytes,importSettings:new ImportSettings{AnimationMethod=AnimationMethod.None});
        while(!task.IsCompleted)yield return null;
        if(task.IsFaulted||task.IsCanceled||!task.Result){
            pending.Dispose();
            Debug.LogWarning("CF_CITADEL_MESH_FAILED");
            yield break;
        }
        var meshes=pending.GetMeshes();
        if(meshes==null||meshes.Length!=1||!meshes[0]){
            pending.Dispose();
            yield break;
        }
        var shader=Shader.Find("CastleFight/NativeMapProp");
        if(!shader){
            pending.Dispose();
            yield break;
        }
        importer=pending;
        mesh=meshes[0];
        for(int team=0;team<sides.Length;team++){
            var side=sides[team];
            var anchor=anchors[team].transform;
            side.originals=Array.FindAll(anchor.GetComponentsInChildren<Renderer>(true),
                r=>r.enabled&&(r is MeshRenderer||r is SkinnedMeshRenderer)&&
                    !r.name.StartsWith("Team ",StringComparison.Ordinal));
            var model=new GameObject("Faction citadel");
            model.SetActive(false);
            model.transform.SetParent(anchor,false);
            var center=terrain.Position(team==0?-5120:5120,64);
            var bounds=mesh.bounds;
            var scale=Vector3.one*(16.4f/Mathf.Max(bounds.size.x,bounds.size.z));
            var forward=Quaternion.Euler(0,team==0?90:-90,0);
            var foot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            model.transform.SetPositionAndRotation(center-forward*Vector3.Scale(scale,foot),forward);
            model.transform.localScale=scale;
            model.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=model.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            side.material=new Material(shader){name="Faction citadel"};
            // The atlas is opaque and already supplies the masonry, metal and cloth.
            side.material.SetFloat("_Unlit",.16f);
            renderer.sharedMaterial=side.material;
            side.model=model;
        }
        Debug.Log("CF_CITADEL_GEOMETRY_READY "+mesh.vertexCount);
    }

    internal bool Apply(int team,int race,ReforgedModelPack hd=null){
        var side=sides[team];
        if(!side.model)return false;
        bool human=race==0&&hd!=null&&hd.Active;
        if(human&&(side.meridian||MeridianHuman.Citadel(team,hd,side.model))){
            if(!side.meridian){
                side.meridian=true;
                side.model.SetActive(true);
                foreach(var old in side.originals)if(old)old.enabled=false;
            }
            return true;
        }
        if(side.meridian){
            side.model.GetComponent<MeshFilter>().sharedMesh=mesh;
            side.model.GetComponent<MeshRenderer>().sharedMaterial=side.material;
            side.meridian=false;
        }
        if(side.race!=race||!side.atlas){
            string name=CastleThemes.RaceName(race);
            var bytes=Read(name,".jpg");
            if(bytes==null)return false;
            var atlas=new Texture2D(2,2,TextureFormat.RGB24,true){
                name="Citadel "+name,wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear,anisoLevel=2
            };
            if(!ImageConversion.LoadImage(atlas,bytes,true)){
                Object.Destroy(atlas);
                return false;
            }
            if(side.atlas)Object.Destroy(side.atlas);
            side.atlas=atlas;
            side.material.mainTexture=atlas;
            side.race=race;
            side.model.SetActive(true);
            foreach(var old in side.originals)if(old)old.enabled=false;
        }
        return true;
    }

    internal void Clear(){
        foreach(var side in sides){
            if(side.model){side.model.SetActive(false);Object.Destroy(side.model);}
            if(side.atlas)Object.Destroy(side.atlas);
            if(side.material)Object.Destroy(side.material);
            if(side.originals!=null)foreach(var old in side.originals)if(old)old.enabled=true;
            side.model=null;side.atlas=null;side.material=null;
            side.originals=null;side.race=-1;side.meridian=false;
        }
        importer?.Dispose();
        importer=null;
        mesh=null;
    }
}
}
