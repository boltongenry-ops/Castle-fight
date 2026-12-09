using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
public sealed partial class HumanMatch {
    public const string AshenTrial="mythic_ashen_judgment";
    internal const string AshenHydraLine="ashen_hydra_boss", AshenMarshalLine="ashen_marshal_boss";
    internal const string AshenHydraRaw="ashen_hydra", AshenMarshalRaw="ashen_marshal";

    internal sealed class AshenRune {
        public Vector2 point;
        public float due, radius, damage;
        public int seal;
    }
    internal sealed class AshenFire {
        public Vector2 point;
        public float left, radius, dps, tick;
    }

    readonly List<AshenRune> ashenRunes=new List<AshenRune>();
    readonly List<AshenFire> ashenFires=new List<AshenFire>();
    readonly HashSet<int> ashenDeathCounted=new HashSet<int>();
    float ashenNextSeal=55f, ashenBossCastAt;
    int ashenSealIndex, ashenEnemyDeaths;
    bool ashenBossSpawned, ashenMarshalSpawned, ashenSplitDone, ashenCataclysmDone;
    Unit ashenBoss, ashenMarshal;

    internal bool AshenActive {get;private set;}
    internal bool AshenCastleLocked=>AshenActive&&ashenBossSpawned&&ashenBoss!=null&&ashenBoss.hp>0;
    internal bool AshenMarshalAlive=>AshenActive&&ashenMarshal!=null&&ashenMarshal.hp>0;
    internal Unit AshenBoss=>ashenBoss;
    internal Unit AshenMarshal=>ashenMarshal;
    internal float AshenSealIn=>Mathf.Max(0,ashenNextSeal-Elapsed);
    internal int AshenSealKind=>ashenSealIndex%3;
    internal IReadOnlyList<AshenRune> AshenRunes=>ashenRunes;
    internal IReadOnlyList<AshenFire> AshenFires=>ashenFires;
    internal string AshenBannerTitle {get;private set;}
    internal string AshenBannerDetail {get;private set;}
    internal int AshenBannerSeal {get;private set;}
    internal float AshenBannerUntil {get;private set;}
    internal bool AshenBossImmune(Unit unit)=>AshenActive&&(unit==ashenBoss||unit==ashenMarshal);

    void ClampAshenCastlePhase(){
        float limit=CastleHealthLimit(1);
        if(limit<=0)return;
        if(ExpertTrial&&!ashenMarshalSpawned&&CastleHp[1]<limit*.75f)CastleHp[1]=limit*.75f;
        if(!ashenBossSpawned&&CastleHp[1]<limit*.50f)CastleHp[1]=limit*.50f;
    }

    internal static JObject AshenBossCatalog(JObject original,bool expert){
        var catalog=(JObject)original.DeepClone();
        var abilities=catalog["abilities"] as JObject;
        if(abilities!=null){
            if(abilities["BHAs"]==null)abilities["BHAs"]=new JObject{["id"]="BHAs",["name"]="Пепельный ожог",["kind"]="debuff",["dps"]=10,["damage_type"]="magic",["interval"]=1,["description"]="Теряет 10 HP от магии в секунду."};
            if(abilities["BHAr"]==null)abilities["BHAr"]=new JObject{["id"]="BHAr",["name"]="Раскол чешуи",["kind"]="debuff",["armor"]=-3,["duration"]=4,["description"]="Броня снижена на 3 на 4 с."};
        }
        var lines=(JArray)catalog["lines"];
        var hydraSrc=lines.OfType<JObject>().FirstOrDefault(r=>(string)r["building"]=="bH08");
        if(hydraSrc!=null){
            var boss=(JObject)hydraSrc.DeepClone();
            boss["building"]=AshenHydraLine;boss["unit"]=AshenHydraRaw;
            boss["name"]=boss["unitName"]="Повелитель Пепла";
            boss["base"]=boss["allowed"]=false;boss["category"]="boss";boss["slots"]=0;
            boss["upgrades"]=new JArray();boss["abilities"]=new JArray();boss["buildingStats"]=new JObject();
            var s=boss["stats"];
            s["flying"]=true;s["fly_height"]=8.6f;
            s["hp"]=expert?28000:18000;s["armor"]=expert?15:12;s["armor_type"]="hero";
            s["unit_types"]="hero";s["speed"]=8.8f;s["hp_regen"]=0;s["spell_resist"]=expert?.35f:.25f;
            int dmg=expert?240:175;
            s["range"]=15;s["damage"]=dmg;s["cooldown"]=1.35f;
            var bolt=new JObject{
                ["damage"]=dmg,["cooldown"]=1.35f,["range"]=15,
                ["damage_point"]=0.55f,["backswing"]=0.45f,["missile_arc"]=0.12f,
                ["attack_type"]="magic",["weapon_type"]="missile",["missile_speed"]=36,["missile_homing"]=true,
                ["missile"]=@"Abilities\Weapons\RedDragonBreath\RedDragonMissile.mdl",
                ["can_ground"]=true,["can_air"]=true,["can_structure"]=true,["targets"]="air,debris,ground,item,structure,ward"
            };
            s["weapons"]=new JArray(bolt);
            lines.Add(boss);
        }
        if(expert){
            var marshalSrc=lines.OfType<JObject>().FirstOrDefault(r=>(string)r["building"]=="bH02");
            if(marshalSrc!=null){
                var mboss=(JObject)marshalSrc.DeepClone();
                mboss["building"]=AshenMarshalLine;mboss["unit"]=AshenMarshalRaw;
                mboss["name"]=mboss["unitName"]="Чёрный Маршал Печати";
                mboss["base"]=mboss["allowed"]=false;mboss["category"]="boss";mboss["slots"]=0;
                mboss["upgrades"]=new JArray();mboss["abilities"]=new JArray();mboss["buildingStats"]=new JObject();
                var s=mboss["stats"];
                s["hp"]=13000;s["armor"]=14;s["armor_type"]="hero";s["unit_types"]="hero";s["hp_regen"]=0;s["spell_resist"]=.70f;
                s["damage"]=210;
                foreach(var w in (JArray)s["weapons"])w["damage"]=210;
                lines.Add(mboss);
            }
        }
        return catalog;
    }

    void StrengthenAshenSpawn(Unit unit){
        if(!AshenActive||unit==null||SideOf(unit.team)!=1)return;
        string b=Lines[unit.kind].building;
        if(b==AshenHydraLine||b==AshenMarshalLine)return;
        float hpMult=ExpertTrial?1.50f:1.30f, dmgMult=ExpertTrial?1.30f:1.18f;
        unit.maxHp*=hpMult;unit.hp*=hpMult;
        unit.armor+=ExpertTrial?4:2;
        if(Lines[unit.kind].weapons.Length==1)
            unit.attackOverride=Lines[unit.kind].weapons[0].damage*dmgMult;
    }

    void BeginAshenJudgment(){
        AshenActive=ChallengeFamily==AshenTrial;
        ashenRunes.Clear();ashenFires.Clear();ashenDeathCounted.Clear();
        ashenNextSeal=55f;ashenBossCastAt=0;ashenSealIndex=0;ashenEnemyDeaths=0;
        ashenBossSpawned=ashenMarshalSpawned=ashenSplitDone=ashenCataclysmDone=false;
        ashenBoss=ashenMarshal=null;
        AshenBannerTitle=AshenBannerDetail=null;AshenBannerUntil=0;
    }

    void AnnounceAshen(string title,string detail,int seal,float duration=4.4f){
        AshenBannerTitle=title;AshenBannerDetail=detail;AshenBannerSeal=seal;AshenBannerUntil=Elapsed+duration;
    }

    List<Unit> PickAshenSealTargets(int maxTargets,float minSpacing=7.5f){
        var candidates=Units.Where(u=>SideOf(u.team)==0&&u.hp>0&&!Invulnerable(u)&&!Hidden(u))
            .OrderByDescending(u=>u.position.x).ToList();
        var picked=new List<Unit>(maxTargets);
        float minSqr=minSpacing*minSpacing;
        foreach(var u in candidates){
            if(picked.Count>=maxTargets)break;
            if(picked.All(p=>(p.position-u.position).sqrMagnitude>=minSqr))picked.Add(u);
        }
        foreach(var u in candidates){
            if(picked.Count>=maxTargets)break;
            if(!picked.Contains(u))picked.Add(u);
        }
        return picked;
    }

    static Vector2 ClampAshenRoad(Vector2 p)=>new Vector2(Mathf.Clamp(p.x,-145f,145f),Mathf.Clamp(p.y,-18f,18f));

    void DropAshenSealRunes(int seal,int zoneCount){
        string sealLabel=seal==0?"Печать Яда":seal==1?"Печать Огня":"Печать Проклятия";
        int runeDmg=seal==0?(ExpertTrial?180:135):seal==1?(ExpertTrial?290:225):(ExpertTrial?205:155);
        var targets=PickAshenSealTargets(zoneCount,7.5f);
        Color c=seal==0?new Color(.32f,.92f,.36f):seal==1?new Color(1f,.48f,.12f):new Color(.78f,.38f,1f);
        for(int i=0;i<targets.Count;i++){
            var focus=targets[i];
            ashenRunes.Add(new AshenRune{point=focus.position,due=Elapsed+2f,radius=7.0f,damage=runeDmg,seal=seal});
            PulseAt(focus.position,7.0f,c,i==0?sealLabel+"!":"",1.95f,"blackhand:invoke");
        }
    }

    void TickAshenCinderNova(){
        int every=ExpertTrial?3:4;
        float novaDmg=ExpertTrial?95f:65f;
        const float novaRad=5.2f;
        foreach(var dead in Units){
            if(SideOf(dead.team)!=1||dead.hp>0||dead.summoned||!ashenDeathCounted.Add(dead.id))continue;
            if(++ashenEnemyDeaths%every!=0)continue;
            PulseAt(dead.position,novaRad,new Color(1f,.42f,.10f),"Взрыв пепла",.75f,"blackhand:bash");
            foreach(var u in Units.Where(v=>SideOf(v.team)==0&&v.hp>0&&!Invulnerable(v)&&v.spellResist<1&&(v.position-dead.position).sqrMagnitude<=novaRad*novaRad).ToArray()){
                DamageUnit(u,novaDmg,1,"magic",true,false,null);
                if(u.hp>0&&Abilities["BHAs"]!=null)HandEffect(u,1,"BHAs",3);
            }
        }
    }

    void TickAshenJudgment(float dt){
        if(!AshenActive||Finished||NetworkReplica)return;
        TickAshenCinderNova();
        float limit=CastleHealthLimit(1);
        float frac=limit>0?CastleHp[1]/limit:1f;

        if(ExpertTrial&&!ashenMarshalSpawned&&frac<=.75f){
            int mk=Kind(AshenMarshalLine);
            if(mk>=0){
                Vector2 at=BattleCastlePosition(1)+Vector2.left*7f;
                ashenMarshal=Spawn(1,mk,at);
                if(ashenMarshal!=null){
                    ashenMarshalSpawned=true;
                    ashenMarshal.hp=ashenMarshal.maxHp*=BossScale;
                    ashenMarshal.spellResist=Mathf.Max(ashenMarshal.spellResist,.70f);
                    ashenMarshal.onRoad=ashenMarshal.noBounty=ashenMarshal.noCorpse=true;
                    PulseAt(at,4.5f,new Color(1f,.55f,.12f),"Маршал Печати!",1.4f,"blackhand:bell");
                    AnnounceAshen("ЧЁРНЫЙ МАРШАЛ ПЕЧАТИ","Замок получает −60% урона, пока Маршал жив (2 клирика + 2 гиганта)",1,4.8f);
                    int fireGiant=Kind("bH13"), cleric=Kind("bH10");
                    if(fireGiant>=0)for(int i=-1;i<=1;i+=2){
                        var g=Spawn(1,fireGiant,at+new Vector2(-2.5f,i*3.5f));
                        if(g!=null)g.onRoad=g.noBounty=true;
                    }
                    if(cleric>=0)for(int i=-1;i<=1;i+=2){
                        var cl=Spawn(1,cleric,at+new Vector2(2.2f,i*2.6f));
                        if(cl!=null)cl.onRoad=cl.noBounty=true;
                    }
                }
            }
        }

        if(!ashenBossSpawned&&frac<=.50f){
            int bk=Kind(AshenHydraLine);
            if(bk>=0){
                Vector2 at=BattleCastlePosition(1)+Vector2.left*8f;
                ashenBoss=Spawn(1,bk,at);
                if(ashenBoss!=null){
                    ashenBossSpawned=true;
                    ashenBoss.hp=ashenBoss.maxHp*=BossScale;
                    ashenBoss.spellResist=Mathf.Max(ashenBoss.spellResist,ExpertTrial?.35f:.25f);
                    ashenBoss.onRoad=ashenBoss.noBounty=ashenBoss.noCorpse=true;
                    ashenBossCastAt=Elapsed+8f;
                    PulseAt(at,6f,new Color(1f,.72f,.18f),"Повелитель Пепла пробудился!",1.8f,"blackhand:bell");
                    AnnounceAshen("ПОВЕЛИТЕЛЬ ПЕПЛА","Пепельный купол закрыл замок! С боссом выходят 2 Древние гидры",1,5f);
                    int escort=Kind("bH08");
                    if(escort>=0)for(int i=-1;i<=1;i+=2){
                        var h=Spawn(1,escort,at+new Vector2(-3f,i*4.5f));
                        if(h!=null)h.onRoad=h.noBounty=true;
                    }
                }
            }
        }

        if(ExpertTrial&&ashenBossSpawned&&!ashenCataclysmDone&&ashenBoss!=null&&ashenBoss.hp>0&&ashenBoss.hp<=ashenBoss.maxHp*.25f){
            ashenCataclysmDone=true;
            AnnounceAshen("ПЕПЕЛЬНЫЙ КАТАКЛИЗМ","Повелитель Пепла в ярости! Одновременно обрушиваются Огонь и Проклятие!",1,4.8f);
            DropAshenSealRunes(1,4);
            DropAshenSealRunes(2,4);
        }

        if(ExpertTrial&&ashenBossSpawned&&!ashenSplitDone&&ashenBoss!=null&&ashenBoss.hp<=0){
            ashenSplitDone=true;
            Vector2 at=ClampAshenRoad(ashenBoss.position);
            PulseAt(at,5f,new Color(1f,.45f,.15f),"Три Гиганта Печати!",1.5f,"blackhand:bash");
            AnnounceAshen("РАСКОЛ ПОВЕЛИТЕЛЯ","Из пепла восстают все три элементальных гиганта!",1,4.2f);
            string[] giants={"bH12","bH13","bH14"};
            for(int i=0;i<giants.Length;i++){
                int gk=Kind(giants[i]);
                if(gk<0)continue;
                var g=Spawn(1,gk,ClampAshenRoad(at+new Vector2(0,(i-1)*3.2f)));
                if(g!=null)g.onRoad=g.noBounty=true;
            }
        }

        if(Elapsed>=ashenNextSeal){
            ashenNextSeal=Elapsed+(ExpertTrial?(ashenBossSpawned?24f:30f):38f);
            int seal=ashenSealIndex++%3;
            string giantId=seal==0?"bH12":seal==1?"bH13":"bH14";
            string sealLabel=seal==0?"Печать Яда":seal==1?"Печать Огня":"Печать Проклятия";
            string giantName=seal==0?"Ядовитый гигант":seal==1?"Огненный гигант":"Проклятый гигант";
            int zoneCount=ExpertTrial?5:4;
            int runeDmg=seal==0?(ExpertTrial?180:135):seal==1?(ExpertTrial?290:225):(ExpertTrial?205:155);
            string effectText=seal==0?$"яд + замедление −35% + анти-хил ({zoneCount} зон)"
                :seal==1?$"взрыв {runeDmg} + горящая земля 5 с ({zoneCount} зон)"
                :$"−3 брони, −30% урона, −60 маны ({zoneCount} зон)";
            AnnounceAshen(sealLabel.ToUpperInvariant(),$"{giantName} + эскорт · {effectText}",seal,4.5f);
            int gk=Kind(giantId), kk=Kind(ExpertTrial?"bH06":"bH05");
            Vector2 spawnAt=BattleCastlePosition(1)+Vector2.left*6f;
            if(gk>=0&&ArmyCount(1)<ArmyLimit){
                var g=Spawn(1,gk,spawnAt);if(g!=null)g.onRoad=g.noBounty=true;
            }
            if(kk>=0)for(int i=-1;i<=1;i+=2){
                if(ArmyCount(1)>=ArmyLimit)break;
                var kn=Spawn(1,kk,spawnAt+new Vector2(-2f,i*2.8f));if(kn!=null)kn.onRoad=kn.noBounty=true;
            }
            if(ExpertTrial){
                int hk=Kind("bH07");
                if(hk>=0&&ArmyCount(1)<ArmyLimit){
                    var hy=Spawn(1,hk,spawnAt+new Vector2(0,4.5f));if(hy!=null)hy.onRoad=hy.noBounty=true;
                }
            }
            DropAshenSealRunes(seal,zoneCount);
        }

        if(ashenBoss!=null&&ashenBoss.hp>0&&Elapsed>=ashenBossCastAt){
            ashenBossCastAt=Elapsed+(ExpertTrial?9f:11f);
            int fireZones=ExpertTrial?5:4;
            var targets=PickAshenSealTargets(fireZones,7f);
            if(targets.Count>0)
                AnnounceAshen("ТРЁХГЛАВЫЙ ПРИГОВОР",$"{targets.Count} зон пепла ({(ExpertTrial?65:50)} маг. DPS × 6 с) + отряд легиона",1,3.5f);
            foreach(var t in targets){
                ashenFires.Add(new AshenFire{point=t.position,left=6f,radius=5.8f,dps=ExpertTrial?65f:50f,tick=0});
                PulseAt(t.position,5.8f,new Color(1f,.38f,.08f),"Приговор пепла",1.2f,"blackhand:bash");
            }
            int leg=Kind(ExpertTrial?"bH01":"bH00");
            if(leg>=0&&targets.Count>0){
                Vector2 front=ClampAshenRoad(targets[0].position+Vector2.right*3f);
                for(int i=0;i<4;i++){
                    if(ArmyCount(1)>=ArmyLimit)break;
                    var u=Spawn(1,leg,ClampAshenRoad(front+new Vector2(0,(i-1.5f)*2.1f)));
                    if(u!=null){u.summoned=u.noBounty=u.noCorpse=true;u.summonLeft=16f;u.onRoad=true;}
                }
            }
        }

        for(int i=ashenRunes.Count-1;i>=0;i--){
            var r=ashenRunes[i];
            if(Elapsed<r.due)continue;
            ashenRunes.RemoveAt(i);
            Color burst=r.seal==0?new Color(.28f,.94f,.34f):r.seal==1?new Color(1f,.38f,.06f):new Color(.76f,.32f,1f);
            string tag=r.seal==0?"Яд Печати":r.seal==1?"Пламя Печати":"Проклятие Печати";
            PulseAt(r.point,r.radius,burst,tag,.95f,"blackhand:bash");
            if(r.seal==1){
                ashenFires.Add(new AshenFire{point=r.point,left=5f,radius=5.8f,dps=ExpertTrial?60f:45f,tick=0});
            }
            foreach(var u in Units.Where(v=>SideOf(v.team)==0&&v.hp>0&&!Invulnerable(v)&&v.spellResist<1&&(v.position-r.point).sqrMagnitude<=r.radius*r.radius).ToArray()){
                DamageUnit(u,r.damage,1,"magic",true,false,null);
                if(u.hp<=0)continue;
                if(r.seal==0){
                    if(Abilities["BHPs"]!=null)HandEffect(u,1,"BHPs",6);
                    if(Abilities["BHSl"]!=null){
                        HandEffect(u,1,"BHSl",5);
                        var sl=u.effects.Find(x=>x.id=="BHSl"&&x.sourceTeam==1);
                        if(sl!=null)sl.speed=-.35f;
                    }
                    if(Abilities["BHJu"]!=null)HandEffect(u,1,"BHJu",6);
                }else if(r.seal==1){
                    if(Abilities["BHAs"]!=null)HandEffect(u,1,"BHAs",4);
                }else{
                    if(Abilities["BHAr"]!=null)HandEffect(u,1,"BHAr",6);
                    if(Abilities["BHKn"]!=null)HandEffect(u,1,"BHKn",6,-.30f);
                    if(u.maxMana>0)u.mana=Mathf.Max(0,u.mana-60f);
                }
            }
        }

        for(int i=ashenFires.Count-1;i>=0;i--){
            var f=ashenFires[i];
            f.left-=dt;f.tick+=dt;
            if(f.tick>=1f){
                f.tick-=1f;
                foreach(var u in Units.Where(v=>SideOf(v.team)==0&&v.hp>0&&!Flying(v)&&!Invulnerable(v)&&v.spellResist<1&&(v.position-f.point).sqrMagnitude<=f.radius*f.radius).ToArray())
                    DamageUnit(u,f.dps,1,"magic",true,false,null);
            }
            if(f.left<=0)ashenFires.RemoveAt(i);
        }
    }
}
}
