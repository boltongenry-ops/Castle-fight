using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class PcGame {
    // Drawing helpers are shared with Friends. The log, draft, recipient, focus,
    // keyboard and the WebSocket request are separate from private messages.
    GUIStyle rbField;
    int rbChatFocus;
    readonly List<FhShape> rbBodies=new List<FhShape>(40);
    JToken rbLast;
    float rbRoomWidth,rbMessageHeight;
    string RbEntry(string id,Rect rect,string value,int limit,string placeholder){
        if(rbField==null){
            rbField=new GUIStyle(FhStyle(21,CitadelIvory)){padding=new RectOffset(14,14,3,3),richText=false};
            rbField.focused.textColor=rbField.active.textColor=rbField.hover.textColor=CitadelIvory;
        }
        bool focused=GUI.GetNameOfFocusedControl()==id||accountKeyboardId==id;
        FhBox(rect,new Color(.017f,.061f,.063f,.9f),10);
        FhBox(rect,focused?RbHoney:RbLine,10,1.35f);
        if(!GUI.enabled||AccountOverlayOpen||Avatars.open||Event.current.type==EventType.Ignore){
            FhLabel(FhInset(rect,12),string.IsNullOrEmpty(value)?placeholder:value,20,RbFaint);return value;
        }
        var previous=menuInput;
        try{
            menuInput=rbField;
            bool pointer=!Application.isMobilePlatform&&Event.current.type==EventType.MouseDown&&rect.Contains(Event.current.mousePosition);
            string result=AccountText(id,rect,value??"",limit,false,placeholder)??"";
            if(!Application.isMobilePlatform&&id=="network.chat.input"){
                if(pointer)GUI.FocusControl(id);
                bool current=GUI.GetNameOfFocusedControl()==id;
                if(current||pointer)rbChatFocus=GUIUtility.keyboardControl;
                else if(rbChatFocus!=GUIUtility.keyboardControl)rbChatFocus=0;
            }
            if(!Application.isMobilePlatform&&result.Length==0&&!focused)
                FhLabel(new Rect(rect.x+15,rect.y+1,rect.width-29,rect.height-2),placeholder,20,RbFaint);
            if(result.Length>limit)result=result.Substring(0,FhBoundary(result,limit));
            return result;
        }finally{menuInput=previous;}
    }
    void RbMeasureChat(float width){
        JToken last=roomMessages.Last;
        if(rbLast==last&&rbBodies.Count==roomMessages.Count&&Mathf.Abs(width-rbRoomWidth)<.25f)return;
        rbLast=last;rbRoomWidth=width;rbBodies.Clear();rbMessageHeight=0;
        var style=FhStyle(21,CitadelIvory);
        foreach(var item in roomMessages){
            var shape=FhCompose((string)item["text"]??"",style,width-25);
            rbBodies.Add(shape);rbMessageHeight+=shape.h+48;
        }
    }
    bool RbChat(RbLayout l){
        var chat=l.chat;
        var voiceButton=new Rect(l.end-67,l.top+86,65,66);
        CouncilText(new Rect(l.chatX+8,l.top+81,chat.width-100,72),"Чат лобби",31,CitadelIvory,true,false,TextAnchor.MiddleLeft);
        if(!micToolbarIcon)micToolbarIcon=ToolbarGlyph(true);
        if(Event.current.type==EventType.Repaint){
            if(CouncilHot(voiceButton))ResultGlow(voiceButton.center.x,voiceButton.center.y,69,67,new Color(.98f,.7f,.21f,.31f));
            GUI.DrawTexture(FhSquare(voiceButton.center,41),micToolbarIcon,ScaleMode.ScaleToFit);
            if(voice!=null&&voice.Connected)FhBox(new Rect(voiceButton.xMax-10,voiceButton.y+5,11,11),
                voice.MicrophoneEnabled?RbGreen:RbHoney,6);
        }
        if(RbTap("network.voice",voiceButton)){CloseAccountKeyboard();showVoicePanel=true;return true;}
        FhDivider(l.chatX,chat.y-14,l.end-l.chatX,false);
        var input=new Rect(l.chatX,l.bar-78,chat.width+10,62);
        if(accountKeyboardId=="network.chat.input"){
            float ime=FhKeyboardPixels();
            if(ime>1){
                float usable=(Screen.height-ime-guiOrigin.y)/guiScale;
                input.y=Mathf.Max(l.top+79,Mathf.Min(input.y,usable-75));
                chat.height=Mathf.Max(0,input.y-chat.y-9);
            }
        }
        if(chat.height>26){
            RbMeasureChat(chat.width);
            RbWheel(chat,ref chatScroll,rbMessageHeight-chat.height);
            if(Event.current.type==EventType.Repaint){
                GUI.BeginGroup(chat);
                try{
                    if(roomMessages.Count==0){
                        CouncilText(new Rect(8,21,chat.width-24,72),"Здесь можно обсудить условия боя.",20,RbFaint,false,true,TextAnchor.UpperLeft);
                    }
                    float y=4-chatScroll.y;
                    for(int i=0;i<rbBodies.Count;i++){
                        var body=rbBodies[i];var token=roomMessages[i];
                        if(y+body.h+44>=0&&y<chat.height){
                            Color color=(int?)token["slot"]==networkSlot?RbHoney:RbGreen;
                            RbName(new Rect(8,y,chat.width-27,28),(string)token["name"]??"Игрок",19,color,TextAnchor.MiddleLeft);
                            body.Paint(new Rect(8,y+30,chat.width-23,body.h));
                        }
                        y+=body.h+48;
                    }
                }finally{GUI.EndGroup();}
            }
        }
        var field=new Rect(input.x,input.y,input.width-132,input.height);
        var stickers=new Rect(field.xMax+4,input.y,60,input.height);
        var send=new Rect(stickers.xMax+4,input.y,64,input.height);
        var e=Event.current;
        bool enter=GUI.enabled&&!AccountOverlayOpen&&!Application.isMobilePlatform&&
            (GUI.GetNameOfFocusedControl()=="network.chat.input"||rbChatFocus!=0&&GUIUtility.keyboardControl==rbChatFocus)&&
            string.IsNullOrEmpty(Input.compositionString)&&
            e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter);
        if(enter)e.Use();
        networkChat=RbEntry("network.chat.input",field,networkChat,180,"Сообщение…");
        FhIcon(FhSquare(stickers.center,36),24,CouncilHot(stickers)?CitadelIvory:RbHoney);
        if(RbTap("network.stickers",stickers)){
            CloseAccountKeyboard();socialStickerPeer="";showStickerPicker=true;return true;
        }
        string message=networkChat.Trim();
        bool canSend=message.Length>0&&RbConnected;
        FhIcon(FhSquare(send.center,39),25,canSend?RbHoney:RbFaint);
        if((RbTap("network.chat",send,canSend)||enter)&&canSend){
            SendNetwork(new JObject{["type"]="chat",["text"]=message});
            networkChat="";CloseAccountKeyboard();
            if(!Application.isMobilePlatform)GUI.FocusControl("network.chat.input");
            return true;
        }
        return false;
    }
}
}
