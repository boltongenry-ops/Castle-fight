using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // The first three rows in FriendsGlyphs are literal Unicode reactions;
    // the final row contains white controls which take the colour of the UI.
    static readonly string[] FhEmoji={
        "😀","😂","😉","😍","😎","😅","😊","😆",
        "😭","😡","😮","🤔","😈","😜","😴","😘",
        "❤️","💔","🔥","⭐","⚡","👑","👍","🏆"
    };
    static readonly string[] FhEmojiNames={
        "Улыбка","До слёз","Подмигивание","Восторг","Круто","Пронесло","Радость","Смех",
        "Слёзы","Злость","Удивление","Хм…","Коварство","Дразнюсь","Сон","Поцелуй",
        "Сердце","Разбитое сердце","Огонь","Звезда","Молния","Корона","Класс","Кубок"
    };
    static readonly Color FhGold=new Color(1f,.807f,.449f);
    static readonly Color FhCream=new Color(1f,.963f,.869f);
    static readonly Color FhMuted=new Color(.771f,.833f,.820f);
    static readonly Color FhNight=new Color(.015f,.075f,.077f,.98f);
    static readonly Color FhInk=new Color(.095f,.061f,.019f);
    static readonly Color FhLine=new Color(.849f,.656f,.349f,.48f);
    Texture2D fhDusk,fhIcons,fhMetal,fhRule,fhSelection;
    Font fhFont;
    readonly Dictionary<(int,Color32,bool,TextAnchor),GUIStyle> fhStyles=new Dictionary<(int,Color32,bool,TextAnchor),GUIStyle>();
    GUIStyle FhStyle(int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){
        var key=(size,(Color32)color,bold,align);
        if(fhStyles.TryGetValue(key,out var s))return s;
        if(!fhFont)fhFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return fhStyles[key]=new GUIStyle{
            font=fhFont?fhFont:label.font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
            alignment=align,padding=new RectOffset(),wordWrap=false,richText=false,clipping=TextClipping.Clip,
            normal={textColor=color}};
    }
    void FhLabel(Rect r,string value,int size,Color ink,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){
        if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(value)||r.width<=0)return;
        var style=FhStyle(size,ink,bold,align);
        GUI.Label(r,FitAtlasLabel(value,r.width-1,style),style);
    }
    static Texture2D FhRamp(bool horizontal,Func<float,Color> sample){
        var map=new Texture2D(horizontal?128:1,horizontal?1:128,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var a=new Color[128];for(int i=0;i<128;i++)a[i]=sample(i/127f);
        map.SetPixels(a);map.Apply(false,true);return map;
    }
    void FhPaintInit(){
        if(!fhMetal){
            fhMetal=FhRamp(false,t=>Color.Lerp(new Color(.769f,.490f,.114f),new Color(1,.838f,.419f),t));
            fhRule=FhRamp(true,t=>new Color(1,.814f,.472f,Mathf.Pow(1-Mathf.Abs(2*t-1),.6f)));
            fhSelection=FhRamp(true,t=>new Color(.017f,.345f,.230f,.65f-.22f*t));
        }
        HallArt(ref fhDusk,"FriendsDusk");HallArt(ref fhIcons,"FriendsGlyphs");
    }
    void DisposeFriendInk(){
        foreach(var tex in new[]{fhDusk,fhIcons,fhMetal,fhRule,fhSelection})if(tex)Destroy(tex);
        fhStyles.Clear();
    }
    static void FhBox(Rect r,Color color,float radius=0,float stroke=0,Texture tex=null){
        if(Event.current.type!=EventType.Repaint||r.width<=0||r.height<=0)return;
        GUI.DrawTexture(r,tex?tex:Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,stroke,radius);
    }
    static Rect FhInset(Rect r,float a)=>new Rect(r.x+a,r.y+a,r.width-2*a,r.height-2*a);
    static Rect FhSquare(Vector2 center,float size)=>new Rect(center.x-size*.5f,center.y-size*.5f,size,size);
    void FhIcon(Rect square,int index,Color ink){
        if(Event.current.type!=EventType.Repaint)return;
        if(!fhIcons){
            if(index<24)FhLabel(square,FhEmojiNames[index],12,FhCream,false,TextAnchor.MiddleCenter);
            else CouncilText(square,new[]{"Эм.","Ок","+","Поиск","Назад",">","Вниз","×"}[index-24],14,ink,true);
            return;
        }
        var c=GUI.color;GUI.color=c*ink;
        GUI.DrawTextureWithTexCoords(square,fhIcons,new Rect((index%8)/8f,1f-(index/8+1)/4f,1f/8,1f/4),true);
        GUI.color=c;
    }
    void FhDivider(float x,float y,float width,bool gem=true){
        FhBox(new Rect(x,y,width,1.8f),Color.white,0,0,fhRule);
        if(!gem||Event.current.type!=EventType.Repaint)return;
        var center=new Vector2(x+width*.5f,y+.9f);
        var old=GUI.matrix;
        GUI.matrix=old*Matrix4x4.TRS(new Vector3(center.x,center.y,0),Quaternion.Euler(0,0,45),Vector3.one)
            *Matrix4x4.Translate(new Vector3(-center.x,-center.y,0));
        FhBox(FhSquare(center,10),FhGold);FhBox(FhSquare(center,5),FhNight);
        GUI.matrix=old;
    }
    void FhButtonSkin(Rect r,bool prime,bool lit=true){
        bool hot=lit&&CouncilHot(r);
        FhBox(new Rect(r.x,r.y+4,r.width,r.height),new Color(0,0,0,.37f),10);
        if(prime){
            FhBox(r,lit?(hot?Color.white:new Color(1,.97f,.92f)):new Color(.77f,.76f,.73f),10,0,fhMetal);
            FhBox(FhInset(r,1),new Color(1,.889f,.614f),9,1.6f);
            FhBox(FhInset(r,4),new Color(.586f,.319f,.075f,.65f),6,.95f);
        }else{
            FhBox(r,hot?new Color(.053f,.218f,.192f):FhNight,10);
            FhBox(r,lit?FhGold:FhLine,10,1.3f);
        }
    }
    // Render clipped text inside groups. Pointer events use only absolute
    // safe-area coordinates. IMGUI re-clips mousePosition on EndGroup and
    // otherwise a scaled window can lose hits in the following pane.
    Rect fhClip;
    void FhBeginView(Rect view){
        fhClip=view;
        if(Event.current.type==EventType.Repaint)GUI.BeginGroup(view);
    }
    void FhEndView(){
        if(Event.current.type==EventType.Repaint)GUI.EndGroup();
        fhClip=default;
    }
    string fhPress="";
    bool FhTap(string id,Rect r,bool live=true){
        if(r.width<1||r.height<1)return false;
        var e=Event.current;
        if(fhClip.width>0&&e.type!=EventType.Repaint){
            r.position+=fhClip.position;
            if(!fhClip.Contains(e.mousePosition))r.position=new Vector2(-9000,-9000);
        }
        if(e.type==EventType.MouseDown&&r.Contains(e.mousePosition))fhPress=live?id:"";
        bool synthetic=pendingTestAction==id;
        bool enabled=GUI.enabled;GUI.enabled=enabled&&live;
        bool click=Button(id,r,"",false,GUIStyle.none);GUI.enabled=enabled;
        if(!click||!live||!enabled||(!synthetic&&(fhPress!=id||socialTouchMoved)))return false;
        fhPress="";PlayUiSound(UiSfx.Click);return true;
    }
    bool FhAction(string id,Rect r,string caption,bool prime=false,bool enabled=true,int fontSize=20){
        FhButtonSkin(r,prime,enabled);
        FhLabel(FhInset(r,5),caption,fontSize,prime?FhInk:enabled?FhCream:FhMuted,true,TextAnchor.MiddleCenter);
        return FhTap(id,r,enabled);
    }
    void FhPortrait(Rect r,JToken who){
        if(Event.current.type!=EventType.Repaint)return;
        FhBox(new Rect(r.x,r.y+3,r.width,r.height),new Color(0,0,0,.55f),r.width*.5f);
        FhBox(r,Color.white,r.width*.5f,0,fhMetal);
        FhBox(FhInset(r,1.8f),FhNight,r.width*.5f);
        var img=AccountAvatar(who);
        bool emblem=string.IsNullOrEmpty((string)who?["avatar_ref"]);
        if(img){
            Rect a=FhInset(r,emblem?r.width*.114f:2);
            GUI.DrawTexture(a,img,ScaleMode.ScaleAndCrop,true,0,Color.white,0,a.width/2);
        }else{
            string name=(string)who?["name"]??"";
            CouncilText(r,name.Length>0?StringInfo.GetNextTextElement(name).ToUpperInvariant():"?",Mathf.RoundToInt(r.width*.54f),FhGold,true);
        }
    }
    void FhBadge(Rect r,int count){
        if(count<=0)return;
        FhBox(new Rect(r.x,r.y+2,r.width,r.height),new Color(0,0,0,.6f),r.height/2);
        FhBox(r,Color.white,r.height/2,0,fhMetal);
        FhBox(r,new Color(1,.867f,.531f),r.height/2,1.3f);
        FhLabel(r,count>99?"99+":count.ToString(),Mathf.RoundToInt(r.height*(count>99?.41f:count>9?.51f:.61f)),FhInk,true,TextAnchor.MiddleCenter);
    }
    void FhPresence(Rect r,JToken who,int fontSize){
        bool online=(bool?)who?["online"]==true;
        string mode=(string)who?["activity"]??"";
        bool busy=mode=="playing"||mode=="challenge"||mode=="solo";
        var c=!online?new Color(.597f,.619f,.620f):busy?new Color(1,.742f,.041f):
            mode=="room"?new Color(.096f,.712f,.996f):new Color(.111f,.927f,.282f);
        float d=fontSize*.65f;
        FhBox(new Rect(r.x,r.center.y-d/2,d,d),c,d/2);
        string status=online&&mode=="menu"?"Онлайн":AccountPeerStatus(who);
        if(!online&&r.width<320)status="Офлайн";
        r.xMin+=d+9;FhLabel(r,status,fontSize,online?FhCream:FhMuted);
    }

    // Do not hand a missing glyph to the game's historic font. Each run carries
    // UTF-16 offsets so Android selection and the desktop caret share one map.
    static int FhReaction(string cluster){
        string key=cluster.TrimEnd('\uFE0F','\uFE0E');
        if(key=="❤"||key=="♥")return 16;
        if(key=="🙂"||key=="☺"||key=="😄"||key=="😃")return 6;
        if(key=="🤣")return 1;
        if(key=="😢")return 8;
        if(key=="😠")return 9;
        if(key=="😲")return 10;
        if(key=="✨"||key=="★")return 19;
        if(key.StartsWith("👍",StringComparison.Ordinal))return 22;
        return Array.IndexOf(FhEmoji,key);
    }
    static int FhNext(string s,int i){
        int n=i+1;if(n<s.Length&&char.IsSurrogatePair(s,i))n++;
        while(n<s.Length){
            if(s[n]=='\uFE0F'||s[n]=='\uFE0E'||CharUnicodeInfo.GetUnicodeCategory(s,n)==UnicodeCategory.NonSpacingMark){n++;continue;}
            if(char.IsSurrogatePair(s,n)&&char.ConvertToUtf32(s,n)>=0x1f3fb&&char.ConvertToUtf32(s,n)<=0x1f3ff){n+=2;continue;}
            if(s[n]=='\u200D'&&n+1<s.Length){n++;n+=char.IsSurrogatePair(s,n)?2:1;continue;}
            break;
        }
        return n;
    }
    static int FhBoundary(string s,int pos,bool forward=false){
        if(pos<=0||s.Length==0)return 0;
        if(pos>=s.Length)return s.Length;
        int n=0;while(n<pos){int to=FhNext(s,n);if(to>pos)return forward?to:n;n=to;}
        return n;
    }
    static string FhPlain(string s){
        if(string.IsNullOrEmpty(s))return "";
        var text=new StringBuilder();
        for(int i=0;i<s.Length;){
            int next=FhNext(s,i);string unit=s.Substring(i,next-i);int icon=FhReaction(unit);
            text.Append(icon>=0?"["+FhEmojiNames[icon]+"]":char.IsSurrogate(s[i])?"[эмодзи]":unit);i=next;
        }
        return text.ToString();
    }
    sealed class FhRun{
        public int start,end,icon;
        public float x,y,w;
        public string text;
    }
    sealed class FhShape{
        public readonly List<FhRun> pieces=new List<FhRun>();
        public float w,h,line;
        public GUIStyle face;
        public float Caret(int p){
            foreach(var run in pieces){
                if(p<=run.start)return run.x;
                if(p>=run.end)continue;
                if(run.icon>=0||run.text.Length!=run.end-run.start)return run.x;
                return run.x+face.CalcSize(new GUIContent(run.text.Substring(0,p-run.start))).x;
            }
            return w;
        }
        public void Paint(Rect area,float shift=0){
            if(Event.current.type!=EventType.Repaint)return;
            foreach(var run in pieces){
                float x=area.x+run.x-shift,y=area.y+run.y;
                if(x>=area.xMax||x+run.w<=area.x)continue;
                if(run.icon>=0)FhIcon(new Rect(x+1,y+(line-run.w)/2+1,run.w-2,run.w-2),run.icon,Color.white);
                else GUI.Label(new Rect(x,y,run.w+3,line),run.text,face);
            }
        }
        readonly PcGame owner;
        public FhShape(PcGame game){owner=game;}
        void FhIcon(Rect r,int i,Color c)=>owner.FhIcon(r,i,c);
    }
    FhShape FhCompose(string s,GUIStyle style,float width=100000f){
        s=s??"";
        float line=Mathf.Ceil(style.fontSize*1.34f);
        var shape=new FhShape(this){line=line,h=line,face=style};
        float x=0,y=0;
        void Wrap(){x=0;y+=line;shape.h=y+line;}
        void Put(int a,int b,string v,int icon,float advance){
            if(x>0&&x+advance>width+.25f)Wrap();
            shape.pieces.Add(new FhRun{start=a,end=b,text=v,icon=icon,x=x,y=y,w=advance});
            x+=advance;shape.w=Mathf.Max(shape.w,x);
        }
        var content=new GUIContent();float Measure(string v){content.text=v;return style.CalcSize(content).x;}
        float space=Measure("n n")-Measure("nn");
        for(int i=0;i<s.Length;){
            int start=i,stop=FhNext(s,i);
            string token=s.Substring(i,stop-i);
            int reaction=FhReaction(token);
            if(reaction>=0){Put(i,stop,"",reaction,line);i=stop;continue;}
            if(char.IsWhiteSpace(s[i])){
                if(s[i]=='\n'&&width<100000f)Wrap();
                else if(x>0||width>=100000f)Put(i,stop," ",-1,space);
                i=stop;continue;
            }
            if(char.IsSurrogate(s[i])||!style.font.HasCharacter(s[i])){
                var v="[U+"+(char.IsSurrogatePair(s,i)?char.ConvertToUtf32(s,i):(int)s[i]).ToString("X")+"]";
                Put(i,stop,v,-1,Measure(v));i=stop;continue;
            }
            i=stop;
            while(i<s.Length&&!char.IsWhiteSpace(s[i])&&!char.IsSurrogate(s[i])&&
                  style.font.HasCharacter(s[i])&&FhReaction(s.Substring(i,FhNext(s,i)-i))<0)i=FhNext(s,i);
            var word=s.Substring(start,i-start);float w=Measure(word);
            if(w<=width){Put(start,i,word,-1,w);continue;}
            // A 500-character URL or unbroken tag must still fit a narrow bubble.
            if(x>0)Wrap();
            int j=start;
            while(j<i){
                int lo=j+1,hi=i;
                while(lo<hi){int m=(lo+hi+1)/2;if(Measure(s.Substring(j,m-j))<=width)lo=m;else hi=m-1;}
                string chunk=s.Substring(j,lo-j);Put(j,lo,chunk,-1,Measure(chunk));j=lo;
            }
        }
        return shape;
    }
}
}
