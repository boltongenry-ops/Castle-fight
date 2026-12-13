using System.IO;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    static readonly Color AtlasInk=new Color(.069f,.104f,.085f);
    static readonly Color AtlasGold=new Color(.76f,.64f,.39f);
    static readonly Color AtlasIvory=new Color(.94f,.88f,.72f);
    static readonly Color AtlasPaper=new Color(.83f,.73f,.54f);
    static readonly Color AtlasEdge=new Color(.41f,.36f,.24f);
    static readonly Color AtlasMuted=new Color(.72f,.72f,.59f);
    static readonly Color AtlasWell=new Color(.075f,.109f,.086f);
    static readonly Rect AtlasSignedInButton=new Rect(932,6,322,44);
    const float AtlasNamePadding=73;
    static readonly string[] AtlasTabs={"Экран","Звук","Управление","Ресурсы","Приватность"};
    static readonly string[] AtlasQuality={"Низкое","Среднее","Высокое"};
    Texture2D campaignMap,campaignCards,campaignChrome,campaignIcons,campaignPanel,campaignScenes;
    bool campaignArtAttempted,campaignArtOnDisk;
    GUIStyle atlasButton,atlasDarkButton,atlasTitle,atlasCardText,atlasProfileName,atlasCompact,atlasDisabled,atlasCompactDark;
    int campaignSettingsTab;

    void PrepareCampaignArtwork(){
        if(campaignArtAttempted)return;
        campaignArtAttempted=true;
        if(!Application.isMobilePlatform){
            string folder=Path.Combine(Application.streamingAssetsPath,"Frontend");
            campaignMap=ReadCampaignPainting(folder,"CampaignMap");
            campaignCards=ReadCampaignPainting(folder,"CampaignCards");
            if(campaignMap&&campaignCards){
                campaignChrome=ReadCampaignTexture(Path.Combine(folder,"CampaignChrome.png"));
                campaignIcons=ReadCampaignTexture(Path.Combine(folder,"CampaignIcons.png"));
                campaignPanel=ReadCampaignTexture(Path.Combine(folder,"CampaignPanel.png"));
                campaignScenes=ReadCampaignPainting(folder,"CampaignScenes");
                campaignArtOnDisk=true;
                return;
            }
            if(campaignMap)Destroy(campaignMap);
            if(campaignCards)Destroy(campaignCards);
        }
        campaignMap=Resources.Load<Texture2D>("CampaignMenu/Map");
        campaignCards=Resources.Load<Texture2D>("CampaignMenu/Cards");
        campaignChrome=Resources.Load<Texture2D>("CampaignMenu/Chrome");
        campaignIcons=Resources.Load<Texture2D>("CampaignMenu/Icons");
        campaignPanel=Resources.Load<Texture2D>("CampaignMenu/Panel");
        campaignScenes=Resources.Load<Texture2D>("CampaignMenu/Scenes");
    }

    static Texture2D ReadCampaignPainting(string folder,string name){
        string jpg=Path.Combine(folder,name+".jpg");
        return ReadCampaignTexture(File.Exists(jpg)?jpg:Path.Combine(folder,name+".png"));
    }

    static Texture2D ReadCampaignTexture(string path){
        if(!File.Exists(path))return null;
        var art=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try{
            if(art.LoadImage(File.ReadAllBytes(path),true)){
                art.wrapMode=TextureWrapMode.Clamp;
                art.filterMode=FilterMode.Bilinear;
                return art;
            }
        }catch(IOException error){Debug.LogWarning("CF_CAMPAIGN_ART "+error.Message);}
        Destroy(art);
        return null;
    }

    enum UiSfx { Hover, Click, Page }
    readonly AudioClip[] uiSfxClips=new AudioClip[3];
    AudioSource uiSfxSource;
    string uiHoveredId="";
    int uiHoveredFrame=-1;
    float uiHoverSoundAt=-10f;
    readonly float[] cardHoverAnim=new float[3];
    Page lastFrontendPage=(Page)(-1);
    float pageTransitionAt=-10f;
    bool frontendEntering,frontendReturning;
    Texture2D emberDot;

    void TrackFrontendTransition(){
        if(page==lastFrontendPage)return;
        bool wasMenu=lastFrontendPage is Page.Main or Page.Setup or Page.Network or Page.Settings or Page.Guide or Page.Progression or Page.Profile;
        bool nowMenu=page is Page.Main or Page.Setup or Page.Network or Page.Settings or Page.Guide or Page.Progression or Page.Profile;
        frontendEntering=wasMenu&&nowMenu;
        frontendReturning=page==Page.Main;
        lastFrontendPage=page;
        pageTransitionAt=Time.unscaledTime;
        if(wasMenu&&nowMenu)PlayUiSound(UiSfx.Page);
    }

    void DrawFrontendTransitionVeil(){
        if(Event.current.type!=EventType.Repaint)return;
        float dt=Time.unscaledTime-pageTransitionAt;
        if(!frontendEntering||dt<0||dt>=.34f)return;
        float progress=Mathf.SmoothStep(0,1,dt/.34f);
        float start=-guiOrigin.x/guiScale,width=Screen.width/guiScale;
        float top=-guiOrigin.y/guiScale,height=Screen.height/guiScale;
        // A broad travelling penumbra, drawn after the page without moving click targets.
        const int steps=32;
        float edge=(width+490)*progress-490;
        float direction=frontendReturning?-1:1;
        float x=frontendReturning?start+width-edge:start+edge;
        float alpha=.79f*(1-progress);
        var ink=new Color(.009f,.018f,.018f,alpha);
        if(edge<width)Fill(new Rect(frontendReturning?start:x,top,width-edge,height),ink);
        for(int i=0;i<steps;i++){
            float s=(i+1f)/steps;
            float w=490f/steps;
            float left=x-direction*w*(frontendReturning?i:i+1);
            Fill(new Rect(left,top,w+.2f,height),new Color(.009f,.018f,.018f,alpha*(1-s)));
            if(s>.18f&&s<.84f)Fill(new Rect(left,top,w+.2f,height),
                new Color(.97f,.76f,.38f,.085f*Mathf.Sin((s-.18f)*4.76f)*Mathf.Sin(progress*Mathf.PI)));
        }
    }

    static AudioClip BuildUiSfx(UiSfx kind){
        const int rate=22050;
        float duration=kind==UiSfx.Hover?.042f:kind==UiSfx.Click?.075f:.145f;
        var samples=new float[Mathf.Max(1,Mathf.RoundToInt(rate*duration))];
        uint rng=0x51A7BEEFu^(uint)kind*2654435761u;
        for(int i=0;i<samples.Length;i++){
            float t=i/(float)rate;
            float s;
            if(kind==UiSfx.Hover){
                float env=Mathf.Clamp01(t*360f)*Mathf.Exp(-t*78f);
                s=env*(.65f*Mathf.Sin(2*Mathf.PI*440f*t)+.35f*Mathf.Sin(2*Mathf.PI*660f*t));
            }else if(kind==UiSfx.Click){
                float env=Mathf.Clamp01(t*420f)*Mathf.Exp(-t*48f);
                float body=Mathf.Sin(2*Mathf.PI*(240f+110f*Mathf.Exp(-t*35f))*t);
                float crisp=Mathf.Sin(2*Mathf.PI*680f*t)*Mathf.Exp(-t*65f);
                s=env*(.62f*body+.38f*crisp);
            }else{
                rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;
                float noise=((rng&0xFFFF)/32768f-1f)*.16f;
                float env=Mathf.Clamp01(t*60f)*Mathf.Exp(-t*18f);
                float tone=.55f*Mathf.Sin(2*Mathf.PI*329.63f*t)+.45f*Mathf.Sin(2*Mathf.PI*493.88f*t);
                s=env*(tone*.65f+noise);
            }
            float tail=Mathf.Clamp01((duration-t)*40f);
            samples[i]=Mathf.Clamp(s*.45f*tail,-1f,1f);
        }
        var clip=AudioClip.Create("UiSfx_"+kind,samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void PlayUiSound(UiSfx kind){
        if(testing||options.volume<=.005f)return;
        int idx=(int)kind;
        if(!uiSfxClips[idx])uiSfxClips[idx]=BuildUiSfx(kind);
        if(!uiSfxSource){
            uiSfxSource=gameObject.AddComponent<AudioSource>();
            uiSfxSource.playOnAwake=false;
            uiSfxSource.ignoreListenerPause=true;
        }
        float gain=kind==UiSfx.Hover?.15f:kind==UiSfx.Click?.36f:.24f;
        uiSfxSource.PlayOneShot(uiSfxClips[idx],gain);
    }

    void NotifyUiHover(string id,bool hover){
        if(!hover||Application.isMobilePlatform||Event.current.type!=EventType.Repaint)return;
        if(uiHoveredFrame==Time.frameCount)return;
        uiHoveredFrame=Time.frameCount;
        if(uiHoveredId!=id){
            uiHoveredId=id;
            if(Time.unscaledTime-uiHoverSoundAt>=.09f){
                uiHoverSoundAt=Time.unscaledTime;
                PlayUiSound(UiSfx.Hover);
            }
        }
    }

    void DrawMenuEmbers(){
        if(Event.current.type!=EventType.Repaint)return;
        if(!emberDot){
            const int s=16;
            emberDot=new Texture2D(s,s,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            for(int y=0;y<s;y++)for(int x=0;x<s;x++){
                float dx=(x-7.5f)/7.5f,dy=(y-7.5f)/7.5f;
                float a=Mathf.Pow(Mathf.Clamp01(1f-Mathf.Sqrt(dx*dx+dy*dy)),2.1f);
                emberDot.SetPixel(x,y,new Color(1f,.92f,.64f,a));
            }
            emberDot.Apply();
        }
        float t=Time.unscaledTime;
        var prev=GUI.color;
        for(int i=0;i<20;i++){
            float speed=.024f+(i%5)*.007f;
            float cycle=Mathf.Repeat(t*speed+i*.193f,1f);
            float x=40f+((i*173)%1200)+Mathf.Sin(t*(.6f+(i%4)*.18f)+i*1.7f)*26f;
            float y=690f-cycle*650f;
            float fade=Mathf.Sin(cycle*Mathf.PI)*(.22f+.20f*Mathf.Sin(t*2.1f+i*2.3f));
            float size=4f+(i%4)*2.2f;
            GUI.color=new Color(1f,.84f+.12f*(i%2),.46f,Mathf.Clamp01(fade));
            GUI.DrawTexture(new Rect(x-size*.5f,y-size*.5f,size,size),emberDot);
        }
        GUI.color=prev;
    }

    void DisposeCampaignArtwork(){
        DisposeCitadel();
        for(int i=0;i<uiSfxClips.Length;i++)if(uiSfxClips[i]){Destroy(uiSfxClips[i]);uiSfxClips[i]=null;}
        if(emberDot){Destroy(emberDot);emberDot=null;}
        if(campaignArtOnDisk){
            if(campaignMap)Destroy(campaignMap);
            if(campaignCards)Destroy(campaignCards);
            if(campaignChrome)Destroy(campaignChrome);
            if(campaignIcons)Destroy(campaignIcons);
            if(campaignPanel)Destroy(campaignPanel);
            if(campaignScenes)Destroy(campaignScenes);
        }
        campaignMap=campaignCards=campaignChrome=campaignIcons=campaignPanel=campaignScenes=null;
        campaignArtAttempted=false;
    }

    void EnsureCampaignStyles(){
        PrepareCampaignArtwork();
        if(atlasButton!=null)return;
        atlasButton=new GUIStyle(label){fontSize=18,fontStyle=FontStyle.Bold,padding=new RectOffset(),
            alignment=TextAnchor.MiddleCenter,wordWrap=false,normal={textColor=AtlasIvory}};
        atlasDarkButton=new GUIStyle(atlasButton){normal={textColor=AtlasInk}};
        atlasCardText=new GUIStyle(atlasDarkButton){fontSize=25};
        atlasProfileName=new GUIStyle(atlasButton){alignment=TextAnchor.MiddleLeft,richText=false,clipping=TextClipping.Clip};
        atlasCompact=new GUIStyle(atlasButton){fontSize=16,richText=false,clipping=TextClipping.Clip};
        atlasCompactDark=new GUIStyle(atlasCompact){normal={textColor=AtlasInk}};
        atlasDisabled=new GUIStyle(atlasCompact){normal={textColor=AtlasMuted}};
        atlasTitle=new GUIStyle(heading){fontSize=34,wordWrap=false,padding=new RectOffset(),
            alignment=TextAnchor.MiddleLeft,normal={textColor=AtlasIvory}};
    }

    void AtlasPanel(Rect rect,Color background,Color edge){
        Fill(new Rect(rect.x+4,rect.y+5,rect.width,rect.height),new Color(.016f,.02f,.014f,.7f));
        Fill(rect,background);
        Border(rect,edge,2);
        var inset=new Rect(rect.x+4,rect.y+4,rect.width-8,rect.height-8);
        Border(inset,new Color(edge.r,edge.g,edge.b,.33f));
    }

    void AtlasSurface(Rect rect,bool ornate=false){
        EnsureCampaignStyles();
        if(ornate&&campaignPanel)
            DrawAtlasPart(campaignPanel,AtlasUv(new Rect(20,33,1595,895),1635,962),rect);
        else{
            AtlasPanel(rect,AtlasInk,AtlasEdge);
            if(campaignPanel){
                var inside=new Rect(rect.x+5,rect.y+5,rect.width-10,rect.height-10);
                DrawAtlasPart(campaignPanel,new Rect(.50f,.39f,.44f,.15f),inside);
                Fill(inside,new Color(.029f,.046f,.033f,.40f));
            }
        }
    }

    void AtlasScene(int tile,Rect rect){
        if(!campaignScenes)return;
        float availableWidth=campaignScenes.width*.5f-2, availableHeight=campaignScenes.height*.5f-2;
        float ratio=rect.width/rect.height;
        float width=Mathf.Min(availableWidth,availableHeight*ratio);
        float height=width/ratio;
        float x=(tile%2)*campaignScenes.width*.5f+1+(availableWidth-width)*.5f;
        float y=(tile/2)*campaignScenes.height*.5f+1+(availableHeight-height)*.5f;
        Source(campaignScenes,new Rect(x,y,width,height),rect);
    }

    bool AtlasControl(string id,Rect rect,string caption,bool primary=false,bool dropdown=false,Rect? hit=null){
        EnsureCampaignStyles();
        bool enabled=GUI.enabled;
        bool hover=enabled&&!Application.isMobilePlatform&&rect.Contains(Event.current.mousePosition);
        var tint=GUI.color;
        if(!enabled)GUI.color=new Color(1,1,1,.48f);
        else if(hover)GUI.color=new Color(1.16f,1.12f,1.01f);
        if(campaignChrome)DrawAtlasBar(primary&&enabled?4:3,rect);
        else AtlasPanel(rect,primary&&enabled?AtlasPaper:AtlasWell,hover||primary?AtlasGold:AtlasEdge);
        GUI.color=tint;
        var style=!enabled?atlasDisabled:primary?atlasCompactDark:atlasCompact;
        var contentRect=new Rect(rect.x+9,rect.y,rect.width-(dropdown?37:18),rect.height);
        GUI.Label(contentRect,FitAtlasLabel(caption,contentRect.width,style),style);
        if(dropdown)DrawLobbyChevron(new Rect(rect.xMax-22,rect.center.y-3,10,8),enabled);
        return Button(id,hit??rect,"",false,GUIStyle.none)&&enabled;
    }

    void AtlasTile(Rect rect,bool selected,bool hover){
        Fill(rect,selected?new Color(.25f,.221f,.124f):hover?new Color(.14f,.18f,.113f):AtlasWell);
        Border(rect,selected||hover?AtlasGold:AtlasEdge,selected?2:1);
        Fill(new Rect(rect.x+5,rect.y+3,rect.width-10,1),new Color(.68f,.60f,.36f,.22f));
    }

    bool AtlasEdition(string id,Rect rect,string title,int illustration,bool selected){
        AtlasTile(rect,selected,GUI.enabled&&rect.Contains(Event.current.mousePosition));
        var picture=new Rect(rect.x+6,rect.y+6,rect.width-12,rect.height-50);
        AtlasScene(illustration,picture);
        return AtlasControl(id,new Rect(rect.x+6,picture.yMax+4,rect.width-12,36),title,selected,hit:rect);
    }

    static readonly Rect[] AtlasChromeCuts={
        new Rect(19,101,591,390),new Rect(635,121,415,350),new Rect(1110,84,383,412),
        new Rect(24,696,497,141),new Rect(554,695,487,143),new Rect(1086,559,435,386)
    };
    static readonly Rect[] AtlasIconCuts={
        new Rect(110,115,224,220),new Rect(492,118,250,213),new Rect(853,132,275,177),
        new Rect(1258,102,241,248),new Rect(1652,105,242,240),new Rect(97,481,255,194),
        new Rect(502,471,229,207),new Rect(885,481,214,190),new Rect(1248,489,256,159),new Rect(1656,467,229,209)
    };
    static Rect AtlasUv(Rect pixels,float width,float height)=>
        new Rect(pixels.x/width,pixels.y/height,pixels.width/width,pixels.height/height);

    void DrawAtlasPart(Texture2D texture,Rect bounds,Rect target){
        if(texture)Source(texture,new Rect(bounds.x*texture.width,bounds.y*texture.height,
            bounds.width*texture.width,bounds.height*texture.height),target);
    }

    void DrawAtlasChrome(int tile,Rect rect)=>DrawAtlasPart(campaignChrome,AtlasUv(AtlasChromeCuts[tile],1536,1024),rect);

    void DrawAtlasBar(int tile,Rect rect){
        if(rect.width<=rect.height*8){
            DrawAtlasChrome(tile,rect);
            return;
        }
        var source=AtlasChromeCuts[tile];
        float cap=source.height*.29f;
        float end=Mathf.Min(rect.width*.22f,rect.height*.31f);
        var left=new Rect(source.x,source.y,cap,source.height);
        var middle=new Rect(source.x+cap,source.y,source.width-2*cap,source.height);
        var right=new Rect(source.xMax-cap,source.y,cap,source.height);
        DrawAtlasPart(campaignChrome,AtlasUv(middle,1536,1024),new Rect(rect.x+end-1,rect.y,rect.width-2*end+2,rect.height));
        DrawAtlasPart(campaignChrome,AtlasUv(left,1536,1024),new Rect(rect.x,rect.y,end,rect.height));
        DrawAtlasPart(campaignChrome,AtlasUv(right,1536,1024),new Rect(rect.xMax-end,rect.y,end,rect.height));
    }

    void DrawAtlasCardPhoto(Rect area,Rect crop){
        // Crop the illustration to the opening under the curved top corners.
        const float radius=30;
        const int bands=6;
        float vertical=crop.height/area.height,horizontal=crop.width/area.width;
        for(int i=0;i<bands;i++){
            float top=i*radius/bands,step=radius/bands;
            float across=radius-top;
            float inset=radius-Mathf.Sqrt(radius*radius-across*across);
            Source(campaignCards,new Rect(crop.x+inset*horizontal,crop.y+top*vertical,
                crop.width-2*inset*horizontal,step*vertical),new Rect(area.x+inset,area.y+top,
                area.width-2*inset,step));
        }
        Source(campaignCards,new Rect(crop.x,crop.y+radius*vertical,crop.width,crop.height-radius*vertical),
            new Rect(area.x,area.y+radius,area.width,area.height-radius));
    }

    void DrawAtlasIcon(int tile,Rect rect,bool dark=false){
        var tint=GUI.color;
        if(dark)GUI.color=new Color(.28f,.22f,.10f);
        var source=AtlasIconCuts[tile];
        float ratio=Mathf.Min(rect.width/source.width,rect.height/source.height);
        float width=source.width*ratio,height=source.height*ratio;
        DrawAtlasPart(campaignIcons,AtlasUv(source,1983,793),new Rect(rect.center.x-width*.5f,
            rect.center.y-height*.5f,width,height));
        GUI.color=tint;
    }

    bool AtlasButton(string id,Rect rect,string caption,bool primary=false,int icon=-1,bool parchment=false,Texture2D artwork=null){
        bool hover=GUI.enabled&&rect.Contains(Event.current.mousePosition);
        NotifyUiHover(id,hover);
        Color bg=primary?(hover?new Color(.94f,.83f,.61f):AtlasPaper):
            hover?new Color(.18f,.25f,.19f):new Color(.087f,.133f,.103f);
        if(!GUI.enabled)bg=Color.Lerp(bg,AtlasInk,.56f);
        if(campaignChrome){
            var tint=GUI.color;
            if(!GUI.enabled)GUI.color=new Color(.7f,.72f,.65f,.75f);
            else if(hover||primary&&!parchment)GUI.color=new Color(1.13f,1.10f,.99f);
            DrawAtlasBar(parchment?4:3,rect);
            GUI.color=tint;
        }else AtlasPanel(rect,bg,hover||primary?AtlasGold:new Color(.39f,.36f,.26f));
        var labelRect=rect;
        if(artwork){
            GUI.DrawTexture(new Rect(rect.x+13,rect.center.y-14,28,28),artwork,ScaleMode.ScaleToFit,true);
            labelRect=new Rect(rect.x+38,rect.y,rect.width-40,rect.height);
        }else if(icon>=0&&campaignIcons){
            DrawAtlasIcon(icon,new Rect(rect.x+13,rect.center.y-14,28,28),parchment);
            labelRect=new Rect(rect.x+38,rect.y,rect.width-40,rect.height);
        }
        GUI.Label(labelRect,caption,parchment?atlasDarkButton:atlasButton);
        bool clicked=Button(id,rect,"",false,GUIStyle.none);
        if(clicked)PlayUiSound(UiSfx.Click);
        return clicked;
    }

    static bool AtlasCardHighlighted(Rect rect,Vector2 pointer,bool acceptsHover)=>
        acceptsHover&&rect.Contains(pointer);

    bool AtlasCard(string id,Rect rect,int artIndex,string caption,string badge=null,Color? badgeColor=null){
        bool hover=AtlasCardHighlighted(rect,Event.current.mousePosition,GUI.enabled&&!Application.isMobilePlatform);
        NotifyUiHover(id,hover);
        if(Event.current.type==EventType.Repaint&&artIndex>=0&&artIndex<cardHoverAnim.Length)
            cardHoverAnim[artIndex]=Mathf.MoveTowards(cardHoverAnim[artIndex],hover?1f:0f,Time.unscaledDeltaTime*7.5f);
        float h=artIndex>=0&&artIndex<cardHoverAnim.Length?cardHoverAnim[artIndex]:(hover?1f:0f);
        float enter=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((Time.unscaledTime-pageTransitionAt-artIndex*.055f)/.26f));
        var drawRect=new Rect(rect.x,rect.y+(1f-enter)*18f-h*7f,rect.width,rect.height);
        var savedColor=GUI.color;
        if(enter<.999f)GUI.color=new Color(savedColor.r,savedColor.g,savedColor.b,savedColor.a*enter);
        if(h>.01f)Fill(new Rect(drawRect.x+6,drawRect.yMax-4,drawRect.width-12,10),new Color(0,0,0,.35f*h));
        if(!campaignChrome)AtlasPanel(drawRect,new Color(.07f,.095f,.081f),hover?AtlasGold:AtlasPaper);
        var art=new Rect(drawRect.x+12,drawRect.y+12,drawRect.width-24,drawRect.height-48);
        if(campaignCards){
            float tileWidth=campaignCards.width/3f;
            float fittedHeight=Mathf.Min(campaignCards.height,tileWidth*art.height/art.width);
            float zoom=1f+h*.084f;
            float cropW=(tileWidth-4)/zoom,cropH=fittedHeight/zoom;
            float cx=tileWidth*artIndex+tileWidth*.5f,cy=campaignCards.height*.5f;
            Vector2 look=Event.current.mousePosition-rect.center;
            cx+=Mathf.Clamp(look.x/rect.width,-.5f,.5f)*(tileWidth-cropW-4)*.85f*h;
            cy+=Mathf.Clamp(look.y/rect.height,-.5f,.5f)*(campaignCards.height-cropH)*.6f*h;
            var crop=new Rect(cx-cropW*.5f,cy-cropH*.5f,cropW,cropH);
            if(campaignChrome)DrawAtlasCardPhoto(art,crop);
            else Source(campaignCards,crop,art);
        }else if(campaignMap)GUI.DrawTexture(art,campaignMap,ScaleMode.ScaleAndCrop);
        if(campaignChrome)DrawAtlasChrome(hover?0:1,drawRect);
        if(h>.02f){
            float gleam=Mathf.Repeat(Time.unscaledTime*.75f+artIndex*.31f,1f);
            float gx=drawRect.x+20+gleam*(drawRect.width-80);
            Fill(new Rect(gx,drawRect.y+4,46,2),new Color(1f,.94f,.68f,.55f*h));
        }
        if(!string.IsNullOrEmpty(badge)){
            Color bc=badgeColor??AtlasGold;
            var bStyle=new GUIStyle(small){fontSize=12,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,wordWrap=false,padding=new RectOffset(8,8,0,0),normal={textColor=AtlasIvory}};
            float bw=Mathf.Min(drawRect.width-44,Mathf.Max(96,bStyle.CalcSize(new GUIContent(badge)).x+18));
            var bRect=new Rect(drawRect.xMax-bw-22,drawRect.y+22,bw,24);
            Fill(bRect,new Color(.045f,.072f,.058f,.90f));
            Border(bRect,new Color(bc.r,bc.g,bc.b,.72f),1);
            if(badgeColor.HasValue)Fill(new Rect(bRect.x+8,bRect.y+8,7,7),bc);
            GUI.Label(new Rect(bRect.x+(badgeColor.HasValue?12:0),bRect.y,bRect.width-(badgeColor.HasValue?12:0),bRect.height),badge,bStyle);
        }
        var plate=new Rect(drawRect.x+14,drawRect.yMax-64,drawRect.width-28,55);
        if(campaignChrome)DrawAtlasBar(4,plate);
        else Fill(plate,AtlasPaper);
        DrawAtlasIcon(artIndex,new Rect(plate.x+20,plate.center.y-21,42,42),true);
        GUI.Label(new Rect(plate.x+62,plate.y,plate.width-70,plate.height),caption,atlasCardText);
        GUI.color=savedColor;
        bool clicked=Button(id,rect,"",false,GUIStyle.none);
        if(clicked)PlayUiSound(UiSfx.Click);
        return clicked;
    }

    string AtlasAccountName=>!HasEndpointToken?"":rememberedAccountName;

    string FitAtlasAccountName(string name,float width)=>FitAtlasLabel(name,width,atlasProfileName);

    static string FitAtlasLabel(string name,float width,GUIStyle style){
        if(string.IsNullOrEmpty(name))return "";
        var content=new GUIContent(name);
        if(style.CalcSize(content).x<=width)return name;
        var elements=StringInfo.ParseCombiningCharacters(name);
        for(int i=elements.Length-1;i>0;i--){
            content.text=name.Substring(0,elements[i])+"…";
            if(style.CalcSize(content).x<=width)return content.text;
        }
        return "…";
    }

    bool DrawAtlasAccount(){
        string name=AtlasAccountName;
        if(string.IsNullOrEmpty(name))
            return AtlasButton("main.profile",new Rect(1069,6,185,44),"Войти",icon:3);
        var rect=new Rect(AtlasSignedInButton.x,AtlasSignedInButton.y,262,AtlasSignedInButton.height);
        if(campaignChrome)DrawAtlasBar(3,rect);
        else AtlasPanel(rect,AtlasInk,AtlasGold);
        DrawProfileBadge(new Rect(rect.x+12,rect.y+5,34,34));
        var nameRect=new Rect(rect.x+57,rect.y,rect.width-AtlasNamePadding,rect.height);
        GUI.Label(nameRect,FitAtlasAccountName(name,nameRect.width),atlasProfileName);
        return Button("main.profile",rect,"",false,GUIStyle.none);
    }

    void DrawAtlasHeader(){
        var header=new Rect(0,0,1280,55);
        if(campaignPanel)DrawAtlasPart(campaignPanel,new Rect(.35f,.4f,.62f,.14f),header);
        else Fill(header,AtlasInk);
        Fill(new Rect(0,54,1280,1),AtlasGold);
        if(campaignChrome)DrawAtlasChrome(2,new Rect(25,0,74,77));
        else DrawProfileBadge(new Rect(27,7,48,48));
        GUI.Label(new Rect(112,0,480,52),"Castle Fight",atlasTitle);
        var rule=new Color(AtlasGold.r,AtlasGold.g,AtlasGold.b,.6f);
        Fill(new Rect(438,27,177,1),rule);
        Fill(new Rect(649,27,177,1),rule);
        for(int y=-4;y<=4;y++){
            int half=5-Mathf.Abs(y);
            Fill(new Rect(632-half,27+y,half*2+1,1),rule);
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled&&!confirmDisplay;
        if(DrawAtlasAccount()){
            OpenAccountProfile();
            if(!HasNetworkProfile&&!HasEndpointToken)OpenAccountSignIn();
        }
        if(HasNetworkProfile)DrawFriendsShortcut(new Rect(1203,6,51,44));
        GUI.enabled=enabled;
    }

    Texture2D MainMenuIcon(string key)=>AuthoredIcon("MainMenuIcons",key,"MainMenuIcon-");
    void DrawCampaignMenu()=>DrawCitadelHome();

    float DrawAtlasSlider(Rect area,float value,float minimum,float maximum){
        int controlId=GUIUtility.GetControlID(FocusType.Passive,area);
        var e=Event.current;
        float t=Mathf.Clamp01((value-minimum)/Mathf.Max(.0001f,maximum-minimum));
        float railY=area.center.y-4f;
        var rail=new Rect(area.x+8,railY,area.width-16,8);
        bool hover=GUI.enabled&&area.Contains(e.mousePosition);
        bool dragging=GUIUtility.hotControl==controlId;
        if(GUI.enabled){
            if(e.type==EventType.MouseDown&&e.button==0&&area.Contains(e.mousePosition)){
                GUIUtility.hotControl=controlId;
                t=Mathf.Clamp01((e.mousePosition.x-rail.x)/Mathf.Max(1f,rail.width));
                value=Mathf.Lerp(minimum,maximum,t);
                PlayUiSound(UiSfx.Hover);
                e.Use();
            }else if(e.type==EventType.MouseDrag&&dragging){
                t=Mathf.Clamp01((e.mousePosition.x-rail.x)/Mathf.Max(1f,rail.width));
                value=Mathf.Lerp(minimum,maximum,t);
                e.Use();
            }else if(e.type==EventType.MouseUp&&dragging){
                GUIUtility.hotControl=0;
                e.Use();
            }
        }
        if(e.type==EventType.Repaint){
            GUI.DrawTexture(rail,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.12f,.17f,.14f,.95f),0,4);
            var fill=new Rect(rail.x,rail.y,Mathf.Max(4,rail.width*t),rail.height);
            GUI.DrawTexture(fill,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,hover||dragging?AtlasPaper:AtlasGold,0,4);
            float kx=rail.x+rail.width*t;
            var knob=new Rect(kx-9,area.center.y-9,18,18);
            GUI.DrawTexture(knob,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,hover||dragging?Color.white:AtlasIvory,0,9);
            GUI.DrawTexture(new Rect(kx-6,area.center.y-6,12,12),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,AtlasGold,0,6);
        }
        return value;
    }

    // Compass hall: shared academy / battle settings. The map can bleed beyond
    // the viewport; every hit target stays on the 1280 × 720 safe canvas.
    static readonly Color HallIvory=new Color(.989f,.956f,.859f);
    static readonly Color HallGold=new Color(1f,.808f,.462f);
    static readonly Color HallIce=new Color(.75f,.849f,.882f);
    static readonly Color HallQuiet=new Color(.60f,.71f,.746f);
    static readonly Color HallInk=new Color(.024f,.066f,.094f,.9f);
    static readonly Color HallLine=new Color(.71f,.813f,.858f,.16f);
    static readonly Color HallMint=new Color(.44f,.939f,.789f);
    static readonly string[] HallFrameLabels={"30","60","90","120","Без лимита"};
    static readonly int[] HallRates={30,60,90,120,0};
    static readonly string[] HallScreenModes={"В окне","На весь экран"};
    static readonly string[] HallKeys={"settings.tab.0","settings.tab.1","settings.tab.2","settings.tab.3","settings.tab.4"};
    const TextAnchor HallLeft=TextAnchor.MiddleLeft,HallRight=TextAnchor.MiddleRight;

    void HallBackdrop(){
        if(Event.current.type!=EventType.Repaint)return;
        var full=CouncilFull;
        Fill(full,new Color(.008f,.029f,.054f,settingsReturn==Page.Main?.73f:.88f));
        CitadelWash(new Rect(full.x,full.y,510-full.x,full.height),new Color(.01f,.029f,.049f,.91f));
        CitadelWash(new Rect(267,full.y,full.xMax-267,full.height),new Color(.015f,.064f,.078f,.54f),true);
        ResultGlow(441,391,1250,946,new Color(.031f,.098f,.14f,.59f));
        ResultGlow(1137,39,980,602,new Color(.15f,.298f,.32f,.21f));
        if(settingsReturn==Page.Main)DrawMenuEmbers();
        CouncilThread(640,87,1590,new Color(1,.84f,.52f,.67f));
    }

    void BackFromSettingsHall(){
        if(showUpdatePanel){showUpdatePanel=false;return;}
        if(showResourceDownloads){showResourceDownloads=false;return;}
        if(HdModels.Panel){
            if(MapArt.Panel&&MapArt.Busy){if(MapArt.Status=="Загрузка карты…")MapArt.Abort();return;}
            if(MapArt.Panel&&MapArt.Confirm){MapArt.Confirm=false;return;}
            if(!MapArt.Panel&&HdModels.Busy){HdModels.Cancel();return;}
            if(!MapArt.Panel&&HdModels.ConfirmDelete){HdModels.ConfirmDelete=false;return;}
            MapArt.Panel=HdModels.Panel=false;return;
        }
        if(ThemesOpen){ThemesOpen=false;return;}
        if(confirmDisplay)RevertDisplay();
        page=settingsReturn;
    }
    bool HallModified=>draft.resolution!=options.resolution||draft.fullscreen!=options.fullscreen||
        draft.quality!=options.quality||draft.fps!=options.fps||draft.vsync!=options.vsync||
        draft.fogOfWar!=options.fogOfWar||draft.softFog!=options.softFog||
        draft.disableFriendViewing!=options.disableFriendViewing||draft.volume!=options.volume||
        draft.musicVolume!=options.musicVolume||draft.cameraSpeed!=options.cameraSpeed||
        StartCamera(draft).Distance!=StartCamera(options).Distance||StartCamera(draft).FlyIn!=BattleFlyInEnabled||
        draft.fieldHD!=options.fieldHD||DraftTheme!=HudThemeIndex||MapArt.Draft!=MapArt.Preferred||amberDraft!=amberPreferred;

    void HallHeading(string title){
        CouncilText(new Rect(274,7,732,73),title,37,HallIvory,true);
    }
    void HallSubheading(float y,string caption){
        var c=CouncilStyle(17,HallGold,true,false,HallLeft);
        float w=Mathf.Min(492,c.CalcSize(new GUIContent(caption)).x+9);
        CouncilText(new Rect(343,y,w,35),caption,17,HallGold,true,false,HallLeft);
        CitadelWash(new Rect(348+w,y+17,880-w,1.3f),new Color(1,.78f,.37f,.55f));
    }
    void HallNav(){
        for(int i=0;i<AtlasTabs.Length;i++){
            var hit=new Rect(32,123+i*90,258,84);
            bool on=i==campaignSettingsTab;
            bool hover=CouncilHot(hit);
            if(Event.current.type==EventType.Repaint){
                float y=hit.center.y;
                if(on||hover){
                    CitadelWash(new Rect(hit.x,hit.y+6,hit.width+15,72),new Color(.95f,.6f,.18f,on?.26f:.11f));
                    if(on){
                        Fill(new Rect(hit.x,y-29,2.4f,58),HallGold);
                        ResultDiamond(hit.x+1,y,8,HallGold);
                        ResultGlow(hit.x+17,y,149,154,new Color(1,.6f,.17f,.21f));
                    }
                }
                var prev=GUI.color;
                GUI.color=on||hover?Color.white:new Color(.65f,.78f,.89f,.74f);
                if(campaignIcons)DrawAtlasIcon(i==4?3:6+i,new Rect(54,y-19,38,38));
                GUI.color=prev;
                CouncilText(new Rect(109,hit.y,177,hit.height),AtlasTabs[i],23,on?HallGold:hover?HallIvory:HallIce,on,false,HallLeft);
            }
            if(CouncilTap(HallKeys[i],hit))campaignSettingsTab=i;
        }
        if(Event.current.type==EventType.Repaint){
            Fill(new Rect(301,117,1,478),HallLine);
            ResultDiamond(301,122,6,AtlasGold);ResultDiamond(301,590,6,AtlasGold);
        }
    }

    void HallUser(){
        var profile=new Rect(953,10,HasNetworkProfile?198:284,66);
        string name=HasNetworkProfile?(string)networkProfile["name"]:AtlasAccountName;
        CouncilText(profile,string.IsNullOrEmpty(name)?"Войти":FitAtlasLabel(name,profile.width-10,CouncilStyle(19,HallIce)),
            19,CouncilHot(profile)?HallGold:HallIce,false,false,HallRight);
        if(CouncilTap("main.profile",profile)){
            OpenAccountProfile();if(!HasNetworkProfile&&!HasEndpointToken)OpenAccountSignIn();
            return;
        }
        if(HasNetworkProfile)DrawFriendsShortcut(new Rect(1174,16,70,53));
    }

    void DrawCampaignSettings(){
        bool was=GUI.enabled;
        try{
            GUI.enabled=was&&!confirmDisplay;
            if(CouncilLink("settings.cancel",new Rect(26,9,175,67),"←  Назад")){BackFromSettingsHall();return;}
            HallHeading("Настройки");
            if(settingsReturn==Page.Main)HallUser();
            else CouncilText(new Rect(1028,9,201,67),settingsReturn==Page.Pause?"Во время боя":"Просмотр карты",18,HallIce,false,false,HallRight);
            HallNav();
            switch(campaignSettingsTab){
                case 0:DrawCampaignScreenOptions();break;
                case 1:HallAudio();break;
                case 2:HallControls();break;
                case 3:HallResources();break;
                case 4:HallPrivacy();break;
            }
            CouncilThread(790,622,1152,new Color(1,.79f,.42f,.57f));
            bool modified=HallModified;
            if(modified&&CouncilLink("settings.undo",new Rect(337,632,242,73),"Отменить правки")){
                draft=Copy(options);amberDraft=amberPreferred;MapArt.Draft=MapArt.Preferred;HdModels.Draft=HdModels.Preferred;
            }
            if(!modified)CouncilText(new Rect(345,635,351,61),"Castle Fight   ·   "+Version,17,HallQuiet,false,false,HallLeft);
            else CouncilText(new Rect(594,635,318,61),"Изменения не сохранены",16,HallGold);
            if(CouncilPrimary("settings.apply",new Rect(949,628,291,83),"Применить"))PreviewSettings();
        }finally{GUI.enabled=was;}
    }

    int HallChoice(string id,float y,string title,string[] values,int chosen){
        CouncilText(new Rect(345,y,287,59),title,21,HallIvory,false,false,HallLeft);
        float w=573f/values.Length;
        int next=chosen;
        for(int i=0;i<values.Length;i++){
            Rect r=new Rect(652+i*w,y,w-2,59);
            bool on=i==chosen,hover=CouncilHot(r);
            if(Event.current.type==EventType.Repaint){
                Fill(new Rect(r.x+1,y+5,r.width-2,48),on?new Color(.66f,.436f,.127f,.34f):hover?new Color(.64f,.84f,.94f,.14f):new Color(.007f,.045f,.077f,.51f));
                if(on){ResultGlow(r.center.x,y+44,r.width*1.6f,55,new Color(1,.67f,.14f,.17f));
                    Fill(new Rect(r.x+3,y+51,r.width-6,2),HallGold);}
                CouncilText(r,values[i],20,on?HallGold:hover?HallIvory:HallIce,on);
            }
            // The original action ID still denotes the next value. Each option
            // also has its own hit target instead of requiring a cycle of taps.
            if(CouncilTap(i==(chosen+1)%values.Length?id:id+"."+i,r))next=i;
        }
        return next;
    }

    bool HallToggle(string id,Rect r,string title,bool on,bool locked=false,string reason=null){
        bool was=GUI.enabled;
        GUI.enabled=was&&!locked;
        bool hover=CouncilHot(r);
        if(hover)CitadelWash(r,new Color(.50f,.79f,1,.08f),true);
        var text=new Rect(r.x+4,r.y,r.width-100,r.height);
        if(reason!=null){text.height=r.height*.57f;
            CouncilText(new Rect(text.x,r.y+text.height-1,text.width,r.height-text.height),reason,15,HallQuiet,false,false,HallLeft);}
        CouncilText(text,title,21,locked?HallQuiet:HallIvory,false,false,HallLeft);
        if(Event.current.type==EventType.Repaint){
            var rail=new Rect(r.xMax-78,r.center.y-15,70,30);
            Color tint=locked?HallQuiet:on?HallMint:HallIce;
            GUI.DrawTexture(rail,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                on?new Color(.04f,.47f,.4f,locked?.45f:.88f):new Color(.215f,.269f,.31f),0,15);
            GUI.DrawTexture(new Rect(rail.x+(on?43:3),rail.y+3,24,24),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                hover?Color.white:tint,0,12);
            if(on)ResultDiamond(rail.x+19,rail.center.y,7,tint);else Fill(new Rect(rail.x+45,rail.center.y-1,12,2),tint);
        }
        bool tapped=CouncilTap(id,r);
        GUI.enabled=was;
        return tapped;
    }
    void DrawCampaignScreenOptions(){
        bool mobile=SettingsLayout035.Mobile;
        HallSubheading(101,"ИЗОБРАЖЕНИЕ");
        draft.quality=HallChoice("settings.quality",139,"Качество графики",AtlasQuality,draft.quality);
        int frame=System.Array.IndexOf(HallRates,draft.fps);
        draft.fps=HallRates[HallChoice("settings.fps",200,"Частота кадров",HallFrameLabels,Mathf.Max(0,frame))];
        if(mobile){
            CouncilText(new Rect(345,274,835,52),"Экран устройства",22,HallIvory,true,false,HallLeft);
            var view=new Rect(345,328,871,54);
            CouncilText(view,Screen.width+" × "+Screen.height+"   ·   На весь экран",21,HallIce,false,false,HallLeft);
            DrawAtlasIcon(6,new Rect(1149,295,58,56));
        }else{
            CouncilText(new Rect(345,261,274,60),"Разрешение",21,HallIvory,false,false,HallLeft);
            if(CouncilLink("settings.resolution.prev",new Rect(650,261,95,60),"←"))draft.resolution=(draft.resolution+sizes.Length-1)%sizes.Length;
            CouncilText(new Rect(752,261,375,60),sizes[draft.resolution],22,HallGold,true);
            if(CouncilLink("settings.resolution",new Rect(1130,261,95,60),"→"))draft.resolution=(draft.resolution+1)%sizes.Length;
            draft.fullscreen=HallChoice("settings.fullscreen",322,"Режим экрана",HallScreenModes,draft.fullscreen?1:0)==1;
        }
        if(HallToggle("settings.vsync",new Rect(341,383,884,60),"Вертикальная синхронизация",draft.vsync))draft.vsync=!draft.vsync;
        HallSubheading(450,"ПОЛЕ БОЯ");
        bool enforced=activeChallenge!=null||onlineMatch;
        if(HallToggle("settings.fog",new Rect(341,486,420,59),"Туман войны",onlineMatch?onlineFog:activeChallenge!=null||draft.fogOfWar,
            enforced,enforced?(onlineMatch?"Задаётся правилами матча":"Включён в испытании"):null))draft.fogOfWar=!draft.fogOfWar;
        if(HallToggle("settings.softfog",new Rect(811,486,414,59),"Мягкое затемнение",draft.softFog))draft.softFog=!draft.softFog;
        var theme=new Rect(341,552,884,59);
        if(CouncilHot(theme))CitadelWash(theme,new Color(.45f,.73f,1,.085f),true);
        CouncilText(new Rect(345,552,420,59),"Тема боевого интерфейса",21,HallIvory,false,false,HallLeft);
        CouncilText(new Rect(775,552,434,59),HudTheme.Names[DraftTheme]+"    →",21,HallGold,true,false,HallRight);
        if(CouncilTap("settings.theme",theme))ThemesOpen=true;
    }
    float HallSlider(Rect block,string labelText,float value,float min,float max,string amount){
        CouncilText(new Rect(block.x,block.y,block.width-100,42),labelText,22,HallIvory,false,false,HallLeft);
        CouncilText(new Rect(block.xMax-100,block.y,100,42),amount,22,HallGold,true,false,HallRight);
        return DrawAtlasSlider(new Rect(block.x,block.y+42,block.width,60),value,min,max);
    }
    void HallArt(Rect r,int scene,Color shade){
        if(Event.current.type!=EventType.Repaint)return;
        Fill(r,HallInk);AtlasScene(scene,r);
        CitadelWash(r,shade);
        Fill(new Rect(r.x,r.y,r.width,1),CitadelRule);
        Fill(new Rect(r.x,r.yMax-1,r.width,1),CitadelRule);
    }
    void HallAudio(){
        HallSubheading(107,"ГРОМКОСТЬ");
        HallArt(new Rect(343,167,874,140),2,new Color(.021f,.043f,.058f,.57f));
        draft.volume=HallSlider(new Rect(345,336,869,107),"Общая громкость",draft.volume,0,1,Mathf.RoundToInt(draft.volume*100)+"%");
        draft.musicVolume=HallSlider(new Rect(345,472,869,107),"Музыка и вступительный ролик",draft.musicVolume,0,1,Mathf.RoundToInt(draft.musicVolume*100)+"%");
    }
    void HallControls(){
        HallSubheading(107,"КАМЕРА");
        var pref=StartCamera(draft);
        draft.cameraSpeed=HallSlider(new Rect(346,173,324,104),"Скорость камеры",draft.cameraSpeed,.5f,2,draft.cameraSpeed.ToString("F1")+"×");
        float old=pref.Distance;
        float distance=HallSlider(new Rect(346,300,324,104),"Стартовая дистанция",old,MinimumStartDistance,MaximumStartDistance,Mathf.RoundToInt(old*100)+"%");
        if(old!=distance)pref.Distance=Mathf.Round(distance*100)*.01f;
        DrawStartCameraPreview(new Rect(718,169,496,274));
        CouncilText(new Rect(710,445,515,41),"Предпросмотр стартовой позиции",17,HallIce);
        if(HallToggle("settings.flyin",new Rect(342,506,885,78),"Пролёт перед боем",pref.FlyIn,false,"От центра карты к вашему строителю"))pref.FlyIn=!pref.FlyIn;
    }
    bool HallPortal(string id,float y,string title,string detail,int scene){
        var r=new Rect(344,y,874,105);
        bool hover=CouncilHot(r);
        var pic=new Rect(r.x+1,y+2,246,101);
        Fill(r,new Color(.012f,.056f,.085f,hover?.85f:.66f));
        if(scene>=0){
            AtlasScene(scene,pic);
            CitadelWash(pic,new Color(.013f,.047f,.079f,.89f),true);
        }else if(campaignIcons)DrawAtlasIcon(-scene,new Rect(428,y+25,52,54));
        CouncilText(new Rect(611,y+8,488,49),title,25,hover?HallGold:HallIvory,true,false,HallLeft);
        CouncilText(new Rect(611,y+51,498,40),detail,19,HallIce,false,false,HallLeft);
        CouncilText(new Rect(1119,y,92,105),"→",25,HallGold);
        Fill(new Rect(r.x,y,r.width,1),hover?HallGold:HallLine);
        return CouncilTap(id,r);
    }
    void HallResources(){
        HallSubheading(107,"ИГРОВЫЕ РЕСУРСЫ");
        bool mobile=MobileContent.Active||SettingsLayout035.PreviewMobile;
        float y=mobile?157:187,step=mobile?115:132;
        if(HallPortal("settings.models",y,"Модели бойцов",HdModels.Busy?"Загрузка…":HdModels.Active?"Reforged":"Скачать Reforged",3)){
            HdModels.Panel=true;MapArt.Panel=false;
        }
        var fieldSlot=new Rect(345,y+step,870,82);
        Fill(fieldSlot,new Color(.03f,.06f,.084f,.60f));
        CouncilText(new Rect(fieldSlot.x+24,fieldSlot.y,445,82),"Игровая карта",24,HallIvory,true,false,HallLeft);
        CouncilText(new Rect(fieldSlot.x+445,fieldSlot.y,392,82),"Классическая HD",22,HallGold,true,false,HallRight);
        if(mobile&&HallPortal("settings.downloads",y+step*2,"Загрузки","Расы, оформление и озвучка",-9))showResourceDownloads=true;
        if(HallPortal("settings.updates",y+step*(mobile?3:2),"Обновления","Установлена версия "+Version,-5)){
            showUpdatePanel=true;
            StartCoroutine(CheckGameRelease());
        }
    }
    void HallPrivacy(){
        HallSubheading(107,"ДОСТУП К ИСПЫТАНИЯМ");
        HallArt(new Rect(344,170,873,209),1,new Color(.017f,.039f,.058f,.76f));
        if(HallToggle("settings.friend-viewing",new Rect(341,405,884,69),"Друзья могут смотреть мои испытания",!draft.disableFriendViewing))
            draft.disableFriendViewing=!draft.disableFriendViewing;
        CouncilText(new Rect(345,484,848,84),draft.disableFriendViewing?
            "После применения друзья не смогут подключиться к просмотру. Текущие зрители отключатся.":
            "Друзья могут присоединиться к просмотру из списка друзей. Управление останется у вас.",
            19,HallIce,false,true,TextAnchor.UpperLeft);
    }
    void HallDisplayDialog(){
        Fill(CouncilFull,new Color(.003f,.012f,.024f,.85f));
        var box=new Rect(305,213,670,277);
        Fill(box,HallInk);CouncilThread(640,214,1060,HallGold);CouncilThread(640,490,1060,HallGold);
        CouncilText(new Rect(328,235,624,58),"Сохранить новый режим экрана?",27,HallIvory,true);
        CouncilText(new Rect(328,304,624,52),"Автоматический возврат через "+Mathf.Max(0,Mathf.CeilToInt(screenDeadline-Time.unscaledTime))+" с",20,HallIce);
        if(CouncilLink("settings.revert",new Rect(343,378,268,80),"Вернуть"))RevertDisplay();
        if(CouncilPrimary("settings.keep",new Rect(656,378,279,80),"Сохранить"))SaveSettings();
    }

}
}
