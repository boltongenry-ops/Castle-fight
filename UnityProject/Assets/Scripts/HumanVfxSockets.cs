using System;
using UnityEngine;

namespace CastleFight {
internal static class HumanVfxSockets {
    internal static bool Hammer(Transform rig,out Transform bone,out Vector3 offset) {
        bone=Find(rig,"Hammer");
        // Measured at the head of the original Classic hammer, in the skinned bone's coordinates.
        offset=new Vector3(-.96f,0,0);
        if(bone)return true;
        bone=Find(rig,"weapon_bind_jnt");
        // The Reforged weapon reference is at its pivot, so use the head instead of the grip.
        offset=new Vector3(-.72f,-.13f,.24f);
        return bone;
    }
    internal static Transform Find(Transform root,string name) {
        if(!root)return null;
        if(string.Equals(root.name,name,StringComparison.OrdinalIgnoreCase))return root;
        for(int i=0;i<root.childCount;i++) {
            var result=Find(root.GetChild(i),name);
            if(result)return result;
        }
        return null;
    }
}
}
