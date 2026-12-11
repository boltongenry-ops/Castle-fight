using System;
using System.Collections.Generic;
using UnityEngine;
using static CastleFight.BattleVfxBatch;

namespace CastleFight {
public sealed partial class PcGame {
    enum SpellSurface { Ground, Cloud, Droplet, Flame, Shell, Strand, Glint, Sand }

    static readonly Color SeaFoam=new Color(.40f,.87f,.98f);
    static readonly Color JadeMist=new Color(.26f,1f,.57f);
    static readonly Color DuneSand=new Color(.78f,.51f,.27f);
    static readonly Color BlackViolet=new Color(.58f,.26f,.92f);
    static readonly Color RustRed=new Color(.93f,.16f,.12f);
    static readonly Color SwampGreen=new Color(.65f,.92f,.16f);

    void DrawRemainingRaceAuras(BattleVfxBatch fx,HumanMatch.Unit unit,PcModel model,float height,float time) {
        ulong painted=0;
        int count=0;
        if(unit.abilities.Contains("A09L")||unit.abilities.Contains("A10A"))Aura(RaceSpellLook.Welding,.98f);
        foreach(var effect in unit.effects) {
            if(effect.left<=0||VitalArt.Venom(effect.id)||VitalArt.Wound(effect.id))continue;
            Aura(RemainingRaceSpellArt.Status(effect.id),Mathf.Clamp01(effect.left*3),effect.root,effect.id);
            if(count>=3)return;
        }
        foreach(var id in unit.auraIds) {
            if(id is "A007" or "A07V" or "A10D")continue;
            Aura(RemainingRaceSpellArt.Status(id),unit.abilities.Contains(id)?.92f:.72f,status:id);
            if(count>=3)return;
        }
        if(unit.abilities.Contains("A012"))Aura(RaceSpellLook.HellFire,.91f,status:"A012");
        else if(unit.abilities.Contains("ANpi"))Aura(RaceSpellLook.HellFire,.91f,status:"ANpi");
        if(unit.abilities.Contains("ANAR"))Aura(RaceSpellLook.Web,.80f);
        if(unit.abilities.Contains("CT05"))Aura(RaceSpellLook.WarChant,.85f,status:"CT05");
        if(unit.spellTimers.TryGetValue("BHBz",out float berserk)&&berserk>0)Aura(RaceSpellLook.RedSmoke,.95f);
        if(unit.abilities.Contains("CT01")&&match.CentaurChargeProgress(unit)>.57f)Aura(RaceSpellLook.HoofDust,.82f);
        Aura(match.UltimateBattleArt(unit),.88f);
        if(model.raw=="n01U"&&unit.pose.StartsWith("Attack",StringComparison.Ordinal)) {
            var contact=model.transform.position+model.transform.forward*1.24f+Vector3.up*height*.43f;
            float spark=Mathf.Repeat(time*2.7f,1f);
            Sprite(fx,RaceSpellLook.Welding,contact,fx.Right*.74f,fx.Up*.64f,spark,(1-spark)*1.12f,SeaFoam,SpellSurface.Glint);
        }

        void Aura(RaceSpellLook look,float intensity,bool root=false,string status=null) {
            if(look==RaceSpellLook.None||count>=3)return;
            ulong bit=1UL<<(int)look;
            if((painted&bit)!=0)return;
            painted|=bit;
            count++;
            float r=Mathf.Clamp(height*.64f,1.25f,2.9f);
            var p=model.transform.position;
            if(status=="BHSl"){
                TowerArt.Murder(fx,World(PresentedNetworkActor(unit.id,unit.position)),Mathf.Clamp(r,1.42f,2.08f),time+unit.id*.31f,intensity,false);
                return;
            }
            switch(look) {
            case RaceSpellLook.Welding:case RaceSpellLook.SwampWard:case RaceSpellLook.BuilderWard:case RaceSpellLook.IronWard:
                var size=WardSize(model,r,height);
                Ward(fx,look,p,size.x,size.y,time,intensity);
                break;
            case RaceSpellLook.Bleeding:
                Bleed(fx,p,r,height,time,intensity);
                break;
            case RaceSpellLook.RavenMist:case RaceSpellLook.Hex:
                HexWisps(fx,p,r,height,time,intensity*.88f);
                break;
            case RaceSpellLook.SandCyclone:
                SteppeSand(fx,p,r*1.24f,height*.50f,time,intensity,status=="CT17",status=="CT11");
                break;
            case RaceSpellLook.HoofDust:
                SteppeHoofWake(fx,p,model.transform.forward,r,time,intensity);
                break;
            case RaceSpellLook.WarChant:
                bool guarded=status is "CT09" or "CT10" or "CT13";
                if(!guarded||!SteppeGuardContour(fx,model,intensity))
                    SteppeRally(fx,p,r*1.17f,height*.96f,time,intensity);
                break;
            case RaceSpellLook.SandSlash:
                if(root)WrapSilk(fx,p,r*.96f,height*.88f,time,intensity*.85f,look);
                else SteppeRally(fx,p,r*.84f,height*.66f,time,intensity*.54f);
                break;
            case RaceSpellLook.Web:
                if(root)WrapSilk(fx,p,r*1.22f,height,time,intensity);
                else {
                    GroundSpell(fx,look,p+Vector3.up*.14f,r*1.17f,time,intensity*.52f);
                    Plumes(fx,look,p,r,height*.54f,time,intensity*.70f,2);
                }
                break;
            case RaceSpellLook.HellFire when status is "A012" or "ANpi":
                InfernalAura(fx,p,r,time,intensity);
                break;
            case RaceSpellLook.HellFire:case RaceSpellLook.BrewFire:
                SpellMotion.Burn(fx,p,r,height*.75f,time,intensity,4,Ember);
                break;
            case RaceSpellLook.Exhaust:
                SpellMotion.Vents(fx,p,r,time,intensity);
                break;
            case RaceSpellLook.RedSmoke:case RaceSpellLook.BloodSeal:
                SpellMotion.Surge(fx,p,r,height,time,intensity,RustRed);
                break;
            case RaceSpellLook.Coral:case RaceSpellLook.JadeHeal:case RaceSpellLook.HerbalMotes:case RaceSpellLook.Coil:case RaceSpellLook.Blink:case RaceSpellLook.JadeRhythm:
                GroundSpell(fx,look,p+Vector3.up*.12f,r*1.1f,time,intensity*.74f);
                Particles(fx,look,p,r*1.13f,height*1.46f,time,intensity,7);
                if(look==RaceSpellLook.Coil)ArcFlash(fx,look,p,r*1.2f,height*1.25f,time,intensity);
                break;
            case RaceSpellLook.Paralysis:
                ArcFlash(fx,look,p,r,height*.99f,time,intensity);
                Particles(fx,look,p,r*.85f,height*.90f,time,intensity,4);
                break;
            case RaceSpellLook.SeaVenom:case RaceSpellLook.Venom:
                GroundSpell(fx,look,p+Vector3.up*.12f,r*1.3f,time,intensity);
                float rise=look==RaceSpellLook.SeaVenom?1.07f:.65f;
                fx.Rising(p,time,look==RaceSpellLook.SeaVenom?SeaFoam:SwampGreen,5,r*.84f,height*rise,intensity);
                Particles(fx,look,p,r*1.18f,height*rise*1.18f,time,intensity,6);
                break;
            default:
                GroundSpell(fx,look,p+Vector3.up*.12f,r*1.3f,time,intensity*.88f);
                Plumes(fx,look,p,r*1.12f,height*.86f,time,intensity,2);
                Particles(fx,look,p,r*1.16f,height*.95f,time,intensity,6);
                break;
            }
        }
    }

    static void InfernalAura(BattleVfxBatch fx,Vector3 feet,float radius,float time,float intensity) {
        float flicker=.88f+.12f*Mathf.Sin(time*4);
        fx.Ground(feet,radius*1.25f,Ember,intensity*.45f*flicker,0,0);
        fx.Ground(feet,radius*1.06f,Ember,intensity*.72f*flicker,1,time*.24f);
        int tongues=Application.isMobilePlatform?4:6;
        for(int i=0;i<tongues;i++){
            float phase=Mathf.Repeat(time*.96f+i*.618f,1);
            float angle=time*.62f+i*Mathf.PI*2/tongues;
            var radial=Radial(angle);
            var tangent=Radial(angle+Mathf.PI*.5f);
            float height=radius*(.21f+phase*.28f);
            var point=feet+radial*radius*(.87f+phase*.13f)+Vector3.up*(height*.64f);
            float light=intensity*Mathf.Sin(phase*Mathf.PI);
            Sprite(fx,RaceSpellLook.HellFire,point,tangent*radius*.27f,
                (fx.Up+tangent*.56f)*height,time+i,light*.82f,Ember,SpellSurface.Flame);
            var spark=point+Vector3.up*height+tangent*phase*radius*.42f;
            fx.Glow(spark,.10f,.13f,Gold,light*.81f);
        }
    }

    void RenderMechFlameLines(BattleVfxBatch fx,Camera camera) {
        foreach(var pulse in match.Pulses){
            if(pulse.fx!=HumanMatch.MechFlameLineFx||pulse.visualSourceId<=0||
                pulse.duration<=0||pulse.age>=pulse.duration||!FogVisible(pulse.visualSourcePosition)||!ShowPulse036(pulse))continue;
            var start=World(pulse.visualSourcePosition)+Vector3.up*.8f;
            var end=World(pulse.position)+Vector3.up*.55f;
            if(!HumanScreenVisible(camera,(start+end)*.5f,.35f))continue;
            float t=Mathf.Clamp01(pulse.age/pulse.duration);
            float fade=(1-t)*(1-t);
            var head=Vector3.Lerp(start,end,Mathf.SmoothStep(.32f,1,t*3));
            fx.Stroke(start,head,.83f,Ember,fade*.86f);
            fx.Stroke(start,head,.25f,Ivory,fade*.88f);
            for(int i=0;i<5;i++){
                float along=(i+1)/6f;
                var point=Vector3.Lerp(start,head,along)+Vector3.up*(.1f+.35f*t);
                fx.Glow(point,.35f+along*.48f,.26f+along*.23f,Ember,fade*.66f,0,0);
            }
            Art036.rendered.Add(pulse.id);
        }
    }

    void RenderRemainingRaceSpells(BattleVfxBatch fx,Camera camera,float time,float alpha) {
        foreach(var p in match.Pulses) {
            if(RandomiusReplacesBlink(p)){Art036.rendered.Add(p.id);continue;}
            var look=RemainingRaceSpellArt.Pulse(p.fx);
            if(look==RaceSpellLook.None||p.duration<=0||p.age>=p.duration||!ShowLegacyPulse036(p))continue;
            var point=World(p.position);
            float radius=p.radius;
            if(p.visualUnitId>0&&units.TryGetValue(p.visualUnitId,out var target)&&target) {
                point=target.transform.position;
                radius=Mathf.Max(radius,Mathf.Clamp(target.godotHeight*.72f,1.85f,3.8f));
            }
            if(!HumanScreenVisible(camera,point,.34f))continue;
            if(p.fx=="naga-wave-front") {
                var heading=p.position-p.visualSourcePosition;
                if(p.visualSourceId<0||!FogVisible(p.visualSourcePosition))heading=Vector2.zero;
                DrawTideFront(fx,point,heading,time,1);
            } else PaintRemainingRaceSpell(fx,look,point,radius,p.age,p.duration,p.id,p.fx);
            Art036.rendered.Add(p.id);
        }
        foreach(var wave in match.ActiveNagaWaves) {
            var p=wave.origin+wave.direction*Mathf.Lerp(wave.previousDistance,wave.distance,alpha);
            var point=World(p);
            if(FogVisible(p)&&HumanScreenVisible(camera,point,.32f))DrawTideFront(fx,point,wave.direction,time,Mathf.Clamp01(wave.age*9));
        }
        foreach(var hut in match.Huts) {
            if(!hut.paid||hut.hp<=0||!FogVisible(hut.position))continue;
            var point=World(hut.position);
            if(!HumanScreenVisible(camera,point,.24f))continue;
            string raw=match.Lines[hut.kind].building;
            float phase=time+hut.id*.16f;
            if(!hut.paused && raw is "bH18" or "h00G" or "h09T" or "h100" or "h03Q" or "h01O" or "h01F" or "hNC1"
                or "h073" or "h014" or "h02A" or "h062" or "h06J" or "h05R")
                if(match.BuildingDisabled(hut)<=0)TowerArt.Building(fx,raw,hut,point,phase);
            if(hut.nerubCorrosionUntil>time)
                VitalArt.Poisoned(fx,point,4.87f,phase,.91f);
            if(match.HellDisabled(hut)>0)
                SkillCues.Twist(fx,point,3.14f,4.84f,Mathf.Repeat(phase*.64f,1),Purple,.95f,4);
        }
        foreach(var keg in match.PandaKegs) {
            var point=World(keg.point);
            if(FogVisible(keg.point)&&HumanScreenVisible(camera,point))
                fx.Rising(point,time+keg.id,Gold,5,.88f,1.74f,.91f);
        }
        for(int i=0;i<match.Builders.Length&&i<builders.Length;i++) {
            var builder=match.Builders[i];
            var model=builders[i];
            if(!model||!model.gameObject.activeInHierarchy||builder.pose!="Stand Work"||!FogVisible(builder.position))continue;
            bool ultimate=match.TeamUltimate[builder.team];
            if(!ultimate&&!match.TeamMech[builder.team])continue;
            var point=model.transform.position+new Vector3(builder.direction.x,.77f,-builder.direction.y)*1.12f;
            if(!HumanScreenVisible(camera,point))continue;
            var hand=HumanSocket(model).hand;
            if(hand)point=hand.position+new Vector3(builder.direction.x,0,-builder.direction.y)*.65f;
            float clock=Mathf.Repeat(time*2.15f+i*.17f,1);
            Sprite(fx,ultimate?RaceSpellLook.ForgeSparks:RaceSpellLook.Welding,point,fx.Right*.82f,fx.Up*.88f,
                clock,Mathf.Pow(1-clock,1.3f)*.98f,Gold,SpellSurface.Glint);
            fx.Spray(point,clock*.35f,Gold,Application.isMobilePlatform?5:9,3.8f,.42f);
            if(ultimate&&!builder.repairing)GroundSpell(fx,RaceSpellLook.RisingStone,point-Vector3.up*.64f,1.43f,time*.16f,.48f);
        }
    }

    void PaintRemainingRaceSpell(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float radius,float age,float duration,int seed,string id) {
        float t=Mathf.Clamp01(age/duration);
        float fade=Mathf.Clamp01((1-t)*4)*Mathf.SmoothStep(.53f,1,Mathf.Clamp01(age*11f));
        float r=Mathf.Clamp(radius,1.25f,7f);
        float cloudHeight=1.48f+r*.48f;
        float clock=age+seed*.73f;
        bool mobile=Application.isMobilePlatform;
        if(SkillCues.Play(fx,id,p,r,t,age,fade,seed))return;
        if(id=="blackhand:raven"){
            TowerArt.Unbind(fx,p,t,fade,seed);
            return;
        }
        if(id is "jade:panda_stomp" or "jade:panda_gust" or "jade:panda_brew"){
            SpiritImpact(fx,id,p,r,age,duration,seed);
            return;
        }
        if(id.StartsWith("legion:",StringComparison.Ordinal)){
            PaintLegionImpact(fx,look,p,r,t,clock,fade,seed,mobile);
            return;
        }
        if(id.StartsWith("steppe:",StringComparison.Ordinal)) {
            PaintSteppeSpell(fx,look,p,r,age,duration,clock,fade,id);
            return;
        }
        if(id is "jade:APT1" or "jade:APT2") {
            JadeFireImpact(fx,p,age,id=="jade:APT2",true);
            return;
        }
        switch(look) {
        case RaceSpellLook.Hex:
            HexWisps(fx,p,r*(1.12f-.51f*t),2.85f,age*2,fade);
            fx.Spray(p+Vector3.up*1.3f,age,Purple,7,2.4f,duration);
            break;
        case RaceSpellLook.ReefWave:case RaceSpellLook.Tide:
            GroundSpell(fx,look,p+Vector3.up*.15f,r*(.57f+.49f*t),clock,fade);
            Plumes(fx,look,p,r,cloudHeight,clock,fade*.56f,mobile?2:3);
            Burst(fx,look,p,r,t,fade,mobile?8:13);
            break;
        case RaceSpellLook.HellCrack:
            if(id=="chaos:stomp"){
                SpellMotion.Shock(fx,p,r,t,fade,Ember,mobile?7:12);
            }else{
                SpellMotion.Rim(fx,p,r,Ember,fade,.14f);
                for(int i=0;i<6;i++){
                    var q=p+Radial(i*1.0472f)*r+Vector3.up*.12f;
                    fx.Stroke(q,q- Radial(i*1.0472f)*r*t*.38f,.135f,Gold,fade);
                }
            }
            break;
        case RaceSpellLook.BrewFire:case RaceSpellLook.HellFire:
            SpellMotion.Burn(fx,p,r,cloudHeight*(look==RaceSpellLook.HellFire?1.13f:.77f),clock,fade,mobile?5:8,Ember);
            fx.Spray(p+Vector3.up*.16f,age,Gold,mobile?6:11,4.6f,.68f);
            break;
        case RaceSpellLook.Exhaust:
            if(id=="mech:ignite")SpellMotion.Burn(fx,p,r*.74f,2.1f,clock,fade,4,Ember);
            else SpellMotion.Vents(fx,p,r,clock,fade);
            break;
        case RaceSpellLook.RedSmoke:case RaceSpellLook.BloodSeal:
            if(id=="blackhand:fire")SpellMotion.Burn(fx,p,r,cloudHeight,clock,fade,5,Ember);
            else if(id is "blackhand:bell" or "chaos:roar"){
                for(int i=0;i<3;i++){
                    float a=t*1.52f-i*.26f;
                    if(a>0&&a<1)SpellMotion.Rim(fx,p,r*a,RustRed,fade*(1-a)*1.5f,.19f,.15f+.48f*a);
                }
            }else SpellMotion.Surge(fx,p,r,cloudHeight,clock,fade,RustRed);
            break;
        case RaceSpellLook.Blink:{
            bool arrive=id=="ultimate:blink-in";
            float u=arrive?1-t:t;
            float blinkRadius=r*(.12f+.73f*u);
            SpellMotion.Rim(fx,p,blinkRadius,Cyan,fade,.13f,.12f+u*.36f);
            for(int i=0;i<(mobile?7:11);i++){
                var direction=Radial(i*2.39996f+u*.8f);
                var a=p+direction*blinkRadius+Vector3.up*(.14f+u*(1+i%4));
                fx.Stroke(a,a+Vector3.up*(.35f+.72f*u),.112f,Cyan,fade);
                fx.Glow(a,.165f,.27f,Ivory,fade);
            }
            fx.Glow(p+Vector3.up*1.32f,.92f,2.1f,Cyan,fade*(1-u));break;
        }
        case RaceSpellLook.Coil:{
            if(id=="mech:grenade")SpellMotion.Rim(fx,p,r*Mathf.Sqrt(t),Cyan,fade,.2f);
            var node=p+Vector3.up*(2.68f+.41f*Mathf.Sin(t*13));
            fx.Glow(node,.82f,.91f,Cyan,fade);
            int arcs=mobile?3:5;
            for(int i=0;i<arcs;i++){
                var end=p+Radial(i*2.39996f+clock*.58f)*r*(.74f+.27f*t)+Vector3.up*.13f;
                fx.Stroke(node,end,.37f,Cyan,.41f*fade);
                fx.Lightning(node,end,clock+i,fade,7,1.81f);
                fx.Glow(end,.25f,.31f,Ivory,fade);
            }
            break;
        }
        case RaceSpellLook.Corrosion when id=="nerub-devour":
            for(int i=0;i<2;i++){
                float gap=(1-t)*(i==0?1:-1);
                var jaw=p+Vector3.up*(1.33f+gap*1.24f);
                ImpactArc(fx,jaw,fx.Right*r*.69f,fx.Up*(i==0?.58f:-.58f),0,Mathf.PI,.105f,SwampGreen,Ivory,fade,8);
            }
            break;
        case RaceSpellLook.Corrosion:case RaceSpellLook.SeaVenom:case RaceSpellLook.Venom:case RaceSpellLook.SwampSlime:
            var acid=look==RaceSpellLook.SeaVenom?SeaFoam:look==RaceSpellLook.Corrosion?PlagueLight:SwampGreen;
            SpellMotion.Acid(fx,p,r,t,fade,acid,look==RaceSpellLook.SeaVenom);
            break;
        case RaceSpellLook.SwampWard:case RaceSpellLook.IronWard:case RaceSpellLook.BuilderWard:
            Ward(fx,look,p,r*.80f,Mathf.Clamp(r*1.64f,1.8f,4.4f),clock,fade);
            break;
        case RaceSpellLook.Web:
            WrapSilk(fx,p,r*.75f,2.45f,clock,fade);
            break;
        case RaceSpellLook.Bleeding:
            Bleed(fx,p,r,2.6f,clock,fade);
            break;
        case RaceSpellLook.SandSlash: {
            var front=p+Vector3.up*(.88f+t*.42f);
            var tint=SpellTint(look);
            for(int i=0;i<3;i++) {
                float offset=(i-1)*r*.39f;
                var start=front+fx.Right*(offset-r*.80f)+Vector3.up*.77f;
                var end=front+fx.Right*(offset+r*.57f)-Vector3.up*.49f;
                Thread(fx,look,start,end,.085f+.06f*(1-t),clock,fade*(1-t)*.92f,tint);
            }
            Burst(fx,look,p,r,t,fade,mobile?5:9);
            break;
        }
        case RaceSpellLook.MetalBurst:
            DrawMineExplosion(fx,p,r,age,fade,seed);
            break;
        case RaceSpellLook.RisingStone:
            GroundSpell(fx,look,p+Vector3.up*.15f,r*(.64f+.43f*t),clock,fade);
            Plumes(fx,look,p,r*.82f,cloudHeight*.89f,clock,fade,mobile?2:4);
            Burst(fx,look,p,r,t,fade,mobile?9:15);
            break;
        case RaceSpellLook.Coral:case RaceSpellLook.JadeHeal:case RaceSpellLook.JadeRhythm:case RaceSpellLook.HerbalMotes:case RaceSpellLook.Welding:
            var focus=p+Vector3.up*cloudHeight*.61f;
            Sprite(fx,look,focus,fx.Right*r*.64f,fx.Up*cloudHeight*.63f,clock,fade*.53f,SpellTint(look),SpellSurface.Glint);
            Particles(fx,look,p,r*.81f,cloudHeight*1.32f,clock,fade,mobile?7:13);
            GroundSpell(fx,look,p+Vector3.up*.13f,r*.92f,clock,fade*.62f);
            break;
        default:
            GroundSpell(fx,look,p+Vector3.up*.15f,r*(.73f+.34f*t),clock,fade);
            Plumes(fx,look,p,r,cloudHeight,clock,fade,mobile?2:4);
            Burst(fx,look,p,r,t,fade,mobile?6:11);
            break;
        }
    }

    static void PaintLegionImpact(BattleVfxBatch fx,RaceSpellLook look,Vector3 position,float radius,float progress,float clock,float fade,int seed,bool mobile){
        float spread=radius*(.21f+.71f*progress);
        switch(look){
            case RaceSpellLook.Venom:
                fx.Ground(position,spread*1.19f,SwampGreen,fade*.79f,1,progress);
                Burst(fx,look,position,radius,progress,fade,mobile?6:9);
                Particles(fx,look,position,spread,.82f,clock,fade,mobile?6:11);
                break;
            case RaceSpellLook.HellFire:
                SpellMotion.Burn(fx,position,spread,3.8f*(1-progress*.45f),clock,fade,mobile?4:7,Ember);
                Burst(fx,look,position,radius,progress,fade,mobile?7:13);
                fx.Glow(position+Vector3.up*.62f,spread*.55f,1.3f,Ember,fade*(1-progress)*.65f,0,0);
                break;
            case RaceSpellLook.RavenMist:
                HexWisps(fx,position,spread,2.6f,progress*2,fade);
                fx.Rising(position,progress,BlackViolet,mobile?6:10,spread,3.8f,fade);
                break;
            default:
                Plumes(fx,look,position,spread,1.14f,clock,fade,mobile?3:6);
                Burst(fx,look,position,radius,progress,fade,mobile?6:10);
                break;
        }
    }

    static void DrawMineExplosion(BattleVfxBatch fx,Vector3 p,float r,float age,float fade,int seed) {
        float burst=Mathf.Clamp01(age/.76f);
        SpellMotion.Shock(fx,p,r,burst,fade,Gold,Application.isMobilePlatform?9:14);
        float heat=1-Mathf.SmoothStep(0,1,age/.66f);
        if(heat<=0)return;
        float reach=r*(.35f+.66f*Mathf.Sqrt(burst));
        SpellMotion.Burn(fx,p,reach,3.8f*heat,age,heat,Application.isMobilePlatform?4:6,Ember);
        fx.Glow(p+Vector3.up*.39f,reach,reach*.7f,Ember,heat*1.4f);
        for(int i=0;i<(Application.isMobilePlatform?6:9);i++){
            var ray=Radial(seed*.31f+i*2.39996f);
            var head=p+ray*reach+Vector3.up*(.32f+age*(3+i%5));
            fx.Stroke(head-ray*reach*.66f,head,.22f,Ember,heat);
            fx.Glow(head,.29f,.42f,Gold,heat);
        }
    }

    Vector2 WardSize(PcModel model,float radius,float height) {
        var sockets=HumanSocket(model);
        if(sockets.wardSize.x>0)return sockets.wardSize;
        Vector3 origin=model.transform.position;
        var body=new Bounds(origin,Vector3.zero);
        var rig=model.animatedRoot?model.animatedRoot:model.gameObject;
        foreach(var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>()) {
            bool opaque=false;
            foreach(var material in skin.sharedMaterials)
                if(material&&(!material.HasProperty("_DstBlend")||material.GetInt("_DstBlend")==0)) {
                    opaque=true;
                    break;
                }
            if(opaque)body.Encapsulate(skin.bounds);
        }
        float extent=Mathf.Max(body.extents.x,body.extents.z);
        sockets.wardSize=new Vector2(Mathf.Clamp(extent+.50f,radius,Mathf.Max(radius,5.6f)),
            Mathf.Clamp(body.max.y-origin.y+.35f,height,height*1.65f));
        return sockets.wardSize;
    }

    static void Ward(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float height,float time,float alpha) {
        Color color=SpellTint(look);
        color.a=alpha;
        const int rows=4;
        int sides=Application.isMobilePlatform?10:16;
        int start=0;
        for(int row=0;row<=rows;row++) {
            float rise=row/(float)rows;
            float width=r*Mathf.Sin(Mathf.Lerp(.39f,Mathf.PI-.13f,rise));
            for(int col=0;col<=sides;col++) {
                float angle=col*2*Mathf.PI/sides;
                var v=p+Radial(angle)*width+Vector3.up*(.08f+rise*height*1.32f);
                int index=fx.AddSurfaceVertex(v,new Vector2(col/(float)sides,rise),color,
                    48+(int)look,SurfacePhase(SpellSurface.Shell,time));
                if(row==0&&col==0)start=index;
                if(row==0||col==0)continue;
                int prev=start+(row-1)*(sides+1)+col-1;
                fx.AddSurfaceCell(prev,prev+1,index,index-1);
            }
        }
        Particles(fx,look,p,r*1.03f,height*.94f,time,alpha*.92f,6);
        GroundSpell(fx,look,p+Vector3.up*.12f,r*.99f,time,alpha*.46f);
    }

    static void WrapSilk(BattleVfxBatch fx,Vector3 p,float r,float height,float time,float alpha,RaceSpellLook look=RaceSpellLook.Web) {
        int strands=Application.isMobilePlatform?6:9;
        var ivory=new Color(.93f,.89f,.72f);
        for(int i=0;i<strands;i++) {
            float angle=i*2.39996f;
            var anchor=p+Radial(angle)*r*.92f+Vector3.up*.19f;
            var grip=p+Radial(angle+.98f)*r*.95f+Vector3.up*(height*(.53f+(i%3)*.14f));
            var end=p+Radial(angle+2.10f)*r*.54f+Vector3.up*(height*(1.04f+(i%2)*.12f));
            Thread(fx,look,anchor,grip,.092f,time,alpha*.92f,ivory);
            Thread(fx,look,grip,end,.107f,time,alpha,ivory);
        }
        Plumes(fx,look,p,r*.8f,height*.55f,time,alpha*.49f,2);
    }

    static void Thread(BattleVfxBatch fx,RaceSpellLook look,Vector3 a,Vector3 b,float width,float time,float alpha,Color tint) {
        var axis=b-a;
        var normal=Vector3.Cross(axis,Vector3.Cross(fx.Right,fx.Up)).normalized;
        Sprite(fx,look,(a+b)*.5f,axis*.57f,normal*width,time,alpha,tint,SpellSurface.Strand);
    }

    static void ArcFlash(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float height,float time,float alpha) {
        var tint=SpellTint(look);
        int arcs=Application.isMobilePlatform?2:3;
        for(int i=0;i<arcs;i++) {
            var ray=Radial(i*2.39996f+time*.71f);
            var basePoint=p+ray*r*.83f+Vector3.up*.18f;
            var elbow=p+ray*r*.56f+Vector3.up*(height*(.43f+.16f*Mathf.Sin(i+time*11)));
            var crown=p+ray*r*.18f+Vector3.up*(height*.91f);
            Thread(fx,look,basePoint,elbow,.083f,time,alpha*.93f,tint);
            Thread(fx,look,elbow,crown,.074f,time,alpha,tint);
            Sprite(fx,look,elbow,fx.Right*.32f,fx.Up*.25f,time,alpha,tint,SpellSurface.Glint);
        }
    }

    static void Bleed(BattleVfxBatch fx,Vector3 p,float r,float height,float time,float alpha) {
        var tint=new Color(.92f,.055f,.035f);
        for(int i=0;i<5;i++) {
            float t=Mathf.Repeat(time*1.13f+i*.173f,1);
            var direction=Radial(i*2.39996f);
            var at=p+direction*r*(.34f+t*.91f)+Vector3.up*Mathf.Max(.17f,height*.60f+.62f*t-2.2f*t*t);
            Sprite(fx,RaceSpellLook.Bleeding,at,fx.Right*(.14f+i*.035f),fx.Up*(.27f+i*.038f),time,alpha*(1-t*.58f),tint,SpellSurface.Droplet);
        }
        GroundSpell(fx,RaceSpellLook.Bleeding,p+Vector3.up*.12f,r*.88f,time,alpha*.53f);
    }

    static void Plumes(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float height,float time,float alpha,int count) {
        for(int i=0;i<count;i++) {
            float life=Mathf.Repeat(time*(look==RaceSpellLook.SandCyclone?.62f:.42f)+i*.618f,1);
            var heading=Radial(i*2.39996f+time*(look==RaceSpellLook.SandCyclone?1.5f:.29f));
            var point=p+heading*r*(.36f+life*.35f)+Vector3.up*(.24f+height*(.25f+life*.38f));
            float opacity=alpha*Mathf.Sin(life*Mathf.PI);
            if(SpellUsesDrops(look))
                SpellMotion.Drop(fx,point,Vector3.up+heading*.63f,SpellTint(look),Mathf.Clamp(r*.11f,.12f,.29f),opacity);
            else fx.Glow(point,.27f,.58f,SpellTint(look),opacity);
        }
    }

    static bool SpellUsesDrops(RaceSpellLook look)=>look is RaceSpellLook.Duckweed or RaceSpellLook.SwampSlime or RaceSpellLook.Venom or
        RaceSpellLook.SeaVenom or RaceSpellLook.Corrosion or RaceSpellLook.BrewSplash or RaceSpellLook.ReefWave or RaceSpellLook.Tide or
        RaceSpellLook.MetalBurst or RaceSpellLook.RisingStone or RaceSpellLook.HoofDust;

    static void Particles(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float height,float time,float alpha,int count) {
        if(Application.isMobilePlatform)count=Mathf.Min(count,7);
        bool drops=SpellUsesDrops(look);
        for(int i=0;i<count;i++) {
            float t=Mathf.Repeat(time*(drops?.73f:.89f)+i*.618f,1);
            var ray=Radial(i*2.39996f+time*.67f);
            float y=drops?.24f+height*Mathf.Sin(t*Mathf.PI):.18f+height*t;
            var point=p+ray*r*(.57f+(i%3)*.21f)+Vector3.up*y;
            float size=(drops?.23f:.30f)+(i%3)*.048f;
            Sprite(fx,look,point,fx.Right*size,fx.Up*size*(drops?1.36f:1),time,
                alpha*Mathf.Sin(t*Mathf.PI),SpellTint(look),drops?SpellSurface.Droplet:SpellSurface.Glint);
        }
    }

    static void Burst(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float t,float alpha,int count) {
        bool drops=SpellUsesDrops(look);
        var tint=SpellTint(look);
        for(int i=0;i<count;i++) {
            var ray=Radial(i*2.39996f);
            float distance=r*(.16f+(i%5)*.11f+t*.48f);
            float y=.17f+Mathf.Sin(Mathf.PI*t)*(1.02f+(i%4)*.36f)+(!drops?t*.63f:0);
            var point=p+ray*distance+Vector3.up*y;
            float size=(.15f+r*.035f+(i%3)*.054f)*(1.03f-t*.36f);
            Sprite(fx,look,point,fx.Right*size,fx.Up*size*(drops?1.15f:.91f),t+i,alpha*.87f,tint,
                drops?SpellSurface.Droplet:SpellSurface.Glint);
        }
    }

    static void GroundSpell(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float time,float alpha) =>
        Sprite(fx,look,p,Vector3.right*r,Vector3.forward*r,time,alpha,SpellTint(look),SpellSurface.Ground);

    static Color SpellTint(RaceSpellLook look)=>look switch {
        RaceSpellLook.SandCyclone or RaceSpellLook.HoofDust or RaceSpellLook.SandSlash=>DuneSand,
        RaceSpellLook.Hex or RaceSpellLook.RavenMist=>BlackViolet,
        RaceSpellLook.Paralysis=>new Color(.84f,.47f,1f),
        RaceSpellLook.HellFire or RaceSpellLook.HellCrack or RaceSpellLook.BrewFire=>Ember,
        RaceSpellLook.RedSmoke or RaceSpellLook.BloodSeal or RaceSpellLook.Bleeding=>RustRed,
        RaceSpellLook.ReefWave or RaceSpellLook.Tide or RaceSpellLook.Coil or RaceSpellLook.Blink=>SeaFoam,
        RaceSpellLook.Welding=>new Color(.15f,.60f,1f),
        RaceSpellLook.BuilderWard=>new Color(.84f,.68f,1f),
        RaceSpellLook.SeaVenom=>new Color(.20f,1f,.71f),
        RaceSpellLook.Corrosion=>new Color(.79f,.95f,.21f),
        RaceSpellLook.Duckweed or RaceSpellLook.SwampSlime or RaceSpellLook.Venom=>SwampGreen,
        RaceSpellLook.Coral=>new Color(.98f,.58f,.60f),
        RaceSpellLook.SwampWard or RaceSpellLook.JadeHeal or RaceSpellLook.HerbalMotes=>JadeMist,
        RaceSpellLook.Exhaust=>new Color(.58f,.47f,.41f),
        RaceSpellLook.RisingStone=>new Color(.65f,.47f,.30f),
        RaceSpellLook.MetalBurst=>new Color(.74f,.79f,.89f),
        RaceSpellLook.Web=>Ivory,
        _=>Gold
    };

    static readonly Color JadeFlameHot=new Color(1f,.45f,.075f);
    static readonly Color JadeFlameRim=new Color(.27f,.87f,.62f);
    static readonly Color SteppeDust=new Color(.85f,.62f,.35f);
    static readonly Color SteppeGold=new Color(1f,.75f,.30f);

    static void JadeFireFlight(BattleVfxBatch fx,Vector3 head,Vector3 tail,Vector3 forward,Vector3 side,float time,bool ancient) {
        const RaceSpellLook look=RaceSpellLook.BrewFire;
        var normal=Vector3.Cross(forward,side).normalized;
        float radius=ancient?.78f:.59f;
        float span=Vector3.Distance(head,tail);
        float run=Mathf.Min(ancient?3.7f:2.6f,span);
        float ignition=Mathf.Clamp01(span*.82f);
        var center=head-forward*Mathf.Min(.29f,span*.16f);
        var deep=new Color(.79f,.13f,.025f);
        int tongues=Application.isMobilePlatform?3:5;
        for(int i=0;i<tongues;i++) {
            float angle=time*6+i*2.39996f;
            var flank=side*Mathf.Cos(angle)+normal*Mathf.Sin(angle);
            float reach=(.46f+.12f*(i%3))*run;
            float flutter=.86f+.14f*Mathf.Sin(time*27f+i*2.1f);
            var point=center-forward*reach*.52f+flank*(radius*(i%2==0?.23f:.44f));
            var color=ancient&&i%3==2?JadeFlameRim:Color.Lerp(JadeFlameHot,deep,i%2*.51f);
            Sprite(fx,look,point,flank*(radius*flutter),-forward*(reach*.70f+.18f),time+i*.31f,
                (.85f-.07f*(i%3))*ignition,color,SpellSurface.Flame);
        }
        if(ancient&&ignition>.02f) {
            for(int i=0;i<2;i++) {
                float turn=time*5.4f+i*Mathf.PI;
                var swirl=side*Mathf.Cos(turn)+normal*Mathf.Sin(turn);
                float tailLength=run*.85f;
                var point=center-forward*(tailLength*.64f)+swirl*radius*.59f;
                Sprite(fx,look,point,swirl*radius*.78f,-forward*(tailLength*.69f),time+i*.41f,
                    .91f*ignition,JadeFlameRim,SpellSurface.Flame);
            }
        }
        Sprite(fx,look,center,fx.Right*radius*.93f,fx.Up*radius*.81f,time,.97f,JadeFlameHot,SpellSurface.Cloud);
        Sprite(fx,look,head,fx.Right*radius*.71f,fx.Up*radius*.65f,time,ancient?1f:.83f,
            new Color(1f,.87f,.53f),SpellSurface.Glint);
        int sparks=Application.isMobilePlatform?4:ancient?9:6;
        for(int i=0;i<sparks;i++) {
            float phase=Mathf.Repeat(time*(.91f+i%3*.15f)+i*.618f,1);
            float roll=time*2.7f+i*2.39996f+phase*2f;
            var flank=side*Mathf.Cos(roll)+normal*Mathf.Sin(roll);
            var mote=center-forward*(run*phase)+flank*radius*(.37f+phase*.99f);
            float size=(.105f+(i%3)*.035f)*(1.08f-phase*.46f);
            var color=ancient&&i%3==0?JadeFlameRim:JadeFlameHot;
            Sprite(fx,look,mote,fx.Right*size,fx.Up*size,time,ignition*(1-phase*.82f),color,SpellSurface.Glint);
        }
    }

    static void JadeFireImpact(BattleVfxBatch fx,Vector3 center,float age,bool ancient,bool wide=false) {
        const RaceSpellLook look=RaceSpellLook.BrewFire;
        float duration=wide?1f:.58f;
        float t=Mathf.Clamp01(age/duration);
        float heat=1-t;
        float radius=(ancient?1.58f:1.04f)*(wide?1.43f:1f);
        float ignition=Mathf.Clamp01(1-age*6.4f);
        Sprite(fx,look,center+Vector3.up*.29f,fx.Right*radius,fx.Up*radius*.85f,age,ignition,Gold,SpellSurface.Glint);
        int count=Application.isMobilePlatform?3:wide?6:5;
        for(int i=0;i<count;i++) {
            var outwards=Radial(i*2.39996f);
            float lift=radius*(.46f+(i%3)*.17f+t*.42f);
            float width=radius*(.46f+t*.39f);
            var p=center+outwards*radius*(.22f+t*.72f)+Vector3.up*lift;
            Sprite(fx,look,p,fx.Right*width,fx.Up*lift*.83f,age+i*.24f,heat*.85f,
                ancient&&i%2==1?JadeFlameRim:JadeFlameHot,SpellSurface.Flame);
            var spark=p+outwards*(t*.9f)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.74f);
            Sprite(fx,look,spark,fx.Right*.18f,fx.Up*.24f,age,heat,ancient&&i%2==0?JadeFlameRim:Gold,SpellSurface.Glint);
        }
        if(wide) {
            var ground=center+Vector3.up*.18f;
            Sprite(fx,look,ground,Vector3.right*(1.9f+radius*t),Vector3.forward*(1.9f+radius*t),age,heat*.93f,
                ancient?JadeFlameRim:JadeFlameHot,SpellSurface.Ground);
            fx.Spray(ground,age,ancient?JadeFlameRim:Gold,Application.isMobilePlatform?6:10,5.9f,.63f);
        }
    }

    bool SteppeGuardContour(BattleVfxBatch fx,PcModel model,float alpha) {
        var sockets=HumanSocket(model);
        if(sockets.contourParts==null) {
            var parts=new List<(Renderer,int)>();
            var root=model.animatedRoot?model.animatedRoot:model.gameObject;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)) {
                if(renderer is not SkinnedMeshRenderer&&renderer is not MeshRenderer)continue;
                var materials=renderer.sharedMaterials;
                for(int index=0;index<materials.Length;index++) {
                    var material=materials[index];
                    if(!material||material.renderQueue>=3000||
                        material.HasProperty("_DstBlend")&&material.GetInt("_DstBlend")!=0)continue;
                    parts.Add((renderer,index));
                }
            }
            sockets.contourParts=parts.ToArray();
        }
        return fx.DrawGuardContour(sockets.contourParts,alpha);
    }

    static void SteppeRally(BattleVfxBatch fx,Vector3 p,float radius,float height,float time,float alpha) {
        const RaceSpellLook look=RaceSpellLook.WarChant;
        float beat=Mathf.Repeat(time*1.52f,1);
        var ground=p+Vector3.up*.11f;
        Sprite(fx,look,ground,Vector3.right*radius,Vector3.forward*radius,time,alpha*(.53f+.41f*(1-beat)),SteppeGold,SpellSurface.Ground);
        int count=Application.isMobilePlatform?4:7;
        for(int i=0;i<count;i++) {
            float phase=Mathf.Repeat(time*.96f+i*.211f,1);
            var orbit=Radial(time*.86f+i*2.39996f)*(radius*(.67f+.23f*phase));
            var point=p+orbit+Vector3.up*(.15f+height*phase);
            float intensity=alpha*(.6f+.40f*(1-beat))*Mathf.Sin(phase*Mathf.PI);
            Sprite(fx,look,point,fx.Right*.29f,fx.Up*.41f,time,intensity,SteppeGold,SpellSurface.Glint);
        }
    }

    static void SteppeHoofWake(BattleVfxBatch fx,Vector3 p,Vector3 direction,float r,float time,float alpha) {
        const RaceSpellLook look=RaceSpellLook.HoofDust;
        int count=Application.isMobilePlatform?2:4;
        var side=Vector3.Cross(Vector3.up,direction);
        for(int i=0;i<count;i++) {
            float phase=Mathf.Repeat(time*2.1f+i*.53f,1);
            float width=r*(.37f+phase*.41f);
            var behind=p-direction*r*(.30f+phase*1.30f)+side*r*.35f*(i%2==0?1:-1);
            var puff=behind+Vector3.up*(.22f+width*.50f*fx.Up.y+phase*.32f);
            Sprite(fx,look,puff,fx.Right*width,fx.Up*width*.50f,time+i,alpha*(1-phase)*.95f,SteppeDust,SpellSurface.Cloud);
        }
    }

    static void SteppeSand(BattleVfxBatch fx,Vector3 p,float r,float height,float time,float alpha,bool deep,bool vortex) {
        const RaceSpellLook look=RaceSpellLook.SandCyclone;
        bool mobile=Application.isMobilePlatform;
        var dust=deep?new Color(.73f,.39f,.17f):SteppeDust;
        float rotation=time*(vortex?1.83f:.92f);
        var basePoint=p+Vector3.up*.14f;
        Sprite(fx,look,basePoint,Radial(rotation)*r,Radial(rotation+Mathf.PI*.5f)*r,time,
            alpha*.66f,dust,SpellSurface.Ground);

        int bands=mobile?2:3;
        if(r<2.5f&&mobile)bands=1;
        int slices=mobile?10:16, rows=mobile?3:4;
        for(int band=0;band<bands;band++) {
            float heading=rotation+band*2*Mathf.PI/bands;
            float phase=SurfacePhase(SpellSurface.Sand,time+band*.43f);
            int first=0;
            for(int col=0;col<=slices;col++) {
                float u=col/(float)slices;
                for(int row=0;row<=rows;row++) {
                    float v=row/(float)rows;
                    float angle=heading+(u-.5f)*(vortex?3.2f:2.65f)-v*1.42f;
                    float waver=Mathf.Sin(angle*3.1f+time*2.7f)+.40f*Mathf.Sin(u*19f-v*8f);
                    float radius=r*(.86f-v*.40f+.08f*waver);
                    float lift=height*(v*(.70f+band*.19f)+.09f*v*waver+.04f);
                    var point=basePoint+Radial(angle)*radius+Vector3.up*lift;
                    var color=Color.Lerp(dust,deep?Ember:Ivory,Mathf.Pow(v,1.9f)*.23f);
                    color.a=alpha*(.85f+.15f*Mathf.Sin(angle+time));
                    int vertex=fx.AddSurfaceVertex(point,new Vector2(u,v),color,48+(int)look,phase);
                    if(col==0&&row==0)first=vertex;
                    if(col==0||row==0)continue;
                    int prior=first+(col-1)*(rows+1)+row-1;
                    fx.AddSurfaceCell(prior,prior+1,vertex,vertex-1);
                }
            }
            float drift=Mathf.Repeat(time*.73f+band*.3819f,1);
            var grit=basePoint+Radial(heading+drift)*r*(.73f-.38f*drift)+Vector3.up*height*drift;
            Sprite(fx,look,grit,fx.Right*.23f,fx.Up*.25f,time,
                alpha*Mathf.Sin(drift*Mathf.PI)*.82f,deep?Gold:Ivory,SpellSurface.Glint);
        }
    }

    static void PaintSteppeSpell(BattleVfxBatch fx,RaceSpellLook look,Vector3 p,float r,float age,float duration,float time,float fade,string id) {
        float t=Mathf.Clamp01(age/duration);
        switch(id) {
        case "steppe:veil":case "steppe:sand":case "steppe:quicksand":case "steppe:deep-sand":
            SteppeSand(fx,p,r,id=="steppe:veil"?r*.66f:id=="steppe:deep-sand"?r*.54f:r*.39f,time,fade,id=="steppe:deep-sand",id=="steppe:veil");
            break;
        case "steppe:charge":case "steppe:stomp":case "steppe:demolish":
            float radial=r*(.36f+.60f*Mathf.Sqrt(t));
            GroundSpell(fx,look,p+Vector3.up*.15f,radial,time,fade);
            int puffs=Application.isMobilePlatform?3:6;
            for(int i=0;i<puffs;i++) {
                var outwards=Radial(i*2.39996f+time*.12f);
                var puff=p+outwards*radial*.77f+Vector3.up*(.30f+r*.18f+t*.42f);
                fx.Quad(puff,fx.Right*.167f,outwards*.34f,SteppeDust,fade*.88f,6,0);
                fx.Stroke(puff-outwards*.67f,puff,.09f,SteppeGold,fade);
            }
            fx.Spray(p+Vector3.up*.30f,age,SteppeGold,Application.isMobilePlatform?5:9,r*1.25f,.54f);
            break;
        case "steppe:heal":
            VitalArt.Renew(fx,p,2.52f,age,fade);
            Sprite(fx,look,p+Vector3.up*(1.05f+.41f*t),fx.Right*.52f,fx.Up*.73f,time,fade,JadeMist,SpellSurface.Glint);
            break;
        case "steppe:guard":case "steppe:supplies":
            SteppeRally(fx,p,r*.92f,1.29f,time,fade);
            break;
        case "steppe:harpoon":
            var waist=p+Vector3.up*.92f;
            for(int i=-1;i<=1;i++) {
                var end=p+fx.Right*(i*r*.44f)+Vector3.up*.17f;
                Thread(fx,look,waist+fx.Right*(i*.23f),end,.12f,t,fade,SteppeGold);
            }
            GroundSpell(fx,look,p+Vector3.up*.13f,r*.78f,time,fade);
            break;
        case "steppe:needles":
            int columns=Application.isMobilePlatform?4:8;
            for(int i=0;i<columns;i++) {
                var point=p+Radial(i*2.39996f)*r*(.18f+(i%4)*.23f)+Vector3.up*(.38f+Mathf.Sin(Mathf.PI*t)*1.01f);
                fx.FrostShard(point,Vector3.up,fx.Right,.96f,.136f,SteppeGold,fade);
            }
            fx.Spray(p+Vector3.up*.5f,age,Gold,columns+2,r,.5f);
            break;
        case "steppe:stunned":
            SteppeRally(fx,p+Vector3.up*.75f,r*.69f,1.32f,time,fade);
            break;
        default:
            var origin=p+Vector3.up*(.94f+t*.48f);
            var head=origin+fx.Right*r*(t*.94f+.30f);
            var tail=origin-fx.Right*r*(1-t)*.83f+Vector3.up*.43f;
            Thread(fx,look,tail,head,.15f,time,fade,SteppeGold);
            fx.Spray(origin,age,SteppeDust,Application.isMobilePlatform?4:7,r*2,.36f);
            break;
        }
    }

    static float SurfacePhase(SpellSurface surface,float time)=>(int)surface+Mathf.Repeat(time*.42f,1);

    static void Sprite(BattleVfxBatch fx,RaceSpellLook look,Vector3 point,Vector3 horizontal,Vector3 vertical,
        float time,float alpha,Color tint,SpellSurface surface) =>
        fx.Quad(point,horizontal,vertical,tint,alpha,48+(int)look,SurfacePhase(surface,time));
}
}
