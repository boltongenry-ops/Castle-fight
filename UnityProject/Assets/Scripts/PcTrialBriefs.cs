namespace CastleFight {
public sealed partial class PcGame {
    // All three branches share the same nine fights. Only wording differs;
    // rules and extended mechanic descriptions still come from the trial catalogue.
    sealed class TrialBrief {
        public readonly string[] lines;
        public TrialBrief(string a,string b,string c){lines=new[]{a,b,c};}
    }
    static TrialBrief BriefFor(string id){
        bool expert=HumanMatch.IsExpertTrial(id);
        switch(HumanMatch.EpochalFamily(id)){
            case HumanMatch.WinterTrial:return new TrialBrief(
                "Метель — скорость движения −50%",
                "Оковы — каждые 10 с сковывают бойца",
                expert?"Финал — одолейте Вельрану и добейте замок":"2 500 HP замка — павшие в оковах сменят сторону");
            case HumanMatch.ChoirTrial:return new TrialBrief(
                "4:00 — начинается Восстание",
                "Банши — убейте за 12 с, иначе потеряете бойца",
                expert?"Надгробие — продержитесь 90 с и разрушьте его":"50% HP замка — могилы у ваших ворот");
            case HumanMatch.HordeTrial:return new TrialBrief(
                "С 3:00 — срывайте ритуалы шаманов",
                "Эликсир — 12 с ярости и 6 с истощения",
                expert?"Финал — убейте Каржара у своего замка":"50% HP замка — выходит вождь");
            case HumanMatch.ProtocolTrial:return new TrialBrief(
                expert?"Станции — разрушьте обе. Здания отражают 40% урона":"Защита — разрушьте обе электростанции",
                "40% HP замка — бейте 12 с после залпа",
                "7:00 — Терминатор идёт к вам");
            case HumanMatch.AbyssTrial:return new TrialBrief(
                "Вода — наземные бойцы на 25% медленнее",
                "6:30 — первая вылазка у ваших ворот",
                expert?"Финал — добейте Гидру Бездны на руинах":"50% HP замка — к набегам присоединяется гидра");
            case HumanMatch.QuackTrial:return new TrialBrief(
                "Подмена — в 50% случаев вместо бойца выходит враг",
                "Ливень — замок врага оживает, ваша армия исчезает",
                "Спасительный взрыв — в ливень бьёт по своим");
            case HumanMatch.ChaosSealTrial:return new TrialBrief(
                "2:00 — первое стирание, затем каждые 75 с",
                expert?"Печать — стирает всех бойцов одного типа":"Печать — стирает треть бойцов одного типа, до 8",
                expert?"30% HP замка — одолейте пятерых стражей":"30% HP замка — победите обоих Близнецов");
            case HumanMatch.EluneTrial:return new TrialBrief(
                expert?"Лунный щит — 30% здоровья эльфа":"Лунный щит — 24% здоровья эльфа",
                expert?"Теневой залп — ещё 55% урона оружия":"Теневой залп — ещё 45% урона оружия",
                expert?"Финал — убейте Следопытку и добейте замок":"50% HP замка — уклоняйтесь от звездопада");
            case HumanMatch.AshenTrial:return new TrialBrief(
                expert?"Пепел — взрывается каждый 3-й павший враг":"Пепел — взрывается каждый 4-й павший враг",
                expert?"75% HP замка — убейте Чёрного Маршала":"С 0:55 — Печати бьют каждые 38 с",
                expert?"50% HP замка — Повелитель, затем три гиганта":"50% HP замка — одолейте Повелителя Пепла");
            default:return null;
        }
    }
}
}
