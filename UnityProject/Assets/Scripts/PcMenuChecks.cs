using System.Collections;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
// Targeted validation of the ported Godot screens: race selection, battle rules and
// the in-match aspect picker. It never depends on the Reforged/classic model set.
public sealed partial class PcGame {
    IEnumerator ExerciseMenu() {
        string folder=BattleLab.Arg("--pc-results",Path.Combine(Application.persistentDataPath,"menu-validation"));Directory.CreateDirectory(folder);
        MainMenu();aspectsOn=false;matchMode=0;botRaceChoice=-1;raceChoice=0;
        yield return Action("main.play");Check(page==Page.Setup,"the race screen opens from the main menu");
        yield return Shot(folder,"01-race-select");
        yield return Action("setup.pandaren");Check(raceChoice==14,"the gallery selects the Pandaren faction");
        yield return Action("setup.layout");Check(galleryList,"the faction list opens");
        int testedRaces=0;
        foreach(int race in AllRaceUnity){
            if(!RaceStaged(race))continue;
            yield return Action("setup."+SetupRaceKeys[race]);
            Check(raceChoice==race,"list selects "+SetupRaceKeys[race]);
            var name=new GUIContent(RaceTitle(race));
            var tag=new GUIContent(AllRaceTags[RaceOfUnity(race)]);
            Check(raceSetupTitleStyle.CalcHeight(name,RaceListHeading.width)<=RaceListHeading.height&&
                raceNameStyle.CalcHeight(name,RaceGridLabelWidth)<=RaceGridNameHeight&&
                raceTagStyle.CalcSize(tag).x<=RaceGridLabelWidth&&raceTagStyle.CalcHeight(tag,RaceGridLabelWidth)<=RaceGridTagHeight,
                "faction title and description fit: "+SetupRaceKeys[race]);
            testedRaces++;
        }
        yield return Shot(folder,"01b-race-list");
        yield return Action("setup.enemy");yield return Action("setup.enemy.15");
        raceLoreScroll=new Vector2(0,24);yield return null;
        Check(raceLoreScroll.y>0,"the opponent description scrolls");
        yield return Action("setup.army");
        Check(raceLoreScroll.y==0,"changing sides starts with the first line");
        yield return Action("setup.options");Check(councilRules,"battle summary opens the rules sheet");yield return Action("setup.mode.1");
        Check(matchMode==1&&OpponentLabel()=="Случайная раса","random mode hides the previous opponent");
        yield return Action("setup.mode.2");
        Check(matchMode==2&&OpponentLabel()==RaceTitle(raceChoice),"mirror mode shows the player's faction");
        yield return Action("setup.mode.3");yield return Action("setup.mode.0");yield return Action("setup.done");
        Check(matchMode==0&&botRaceChoice==15&&OpponentLabel()==RaceTitle(15),"manual mode restores the chosen opponent");
        yield return Action("setup.enemy");yield return Action("setup.enemy.same");yield return Action("setup.army");
        yield return Action("setup.layout");yield return Action("setup.human");
        Check(!galleryList&&raceChoice==0&&botRaceChoice==-1,"gallery restored for the human match");
        yield return Action("setup.options");yield return Action("setup.rules.1");yield return Action("setup.done");Check(aspectsOn,"battle rules enable the race aspects");
        yield return Shot(folder,"02-rules-aspects");
        yield return Action("setup.start");testHoldAuthority=true;
        Check(page==Page.Match&&aspectWaiting&&match.Aspects[0]<0&&match.Aspects[1]>=0,"the aspect picker freezes the round until the player chooses");
        yield return Shot(folder,"03-aspect-picker");
        yield return Action("aspect.choose1");
        Check(!aspectWaiting&&match.Aspects[0]==1,"the chosen aspect is applied to the round");
        RenderMatch();yield return new WaitForSecondsRealtime(.25f);
        yield return Shot(folder,"04-aspect-badge");
        yield return Action("ability.aspect.0");Check(aspectInfoOpen,"the builder passive opens the selected aspect description");
        yield return Shot(folder,"05-aspect-info");
        aspectInfoOpen=false;
        // Сетевое состояние аспектов приходит снимком Godot: choices в порядке слотов.
        int slotBefore=networkSlot;bool onlineBefore=onlineMatch;int localBefore=match.Aspects[0];
        networkSlot=0;onlineMatch=true;
        AspectOnlineApply(new JObject { ["enabled"]=true,["choices"]=new JArray(-1,1),["remaining"]=12 });
        Check(aspectWaiting&&match.Aspects[0]<0&&match.Aspects[1]==1,"a server aspect state reopens the picker for the local slot");
        AspectOnlineApply(new JObject { ["enabled"]=true,["choices"]=new JArray(0,1),["remaining"]=9 });
        Check(!aspectWaiting&&match.Aspects[0]==0&&match.Aspects[1]==1,"a server-confirmed choice closes the picker");
        networkSlot=slotBefore;onlineMatch=onlineBefore;aspectWaiting=false;aspectOnlinePending=-1;match.Aspects[0]=localBefore;
        var report=new JObject {["status"]=testFailures==0?"PASS":"FAIL",["checks"]=testChecks,["failures"]=testFailures,["build"]=Version,["raceScreen"]=true,["testedRaces"]=testedRaces,["aspectPicker"]=true,["aspectBadge"]=true};
        File.WriteAllText(Path.Combine(folder,"menu-verification.json"),report.ToString());
        Debug.Log("CF_MENU_TEST_"+(testFailures==0?"PASS":"FAIL")+" checks="+testChecks.Count);
        Application.Quit(testFailures==0?0:1);
    }
}
}