using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    LegendStage legendStage;
    HumanMatch.Legend activeLegend;
    AudioClip legendMusic;
    AudioSource legendSource,legendDuck;
    float legendVolume,legendTime;
    string legendTitle,legendSubtitle;
    int legendRace;

    void CloseLegend(){
        if(legendDuck)legendDuck.volume=legendVolume;
        legendDuck=null;
        if(legendSource)legendSource.Stop();
        legendStage?.Dispose();legendStage=null;
        if(legendMusic)Destroy(legendMusic);
        legendSource=null;legendMusic=null;activeLegend=null;legendTime=0;
    }

    bool UpdateLegend(){
        if(match==null||!match.LegendActive){
            if(activeLegend!=null)CloseLegend();
            return false;
        }
        controls.InputBlocked=true;controls.EdgePan=false;
        controls.buildGrid.SetActive(false);selectionPending=selectionDragging=false;
        accumulator=0;
        var cue=match.Reveal;
        if(activeLegend!=cue){
            CloseLegend();
            activeLegend=cue;
            legendRace=BattleOwnerRace(cue.owner);
            var line=cue.kind>=0?match.Lines[cue.kind]:null;
            bool building=line==null||!line.Producer;
            string name=building?line?.name:line.unitName;
            legendTitle=string.IsNullOrWhiteSpace(name)?RaceTitle(legendRace):name;
            legendSubtitle=(cue.owner==0?"Ваша сторона":HumanMatch.SideOf(cue.owner)==0?"Союзник":"Противник")
                +"   •   "+RaceTitle(legendRace);
            legendTime=cue.age;
            try {
                GameObject prefab=null,pair=null;
                if(line?.unit=="e00E"){
                    int first=match.Kind("n02K"),second=match.Kind("n02L");
                    if(first>=0)prefab=RaceModel(cue.owner,first,false);
                    if(second>=0)pair=RaceModel(cue.owner,second,false);
                }else if(line!=null)prefab=RaceModel(cue.owner,cue.kind,building);
                if(!prefab&&line!=null)prefab=RaceModel(cue.owner,cue.kind,true);
                var batch=HumanFxBatch();
                var shader=batch?batch.GetComponent<MeshRenderer>().sharedMaterial.shader:null;
                legendStage=new LegendStage(legendRace,prefab,building,shader,Application.isMobilePlatform?960:1440,pair);
                RepairHydraUv(legendStage.actor);
                if(options.musicVolume>0){
                    var notes=LegendScore.Compose(legendRace);
                    legendMusic=AudioClip.Create("Legend "+legendRace,notes.Length,1,LegendScore.Rate,false);
                    legendMusic.SetData(notes,0);
                    legendSource=legendStage.root.AddComponent<AudioSource>();
                    legendSource.clip=legendMusic;legendSource.spatialBlend=0;
                    legendSource.volume=options.musicVolume;legendSource.priority=8;
                    legendSource.time=Mathf.Min(legendTime,legendMusic.length-.015f);
                    legendDuck=bossSoundtrack;
                    if(legendDuck){legendVolume=legendDuck.volume;legendDuck.volume*=.14f;}
                    legendSource.Play();
                }
            }catch(System.Exception ex){Debug.LogException(ex);}
        }else if(!match.NetworkReplica){
            match.AdvanceLegend(Time.unscaledDeltaTime);
            if(match.Reveal!=cue){
                CloseLegend();
                if(match.LegendActive)return UpdateLegend();
                // Consume this frame so input held during the finale cannot issue an order.
                return true;
            }
            legendTime=cue.age;
        }else{
            // Interpolate up to one snapshot ahead. A stale connection cannot end the lock.
            legendTime=Mathf.Clamp(legendTime+Time.unscaledDeltaTime,cue.age,cue.age+.14f);
        }
        if(legendSource&&legendSource.isPlaying&&legendTime<HumanMatch.LegendSeconds-.1f&&
            Mathf.Abs(legendSource.time-legendTime)>.25f)legendSource.time=legendTime;
        legendStage?.Animate(legendTime);
        return true;
    }

    void DrawLegend(){
        var full=new Rect(-guiOrigin.x/guiScale,-guiOrigin.y/guiScale,Screen.width/guiScale,Screen.height/guiScale);
        Fill(full,Color.black);
        if(activeLegend!=match.Reveal||Event.current.type!=EventType.Repaint)return;
        float age=legendTime,fade=Mathf.Clamp01(age/.29f)*Mathf.Clamp01((HumanMatch.LegendSeconds-age)/.38f);
        Color tint=legendStage?.Tint??Color.white;
        if(legendStage!=null)
            GUI.DrawTexture(new Rect(0,55,1280,560),legendStage.frame,ScaleMode.StretchToFill,false);
        if((legendStage==null||!legendStage.actor)&&RaceEmblem(legendRace) is Texture2D emblem)
            GUI.DrawTexture(new Rect(506,201,268,268),emblem,ScaleMode.ScaleToFit);
        float b=Mathf.SmoothStep(0,1,(age-.48f)/.58f);
        var saved=GUI.color;
        void Line(float y,float height,int font,string value,Color color){
            var style=new GUIStyle(heading){alignment=TextAnchor.MiddleCenter,fontSize=font,
                wordWrap=false,clipping=TextClipping.Clip,richText=false};
            var text=new GUIContent(value);
            while(style.fontSize>18&&style.CalcSize(text).x>1160)style.fontSize--;
            style.normal.textColor=color;
            GUI.Label(new Rect(48,y,1184,height),text,style);
        }
        Line(3,49,22,legendSubtitle,Color.Lerp(Color.white,tint,.38f));
        Fill(new Rect(640-460*b,54,920*b,1),tint*.8f);
        Fill(new Rect(640-505*b,614,1010*b,2),tint*.9f);
        GUI.color=new Color(1,1,1,b);
        Line(620,31,20,LegendStage.Titles[legendRace].ToUpperInvariant(),Color.Lerp(tint,Color.white,.28f));
        Line(647+13*(1-b),62,44,legendTitle,new Color(1,.94f,.78f));
        GUI.color=saved;
        Fill(full,new Color(0,0,0,1-fade));
    }
}
}
