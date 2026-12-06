using UnityEngine;

namespace CastleFight {
internal sealed class AmberBannerWind : MonoBehaviour {
    Mesh mesh;
    Vector3[] rest,pose;
    Vector2[] uv;
    float nextUpdate;
    internal int ClothVertices=>rest?.Length??0;

    internal void Setup(Mesh banner){
        mesh=banner;
        rest=mesh.vertices;
        pose=new Vector3[rest.Length];
        uv=mesh.uv;
        mesh.MarkDynamic();
        var bounds=mesh.bounds;
        bounds.Expand(.84f);
        mesh.bounds=bounds;
        nextUpdate=0;
    }

    void LateUpdate(){
        float now=Time.unscaledTime;
        if(!mesh||now<nextUpdate)return;
        nextUpdate=now+1f/(Application.isMobilePlatform?20:30);
        float gust=.68f+.32f*Mathf.Sin(now*.78f);
        for(int i=0;i<rest.Length;i++){
            var source=rest[i];
            float held=1-uv[i].y;
            float phase=now*3.25f+source.x*.16f+source.z*.11f;
            float wave=Mathf.Sin(phase+uv[i].x*5.7f)*.20f+
                Mathf.Sin(phase*1.77f-uv[i].x*7.8f)*.064f;
            source.z+=wave*held*gust;
            source.x+=.077f*Mathf.Sin(phase+.9f)*held;
            source.y+=.068f*Mathf.Sin(phase+uv[i].x*4)*held*held;
            pose[i]=source;
        }
        mesh.SetVertices(pose,0,pose.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        mesh.RecalculateNormals();
    }
}
}
