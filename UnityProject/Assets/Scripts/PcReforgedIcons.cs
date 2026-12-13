using System.Collections.Generic;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    Dictionary<string,Texture2D> reforgedIcons;
    Texture2D HdIcon(Texture2D original) {
        if(original&&HdModels.Active){
            var optional=HdModels.Icon(ReforgedModelPack.IconAddress(original.name));
            return optional?optional:original;
        }
        if(!original||!options.hdTextures)return original;
        if(reforgedIcons==null){reforgedIcons=new Dictionary<string,Texture2D>();foreach(var icon in ContentResources.LoadAll<Texture2D>("ReforgedIcons"))reforgedIcons[icon.name]=icon;Debug.Log("CF_REFORGED_ICONS loaded="+reforgedIcons.Count);}
        return reforgedIcons.TryGetValue(original.name,out var replacement)?replacement:original;
    }
    Texture2D ReforgedPaintPortrait(string raw)=>HdModels.Active&&raw=="n01Y"&&MeridianHuman.DawnPortrait() is Texture2D hawk&&hawk?hawk:
        HdModels.Active?AuthoredIcon("ReforgedPortraits",raw=="e00J"?"e007":raw,"ReforgedPortrait-"):null;
    Texture2D HdActorIcon(string raw)=>HdModels.Active&&!string.IsNullOrEmpty(raw)?
        ReforgedPaintPortrait(raw)??HdModels.Icon(ReforgedModelPack.PortraitAddress(raw)):null;
}
}
