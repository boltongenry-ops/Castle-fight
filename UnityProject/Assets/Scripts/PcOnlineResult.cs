using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    JArray onlineBattleStats=new JArray(),onlineChoices=new JArray();bool resultDetails,onlineOpponentLeft;string onlineOpponentLeftReason="";Vector2 resultScroll;Texture2D resultEmblem;

    string MatchOutcomeReason(out Color pillColor){
        if(onlineOpponentLeft){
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

    void DrawOnlineResult(){
        GUI.enabled=false;DrawMatch();GUI.enabled=true;
        Fill(new Rect(0,0,1280,720),new Color(.008f,.016f,.020f,.87f));
        var card=new Rect(180,26,920,668);
        LobbyPanel(card);
        bool won=match.Winner==0,lost=match.Winner==1;
        Color accent=won?AtlasGold:lost?new Color(.82f,.32f,.28f):AtlasMuted;
        Fill(new Rect(card.x+2,card.y+2,card.width-4,3),accent);

        var emblem=FrontendTexture(ref resultEmblem,"victory-emblem.png");
        if(emblem){
            var before=GUI.color;
            GUI.color=won?Color.white:new Color(.70f,.72f,.74f,.72f);
            GUI.DrawTexture(new Rect(530,36,220,76),emblem,ScaleMode.ScaleToFit);
            GUI.color=before;
        }
        Text(220,112,840,46,won?"ПОБЕДА":lost?"ПОРАЖЕНИЕ":"НИЧЬЯ",new GUIStyle(heading){
            fontSize=44,alignment=TextAnchor.MiddleCenter,normal={textColor=won?AtlasGold:lost?new Color(.94f,.48f,.44f):AtlasIvory}
        });
        string reason=MatchOutcomeReason(out Color reasonCol);
        DrawLobbyPill(new Rect(445,162,390,26),reason,new Color(.045f,.072f,.058f,.96f),new Color(reasonCol.r,reasonCol.g,reasonCol.b,.65f),reasonCol,12);

        if(DuoBattle){
            var centered=new GUIStyle(label){alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasIvory}};
            Text(220,218,840,36,(string)activeChallenge?["title"]+" · "+ExpertPartyTitle,centered);
            Text(220,262,840,30,"Время в бою: "+TimeSpan.FromSeconds(match.Elapsed).ToString(@"mm\:ss"),new GUIStyle(small){fontSize=15,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasMuted}});
            if(resultDetails)DrawOnlineStatBars(new Rect(216,299,848,146));
            DrawMatchReward(new Rect(216,450,848,54));
            if(LobbyButton("duo.result.stats",new Rect(216,584,848,46),resultDetails?"Скрыть статистику":"Подробная статистика"))resultDetails=!resultDetails;
            GUI.enabled=!NetworkBlocked&&!onlineDecision;
            if(LobbyButton("duo.result.lobby",new Rect(216,520,416,50),"В комнату",true)){
                onlineDecision=true;SendNetwork(new JObject{["type"]="return_lobby"});
            }
            GUI.enabled=true;
            if(LobbyButton("duo.result.exit",new Rect(648,520,416,50),"В главное меню"))NetworkReturnToMenu();
            return;
        }

        var scoreBox=new Rect(216,198,848,88);
        Fill(scoreBox,new Color(.045f,.072f,.058f,.92f));
        Border(scoreBox,AtlasEdge,1);
        Text(232,208,290,30,ResultPlayerName(networkSlot),new GUIStyle(label){fontSize=19,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasIvory}});
        Text(232,238,290,22,RaceName,new GUIStyle(small){fontSize=13,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasGold}});
        Text(758,208,290,30,ResultPlayerName(1-networkSlot),new GUIStyle(label){fontSize=19,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasIvory}});
        Text(758,238,290,22,BotRaceName,new GUIStyle(small){fontSize=13,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasMuted}});
        Text(528,202,224,52,series.Wins[0]+" : "+series.Wins[1],new GUIStyle(heading){fontSize=42,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasGold}});
        Text(470,256,340,22,(series.Finished?"Серия завершена":"Раунд "+series.Round+" из "+series.Rounds),new GUIStyle(small){fontSize=12,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasMuted}});

        var mid=new Rect(216,298,848,144);
        Fill(mid,new Color(.042f,.066f,.054f,.88f));
        Border(mid,AtlasEdge,1);
        if(resultDetails){
            DrawOnlineStatBars(mid);
        }else{
            DrawResultStatTile(new Rect(mid.x+16,mid.y+16,260,64),"ВРЕМЯ В БОЮ",TimeSpan.FromSeconds(match.Elapsed).ToString(@"mm\:ss"),AtlasIvory);
            DrawResultStatTile(new Rect(mid.x+294,mid.y+16,260,64),"УБИЙСТВА (ВЫ / ВРАГ)",match.TeamKills[0]+" / "+match.TeamKills[1],AtlasGold);
            DrawResultStatTile(new Rect(mid.x+572,mid.y+16,260,64),"ВАШИ ПОСТРОЙКИ",match.Huts.Count(h=>h.team==0).ToString(),new Color(.56f,.86f,.64f));
            Text(mid.x+24,mid.y+92,mid.width-48,42,arenaRanked?
                (arenaDelta.HasValue?(arenaPts>=3500?"Высший ранг":$"До следующей ступени осталось {100-arenaPts%100} ПТС"):"Ожидаем результат рейтингового боя"):
                "Результат и ранг сохранены на сервере.\nДля продолжения оба игрока подтверждают реванш, либо любой может вернуться в комнату.",new GUIStyle(small){
                fontSize=13,alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={textColor=AtlasMuted}
            });
        }

        DrawMatchReward(new Rect(216,454,848,52));

        bool blocked=NetworkBlocked;
        if(arenaRanked&&arenaDelta.HasValue){
            DrawAtlasIcon(1,new Rect(285,51,39,39));
            ArenaText(new Rect(209,91,193,26),RankName(arenaPts),16,AtlasIvory);
            ArenaText(new Rect(218,118,175,32),arenaPts+" ПТС  "+arenaDelta.Value.ToString("+0;-0;0"),18,AtlasGold);
        }
        if(onlineOpponentLeft||arenaRanked){
            if(LobbyButton("result.menu",new Rect(216,518,416,48),"К списку игр",true)){onlineOpponentLeft=false;onlineMatch=false;onlineStarted=false;onlineReplica=null;ClearMatch();series=null;page=Page.Network;StopDirectory();BeginDirectory();}
            if(LobbyButton("result.exit",new Rect(648,518,416,48),"В главное меню")){onlineOpponentLeft=false;NetworkReturnToMenu();}
            if(LobbyButton("result.stats",new Rect(216,576,848,44),resultDetails?"Скрыть статистику":"Подробная статистика"))resultDetails=!resultDetails;
            string note=arenaRanked&&!onlineOpponentLeft?"Рейтинговый бой завершён":string.IsNullOrEmpty(onlineOpponentLeftReason)?"Комната закрыта — вам засчитана победа":onlineOpponentLeftReason;
            DrawLobbyPill(new Rect(296,634,688,28),note,new Color(.045f,.072f,.058f,.95f),new Color(.34f,.88f,.48f,.5f),new Color(.34f,.88f,.48f),13);
            return;
        }
        GUI.enabled=!onlineDecision&&!blocked;
        if(LobbyButton("result.again",new Rect(216,518,416,48),series.Finished?"Реванш  →":"Следующий раунд  →",true)){onlineDecision=true;SendNetwork(new JObject{["type"]="next_round"});}
        if(LobbyButton("result.menu",new Rect(648,518,416,48),"Сменить расу / в комнату")){onlineDecision=true;SendNetwork(new JObject{["type"]="return_lobby"});}
        GUI.enabled=!blocked;
        if(LobbyButton("result.stats",new Rect(216,576,416,44),resultDetails?"Скрыть статистику":"Подробная статистика"))resultDetails=!resultDetails;
        if(LobbyButton("result.exit",new Rect(648,576,416,44),"В главное меню")){NetworkReturnToMenu();return;}
        GUI.enabled=true;

        string pending=onlineDecision?"Ожидаем решение соперника…":"Выберите дальнейшее действие";
        Color pendingCol=AtlasMuted;
        if(onlineChoices.Count==2&&networkSlot>=0&&networkSlot<2){
            string other=(string)onlineChoices[1-networkSlot];
            if(other=="lobby"){pending="Соперник хочет вернуться в комнату · подтвердите любой выбор";pendingCol=AtlasGold;}
            else if(other=="rematch"){pending="Соперник готов к продолжению!";pendingCol=new Color(.34f,.88f,.48f);}
        }
        DrawLobbyPill(new Rect(296,634,688,28),pending,new Color(.045f,.072f,.058f,.95f),new Color(pendingCol.r,pendingCol.g,pendingCol.b,.5f),pendingCol,13);
    }

    void DrawResultStatTile(Rect r,string caption,string value,Color valueColor){
        Fill(r,new Color(.056f,.086f,.070f,.95f));
        Border(r,AtlasEdge,1);
        GUI.Label(new Rect(r.x+8,r.y+8,r.width-16,18),caption,new GUIStyle(small){fontSize=11,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=AtlasMuted}});
        GUI.Label(new Rect(r.x+8,r.y+28,r.width-16,28),value,new GUIStyle(heading){fontSize=22,alignment=TextAnchor.MiddleCenter,normal={textColor=valueColor}});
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
