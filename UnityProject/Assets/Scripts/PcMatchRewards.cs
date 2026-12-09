using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    string matchRewardId="",matchRewardOwner="",matchRewardMode="bot",matchRewardMessage="";
    bool matchRewardSettled;int matchRewardAmount=-1;float matchRewardRetry;
    string pendingRewardOwner;JObject pendingRewards;
    void BeginMatchReward(){
        matchRewardId=Guid.NewGuid().ToString("N");matchRewardOwner=CloudProgression?AccountHub.owner:"";
        matchRewardSettled=false;matchRewardAmount=-1;matchRewardMessage="";
    }
    void SettleMatchReward(string serverId=null){
        if(Sandbox)return;
        if(match==null||!match.Finished||matchRewardSettled||SpectatorSceneReady)return;
        matchRewardSettled=true;
        matchRewardMode=onlineMatch?DuoBattle?"party":"pvp":activeChallenge!=null?"challenge":"bot";
        int outcome=match.Winner==0?1:match.Winner<0?0:-1;
        int amount=MatchRewardPolicy.Amount(match.Elapsed,outcome,matchRewardMode);
        if(amount==0){matchRewardAmount=0;matchRewardMessage="Жетоны выдаются за завершённые бои от 3 минут.";return;}
        if(onlineMatch){
            matchRewardId=serverId??"";
            matchRewardMessage="Сервер зачисляет жетоны…";
            if(CloudProgression)StartCoroutine(RefreshMatchReward());
            return;
        }
        if(matchRewardOwner!=""){
            var pending=PendingMatchRewards(matchRewardOwner);
            pending[matchRewardId]=new JObject{["type"]="profile_solo_result",["result"]=matchRewardId,
                ["won"]=outcome==1,["outcome"]=outcome,["duration"]=Mathf.FloorToInt(match.Elapsed),["mode"]=matchRewardMode};
            SaveMatchRewards(matchRewardOwner);matchRewardRetry=0;matchRewardMessage="Сохраняем награду в аккаунте…";
        }else try{matchRewardAmount=progression.RewardMatch(matchRewardId,match.Elapsed,outcome,matchRewardMode,DateTime.UtcNow);}
        catch(System.IO.IOException){matchRewardSettled=false;matchRewardMessage="Не удалось сохранить награду.";}
    }
    JObject PendingMatchRewards(string owner){
        if(pendingRewardOwner==owner&&pendingRewards!=null)return pendingRewards;
        pendingRewardOwner=owner;
        string saved=testing||string.IsNullOrEmpty(owner)?"":PlayerPrefs.GetString("cf-pending-match-rewards-"+owner,"");
        try{pendingRewards=string.IsNullOrEmpty(saved)?new JObject():JObject.Parse(saved);}
        catch(Newtonsoft.Json.JsonException){pendingRewards=new JObject();}
        return pendingRewards;
    }
    void SaveMatchRewards(string owner){
        if(testing||string.IsNullOrEmpty(owner))return;
        string key="cf-pending-match-rewards-"+owner;
        if(pendingRewards.HasValues)PlayerPrefs.SetString(key,pendingRewards.ToString(Newtonsoft.Json.Formatting.None));
        else PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
    }
    JObject NextMatchReward(){
        if(!CloudProgression||Time.realtimeSinceStartup<matchRewardRetry)return null;
        foreach(var property in PendingMatchRewards(AccountHub.owner).Properties()){
            matchRewardRetry=Time.realtimeSinceStartup+12;
            return property.Value.DeepClone() as JObject;
        }
        return null;
    }
    void ReceiveMatchReward(JObject operation,JObject packet){
        if((string)operation?["type"]!="profile_solo_result")return;
        string id=(string)operation["result"];
        if((bool?)packet["ok"]==true){
            var pending=PendingMatchRewards(AccountHub.owner);pending.Remove(id);SaveMatchRewards(AccountHub.owner);matchRewardRetry=0;
            if(id==matchRewardId){matchRewardAmount=(int?)packet["receipt"]?["amount"]??(int?)packet["awarded"]??0;matchRewardMessage="";}
        }else matchRewardRetry=Time.realtimeSinceStartup+15;
    }
    IEnumerator RefreshMatchReward(){
        string id=matchRewardId,owner=AccountHub.owner;
        for(int i=0;i<8;i++){
            yield return new WaitForSecondsRealtime(1.5f);
            if(!CloudProgression||matchRewardId==""||matchRewardId!=id||AccountHub.owner!=owner||matchRewardAmount>=0)yield break;
            var receipt=networkProfile?["last_match_reward"];
            if((string)receipt?["id"]==matchRewardId){matchRewardAmount=(int?)receipt["amount"]??0;yield break;}
            if(AccountHub.operation==null&&AccountHub.changes.Count==0&&!profilePending)
                QueueAccountChange(new JObject{["type"]="profile_refresh"});
        }
        matchRewardMessage="Награда сохраняется на сервере. Баланс обновится при подключении.";
    }
    void DrawMatchReward(Rect rect){
        if(!matchRewardSettled)return;
        if(matchRewardAmount<0&&(string)networkProfile?["last_match_reward"]?["id"]==matchRewardId)
            matchRewardAmount=(int?)networkProfile["last_match_reward"]["amount"]??0;
        string text=matchRewardAmount>0?"+"+matchRewardAmount+" жетонов за бой":matchRewardMessage;
        Text(rect.x,rect.y,rect.width,rect.height,text,new GUIStyle(small){alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={textColor=AtlasIvory}});
    }
}
}
