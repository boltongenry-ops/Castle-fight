using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    public const string ChaosSealTrial="mythic_chaos_seal";
    internal const float SealWarning=8,SealGeyserRadius=6,SealMorphDuration=1.45f;
    const float FirstSeal=120,SealInterval=75;
    const int ThreatSlots=12;
    internal static readonly Vector2[] SealVents={new Vector2(-112,1),new Vector2(-70,-5),new Vector2(-33,5),
        new Vector2(13,0),new Vector2(53,-5),new Vector2(90,5),new Vector2(123,0)};
    internal static readonly Color SealEmber=new Color(1,.29f,.055f),SealViolet=new Color(.81f,.35f,1);
    const float SealGiftRange=35;
    readonly List<Unit> sealDemons=new List<Unit>(5);
    readonly Dictionary<Hut,float> sealTowers=new Dictionary<Hut,float>();
    readonly Queue<Vector2> sealDeathGifts=new Queue<Vector2>();
    float[,] sealThreat;
    readonly int[] sealThreatEpoch=new int[ThreatSlots];
    int[] sealHeads;
    int sealKind=-1;
    float nextSeal,nextSealHazard;
    bool sealWarned,sealFinale;
    int sealSlainDemons;
    internal int SealKillsUntilGift=>5-sealSlainDemons%5;

    internal bool ChaosSealActive{get;private set;}
    internal bool ChaosSealLocked=>sealFinale&&SealDemonsAlive>0;
    internal bool ChaosSealFinale=>sealFinale;
    internal float SealMorphAt{get;private set;}
    internal int SealCastCount{get;private set;}
    internal int SealDemonsAlive=>sealDemons.Count(u=>u.hp>0);
    internal int SealDemonsTotal=>ExpertTrial?5:2;
    internal float SealTimeLeft=>Mathf.Max(0,nextSeal-Elapsed);
    internal bool SealWarningActive=>sealWarned&&sealKind>=0;
    internal string SealTargetName=>sealKind>=0?Lines[sealKind].unitName:null;
    internal string SealTargetRaw=>sealKind>=0?Lines[sealKind].unit:null;

    void BeginChaosSeal(){
        ChaosSealActive=ChallengeFamily==ChaosSealTrial&&TeamChaos[1];
        if(!ChaosSealActive)return;
        sealThreat=new float[ThreatSlots,Lines.Length];
        Array.Fill(sealThreatEpoch,-1);
        sealHeads=new int[Lines.Length];
        nextSeal=FirstSeal;
        if(!ExpertTrial)return;
        for(int pair=0;pair<4;pair++)for(int side=-1;side<=1;side+=2){
            float x=118+pair*13;
            var point=new Vector2(x,side*(pair%2==0?14:22));
            var tower=PlaceChallengeStructure("h05I",point,1350);
            sealTowers.Add(tower,24+pair*2+(side>0?3:0));
        }
    }
    bool ChaosSealTower(Hut hut)=>ChaosSealActive&&sealTowers.ContainsKey(hut);
    internal bool ChaosSealDemon(Unit unit)=>ChaosSealActive&&sealDemons.Contains(unit);
    internal JArray SealGuardIds()=>new JArray(sealDemons.Where(unit=>unit.hp>0).Select(unit=>unit.id));
    bool ChaosSealBlocksPlot(int team,int x,int y){
        if(team!=1||!ChaosSealActive||sealTowers.Count==0)return false;
        var point=Plot(team,x,y);
        foreach(var tower in sealTowers.Keys)
            if(tower.hp>0&&(tower.position-point).sqrMagnitude<Cell*Cell)return true;
        return false;
    }
    bool SealPlayerFighter(Unit unit)=>unit!=null&&SideOf(unit.team)==0&&ChaosFighter(unit)&&!Invulnerable(unit)&&
        !unit.summoned&&!ElementalIllusion(unit);
    bool SealErasureTarget(Unit unit)=>SealPlayerFighter(unit)&&(ExpertTrial||!CorruptedAirborne(unit));

    void StrengthenChaosSealSpawn(Unit unit){
        if(!ChaosSealActive||unit.team!=1||!ChaosFighter(unit))return;
        var line=Lines[unit.kind];
        float health=ExpertTrial?1.35f:1.25f;
        unit.maxHp*=health;unit.hp*=health;
        if(line.weapons.Length==1)unit.attackOverride=line.weapons[0].damage*(ExpertTrial?1.22f:1.15f);
    }

    void RecordChaosSealThreat(Unit source,float damage){
        if(!ChaosSealActive||source==null||SideOf(source.team)!=0||source.summoned||ElementalIllusion(source)||damage<=0)return;
        int bucket=Mathf.FloorToInt(Elapsed/5),index=bucket%ThreatSlots;
        if(sealThreatEpoch[index]!=bucket){
            for(int kind=0;kind<Lines.Length;kind++)sealThreat[index,kind]=0;
            sealThreatEpoch[index]=bucket;
        }
        sealThreat[index,source.kind]+=damage;
    }

    int SelectSealVictimKind(){
        Array.Clear(sealHeads,0,sealHeads.Length);
        foreach(var unit in Units)if(SealErasureTarget(unit))sealHeads[unit.kind]++;
        int best=-1,current=Mathf.FloorToInt(Elapsed/5);
        float strongest=-1;
        for(int kind=0;kind<sealHeads.Length;kind++){
            if(sealHeads[kind]==0)continue;
            float score=0;
            for(int bucket=0;bucket<ThreatSlots;bucket++)if(sealThreatEpoch[bucket]>=0&&current-sealThreatEpoch[bucket]<ThreatSlots)
                score+=sealThreat[bucket,kind];
            if(score==0)score=sealHeads[kind]*.0001f;
            if(score>strongest){best=kind;strongest=score;}
        }
        return best;
    }

    void ResolveSealErasure(){
        if(sealKind<0)return;
        SealCastCount++;
        string raw=Lines[sealKind].unit;
        var targets=Units.Where(u=>(ExpertTrial?Lines[u.kind].unit==raw:u.kind==sealKind)&&SealErasureTarget(u))
            .OrderByDescending(u=>u.position.x).ThenBy(u=>u.id).ToArray();
        int take=ExpertTrial?targets.Length:Mathf.Min(8,Mathf.CeilToInt(targets.Length/3f));
        int remade=0;
        for(int i=0;i<take;i++){
            var unit=targets[i];
            if(!ExpertTrial&&ChaosEraseShield(unit))continue;
            if(ExpertTrial&&CorruptedAirborne(unit))unit.effects.RemoveAll(e=>(bool?)e.config?["impale_airborne"]==true);
            unit.noBounty=unit.noCorpse=true;
            PulseAt(unit.position,2,SealViolet,"Стёрт",.85f,"seal:erase");
            DamageUnit(unit,unit.maxHp+1,1,"chaos",true,execute:true);
            if(unit.hp>0){unit.noBounty=unit.noCorpse=false;continue;}
            if(i%2!=0||remade>=(ExpertTrial?4:3))continue;
            int kind=UnitKind("n01S");
            if(kind<0)continue;
            var demon=Spawn(1,kind,unit.position+Vector2.right*2);
            demon.onRoad=true;demon.noBounty=demon.noCorpse=demon.summoned=true;demon.summonLeft=26;
            demon.maxHp=demon.hp=ExpertTrial?780:620;demon.attackOverride=ExpertTrial?91:73;
            PulseAt(demon.position,2.5f,SealEmber,"Разлом",1.05f,"seal:portal",demon.id);
            remade++;
        }
    }

    internal float SealGeyserPhase(int index){
        if(Elapsed<20+index*1.7f)return 0;
        return 1+Mathf.Repeat(Elapsed-(20+index*1.7f),15);
    }

    internal int SealGeyserStage(int index)=>SealGeyserStageAt(SealGeyserPhase(index));
    internal static int SealGeyserStageAt(float phase)=>phase<=0||phase>=6.6f?0:phase<2.6f?1:2;

    void TickSealVents(){
        for(int i=0;i<SealVents.Length;i++){
            if(SealGeyserStage(i)!=2)continue;
            using var units=SimulationBuffers035.Take(Units);
            foreach(var unit in units){
                if(SideOf(unit.team)!=0||!ChaosFighter(unit)||Invulnerable(unit)||Flying(unit)||CorruptedAirborne(unit)||
                    (unit.position-SealVents[i]).sqrMagnitude>SealGeyserRadius*SealGeyserRadius)continue;
                float burn=ExpertTrial?30:20;
                DamageUnit(unit,burn,1,"chaos",true,ignoreArmor:true,bypassResistance:true);
            }
        }
    }

    Unit SealGiftTarget(Vector2 source){
        Unit target=null;
        float best=SealGiftRange*SealGiftRange;
        foreach(var unit in RadiusUnits035(source,SealGiftRange)){
            if(!SealPlayerFighter(unit)||CorruptedAirborne(unit)||!NatureEligible(unit,1))continue;
            float distance=(unit.position-source).sqrMagnitude;
            if(distance<best||distance==best&&(target==null||unit.id<target.id)){
                target=unit;
                best=distance;
            }
        }
        return target;
    }

    void CastSealGift(Unit target,int outcome){
        ChaosGifts++;
        if(NagaShieldBlock(target))return;
        var point=target.position;
        ChaosGiftOutcome(target,1,outcome);
        var tint=outcome is 1 or 2 or 6?SealEmber:outcome==3?new Color(.70f,1,.30f):SealViolet;
        string title=outcome switch{
            0=>"Стирание",1=>"Смертельный удар",2=>"Удар Хаоса",4=>"Сглаз",
            5=>"Астрал",6=>"Молот бурь",7=>"Мутация",_=>""
        };
        PulseAt(point,2.5f,tint,title,1,"seal:gift-"+outcome);
    }

    void QueueSealDeathGift(Unit fighter){
        if(!ChaosSealActive||NetworkReplica||fighter.team!=1||Hidden(fighter)||
            Lines[fighter.kind].unit is "YTct" or "n02E")return;
        if(++sealSlainDemons%5!=0)return;
        sealDeathGifts.Enqueue(fighter.position);
    }

    void ResolveSealDeathGifts(){
        // One Gift outcome can spawn a Mutation. Resolve after the combat unit loops.
        while(sealDeathGifts.Count>0){
            var position=sealDeathGifts.Dequeue();
            PulseAt(position,3.7f,SealViolet,"Дар Хаоса",1.15f,"seal:death");
            int outcome=RollChaosGift();
            var target=SealGiftTarget(position);
            if(target!=null)CastSealGift(target,outcome);
        }
    }

    void TickSealTowers(){
        if(sealTowers.Count==0)return;
        foreach(var tower in sealTowers.Keys.ToArray()){
            if(!sealTowers.TryGetValue(tower,out float when)||tower.hp<=0||BuildingDisabled(tower)>0||Elapsed<when)continue;
            var target=SealGiftTarget(tower.position);
            if(target==null){sealTowers[tower]=Elapsed+1;continue;}
            sealTowers[tower]=Elapsed+14+Roll()*5;
            tower.attackSerial++;tower.attackPoseLeft=.8f;
            CastSealGift(target,RollChaosGift());
        }
    }

    void TickChaosSeal(){
        if(!ChaosSealActive||NetworkReplica)return;
        if(!sealWarned&&Elapsed>=nextSeal-SealWarning){sealWarned=true;sealKind=SelectSealVictimKind();}
        if(Elapsed>=nextSeal){ResolveSealErasure();sealWarned=false;sealKind=-1;nextSeal+=SealInterval;}
        if(Elapsed<nextSealHazard)return;
        nextSealHazard=Elapsed+.5f;
        TickSealVents();
        TickSealTowers();
    }

    bool ChaosSealCastleHit(int team,float damage){
        if(team!=1||!ChaosSealActive||damage<=0)return false;
        if(sealFinale)return ChaosSealLocked;
        float threshold=Mathf.Round(CastleHealthLimit(1)*.30f);
        if(CastleHp[1]-damage>threshold)return false;
        sealFinale=true;SealMorphAt=Elapsed;CastleHp[1]=threshold;
        var gate=CastlePosition(1);
        for(int i=0;i<SealDemonsTotal;i++){
            bool ranged=i%2==1;
            int kind=UnitKind(ranged?"n02L":"n02K");
            if(kind<0)throw new InvalidOperationException("Missing Chaos finale demon.");
            float lane=(i-(SealDemonsTotal-1)*.5f)*4;
            var point=gate+new Vector2(-(ranged?17:25),lane);
            var demon=Spawn(1,kind,point);
            demon.maxHp=demon.hp=(ExpertTrial?(ranged?3100:3750):(ranged?3650:4500))*BossScale;
            demon.armor=ranged?6:10;
            demon.attackOverride=ranged?132:183;demon.cooldownOverride=ranged?1.45f:1.3f;
            demon.mana=demon.maxMana;
            demon.stun=SealMorphDuration;
            Grant(demon,"A08H");
            demon.onRoad=demon.noCorpse=demon.noBounty=true;
            sealDemons.Add(demon);
            PulseAt(point,5,ranged?SealViolet:SealEmber,"",SealMorphDuration+.25f,"seal:morph",demon.id);
        }
        return true;
    }
}
}
