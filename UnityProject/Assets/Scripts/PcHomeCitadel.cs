using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // All coordinates are in the same logical space as War Council. The world
    // bleeds past the cutouts; buttons use the entire safe area, not a 16:9 box.
    static readonly Color CitadelGold=new Color(1f,.79f,.43f);
    static readonly Color CitadelIvory=new Color(1f,.961f,.857f);
    static readonly Color CitadelPale=new Color(.814f,.876f,.886f);
    static readonly Color CitadelShade=new Color(.008f,.038f,.065f);
    static readonly Color CitadelRule=new Color(.994f,.825f,.55f,.34f);

    Rect CitadelSafe {
        get {
            Rect s=Application.isMobilePlatform?Screen.safeArea:new Rect(0,0,Screen.width,Screen.height);
            if(s.width<1||s.height<1)s=new Rect(0,0,Screen.width,Screen.height);
            return new Rect((s.x-guiOrigin.x)/guiScale,(Screen.height-s.yMax-guiOrigin.y)/guiScale,
                s.width/guiScale,s.height/guiScale);
        }
    }

    readonly struct CitadelLayout {
        internal readonly Rect safe,profile,title,coins,friends,settings,quit,search,resources,news,modeLabel;
        internal readonly float margin,headerBottom,step,first,utility;
        internal CitadelLayout(Rect safe){
            this.safe=safe;
            margin=Mathf.Clamp(safe.width*.033f,36,74);
            float left=safe.x+margin,right=safe.xMax-margin,y=safe.y+10;
            profile=new Rect(left,y,372,82);
            title=new Rect(safe.center.x-167,y-1,334,82);
            quit=new Rect(right-72,y+5,72,72);
            settings=new Rect(quit.x-78,y+5,72,72);
            friends=new Rect(settings.x-151,y+5,147,72);
            coins=new Rect(title.xMax+10,y+5,friends.x-title.xMax-16,72);
            headerBottom=y+92;
            search=new Rect(right-252,headerBottom+12,252,60);
            resources=new Rect(right-354,safe.yMax-90,354,72);
            news=new Rect(right-345,safe.y+safe.height*.398f,345,165);
            utility=Mathf.Clamp(safe.height*.099f,75,89);
            float bottom=safe.yMax-17-2*utility;
            first=headerBottom+Mathf.Clamp(safe.height*.074f,50,85);
            step=(bottom-first-10)/4;
            modeLabel=new Rect(left+12,first-36,302,33);
        }
        internal Rect Mode(int i)=>new Rect(safe.x+margin,first+i*step,361,step-5);
        // Keep the original action IDs. There is deliberately no dock, divider
        // or band at the bottom of the view: these belong to the same left rail.
        internal Rect Shortcut(int i){
            int column=i<2?i:3-i;
            return new Rect(safe.x+margin+column*192,safe.yMax-17-(2-i/2)*utility,column==0?190:174,utility-2);
        }
    }

    // The painting, its native cloud layers and the foreground float at
    // different speeds. Frame the town above the bridge rather than the old
    // staging lawn. No hidden preview camera or model is created on this page.
    Texture2D citadelShade,citadelFade,citadelPetal;
    float citadelFocus=1;
    int citadelFrame=-1;
    void DisposeCitadel(){
        if(citadelShade)Destroy(citadelShade);
        if(citadelFade)Destroy(citadelFade);
        if(citadelPetal)Destroy(citadelPetal);
        citadelShade=citadelFade=citadelPetal=null;
    }
    Rect CitadelPanorama(Rect frame,float time){
        if(citadelFrame!=Time.frameCount){
            citadelFrame=Time.frameCount;
            citadelFocus=Mathf.MoveTowards(citadelFocus,page==Page.Main?1:0,Time.unscaledDeltaTime*2.7f);
        }
        float weight=Mathf.SmoothStep(0,1,citadelFocus)*landscapeMotion;
        return CitadelFrame(frame,new Vector2(Screen.width,Screen.height),time,weight);
    }
    static Rect CitadelFrame(Rect frame,Vector2 viewport,float time,float weight){
        if(weight<=0)return frame;
        var size=frame.size*(1f+.208f*weight);
        var room=size-viewport;
        // The extra overscan is consumed on the left and bottom. Never pan
        // outside the texture, even on a tablet or a very wide handset.
        float x=-room.x*(.797f+.067f*Mathf.Sin(time*.133f));
        float y=-Mathf.Min(room.y,viewport.y*(.032f+.014f*Mathf.Cos(time*.127f)));
        return new Rect(Vector2.Lerp(frame.position,new Vector2(x,y),weight),size);
    }

    static Texture2D CitadelGradient(bool shade){
        const int n=128;
        int h=shade?80:1;
        var pixels=new Color32[n*h];
        for(int i=0;i<pixels.Length;i++){
            float u=(i%n)/(n-1f),v=1-(i/n)/Mathf.Max(1f,h-1);
            if(!shade){pixels[i]=new Color(1,1,1,1-Mathf.SmoothStep(0,1,u));continue;}
            float left=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.395f,u));
            float right=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.746f,1f,u));
            float top=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.305f,v));
            float bottom=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f,1f,v));
            float a=1-(1-.87f*left)*(1-.57f*right)*(1-.79f*top)*(1-.81f*bottom);
            pixels[i]=new Color(CitadelShade.r,CitadelShade.g,CitadelShade.b,Mathf.Lerp(.04f,.985f,a));
        }
        var texture=new Texture2D(n,h,TextureFormat.RGBA32,false){
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave,
            name=shade?"Citadel dusk":"Citadel light"
        };
        texture.SetPixels32(pixels);texture.Apply(false,true);return texture;
    }
    void CitadelWash(Rect r,Color color,bool reverse=false){
        if(Event.current.type!=EventType.Repaint)return;
        if(!citadelFade)citadelFade=CitadelGradient(false);
        var tint=GUI.color;
        GUI.color=color;
        GUI.DrawTextureWithTexCoords(r,citadelFade,reverse?new Rect(1,0,-1,1):new Rect(0,0,1,1));
        GUI.color=tint;
    }
    void DrawCitadelWorld(CitadelLayout layout){
        if(Event.current.type!=EventType.Repaint)return;
        if(!citadelShade)citadelShade=CitadelGradient(true);
        GUI.DrawTexture(CouncilFull,citadelShade);
        DrawCitadelPetals(layout);
    }

    // A single tiny sprite, shaped like a curled petal. Draws only on Repaint.
    // No GameObjects, per-frame allocations or changes to the game RNG.
    static Texture2D CitadelPetal(){
        const int w=64,h=40;
        var pixels=new Color32[w*h];
        var lit=new Color(1f,.98f,.84f);
        var fold=new Color(.91f,.38f,.37f);
        var edge=new Color(1f,.795f,.65f);
        for(int i=0;i<pixels.Length;i++){
            float u=(i%w+.5f)/w,v=(i/w+.5f)/h;
            float t=Mathf.Clamp01((u-.04f)/.92f);
            float spine=.38f+.21f*t-.11f*Mathf.Sin(2*Mathf.PI*t);
            float span=(.23f+.2f*t)*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.61f);
            float dist=v-spine;
            float outer=span*(dist<0?.95f:1.04f)-Mathf.Abs(dist);
            float ridge=dist+.035f-.11f*t;
            var color=Color.Lerp(fold,edge,Mathf.Clamp01(.26f+1.6f*t-1.6f*Mathf.Abs(ridge)));
            color=Color.Lerp(color,lit,Mathf.Clamp01(.24f-3*ridge));
            color=Color.Lerp(color,lit,.68f*Mathf.Clamp01(1-12*outer));
            color.a=t>0&&t<1?Mathf.Clamp01(outer*32):0;
            pixels[i]=color;
        }
        var art=new Texture2D(w,h,TextureFormat.RGBA32,true){
            name="Valley petal",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,
            hideFlags=HideFlags.HideAndDontSave};
        art.SetPixels32(pixels);art.Apply(true,true);return art;
    }
    void DrawCitadelPetals(CitadelLayout l){
        if(!citadelPetal)citadelPetal=CitadelPetal();
        var matrix=GUI.matrix;var tint=GUI.color;
        float time=Time.realtimeSinceStartup;
        float left=l.Shortcut(1).xMax+20,right=l.safe.xMax+36;
        float top=l.headerBottom+6,height=l.safe.yMax-top-26;
        int count=Application.isMobilePlatform?11:14;
        try{
            for(int i=0;i<count;i++){
                float z=Mathf.Repeat(i*.386f+.25f,1);
                float phase=3.715f*i;
                float age=Mathf.Repeat(time*(.054f+.063f*z)+i*.712f,1);
                float sway=Mathf.Sin((.94f+.45f*z)*time+phase);
                float drift=.08f*(.5f-age)+.044f*sway+.023f*Mathf.Sin(time*.33f+phase);
                float x=Mathf.Lerp(left,right,Mathf.Repeat(.866f+i*.619f,1))+drift*(right-left);
                float y=top+height*age+9*sway;
                float alpha=Mathf.Min(Mathf.Clamp01((x-left)/38),Mathf.Clamp01(10*Mathf.Min(age,1-age)));
                if(alpha<=0)continue;
                float spin=time*(1.7f+1.05f*z)+phase;
                float width=11+20*z*z;
                float h=width*(.23f+.52f*Mathf.Abs(Mathf.Cos(spin)));
                float turn=sway*43+23+Mathf.Sin(spin*.51f)*65;
                GUI.color=new Color(1f,i%3==0?.73f:.99f,i%3==0?.69f:.91f,alpha*(.65f+.35f*z));
                // Rotate in local GUI coordinates before the safe-area scale
                // and offset. A screen-space pivot can push petals into the rail.
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,turn),Vector3.one);
                GUI.DrawTexture(new Rect(-width*.5f,-h*.5f,width,h),citadelPetal);
                GUI.matrix=matrix;
            }
        }finally{GUI.matrix=matrix;GUI.color=tint;}
    }
    static string CitadelCurrency(int n){
        int unit=n%10,tail=n%100;
        return n+(tail>=11&&tail<=14?" жетонов":unit==1?" жетон":unit>=2&&unit<=4?" жетона":" жетонов");
    }
    void CitadelGlyph(string key,Rect rect,int fallback){
        if(Event.current.type!=EventType.Repaint)return;
        var art=MainMenuIcon(key);
        if(art)GUI.DrawTexture(rect,art,ScaleMode.ScaleToFit,true);
        else if(campaignIcons)DrawAtlasIcon(fallback,rect);
        else CouncilText(rect,key=="quit"?"×":"•",30,CitadelGold,true);
    }
    void DrawCitadelHeader(CitadelLayout l){
        var r=l.profile;
        var profile=new Rect(r.x+1,r.center.y-32,64,64);
        bool hasProfile=HasNetworkProfile||HasEndpointToken;
        string name=HasNetworkProfile?(string)networkProfile["name"]:AtlasAccountName;
        bool hot=CouncilHot(r);
        if(Event.current.type==EventType.Repaint){
            if(hasProfile)DrawProfileBadge(profile);
            else CouncilSeal(RaceOfUnity(0),profile.center,67,hot?CitadelIvory:CitadelGold,Color.white);
            var style=CouncilStyle(26,hot?CitadelGold:CitadelIvory,true,false,TextAnchor.MiddleLeft);
            var nameRect=new Rect(r.x+80,r.y+4,r.width-83,40);
            GUI.Label(nameRect,FitAtlasLabel(string.IsNullOrEmpty(name)?"Профиль":name,nameRect.width-4,style),style);
            CouncilText(new Rect(r.x+80,r.y+43,r.width-85,30),hasProfile?"Открыть Тронный зал":"Войти в аккаунт",18,CitadelPale,align:TextAnchor.MiddleLeft);
        }
        if(CouncilTap("main.profile",r)){
            OpenAccountProfile();if(!hasProfile)OpenAccountSignIn();return;
        }
        CouncilText(l.title,"Castle Fight",45,CitadelIvory,true);
        var coins=l.coins;
        coins.xMin=Mathf.Max(coins.xMin,coins.xMax-202);
        CouncilText(coins,CitadelCurrency(AccountCoins),20,CitadelGold,false,false,TextAnchor.MiddleCenter);
        var friends=l.friends;
        if(campaignIcons)DrawAtlasIcon(2,new Rect(friends.x+7,friends.center.y-20,38,40));
        CouncilText(new Rect(friends.x+46,friends.y,98,friends.height),"Друзья",20,
            CouncilHot(friends)||AccountOverlayOpen?CitadelGold:CitadelIvory,true);
        if(HasNetworkProfile&&Event.current.type==EventType.Repaint){
            int pending=(socialState?["requests"] as JArray)?.Count(p=>(bool?)p["incoming"]==true)??0;
            pending+=(socialState?["conversations"] as JArray)?.Sum(p=>(int?)p["unread"]??0)??0;
            if(pending>0){
                Rect badge=new Rect(friends.x+27,friends.y+3,32,25);
                GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.72f,.235f,.138f),0,13);
                CouncilText(badge,Mathf.Min(pending,99).ToString(),15,Color.white,true);
            }
        }
        if(CouncilTap("account.friends",friends)){
            if(!HasNetworkProfile){OpenAccountProfile();OpenAccountSignIn();}
            else if(AccountOverlayOpen)CloseAccountOverlay();
            else OpenFriendsOverlay();
            return;
        }
        if(CouncilHot(l.settings))ResultGlow(l.settings.center.x,l.settings.center.y,96,96,new Color(1,.751f,.32f,.35f));
        CitadelGlyph("settings",new Rect(l.settings.center.x-19,l.settings.center.y-19,38,38),4);
        if(CouncilTap("main.settings",l.settings)){OpenSettings();return;}
        if(CouncilHot(l.quit))ResultGlow(l.quit.center.x,l.quit.center.y,96,96,new Color(1,.37f,.14f,.34f));
        CitadelGlyph("quit",new Rect(l.quit.center.x-16,l.quit.center.y-16,32,32),3);
        if(CouncilTap("main.quit",l.quit))Application.Quit();
        Fill(new Rect(r.x,l.headerBottom,l.quit.xMax-r.x,1),CitadelRule);
    }
    bool CitadelMode(CitadelLayout l,int index,string id,string titleText,string hint,int focus){
        var r=l.Mode(index);
        bool hot=index==focus;
        if(Event.current.type==EventType.Repaint){
            CitadelWash(r,hot?new Color(.82f,.529f,.196f,.43f):new Color(.013f,.058f,.086f,.63f));
            if(hot){
                Fill(new Rect(r.x,r.y,4,r.height),CitadelGold);
                CitadelWash(new Rect(r.x,r.y,r.width,1),CitadelRule);
                CitadelWash(new Rect(r.x,r.yMax-1,r.width,1),CitadelRule);
                ResultGlow(r.x+41,r.center.y,101,92,new Color(1,.64f,.22f,.13f));
            }
            var icon=new Rect(r.x+18,r.center.y-21,43,43);
            if(index==3){
                var medal=HallArt(ref hallMedal,"ThroneMedal");
                if(medal)GUI.DrawTexture(icon,medal,ScaleMode.ScaleToFit);
                else DrawAtlasIcon(1,icon);
            }else DrawAtlasIcon(index,icon);
            CouncilText(new Rect(r.x+82,r.center.y-36,r.width-86,41),titleText,28,hot?CitadelGold:CitadelIvory,true,false,TextAnchor.MiddleLeft);
            CouncilText(new Rect(r.x+82,r.center.y+3,r.width-86,33),hint,19,CitadelPale,align:TextAnchor.MiddleLeft);
        }
        return CouncilTap(id,r);
    }
    bool MainNavigationButton(string key,int index,string caption){
        var area=new CitadelLayout(CitadelSafe).Shortcut(index);
        bool hot=CouncilHot(area);
        if(hot)CitadelWash(area,new Color(.84f,.502f,.177f,.33f));
        CitadelGlyph(key,new Rect(area.x+10,area.center.y-16,32,32),index==1?5:9);
        CouncilText(new Rect(area.x+51,area.y,area.width-53,area.height),caption,20,hot?CitadelGold:CitadelIvory,
            true,false,TextAnchor.MiddleLeft);
        return CouncilTap("main."+key,area);
    }

    // One opt-in editorial slot in the existing release metadata. No extra
    // request, remote URL, image download or guessed news based on version.
    // Unknown, malformed, not yet live or expired entries leave no widget.
    static string CitadelString(JObject row,string field)=>row?[field]?.Type==JTokenType.String?(string)row[field]:"";
    static bool CitadelTime(JToken value,out DateTimeOffset instant){
        instant=default;
        if(value?.Type==JTokenType.Date){var raw=((JValue)value).Value;
            if(raw is DateTimeOffset dto){instant=dto;return true;}
            if(raw is DateTime dt){instant=new DateTimeOffset(dt);return true;}
            return false;}
        return value?.Type==JTokenType.String&&DateTimeOffset.TryParse((string)value,CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out instant);
    }
    void DrawCitadelNews(Rect r){
        if(!(availableRelease?["home_banner"] is JObject card))return;
        string kind=CitadelString(card,"kind"),titleText=CitadelString(card,"title_ru").Trim();
        if(titleText.Length==0||titleText.Length>48||titleText.Any(char.IsControl))return;
        var now=DateTimeOffset.UtcNow;
        if(!CitadelTime(card["starts_utc"],out var start)||!CitadelTime(card["ends_utc"],out var end)||now<start||now>=end)return;
        bool hero=kind=="hero";
        int race=hero?Array.IndexOf(VersusKeys,CitadelString(card,"race")):-1;
        string challenge=CitadelString(card,"challenge");
        var target=!hero&&kind=="event"&&challenge!=""?ProfileChallenges.FirstOrDefault(e=>(string)e["id"]==challenge):null;
        if(hero?(race<0||!RaceStaged(race)):target==null)return;
        bool hot=CouncilHot(r);
        CitadelWash(new Rect(r.x-55,r.y,r.width+55,r.height),new Color(.017f,.065f,.092f,.95f),true);
        Fill(new Rect(r.xMax-3,r.y,3,r.height),hot?CitadelIvory:CitadelGold);
        if(hero)CouncilSeal(RaceOfUnity(race),new Vector2(r.x+34,r.y+44),60,CitadelGold,Color.white);
        else DrawAtlasIcon(1,new Rect(r.x+17,r.y+19,40,40));
        CouncilText(new Rect(r.x+78,r.y+14,r.width-91,38),hero?"НОВЫЙ ГЕРОЙ":"СОБЫТИЕ",16,CitadelGold,true,false,TextAnchor.MiddleLeft);
        CouncilText(new Rect(r.x+78,r.y+45,r.width-100,72),titleText,24,CitadelIvory,true,true,TextAnchor.MiddleLeft);
        CouncilText(new Rect(r.x+78,r.yMax-42,r.width-100,35),hero?"В учебник  ›":"К испытанию  ›",18,
            hot?CitadelIvory:new Color(.474f,.872f,.836f),true,false,TextAnchor.MiddleLeft);
        if(!CouncilTap("main.news",r))return;
        if(hero){OpenGuide();GuideChooseRace(race);return;}
        OpenProgression(false);
        Workshop.siegeOnly=false;
        if(target.Parent==progression.Catalog["challenges"])progressionScroll.y=184*((JArray)target.Parent).IndexOf(target);
        else {
            bool expert=target.Parent==progression.Catalog["expert"];
            if(expert)lastExpertId=challenge;else lastEpochalId=challenge;
            OpenMythicTab(expert);ChooseMythicRace(target);
        }
    }
    void DrawCitadelNotice(){
        var l=new CitadelLayout(CitadelSafe);
        float left=l.Shortcut(1).xMax+14,right=l.resources.x-14;
        float width=Mathf.Min(492,right-left);
        var r=new Rect(Mathf.Clamp(l.safe.center.x-width*.5f,left,right-width),l.safe.yMax-78,width,62);
        Fill(r,new Color(.014f,.039f,.056f,.94f));
        CouncilText(new Rect(r.x+12,r.y+3,r.width-24,r.height-6),notice,18,CitadelIvory,false,true);
    }
    void DrawCitadelHome(){
        EnsureCampaignStyles();
        var l=new CitadelLayout(CitadelSafe);
        DrawCitadelWorld(l);
        DrawCitadelHeader(l);
        if(page!=Page.Main)return;
        CouncilText(l.modeLabel,"РЕЖИМЫ",16,CitadelGold,true,false,TextAnchor.MiddleLeft);
        int focus=RankedSearchActive?1:0;
        for(int i=0;i<4;i++)if(CouncilHot(l.Mode(i)))focus=i;
        if(CitadelMode(l,0,"main.play","Сражение",matchMode==3?"Полигон":matchMode==1?"Случайные расы":"Против бота",focus)){
            choosingBotRace=false;page=Page.Setup;return;
        }
        if(CitadelMode(l,1,"main.ranked","Рейтинг 1×1","Сетевая дуэль",focus)){OpenRankedHall();return;}
        if(CitadelMode(l,2,"main.network","Комнаты","Создать или войти",focus)){OpenNetwork();return;}
        int cleared=CloudProgression?0:progression?.CompletedCount??0;
        int total=(progression?.Catalog?["challenges"] as JArray)?.Count??0;
        if(CitadelMode(l,3,"main.challenges","Испытания",cleared>0&&total>0?"Пройдено "+cleared+" из "+total:"Выбрать задание",focus)){
            OpenProgression(false);return;
        }
        if(MainNavigationButton("viewer",0,"Песочница")){OpenSandbox();return;}
        if(MainNavigationButton("guide",1,"Учебник")){OpenGuide();return;}
        DrawMainStoreLinks();
        if(page!=Page.Main)return;
        DrawCitadelNews(l.news);
        if(page!=Page.Main)return;
        DrawReforgedMenuDownload(l.resources);
        if(!modelPreparationRunning&&(!modelPreparationAttempted||HdModels.Active))
            CouncilText(new Rect(l.resources.x,l.safe.yMax-45,l.resources.width,32),
                (Application.isMobilePlatform?"ANDROID":"WINDOWS")+"  "+Version,14,new Color(.7f,.777f,.785f,.87f),align:TextAnchor.MiddleRight);
        var dock=l.search;
        if(SocialNotificationVisible&&SocialNotificationRect.Overlaps(dock))
            dock.y=SocialNotificationRect.yMax+9;
        DrawHomeRankedSearch(dock);
    }
}
}
