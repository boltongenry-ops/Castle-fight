using UnityEngine;

namespace CastleFight {
public sealed partial class PcGame {
    sealed class WeaverSilk {
        internal PcModel actor,subject;
        internal Transform mouth;
        internal Vector2 point;
        internal Vector3 radii;
        internal float since;
        internal bool active,repairing;
    }

    static readonly Color WeaverThread=new Color(.91f,.80f,1);
    static readonly Color WeaverMend=new Color(.75f,.98f,.89f);
    readonly WeaverSilk[] weaverSilk=new WeaverSilk[4];

    void RenderWeaverSilk(BattleVfxBatch fx,Camera camera){
        for(int owner=0;owner<match.OwnerCount;owner++){
            var actor=builders[owner];
            if(!actor||actor.appearanceKey!=NerubWeaverAppearance)continue;
            var worker=match.Builders[owner];
            var silk=weaverSilk[owner]??=new WeaverSilk();
            if(!TryBuilderWorkTarget(worker,out var target,out var point,out var subject)||
                !actor.isActiveAndEnabled||!FogVisible(worker.position)||!FogVisible(point)){
                silk.active=false;
                continue;
            }
            if(!HumanScreenVisible(camera,target))continue;

            bool newActor=silk.actor!=actor;
            if(newActor){
                silk.actor=actor;
                silk.mouth=null;
                foreach(var socket in actor.animatedRoot.GetComponentsInChildren<Transform>())
                    if(socket.name=="SilkMouth"){silk.mouth=socket;break;}
            }
            if(newActor||!silk.active||silk.subject!=subject||silk.point!=point||silk.repairing!=worker.repairing){
                silk.active=true;
                silk.subject=subject;
                silk.point=point;
                silk.repairing=worker.repairing;
                silk.since=Time.time;
                bool castle=worker.repairing&&worker.repairUnit<=0&&worker.repairBuilding<=0;
                silk.radii=WeaverSiteRadii(subject,castle);
            }
            Vector3 from=silk.mouth?silk.mouth.position:actor.transform.position+actor.transform.forward*.59f+Vector3.up*1.15f;
            DrawWeaverSilk(fx,from,World(point),subject?subject.transform.localScale.x:1,
                silk.radii,Time.time-silk.since,worker.repairing?WeaverMend:WeaverThread);
        }
    }

    static Vector3 WeaverSiteRadii(PcModel subject,bool castle){
        if(!subject)return castle?new Vector3(5.1f,5.5f,5.4f):new Vector3(1.43f,2.4f,1.43f);
        var bounds=subject.BodyBounds();
        float scale=Mathf.Max(.4f,subject.transform.localScale.x);
        return new Vector3(Mathf.Clamp(bounds.extents.x/scale,.72f,6.2f),
                           Mathf.Clamp(bounds.size.y/scale,1.3f,6.4f),
                           Mathf.Clamp(bounds.extents.z/scale,.72f,6.2f));
    }

    static void DrawWeaverSilk(BattleVfxBatch fx,Vector3 mouth,Vector3 foot,float scale,Vector3 radii,
                               float age,Color color){
        radii*=scale;
        Vector3 approach=mouth-foot;
        float face=Mathf.Atan2(approach.z,approach.x);
        float charge=.76f+.22f*Mathf.Cos(age*6.283f);

        Vector3 StrandPoint(float angle,float height){
            float taper=Mathf.Lerp(1.09f,.68f,height);
            return foot+new Vector3(Mathf.Cos(angle)*radii.x*taper,
                .12f+height*radii.y,Mathf.Sin(angle)*radii.z*taper);
        }

        // Silken strands sag between their anchor points as they start to wrap the site.
        for(int band=0;band<3;band++){
            float progress=Mathf.Clamp01((age-band*.13f)*3.3f);
            if(progress<=0)continue;
            float elevation=.18f+band*.196f;
            int segments=band==0?16:12;
            float width=.033f+(.007f*band);
            float first=face-2.27f+band*.21f;
            Vector3 previous=StrandPoint(first,elevation);
            for(int i=1;i<=segments;i++){
                float angle=first+4.68f*i/segments*progress;
                float droop=Mathf.Sin(i*1.5f+band*.7f)*.055f;
                Vector3 next=StrandPoint(angle,elevation+droop);
                fx.Stroke(previous,next,width,color,.69f-.09f*band);
                previous=next;
            }
        }
        float lace=Mathf.Clamp01((age-.13f)*2.8f);
        for(int i=0;i<7&&lace>0;i++){
            float angle=face-1.97f+i*.65f;
            Vector3 anchor=StrandPoint(angle,.10f+(i%3)*.043f);
            Vector3 knot=StrandPoint(angle+.20f,.35f+(i%2)*.08f);
            Vector3 top=StrandPoint(angle-.09f,.60f+(i%3)*.032f);
            fx.Stroke(anchor,Vector3.Lerp(anchor,knot,lace),.030f,color,.63f*lace);
            fx.Stroke(knot,Vector3.Lerp(knot,top,lace),.037f,color,.73f*lace);
            Vector3 cross=StrandPoint(angle+.45f,.19f+(i%2)*.067f);
            fx.Stroke(knot,Vector3.Lerp(knot,cross,lace),.027f,color,.53f*lace);
        }

        for(int strand=0;strand<3;strand++){
            Vector3 attach=StrandPoint(face+(strand-1)*.48f,.26f+strand*.13f);
            Vector3 previous=mouth;
            float extend=Mathf.Clamp01(age*9f-strand*.28f);
            for(int i=1;i<=5&&extend>0;i++){
                float t=i*.20f*extend;
                Vector3 p=Vector3.Lerp(mouth,attach,t);
                p.y-=Mathf.Sin(t*Mathf.PI)*(.12f+strand*.07f);
                fx.Stroke(previous,p,.052f,color,charge);
                previous=p;
            }
            float flash=Mathf.Repeat(age*2.1f+strand*.31f,1);
            if(flash<extend){
                Vector3 bead=Vector3.Lerp(mouth,attach,flash)-Vector3.up*Mathf.Sin(flash*Mathf.PI)*(.12f+strand*.07f);
                fx.Glow(bead,.104f,.09f,color,.74f,4);
            }
        }
    }
}
}
