using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    PcRacePack orcPack,nagaPack,naturePack,chaosPack,northernPack,mechPack,undeadPack,corruptedPack,elementalPack,nightPack;int raceChoice,matchRace,botRaceChoice=-1,matchBotRace;
    PcRacePack pepePack {get=>PepeContent.For(this).race;set=>PepeContent.For(this).race=value;}
    readonly Dictionary<string,int>[] raceIndices=Enumerable.Range(0,MobileContent.RaceResources.Length).Select(_=>new Dictionary<string,int>()).ToArray();
    PcRacePack Pack(int race)=>race==1?orcPack:race==2?nagaPack:race==3?naturePack:race==4?chaosPack:race==5?northernPack:race==6?mechPack:race==7?undeadPack:race==8?corruptedPack:race==9?elementalPack:race==10?nightPack:race==11?elvenPack:race==12?ultimatePack:race==13?nerubianPack:race==14?pandarenPack:race==15?centaurPack:race==PepeContent.Race?pepePack:null;
    bool LocalLegion=>BlackHandArt.LegionReady;
    string RaceCatalog(int race){
        if(race==BlackHand.Race)return BlackHand.Catalog(catalog.text,legion:true).ToString();
        if(race==PepeContent.Race)return PepeContent.Load<TextAsset>("pc-pepe").text;
        if(race==0)return StructureCatalog(0,catalog.text);
        var pack=Pack(race);
        var asset=MobileContent.Active?ContentResources.Load<TextAsset>("MobileCatalogs/"+race):
            pack?pack.catalog:desktopMenuBuilders?desktopMenuBuilders.LoadAsset<TextAsset>("catalogs/"+race):null;
        if(!asset&&!MobileContent.Active)asset=Resources.Load<TextAsset>("pc-"+DesktopRaceCatalogs[race]);
        if(!asset)throw new InvalidOperationException("Missing race catalog "+race);
        return StructureCatalog(race,asset.text);
    }
    void PrepareRaceIndices(){for(int race=0;race<raceIndices.Length;race++){raceIndices[race].Clear();if(!RaceStaged(race)||race!=0&&race!=BlackHand.Race&&!Pack(race)&&!MobileContent.Active)continue;var j=JObject.Parse(RaceCatalog(race));int i=0;foreach(var line in (JArray)j["lines"])raceIndices[race][(string)line["building"]]=i++;}}
    GameObject RaceModel(int team,int kind,bool building){if(!building&&match.Lines[kind].building==HumanMatch.EluneQueenLine)return CatalogModel(10,HumanMatch.SideOf(team),raceIndices[10]["h03E"],"h03E",false);if(!building&&match.Lines[kind].building==HumanMatch.AshenHydraLine)return BlackHandArt.Fighter(8,HumanMatch.SideOf(team),LocalLegion);if(!building&&match.Lines[kind].building==HumanMatch.AshenMarshalLine)return BlackHandArt.Fighter(2,HumanMatch.SideOf(team),LocalLegion);if(!building&&match.Lines[kind].unit is HumanMatch.YurneroRaw or HumanMatch.HydraRaw)return ExpertBossModel(team,match.Lines[kind].unit);if(!building&&match.Lines[kind].unit==HumanMatch.WinterQueenRaw)return WinterRoyalModel(team);if(!building&&greatQuackTemplate&&match.Lines[kind].unit=="pU13")return greatQuackTemplate;int race=BattleOwnerRace(team);string key=match.Lines[kind].building;if(sandboxOpen)race=SandboxModelRace(race,key);if(!raceIndices[race].ContainsKey(key)){int other=team==0?matchBotRace:matchRace;if(raceIndices[other].ContainsKey(key))race=other;}return raceIndices[race].TryGetValue(key,out int index)?CatalogModel(race,HumanMatch.SideOf(team),index,key,building):null;}
    GameObject RaceBuilder(int owner){int race=BattleOwnerRace(owner),team=HumanMatch.SideOf(owner);var outfit=WardrobeBuilder(race,owner);if(outfit)return outfit;if(race==BlackHand.Race)return BlackHandArt.Builder(builderModels[team],team);if(race==NerubRace&&NerubWeaver() is GameObject weaver&&weaver)return weaver;var pack=Pack(race);return OptionalModel(pack?pack.builders[team]:builderModels[team],team);}
    GameObject OptionalModel(GameObject classic,int team,bool building=false,string catalogId=null){
        if(!classic)return classic;
        var source=classic.GetComponent<PcModel>();
        if(!building&&source&&PandarenArt.Model(source.raw) is GameObject panda&&panda)return panda;
        if(!HdModels.Active)return classic;
        // The published elder druid asset contains only the cloak. Both ranks
        // can safely share the complete HD druid rig and animation set.
        string raw=building&&catalogId!=null?catalogId:source&&source.raw=="e00J"?"e007":source?source.raw:null;
        var upgraded=HdModels.Model(raw,team);
        if(!upgraded&&MeridianHuman.Supports(raw))MeridianHuman.Report(raw,new InvalidOperationException("Reforged prefab unavailable"));
        return upgraded?upgraded:classic;
    }
    string BotRaceName=>RaceTitle(matchBotRace);
    bool OrcsInMatch=>match!=null&&matchRace==1;
    string RaceName=>RaceTitle(matchRace);
    string RaceEnglish=>matchRace==BlackHand.Race?"Black Hand":matchRace==PepeContent.Race?"Pepe Brotherhood":matchRace==15?"Centaur Khanates":matchRace==12?"Ultimate Builder":matchRace==13?"Nerubian Swarm":matchRace==14?"Pandaren Order":matchRace==1?"Orcish Horde":matchRace==2?"Naga Faction":matchRace==3?"Nature Force":matchRace==4?"Chaos Legions":matchRace==5?"Northern Realms":matchRace==11?"Elven Union":matchRace==10?"Night Elfs":matchRace==9?"Elementals' Universe":matchRace==8?"Corrupted Conglomerate":matchRace==7?"Undead Forces":matchRace==6?"Mech Coalition":"Human Alliance";
    string BuilderRaw=>matchRace==PepeContent.Race?"pBld":matchRace==15?"cBld":matchRace==12?"h075":matchRace==13?"hUAv":matchRace==14?"hPBu":matchRace==1?"h019":matchRace==2?"h00E":matchRace==3?"h01A":matchRace==4?"h00O":matchRace==5?"h017":matchRace==11?"h00P":matchRace==10?"h089":matchRace==9?"h051":matchRace==8?"u006":matchRace==7?"h018":matchRace==6?"h06P":"h00C";
    Texture2D[] BuildingIcons=>Pack(matchRace)?Pack(matchRace).buildingIcons:buildingIcons;
    Texture2D CommandIcon(int index){
        if(index==0&&BattleBuilderSuite() is WardrobeCatalog.BuilderSuite suite){
            var outfit=OutfitTexture(suite.Key+"-portrait-icon",false);
            if(outfit)return outfit;
        }
        if(index==0&&matchRace==NerubRace&&NerubWeaver()&&NerubIcon("Portrait-Weaver") is Texture2D weaver&&weaver)
            return weaver;
        if(index==0 && matchRace==BlackHand.Race && BlackHandUi.BuilderIcon())return BlackHandUi.BuilderIcon();
        var pack=Pack(matchRace);
        var original=pack&&index==0?pack.builderIcon:pack&&index==6?pack.buildIcon:commandIcons[index];
        if(HdArt040&&index==0&&BuilderRaw=="h051"){
            var elemental=HdModels.Icon(ReforgedModelPack.IconAddress("ElementalBuilder"));
            if(elemental)return elemental;
        }
        var icon=HdIcon(original);
        if(HdArt040&&index==0&&icon!=original)return icon;
        var portrait=index==0?HdActorIcon(BuilderRaw):null;
        if(portrait)return portrait;
        return icon;
    }
}
}
