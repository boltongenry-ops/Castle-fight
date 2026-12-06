using System;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class HumanMatch {
    internal static bool NorthernShackle(Effect e)=>e.left>0&&
        (e.group=="northern_ice_chains"||e.group==WinterChain||e.group==WinterQueenFreeze);

    internal static bool WoodlandPoison(string id)=>id is "A0AO" or "A0AP" or "A0AT";

    internal static bool NorthernNaturePulse(string key) =>
        key?.StartsWith("north:", StringComparison.Ordinal) == true ||
        key?.StartsWith("nature:", StringComparison.Ordinal) == true;
}

public sealed partial class PcGame {
    static readonly Color IceGlass = new Color(.40f,.79f,1f);
    static readonly Color IceShade = new Color(.18f,.45f,.69f);
    static readonly Color FrostWhite = new Color(.82f,.97f,1f);
    static readonly Color MossLight = new Color(.48f,.81f,.24f);
    static readonly Color BarkShade = new Color(.40f,.28f,.14f);
    static readonly Color Blossom = new Color(1f,.77f,.65f);
    static readonly Color AstralLight = new Color(.69f,.82f,.95f);

    void DrawNorthernNatureActor(BattleVfxBatch fx,HumanMatch.Unit unit,PcModel view,Vector3 feet,float height,float time) {
        float width=Mathf.Clamp(height*.36f,.75f,2.4f);
        var body=view.transform.position;
        float armorOpacity=0,iceGrowth=0,iceOpacity=0;
        bool chill=false,rage=false,astral=false,renew=false,parasite=false,web=false,sleep=false,poison=false,corrosion=false;
        foreach(var status in unit.effects) {
            if(status.left<=0)continue;
            chill|=status.id is "A03Y" or "A043" or "A05B" or "A081";
            if(status.id is "A03Z" or "A040")armorOpacity=Mathf.Max(armorOpacity,Mathf.Clamp01(status.left*3));
            if(HumanMatch.NorthernShackle(status)) {
                iceGrowth=Mathf.Max(iceGrowth,Mathf.Clamp01((status.lifetime-status.left)*7f+.35f));
                iceOpacity=Mathf.Max(iceOpacity,Mathf.Clamp01(status.left*3f));
            }
            rage|=status.id is "aspect_north_rage" or "A0B7" or "A0B8";
            astral|=HumanMatch.AstralStatus(status.config);
            renew|=status.id is "A0AW" or "A0AX";
            parasite|=status.id=="A0AV";
            poison|=HumanMatch.WoodlandPoison(status.id);
            corrosion|=status.id=="A0C9";
            web|=status.id is "A0AR" or "A0AS";
            sleep|=status.id=="Asla" && (unit.bearPhase==1||match.Lines[unit.kind].unit is "n029" or "n02B");
        }
        if(chill) {
            fx.Ground(feet,width*1.35f,IceShade,.34f,7,time*.3f);
            for(int i=0;i<4;i++) {
                float t=Mathf.Repeat(time*.67f+i*.25f,1);
                var snow=body+Radial(i*2.4f+time*.53f)*width+Vector3.up*(.15f+height*(1-t)*.65f);
                fx.Glow(snow,.13f,.13f,FrostWhite,Mathf.Sin(t*Mathf.PI)*.82f);
            }
        }
        if(iceOpacity>0||armorOpacity>0) {
            var sockets=HumanSocket(view);
            if(sockets.iceHeight<=0) {
                float extent=view.ClassicHeight;
                if(extent<=0) {
                    var skin=view.GetComponentInChildren<SkinnedMeshRenderer>();
                    if(skin)extent=skin.bounds.size.y;
                }
                sockets.iceHeight=Mathf.Clamp(extent>0?extent:height,1.4f,5.6f);
            }
            float iceHeight=sockets.iceHeight;
            float iceWidth=Mathf.Clamp(iceHeight*.35f,.86f,2.4f);
            if(iceOpacity>0)IceShackles(fx,body,iceWidth,iceHeight,iceGrowth,iceOpacity);
            if(armorOpacity>0)FrostArmor(fx,view.transform,body,iceWidth,iceHeight,armorOpacity,time);
        }
        if(rage)for(int i=0;i<3;i++) {
            var shoulder=body+Radial(i*2.09f+time*1.2f)*width*.61f+Vector3.up*(height*.62f);
            fx.Glow(shoulder,.37f,.62f,Ember,.67f,9,time*.9f+i*.6f);
        }
        if(astral) {
            for(int i=0;i<3;i++) {
                float phase=Mathf.Repeat(time*.57f+i*.3333f+unit.id*.31f,1);
                var direction=Radial(i*2.39996f+unit.id);
                var wisps=body+direction*width*(.63f+phase*.50f)+Vector3.up*(.20f+height*.66f*phase);
                fx.Glow(wisps,width*(.48f+phase*.36f),height*.16f,AstralLight,
                    Mathf.Sin(phase*Mathf.PI)*.48f,14,phase);
            }
        }
        if(unit.auraIds.Contains("A042")||unit.auraIds.Contains("A0B0")) {
            bool arcane=unit.auraIds.Contains("A042");
            for(int i=0;i<2;i++) {
                float phase=Mathf.Repeat(time*.55f+i*.50f+unit.id*.31f,1);
                var radial=Radial(i*Mathf.PI+time*.90f);
                var mote=body+radial*width*.90f+Vector3.up*(.38f+phase*height*.8f);
                float light=Mathf.Sin(phase*Mathf.PI)*.82f;
                if(arcane)fx.Stroke(mote-Vector3.up*.29f,mote,.080f,FrostWhite,light);
                else ElfLeaf(fx,mote,Vector3.up+radial*.45f,.34f,MossLight,light);
            }
        }
        if(poison||corrosion) {
            var venom=corrosion?new Color(.84f,.92f,.27f):new Color(.74f,.99f,.29f);
            var stain=new Color(.30f,.39f,.08f);
            for(int i=0;i<3;i++) {
                float drip=Mathf.Repeat(time*.93f+i*.3333f+unit.id*.31f,1);
                var edge=Radial(i*2.39996f+unit.id*.68f);
                var drop=body+edge*width*(.72f+drip*.40f)+Vector3.up*(.20f+height*(.72f-.63f*drip));
                float a=Mathf.Sin(drip*Mathf.PI);
                fx.Glow(drop,.17f,.25f,stain,a*.93f,6);
                fx.Glow(drop+Vector3.up*.067f,.12f,.16f,venom,a*.94f,6);
                if(i==0)fx.Glow(drop+Vector3.up*.33f,.34f,.45f,stain,a*.66f,14,drip);
            }
        }
        if(renew) {
            fx.Ground(feet,width*1.17f,MossLight,.57f,0);
            for(int i=0;i<3;i++) {
                float phase=Mathf.Repeat(time*.74f+i*.33f,1);
                var leaf=body+Radial(i*2.0944f+phase)*width+Vector3.up*(.18f+phase*height);
                ElfLeaf(fx,leaf,Vector3.up+Radial(i)*.45f,.38f,MossLight,Mathf.Sin(phase*Mathf.PI));
            }
        }
        if(web)NatureSilk(fx,body+Vector3.up*height*.52f,width,height,.68f,time);
        if(parasite) {
            var back=body+Vector3.up*(height*.77f);
            for(int i=0;i<3;i++) {
                var p=back+fx.Right*(i-1)*width*.25f+Vector3.up*(.12f*Mathf.Sin(time*6+i));
                fx.Glow(p,.21f,.31f,i==1?MossLight:BarkShade,.86f,6);
            }
        }
        if(sleep) {
            fx.Ground(feet,width*2.1f,MossLight,.34f,7,time*.25f);
            for(int i=0;i<3;i++) {
                float p=Mathf.Repeat(time*.61f+i*.3333f,1f);
                var mote=body+fx.Right*(.66f*Mathf.Sin(p*2.9f))+Vector3.up*(height*.82f+p*height*.58f);
                fx.Quad(mote,fx.Right*.23f,fx.Up*.29f,Blossom,Mathf.Sin(Mathf.PI*p),12,time*.35f);
            }
        }
        if(match.Lines[unit.kind].unit=="n02E") WoodlandVortex(fx,feet,Mathf.Max(3,height),time);
    }

    void RenderNorthernNaturePulses(BattleVfxBatch fx,Camera camera) {
        float time=match.Elapsed;
        foreach(var orb in match.NorthernOrbs) {
            var p=Vector2.Lerp(orb.previous,orb.position,Mathf.Clamp01(orb.accumulator/.04f));
            var position=World(p)+Vector3.up*HumanMatch.F(match.Abilities["A04I"],"orbFlyHeight",10);
            if(RosterVisible(camera,position))WinterOrb(fx,position,time+orb.id*.10f);
        }
        foreach(var pulse in match.Pulses) {
            if(!HumanMatch.NorthernNaturePulse(pulse.fx)||!ShowLegacyPulse036(pulse))continue;
            var ground=World(pulse.position);
            if(!HumanScreenVisible(camera,ground,.36f))continue;
            DrawNorthernNaturePulse(fx,pulse,ground);
            Art036.rendered.Add(pulse.id);
        }
    }

    void DrawNorthernNaturePulse(BattleVfxBatch fx,HumanMatch.Pulse pulse,Vector3 ground) {
        float age=pulse.age,duration=pulse.duration,progress=Mathf.Clamp01(age/duration);
        float fade=Fade(age,duration),radius=Mathf.Clamp(pulse.radius,1.3f,14f);
        Vector3 body=ground;
        float height=2.2f;
        if(units.TryGetValue(pulse.visualUnitId,out var actor)&&actor) {
            body=actor.transform.position;
            height=Mathf.Clamp(actor.ClassicHeight,1.1f,6f);
        }
        Vector3 chest=body+Vector3.up*(height*.57f);
        switch(pulse.fx) {
        case "north:north_nova":
            FrostBloom(fx,ground,radius,age,duration,pulse.id);
            break;
        case "north:north_howl":
            for(int i=0;i<3;i++) {
                float travel=Mathf.Clamp01(progress*1.7f-i*.18f);
                if(travel<=0||travel>=1)continue;
                WindFront(fx,body+Vector3.up*(height*(.13f+i*.28f)),radius*travel,
                    FrostWhite,Mathf.Sin(travel*Mathf.PI)*.90f,i+age,Mathf.PI*2);
            }
            break;
        case "north:north_stomp":
        case "north:crush":
        case "nature:crush": {
            bool ice=pulse.fx!="nature:crush";
            var dust=ice?new Color(.68f,.78f,.82f):new Color(.65f,.47f,.31f);
            float reach=radius*(.29f+.71f*Mathf.SmoothStep(0,1,progress*1.65f));
            fx.Ground(ground,reach,BarkShade,fade*.91f,15,progress);
            for(int i=0;i<7;i++) {
                float life=age-i*.015f;
                if(life<=0||life>.66f)continue;
                var outward=Radial(i*2.39996f+pulse.id*.20f);
                var edge=Vector3.Cross(outward,Vector3.up);
                var chunks=ground+outward*reach*(.52f+.09f*(i%4))+Vector3.up*(.15f+life*3.1f-3.1f*life*life);
                fx.Glow(chunks,.82f+life*2,.55f+life*.8f,dust,Fade(life,.66f)*.75f,14,life);
                fx.FrostShard(chunks,Vector3.up,edge,.24f+(i%3)*.10f,.15f+(i%2)*.10f,
                    ice?IceShade:BarkShade,Fade(life,.55f)*.84f);
            }
            break;
        }
        case "north:shackle":
            fx.Glow(chest,.68f,.63f,FrostWhite,fade*.71f,14,progress);
            fx.Spray(chest,age,FrostWhite,8,Mathf.Min(radius*2,8),.64f);
            break;
        case "north:freeze":
            IceShackles(fx,ground,Mathf.Clamp(radius*.61f,1.6f,7),height,Mathf.Clamp01(age*5.5f),fade);
            fx.Spray(ground+Vector3.up*.5f,age,FrostWhite,8,Mathf.Min(radius*2,8),.64f);
            break;
        case "north:rage":
            for(int i=0;i<5;i++) {
                var spark=body+Radial(i*1.257f+age*2.4f)*(.52f+progress*.76f);
                fx.Glow(spark+Vector3.up*(height*.43f),.47f,.92f,Ember,fade,9,age+i*.8f);
            }
            fx.Spray(chest,age,Gold,9,3.8f,.59f);
            break;
        case "north:orb":
            WinterOrb(fx,ground+Vector3.up*pulse.visualEndHeight,match.Elapsed+pulse.id*.10f);
            break;
        case "north:blizzard":
            for(int i=0;i<3;i++)WindFront(fx,ground+Vector3.up*(i+1)*1.25f,radius*(.7f+.08f*i),IceGlass,
                Envelope(age,duration)*.58f,age*1.65f+i,Mathf.PI*1.35f);
            fx.Rising(ground,age,FrostWhite,12,radius,6,Envelope(age,duration));
            break;
        case "nature:heal":
        case "nature:renew":
            WoodlandBloom(fx,body,height,age,duration,pulse.fx=="nature:renew");
            break;
        case "nature:astral":
            for(int i=0;i<5;i++) {
                var drift=Radial(pulse.id+i*2.39996f);
                var vapor=body+drift*(.49f+age*2.1f)+Vector3.up*(height*(.18f+.13f*(i%3)));
                fx.Glow(vapor,.68f+age*.75f,height*.17f,AstralLight,fade*.62f,14,progress);
            }
            fx.Ground(ground,1.48f+age*1.72f,new Color(.72f,.81f,.94f),fade*.32f,14,progress);
            break;
        case "nature:feedback":
            fx.Glow(chest,.84f,.70f,BattleVfxBatch.Purple,fade,7,age);
            for(int i=0;i<3;i++) {
                var socket=chest+Radial(i*2.0944f+age*3.1f)*(.95f-age*.55f);
                fx.Lightning(chest,socket+Vector3.up*.45f,age+i,fade,4,.83f);
            }
            break;
        case "nature:dispel":
            for(int i=0;i<6;i++) {
                float t=age*3.4f;
                var position=chest+Radial(i*1.0472f)*t+Vector3.up*(.57f*Mathf.Sin(i+t));
                fx.Glow(position,.22f,.33f,FrostWhite,fade,6,age);
                fx.Stroke(position,position+Radial(i*1.0472f)*.48f,.06f,IceGlass,fade);
            }
            break;
        case "nature:poison":
        case "nature:corrosion":
            VenomSplash(fx,chest,pulse.fx=="nature:corrosion"?new Color(.90f,.97f,.38f):new Color(.76f,1f,.32f),age,duration);
            break;
        case "nature:parasite":
            fx.Spray(chest,age,MossLight,6,2.4f,.51f);
            fx.Glow(chest,.43f,.57f,MossLight,fade,6,age);
            break;
        case "nature:web":
            NatureSilk(fx,chest,.8f+fade*.48f,height,fade,age*3.2f);
            break;
        case "nature:grove":
        case "nature:ent":
        case "nature:spirit": {
            int stems=pulse.fx=="nature:grove"?5:3;
            var scale=pulse.fx=="nature:grove"?radius*.84f:radius*.43f;
            for(int i=0;i<stems;i++) {
                var radial=Radial(i*Mathf.PI*2/stems);
                var root=ground+radial*scale+Vector3.up*.09f;
                var tip=root+Vector3.up*(.34f+Mathf.Sin(progress*Mathf.PI)*2.1f)+radial*.5f;
                fx.Stroke(root,tip,.16f,BarkShade,fade);
                ElfLeaf(fx,tip,Vector3.up+radial,.62f,MossLight,fade);
                ElfLeaf(fx,Vector3.Lerp(root,tip,.64f),-radial,.44f,Blossom,fade);
            }
            fx.Rising(ground,age,MossLight,9,radius*.76f,2.8f,fade);
            break;
        }
        case "nature:taunt":
            for(int i=0;i<2;i++) {
                float t=Mathf.Clamp01(progress*1.7f-i*.20f);
                WindFront(fx,ground+Vector3.up*(.28f+i*.52f),radius*t,Gold,Mathf.Sin(t*Mathf.PI)*.76f,0,Mathf.PI*2);
            }
            break;
        case "nature:claw":
        case "north:claw":
        case "nature:dodge":
            for(int i=-1;i<=1;i++) {
                var start=chest+fx.Right*(i*.32f-.68f)+Vector3.up*(height*.28f);
                var end=start+fx.Right*(.7f+progress*.54f)-Vector3.up*(height*.64f);
                fx.Stroke(start,end,.085f,pulse.fx=="north:claw"?FrostWhite:Gold,fade);
            }
            break;
        case "nature:sleep":
            WoodlandBloom(fx,body,height*.55f,age,duration,true);
            break;
        }
    }

    static void FrostBloom(BattleVfxBatch fx,Vector3 center,float radius,float age,float duration,int seed) {
        float t=Mathf.Clamp01(age/duration);
        float extent=radius*(.37f+.63f*Mathf.SmoothStep(0,1,t*1.45f));
        float a=Fade(age,duration);
        fx.Ground(center,extent,FrostWhite,a*.88f,13,t);
        // Uneven layers of drifting powder and dense ice stay close to the impact on the ground.
        for(int i=0;i<12;i++) {
            var outward=Radial(seed*.31f+i*2.39996f);
            var side=Vector3.Cross(Vector3.up,outward);
            float reach=(.22f+(i%6)*.12f)*extent;
            float stagger=(i%4)*.044f;
            float present=age-stagger;
            if(present<0)continue;
            var basePoint=center+outward*reach+Vector3.up*.09f;
            float puff=Mathf.Clamp01(present*3);
            fx.Glow(basePoint+Vector3.up*(.37f+puff*.58f),1.03f+puff*1.24f,.61f+puff*.48f,
                i%4==0?IceGlass:FrostWhite,a*(.54f+.12f*(i%3)),14,puff);
            if(i%3==0)continue;
            float rise=Mathf.SmoothStep(0,1,present*6);
            var direction=(outward*(.27f+.17f*(i%4))+Vector3.up).normalized;
            fx.FrostShard(basePoint,direction,side,(.79f+.37f*(i%5))*rise,
                (.16f+.042f*(i%5))*rise,IceShade,a*(.89f+.13f*(i%2)));
        }
        for(int i=0;i<10;i++) {
            float life=age-i*.015f;
            if(life<=0||life>.56f)continue;
            var outward=Radial(seed*.47f+i*2.39996f);
            var side=Vector3.Cross(Vector3.up,outward);
            var drift=center+outward*(.39f+life*(1.9f+.45f*(i%5)))+Vector3.up*(.22f+(4.5f+i*.13f)*life-5.8f*life*life);
            var driftAxis=(outward*Mathf.Sin(life*8+i)+Vector3.up*Mathf.Cos(life*8+i)).normalized;
            fx.FrostShard(drift,driftAxis,side,.24f+(i%4)*.073f,.072f+(i%3)*.035f,
                FrostWhite,Fade(life,.56f));
        }
    }

    static void IceShackles(BattleVfxBatch fx,Vector3 body,float radius,float height,float rise,float a) {
        float growth=Mathf.SmoothStep(0,1,rise);
        fx.Ground(body,radius*1.35f,FrostWhite,a*.72f,13,growth);
        for(int i=0;i<5;i++) {
            var spoke=Radial(i*2.39996f+.38f);
            var edge=Vector3.Cross(Vector3.up,spoke);
            var foot=body+spoke*radius*(.76f+.11f*(i%3))+Vector3.up*.07f;
            float thickness=radius*(.30f+.047f*(i%3));
            float length=height*(.29f+.074f*(i%3))*growth;
            var lean=(Vector3.up-spoke*.33f).normalized;
            fx.FrostShard(foot,lean,edge,length,thickness,IceShade,a*.93f);
            if(i%2==0) {
                var outcrop=foot+spoke*radius*.20f;
                fx.FrostShard(outcrop,(Vector3.up+spoke*.38f).normalized,edge,
                    length*.62f,thickness*.64f,IceGlass,a*.83f);
            }
        }
    }

    static void FrostArmor(BattleVfxBatch fx,Transform model,Vector3 body,float width,float height,float a,float time) {
        // Two low side guards leave the head, weapon and health bar readable.
        var right=model.right;
        right.y=0;
        right.Normalize();
        var forward=Vector3.Cross(right,Vector3.up);
        var waist=body+Vector3.up*height*.43f;
        for(int sign=-1;sign<=1;sign+=2) {
            var outward=right*sign;
            var basePoint=waist+outward*width*.92f;
            var angle=(Vector3.up*.47f+forward*.68f+outward*.16f).normalized;
            var silver=new Color(.45f,.68f,.85f);
            fx.FrostShard(basePoint-forward*width*.45f,angle,outward,width*1.18f,width*.24f,IceShade,a*.62f);
            fx.FrostShard(basePoint+forward*width*.20f,(Vector3.up+outward*.29f).normalized,
                forward,height*.31f,width*.19f,silver,a*.76f);
            var air=basePoint+Vector3.up*height*.15f;
            fx.Glow(air,width*.63f,height*.17f,FrostWhite,a*.37f,14,Mathf.Repeat(time*.57f,1));
            float throb=.67f+.23f*Mathf.Sin(time*2.1f+sign);
            fx.Glow(air+forward*width*.33f,.13f,.13f,FrostWhite,a*throb,6);
        }
    }

    static void WoodlandBloom(BattleVfxBatch fx,Vector3 body,float height,float age,float duration,bool renewal) {
        var ground=body+Vector3.up*.10f;
        float progress=Mathf.Clamp01(age/duration),alpha=Envelope(age,duration);
        fx.Ground(ground,1.85f,MossLight,alpha*.76f,0,age);
        for(int i=0;i<(renewal?7:10);i++) {
            float lift=Mathf.Repeat(progress*1.12f+i*.087f,1f);
            var radial=Radial(i*2.39996f+progress*2.2f);
            var root=ground+radial*(.72f+lift*.62f);
            var flower=root+Vector3.up*(.24f+height*.90f*lift);
            var color=renewal?MossLight:i%2==0?Blossom:Ivory;
            float light=alpha*Mathf.Sin(lift*Mathf.PI);
            ElfLeaf(fx,flower,Vector3.up+radial,.49f,color,light);
            fx.Glow(flower,.26f,.26f,color,light*.98f);
            if(!renewal&&i%2==0) {
                for(int petal=0;petal<4;petal++) {
                    var direction=fx.Right*Mathf.Cos(petal*1.5708f+age)+fx.Up*Mathf.Sin(petal*1.5708f+age);
                    ElfLeaf(fx,flower+direction*.22f,direction,.35f,Blossom,light);
                }
            }
            if(!renewal)fx.Stroke(Vector3.Lerp(root,flower,.38f),flower,.07f,MossLight,light*.83f);
        }
        if(!renewal)fx.Glow(body+Vector3.up*height*.58f,.91f,height*.62f,Blossom,Fade(age,.59f)*.72f);
    }

    static void WinterOrb(BattleVfxBatch fx,Vector3 point,float time) {
        fx.Glow(point,.78f,.78f,IceGlass,.71f,7,time*.6f);
        fx.Glow(point,.35f,.48f,FrostWhite,.91f,2,time);
        for(int i=0;i<5;i++) {
            var axis=Radial(time*3.8f+i*1.2566f);
            var fragment=point+axis*(.64f+.12f*Mathf.Sin(i+time*3.5f));
            fx.Stroke(fragment,fragment+axis*.27f+Vector3.up*.28f,.084f,FrostWhite,.86f);
        }
    }

    static void NatureSilk(BattleVfxBatch fx,Vector3 center,float width,float height,float alpha,float time) {
        for(int i=0;i<4;i++) {
            var side=Radial(time*.10f+i*1.5708f)*width;
            var top=center+Vector3.up*height*.46f;
            var middle=center+side;
            var bottom=center-Vector3.up*height*.42f;
            fx.Stroke(top,middle,.047f,FrostWhite,alpha);
            fx.Stroke(middle,bottom,.047f,FrostWhite,alpha*.82f);
            fx.Stroke(middle,center+Radial(time*.10f+(i+1)*1.5708f)*width,.040f,Ivory,alpha*.67f);
        }
    }

    static void WoodlandVortex(BattleVfxBatch fx,Vector3 feet,float height,float time) {
        for(int i=0;i<4;i++) {
            float level=(i+.45f)/4.3f;
            float radius=.47f+level*1.8f;
            var center=feet+Vector3.up*(level*height);
            WindFront(fx,center,radius,level>.4f?MossLight:Ivory,.61f,time*3.6f+level*4.7f,Mathf.PI*1.31f);
            var leaf=center+Radial(time*3.6f+level*4.7f)*radius;
            ElfLeaf(fx,leaf,Vector3.up+Radial(time+i),.47f,MossLight,.86f);
        }
    }

    static void WindFront(BattleVfxBatch fx,Vector3 center,float radius,Color shade,float alpha,float angle,float span) {
        if(alpha<=.005f||radius<=.05f)return;
        const int steps=15;
        var last=center+Radial(angle)*radius;
        for(int i=1;i<=steps;i++) {
            float t=i/(float)steps;
            var next=center+Radial(angle+t*span)*radius;
            float band=.07f+Mathf.Sin(t*Mathf.PI)*.16f;
            fx.Stroke(last,next,band,shade,alpha*(.48f+.50f*Mathf.Sin(t*Mathf.PI)));
            last=next;
        }
    }
}
}
