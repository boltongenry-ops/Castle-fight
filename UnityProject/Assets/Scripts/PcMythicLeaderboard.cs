using System;
using System.Collections;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleFight {
public sealed partial class PcGame {
    sealed class MythicScore {
        public int race, timeMs;
        public string token,challenge;
        public bool guest;
    }

    const string MythicLeaderboardPath="/mythic-leaderboard";
    const string MythicGuestName="cf-mythic-guest-name";
    const string MythicGuestId="cf-mythic-guest-id";
    const int MythicRowsPerPage=4;
    MythicScore pendingMythicScore;
    JArray mythicLeaderboard=new JArray();
    Texture2D mythicCrown;
    bool mythicBoardLoading,mythicScoreSending,mythicGuestPrompt;
    int mythicBoardPage,mythicPlace;
    string mythicBoardError="",mythicScoreError="",mythicNickname="";

    string MythicLeaderboardUrl(){
        if(testing)return BattleLab.Arg("--pc-mythic-board");
        var endpoint=new Uri(NetworkAccountStore.UnityEndpoint);
        return new UriBuilder(endpoint){
            Scheme="https",Port=endpoint.IsDefaultPort?-1:endpoint.Port,Path=MythicLeaderboardPath,Query=""
        }.Uri.AbsoluteUri;
    }

    void CaptureMythicScore(){
        if(!CurrentMythic||!match.ChallengeVictoryEligible||MythicLeaderboardUrl().Length==0||!GalleryBoardSupported(ActiveChallengeId))return;
        string token=NetworkAccountStore.SameService(networkSessionEndpoint,NetworkAccountStore.UnityEndpoint)?
            networkSessionToken:"";
        pendingMythicScore=new MythicScore{challenge=(string)activeChallenge["id"],race=matchRace,timeMs=Mathf.Max(1000,Mathf.RoundToInt(match.Elapsed*1000)),token=token,guest=networkGuest};
        mythicPlace=0;mythicScoreError="";
        mythicNickname=networkGuest&&!string.IsNullOrEmpty(token)?rememberedAccountName:testing?"":PlayerPrefs.GetString(MythicGuestName,"");
        AccountHub.mythicComment="";
        mythicGuestPrompt=true;
    }

    static JObject MythicReply(UnityWebRequest request){
        try{return JObject.Parse(request.downloadHandler.text);}
        catch(Newtonsoft.Json.JsonException){return null;}
    }

    string selectedMythicId=HumanMatch.WinterTrial;
    int mythicRequestGeneration;
    void SelectMythicTrial(string id){
        if(selectedMythicId==id)return;
        selectedMythicId=id;
        if(HumanMatch.IsExpertTrial(id))lastExpertId=id;else lastEpochalId=id;
        mythicRequestGeneration++;
        mythicBoardLoading=false;
        mythicLeaderboard=new JArray();
        mythicBoardError="";
        mythicBoardPage=mythicPlace=0;
        StartCoroutine(LoadMythicLeaderboard());
    }

    IEnumerator LoadMythicLeaderboard(){
        if(mythicBoardLoading||!GalleryBoardSupported(selectedMythicId))yield break;
        string url=MythicLeaderboardUrl();
        if(string.IsNullOrEmpty(url))yield break;
        mythicBoardLoading=true;mythicBoardError="";
        // GET is anonymous. A previous placement belongs only to its POST
        // snapshot, never to a later top 30 with a similar nickname or time.
        mythicPlace=mythicBoardPage=0;mythicLeaderboard=new JArray();
        int generation=mythicRequestGeneration;
        using(var request=UnityWebRequest.Get(url+"?challenge="+Uri.EscapeDataString(selectedMythicId))){
            request.timeout=10;
            yield return request.SendWebRequest();
            if(generation!=mythicRequestGeneration)yield break;
            var reply=MythicReply(request);
            if(request.result==UnityWebRequest.Result.Success&&(string)reply?["challenge"]==selectedMythicId&&reply?["entries"] is JArray entries)
                mythicLeaderboard=GalleryEntries(entries);
            else mythicBoardError="Таблица временно недоступна";
        }
        mythicBoardLoading=false;
    }

    IEnumerator SendMythicScore(MythicScore score){
        if(mythicScoreSending||score==null)yield break;
        string poster=AccountHub.owner;
        string url=MythicLeaderboardUrl();
        if(string.IsNullOrEmpty(url))yield break;
        mythicScoreError="";
        JObject payload=new JObject{["challenge"]=score.challenge,["race"]=score.race,["time_ms"]=score.timeMs};
        string note=AccountHub.mythicComment.Trim();
        if(note.Any(c=>char.IsControl(c)||c=='<'||c=='>')){
            mythicScoreError="Сообщение должно быть одной строкой без угловых скобок.";
            yield break;
        }
        payload["comment"]=note;
        if(score.challenge==HumanMatch.WinterTrial)payload["rules_revision"]=HumanMatch.WinterRulesRevision;
        if(!string.IsNullOrEmpty(score.token))payload["token"]=score.token;
        if(string.IsNullOrEmpty(score.token)||score.guest){
            string name=string.Join(" ",mythicNickname.Trim().Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
            if(name.Length<2||name.Length>24||name.Any(c=>char.IsControl(c)||c=='<'||c=='>')){
                mythicScoreError="Введите ник длиной от 2 до 24 символов.";
                yield break;
            }
            mythicNickname=name;
            string guest=testing?"":PlayerPrefs.GetString(MythicGuestId,"");
            if(!Guid.TryParseExact(guest,"N",out _))guest=Guid.NewGuid().ToString("N");
            if(!testing){
                PlayerPrefs.SetString(MythicGuestId,guest);
                PlayerPrefs.SetString(MythicGuestName,name);
                PlayerPrefs.Save();
            }
            if(string.IsNullOrEmpty(score.token))payload["guest"]=guest;
            payload["nickname"]=name;
            CloseAccountKeyboard();
        }
        CloseAccountKeyboard();
        mythicScoreSending=true;
        using(var request=new UnityWebRequest(url,"POST")){
            request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload.ToString(Newtonsoft.Json.Formatting.None)));
            request.downloadHandler=new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type","application/json");
            request.timeout=10;
            yield return request.SendWebRequest();
            var reply=MythicReply(request);
            if(request.result==UnityWebRequest.Result.Success&&(bool?)reply?["ok"]==true&&(string)reply["challenge"]==score.challenge&&reply["entries"] is JArray entries){
                if(selectedMythicId==score.challenge&&pendingMythicScore==score){
                    mythicRequestGeneration++;mythicBoardLoading=false;mythicBoardPage=0;
                    mythicLeaderboard=GalleryEntries(entries);mythicBoardError="";
                    galleryOwner=poster;galleryPostAt=Time.realtimeSinceStartup;
                }
                if(pendingMythicScore==score){
                    mythicPlace=selectedMythicId==score.challenge?((int?)reply["place"]??0):0;
                    pendingMythicScore=null;
                    mythicGuestPrompt=false;
                }
            }else if(pendingMythicScore==score){
                var error=(string)reply?["error"];
                if(error=="session_expired"){
                    score.token="";
                    mythicScoreError="Сессия истекла. Для этой записи можно ввести гостевой ник.";
                    mythicGuestPrompt=page==Page.Result;
                }else if(error=="outdated_winter_rules"){
                    mythicScoreError="Обновите игру и пройдите испытание заново, чтобы записать результат.";
                }else{
                    mythicScoreError=error=="invalid_nickname"?"Проверьте ник и повторите запись.":
                        error=="invalid_comment"?"Проверьте сообщение. Допустимо до 120 символов.":"Сервер не ответил. Повторите запись.";
                }
            }
        }
        mythicScoreSending=false;
    }

    void SubmitPendingMythicScore(){
        if(pendingMythicScore==null||mythicScoreSending)return;
        mythicGuestPrompt=true;
    }

    static string MythicTime(int milliseconds){
        var time=TimeSpan.FromMilliseconds(milliseconds);
        return ((int)time.TotalMinutes)+":"+time.Seconds.ToString("00")+"."+time.Milliseconds.ToString("000");
    }

    void DrawMythicStandingPrompt(){
        Fill(new Rect(0,0,1280,720),new Color(0,0,0,.78f));
        AtlasSurface(new Rect(318,146,644,428),true);
        Text(350,168,580,47,"Запись в таблицу лидеров",atlasTitle);
        Text(350,224,580,35,RaceTitle(pendingMythicScore.race)+" · "+MythicTime(pendingMythicScore.timeMs),label);
        if(string.IsNullOrEmpty(pendingMythicScore.token)||pendingMythicScore.guest)
            mythicNickname=AccountText("mythic.nickname",new Rect(350,271,580,43),mythicNickname,24,false,"Ник для таблицы");
        else Text(350,270,580,50,FitAtlasLabel(rememberedAccountName,574,label),label);
        Text(350,313,580,24,"Сообщение (по желанию)",small);
        AccountHub.mythicComment=AccountText("mythic.comment",new Rect(350,338,580,48),AccountHub.mythicComment,120,false,"Сообщение");
        Text(350,391,580,30,"В таблице видно сообщение к вашему лучшему результату.",small);
        if(mythicScoreError.Length>0)
            Text(350,425,580,39,mythicScoreError,new GUIStyle(small){wordWrap=true});
        bool enabled=GUI.enabled;GUI.enabled=enabled&&!mythicScoreSending;
        if(LobbyButton("mythic.score.save",new Rect(660,476,250,57),mythicScoreSending?"Сохраняем…":"Записать"))StartCoroutine(SendMythicScore(pendingMythicScore));
        if(LobbyButton("mythic.score.later",new Rect(370,476,235,57),"Позже")){
            mythicGuestPrompt=false;
            CloseAccountKeyboard();
        }
        GUI.enabled=enabled;
    }

    bool expertTab;
    string lastEpochalId=HumanMatch.WinterTrial,lastExpertId=HumanMatch.ExpertId(HumanMatch.WinterTrial);

    void OpenMythicTab(bool expert){
        mythicTab=true;expertTab=expert;mythicSelection=null;progressionScroll=Vector2.zero;mythicBoardPage=0;
        string id=expert?lastExpertId:lastEpochalId;
        if(selectedMythicId!=id)SelectMythicTrial(id);
        else if(GalleryOwnPlace<=0||Time.realtimeSinceStartup-galleryPostAt>120)StartCoroutine(LoadMythicLeaderboard());
    }

    static Texture2D MakeMythicCrown(){
        const int width=48,height=40;
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false){name="Mythic first place crown",
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        var pixels=new Color32[width*height];
        var peaks=new[]{.70f,.41f,.92f,.41f,.70f};
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            float u=(x+.5f)/width,v=(y+.5f)/height;
            float span=Mathf.InverseLerp(.09f,.91f,u)*4;
            int segment=Mathf.Min(3,Mathf.FloorToInt(span));
            float crest=Mathf.Lerp(peaks[segment],peaks[segment+1],span-segment);
            float left=Mathf.Lerp(.20f,.05f,Mathf.InverseLerp(.18f,.70f,v));
            if(v<.14f||v>crest||u<left||u>1-left)continue;
            float light=Mathf.InverseLerp(.14f,.9f,v);
            var gold=Color.Lerp(new Color(.69f,.35f,.06f),new Color(1,.88f,.45f),light);
            if(v>=.21f&&v<.29f)gold=new Color(.97f,.68f,.17f);
            if(Mathf.Abs(u-.5f)*1.4f+Mathf.Abs(v-.40f)<.070f)gold=new Color(1,.92f,.62f);
            pixels[y*width+x]=gold;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        return texture;
    }
}
}
