using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    const string FhDraftId="hub.chat.draft",FhFindId="social.search.input";
    const int FhLimit=500;
    sealed class FhDraft{
        public string text;
        public int caret,anchor;
    }
    readonly Dictionary<string,FhDraft> fhDrafts=new Dictionary<string,FhDraft>();
    int fhCaret,fhAnchor;
    // The IMGUI name can be empty during KeyDown while a lobby below the
    // drawer draws a different number of controls on Repaint. Trust only
    // the ID previously observed on this editor and still holding focus.
    int fqDraftControl;
    bool FqDraftFocused=>fqQuick&&fqDraftControl!=0&&GUIUtility.keyboardControl==fqDraftControl;
    bool fhFocus,fhRefocus,fhPicker,fhWantPicker,fhOverrideIme;
    bool fhPreviousHide;
    float fhPickerTime,fhImeClosed,fhOffset;
    GUIStyle fhEditStyle;
    FhShape fhDraftLayout;
    string fhDrawn;
    void FhSaveDraft(){
        FhReadKeyboard();
        if(string.IsNullOrEmpty(socialPeer))return;
        if(socialDraft=="")fhDrafts.Remove(socialPeer);
        else fhDrafts[socialPeer]=new FhDraft{text=socialDraft,caret=fhCaret,anchor=fhAnchor};
    }
    void FhRestoreDraft(string peer){
        fqDraftControl=0;
        fhDrafts.TryGetValue(peer,out var saved);
        socialDraft=saved?.text??"";fhCaret=saved?.caret??0;fhAnchor=saved?.anchor??0;
        fhFocus=fhRefocus=false;fhOffset=0;fhDrawn=null;
    }
    void FhReleaseInput(){
        fqDraftControl=0;
        FhReadKeyboard();CloseAccountKeyboard();
        if(fhOverrideIme){TouchScreenKeyboard.hideInput=fhPreviousHide;fhOverrideIme=false;}
        fhFocus=fhRefocus=false;
        if(Event.current!=null)GUI.FocusControl(null);
    }
    void FhHidePanels(){
        FhReleaseInput();fhPicker=fhWantPicker=false;
        if(!string.IsNullOrEmpty(socialStickerPeer)){socialStickerPeer="";showStickerPicker=false;}
    }
    static string FhClean(string value,int limit){
        var b=new StringBuilder(Math.Min(limit,value?.Length??0));
        if(value!=null)for(int i=0;i<value.Length&&b.Length<limit;){
            int end=FhNext(value,i);
            if(end-i>limit-b.Length)break;
            if(!char.IsControl(value[i])&&(!char.IsSurrogate(value[i])||char.IsSurrogatePair(value,i)))
                b.Append(value,i,end-i);
            else if(value[i]=='\n'||value[i]=='\t')b.Append(' ');
            i=end;
        }
        return b.ToString();
    }
    bool FhInsert(int index){
        if(index<0||index>=FhEmoji.Length)return false;
        int from=FhBoundary(socialDraft,Math.Min(fhCaret,fhAnchor));
        int to=FhBoundary(socialDraft,Math.Max(fhCaret,fhAnchor),true);
        string icon=FhEmoji[index];
        if(socialDraft.Length-(to-from)+icon.Length>FhLimit){
            FhHint("Для этого эмодзи не хватает места · 500");return false;
        }
        socialDraft=socialDraft.Remove(from,to-from).Insert(from,icon);
        fhCaret=fhAnchor=from+icon.Length;fhDrawn=null;
        fhRefocus=!Application.isMobilePlatform;
        return true;
    }
    void FhOpenKeyboard(bool search){
        if(!Application.isMobilePlatform)return;
        FhReleaseInput();fhPicker=fhWantPicker=false;
        string value=search?socialSearch:socialDraft;
        accountKeyboardId=search?FhFindId:FhDraftId;
        fhPreviousHide=TouchScreenKeyboard.hideInput;
        fhOverrideIme=true;TouchScreenKeyboard.hideInput=true;
        accountKeyboard=TouchScreenKeyboard.Open(value,TouchScreenKeyboardType.Default,false,false,false,false,
            search?"Поиск по нику":"Сообщение",search?24:FhLimit);
        if(!search&&accountKeyboard!=null&&accountKeyboard.canSetSelection)
            accountKeyboard.selection=new RangeInt(Math.Min(fhCaret,fhAnchor),Math.Abs(fhCaret-fhAnchor));
    }
    bool FhOwnKeyboard=>accountKeyboard!=null&&(accountKeyboardId==FhFindId||accountKeyboardId==FhDraftId);
    void FhReadKeyboard(){
        if(!FhOwnKeyboard)return;
        bool search=accountKeyboardId==FhFindId;
        var state=accountKeyboard.status;
        string value=FhClean(accountKeyboard.text,search?24:FhLimit);
        if(search){
            if(value!=socialSearch)FhQueryChanged(value);
        }else{
            socialDraft=value;
            if(accountKeyboard.canGetSelection){
                var selection=accountKeyboard.selection;
                fhCaret=FhBoundary(socialDraft,selection.start+selection.length,true);
                fhAnchor=FhBoundary(socialDraft,selection.start);
            }else fhCaret=fhAnchor=value.Length;
        }
        if(state==TouchScreenKeyboard.Status.Visible)return;
        accountKeyboard=null;accountKeyboardId=null;
        if(fhOverrideIme){TouchScreenKeyboard.hideInput=fhPreviousHide;fhOverrideIme=false;}
        if(search&&state==TouchScreenKeyboard.Status.Done)FhSearchNow();
    }

    // Android reports zero for TouchScreenKeyboard.area. Sample the decor on
    // the UI thread, not the Unity render thread. Cache only a height fraction.
#if UNITY_ANDROID && !UNITY_EDITOR
    volatile float fhImeFraction;
    volatile bool fhImeBusy;
    float fhImeSample;
    void FhMeasureAndroid(){
        if(fhImeBusy||Time.realtimeSinceStartup<fhImeSample)return;
        fhImeSample=Time.realtimeSinceStartup+.08f;
        fhImeBusy=true;
        try{
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity")){
                activity.Call("runOnUiThread",new AndroidJavaRunnable(()=>{
                    try{
                        using(var p=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using(var a=p.GetStatic<AndroidJavaObject>("currentActivity"))
                        using(var window=a.Call<AndroidJavaObject>("getWindow"))
                        using(var decor=window.Call<AndroidJavaObject>("getDecorView"))
                        using(var visible=new AndroidJavaObject("android.graphics.Rect"))
                        using(var version=new AndroidJavaClass("android.os.Build$VERSION")){
                            decor.Call("getWindowVisibleDisplayFrame",visible);
                            int full=decor.Call<int>("getHeight");
                            int inset=Math.Max(0,full-visible.Get<int>("bottom"));
                            if(version.GetStatic<int>("SDK_INT")>=30){
                                using(var type=new AndroidJavaClass("android.view.WindowInsets$Type"))
                                using(var wi=decor.Call<AndroidJavaObject>("getRootWindowInsets")){
                                    if(wi!=null){
                                        int flag=type.CallStatic<int>("ime");
                                        using(var ime=wi.Call<AndroidJavaObject>("getInsets",flag))
                                            inset=Math.Max(inset,ime.Get<int>("bottom"));
                                    }
                                }
                            }
                            fhImeFraction=full>0?Math.Min(.86f,(float)inset/full):0;
                        }
                    }catch(Exception){fhImeFraction=0;}
                    finally{fhImeBusy=false;}
                }));
            }
        }catch(Exception){fhImeFraction=0;fhImeBusy=false;}
    }
#endif
    float FhKeyboardPixels(){
        bool active=FhOwnKeyboard||TouchScreenKeyboard.visible;
        if(!active&&(!fhWantPicker||Time.realtimeSinceStartup-fhImeClosed>.42f))return 0;
        float pixels=TouchScreenKeyboard.area.height;
#if UNITY_ANDROID && !UNITY_EDITOR
        FhMeasureAndroid();
        if(fhImeFraction>.12f)pixels=Mathf.Max(pixels,fhImeFraction*Screen.height);
#endif
        // First animation frame or a keyboard that reports no insets.
        if(active&&pixels<=1)pixels=Screen.height*.54f;
        return pixels;
    }
    void FhTogglePicker(){
        bool hide=fhPicker||fhWantPicker;
        bool had=FhOwnKeyboard||TouchScreenKeyboard.visible;
        FhReleaseInput();
        fhWantPicker=!hide&&had;
        fhPicker=!hide&&!had;
        fhImeClosed=fhPickerTime=Time.realtimeSinceStartup;
    }
    // Unity 6 TextEditor works in rendered character indices; transport,
    // draft state and the platform keyboard use UTF-16 offsets.
    static int FhNativeIndex(string value,int offset){
        int n=0;
        for(int i=0;i<offset&&i<value.Length;n++)i=FhNext(value,i);
        return n;
    }
    static int FhStringIndex(string value,int index){
        int i=0;
        for(int n=0;n<index&&i<value.Length;n++)i=FhNext(value,i);
        return i;
    }
    // Do not let a cursor, selection or delete split an icon, variation
    // selector or multi-part pasted emoji. Word shortcuts still use IMGUI.
    bool FhNavigate(Event e){
        if(e.type!=EventType.KeyDown||!string.IsNullOrEmpty(Input.compositionString))return false;
        int n=socialDraft.Length;
        if((e.control||e.command)&&e.keyCode==KeyCode.A){fhCaret=n;fhAnchor=0;}
        else if(e.control||e.command||e.alt)return false;
        else{
            bool collapse=!e.shift&&fhAnchor!=fhCaret;
            switch(e.keyCode){
                case KeyCode.LeftArrow: fhCaret=collapse?Math.Min(fhCaret,fhAnchor):FhBoundary(socialDraft,fhCaret-1);break;
                case KeyCode.RightArrow: fhCaret=collapse?Math.Max(fhCaret,fhAnchor):FhBoundary(socialDraft,fhCaret+1,true);break;
                case KeyCode.Home: fhCaret=0;break;
                case KeyCode.End: fhCaret=n;break;
                default:return false;
            }
            if(!e.shift)fhAnchor=fhCaret;
        }
        e.Use();return true;
    }
    void FhInputField(Rect r,bool mobile){
        var e=Event.current;
        int size=fqQuick?(mobile?29:20):mobile?32:24;
        var style=FhStyle(size,Color.white);
        if(fhDrawn!=socialDraft||fhDraftLayout==null||fhDraftLayout.face!=style){
            fhDraftLayout=FhCompose(socialDraft,style);fhDrawn=socialDraft;
        }
        FhShape layout=fhDraftLayout;
        bool focused=Application.isMobilePlatform?FhOwnKeyboard&&accountKeyboardId==FhDraftId:
            GUI.GetNameOfFocusedControl()==FhDraftId||FqDraftFocused;
        if(!Application.isMobilePlatform){
            if(focused&&FhNavigate(e))fhRefocus=true;
            if(focused&&e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)
               &&string.IsNullOrEmpty(Input.compositionString)){
                e.Use();FhSend();fhRefocus=true;
            }
            if(focused&&e.type==EventType.KeyDown&&!e.control&&!e.alt&&!e.command&&
               (e.keyCode==KeyCode.Backspace||e.keyCode==KeyCode.Delete)&&string.IsNullOrEmpty(Input.compositionString)){
                int from=FhBoundary(socialDraft,Math.Min(fhCaret,fhAnchor));
                int to=FhBoundary(socialDraft,Math.Max(fhCaret,fhAnchor),true);
                if(from==to){
                    if(e.keyCode==KeyCode.Backspace)from=FhBoundary(socialDraft,from-1);
                    else to=FhBoundary(socialDraft,to+1,true);
                }
                socialDraft=socialDraft.Remove(from,to-from);
                fhCaret=fhAnchor=from;fhRefocus=true;e.Use();
            }
            if(fhEditStyle==null||fhEditStyle.fontSize!=size)
                fhEditStyle=new GUIStyle(style){clipping=TextClipping.Clip};
            bool pointer=(e.type==EventType.MouseDown||e.type==EventType.MouseDrag)&&r.Contains(e.mousePosition);
            bool start=e.type==EventType.MouseDown&&!e.shift;
            bool explicitEdit=pointer||e.type==EventType.KeyDown||e.type==EventType.ExecuteCommand;
            float hit=e.mousePosition.x-r.x+fhOffset;
            // Keep the native editor for clipboard, IME, word movement and undo.
            // Paint its selection and content ourselves, including the colour atlas.
            GUI.SetNextControlName(FhDraftId);
            var saved=GUI.color;string edited;
            try{GUI.color=Color.clear;edited=GUI.TextField(r,socialDraft,FhLimit+2,fhEditStyle);}
            finally{GUI.color=saved;}
            if(!fhRefocus&&edited!=socialDraft)socialDraft=FhClean(edited,FhLimit);
            if(fhRefocus)GUI.FocusControl(FhDraftId);
            focused=GUI.GetNameOfFocusedControl()==FhDraftId;
            if(fqQuick){
                if(focused)fqDraftControl=GUIUtility.keyboardControl;
                else if(FqDraftFocused)focused=true;
                else fqDraftControl=0;
            }
            if(focused){
                var editor=GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl) as TextEditor;
                if(editor!=null){
                    // Unity sometimes selects everything on the repaint *after*
                    // FocusControl. The stored selection owns passive frames.
                    if(!fhRefocus&&explicitEdit){
                        if(pointer&&e.clickCount<=1){
                            int i=0;
                            while(i<socialDraft.Length){
                                int next=FhNext(socialDraft,i);
                                if(hit<(layout.Caret(i)+layout.Caret(next))*.5f)break;
                                i=next;
                            }
                            fhCaret=i;
                            if(start)fhAnchor=i;
                        }else{
                            int pos=FhStringIndex(socialDraft,editor.cursorIndex);
                            fhCaret=FhBoundary(socialDraft,pos,pos>fhCaret);
                            fhAnchor=editor.cursorIndex==editor.selectIndex?fhCaret:
                                FhBoundary(socialDraft,FhStringIndex(socialDraft,editor.selectIndex));
                        }
                    }
                    fhRefocus=false;
                    if(editor.text!=socialDraft)editor.text=socialDraft;
                    int caretIndex=FhNativeIndex(socialDraft,fhCaret);
                    int anchorIndex=fhAnchor==fhCaret?caretIndex:FhNativeIndex(socialDraft,fhAnchor);
                    if(editor.cursorIndex!=caretIndex)editor.cursorIndex=caretIndex;
                    if(editor.selectIndex!=anchorIndex)editor.selectIndex=anchorIndex;
                }
            }
        }else if(FhTap(FhDraftId,r)){
            FhOpenKeyboard(false);focused=true;
        }
        fhFocus=focused;
        if(e.type!=EventType.Repaint)return;
        if(fhDrawn!=socialDraft){layout=fhDraftLayout=FhCompose(socialDraft,style);fhDrawn=socialDraft;}
        float caret=layout.Caret(fhCaret),other=layout.Caret(fhAnchor);
        fhOffset=Mathf.Clamp(fhOffset,Mathf.Max(0,caret-r.width+5),Mathf.Max(0,Mathf.Min(caret,layout.w-r.width+5)));
        GUI.BeginGroup(r);
        try{
            var area=new Rect(0,(r.height-layout.line)*.5f,r.width,layout.line);
            if(focused&&fhCaret!=fhAnchor)FhBox(new Rect(Mathf.Min(caret,other)-fhOffset,area.y,Mathf.Abs(caret-other),layout.line),new Color(.14f,.58f,.54f,.6f),3);
            if(socialDraft.Length==0)FhLabel(area,"Сообщение",size,new Color(.654f,.712f,.706f));
            else layout.Paint(area,fhOffset);
            if(focused&&fhCaret==fhAnchor&&Time.realtimeSinceStartup%1.1f<.64f)FhBox(new Rect(caret-fhOffset,area.y+2,2,layout.line-4),FhGold);
        }finally{GUI.EndGroup();}
    }
    void FhComposer(Rect bar,bool mobile){
        float gap=mobile?14:10,side=fqQuick?(mobile?91:58):mobile?103:78,smile=fqQuick?(mobile?88:53):mobile?110:74;
        Rect send=new Rect(bar.xMax-side,bar.y,side,bar.height);
        Rect input=new Rect(bar.x,bar.y,bar.width-side-gap,bar.height);
        Rect icon=new Rect(input.x,input.y,smile,input.height);
        bool showCount=socialDraft.Length>=440;
        Rect entry=new Rect(icon.xMax+16,input.y+2,input.width-smile-29-(showCount?106:0),input.height-4);
        FhBox(input,new Color(.015f,.074f,.074f,.953f),11);
        FhBox(input,fhFocus?new Color(1,.868f,.570f):FhGold,11,1.8f);
        FhBox(new Rect(icon.xMax,icon.y+12,1.2f,icon.height-24),FhLine);
        if(showCount)FhLabel(new Rect(input.xMax-114,input.y,104,input.height),socialDraft.Length+"/500",mobile?23:18,
            socialDraft.Length>=FhLimit?new Color(1,.49f,.31f):FhMuted,false,TextAnchor.MiddleRight);
        FhInputField(entry,mobile);
        if(fhPicker)FhBox(FhInset(icon,7),new Color(.072f,.279f,.226f),10);
        FhIcon(FhSquare(icon.center,fqQuick?(mobile?56:35):mobile?64:44),24,FhGold);
        if(FhTap("hub.chat.emoji",icon))FhTogglePicker();
        bool available=FhCanSend;
        FhButtonSkin(send,true,available||string.IsNullOrWhiteSpace(socialDraft));
        FhIcon(FhSquare(send.center,fqQuick?(mobile?50:34):mobile?56:41),25,FhInk);
        if(FhTap("hub.chat.send",send,available))FhSend();
    }
    void FhPalette(Rect r,bool mobile){
        float progress=Mathf.Clamp01((Time.realtimeSinceStartup-fhPickerTime)*6.5f);
        float offset=1-Mathf.SmoothStep(0,1,progress);
        if(mobile)r.y+=offset*22;else r.x+=offset*28;
        FhBox(r,new Color(.016f,.083f,.085f,.989f),14);
        FhBox(r,FhLine,14,1.5f);
        float head=mobile?68:59;
        FhLabel(new Rect(r.x+18,r.y,mobile?280:116,head),"Эмодзи",mobile?29:22,FhCream,true);
        Rect close=new Rect(r.xMax-(mobile?74:55),r.y+2,mobile?68:52,head-4);
        FhIcon(FhSquare(close.center,mobile?38:29),31,FhGold);
        if(FhTap("hub.emoji.close",close)){fhPicker=false;return;}
        Rect stickers=mobile?new Rect(close.x-204,r.y+5,186,head-10):new Rect(r.x+14,r.yMax-67,r.width-28,51);
        if(FhAction("dm.stickers",stickers,"Стикеры",false,true,mobile?26:19)){
            FhReleaseInput();fhPicker=false;socialStickerPeer=socialPeer;showStickerPicker=true;return;
        }
        FhDivider(r.x+4,r.y+head,r.width-8,false);
        int cols=mobile?12:4;
        float cell=(r.width-18)/cols;
        float height=Mathf.Min(mobile?92:69,(r.height-head-(mobile?15:86))/(FhEmoji.Length/cols));
        for(int i=0;i<FhEmoji.Length;i++){
            Rect slot=new Rect(r.x+9+i%cols*cell,r.y+head+6+i/cols*height,cell,height);
            if(CouncilHot(slot))FhBox(FhInset(slot,2),new Color(.072f,.279f,.226f),10);
            FhIcon(FhSquare(slot.center,Mathf.Min(slot.width,slot.height)*(mobile?.84f:.86f)),i,Color.white);
            if(FhTap("hub.emoji."+i,slot))FhInsert(i);
        }
    }
}
}
