using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
namespace CastleFight {
public sealed partial class PcGame {
    TouchScreenKeyboard accountKeyboard;string accountKeyboardId,accountBefore;
    string AccountText(string id,Rect rect,string value,int limit,bool password,string placeholder){
        if(!Application.isMobilePlatform){GUI.SetNextControlName(id);return password?GUI.PasswordField(rect,value,'●',limit,menuInput):GUI.TextField(rect,value,limit,menuInput);}
        if(accountKeyboardId==id&&accountKeyboard!=null){value=accountKeyboard.text??"";if(accountKeyboard.status!=TouchScreenKeyboard.Status.Visible){accountKeyboard=null;accountKeyboardId=null;}}
        string shown=value.Length==0?placeholder:password?new string('●',value.Length):value;
        if(GUI.Button(rect,shown,menuInput)){if(accountKeyboard!=null)accountKeyboard.active=false;accountBefore=value;accountKeyboardId=id;TouchScreenKeyboard.hideInput=false;accountKeyboard=TouchScreenKeyboard.Open(value,TouchScreenKeyboardType.Default,false,false,password,false,placeholder,limit);}
        return value;
    }
    void CloseAccountKeyboard(){if(accountKeyboard!=null)accountKeyboard.active=false;accountKeyboard=null;accountKeyboardId=null;}
    readonly Dictionary<string,AudioClip> memeAudio=new Dictionary<string,AudioClip>();readonly HashSet<string> memeAudioLoading=new HashSet<string>();int memeSoundSerial;
    IEnumerator PlayMemeAudio(string key){
        int serial=++memeSoundSerial;
        if(memeAudioLoading.Contains(key)){while(memeAudioLoading.Contains(key))yield return null;}
        if(!memeAudio.TryGetValue(key,out var clip)||!clip){
            memeAudioLoading.Add(key);string relative="Frontend/MemeAudio/"+key+".mp3";
            if(MobileContent.Active)yield return MobileContent.Current.EnsureMedia(relative,false);
            string path=MobileContent.Media(relative);
            if(File.Exists(path))using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.MPEG)){yield return request.SendWebRequest();if(request.result==UnityWebRequest.Result.Success){clip=DownloadHandlerAudioClip.GetContent(request);clip.name="Meme voice · "+key;memeAudio[key]=clip;}}
            memeAudioLoading.Remove(key);
        }
        if(serial!=memeSoundSerial||!clip)yield break;
        if(!stickerAudio){stickerAudio=gameObject.AddComponent<AudioSource>();stickerAudio.playOnAwake=false;stickerAudio.spatialBlend=0;}stickerAudio.Stop();stickerAudio.volume=.75f;stickerAudio.clip=clip;stickerAudio.Play();Debug.Log("CF_MEME_AUDIO_PLAY key="+key+" seconds="+clip.length);
    }
    bool showResourceDownloads;long resourceRemaining;float resourceNextRefresh;
    void DrawResourceDownloads(){
        HallHeading("Загрузки");
        if(CouncilLink("resources.close",new Rect(26,9,242,67),"←  К настройкам"))showResourceDownloads=false;
        HallArt(new Rect(94,143,1088,188),1,new Color(.018f,.033f,.06f,.56f));
        CouncilText(new Rect(94,348,1088,86),"Расы, оформление карты и озвучку можно скачать заранее. После обрыва загрузка продолжится с места остановки.",20,HallIce,false,true,HallLeft);
        var loader=MobileContent.Current;
        if(!loader){
            CouncilText(new Rect(94,463,1088,86),"Загрузка пакетов доступна на мобильном устройстве.",23,HallIvory,false,true,HallLeft);
            return;
        }
        long total=loader.TotalContentBytes;
        if(Time.unscaledTime>=resourceNextRefresh){
            resourceRemaining=loader.RemainingContentBytes;resourceNextRefresh=Time.unscaledTime+1;
        }
        long remaining=resourceRemaining;
        CouncilText(new Rect(94,446,1088,67),"На устройстве: "+((total-remaining)/1048576f).ToString("F0")+" / "+(total/1048576f).ToString("F0")+" МБ",24,HallIvory,true,false,HallLeft);
        HallMeter(532,total<=0?0:1f-(float)remaining/total);
        CouncilText(new Rect(94,589,638,85),remaining==0?"Все ресурсы уже скачаны.":"Осталось скачать: "+(remaining/1048576f).ToString("F0")+" МБ",21,HallGold,false,false,HallLeft);
        if(remaining>0&&CouncilPrimary("resources.all",new Rect(783,588,409,87),"Скачать всё")){
            showResourceDownloads=false;StartCoroutine(loader.DownloadAll());
        }
    }


}
}
