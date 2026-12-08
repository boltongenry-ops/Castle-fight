using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CastleFight {
public static class BlackHand {
    public static int Ammo(string id)=>id=="bU12"?1:id=="bU13"?2:id=="bU14"?3:0;
    public static UnityEngine.Color StoneColor(int ammo)=>ammo==1?UnityEngine.Color.green:ammo==2?new UnityEngine.Color(1,.42f,.08f):ammo==3?new UnityEngine.Color(.72f,.24f,.88f):UnityEngine.Color.gray;
    internal static bool IsStatus(string id)=>id=="BHW1"||id=="BHW2"||id=="BHPs"||id=="BHCr"||
        id=="BHTx"||id=="BHJu"||id=="BHSl"||id=="BHKn"||id=="BHAs"||id=="BHA2"||id=="BHAr";
    public const int Race = 17;
    internal const string LegionLore="Легионеры и капитаны держат строй, лучники простреливают ряды, рыцари вскрывают передовую, пепельные гидры господствуют в небе, а клирики поддерживают раненых. Кузня выпускает осадного голема. Её можно развить по одной из трёх печатей: яд, огонь или проклятие.";
    // The prototype shares the human bootstrap art on both platforms.
    static readonly int[] art = {0,11,14,1,12,0,11,4,15,5,5,2,2,13,13,6,4,10,8,9};
    public static int ArtRow(int row) => art[row];

    public static JObject Catalog(string human,bool legion=false) {
        var data = JObject.Parse(human);
        var templates = (JArray)data["lines"];
        var lines = new JArray();
        data["race"] = "Black Hand";
        data["aspects"] = new JArray(
            new JObject {["id"]="blackhand_iron",["title"]="Железный устав",["tag"]="Стойкость",
                ["description"]="Один раз за жизнь при падении здоровья ниже 50% боец получает на 5 секунд 20% снижения урона от обычных атак."},
            new JObject {["id"]="blackhand_siege",["title"]="Осадная доктрина",["tag"]="Осада",
                ["description"]="Бойцы наносят на 15% больше урона обычными атаками по зданиям и замку. Радиус шрапнели всех камнемётов увеличивается со 180 до 210."});
        data["lines"] = lines;
        void Troop(string building,string fighter,int gold,string key,string skill,string description,params int[] upgrades) {
            int row = lines.Count;
            var line = (JObject)templates[ArtRow(row)].DeepClone();
            var stats = line["stats"];
            line["building"] = "bH"+row.ToString("00");
            line["unit"] = "bU"+row.ToString("00");
            line["category"] = "producer";
            line["name"] = building;
            line["unitName"] = fighter;
            line["cost"] = line["woodReward"] = gold;
            line["woodCost"] = line["slots"] = 0;
            line["base"] = key.Length != 0;
            line["hotkey"] = key;
            line["upgrades"] = new JArray(upgrades.Select(x=>"bH"+x.ToString("00")));
            line["abilities"] = new JArray();
            line["buildingStats"]["abilities"] = new JArray();
            line["buildingStats"]["weapons"] = new JArray();
            string id = "BH"+row.ToString("00");
            data["abilities"][id] = new JObject {["id"]=id,["name"]=skill,["kind"]="passive",["description"]=description,
                ["icon"]=row>=11?"ReplaceableTextures\\CommandButtons\\BTNHumanMissileUpThree.blp":"ReplaceableTextures\\CommandButtons\\BTNBlacksmith.blp"};
            stats["abilities"] = new JArray(id);
            stats["ability"] = id;
            line.Remove("production");
            line["seconds"]=15+gold/20f;
            if(row==7||row==8||row==9||row==10){
                data["abilities"][id]["cd"]=row==7?10:row==8?8:12;
                if(row>=9){
                    data["abilities"][id]["mana"]=row==9?35:45;
                    data["abilities"][id]["kind"]="blackhand_tithe";
                    data["abilities"][id]["animation"]="Attack";
                    data["abilities"][id]["cast_pause"]=.4f;
                }
            }
            lines.Add(line);
        }
        Troop("Караульный двор","Щитоносец",100,"Q","Щит караула","При каждом обычном ударе ближнего боя с вероятностью 15% полностью блокирует его урон.",1);
        Troop("Двор ветеранов","Ветеран",120,"","Щит ветерана","Блокирует 55% одного удара ближнего боя раз в 7 с.",2);
        Troop("Двор маршала","Чёрный маршал",220,"","Удар щитом","Сохраняет блок ветерана. Раз в 8 с бьёт до трёх бойцов перед собой на 65.");
        Troop("Арбалетная галерея","Стрелок",145,"W","Сквозной болт","Каждый четвёртый болт пробивает строй на 40% урона.",4);
        Troop("Тяжёлая галерея","Тяжёлый арбалетчик",145,"","Тяжёлый болт","Каждый третий болт пробивает строй на 65% урона.");
        Troop("Двор пик","Пикинёр",125,"E","Зазубренная пика","Первый удар +25 раз в 8 с. Шанс 25% вызвать кровотечение на 5 с по 9 урона.",6);
        Troop("Двор алебард","Чёрный алебардщик",135,"","Кровавая алебарда","Первый удар +40 раз в 7 с. Шанс 35% вызвать кровотечение на 5 с по 14 урона.");
        Troop("Дом палача","Палач",185,"R","Казнь","Раз в 10 с добивает при остатке до 15% здоровья и до 120 HP.",8);
        Troop("Эшафот","Старший палач",175,"","Высшая мера","Раз в 8 с добивает при остатке до 20% здоровья и до 200 HP.");
        Troop("Часовня скорби","Чернокнижник",230,"A","Железная десятина","65 магического урона и по 30 за следующие четыре атаки за 6 с.",10);
        Troop("Часовня инквизиции","Инквизитор",170,"","Железная десятина","90 магического урона и по 45 за следующие пять атак за 7 с.");
        Troop("Осадный двор","Камнемёт",225,"S","Раздробление","55 ядром и три тика осколками по 10 осадного урона.",12,13,14);
        Troop("Ядовитая мастерская","Ядовитый камнемёт",155,"","Ядовитая шрапнель","12 колющего урона в секунду и яд на 3 с по 7.");
        Troop("Огненная мастерская","Огненный камнемёт",155,"","Огненная шрапнель","24 магического урона каждую секунду и ещё 18 на третьем тике.");
        Troop("Проклятая мастерская","Проклятый камнемёт",155,"","Проклятая шрапнель","Три секунды наносит по 12 урона хаосом в зоне попадания. При прямом попадании цель получает все три тика даже при выходе из зоны. Ослабляет обычные атаки на 20% на 3 с.");
        for(int i=0;i<lines.Count;i++){
            var s=lines[i]["stats"]; var w=s["weapons"][0];
            if(i==3||i==4){
                foreach(var bolt in s["weapons"]){bolt["weapon_type"]="missile";bolt["missile_speed"]=42;bolt["missile_homing"]=true;bolt["missile"]="Abilities\\Weapons\\Arrow\\ArrowMissile.mdl";}
                if(i==4){
                    var ground=s["weapons"][1];
                    ground["can_ground"]=true;
                    ground["targets"]="debris,ground,item,structure,ward";
                }
            }
            if(i==6)s["range"]=w["range"]=4.5;
            if(i==10){s["hp"]=430;s["damage"]=w["damage"]=42;s["armor"]=3;}
            if(i>=12)s["hp"]=390;
            if(i==2){lines[i]["woodCost"]=250;lines[i]["slots"]=1;}
            if(i==9||i==10){s["max_mana"]=120;s["start_mana"]=80;s["mana_regen"]=2;}
            if(i>=11){var stone=templates[2]["stats"]["weapons"][0].DeepClone();stone["damage"]=55;stone["cooldown"]=3.5;stone["splash"]=new JObject();s["weapons"]=new JArray(stone);s["damage"]=55;s["cooldown"]=3.5;}
        }
        data["abilities"]["BHBz"]=new JObject{["id"]="BHBz",["kind"]="passive",["name"]="Берсерк",["description"]="При здоровье ниже 30% скорость атаки повышена на 40%. При первом падении ниже порога маршал на 5 с получает защиту от физических атак."};
        ((JArray)lines[2]["stats"]["abilities"]).Add("BHBz");
        data["abilities"]["BHBr"]=new JObject{["id"]="BHBr",["kind"]="passive",["name"]="Бронебойный наконечник",["description"]="Болты наносят на 35% больше урона бойцам с максимальным здоровьем от 450 HP. Действует и на пробитие."};
        ((JArray)lines[4]["stats"]["abilities"]).Add("BHBr");
        void Status(string id,string name,int dps,string type,string description) {
            data["abilities"][id]=new JObject {["id"]=id,["name"]=name,["kind"]="debuff",["dps"]=dps,["damage_type"]=type,["interval"]=1,["description"]=description};
        }
        Status("BHW1","Кровотечение",9,"normal","Теряет 9 HP в секунду до учёта защиты.");
        Status("BHW2","Глубокая рана",14,"normal","Теряет 14 HP в секунду до учёта защиты.");
        Status("BHPs","Яд шрапнели",7,"pierce","Теряет 7 HP в секунду до учёта защиты.");
        Status("BHCr","Проклятые осколки",0,"chaos","Урон обычного оружия снижен на 20%.");
        Status("BHTx","Железная десятина",0,"magic","Получает магический урон за каждую выпущенную атаку, пока есть заряды.");
        void Structure(string raw,string name,string category,int price,int wood,string key,string description){
            int row=lines.Count;
            var line=(JObject)templates[ArtRow(row)].DeepClone();
            line["building"]=raw;line["name"]=name;line["unit"]=line["unitName"]="";
            line["category"]=category;line["base"]=true;line["hotkey"]=key;
            line.Remove("production");
            line["cost"]=price;line["woodCost"]=wood;line["woodReward"]=0;line["slots"]=category=="legendary"?1:0;
            line["upgrades"]=new JArray();
            line["stats"]=new JObject {["abilities"]=new JArray(),["weapons"]=new JArray()};
            string skill="BH"+row;
            data["abilities"][skill]=new JObject{["id"]=skill,["kind"]="passive",["name"]=name,["description"]=description};
            if(row<18)data["abilities"][skill]["cd"]=row==15?14:row==16?5:30;
            line["abilities"]=new JArray(skill);line["buildingStats"]["abilities"]=new JArray();
            if(category!="tower")line["buildingStats"]["weapons"]=new JArray();
            lines.Add(line);
        }
        Structure("bH15","Чёрный набат","special",220,120,"D","Раз в 14 с поражает до пяти ближайших видимых врагов по всей карте: 45 магического урона и −30% урона оружия на 6 с.");
        Structure("bH16","Лазарет ветеранов","special",200,100,"F","Раз в 5 с восстанавливает по 75 HP трём наиболее раненым союзникам в радиусе 1200.");
        Structure("bH17","Палата последнего суда","legendary",550,350,"Z","Раз в 30 с поражает до пяти бойцов в плотной группе на 100 магического урона. Получаемое лечение снижено вдвое на 6 с.");
        Structure("bH18","Вороновая вышка","tower",195,100,"X","Обстреливает землю и воздух. Каждый третий выстрел замедляет цель на 35% на 3 с.");
        data["abilities"]["BHIr"]=new JObject {["id"]="BHIr",["name"]="Железный устав",["kind"]="buff",["duration"]=5};
        Status("BHKn","Чёрный набат",0,"magic","Урон оружия снижен на 30% на 6 с.");
        Status("BHJu","Последний суд",0,"magic","Получаемое лечение снижено на 50%.");
        Status("BHSl","Вороновы путы",0,"magic","Скорость передвижения снижена на 35%.");
        lines.Add(templates[9].DeepClone());
        if(legion)ApplyLegion(data,lines);
        return data;
    }

    static void ApplyLegion(JObject data,JArray lines) {
        data["abilities"]["BHPs"]["name"]="Разъедающий яд";
        data["abilities"]["BHCr"]["name"]="Печать разлома";
        data["aspects"][1]["description"]="Бойцы наносят на 15% больше урона обычными атаками по зданиям и замку. Радиус осадного удара големов и гигантов увеличивается со 180 до 210.";
        void Rename(int role,string building,string fighter,string name,string text) {
            lines[role]["name"]=building;
            lines[role]["unitName"]=fighter;
            var skill=data["abilities"]["BH"+role.ToString("00")];
            skill["name"]=name;
            skill["description"]=text;
        }
        Rename(0,"Караульный двор","Легионер","Щит караула","С вероятностью 15% полностью блокирует входящий обычный удар ближнего боя.");
        Rename(1,"Двор капитанов","Капитан легиона","Стойка капитана","Раз в 7 с блокирует 55% урона одного обычного удара ближнего боя.");
        Rename(2,"Ставка легиона","Маршал Печати","Удар щитом","");
        Rename(3,"Галерея лучников","Лучник легиона","Сквозная стрела","Каждая четвёртая стрела пронзает ещё одного врага за целью и наносит ему 40% урона.");
        Rename(4,"Двор стрелков","Старший лучник","Тяжёлая стрела","Каждая третья стрела пронзает ещё одного врага за целью и наносит ему 65% урона.");
        data["abilities"]["BHBr"]["description"]="Стрелы наносят на 35% больше урона бойцам с максимальным здоровьем от 450 HP. Действует и на пробитие.";
        Rename(5,"Конный двор","Рыцарь легиона","Кавалерийский выпад","Раз в 8 с выпад наносит ещё 25 урона. Обычные удары с вероятностью 25% вызывают кровотечение по 9 урона в секунду на 5 с.");
        Rename(6,"Двор тяжёлой конницы","Рыцарь Печати","Тяжёлый выпад","Раз в 7 с выпад наносит ещё 40 урона. Обычные удары с вероятностью 35% вызывают кровотечение по 14 урона в секунду на 5 с.");
        for(int role=5;role<=6;role++){
            var rider=lines[role]["stats"];
            rider["speed"]=11.2f;
            rider["walk_animation_speed"]=330;
            rider["hp"]=role==5?315:570;
            rider["armor"]=role==5?2:5;
        }
        Rename(7,"Гнездовье гидр","Пепельная гидра","Трёхглавый залп","Каждая третья атака поражает ещё до двух врагов в радиусе 300 на 55% магического урона и поджигает их пеплом на 10 урона/с на 3 с.");
        Rename(8,"Трон древней гидры","Древняя гидра Печати","Гроза трёх голов","Каждая третья атака поражает ещё до трёх врагов в радиусе 330 на 70% магического урона, поджигает их на 18 урона/с на 3 с и снижает броню на 3 на 4 с.");
        for(int role=7;role<=8;role++){
            bool elite=role==8;
            lines[role]["base"]=!elite;
            lines[role]["category"]="producer";
            lines[role]["upgrades"]=elite?new JArray():new JArray("bH08");
            var hydra=lines[role]["stats"];
            hydra["flying"]=true;
            hydra["fly_height"]=elite?7.8f:7.2f;
            hydra["hp"]=elite?960:560;
            hydra["armor"]=elite?5:3;
            hydra["armor_type"]="light";
            hydra["speed"]=9.5f;
            hydra["range"]=elite?15:14;
            hydra["damage"]=elite?78:44;
            hydra["cooldown"]=elite?1.60f:1.65f;
            var bolt=new JObject{
                ["damage"]=elite?78:44,["cooldown"]=elite?1.60f:1.65f,["range"]=elite?15:14,
                ["damage_point"]=0.55f,["backswing"]=0.45f,["missile_arc"]=0.12f,
                ["attack_type"]="magic",["weapon_type"]="missile",["missile_speed"]=36,["missile_homing"]=true,
                ["missile"]=elite?@"Abilities\Weapons\RedDragonBreath\RedDragonMissile.mdl":@"Abilities\Weapons\DragonHawkMissile\DragonHawkMissile.mdl",
                ["can_ground"]=true,["can_air"]=true,["can_structure"]=true,["targets"]="air,debris,ground,item,structure,ward"
            };
            hydra["weapons"]=new JArray(bolt);
            data["abilities"]["BH0"+role]["legion_hydra"]=true;
        }
        data["abilities"]["BHAs"]=new JObject{["id"]="BHAs",["name"]="Пепельный ожог",["kind"]="debuff",["dps"]=10,["damage_type"]="magic",["interval"]=1,["description"]="Теряет 10 HP от магии в секунду."};
        data["abilities"]["BHA2"]=new JObject{["id"]="BHA2",["name"]="Древний пепел",["kind"]="debuff",["dps"]=18,["damage_type"]="magic",["interval"]=1,["description"]="Теряет 18 HP от магии в секунду."};
        data["abilities"]["BHAr"]=new JObject{["id"]="BHAr",["name"]="Раскол чешуи",["kind"]="debuff",["armor"]=-3,["duration"]=4,["description"]="Броня снижена на 3 на 4 с."};
        Rename(9,"Часовня легиона","Клирик легиона","Полевая молитва","За 35 маны лечит раненого союзного бойца на 95 HP в радиусе 600. Перезарядка 9 с.");
        Rename(10,"Собор Печати","Старший клирик","Клятва хранителя","За 45 маны лечит раненого союзного бойца на 150 HP в радиусе 600. Перезарядка 8 с.");
        for(int role=9;role<=10;role++){
            var skill=data["abilities"]["BH"+role.ToString("00")];
            skill["kind"]="heal";
            skill["power"]=role==9?95:150;
            skill["range"]=20;
            skill["cd"]=role==9?9:8;
            skill["targets"]="air,ground,organic,friend";
            skill["animation"]="Attack Spell";
        }
        Rename(11,"Кузня големов","Осадный голем","Дробящий удар","");
        Rename(12,"Ядовитая кузня","Ядовитый гигант","Разъедающий удар","");
        Rename(13,"Огненная кузня","Огненный гигант","Огненный разлом","");
        Rename(14,"Проклятая кузня","Проклятый гигант","Печать разлома","");
        for(int role=11;role<=14;role++){
            var stats=lines[role]["stats"];
            var weapon=stats["weapons"][0];
            weapon["weapon_type"]="normal";
            weapon["range"]=stats["range"]=4.5f;
            weapon["damage_point"]=.55f;
            weapon["backswing"]=.50f;
            weapon["targets"]="ground,structure,ward";
            weapon["can_ground"]=true;
            weapon["can_air"]=false;
            weapon["can_structure"]=true;
            weapon["missile"]="";
            stats["armor_type"]="heavy";
            stats["armor"]=role==11?3:5;
            data["abilities"]["BH"+role]["legion_siege"]=true;
        }
    }
}
}
