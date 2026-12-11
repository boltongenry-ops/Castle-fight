using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
namespace CastleFight {
public sealed partial class PcGame {
    static readonly string[] centaurSkillArt={"CT01","CT02","CT04","CT05","CT06","CT07","CT09","CT10","CT15","CT16","CT17","CT18","CT19","CT23","CT24","CT26"};
    static readonly string[] pandaSkillArt={"APSt","APB1","APB2","APA1","APH1","APH2","APM1","APM2","APS1","APS2","APGd","APW1","APW2","APL1","APGo","APKg"};
    readonly Dictionary<string,UnityEngine.Texture2D[]> authoredSkillAtlases=new Dictionary<string,UnityEngine.Texture2D[]>();
    JObject nativeSkillArt;
    JObject NativeSkillArt(){
        if(nativeSkillArt!=null)return nativeSkillArt;
        var asset=UnityEngine.Resources.Load<UnityEngine.TextAsset>("AuthoredAbilityIcons/catalog");
        string text=asset?asset.text:null;
        if(asset)UnityEngine.Resources.UnloadAsset(asset);
        if(text==null&&!UnityEngine.Application.isMobilePlatform){
            string path=MobileContent.Media("Frontend/AuthoredAbilityIcons/catalog.json");
            if(System.IO.File.Exists(path))text=System.IO.File.ReadAllText(path);
        }
        return text==null?null:nativeSkillArt=JObject.Parse(text);
    }
    UnityEngine.Texture2D AuthoredSkillIcon(string id){
        string alias=id switch{"APSE"=>"APS1","APSF" or "APFI"=>"APH2","APSG" or "APGS"=>"APW2","APh1" or "APPH"=>"APH1","APh2" or "APPI"=>"APH2","APPS"=>"APL1","APPD"=>"APSt","APPB"=>"APB1","APPW"=>"APW1","APPo"=>"APM2",_=>id};
        int index=System.Array.IndexOf(centaurSkillArt,alias);string atlas="centaur";
        if(index<0){index=System.Array.IndexOf(pandaSkillArt,alias);atlas="pandaren";}
        if(index<0){
            var catalog=NativeSkillArt();var entry=catalog?["skills"]?[alias];
            if(entry==null){
                var config=match?.Abilities[id]??guideAuthority?.Abilities[id];
                string path=(string)config?["icon"];
                if(!string.IsNullOrEmpty(path))entry=catalog?["icons"]?[System.IO.Path.GetFileNameWithoutExtension(path.Replace('\\','/'))];
            }
            if(entry==null)return null;
            atlas=(string)entry["atlas"];index=(int)entry["tile"];
        }
        if(!authoredSkillAtlases.TryGetValue(atlas,out var icons)){
            var asset=UnityEngine.Resources.Load<UnityEngine.TextAsset>("AuthoredAbilityIcons/"+atlas);
            byte[] data=asset?asset.bytes:null;
            if(asset)UnityEngine.Resources.UnloadAsset(asset);
            if(data==null&&!UnityEngine.Application.isMobilePlatform){
                string path=MobileContent.Media("Frontend/AuthoredAbilityIcons/"+atlas+".jpg");
                if(System.IO.File.Exists(path))data=System.IO.File.ReadAllBytes(path);
            }
            if(data==null)return null;
            var texture=new UnityEngine.Texture2D(2,2,UnityEngine.TextureFormat.RGB24,false);
            int columns=atlas.StartsWith("classic-",System.StringComparison.Ordinal)?6:4,rows=4;
            if(!UnityEngine.ImageConversion.LoadImage(texture,data)||texture.width%columns!=0||texture.height%rows!=0||texture.width/columns!=texture.height/rows){UnityEngine.Object.Destroy(texture);return null;}
            icons=new UnityEngine.Texture2D[columns*rows];int size=texture.width/columns;
            for(int i=0;i<icons.Length;i++){
                var icon=new UnityEngine.Texture2D(size,size,UnityEngine.TextureFormat.RGB24,false){name=atlas+"-ability-"+i,wrapMode=UnityEngine.TextureWrapMode.Clamp};
                icon.SetPixels(texture.GetPixels(i%columns*size,(rows-1-i/columns)*size,size,size));icon.Apply(false,true);icons[i]=icon;
            }
            UnityEngine.Object.Destroy(texture);authoredSkillAtlases[atlas]=icons;
        }
        return icons[index];
    }
    static bool ContextAbilityVisible(string raw,string id,JToken cfg){
        if((string)cfg?["kind"]=="pending"||(string)cfg?["kind"]=="native_helper")return false;
        if(id=="A07K")return raw=="h01U"||raw=="h05H"||raw=="e00A"||raw=="e00B";
        if(id=="A07M")return raw=="n01U";
        if(id=="A0C5")return raw=="n029"||raw=="n02B"||raw=="o00E";
        // The working range toggle already has its own command below the skills.
        if(id=="A09A")return false;
        return true;
    }
    string ContextSkillTip(string raw,string id,JToken cfg){
        if(id=="A020")return "Отравленные стрелы\nПопадание отравляет живую цель на 4 с: 5 урона в секунду, −25% скорости движения и атаки. Повторное попадание обновляет срок.";
        if(id=="A06M")return "Призыв к оружию\nПри выпуске обычного союзного бойца каждое из первых двух действующих святилищ имеет 17% шанс выпустить такого же бойца. При парном выпуске шанс проверяется для первого бойца. Легендарные бойцы не копируются. Копии не запускают повторный призыв.";
        if(id=="A08B")return "Лунное благословение\nЗа 20 маны готовит заряд. Когда враг начинает атаку по союзному бойцу, заряд восстанавливает союзникам в радиусе 250 по 175 здоровья и 50 маны и даёт 6 брони на 6 с. Атаки по призрачным бойцам заряд не расходуют. Максимум 23 маны, восстановление 1 мана/с, перезарядка 1 с.";
        if(id=="A0BN")return "Оглушающий удар\n25% вероятности при попадании нанести 45 дополнительного урона и оглушить на 2 с; устойчивую цель — на 1 с.";
        if(id=="CT05")return "Ритм похода\nСоюзники в радиусе 450 атакуют на "+(raw=="cU16"?"15":"10")+"% быстрее. Натиск кентавров под ритмом заряжается за 2 секунды. Одинаковые ритмы не складываются; действует сильнейший.";
        if(id=="CT19")return "Стойкость каравана\nКаждый удар оружия наносит на "+(raw=="cU12"?"12":"7")+" меньше урона после учёта брони. Не усиливает слабые удары и не уменьшает заклинания или периодический урон.";
        if(id=="CT23")return "Песчаные иглы\nЗа 25 маны наносит "+(raw=="cU15"?"120":"60")+" магического урона наземным врагам в радиусе 150 от видимой цели. Дальность 540, перезарядка 8 с. Магически невосприимчивые защищены.";
        if(id=="CT24")return "Перекличка обоза\nЗа 30 маны восстанавливает по "+(raw=="cU16"?"70":"35")+" HP четырём наиболее раненым союзным бойцам в радиусе "+(raw=="cU16"?"540":"450")+". Учитывает снижение получаемого лечения. Перезарядка 8 с; без раненых ману не тратит.";
        if(id=="CT18"&&(raw is "cU01" or "cU11")){
            string total=SkillNumber((1+HumanMatch.CentaurThrustBonus(raw))*100);
            return Clean((string)cfg["name"])+"\nКаждое четвёртое успешное попадание по бойцу наносит "+total+
                "% обычного урона. Натиск не требуется.";
        }
        if(id=="A0C5"&&raw=="o00E")return "Перегрузка бури\n680 фактически полученного урона заряжают самоподрыв. Скорость становится 450. Взрыв: 375 урона до радиуса 250, 225 — до 350. Поражает летунов; здания получают 75% урона. Боец расходуется при взрыве.";
        if(id=="A07K"&&(raw=="e00A"||raw=="e00B"))return "Поглощение души\nПри убийстве живого бойца восстанавливает "+(raw=="e00A"?"20":"14")+"% своего максимального здоровья."+(raw=="e00A"?"\nЕсли дух погибает от живого бойца, наносит убийце 350 хаотического урона.":"");
        var tip=RaceSkillTip(id,cfg);if(id=="A07B")tip=tip.Replace("Горный великан становится","Боец становится");return ReadableSkillNumbers(tip);
    }
    static string SkillNumber(float value)=>value.ToString("0.##",CultureInfo.GetCultureInfo("ru-RU"));
    static string ReadableSkillNumbers(string text)=>Regex.Replace(text,@"\d+[.,]\d{5,}",m=>float.TryParse(m.Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out float n)?SkillNumber(n):m.Value);
    JToken UnitSkillConfig(HumanMatch.Unit unit,string id,JToken cfg){var ranks=cfg?["ranks"] as JArray;return ranks!=null&&ranks.Count>0?ranks[UnityEngine.Mathf.Clamp(unit.abilityLevels.TryGetValue(id,out int level)?level-1:0,0,ranks.Count-1)]:cfg;}
    string StandardSkillTip(string id,JToken cfg){
        string kind=(string)cfg?["kind"],name=Clean((string)cfg?["name"]),desc=Clean((string)cfg?["description"]);var profile=cfg?["profile"];
        float F(string key)=>HumanMatch.F(cfg,key);string N(float value)=>SkillNumber(value);
        if(kind=="resist")return "Сопротивление магии\nСнижает магический урон на "+N(F("power")*100)+"%. Одинаковые сопротивления не складываются; действует сильнейшее.";
        if(kind=="shield")return "Магический щит\nБлокирует направленное в бойца вражеское заклинание. Восстановление: "+N(F("cd"))+" с.";
        if(kind=="hardened")return "Защитная броня\nС шансом "+N(HumanMatch.F(profile,"chance")*100)+"% блокирует "+N(HumanMatch.F(profile,"block"))+" урона оружия. Минимальный остаток: "+N(HumanMatch.F(profile,"minimum"))+". Урон ниже этого остатка не увеличивается.";
        if(id=="A0BK")return "Шипастая кора\nПри ближней атаке по энту возвращает атакующему "+N(F("reflect")*100)+"% урона.";
        if(id=="A0AQ"||id=="A0AU")return "Последний выводок\nПри смерти создаёт "+N(F("count"))+(id=="A0AQ"?" лесных пауков.":" гигантского паука.");
        if(id=="A05N")return "Тёмная стая\n"+desc;
        if(id=="A09W")return "Сильный яд\nПопадание отравляет: "+N(F("dps"))+" урона/с на "+N(F("duration"))+" с. Движение замедляется на "+N(F("slow")*100)+"%, скорость атаки — на "+N(-F("haste")*100)+"%.";
        if(id=="A0C2")return "Выжигающий удар\nС шансом "+N(F("chance")*100)+"% при попадании сжигает до 150 маны цели и наносит столько же магического урона.";
        if(id=="A0CM")return "Огненное дыхание\nС шансом "+N(F("chance")*100)+"% при попадании выпускает волну на 100 магического урона. Длина 800, ширина от 300 до 800, скорость 1050; поражает наземных и воздушных врагов.";
        if(id=="A0CQ"||id=="A0CR")return "Встречный ветер\nВражеские летуны в радиусе "+N(HumanMatch.F(profile,"radius")*30)+" теряют "+N(-HumanMatch.F(profile?["effects"],"speed")*100)+"% скорости движения и атаки. Союзников и наземных бойцов не замедляет.";
        if(id=="A0FR")return "Аура разложения\nВражеские органические бойцы в радиусе "+N(HumanMatch.F(profile,"radius")*30)+" получают "+N(HumanMatch.F(profile?["effects"],"damage_tick"))+" магического урона/с.";
        if(id=="Aasl")return "Аура замедления\nВраги в радиусе "+N(HumanMatch.F(profile,"radius")*30)+" теряют 25% скорости движения и атаки.";
        return name+"\n"+desc;
    }
}
}
