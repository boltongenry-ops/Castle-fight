using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    ReforgedMap MapArt=>ReforgedMap.For(this);
    void DrawMapArtSettings(){MapArt.Panel=false;}
}
}
