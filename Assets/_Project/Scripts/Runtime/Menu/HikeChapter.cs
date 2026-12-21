using System.Collections.Generic;

namespace CaveGame
{
    // Номер урока на карте и его ячейка в сохранении могут различаться.
    public sealed class HikeChapter
    {
        public readonly int Number;
        public readonly string Name, Background, Challenge, FinalTitle, Badge, Echo, SaveKey, Direction;
        public readonly IReadOnlyList<CampProgress.Lesson> Lessons;
        internal readonly IReadOnlyList<int> Slots, Order;

        private HikeChapter(int number, string name, string direction, string background, string saveKey,
            string challenge, string finalTitle,
            string badge, string echo, int[] slots, int[] order, CampProgress.Lesson[] lessons)
        {
            Number = number;
            Name = name;
            Direction = direction;
            Background = background;
            Challenge = challenge;
            FinalTitle = finalTitle;
            Badge = badge;
            Echo = echo;
            SaveKey = saveKey;
            Slots = System.Array.AsReadOnly(slots);
            Order = System.Array.AsReadOnly(order);
            Lessons = System.Array.AsReadOnly(lessons);
        }

        public HikeChapter Previous => Number > 1 ? All[Number - 2] : null;
        public HikeChapter Next => Number < All.Count ? All[Number] : null;

        public static HikeChapter Unlocked(params CampProgress[] history)
        {
            int i = 0;
            while (i + 1 < All.Count && i < history.Length &&
                   history[i]?.Chapter == All[i] && history[i].Finished) i++;
            return All[i];
        }

        // В v1 четвёртая ячейка лагеря больше не используется. Палаточный остаётся в пятой.
        public static readonly HikeChapter Camp = new HikeChapter(1, "Базовый лагерь", "К лагерю",
            "BaseCamp", "CaveGame.BaseCamp.v1",
            "Гроза", "Надвигается гроза", "Лагерь готов", "Палатка стоит. Уже неплохо.",
            new[] { 0, 1, 2, 4 }, new[] { 2, 0, 3, 1 }, new[]
        {
            new CampProgress.Lesson("figure-eight", "Шнур утяжки рюкзака выскальзывает из фиксатора. Сделай на конце стопор.",
                "Ветер дёргает шнур чехла. Какой стопор на самом конце не даст шнуру выскочить из фиксатора?",
                "Восьмёрка утолщает конец шнура."),
            new CampProgress.Lesson("square-knot", "Стяни свёрнутый спальник шнуром. Завяжи два полуузла навстречу друг другу.",
                "Нужно перевязать свёрток двумя встречными полуузлами. Оба конца вытягиваем полностью. Что выберешь?",
                "В прямом узле оба конца протянуты полностью."),
            new CampProgress.Lesson("reef-knot-single-end", "Перевяжи чехол дождевика так, чтобы его можно было быстро открыть за один хвостик.",
                "Дождь уже начался. Как перевязать чехол, чтобы распустить обвязку одним движением?",
                "В рифовом узле оставляют петлю для быстрого развязывания."),
            new CampProgress.Lesson("taut-line", "Тент провис. Сделай регулируемую оттяжку, чтобы не переставлять колышек.",
                "Ливень растянул тент. Какой узел можно сдвинуть по оттяжке и снова натянуть её?",
                "Палаточный узел позволяет регулировать длину оттяжки.")
        });

        public static readonly HikeChapter River = new HikeChapter(2, "Переправа", "К реке",
            "RiverCrossing", "CaveGame.RiverCrossing.v1",
            "Обратный рейс", "Обратный рейс", "На том берегу", "Слышишь эхо за скалой? Там вход в пещеру!",
            new[] { 0, 1, 2, 3 }, new[] { 1, 3, 0, 2 }, new[]
        {
            new CampProgress.Lesson("two-half-hitches",
                "У причала нас ждёт лодка. Закрепи шнур с флажками на стойке двумя полуштыками.",
                "Ветер сорвал разметку причала. Как закрепить шнур на стойке двумя полуштыками вокруг самого шнура?",
                "У штыка конец огибает опору, а два полуштыка обхватывают сам шнур."),
            new CampProgress.Lesson("bowline",
                "Эхо нашёл ведёрко для воды. Сделай петлю на конце шнура, чтобы она не затягивалась на ручке.",
                "На берегу забыли ведёрко. Какой узел даст на конце шнура петлю постоянного размера для его ручки?",
                "Булинь образует незатягивающуюся петлю на конце шнура."),
            new CampProgress.Lesson("sheet-bend",
                "Подними флаг переправы. Привяжи шнур к петле на углу флага одним оборотом вокруг сгиба.",
                "Флаг пора перенести на другой берег. Каким узлом привязать шнур к петле флага одним оборотом?",
                "У шкотового узла конец один раз огибает сгиб второй верёвки."),
            new CampProgress.Lesson("double-sheet-bend",
                "На дальнем берегу разверни указатель к пещере. Обведи тонкий шнур дважды вокруг толстой петли баннера.",
                "Нужно снова повесить баннер. Какой узел отличается от шкотового дополнительным оборотом вокруг сгиба?",
                "В брамшкотовом узле вокруг сгиба идут два оборота.")
        });

        public static readonly HikeChapter Cave = new HikeChapter(3, "Вход в пещеру", "В пещеру",
            "CaveEntrance", "CaveGame.CaveEntrance.v1",
            "Зал эха", "Зал эха", "Первый грот", "Теперь ты различаешь петли даже в полумраке!",
            new[] { 0, 1, 2, 3 }, new[] { 2, 1, 3, 0 }, new[]
        {
            new CampProgress.Lesson("figure-eight-bight",
                "У входа в грот стоит учебный стенд. Сложи шнур вдвое и свяжи восьмёрку, чтобы накинуть петлю на крючок.",
                "Эхо просит одну петлю для открытого крючка. Какую восьмёрку можно связать целиком на сложенном вдвое шнуре?",
                "Восьмёрку-проводник вяжут сгибом. Получается одна готовая петля."),
            new CampProgress.Lesson("figure-eight-follow-through",
                "На стенде есть и закрытое кольцо. Проведи конец сквозь него, затем повтори путь восьмёрки в обратную сторону.",
                "Готовую петлю на кольцо не надеть. Какую восьмёрку вяжут, возвращая свободный конец по следу узла?",
                "Восьмёрку одним концом можно связать вокруг замкнутого кольца."),
            new CampProgress.Lesson("alpine-butterfly",
                "На шнуре между стойками нужна метка границы света. Сделай петлю посередине, оставив оба конца на месте.",
                "Оба конца шнура закреплены на стенде. Как сделать одну боковую петлю для метки в середине шнура?",
                "Австрийский проводник образует петлю в середине верёвки."),
            new CampProgress.Lesson("bunny-ears",
                "В глубине грота два крючка. Свяжи на учебном шнуре две петли с общим основанием, по одной на каждый крючок.",
                "В свете фонаря видны две петли, выходящие из одной восьмёрки. Как называется этот узел?",
                "У «Заячьих ушей» две петли с общим основанием.")
        });

        public static readonly HikeChapter Vertical = new HikeChapter(4, "Вертикальный зал", "В зал",
            "VerticalHall", "CaveGame.VerticalHall.v1",
            "Читай витки", "Читай витки", "Знаток витков", "А я эти витки считаю вверх ногами!",
            new[] { 0, 1, 2, 3 }, new[] { 2, 0, 3, 1 }, new[]
        {
            new CampProgress.Lesson("clove-loops",
                "Эхо нашёл стойку со свободным верхом. Сложи две петли в середине шнура, чтобы надеть их на стойку вместе.",
                "Верх стойки свободен. Какой способ позволяет заранее сложить обе петли?",
                "Стремя петлями собирают на шнуре до того, как надеть его на стойку."),
            new CampProgress.Lesson("clove-hitch",
                "На второй стойке сверху перекладина. Свяжи то же стремя прямо на стойке, работая концом шнура.",
                "Сверху мешает перекладина. Каким способом здесь связали стремя?",
                "Стремя одним концом вяжут прямо на опоре."),
            new CampProgress.Lesson("prusik",
                "На учебной верёвке в зале Эхо оставил метку. Повтори рисунок из одинаковых групп витков по обе стороны от петли.",
                "Витки расходятся от середины в обе стороны. Какой узел показал Эхо?",
                "У Прусика витки симметричны относительно середины."),
            new CampProgress.Lesson("klemheist",
                "У водопада другая метка. Собери витки в один ряд и проследи, как длинная петля возвращается вдоль них.",
                "Длинная петля идёт вдоль всего ряда витков. Что это за узел?",
                "У австрийского схватывающего петля охватывает весь ряд витков.")
        });

        public static readonly IReadOnlyList<HikeChapter> All = System.Array.AsReadOnly(new[] { Camp, River, Cave, Vertical });
    }
}
