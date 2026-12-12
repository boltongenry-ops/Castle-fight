using System.IO;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    bool networkChooser;
    Texture2D modePainting,hallPainting,hallMedal;
    Texture2D HallArt(ref Texture2D texture,string name){
        if(texture)return texture;
        var source=Resources.Load<TextAsset>(name);
        var path=Path.Combine(Application.streamingAssetsPath,"Frontend",name+".bytes");
        byte[] bytes=source?source.bytes:File.Exists(path)?File.ReadAllBytes(path):null;
        if(bytes==null)return null;
        texture=new Texture2D(2,2,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        if(!texture.LoadImage(bytes,true)){Destroy(texture);texture=null;}
        return texture;
    }

    void ReturnToChooser(){
        OpenSocialTab(0);networkChooser=true;networkEndpointOpen=false;
    }

    void DrawNetworkChooser(){
        EnsureCampaignStyles();
        if(AtlasButton("mode.back",new Rect(49,33,157,48),"← В меню")){ExitNetworkToMenu();return;}
        ArenaText(new Rect(342,25,596,62),"Сетевая игра",38,AtlasIvory);
        var user=new Rect(947,30,286,54);
        if(campaignChrome)DrawAtlasBar(3,user);else AtlasPanel(user,AtlasInk,AtlasGold);
        DrawProfileBadge(new Rect(user.x+14,user.y+7,40,40));
        ArenaText(new Rect(user.x+60,user.y,205,user.height),HasNetworkProfile?(string)networkProfile["name"]??"Профиль":"Профиль",20,AtlasIvory);
        if(Button("mode.profile",user,"",false,GUIStyle.none)){
            OpenAccountProfile();return;
        }
        Accent(52,99,1176);
        var image=HallArt(ref modePainting,"NetworkModes");
        for(int i=0;i<2;i++){
            bool ladder=i==0;
            var tile=new Rect(133+522*i,134,492,492);
            bool hover=tile.Contains(Event.current.mousePosition)&&GUI.enabled&&!AccountOverlayOpen;
            var ink=ladder?new Color(.14f,.065f,.027f):new Color(.026f,.08f,.095f);
            var trim=hover?AtlasIvory:AtlasGold;
            Fill(tile,ink);
            float margin=hover?.014f:0;
            if(image)GUI.DrawTextureWithTexCoords(tile,image,new Rect(i*.5f+.003f+margin,.003f+margin*2,.494f-margin*2,.994f-margin*4));
            else AtlasScene(i,tile);
            var strip=new Rect(tile.x+3,tile.yMax-101,tile.width-6,98);
            Fill(strip,new Color(ink.r,ink.g,ink.b,.965f));
            Accent(strip.x+8,strip.y,strip.width-16);
            DrawAtlasIcon(ladder?1:2,new Rect(tile.x+25,strip.y+20,40,40));
            ArenaText(new Rect(tile.x+55,strip.y+7,388,47),ladder?"Рейтинговый матч":"Лобби",30,hover?trim:AtlasIvory);
            ArenaText(new Rect(tile.x+10,strip.y+54,472,32),ladder?
                (ArenaQueue?"Идёт поиск соперника":"1 × 1   ·   Баны и выбор рас"):
                "Создать комнату или присоединиться",17,AtlasGold);
            Border(tile,trim,hover?3:2);
            Border(new Rect(tile.x+6,tile.y+6,480,480),new Color(trim.r,trim.g,trim.b,.62f));
            if(!Button(ladder?"arena.open":"mode.lobby",tile,"",false,GUIStyle.none))continue;
            if(!HasNetworkProfile&&!networkGuest&&!testing){
                networkEntryAccount=true;showNetworkProfile=true;
                if(!directoryReady)BeginDirectory();
            }else if(!ladder){
                networkChooser=false;OpenSocialTab(0);
                if(!directoryReady)BeginDirectory();
            }else if(!directoryReady)BeginDirectory();
            else if(arenaSupported&&!ArenaBusy){arenaOpen=true;ArenaSend("info");}
            return;
        }
        string message=!directoryReady?(directoryLoading?"Подключение…":"Нет связи с сервером. Откройте лобби для настройки подключения."):
            !arenaSupported?"На этом сервере доступно только лобби":
            ArenaQueue?"Поиск продолжается. Чтобы войти в комнату, отмените поиск.":
            "Сервер онлайн    ·    Открытых комнат  "+directoryRooms.Count;
        ArenaText(new Rect(100,644,1080,36),message,17,AtlasMuted);
    }
}
}
