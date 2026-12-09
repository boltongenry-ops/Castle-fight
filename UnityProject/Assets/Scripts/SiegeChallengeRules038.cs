using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    const string ExpertPrefix="expert_";
    internal static string ExpertId(string id)=>ExpertPrefix+id;
    internal static bool IsExpertTrial(string id)=>id?.StartsWith(ExpertPrefix,System.StringComparison.Ordinal)==true;
    internal static string EpochalFamily(string id)=>IsExpertTrial(id)?id.Substring(ExpertPrefix.Length):id;
    internal static bool IsEpochalTrial(string id)=>EpochalFamily(id) is WinterTrial or ChoirTrial or HordeTrial or ProtocolTrial or AbyssTrial or QuackTrial or ChaosSealTrial or EluneTrial or AshenTrial;
    internal static bool KeepsLegacyEpochalBalance(string id)=>IsEpochalTrial(id)&&!IsExpertTrial(id)&&EpochalFamily(id)!=ChaosSealTrial&&EpochalFamily(id)!=EluneTrial&&EpochalFamily(id)!=AshenTrial;
    internal bool ExpertTrial=>IsExpertTrial((string)ChallengeRules?["id"]);
    string ChallengeFamily=>EpochalFamily((string)ChallengeRules?["id"]);

    public float CastleHealthLimit(int team){
        team=SideOf(team);
        if(team==1&&ChoirTomb)return ChoirTombHealth*BossScale;
        if(ChallengeRules==null)return CastleMax;
        float shared=F(ChallengeRules,"castle_hp",CastleMax);
        return Mathf.Max(1,F(ChallengeRules,team==0?"player_castle_hp":"opponent_castle_hp",shared))*(team==1?BossScale:1);
    }

    public float BossScale=>OwnerCount switch{3=>2.5f,4=>4f,_=>1f};
    float BossDamageScale(Unit source)=>BossScale>1&&source!=null&&
        (source==WinterBoss||source==ExpertFinalBoss||IsHordeWarchief(source)||ChaosSealDemon(source)||AshenBossImmune(source)||
         Lines[source.kind].unit==YurneroRaw&&source.summoned||QuackDownpour&&Lines[source.kind].unit=="pU13")?BossScale:1;

    public float NaturalCastleRecovery=>(bool?)ChallengeRules?["no_castle_regen"]==true?0:CastleRegen;
    public bool ChallengeBuilderRepairAllowed(int team)=>team==1?!LastProtocol&&!ChoirTomb:(bool?)ChallengeRules?["no_builder_repair"]!=true;
    public float ChallengeSurvivalTime=>F(ChallengeRules,"survive_seconds");

    public void BeginChallengeRules(JObject rules){
        ChallengeRules=(JObject)rules.DeepClone();
        int commonWood=(int?)ChallengeRules["start_wood"]??Wood[0];
        for(int team=0;team<OwnerCount;team++){
            string startFraction=team==0?"player_castle_start_fraction":"opponent_castle_start_fraction";
            if(team<2)CastleHp[team]=Mathf.Max(1,CastleHealthLimit(team)*Mathf.Clamp01(F(ChallengeRules,startFraction,1)));
            Wood[team]=Mathf.Max(0,team==1?((int?)ChallengeRules["opponent_start_wood"]??commonWood):commonWood);
            if(!ChallengeRescueAllowed)RescueCharges[team]=0;
        }
        if(IsEpochalTrial(ChallengeFamily)){
            for(int owner=0;owner<OwnerCount;owner++)Gold[owner]=500;
        }else Gold[1]=Mathf.Max(0,F(ChallengeRules,"opponent_start_gold",Gold[1]));
        PrepareEternalWinter();BeginChoir();BeginCursedHorde();BeginLastProtocol();BeginAbyssTrial();BeginQuackTrial();BeginChaosSeal();BeginElune();BeginAshenJudgment();
    }

    public float RestoreCastleHealth(int team,float amount){
        team=SideOf(team);
        if(amount<=0||CastleHp[team]<=0||team==1&&(WinterCastleFrozen||ChoirTomb||ChaosSealLocked||EluneCastleLocked||EluneSplitPending||AshenCastleLocked))return 0;
        float before=CastleHp[team];
        CastleHp[team]=Mathf.Min(CastleHealthLimit(team),before+amount);
        return Mathf.Max(0,CastleHp[team]-before);
    }

    bool ChallengeFinalConditions(){
        float requiredHealth=F(ChallengeRules,"min_castle_fraction");
        if(requiredHealth>0&&CastleHp[0]<CastleHealthLimit(0)*requiredHealth)return false;
        float upgrades=F(ChallengeRules,"min_upgraded_buildings");
        if(upgrades>0&&ChallengeUpgradedBuildings<upgrades)return false;
        float families=F(ChallengeRules,"min_distinct_producers");
        return families<=0||ChallengeProducerFamilies>=families;
    }

    void ResolveChallengeClock(float dt){
        if(ChallengeRules==null||Finished)return;
        TickEternalWinter();TickWinterQueenStorm();TickChoir();TickCursedHorde();TickLastProtocol(dt);TickAbyssTide();TickQuackTrial();TickChaosSeal();TickElune(dt);TickAshenJudgment(dt);
        float survive=ChallengeSurvivalTime;
        if(survive>0&&Elapsed>=survive){
            Winner=ChallengeFinalConditions()?0:1;
            return;
        }
        if(Elapsed>F(ChallengeRules,"max_seconds",float.MaxValue))Surrender(0);
    }
}
}
