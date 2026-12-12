using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    sealed class SideTotals {
        public float units,structures,castle,healing,spent;
        public int buildings,upgrades;
    }
    readonly SideTotals[] totals={new SideTotals(),new SideTotals()};
    void SpendGold(int owner,float cost){
        Gold[owner]-=cost;
        totals[SideOf(owner)].spent+=cost;
    }
    internal JArray FinalTotals(){
        var rows=new JArray();
        for(int side=0;side<2;side++){
            var t=totals[side];
            int kills=0;
            for(int owner=0;owner<TeamKills.Length;owner++)if(SideOf(owner)==side)kills+=TeamKills[owner];
            rows.Add(new JObject{
                ["damage"]=t.units+t.structures+t.castle,["unit_damage"]=t.units,
                ["building_damage"]=t.structures,["castle_damage"]=t.castle,
                ["healing"]=t.healing,["kills"]=kills,["spent"]=t.spent,
                ["buildings"]=t.buildings,["upgrades"]=t.upgrades
            });
        }
        return rows;
    }
}
}
