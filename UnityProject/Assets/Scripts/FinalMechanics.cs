using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CastleFight {
public sealed partial class HumanMatch {
    public readonly bool[] TeamUltimate=new bool[MaximumOwners],TeamNerubian=new bool[MaximumOwners],TeamPandaren=new bool[MaximumOwners];
    public sealed class PandaDebt {public float amount,left=4;public int team;public Unit killer;}
    public sealed class PandaSplit {public Unit parent;public Unit[] spirits;public int team;public float left=12;}
    public sealed class PandaKeg {public int id,team;public Unit source;public Vector2 point,heading;public float left=12;public JObject config;}
    public sealed class NerubBirth {public int team;public Vector2 point;public float life;}
    public readonly List<PandaSplit> PandaSplits=new List<PandaSplit>();public readonly List<PandaKeg> PandaKegs=new List<PandaKeg>();public readonly List<NerubBirth> NerubBirths=new List<NerubBirth>();
    public const string PandaFocusFx="jade:focus-hit";
    public int NerubSpawned,NerubCasts,NerubHunts,NerubScatters,NerubTransfers,PandaCasts,PandaBlasts,PandaCombos,PandaFocusHits,PandaSplitsCreated,PandaDebtDeaths;public float PandaDeferred,PandaPurified;
    static readonly string[] NerubNets={"AUW1","AUW2","AUWB","AUMW"};
    static void ConfigureNerubNets(JObject abilities){
        if(!(abilities["AUMW"] is JObject volley))return;
        volley["targets"]="air,ground,enemies";
        volley["ground"]=true;
        volley["description"]="Опутывает до 3 целей в радиусе 180 на 2,5 с. Сначала ловит летающих и опускает их на землю. Накладывает метку добычи на 4 с. Перезарядка 22 с. Устойчивые цели удерживаются вдвое меньше.";
    }
    static readonly string[] PandaMelee={"nP01","nP02","nP09","nP0A","nP0D"};
    static readonly string[] FinalActive={"nerub_cocoon","nerub_command","nerub_fissure","nerub_brood","nerub_acid","nerub_plague","panda_brew","panda_heal","panda_stomp","panda_gust","panda_split","panda_fountain","panda_gong","panda_keg"};
    bool FinalFighter(Unit u)=>u!=null&&u.hp>0&&!Hidden(u)&&!Invulnerable(u)&&!ElementalIllusion(u)&&Lines[u.kind].unit!="YTct"&&Lines[u.kind].unit!="n02E";
    bool Nerub(Unit u)=>FinalFighter(u)&&(Lines[u.kind].unit??"").StartsWith("nN0",StringComparison.Ordinal);
    bool UltimateMelee(Unit u)=>Lines[u.kind].weapons.Length>0?Lines[u.kind].weapons[0].type=="normal":Lines[u.kind].range<=3;
    bool UltimateEligible(Unit u)=>FinalFighter(u)&&Lines[u.kind].speed>0;
    internal RaceSpellLook UltimateBattleArt(Unit unit) {
        if(!TeamUltimate[unit.team]||Aspects[unit.team]<0||!UltimateEligible(unit))return RaceSpellLook.None;
        bool melee=UltimateMelee(unit);
        if(Aspects[unit.team]==0&&melee)return RaceSpellLook.BuilderWard;
        if(Aspects[unit.team]==1&&!melee)return RaceSpellLook.Blink;
        return RaceSpellLook.None;
    }
    public float UltimateMod(Unit u,string stat){if(!TeamUltimate[u.team]||Aspects[u.team]<0||!UltimateEligible(u))return 0;bool melee=UltimateMelee(u);return Aspects[u.team]==0&&melee?(stat=="speed"?-.06f:0):Aspects[u.team]==1&&!melee?(stat=="damage"?.15f:stat=="haste"?.25f:0):0;}
    public void ApplyUltimate(Unit u){
        int choice=TeamUltimate[u.team]?Aspects[u.team]:-1;if(u.ultimateTeam==u.team&&u.ultimateChoice==choice)return;
        float ratio=u.hp/Mathf.Max(1,u.maxHp);u.maxHp-=u.ultimateHealth;u.armor-=u.ultimateArmor;u.ultimateHealth=u.ultimateArmor=0;u.ultimateTeam=u.team;u.ultimateChoice=choice;
        if(choice>=0&&UltimateEligible(u)){bool melee=UltimateMelee(u);if(choice==0&&melee){u.ultimateHealth=u.maxHp*.25f;u.ultimateArmor=3;}else if(choice==1&&!melee)u.ultimateHealth=-u.maxHp*.12f;u.maxHp+=u.ultimateHealth;u.armor+=u.ultimateArmor;}
        u.hp=Mathf.Clamp(u.maxHp*ratio,0,u.maxHp);
    }
    JObject NerubStatus(Unit target,JObject cfg,int side){
        if(NerubNets.Contains((string)cfg["id"]))NerubMark(target,side,new[]{"AUW2","AUMW"}.Contains((string)cfg["id"])?12:8);
        bool damagePoison=F(cfg,"dps")>0&&F(cfg,"slow")>0;
        if(ValidOwner(side)&&!SameSide(side,target.team)&&TeamNerubian[side]&&Aspects[side]==1&&
            (damagePoison||(string)cfg["id"]==NerubSlowAttacks)&&(bool?)cfg["aspect_poison"]!=true){
            cfg=(JObject)cfg.DeepClone();
            if(damagePoison)cfg["dps"]=F(cfg,"dps")*NerubToxinDamage;
            cfg["aspect_poison"]=true;
            cfg["aspect_hops"]=0;
        }
        return cfg;
    }
    bool NerubQueenAspect(int owner)=>TeamNerubian[owner]&&Aspects[owner]==0;
    void NerubMark(Unit target,int side,float power){if(!FinalFighter(target)||target.team==side)return;ApplyEffectData(target,new JObject{["id"]="ANMK",["name"]="Добыча роя",["kind"]="debuff",["duration"]=4,["power"]=0,["hunt_bonus"]=power,["stack_strength"]=power,["stack_group"]="nerub_hunt"},side);}
    public int NerubBroodCount(int side)=>Units.Count(u=>u.hp>0&&u.team==side&&Lines[u.kind].unit=="nN04")+NerubBirths.Count(b=>b.team==side);
    internal bool NerubBroodHasFront(int side)=>NerubFront(side)!=null;
    Unit NerubFront(int side)=>Units.Where(u=>u.hp>0&&u.team==side&&!Hidden(u)&&!Invulnerable(u)&&!Flying(u)&&Lines[u.kind].unit!="nN04").OrderByDescending(u=>u.position.x*(SideOf(side)==0?1:-1)).FirstOrDefault();
    void QueueNerub(int side,Vector2 point,float life){if(NerubBroodCount(side)<NerubBroodLimit)NerubBirths.Add(new NerubBirth{team=side,point=point,life=life});}
    public void FlushFinalBirths(){using(var snapshot035_1=SimulationBuffers035.Take(NerubBirths))foreach(var birth in snapshot035_1){NerubBirths.Remove(birth);int kind=Array.FindIndex(Lines,l=>l.unit=="nN04");if(kind<0)continue;var u=Spawn(birth.team,kind,birth.point);u.summoned=true;u.spellBorn=true;u.noBounty=true;u.summonLeft=birth.life;u.noCorpse=true;if(NerubQueenAspect(u.team)){u.maxHp*=NerubQueenHealth;u.hp=u.maxHp;u.summonLeft*=NerubQueenLifetime;}u.onRoad=true;NerubSpawned++;}}
    Unit[] FinalTargets(int side,Vector2 point,JToken cfg,bool ally,bool global)=>(global?Units:RadiusUnits035(point,F(cfg,"range"))).Where(u=>(global||Vector2.Distance(point,u.position)<=F(cfg,"range"))&&FinalFighter(u)&&Valid(u,side,cfg,ally)).OrderBy(u=>(u.position-point).sqrMagnitude).ToArray();
    bool CastNerub(int side,Vector2 point,JToken cfg,Unit source=null,Hut building=null,Unit suggested=null,bool preview=false){
        string kind=(string)cfg["kind"];var allies=kind=="nerub_cocoon"||kind=="nerub_command"?FinalTargets(side,point,cfg,true,building!=null):Array.Empty<Unit>();
        if(kind=="nerub_brood"){
            var front=NerubFront(side);
            int count=Mathf.Min((int)F(cfg,"count")+(building!=null&&NerubQueenAspect(side)?1:0),NerubBroodLimit-NerubBroodCount(side));
            if(front==null||count<=0)return false;if(preview)return true;
            for(int i=0;i<count;i++)QueueNerub(side,front.position+new Vector2(SideOf(side)==0?-1:1,(i-(count-1)*.5f)*-.8f),F(cfg,"duration"));
        }else if(kind=="nerub_cocoon"){
            var target=allies.Where(u=>u.hp<u.maxHp&&!u.effects.Any(e=>e.left>0&&e.group=="nerub_cocoon")).OrderBy(u=>Lines[u.kind].unit=="nN04"?1:0).ThenBy(u=>u.hp/u.maxHp).FirstOrDefault();if(target==null)return false;if(preview)return true;
            if((bool?)cfg["cleanse"]==true){var bad=target.effects.FirstOrDefault(e=>e.sourceTeam!=target.team&&(bool?)e.config?["undispellable"]!=true&&(F(e.config,"dps")>0||F(e.config,"slow")>0||F(e.config,"speed")<0));if(bad!=null)target.effects.Remove(bad);}
            ApplyEffectData(target,new JObject{["id"]=(string)cfg["id"],["name"]="Кокон исцеления",["kind"]="regen",["duration"]=3,["power"]=F(cfg,"power"),["armor"]=F(cfg,"armor"),["stack_group"]="nerub_cocoon",["stack_strength"]=F(cfg,"power")},side);
            if(source!=null&&source.abilities.Contains("ANSH")){var extra=Units.Where(u=>u!=target&&FinalFighter(u)&&u.team==side&&Organic(u)&&Lines[u.kind].unit!="nN04"&&u.hp<u.maxHp&&Vector2.Distance(u.position,target.position)<=200f/30).OrderBy(u=>u.hp/u.maxHp).FirstOrDefault();if(extra!=null)Heal(extra,40,"nerub:nurse");}
            PulseAt(target.position,1,Color.green,"Кокон",3,"final:"+(string)cfg["id"]+":buff");
        }else if(kind=="nerub_command"){
            if(!RadiusUnits035(point,F(cfg,"range")).Any(u=>Vector2.Distance(u.position,point)<=F(cfg,"range")&&!SameSide(u.team,side)&&FinalFighter(u)))return false;var targets=allies.Where(u=>!u.effects.Any(e=>e.left>0&&e.id=="ANCF")).OrderBy(u=>Lines[u.kind].unit=="nN04"?1:0).ThenByDescending(u=>u.position.x*(side==0?1:-1)).Take(6).ToArray();if(targets.Length==0)return false;if(preview)return true;
            foreach(var u in targets)ApplyEffectData(u,new JObject{["id"]="ANCF",["name"]="Приказ матриарха",["kind"]="buff",["duration"]=6,["haste"]=.2f,["speed"]=.15f,["stack_group"]="nerub_command"},side);
        }else if(kind=="nerub_fissure"){
            var targets=FinalTargets(side,point,cfg,false,false);if(targets.Length==0)return false;if(preview)return true;var center=targets.Contains(suggested)?suggested:targets[0];foreach(var u in targets.Where(u=>Vector2.Distance(u.position,center.position)<=F(cfg,"area")).Take(3)){DamageUnit(u,F(cfg,"power"),side);if(u.hp>0)ApplyEffectData(u,new JObject{["id"]="ANFR",["name"]="Разлом хитина",["kind"]="debuff",["duration"]=1,["hero_duration"]=.5f,["root"]=true},side);}
        }else if(kind=="nerub_acid"||kind=="nerub_plague"){
            var targets=FinalTargets(side,point,cfg,false,true).Where(u=>!u.effects.Any(e=>e.left>0&&e.id==(string)cfg["id"])&&(kind!="nerub_plague"||!u.summoned&&!ElementalIllusion(u))).ToArray();if(targets.Length==0)return false;if(preview)return true;
            float area=F(cfg,"area");
            bool plague=kind=="nerub_plague";
            int plagueCast=plague?nextId++:0;
            if(plague){
                PruneNerubPlague();
                nerubPlagueBudgets[plagueCast]=new NerubPlagueBudget{until=Elapsed+F(cfg,"duration")+1};
            }
            var center=targets[RadiusDensity035.Densest(targets,area,SimulationState035.Get(this).reference)];
            PulseAt(center.position,area,plague?new Color(.52f,1,.35f):new Color(.82f,1,.26f),
                "",plague?2.5f:1.1f,plague?"nerub:plague":"nerub-area");
            foreach(var u in targets.Where(u=>(u.position-center.position).sqrMagnitude<=area*area).Take((int)F(cfg,"count"))){
                var status=(JObject)cfg.DeepClone();
                status["kind"]="debuff";
                status["power"]=0;
                if(plague)status["nerub_plague_cast"]=plagueCast;
                else{
                    DamageUnit(u,F(cfg,"power"),side);
                    status["death_spawn"]="";
                }
                if(u.hp>0){
                    ApplyEffectData(u,status,side);
                    NerubMark(u,side,8);
                }
            }
        }else return false;
        NerubCasts++;PulseAt(point,1.5f,Color.green,"",1,"final:"+(string)cfg["id"]+":effect");return true;
    }
    bool CastNerubNet(Unit source,JToken cfg,bool preview=false)=>CastNerubNetAt(source.team,source.position,cfg,preview);
    bool CastNerubNetAt(int side,Vector2 point,JToken cfg,bool preview=false){
        var targets=FinalTargets(side,point,cfg,false,false)
            .Where(u=>!u.effects.Any(e=>e.left>0&&NerubNets.Contains(e.id)))
            .OrderByDescending(Flying).ThenBy(u=>(u.position-point).sqrMagnitude).ThenBy(u=>u.id).ToArray();
        if(targets.Length==0)return false;
        if(preview)return true;
        bool multi=(bool?)cfg["multi"]==true;
        var center=targets[0].position;
        float radius=F(cfg,"area");
        foreach(var unit in targets.Where(u=>!multi||(u.position-center).sqrMagnitude<=radius*radius).Take(multi?(int)F(cfg,"count",1):1)){
            ApplyEffectData(unit,(JObject)cfg,side);
            PulseAt(unit.position,1,Color.cyan,"Паутина",F(cfg,"duration"),"final:"+(string)cfg["id"]+":buff",unit.id);
        }
        return true;
    }
    void NerubAfterDamage(Unit u,float amount,bool spell){if(spell||amount<=0||!Nerub(u))return;foreach(string id in u.abilities)if((string)Abilities[id]?["kind"]=="nerub_chitin"){ApplyEffectData(u,new JObject{["id"]="ANCH",["name"]="Живой хитин",["kind"]="buff",["duration"]=3,["armor"]=F(Abilities[id],"armor"),["stack_group"]="nerub_chitin"},u.team);break;}}
    void NerubAfterWeapon(Unit source,Hut tower,Unit target,float dealt){
        if(dealt<=0||target==null||target.team==(source?.team??tower?.team)||Hidden(target)||Invulnerable(target)||ElementalIllusion(target)||source!=null&&(!Nerub(source)||ElementalIllusion(source))||source==null&&(tower==null||tower.hp<=0||!new[]{"hNT1","hNT2"}.Contains(Lines[tower.kind].building)))return;
        int side=source?.team??tower.team;var ids=source!=null?source.abilities: new HashSet<string>(Lines[tower.kind].abilities);
        foreach(string id in ids){var cfg=Abilities[id];string kind=(string)cfg?["kind"];if(kind=="poison"&&tower!=null&&Valid(target,side,cfg,false))ApplyEffect(target,id,side,tower.id);
            else if(kind=="nerub_hunt"&&target.hp>0)NerubMark(target,side,F(cfg,"power"));
            else if(kind=="nerub_ambush"&&source!=null&&Elapsed>=source.nerubAmbushAfter){
                source.nerubAmbushAfter=Elapsed+8;
                if(target.hp>0)DamageUnit(target,F(cfg,"power"),side,"normal",false,false,source);
                ApplyEffectData(source,new JObject{["id"]=NerubAmbushArmor,["name"]="Панцирь засады",
                    ["kind"]="buff",["duration"]=F(cfg,"guard_duration"),["armor"]=F(cfg,"guard_armor")},side);
                PulseAt(target.position,1,Color.magenta,"Засада",.5f,"nerub-strike",target.id);
            }
            else if(id==NerubSlowAttacks&&target.hp>0&&Valid(target,side,cfg,false))
                ApplyEffect(target,id,side,source.id);
            else if(id==NerubDevour&&source!=null&&source.hp>0)
                TryNerubDevour(source,target);
            else if(kind=="nerub_scatter"&&source!=null){
                var poison=Abilities[(string)cfg["poison"]];
                source.nerubScatterHits=(source.nerubScatterHits+1)%3;
                if(source.nerubScatterHits!=0)continue;
                foreach(var u in RadiusUnits035(target.position,5).Where(u=>u!=target&&!Flying(u)&&Valid(u,side,poison,false)
                    &&(u.position-target.position).sqrMagnitude<=25).OrderBy(u=>(u.position-target.position).sqrMagnitude).Take((int)F(cfg,"count")))
                    ApplyEffect(u,(string)cfg["poison"],side,source.id);
                NerubScatters++;
            }}
        // Hunt is a non-recursive weapon multiplier resolved before mitigation.
    }
    void NerubDied(Unit dead){
        foreach(var e in dead.effects.Where(e=>e.id=="AUPs").ToArray())NerubPlagueDeath(dead,e);
        foreach(var e in dead.effects.Where(e=>(string)e.config?["death_spawn"]=="nN04"&&e.id!="AUPs"))for(int i=0;i<(int)F(e.config,"death_spawn_count",F(e.config,"count",1));i++)QueueNerub(e.sourceTeam,dead.position+Vector2.right*i*.6f,F(e.config,"death_spawn_life"));
        foreach(string id in dead.abilities){var cfg=Abilities[id];if((string)cfg?["kind"]=="split"&&(string)cfg["summon"]=="nN04")for(int i=0;i<(int)F(cfg,"count");i++)QueueNerub(dead.team,dead.position+new Vector2(Mathf.Cos(i*Mathf.PI*2/F(cfg,"count")),Mathf.Sin(i*Mathf.PI*2/F(cfg,"count")))*.8f,F(cfg,"summon_life"));}
        foreach(var e in dead.effects){
            if(e.left<=0||(bool?)e.config?["aspect_poison"]!=true||F(e.config,"aspect_hops")>=2)continue;
            var next=RadiusUnits035(dead.position,NerubToxinRadius).Where(u=>FinalFighter(u)&&Valid(u,e.sourceTeam,e.config,false)
                &&(u.position-dead.position).sqrMagnitude<=NerubToxinRadius*NerubToxinRadius
                &&!u.effects.Any(s=>s.id==e.id&&s.left>0))
                .OrderBy(u=>(u.position-dead.position).sqrMagnitude).ThenBy(u=>u.id).FirstOrDefault();
            if(next==null)continue;
            var cfg=(JObject)e.config.DeepClone();
            cfg["duration"]=cfg["hero_duration"]=e.left;
            cfg["aspect_hops"]=F(cfg,"aspect_hops")+1;
            ApplyEffectData(next,cfg,e.sourceTeam);
            NerubTransfers++;
            string art=e.id==NerubSlowAttacks?"nerub-turquoise":"nerub-emerald";
            PulseAt(next.position,1.35f,Color.green,"Нейротоксин",.75f,art,next.id);
        }
    }
    void TickNerubQueen(float step){PruneNerubPlague();}
    public float PandaStagger(Unit u)=>u.pandaDebts.Sum(d=>d.amount);
    float PandaDefer(Unit u,float amount,int side,Unit killer){if(amount<=0||ElementalIllusion(u)||!PandaMelee.Contains(Lines[u.kind].unit))return amount;float deferred=Mathf.Min(amount*(TeamPandaren[u.team]&&Aspects[u.team]==0?.35f:.2f),Mathf.Max(0,u.maxHp*.7f-PandaStagger(u)));if(deferred<=0)return amount;var debt=u.pandaDebts.FirstOrDefault(d=>d.team==side&&d.left>=3.75f);if(debt!=null)debt.amount+=deferred;else u.pandaDebts.Add(new PandaDebt{amount=deferred,team=side,killer=killer});PandaDeferred+=deferred;return amount-deferred;}
    public float PandaPurify(Unit u,float cap){
        float before=PandaStagger(u),amount=Mathf.Min(cap,before*.25f);
        if(TeamPandaren[u.team]&&Aspects[u.team]==0)amount*=1.3f;
        return ReducePandaDebt(u,before,amount);
    }
    float ReducePandaDebt(Unit u,float before,float amount){
        amount=Mathf.Min(before,amount);
        float factor=Mathf.Max(0,1-amount/Mathf.Max(.001f,before));
        foreach(var debt in u.pandaDebts)debt.amount*=factor;
        PandaPurified+=amount;
        return amount;
    }
    void TickPandaDebt(Unit u,float dt){if(u.hp<=0||Invulnerable(u)||CorruptedAirborne(u))return;using(var snapshot035_2=SimulationBuffers035.Take(u.pandaDebts))foreach(var debt in snapshot035_2){float paid=Mathf.Min(debt.amount,debt.amount*dt/Mathf.Max(.001f,debt.left));debt.amount=Mathf.Max(0,debt.amount-paid);debt.left=Mathf.Max(0,debt.left-dt);if(debt.amount<=.001f)u.pandaDebts.Remove(debt);DamageUnit(u,paid,!SameSide(debt.team,u.team)?debt.team:-1,"magic",true,false,debt.killer!=null&&Units.Contains(debt.killer)?debt.killer:null,true,false,0,true,null,true,true);if(u.hp<=0){u.pandaDebts.Clear();PandaDebtDeaths++;return;}}}
    bool CastPanda(int side,Vector2 point,JToken cfg,Unit source=null,Hut building=null,Unit suggested=null,bool preview=false){
        string kind=(string)cfg["kind"];bool ally=kind=="panda_heal"||kind=="panda_fountain"||kind=="panda_gong";var targets=FinalTargets(side,point,cfg,ally,building!=null);
        if(kind=="panda_gong"&&F(cfg,"purify_debt")>0){
            float radius=F(cfg,"range"),cap=F(cfg,"purify_debt");
            var treated=targets.Where(u=>PandaStagger(u)>.01f&&((bool?)cfg["global"]==true||(u.position-point).sqrMagnitude<=radius*radius))
                .OrderByDescending(PandaStagger).ThenBy(u=>u.id).Take((int)F(cfg,"count")).ToArray();
            if(treated.Length==0)return false;
            if(preview)return true;
            foreach(var unit in treated){
                ReducePandaDebt(unit,PandaStagger(unit),cap);
                PulseAt(unit.position,1,Color.yellow,"Очищение",1,"final:APGo:effect");
            }
            PandaCasts++;
            return true;
        }
        if(kind=="panda_split"){if(source==null||source.hp>=source.maxHp*.6f||source.pandaSplit||PandaSplits.Count(row=>row.parent.team==side)>=2)return false;if(preview)return true;var spirits=new List<Unit>();for(int i=0;i<3;i++){string raw=new[]{"nP0E","nP0F","nP0G"}[i];int k=Array.FindIndex(Lines,l=>l.unit==raw);if(k<0)throw new InvalidOperationException("Missing Panda spirit "+raw);var spirit=Spawn(side,k,point+Vector2.down*(i-1)*1.8f);spirit.summoned=spirit.spellBorn=spirit.noBounty=true;spirit.summonLeft=13;spirit.onRoad=true;spirits.Add(spirit);}source.pandaSplit=true;source.strikeLeft=-1;source.pendingSpell=null;source.castLeft=-1;source.combatTarget=-1;ApplyEffectData(source,new JObject{["id"]="APPS",["name"]="Буря, земля и огонь",["kind"]="debuff",["duration"]=12.1f,["disable"]=true,["untargetable"]=true,["undispellable"]=true},side);PandaSplits.Add(new PandaSplit{parent=source,team=side,spirits=spirits.ToArray()});PandaSplitsCreated++;PulseAt(point,2,Color.yellow,"Буря, земля и огонь",1,"final:APL1:effect");
        }else {
            if(kind=="panda_heal"||kind=="panda_fountain")targets=targets.Where(u=>u.hp<u.maxHp||kind=="panda_heal"&&PandaStagger(u)>0).OrderBy(u=>(u.hp-PandaStagger(u))/u.maxHp).ToArray();
            if(kind=="panda_gong")targets=targets.Where(u=>!u.effects.Any(e=>e.left>0&&e.id=="APPG")).OrderByDescending(u=>u.position.x*(side==0?1:-1)).ToArray();
            if(targets.Length==0)return false;if(preview)return true;if(!ally&&targets.Contains(suggested))targets=new[]{suggested}.Concat(targets.Where(u=>u!=suggested)).ToArray();
            if(kind=="panda_heal"||kind=="panda_fountain"){foreach(var u in targets.Take((int)F(cfg,"count",1))){Heal(u,F(cfg,"power"));if(kind=="panda_heal")PandaPurify(u,F(cfg,"purify"));PulseAt(u.position,1,Color.green,"",1,"final:APM1:effect");}}
            else if(kind=="panda_gong"){foreach(var u in targets.Where(u=>Vector2.Distance(u.position,targets[0].position)<=F(cfg,"area")).Take((int)F(cfg,"count"))){ApplyEffectData(u,new JObject{["id"]="APPG",["name"]="Боевой гонг",["kind"]="buff",["duration"]=5,["haste"]=.2f,["stack_group"]="pandaren_gong"},side);PulseAt(u.position,1,Color.yellow,"Гонг",1,"final:APGo:effect");}}
            else if(kind=="panda_brew"){var shot=AddShot(side,source.kind,source.id,-1,point,targets[0].position,0,new Weapon{type="missile",attack="magic",speed=700f/30,arc=.2f,homing=false,missile="final:panda_keg"},0,3);shot.chaosSpell="panda_brew:"+(string)cfg["id"];shot.homing=false;}
            else if(kind=="panda_keg")PandaKegs.Add(new PandaKeg{id=nextId++,team=side,source=source,point=point,heading=(targets[0].position-point).normalized,config=(JObject)cfg.DeepClone()});
            else if(kind=="panda_stomp")PandaBlast(point,side,cfg,source);
            else if(kind=="panda_gust")PandaBlast(targets[0].position,side,cfg,source);
            else return false;
        }
        PandaCasts++;return true;
    }
    int PandaBlast(Vector2 point,int side,JToken cfg,Unit source=null){var targets=Units.Where(u=>Valid(u,side,cfg,false)&&Vector2.Distance(point,u.position)<=F(cfg,"area",200f/30)).OrderBy(u=>(u.position-point).sqrMagnitude).Take((int)F(cfg,"count",3)).ToArray();int count=0;foreach(var u in targets){bool hazed=u.effects.Any(e=>e.id=="APPH"&&e.left>0);DamageUnit(u,F(cfg,"power"),side,"magic",true,false,source);if(u.hp<=0)continue;string kind=(string)cfg["kind"];if(kind=="panda_brew"||kind=="panda_keg"){ApplyEffectData(u,new JObject{["id"]="APPH",["name"]="Хмель",["kind"]="debuff",["duration"]=4,["haste"]=-.15f,["stack_group"]="pandaren_haze"},side);if((bool?)cfg["ignite"]==true&&hazed)ApplyEffectData(u,new JObject{["id"]="APPI",["name"]="Горящий хмель",["kind"]="debuff",["duration"]=4,["dps"]=6,["stack_group"]="pandaren_ignite"},side);}else if(kind=="panda_stomp")u.stun=Mathf.Max(u.stun,F(cfg,"stun"));else if(kind=="panda_gust")ApplyEffectData(u,new JObject{["id"]="APPW",["name"]="Порыв ветра",["kind"]="debuff",["duration"]=3,["slow"]=.25f,["stack_group"]="pandaren_gust"},side);count++;}PandaBlasts++;
        string effect=(string)cfg["kind"]=="panda_tower"?"jade:"+(string)cfg["id"]:"jade:"+(string)cfg["kind"];
        PulseAt(point,F(cfg,"area",200f/30),Color.yellow,"",1,effect);return count;}
    bool ImpactFinalShot(Shot shot){if(!(shot.chaosSpell??"").StartsWith("panda_brew:",StringComparison.Ordinal))return false;PandaBlast(shot.end,shot.team,Abilities[shot.chaosSpell.Substring(11)],FindUnit(shot.sourceId));return true;}
    void PandaAfterWeapon(Unit source,Hut tower,Unit target){if(target==null||target.hp<=0||source!=null&&source.hp<=0||source==null&&(tower==null||tower.hp<=0))return;int side=source?.team??tower.team;if(SameSide(target.team,side))return;string raw=source!=null?Lines[source.kind].unit:Lines[tower.kind].building;
        if(source!=null&&new[]{"nP01","nP02"}.Contains(raw)&&!Flying(target)){source.pandaHits=(source.pandaHits+1)%4;if(source.pandaHits==0){DamageUnit(target,raw=="nP01"?25:45,side,"normal",false,false,source);ApplyEffectData(source,new JObject{["id"]="APPB",["name"]="Кулачный азарт",["kind"]="buff",["duration"]=3,["haste"]=.15f},side);PulseAt(target.position,1.1f,Color.yellow,"",.35f,"jade:combo",target.id);PandaCombos++;}}
        else if(raw is "nP03" or "nP04" or "pT01" or "pT02"){
            int last=source?.pandaFocus??tower.pandaFocus,hits=source?.pandaFocusHits??tower.pandaFocusHits;
            hits=last==target.id?hits+1:1;
            if(source!=null){
                source.pandaFocus=target.id;source.pandaFocusHits=hits;
                if(hits%3!=0)return;
                var line=Lines[source.kind];
                if(DamageUnit(target,line.damage*.4f,side,line.attack,false,false,source)>0)
                    PulseAt(target.position,.9f,new Color(1,.78f,.23f),"",.48f,PandaFocusFx,target.id,source);
            }else{
                tower.pandaFocus=target.id;tower.pandaFocusHits=hits;
                if(hits%4!=0)return;
                PandaBlast(target.position,side,new JObject{["id"]=raw=="pT01"?"APT1":"APT2",["kind"]="panda_tower",
                    ["targets"]="ground,air,enemy",["power"]=raw=="pT01"?35:60,["count"]=3,["area"]=5});
            }
            PandaFocusHits++;
        }
        else if(source!=null&&raw is "nP0B" or "nP0C"){
            bool storm=raw=="nP0C";
            if(target.mana>0&&target.spellResist<1){
                float burn=Mathf.Min(target.mana,storm?32:18);
                target.mana-=burn;
                DamageUnit(target,burn,side,"magic",true,false,source);
                PulseAt(target.position,1.0f,new Color(.25f,.85f,1f),"",.35f,"jade:focus",target.id);
            }
        }
        if(raw.StartsWith("nP0",StringComparison.Ordinal)&&TeamPandaren[side]&&Aspects[side]==1&&target.effects.Any(e=>e.id=="APPH"&&e.left>0)&&Elapsed>=target.pandaRevelryAfter){target.pandaRevelryAfter=Elapsed+2;PandaBlast(target.position,side,new JObject{["id"]="APKg",["kind"]="panda_revelry",["targets"]="ground,enemy",["power"]=12,["count"]=3,["area"]=5},source);}
    }
    static void ConfigurePandaSpirits(JObject catalog){
        var abilities=(JObject)catalog["abilities"];
        if(!(abilities["APL1"] is JObject split))return;
        void Spirit(string raw,string skill,string name,float cooldown,string text){
            var row=catalog["lines"].FirstOrDefault(line=>(string)line["unit"]==raw);
            if(row==null)return;
            var stats=row["stats"];
            stats["abilities"]=new JArray(Strings(stats["abilities"]).Append(skill).Distinct());
            stats["ability"]=skill;
            abilities[skill]=new JObject{["id"]=skill,["name"]=name,["kind"]="passive",
                ["cd"]=cooldown,["description"]=text,["card_description"]=true};
        }
        Spirit("nP0E","APSE","Разлом земли",5,
            "При попадании наносит 55 магического урона наземным врагам в радиусе 180 от цели и оглушает на 1,5 с. Перезарядка 5 с.");
        Spirit("nP0F","APSF","Искры очага",4,
            "Поджигает наземных врагов в радиусе 180 от цели на 3 с. Огонь наносит 20 магического урона в секунду. Перезарядка 4 с.");
        Spirit("nP0G","APSG","Шквальный разряд",5,
            "Молния бьёт цель и ещё до двух врагов в радиусе 300, включая летунов. Наносит 70 магического урона и замедляет движение на 25% на 3 с. Перезарядка 5 с.");
        abilities["APFI"]=new JObject{["id"]="APFI",["name"]="Искры очага",["kind"]="debuff",
            ["duration"]=3,["damage_type"]="magic",["dps"]=20,["description"]="Горение наносит 20 магического урона в секунду."};
        abilities["APGS"]=new JObject{["id"]="APGS",["name"]="Шквальный разряд",["kind"]="debuff",
            ["duration"]=3,["slow"]=.25f,["description"]="Скорость движения снижена на 25%."};
        string desc=(string)split["description"];
        foreach(var (skill,element) in new[]{("APSE","Дух земли"),("APSF","Дух огня"),("APSG","Дух бури")})
            if(abilities[skill]!=null)desc+="\n\n"+element+" · "+(string)abilities[skill]["name"]+". "+(string)abilities[skill]["description"];
        split["description"]=desc;
    }

    void PandaSpiritHit(Unit spirit,Unit target){
        string id=Lines[spirit.kind].unit switch {"nP0E"=>"APSE","nP0F"=>"APSF","nP0G"=>"APSG",_=>null};
        if(id==null||spirit.hp<=0||!spirit.abilities.Contains(id)||Silenced(spirit)||Disabled(spirit)||
            spirit.spellTimers.TryGetValue(id,out var left)&&left>0)return;
        bool storm=id=="APSG",earth=id=="APSE";
        float radius=storm?10:6;
        var center=target.position;
        var victims=Units.Where(v=>!SameSide(spirit.team,v.team)&&FinalFighter(v)&&v.spellResist<1&&
            !CorruptedAirborne(v)&&(storm||!Flying(v))&&NightCanDetect(spirit.team,v)&&
            (v.position-center).sqrMagnitude<=radius*radius)
            .OrderBy(v=>v==target?-1:(v.position-center).sqrMagnitude).ThenBy(v=>v.id)
            .Take(storm?3:int.MaxValue).ToArray();
        if(victims.Length==0)return;
        spirit.spellTimers[id]=F(Abilities[id],"cd");
        foreach(var enemy in victims){
            if(enemy.hp<=0)continue;
            if(earth){
                DamageUnit(enemy,55,spirit.team,"magic",true,false,spirit);
                if(enemy.hp>0)enemy.stun=Mathf.Max(enemy.stun,1.5f);
            }else if(storm){
                DamageUnit(enemy,70,spirit.team,"magic",true,false,spirit);
                if(enemy.hp>0)ApplyEffect(enemy,"APGS",spirit.team);
                PulseAt(enemy.position,1.6f,Color.cyan,"",.55f,"jade:panda_gust",enemy.id);
            }else ApplyEffect(enemy,"APFI",spirit.team);
        }
        if(!storm)PulseAt(center,radius,earth?Color.yellow:new Color(1,.34f,.06f),
            (string)Abilities[id]["name"],.7f,earth?"jade:panda_stomp":"jade:panda_brew");
    }

    void TickPandaWyrm(Unit unit){
        string raw=Lines[unit.kind].unit;
        if(raw is not ("nP0B" or "nP0C")||Silenced(unit)||Disabled(unit)||unit.stun>0)return;
        bool storm=raw=="nP0C";
        string skill=storm?"APW2":"APW1";
        if(unit.spellTimers.TryGetValue(skill,out float wait)&&wait>0)return;
        float radius=storm?16.6f:15f;
        var allies=Units.Where(v=>v!=unit&&SameSide(v.team,unit.team)&&v.hp>0&&!Invulnerable(v)&&v.maxMana>0&&v.mana<v.maxMana&&(v.position-unit.position).sqrMagnitude<=radius*radius)
            .OrderBy(v=>v.mana/v.maxMana).ThenBy(v=>v.id).Take(storm?2:1).ToArray();
        if(allies.Length==0)return;
        unit.spellTimers[skill]=storm?7f:8f;
        foreach(var ally in allies){
            ally.mana=Mathf.Min(ally.maxMana,ally.mana+(storm?50f:30f));
            if(storm)ApplyEffectData(ally,new JObject{["id"]="APW2",["name"]="Небесный вихрь ци",["kind"]="buff",["duration"]=4,["haste"]=.20f},unit.team);
            PulseAt(ally.position,1.2f,new Color(.35f,.9f,1f),storm?"Вихрь ци":"Поток ци",.5f,"jade:focus",ally.id);
        }
    }
    void PandaAfterDamage(Unit unit,float amount){if(unit.hp<=0||Lines[unit.kind].unit!="nP0A"||amount<unit.maxHp*.12f||Elapsed<unit.pandaGuardAfter)return;unit.pandaGuardAfter=Elapsed+12;ApplyEffectData(unit,new JObject{["id"]="APPD",["name"]="Непоколебимость",["kind"]="buff",["duration"]=3,["incoming"]=-.15f},unit.team);}
    void TickFinal(float dt){
        using(var snapshot035_3=SimulationBuffers035.Take(PandaSplits))foreach(var row in snapshot035_3){row.left-=dt;var alive=row.spirits.Where(u=>u.hp>0).ToArray();if(row.parent.hp>0&&row.parent.team==row.team&&row.left>0&&alive.Length>0)continue;PandaSplits.Remove(row);row.parent.pandaSplit=false;row.parent.effects.RemoveAll(e=>e.id=="APPS");if(row.parent.hp>0&&alive.Length==0)DamageUnit(row.parent,row.parent.hp,EnemySide(row.team),"magic",true,false,null,true,false,0,true,null,true,true);foreach(var spirit in alive){spirit.noBounty=spirit.noCorpse=true;DamageUnit(spirit,spirit.hp,-1,"magic",true,false,null,true,false,0,true,null,true,true);}}
        using(var snapshot035_4=SimulationBuffers035.Take(PandaKegs))foreach(var keg in snapshot035_4){float step=Mathf.Min(dt,keg.left);keg.left-=dt;float distance=30*step,nearest=float.PositiveInfinity;Unit victim=null;foreach(var u in Units)if(Valid(u,keg.team,keg.config,false)){var offset=u.position-keg.point;float along=Vector2.Dot(offset,keg.heading),radius=F(Lines[u.kind].stats,"collision")+.8f;if(along>=-radius&&along<=distance+radius&&(offset-keg.heading*along).sqrMagnitude<=radius*radius&&along<nearest){nearest=along;victim=u;}}keg.point+=keg.heading*(victim!=null?Mathf.Clamp(nearest,0,distance):distance);if(victim!=null){PandaBlast(victim.position,keg.team,keg.config,keg.source!=null&&keg.source.hp>0?keg.source:null);PandaKegs.Remove(keg);}else if(keg.left<=0)PandaKegs.Remove(keg);}
        using(var snapshot035_5=SimulationBuffers035.Take(Units))foreach(var u in snapshot035_5)if(u.hp>0){ApplyUltimate(u);TickPandaDebt(u,dt);TickPandaWyrm(u);}
        FlushFinalBirths();
    }
    void TickFinalBuilding(Hut hut){foreach(string id in Lines[hut.kind].abilities){var cfg=Abilities[id];string kind=(string)cfg?["kind"];if(!hut.AutoCastEnabled(id)||!FinalActive.Contains(kind)&&!NerubNets.Contains(id)||hut.mana<F(cfg,"mana")||hut.spellTimers.TryGetValue(id,out float wait)&&wait>0)continue;bool ok=NerubNets.Contains(id)?CastNerubNetAt(hut.team,hut.position,cfg):kind.StartsWith("nerub_",StringComparison.Ordinal)?CastNerub(hut.team,hut.position,cfg,null,hut):CastPanda(hut.team,hut.position,cfg,null,hut);if(ok){hut.mana-=F(cfg,"mana");hut.spellTimers[id]=BuildingCooldown(hut,F(cfg,"cd"));SpellsCast++;}else hut.spellTimers[id]=.25f;}
        if(Lines[hut.kind].building=="h076"&&(!hut.spellTimers.TryGetValue("A0D9",out float left)||left<=0))hut.spellTimers["A0D9"]=ElvenAutoFire(hut.id,hut.kind,hut.team,hut.position,Abilities["A0D9"])?F(Abilities["A0D9"],"cd"):.1f;
    }
}
}
