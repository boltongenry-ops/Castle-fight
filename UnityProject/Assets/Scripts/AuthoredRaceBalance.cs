using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CastleFight {
internal static class AuthoredRaceBalance {
    static readonly Dictionary<string,int> Gold=new Dictionary<string,int>{
        ["c001"]=125,["c004"]=225,["c014"]=230,["c005"]=255,["c015"]=300,["c006"]=280,["c016"]=320,
        ["c007"]=475,["c008"]=150,["c012"]=225,["c009"]=300,["c00B"]=350,["c01B"]=360,["c00A"]=470,
        ["pH01"]=205,["pS01"]=270,["pW01"]=280,["pL01"]=315,["pG01"]=300,
        ["pB06"]=100,["pB31"]=125,["pB32"]=145,["pB04"]=270,["pB05"]=215,["pB12"]=145,["pB13"]=375,["pB09"]=585,
        ["bH00"]=115,["bH01"]=150,["bH02"]=385,["bH03"]=165,["bH05"]=145,["bH07"]=240,["bH08"]=210,["bH09"]=260,["bH11"]=245,["bH15"]=270,["bH16"]=275,["bH17"]=600
    };
    static readonly Dictionary<string,int> Wood=new Dictionary<string,int>{
        ["c00A"]=250,["c009"]=420,["c00B"]=450,["c01B"]=1000,["pG01"]=420,["pB09"]=1050,["bH15"]=375,["bH16"]=450,["bH17"]=1200
    };
    static readonly (string building,int hp,int impact,float cooldown,int fragment,int finale,string description)[] HandSiege={
        ("bH11",320,74,3.5f,14,0,"Обычные осколки наносят по 14 осадного урона в зоне попадания."),
        ("bH12",450,86,3.25f,16,0,"Ядовитые осколки наносят по 16 колющего урона и отравляют живые цели на 3 с по 7 урона в секунду."),
        ("bH13",460,98,3.5f,24,18,"Огненные осколки наносят по 24 магического урона. Последний удар наносит 42."),
        ("bH14",430,90,3.3f,17,0,"Проклятые осколки наносят по 17 урона хаосом и снижают урон обычного оружия на 20%. При прямом попадании цель получает все три удара, даже если вышла из зоны.")
    };

    static void ApplyHandSiege(JObject[] lines,JObject abilities){
        foreach(var profile in HandSiege){
            var line=lines.FirstOrDefault(row=>(string)row["building"]==profile.building);
            if(line==null)continue;
            var stats=line["stats"];
            var weapon=stats["weapons"][0];
            var ability=abilities["BH"+profile.building.Substring(2)];
            bool legion=(bool?)ability["legion_siege"]==true;
            stats["hp"]=profile.hp+(legion?(profile.building=="bH11"?190:210):0);
            stats["damage"]=weapon["damage"]=profile.impact;
            stats["cooldown"]=weapon["cooldown"]=profile.cooldown;
            ability["fragment_damage"]=profile.fragment;
            ability["fragment_finale"]=profile.finale;
            ability["fragment_first_tick"]=0;
            ability["description"]=(legion?$"Удар наносит {profile.impact} осадного урона. ":$"Прямое попадание ядра наносит {profile.impact} осадного урона. ") +
                "По наземным бойцам в радиусе 180 проходят три удара: при попадании, через 1 и через 2 с. "+profile.description;
        }
    }

    static void ApplyHandRoster(JObject[] rows,JObject abilities){
        foreach(var row in rows){
            string raw=(string)row["unit"];
            if(raw=="bU02"){
                var stats=row["stats"];stats["hp"]=1450;stats["armor"]=11;
                stats["damage"]=stats["weapons"][0]["damage"]=130;
                stats["abilities"]=new JArray("BH01","BH02","BHBz","A0AH");
            }else if(raw=="bU08"){
                var stats=row["stats"];stats["hp"]=950;stats["armor"]=9;
                stats["damage"]=stats["weapons"][0]["damage"]=95;
            }else if(raw is "bU09" or "bU10"){
                row["stats"]["range"]=20;
                foreach(var weapon in row["stats"]["weapons"])weapon["range"]=20;
            }
        }
        if(abilities["BH02"] is JObject bash){
            bash["cd"]=7;bash["power"]=90;bash["count"]=4;
            bash["description"]="Раз в 7 с удар щитом наносит 90 физического урона максимум четырём наземным врагам перед маршалом в радиусе 150. Сохраняет блок ветерана, Берсерк и 70% сопротивления магии.";
        }
        if(abilities["BH17"] is JObject judgment){
            judgment["cd"]=24;judgment["power"]=180;judgment["count"]=8;
            judgment["area"]=8;judgment["duration"]=8;
        }
    }

    static JObject ApplyBuildingReach(JObject catalog){
        var abilities=catalog["abilities"];
        ApplyAuthoredMissileArt(catalog);
        void Describe(string id,string text){
            if(abilities?[id] is JObject skill){skill["global"]=true;skill["description"]=text;}
        }
        Describe("CT06","Каждые 2 с лечит до пяти раненых союзных бойцов по всей карте на 8 HP. Несколько обозов не лечат одного бойца в один такт. Здания и замок не лечит."+
            (F(abilities?["CT06"],"reserve_duration")>0?" Раз в 16 с даёт запасной натиск трём всадникам по всей карте на 48 с. Натиск расходуется после первого обычного и его 6-секундной перезарядки.":""));
        Describe("CT15","За 45 маны создаёт пески под видимым наземным врагом по всей карте. Радиус поля 180, длительность 6 с: движение −25%, атака −10%. Легендарный тотем замедляет движение на 40% и наносит 24 магического урона/с до восьми врагам. Поля не складываются; летающие и магически невосприимчивые защищены. Перезарядка 12 с.");
        if(abilities?["APGo"] is JObject gong){
            Describe("APGo",F(gong,"purify_debt")>0?
                "За 20 маны снимает до 75 ед. отложенного урона у пяти пандаренов с наибольшим отложенным уроном по всей карте. Без подходящей цели не расходует ману. Перезарядка 8 с.":
                "За 20 маны ускоряет атаки до шести союзных бойцов у переднего края по всей карте на 20% на 5 с. Радиус группы 450. Эффекты гонгов не складываются. Восстанавливает 1 ману/с.");
        }
        if(abilities?["APPo"] is JObject fountain)fountain["global"]=true;
        if(abilities?["APKg"] is JObject keg){
            keg["global"]=true;
            if(!((string)keg["description"]??"").Contains("по всей карте"))
                keg["description"]="Выбирает цель по всей карте. "+(string)keg["description"];
        }
        Describe("BH16","Раз в 5 с восстанавливает по 75 HP трём наиболее раненым союзным бойцам по всей карте. Строителей, здания и замок не лечит.");
        if(abilities?["BH15"] is JObject knell)knell["global"]=true;
        if(abilities?["BH15"] is JObject reserve&&F(reserve,"reserve_duration")>0)
            Describe("BH15","Находит бой союзной пехоты по всей карте. Если поблизости хотя бы два наземных врага, на 14 с вызывает " +
                ((bool?)abilities["BH11"]?["legion_siege"]==true?"легионера и двух рыцарей.":"щитоносца и двух пикинёров.") +
                " Без пехоты защищает сам набат. Перезарядка 26 с общая для всех набатов одного игрока.");
        if(abilities?["BH17"] is JObject judgment){
            Describe("BH17",$"По всей карте выбирает плотную группу видимых врагов. Раз в {F(judgment,"cd",30)} с наносит до {F(judgment,"count",5)} бойцам по {F(judgment,"power",100)} магического урона в радиусе {F(judgment,"area",6)*30}. Снижает получаемое лечение вдвое на {F(judgment,"duration",6)} с. Не действует на магически невосприимчивых.");
            if(abilities["BHJu"] is JObject wound)wound["description"]=$"Получаемое лечение снижено на 50% на {F(judgment,"duration",6)} с.";
        }
        return catalog;
    }
    static void ApplyAuthoredMissileArt(JObject catalog){
        foreach(var row in catalog["lines"]){
            string path=(string)row["unit"] switch{
                "cU05" or "cU15" or "pU05" or "pU18" or "nN09" or "nN0A"=>@"Abilities\Weapons\WitchDoctorMissile\WitchDoctorMissile.mdl",
                "cU06" or "cU16"=>@"Abilities\Weapons\FarseerMissile\FarseerMissile.mdl",
                "nP05" or "nP06" or "nP0F"=>@"Abilities\Spells\Other\AcidBomb\BottleMissile.mdl",
                "nN07" or "nN08"=>@"Abilities\Weapons\PoisonArrow\PoisonArrowMissile.mdl",
                "nN0E"=>@"Abilities\Weapons\ChimaeraAcidMissile\ChimaeraAcidMissile.mdl",
                _=>null
            };
            if(path==null)continue;
            foreach(var weapon in row["stats"]["weapons"]??new JArray())
                if((string)weapon["weapon_type"]!="normal")weapon["missile"]=path;
        }
    }
    static float F(JToken value,string name,float fallback=0)=>HumanMatch.F(value,name,fallback);

    static void ApplyCentaurRevision(JObject[] rows,JObject abilities){
        if(abilities["CT03"]==null)return;
        const string seniorHarpoon=HumanMatch.CentaurSeniorHarpoon, seniorNet=HumanMatch.CentaurSeniorNet;
        var harpoon=(JObject)abilities["CT03"].DeepClone();
        harpoon["id"]=seniorHarpoon;
        harpoon["name"]="Усиленный гарпун";
        harpoon["cd"]=6.5;
        harpoon["description"]="Попадание по летуну приковывает его к земле на 4,5 с (героя — на 2,25 с). Перезарядка 6,5 с. Не действует на магически невосприимчивых и защищённых от заклинаний.";
        abilities[seniorHarpoon]=harpoon;
        var net=(JObject)abilities["CT12"].DeepClone();
        net["id"]=seniorNet;
        net["name"]="Усиленный гарпун";
        net["duration"]=4.5;
        net["hero_duration"]=2.25;
        net["stack_group"]="CT12";
        abilities[seniorNet]=net;

        foreach(var row in rows){
            string raw=(string)row["unit"];
            if(raw=="cU14"){
                foreach(var ability in row["stats"]["abilities"].ToArray())
                    if((string)ability=="CT03")ability.Replace(new JValue(seniorHarpoon));
            }
            if(raw is "cU06" or "cU16"){
                var stats=row["stats"];
                stats["damage"]=stats["weapons"][0]["damage"]=raw=="cU06"?44:88;
            }
            if((string)row["building"]=="c018"){
                foreach(var stats in new[]{row["stats"],row["buildingStats"]}){
                    stats["range"]=26;
                    foreach(var weapon in stats["weapons"])weapon["range"]=26;
                }
            }
        }

        abilities["CT24"]["senior_range"]=18;
        abilities["CT24"]["description"]="За 30 маны лечит до четырёх самых раненых союзников на 35 HP в радиусе 450. Хранительница ритма лечит на 70 HP в радиусе 540. Перезарядка 8 с.";
        abilities["CT15"]["description"]="За 45 маны создаёт пески в радиусе 180 под видимым наземным врагом на расстоянии до 900. Поле держится 6 с и снижает скорость движения на 25%, атаки — на 10%. Легендарный тотем снижает скорость движения на 40% и наносит 24 магического урона/с до восьми врагам. Поля не складываются. Перезарядка 12 с.";
        foreach(string id in new[]{"CT16","CT17"}){
            var sand=abilities[id];
            sand["haste"]=-.10;
            sand["description"]="Скорость движения −"+(id=="CT16"?"25":"40")+"%, скорость атаки −10%.";
        }
    }

    static void ApplyPepeRevision(JObject catalog,JObject[] rows){
        void Change(JObject row,string[] skills,float hp=0,float damage=0,float reach=0,float cooldown=0){
            var stats=(JObject)row["stats"];
            stats["abilities"]=new JArray(skills);
            stats["ability"]=skills[0];
            var weapon=stats["weapons"][0];
            if(hp>0)stats["hp"]=hp;
            if(damage>0)stats["damage"]=weapon["damage"]=damage;
            if(reach>0)stats["range"]=weapon["range"]=reach;
            if(cooldown>0)stats["cooldown"]=weapon["cooldown"]=cooldown;
        }
        foreach(var row in rows)switch((string)row["unit"]){
            case "pU01": Change(row,new[]{"PWet"});break;
            case "pU12": Change(row,new[]{"PWet","PSpk"});break;
            case "pU02": Change(row,new[]{"PAim"},damage:36,reach:16.5f);break;
            case "pU14": Change(row,new[]{"PAim","PWng"},damage:60,reach:17.5f);break;
            case "pU03": Change(row,new[]{"PCrk"});row["unitName"]="Болотная катапульта";break;
            case "pU15": Change(row,new[]{"PCrk","PStn"},hp:470);row["unitName"]="Тяжёлая катапульта";break;
            case "pU04": Change(row,new[]{"PVnm"});break;
            case "pU17": Change(row,new[]{"PVn2"});break;
            case "pU05": Change(row,new[]{"PInf"},hp:360);break;
            case "pU18": Change(row,new[]{"PIn2","PRin"},hp:525,damage:46);break;
            case "pU06": Change(row,new[]{"PRge",PepeRules.DeathSlime},hp:190);break;
            case "pU13": Change(row,new[]{"PRoa","PKng","PRes","PSto"},hp:1550,damage:130,cooldown:1.65f);break;
        }
        foreach(var row in rows)switch((string)row["building"]){
            case "pB07": row["abilities"]=new JArray("PCry");break;
            case "pB16": row["abilities"]=new JArray("PCr2");break;
            case "pB10":
                foreach(var weapon in row["buildingStats"]["weapons"])
                    if((bool?)weapon["can_air"]==true)weapon["cooldown"]=.6f;
                break;
        }
        var abilities=catalog["abilities"];
        abilities["PWet"]["description"]="Снижает урон от прямых колющих атак на 20%. С аспектом «Панцирь» снижение достигает 40%.";
        // Taking damage triggers this passive. The generic buff autocaster treats zero-range buffs as self-casts.
        abilities["PRge"]["kind"]="marker";
        abilities[PepeRules.DeathSlime]=new JObject{
            ["id"]=PepeRules.DeathSlime,["code"]=PepeRules.DeathSlime,["kind"]="marker",["name"]="Болотная слизь",
            ["card_description"]=true,["area"]=6,["slow"]=.20,["haste"]=-.20,["duration"]=5,
            ["description"]="При гибели покрывает наземных врагов в радиусе 180 слизью. На 5 с снижает скорость движения и атаки на 20%. Новое попадание обновляет длительность."
        };
        foreach(var id in new[]{"PCry","PCr2"}){
            var cry=abilities[id];
            bool advanced=id=="PCr2";
            cry["global"]=true;
            cry["haste"]=.30f;
            cry["duration"]=8;
            cry["count"]=advanced?5:3;
            cry["description"]=(advanced?"До пяти":"До трёх")+" союзных бойцов в бою по всей карте атакуют на 30% быстрее 8 с. Эффект не складывается.";
        }
        var lily=abilities["PLil"];
        lily["global"]=true;
        lily["description"]="По всей карте снижает скорость движения до шести наземных врагов на 35%, а скорость атаки на 20% на 5 с. Нужны хотя бы две цели.";
        foreach(var id in new[]{"PLDb","PLD2"}){
            var slow=abilities[id];
            float movement=id=="PLD2"?.40f:.35f;
            slow["slow"]=slow["stack_strength"]=movement;
            slow["haste"]=-.20f;
            slow["duration"]=5;
            slow["description"]=id=="PLD2"?"Скорость движения −40%, скорость атаки −20%.":"Скорость движения −35%, скорость атаки −20%.";
        }
        if((string)catalog["race"]=="Pepe Brotherhood"&&catalog["aspects"] is JArray aspects)
            ApplyPepeAspects(aspects);
    }

    internal static void ApplyPepeAspects(JArray aspects){
        foreach(var aspect in aspects){
            string description=(string)aspect["id"] switch{
                "pepe_shell"=>"Усиливает «Мокрый панцирь». Снижение урона от прямых колющих атак растёт с 20% до 40%.",
                "pepe_ambush"=>"Кувшинка замедляет движение на 40%, а Боевой клич действует 9 с.",
                _=>null
            };
            if(description==null)continue;
            aspect["description"]=description;
        }
    }

    internal static JObject Apply(JObject original,bool revisePepe=true,bool pepeOnly=false){
        bool pepe=revisePepe&&original["abilities"]?["PWet"]!=null;
        if(pepeOnly&&!pepe)return ApplyBuildingReach((JObject)original.DeepClone());
        if(!((JArray)original["lines"]).Any(row=>Gold.ContainsKey((string)row["building"]??"")))return ApplyBuildingReach((JObject)original.DeepClone());
        var catalog=(JObject)original.DeepClone();
        var lines=((JArray)catalog["lines"]).OfType<JObject>().ToArray();
        bool Revised(string id)=>!pepeOnly||id.StartsWith("pB",StringComparison.Ordinal);
        var costs=new Dictionary<string,int>();
        var parents=new Dictionary<string,string>();
        foreach(var row in lines){
            string id=(string)row["building"];
            int old=(int?)row["cost"]??0;
            if(Revised(id)&&Gold.TryGetValue(id,out int gold)&&old>0){
                if(pepe)gold=id switch{"pB04"=>245,"pB05"=>195,"pB06"=>90,_=>gold};
                row["cost"]=gold;
                row["woodReward"]=Mathf.RoundToInt(((int?)row["woodReward"]??0)*gold/(float)old);
            }
            if(Revised(id)&&Wood.TryGetValue(id,out int wood))row["woodCost"]=pepe&&id=="pB09"?850:wood;
            costs[id]=(int)row["cost"];
            foreach(var upgrade in HumanMatch.Strings(row["upgrades"]))parents.TryAdd(upgrade,id);
        }
        foreach(var row in lines){
            if(string.IsNullOrEmpty((string)row["unit"]))continue;
            string id=(string)row["building"];
            int invested=0;bool changed=false;
            for(int link=0;link<lines.Length&&costs.TryGetValue(id,out int cost);link++){
                invested+=cost;changed|=Revised(id)&&Gold.ContainsKey(id);
                if(!parents.TryGetValue(id,out id))break;
            }
            if(changed)row["seconds"]=15+invested/20f;
        }

        var abilities=(JObject)catalog["abilities"];
        if(pepe)ApplyPepeRevision(catalog,lines);
        if(pepeOnly)return ApplyBuildingReach(catalog);
        ApplyHandSiege(lines,abilities);
        ApplyHandRoster(lines,abilities);
        ApplyCentaurRevision(lines,abilities);
        if(abilities?["CT06"] is JObject supply){
            supply["reserve_duration"]=48;supply["cd"]=16;
            supply["description"]="Лечит до пяти союзников в своей зоне на 8 HP каждые 2 с. Раз в 16 с даёт запасной натиск трём всадникам в радиусе 720. Запас действует 48 с. Он расходуется на удар после первого обычного натиска и его 6-секундной перезарядки.";
        }
        if(abilities?["APGo"] is JObject gong){
            gong["purify_debt"]=75;gong["count"]=5;gong["cd"]=8;
            gong["description"]="За 20 маны снимает до 75 ед. отложенного урона у пяти ближайших пандаренов с отложенным уроном в радиусе 900. Срабатывает только при наличии подходящей цели. Перезарядка 8 с.";
            gong["range"]=30;
        }
        if(abilities?["PBll"] is JObject bell){
            bell["break_slow"]=.25f;bell["power"]=145;bell["count"]=4;
            bell["description"]="Даёт до четырёх щитов по 145 HP бойцам в бою по всей карте на 6 с. Если враг разбивает щит, ударная волна замедляет до трёх врагов рядом на 25% на 2,5 с. Нужны хотя бы два союзника без щита.";
        }
        if(abilities?["BH15"] is JObject knell){
            knell["reserve_duration"]=14;knell["cd"]=26;knell["range"]=25;
            knell["description"]="Когда в радиусе 750 собираются минимум два наземных врага, набат вызывает щитоносца и двух пикинёров на 14 с. Перезарядка 26 с общая для всех набатов стороны.";
        }
        return ApplyBuildingReach(catalog);
    }
}
}
