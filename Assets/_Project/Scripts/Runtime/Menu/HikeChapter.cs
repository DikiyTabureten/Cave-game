using System.Collections.Generic;

namespace CaveGame
{
    // Номер урока на карте и его ячейка в сохранении могут различаться.
    public sealed class HikeChapter
    {
        public readonly int Number;
        public readonly string Name, Background, Challenge, FinalTitle, Badge, Echo, SaveKey;
        public readonly IReadOnlyList<CampProgress.Lesson> Lessons;
        internal readonly IReadOnlyList<int> Slots, Order;

        private HikeChapter(int number, string name, string background, string challenge, string finalTitle,
            string badge, string echo, int[] slots, int[] order, CampProgress.Lesson[] lessons)
        {
            Number = number;
            Name = name;
            Background = background;
            Challenge = challenge;
            FinalTitle = finalTitle;
            Badge = badge;
            Echo = echo;
            SaveKey = "CaveGame." + background + ".v1";
            Slots = System.Array.AsReadOnly(slots);
            Order = System.Array.AsReadOnly(order);
            Lessons = System.Array.AsReadOnly(lessons);
        }

        public static HikeChapter Unlocked(CampProgress camp) => camp.Finished ? River : Camp;

        // В v1 четвёртая ячейка лагеря больше не используется. Палаточный остаётся в пятой.
        public static readonly HikeChapter Camp = new HikeChapter(1, "Базовый лагерь", "BaseCamp",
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

        public static readonly HikeChapter River = new HikeChapter(2, "Переправа", "RiverCrossing",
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
    }
}
