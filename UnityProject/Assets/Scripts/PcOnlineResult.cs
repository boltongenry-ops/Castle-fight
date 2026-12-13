using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    JArray onlineBattleStats=new JArray(),onlineChoices=new JArray();bool resultDetails,onlineOpponentLeft;string onlineOpponentLeftReason="";Vector2 resultScroll;Texture2D resultEmblem;

    string MatchOutcomeReason(out Color pillColor){
        if(onlineMatch&&onlineOpponentLeft){
            pillColor=new Color(.34f,.88f,.48f);
            return "СОПЕРНИК СДАЛСЯ ИЛИ ПОКИНУЛ БОЙ";
        }
        bool won=match.Winner==0,lost=match.Winner==1;
        bool myAlive=match.CastleHp[0]>0.5f,enemyAlive=match.CastleHp[1]>0.5f;
        if(won){
            pillColor=enemyAlive?new Color(.34f,.88f,.48f):AtlasGold;
            return enemyAlive?"СОПЕРНИК СДАЛСЯ":"ЗАМОК СОПЕРНИКА РАЗРУШЕН";
        }
        if(lost){
            pillColor=new Color(.88f,.36f,.32f);
            return myAlive?"ВЫ СДАЛИСЬ":"ВАШ ЗАМОК РАЗРУШЕН";
        }
        pillColor=AtlasMuted;
        return "БОЙ ЗАВЕРШИЛСЯ ВНИЧЬЮ";
    }

    void LeaveResultForDirectory(){
        onlineOpponentLeft=false;onlineMatch=false;onlineStarted=false;onlineReplica=null;
        ClearMatch();series=null;page=Page.Network;StopDirectory();BeginDirectory();
    }

    static readonly string[] BattleStatKeys=new[]{"damage","unit_damage","building_damage","castle_damage","healing","kills","spent","buildings","upgrades","aspect_damage","aspect_prevented","aspect_healing"};
    static readonly string[] BattleStatNames=new[]{"Урон","По бойцам","По зданиям","По замку","Лечение бойцов","Убийства","Потрачено золота","Построено зданий","Улучшено зданий","Бонус аспектов","Поглощено аспектом","Лечение аспектом"};
    void DrawOnlineStatBars(Rect area){
        if(onlineBattleStats.Count!=2){
            GUI.Label(area,"Статистика сервера пока недоступна",new GUIStyle(label){alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasMuted}});
            return;
        }
        int side=NetworkViewSide;
        var a=onlineBattleStats[side];var b=onlineBattleStats[1-side];
        float contentH=BattleStatKeys.Count(key=>a[key]!=null||b[key]!=null)*32+8;
        var view=new Rect(area.x+10,area.y+8,area.width-20,area.height-16);
        ScrollTextByTouch(view,ref resultScroll,Mathf.Max(0,contentH-view.height));
        resultScroll=GUI.BeginScrollView(view,resultScroll,new Rect(0,0,area.width-44,contentH));
        int row=0;
        for(int i=0;i<BattleStatKeys.Length;i++){
            if(a[BattleStatKeys[i]]==null&&b[BattleStatKeys[i]]==null)continue;
            float va=(float?)a[BattleStatKeys[i]]??0,vb=(float?)b[BattleStatKeys[i]]??0;
            float maxV=Mathf.Max(1f,va,vb);
            float y=4+row++*32;
            GUI.Label(new Rect(6,y+3,184,22),BattleStatNames[i],new GUIStyle(small){fontSize=13,normal={textColor=AtlasIvory}});
            GUI.Label(new Rect(192,y+3,86,22),Mathf.RoundToInt(va).ToString("N0"),new GUIStyle(small){fontSize=13,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleRight,normal={textColor=AtlasGold}});
            float barX=288,barW=390;
            Fill(new Rect(barX,y+6,barW,6),new Color(.08f,.11f,.09f));
            Fill(new Rect(barX,y+6,barW*(va/maxV),6),AtlasGold);
            Fill(new Rect(barX,y+15,barW,6),new Color(.08f,.11f,.09f));
            Fill(new Rect(barX,y+15,barW*(vb/maxV),6),new Color(.46f,.68f,.86f));
            GUI.Label(new Rect(barX+barW+10,y+3,86,22),Mathf.RoundToInt(vb).ToString("N0"),new GUIStyle(small){fontSize=13,alignment=TextAnchor.MiddleLeft,normal={textColor=new Color(.68f,.82f,.94f)}});
        }
        GUI.EndScrollView();
    }

    string ResultPlayerName(int slot){var players=networkRoom?["players"] as JArray;return players!=null&&slot>=0&&slot<players.Count?(string)players[slot]?["name"]??"Игрок":"Игрок";}
    string OnlineResultStatistics(){if(onlineBattleStats.Count!=2)return "Статистика сервера пока недоступна";
        int side=NetworkViewSide;
        var a=onlineBattleStats[side];var b=onlineBattleStats[1-side];
        return "Вы / Соперник\n"+string.Join("\n",BattleStatKeys.Select((key,i)=>a[key]==null&&b[key]==null?null:BattleStatNames[i]+": "+((float?)a[key]??0).ToString("0")+" / "+((float?)b[key]??0).ToString("0")).Where(v=>v!=null));}
}
}
