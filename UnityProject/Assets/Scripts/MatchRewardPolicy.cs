using System;
namespace CastleFight {
internal static class MatchRewardPolicy {
    internal const int MinimumSeconds=180,PerMinute=6,MaximumMinutes=30,FirstWin=100;
    internal static bool Mode(string mode)=>mode=="bot"||mode=="challenge"||mode=="pvp"||mode=="party";
    internal static string Day(DateTime utc)=>utc.ToUniversalTime().AddHours(3).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
    internal static int Amount(float seconds,int outcome,string mode){
        if(!Mode(mode)||float.IsNaN(seconds)||float.IsInfinity(seconds)||seconds<MinimumSeconds||seconds>86400||outcome< -1||outcome>1)return 0;
        bool network=mode=="pvp"||mode=="party";
        int finish=outcome==1?(network?80:50):outcome==0?(network?45:30):(network?35:20);
        return finish+Math.Min(MaximumMinutes,(int)(seconds/60))*PerMinute;
    }
}
}
