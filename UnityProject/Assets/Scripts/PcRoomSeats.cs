using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    static JObject RbPlayer(JArray seats,int i)=>i>=0&&i<seats.Count&&seats[i] is JObject p&&p.HasValues?p:null;
    static string RbWins(int rounds)=>rounds==1?"Один раунд":"До "+(rounds/2+1)+" побед";
    static string RbMode(string mode)=>mode=="random"?"Случайные расы":mode=="mirror"?"Зеркальные расы":"Выбранные расы";
    bool RbConnected=>network!=null&&network.Connected;
    bool RbKnows(JObject player){
        int n=Array.IndexOf(networkRaceNames,(string)player?["race"]);
        return n>=0&&NetworkRaceAvailable(n);
    }
    void RbLobby(RbLayout l){
        var seats=networkRoom["players"] as JArray??new JArray();
        var cfg=networkRoom["config"] as JObject??new JObject();
        var me=RbPlayer(seats,networkSlot);var other=RbPlayer(seats,1-networkSlot);
        string mode=(string)cfg["mode"]??"fixed";
        bool mine=(bool?)me?["ready"]==true,theirs=(bool?)other?["ready"]==true;
        bool host=networkSlot==0;
        bool valid=seats.Count==2&&RbKnows(me)&&RbKnows(other);
        bool live=RbConnected&&!RbBusy;
        bool canLaunch=host&&live&&mine&&theirs&&valid;
        for(int i=0;i<2;i++)if(RbPlayerCard(l.Seat(i),seats,i,mode,live))return;
        if(RbChat(l))return;
        FhDivider(l.x,l.bar,l.end-l.x);
        var rules=l.conditions;
        var title=new Rect(rules.x+13,rules.y+4,209,46);
        CouncilText(title,"Условия боя",26,CitadelIvory,true,false,TextAnchor.MiddleLeft);
        var edit=new Rect(title.xMax+1,title.y,164,45);
        CouncilText(edit,host?"Изменить  ›":"Подробнее  ›",19,CouncilHot(rules)?CitadelIvory:RbHoney,true,false,TextAnchor.MiddleLeft);
        int rounds=(int?)cfg["rounds"]??1,gold=(int?)cfg["gold"]??250;
        string facts=RbWins(rounds)+"   ·   "+gold+" золота   ·   "+RbMode(mode);
        CouncilText(new Rect(title.x,rules.y+49,rules.width-24,43),facts,22,CitadelIvory,true,false,TextAnchor.MiddleLeft);
        string extra=((bool?)cfg["fog"]??true?"С туманом войны":"Без тумана войны")+"   ·   "+
            ((bool?)cfg["aspects"]==true?"С аспектами":"Без аспектов");
        CouncilText(new Rect(title.x,rules.y+90,rules.width-24,31),extra,17,RbFaint,false,false,TextAnchor.MiddleLeft);
        if(RbTap("network.conditions",rules)){CloseAccountKeyboard();rbConditions=true;return;}
        string hint=!RbConnected?"Восстанавливаем соединение…":RbBusy?"Ждём ответа сервера…":me==null?"Загружаем данные…":
            other==null?"Ждём соперника":!valid?"Проверьте доступность рас":
            host?!mine?"Подтвердите готовность под знаменем":!theirs?"Ждём готовности соперника":"Оба игрока готовы":
            !mine?"Выберите расу и подтвердите готовность":!theirs?"Ждём готовности хозяина":"Хозяин начинает бой";
        if(mode=="random"&&!mine&&Application.isMobilePlatform)hint="Перед боем скачаются модели всех рас";
        else if(mode!="fixed"&&!host&&!mine)hint=mode=="mirror"?"Вы играете за расу хозяина":"Расы определятся перед боем";
        CouncilText(new Rect(l.prompt.x,l.bar+3,l.prompt.width,43),hint,19,canLaunch?RbGreen:RbHoney,true,true);
        if(host){
            if(RbButton("network.start",l.prompt,"Начать",canLaunch,true)){
                rbBusyUntil=Time.realtimeSinceStartup+9;CloseAccountKeyboard();
                SendNetwork(new JObject{["type"]="start"});
            }
        }else if(RbButton("network.ready",l.prompt,mine?"Снять готовность":"Я готов",
            live&&me!=null&&(mine||RbKnows(me)),!mine)){
            RbReady(!mine);
        }
    }
    void RbReady(bool value){
        CloseAccountKeyboard();if(!value)rbBusyUntil=Time.realtimeSinceStartup+3;
        SetNetworkReady(value);
    }
    bool RbPlayerCard(Rect area,JArray seats,int i,string mode,bool live){
        var p=RbPlayer(seats,i);
        bool occupied=p!=null;
        bool self=i==networkSlot,ready=occupied&&(bool?)p["ready"]==true;
        bool canPick=self&&occupied&&mode!="random"&&!(i==1&&mode=="mirror");
        bool invite=!occupied&&networkSlot==0&&HasNetworkProfile&&socialSupported;
        int idx=mode=="random"||!occupied?-1:Array.IndexOf(networkRaceNames,
            (string)(mode=="mirror"?RbPlayer(seats,0):p)?["race"]);
        var status=new Rect(area.x+24,area.yMax-57,area.width-48,54);
        var race=new Rect(area.x+9,status.y-60,area.width-18,57);
        var player=new Rect(area.x+6,race.y-47,area.width-12,46);
        float h=Mathf.Min(player.y-area.y-27,area.width*1.04f);
        var flag=new Rect(area.center.x-h*.78f*.5f,player.y-h+3,h*.78f,h);
        var role=new Rect(area.x+6,flag.y-33,area.width-12,32);
        var cap=i==0?"ХОЗЯИН":"СОПЕРНИК";
        if(self)cap+="  ·  ВЫ";
        CouncilText(new Rect(role.x+1,role.y+2,role.width,role.height),cap,16,RbDeep,true);
        CouncilText(role,cap,16,self?RbHoney:CitadelIvory,true);
        bool hot=canPick&&(CouncilHot(race)||CouncilHot(flag));
        RbBanner(flag,idx,occupied,hot,i);
        if(occupied){
            var name=(string)p["name"]??"Игрок";
            string account=(string)p["id"]??"";
            bool viewable=self||!string.IsNullOrEmpty(account)&&HasNetworkProfile&&socialSupported;
            RbName(player,name,26,viewable&&CouncilHot(player)||self?RbHoney:CitadelIvory);
            if(viewable&&RbTap(self?"network.profile":"network.player."+i,player)){
                CloseAccountKeyboard();
                if(self){
                    if(HasNetworkProfile)OpenSocialTab(3);
                    else{profileName="";showNetworkProfile=true;}
                }else{socialTab=1;OpenPlayer(account);}
                return true;
            }
        }else CouncilText(player,"Свободное место",23,RbFaint,true);
        var line=mode=="random"?"Случайная раса":mode=="mirror"&&i==1?"Как у хозяина":
            idx>=0?networkRaceLabels[idx]:"Раса недоступна";
        if(!occupied)line="Ждём игрока";
        FhBox(race,hot?new Color(.052f,.298f,.263f,.85f):canPick?new Color(.023f,.168f,.166f,.84f):
            new Color(.012f,.056f,.062f,.61f),9);
        if(canPick){
            FhBox(race,RbLine,9,1.3f);
            DrawLobbyChevron(new Rect(race.xMax-29,race.center.y-2,11,7),true);
        }
        CouncilText(new Rect(race.x+10,race.y,race.width-(canPick?50:20),race.height),line,19,occupied?CitadelIvory:RbFaint,true);
        if(canPick&&(RbTap("network.change-race",race,live)||RbTap("network.banner",flag,live))){
            CloseAccountKeyboard();ChangeRace();return true;
        }
        if(invite){
            if(RbLink("network.invite",status,"+  Пригласить друга",19,true,live)){CloseAccountKeyboard();OpenFriendsOverlay();return true;}
        }else if(self&&i==0){
            if(!ready){
                if(RbButton("network.ready",status,"Я готов",live&&RbKnows(p))){RbReady(true);return true;}
            }else{
                CouncilText(status,"Готов   ·   Отменить",19,CouncilHot(status)?CitadelIvory:RbGreen,true);
                FhDivider(status.x+30,status.yMax-6,status.width-60,false);
                if(RbTap("network.ready",status,live)){RbReady(false);return true;}
            }
        }else if(occupied){
            var ink=ready?RbGreen:RbHoney;
            CouncilText(status,ready?"Готов":"Не готов",22,ink,true);
            if(Event.current.type==EventType.Repaint)
                ResultGlow(status.center.x,status.yMax-6f,status.width*.66f,2.4f,ink);
        }
        return false;
    }
    void RbSheetTitle(RbLayout l,string text){
        FhBox(CouncilFull,new Color(.004f,.037f,.047f,.92f));
        CouncilText(new Rect(l.mid-319,l.top-2,638,68),text,35,CitadelIvory,true);
        FhDivider(l.mid-310,l.top+65,620);
    }
    void RbRaceSheet(RbLayout l){
        RbSheetTitle(l,"Выбор расы");
        if(RbLink("network.race.close",new Rect(l.x,l.top,171,61),"‹  Назад",21,true)){
            showNetworkRacePicker=false;return;
        }
        var seats=networkRoom?["players"] as JArray??new JArray();
        string mode=(string)networkRoom?["config"]?["mode"]??"fixed";
        bool canSelect=!RbJoined||RbPlayer(seats,networkSlot)!=null&&mode!="random"&&!(mode=="mirror"&&networkSlot==1);
        if(!canSelect){showNetworkRacePicker=false;return;}
        int chosen=RbJoined?Array.IndexOf(networkRaceNames,(string)RbPlayer(seats,networkSlot)?["race"]):networkRace;
        float dx=(l.end-l.x)/6,dy=(l.bottom-l.top-117)/3;
        for(int j=0;j<AllRaceUnity.Length;j++){
            int i=AllRaceUnity[j];bool selected=chosen==i,allowed=NetworkRaceAvailable(i);
            var card=new Rect(l.x+dx*(j%6)+5,l.top+89+dy*(j/6),dx-10,dy-8);
            var edge=selected?RbHoney:allowed&&CouncilHot(card)?CouncilJade:RbFaint;
            if(Event.current.type==EventType.Repaint){
                if(selected||CouncilHot(card)&&allowed){
                    FhBox(card,new Color(.018f,.277f,.244f,.58f),11);
                    FhBox(card,edge,11,1.5f);
                }
                float diameter=Mathf.Min(card.height-63,122);
                var center=new Vector2(card.center.x,card.y+diameter*.5f+6);
                if(selected)ResultGlow(center.x,center.y,diameter*1.52f,diameter*1.36f,new Color(1,.729f,.2f,.25f));
                CouncilSeal(j,center,diameter,edge,allowed?Color.white:new Color(.37f,.41f,.42f));
                if(!allowed){
                    var locked=new Rect(card.x+14,center.y-15,card.width-28,30);
                    FhBox(locked,RbDeep,5);CouncilText(locked,"Недоступна",15,RbFaint,true);
                }
                CouncilText(new Rect(card.x+6,card.yMax-54,card.width-12,49),networkRaceLabels[i],18,
                    !allowed?RbFaint:selected?RbHoney:CitadelIvory,true,true);
            }
            if(RbTap("network.race.select."+i,card,allowed&&canSelect)){
                if(i==chosen)showNetworkRacePicker=false;
                else {if(RbJoined)rbBusyUntil=Time.realtimeSinceStartup+3;ChooseNetworkRace(i);}
                return;
            }
        }
        CouncilText(new Rect(l.x,l.bottom-26,l.end-l.x,37),
            RbJoined?"Выберите герб. Смена расы снимает вашу готовность.":"Выберите герб своей расы.",17,RbFaint);
    }
    void RbConditionSheet(RbLayout l){
        if(!RbJoined){rbConditions=false;return;}
        RbSheetTitle(l,"Условия боя");
        bool owner=networkSlot==0;
        var cfg=networkRoom["config"] as JObject??new JObject();
        float left=l.mid-538,y=l.top+123;
        bool editable=owner&&RbConnected&&!RbBusy;
        if(RbLink("network.conditions.close",new Rect(l.x,l.top,220,64),"‹  Вернуться в лобби",20,true)){
            rbConditions=false;return;
        }
        CouncilText(new Rect(left,l.top+74,1076,42),owner?"Изменения применяются сразу и снимают готовность обоих игроков.":
            "Условия меняет хозяин лобби.",18,RbFaint);
        int rounds=(int?)cfg["rounds"]??1,gold=(int?)cfg["gold"]??250;
        string mode=(string)cfg["mode"]??"fixed";
        for(int row=0;row<5;row++){
            float yy=y+row*88;
            string key=row==0?"rounds":row==1?"gold":row==2?"mode":row==3?"fog":"aspects";
            string title=row==0?"Серия":row==1?"Стартовое золото":row==2?"Расы":row==3?"Туман войны":"Аспекты";
            CouncilText(new Rect(left,yy,259,71),title,21,CitadelIvory,true,false,TextAnchor.MiddleLeft);
            int count=row==0?4:row<=2?3:2;
            for(int col=0;col<count;col++){
                string value,caption;JToken token;bool selected;
                if(row==0){int r=1+2*col;value=r.ToString();caption=RbWins(r);token=r;selected=r==rounds;}
                else if(row==1){int n=250<<col;value=caption=n.ToString();token=n;selected=n==gold;}
                else if(row==2){value=col==0?"fixed":col==1?"mirror":"random";caption=RbMode(value);token=value;selected=value==mode;}
                else{bool flag=col==0;value=flag?"on":"off";caption=flag?"Вкл.":"Выкл.";token=flag;selected=flag==((bool?)cfg[key]??row==3);}
                var cell=new Rect(left+267+col*810f/count,yy,810f/count-9,70);
                FhBox(cell,selected?new Color(.031f,.306f,.25f,.91f):editable&&CouncilHot(cell)?RbDeep:RbDim,9);
                FhBox(cell,selected?RbHoney:RbLine,9,selected?1.8f:1);
                CouncilText(cell,caption,20,selected?RbHoney:editable?CitadelIvory:RbFaint,selected);
                if(RbTap("network."+key+"."+value,cell,editable&&!selected)){
                    rbBusyUntil=Time.realtimeSinceStartup+3;Configure(key,token);return;
                }
            }
        }
        if(RbButton("network.conditions.done",new Rect(l.mid-183,l.bottom-91,366,81),"В лобби",true,true))
            rbConditions=false;
    }
    void RbEndpoint(RbLayout l){
        RbSheetTitle(l,"Адрес сервера");
        if(RbLink("network.endpoint.close",new Rect(l.x,l.top,160,63),"‹  Назад",21,true)){
            networkEndpointOpen=false;CloseAccountKeyboard();return;
        }
        float top=l.frame.center.y-96;
        CouncilText(new Rect(l.mid-390,top-59,780,49),"Укажите адрес игрового сервера",23,CitadelIvory,true);
        rbEndpointDraft=RbEntry("network.endpoint.input",new Rect(l.mid-423,top,846,66),rbEndpointDraft,256,"wss://…");
        if(RbButton("network.endpoint.apply",new Rect(l.mid-196,top+111,392,83),"Подключиться",
            !directoryLoading&&!directoryRefreshing&&!ArenaBusy,true)){
            if(!Uri.TryCreate(rbEndpointDraft.Trim(),UriKind.Absolute,out var address)||
                (address.Scheme!="ws"&&address.Scheme!="wss")||string.IsNullOrEmpty(address.Host)){
                Notice("Укажите адрес wss:// или ws://");return;
            }
            CloseAccountKeyboard();networkEndpointOpen=false;directoryEndpoint=rbEndpointDraft.Trim();BeginDirectory();
        }
    }
}
}
