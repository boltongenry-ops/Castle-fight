using System;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    // Reusable, neutral woven field + a separate metallic trim. The 18 factions
    // use their actual War Council seal and never need a second portrait pack.
    Texture2D rbCloth,rbThread,rbGoldPlate,rbJadePlate,rbGhostPlate,rbShade;
    static readonly Color[] RbDyes={
        new Color(.044f,.53f,.589f),new Color(.85f,.212f,.107f),new Color(.075f,.393f,.733f),
        new Color(.298f,.52f,.108f),new Color(.757f,.17f,.099f),new Color(.256f,.624f,.878f),
        new Color(.653f,.373f,.107f),new Color(.466f,.327f,.67f),new Color(.328f,.558f,.137f),
        new Color(.08f,.578f,.712f),new Color(.34f,.204f,.678f),new Color(.155f,.603f,.409f),
        new Color(.74f,.48f,.187f),new Color(.317f,.255f,.58f),new Color(.635f,.207f,.119f),
        new Color(.635f,.379f,.149f),new Color(.355f,.681f,.16f),new Color(.53f,.142f,.089f)
    };
    void DisposeRoomBanners(){
        foreach(var tex in new[]{rbCloth,rbThread,rbGoldPlate,rbJadePlate,rbGhostPlate,rbShade})if(tex)Destroy(tex);
        rbCloth=rbThread=rbGoldPlate=rbJadePlate=rbGhostPlate=rbShade=null;
    }
    static Texture2D RbTex(int w,int h,Color32[] pixels,string title){
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,true){
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,
            hideFlags=HideFlags.HideAndDontSave,name=title};
        tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
    }
    static float RbGrain(int x,int y){
        uint v=unchecked((uint)(x*73856093 ^ y*19349663));v^=v>>13;v=unchecked(v*1274126177u);v^=v>>16;
        return (v&255)/255f;
    }
    void RbWeave(){
        const int w=248,h=328;
        var cloth=new Color32[w*h];var trim=new Color32[w*h];
        var bronze=new Color(.396f,.189f,.044f);var gold=new Color(1f,.786f,.34f);
        for(int x=0;x<w;x++){
            float u=(x+.5f)/w,edge=Mathf.Min(x,w-1-x);
            float fold=.29f*Mathf.Pow(Mathf.Abs(Mathf.Sin(3.43f+u*19)),2);
            float cord=.097f*Mathf.Sin(58*u)+.07f*Mathf.Sin(94*u);
            float tip=323-Mathf.Abs(x-123.5f)*.632f;
            for(int y=0;y<h;y++){
                int k=(h-y-1)*w+x;float v=(y+.5f)/h;
                float hem=tip-y;
                if(hem<0)continue;
                float join=Mathf.Min(edge,hem*.846f);
                float speck=RbGrain(x,y);
                float weft=((x+y)%3==0?.021f:0)+((2*x-y)%5==0?.025f:0);
                float wave=.12f*Mathf.Sin(26*u+3*v)+.051f*Mathf.Sin(38*v+u*9);
                float body=Mathf.Clamp(.21f+fold+cord*(1-v)+wave+weft+.076f*speck,.105f,.9f);
                if(y<16)body*=.65f+.35f*Mathf.Cos((y-6)*.32f);
                if(join<16)body*=.65f;
                cloth[k]=new Color(body,body,body,1);
                float rhombus=Mathf.Abs(Mathf.Repeat(x+6,12)-6)+Mathf.Abs(Mathf.Repeat(y+6,12)-6);
                if(join<6||Mathf.Abs(join-11)<.72f||Mathf.Abs(join-15)<.6f||y<3||y==13||
                    (join>6&&join<10&&(int)(y+2*x)%5==0)){
                    float shine=Mathf.Clamp01(.245f+speck*.26f+.21f*Mathf.Sin((x+y)*.091f)+.28f*Mathf.Sin(2.4f*join)+.16f*fold);
                    var ink=Color.Lerp(bronze,gold,shine);
                    if(join>1&&join<2.5f||join>4&&join<5.2f)ink=Color.Lerp(ink,new Color(1,.928f,.667f),.64f);
                    trim[k]=ink;
                }else if(Mathf.Abs(rhombus-5.8f)<.5f)trim[k]=new Color(1,.78f,.37f,.052f);
            }
        }
        rbCloth=RbTex(w,h,cloth,"Lobby · damask");rbThread=RbTex(w,h,trim,"Lobby · goldwork");
    }
    static Texture2D RbMakePlate(int kind){
        const int w=382,h=88;
        var pixels=new Color32[w*h];
        Color shadow=kind==0?new Color(.654f,.335f,.041f):kind==1?new Color(.009f,.12f,.134f):new Color(.11f,.144f,.155f);
        Color bright=kind==0?new Color(1,.84f,.363f):kind==1?new Color(.044f,.353f,.308f):new Color(.316f,.34f,.344f);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float dx=Mathf.Min(x,w-1-x),dy=Mathf.Min(y,h-1-y),d=Mathf.Min(Mathf.Min(dx,dy),(dx+dy-18)*.7071f);
            if(d<0)continue;
            float u=(x+.5f)/w,v=(y+.5f)/h;
            float grain=RbGrain(x,y)*.052f;
            float light=.25f+.54f*v+.18f*Mathf.Sin(u*Mathf.PI)+grain;
            var col=Color.Lerp(shadow,bright,light);
            if(kind==0)col=Color.Lerp(col,new Color(1,.94f,.646f),.26f*Mathf.Sin(u*Mathf.PI));
            if(d<2||d>4.5f&&d<6.2f||d>7&&d<8){
                float crest=.57f+.38f*Mathf.Sin(u*19-v*5)+.1f*grain;
                col=kind==2?Color.Lerp(new Color(.35f,.34f,.31f),new Color(.74f,.7f,.61f),crest)
                    :Color.Lerp(new Color(.768f,.442f,.12f),new Color(1,.972f,.732f),crest);
            }else if(d<4.5f||d<7)col=Color.Lerp(shadow,Color.black,.42f);
            pixels[y*w+x]=col;
        }
        return RbTex(w,h,pixels,"Lobby · bevel "+kind);
    }
    void RbPlate(Rect rect,string text,bool live,bool gold,bool hover){
        if(Event.current.type!=EventType.Repaint)return;
        if(!live&&!rbGhostPlate)rbGhostPlate=RbMakePlate(2);
        if(live&&gold&&!rbGoldPlate)rbGoldPlate=RbMakePlate(0);
        if(live&&!gold&&!rbJadePlate)rbJadePlate=RbMakePlate(1);
        var tex=live?gold?rbGoldPlate:rbJadePlate:rbGhostPlate;
        if(live&&gold)ResultGlow(rect.center.x,rect.center.y,rect.width*1.3f,rect.height*1.55f,
            new Color(1,.616f,.106f,hover?.41f:.22f));
        var old=GUI.color;
        var shade=rect;shade.y+=4;
        GUI.color=new Color(0,0,0,.54f);GUI.DrawTexture(shade,tex);
        GUI.color=hover?new Color(1.13f,1.14f,1.14f):Color.white;GUI.DrawTexture(rect,tex);GUI.color=old;
        CouncilText(FhInset(rect,7),text,gold?31:22,!live?new Color(.834f,.844f,.85f):
            gold?new Color(.102f,.052f,.015f):CitadelIvory,true);
    }
    bool RbButton(string id,Rect rect,string value,bool live,bool gold=false){
        RbPlate(rect,value,live,gold,live&&CouncilHot(rect));
        return RbTap(id,rect,live);
    }
    void RbBackdrop(RbLayout l,bool joined){
        if(Event.current.type!=EventType.Repaint)return;
        var full=CouncilFull;
        if(!rbShade){
            var px=new Color32[96];
            for(int y=0;y<96;y++){
                float t=y/95f;
                float a=.91f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.39f,t)))+
                    .79f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,t));
                px[y]=new Color(.01f,.041f,.058f,a);
            }
            rbShade=RbTex(1,96,px,"Hall · sunset");
        }
        GUI.DrawTexture(full,rbShade);
        if(!joined){
            FhBox(new Rect(full.x,full.y,l.split-full.x-126,full.height),new Color(.007f,.056f,.062f,.856f));
            CitadelWash(new Rect(l.split-126,full.y,305,full.height),new Color(.007f,.056f,.062f,.856f));
            CitadelWash(new Rect(l.split-94,l.profile.y-31,full.xMax-l.split+94,full.yMax-l.profile.y+31),
                new Color(.017f,.067f,.077f,.4f),true);
        }else{
            float cut=l.chatX+13;
            FhBox(new Rect(cut,full.y,full.xMax-cut,full.height),new Color(.006f,.049f,.059f,.922f));
            CitadelWash(new Rect(cut-184,full.y,184,full.height),new Color(.006f,.049f,.059f,.922f),true);
            CitadelWash(new Rect(full.x,l.bar-187,l.chatX-full.x+15,full.yMax-l.bar+187),new Color(.011f,.039f,.043f,.62f));
        }
        if(!citadelPetal)citadelPetal=CitadelPetal();
        DrawCitadelPetals(new CitadelLayout(l.frame));
    }
    void RbTower(Rect r,bool open){
        if(Event.current.type!=EventType.Repaint)return;
        var old=GUI.color;GUI.color=open?Color.white:new Color(.65f,.7f,.71f,.86f);
        var art=MainMenuIcon("network");
        if(art){GUI.DrawTexture(r,art,ScaleMode.ScaleToFit);GUI.color=old;return;}
        var lit=open?RbHoney:new Color(.68f,.698f,.66f);
        var dark=new Color(.439f,.275f,.101f);
        var pale=new Color(1,.904f,.616f);
        ResultGlow(r.center.x,r.center.y,r.width*1.2f,r.height*1.3f,new Color(1,.65f,.21f,.134f));
        foreach(int i in new[]{0,2,1}){
            float x=r.x+4+i*25,y=r.y+(i==1?27:40),w=i==1?26:21;
            float h=r.yMax-y-9;
            FhBox(new Rect(x,y,w,h),lit,1.5f);FhBox(new Rect(x+1.5f,y+2,w-3,h-2),dark,1);
            FhBox(new Rect(x+2,y+2,w*.4f,h-2),new Color(1,.738f,.285f,.55f));
            FhBox(new Rect(x-2,y,w+4,6),lit,1);
            FhBox(new Rect(x+1,y+4,w-2,1),pale);
            for(int k=0;k<3;k++)FhBox(new Rect(x-2+k*w*.45f,y-5,6,6),lit,.5f);
            FhBox(new Rect(x+w*.5f-2,y+12,4,9),RbDeep,2);
            if(i==1){
                FhBox(new Rect(x+6,y+h-18,14,20),RbDeep,5);
                FhBox(new Rect(x+w*.5f-1,y-23,2,19),lit);
                FhBox(new Rect(x+w*.5f,y-23,17,10),lit,1);
            }
        }
        FhBox(new Rect(r.x+1,r.yMax-9,r.width-4,2),lit,1);GUI.color=old;
    }
    void RbBanner(Rect r,int race,bool filled,bool hot,int slot){
        if(Event.current.type!=EventType.Repaint)return;
        if(!rbCloth)RbWeave();
        var c=r.center;
        var fabric=new Rect(r.x+r.width*.102f,r.y+20,r.width*.796f,r.height-21);
        var old=GUI.color;
        var tint=!filled?new Color(.30f,.39f,.446f):race<0?new Color(.349f,.281f,.576f):RbDyes[race];
        var shadow=fabric;shadow.position+=new Vector2(5,8);
        GUI.color=new Color(0,0,0,.47f);GUI.DrawTexture(shadow,rbCloth);
        GUI.color=Color.white;
        float cy=r.y+21;
        FhBox(new Rect(r.x,cy-5,r.width,12),new Color(.158f,.082f,.025f),6);
        FhBox(new Rect(r.x+4,cy-4,r.width-8,3),RbHoney,1);
        FhBox(new Rect(r.x+4,cy+4,r.width-8,1.5f),new Color(.655f,.387f,.125f),1);
        foreach(float x in new[]{r.x+5,c.x,r.xMax-5}){
            ResultDiamond(x,cy,x==c.x?11:8,RbHoney);
            ResultDiamond(x,cy,x==c.x?6:4,new Color(.471f,.272f,.063f));
        }
        GUI.color=hot?Color.Lerp(tint,Color.white,.19f):tint;GUI.DrawTexture(fabric,rbCloth);
        GUI.color=filled?Color.white:new Color(.76f,.757f,.68f,.66f);
        GUI.DrawTexture(fabric,rbThread);GUI.color=old;
        for(int i=0;i<5;i++){
            float x=fabric.x+9+(fabric.width-18)*i*.25f;
            FhBox(new Rect(x-4,cy-6,9,17),new Color(.51f,.3f,.096f),3);
            FhBox(new Rect(x-3,cy-5,2,14),new Color(1,.873f,.535f),1);
        }
        var center=new Vector2(c.x,fabric.y+fabric.height*.417f);
        float diam=Mathf.Min(fabric.width*.746f,fabric.height*.605f);
        FhBox(FhSquare(center,diam+6),new Color(1,.809f,.48f,filled?.62f:.32f),diam,1.3f);
        FhBox(FhSquare(center,diam-3),new Color(1,.81f,.403f,filled?.45f:.24f),diam,1);
        if(filled&&race>=0)CouncilSeal(RaceOfUnity(race),center,diam*.997f,RbHoney,Color.white,false);
        else CouncilText(FhSquare(center,diam),filled?"?":"+",58,filled?RbHoney:RbFaint,true);
        ResultDiamond(center.x,fabric.y+fabric.height*.805f,6,filled?RbHoney:RbFaint);
        if(hot)ResultGlow(c.x,cy,r.width,53,new Color(1,.829f,.43f,.31f));
    }
}
}
