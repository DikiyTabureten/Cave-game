using System;
using System.Collections.Generic;

namespace CaveGame.Cards
{
    // В колоде храним только текст и идентификаторы. Ассеты берём из текущей сцены.
    public sealed class SituationDeck
    {
        private enum Purpose { Stop, Attach, Join, Bind }

        private sealed class Task
        {
            public readonly string Id, Question, Explanation;
            public readonly Purpose Group;

            public Task(string id, Purpose group, string question, string explanation)
            {
                Id = id;
                Group = group;
                Question = question;
                Explanation = explanation;
            }
        }

        private static readonly List<Task> Tasks = BuildTasks();
        private readonly HashSet<Task> _seen = new HashSet<Task>();
        private Task _last;

        public SituationRound Deal(IEnumerable<KnotCardEntry> entries, Random random)
        {
            var cards = new Dictionary<string, KnotCardEntry>();
            foreach (var e in entries)
                if (e != null && e.IsPlayable && e.knot != null) cards.TryAdd(e.knotId, e);

            var groups = new Dictionary<string, Purpose>();
            foreach (var task in Tasks)
                if (cards.ContainsKey(task.Id)) groups[task.Id] = task.Group;

            // Если несколько узлов справятся с задачей, не ставим их рядом с ответом.
            var eligible = new List<Task>();
            foreach (var task in Tasks)
            {
                if (!groups.ContainsKey(task.Id)) continue;
                int alternatives = 0;
                foreach (var group in groups.Values)
                    if (group != task.Group) alternatives++;
                if (alternatives >= 3) eligible.Add(task);
            }
            if (eligible.Count == 0)
                throw new InvalidOperationException("Не хватает узлов разных назначений для четырёх вариантов.");

            var remaining = eligible.FindAll(t => !_seen.Contains(t));
            if (remaining.Count == 0)
            {
                _seen.Clear();
                remaining = eligible;
                if (remaining.Count > 1) remaining.Remove(_last);
            }
            _last = remaining[random.Next(remaining.Count)];
            _seen.Add(_last);

            var options = new List<KnotCardEntry>();
            foreach (var pair in groups)
                if (pair.Value != _last.Group) options.Add(cards[pair.Key]);
            CardRoundBuilder.Shuffle(options, random);
            options.RemoveRange(3, options.Count - 3);
            var answer = cards[_last.Id];
            options.Insert(random.Next(4), answer);
            return new SituationRound(_last.Question, _last.Explanation, answer, options);
        }

        private static List<Task> BuildTasks()
        {
            var tasks = new List<Task>();
            void Add(string id, Purpose group, string explanation, string first, string second)
            {
                tasks.Add(new Task(id, group, first, explanation));
                tasks.Add(new Task(id, group, second, explanation));
            }

            // Назначения сверены по Knots 3D (https://knots3d.com/ru/).
            Add("figure-eight", Purpose.Stop,
                "Восьмёрка утолщает конец шнура. Такой стопор не даёт ему проскользнуть через узкое отверстие.",
                "Шнур утяжки рюкзака всё время выскакивает из фиксатора. Какой стопор сделать на конце?",
                "На флагштоке конец шнура уходит через ролик. Какой узел на самом конце остановит шнур?");

            Add("bowline", Purpose.Attach,
                "Булинь образует на конце верёвки петлю фиксированного размера. После снятия нагрузки её удобно развязать.",
                "Для походного ведёрка нужна петля на конце шнура. Она должна сохранять размер, когда тянешь за шнур.",
                "Хочешь накинуть шнур на колышек и вечером легко снять. Как сделать на конце петлю, которая не затягивается?");

            Add("alpine-butterfly", Purpose.Attach,
                "Австрийский проводник образует петлю посреди верёвки. Оба конца можно оставить на месте.",
                "Верёвка для сушки уже натянута между деревьями. Как сделать посередине петлю для прищепок, не отвязывая концы?",
                "На учебном стенде оба конца верёвки закреплены. Нужна боковая петля для метки прямо в середине пролёта.");

            Add("two-half-hitches", Purpose.Attach,
                "У штыка шнур огибает опору, а полуштыки завязываются вокруг основной части этого же шнура.",
                "Закрепи оттяжку тента на стойке. Обведи стойку и закрепи свободный конец на самом шнуре полуштыками.",
                "Шнур для флажков пропущен через кольцо на столбе. Каким узлом закончить крепление полуштыками на самом шнуре?");

            // Scouts, Fly the flag — https://www.scouts.org.uk/activities/fly-the-flag/
            Add("clove-hitch", Purpose.Attach,
                "Стремя держится на опоре двумя витками с перекрёстом. С него часто начинают обвязку жердей.",
                "Собираете из жердей стойку для лагерной таблички. Каким узлом начать обвязку на первой жерди?",
                "Крепишь шнур к перекладине за свободный конец. Нужны два витка с перекрёстом прямо на перекладине.");

            Add("square-knot", Purpose.Bind,
                "Прямой узел стягивает обвязку вокруг предмета. Два полуузла ложатся навстречу друг другу.",
                "Сверни коврик и обвяжи одной лентой. Как плоско связать её концы без банта и петель?",
                "Нужно перевязать пачку сложенных карт. Концы одной бечёвки должны лечь плоско, без петель.");

            // Л. Скрягин, «Морские узлы», глава о рифовом узле (полубант).
            Add("reef-knot-single-end", Purpose.Bind,
                "В рифовом узле один конец оставляют сложенным петлёй. За свободный хвостик можно быстро распустить обвязку.",
                "За день придётся несколько раз доставать дождевик. Чем перевязать свёрток, чтобы открыть его одним рывком за хвостик?",
                "На привале свяжи чехлы от палаток в свёрток. Нужен полубант с одной петлёй для быстрого развязывания.");

            Add("sheet-bend", Purpose.Join,
                "Шкотовый соединяет шнуры разной толщины. Тонкий конец один раз обводит сгиб более толстой верёвки.",
                "Для лагерной гирлянды не хватило верёвки. Присоедини к ней более тонкий шнур одним оборотом вокруг сгиба.",
                "На углу флага есть верёвочная петля. Как привязать к ней тонкий шнур, обернув его вокруг обеих сторон петли один раз?");

            Add("double-sheet-bend", Purpose.Join,
                "У брамшкотового узла два оборота вокруг сгиба. Такой вариант применяют при большой разнице в толщине шнуров.",
                "К толстой верёвке нужно присоединить тонкую бечёвку для меток. Какой узел делает два оборота вокруг сгиба?",
                "У баннера толстая верёвочная петля, а у тебя тонкий шнур. Какой вариант с дополнительным оборотом выбрать?");

            Add("counter-figure-eight", Purpose.Join,
                "Во встречной восьмёрке один шнур повторяет путь узла на другом шнуре в обратном направлении.",
                "Два одинаковых шнура надо соединить для разметки лагеря. На первом уже есть восьмёрка. Каким узлом продолжить?",
                "Удлини верёвку для сушки второй такой же. Её конец должен пройти навстречу первому, точно повторяя рисунок узла.");

            Add("grapevine", Purpose.Join,
                "Грейпвайн соединяет два конца встречными двойными узлами. Им можно замкнуть отрезок шнура в кольцо.",
                "На занятии нужно замкнуть репшнур в кольцо. Какой узел образует две маленькие встречные «бочки»?",
                "Соедини два конца шнура для петли на мешочке. Каждый конец должен дважды обернуться вокруг соседнего шнура.");

            // https://www.animatedknots.com/figure-8-follow-through-loop-knot
            Add("figure-eight-bight", Purpose.Attach,
                "Восьмёрку-проводник вяжут на сложенной вдвое верёвке. Готовую петлю можно накинуть сверху.",
                "Верх стойки свободен. Какую петлю в форме восьмёрки можно заранее связать на сдвоенном шнуре и накинуть на стойку?",
                "На учебной верёвке нужно получить одну петлю. Шнур уже сложен вдвое, осталось завязать восьмёрку всем сгибом.");

            Add("figure-eight-follow-through", Purpose.Attach,
                "Восьмёрку одним концом можно завязать на закрытом кольце. Конец проходит сквозь кольцо и возвращается по узлу.",
                "На стенде замкнутое кольцо. Готовую петлю на него не надеть. Как завязать восьмёрку, продев в кольцо один конец?",
                "В проушину ящика проходит только один конец шнура. Нужна петля, для которой этот конец повторит путь восьмёрки.");

            // https://www.animatedknots.com/figure-9-loop-knot
            Add("figure-nine", Purpose.Attach,
                "У девятки есть дополнительный полуоборот по сравнению с восьмёркой-проводником. Для неё нужно больше верёвки.",
                "На занятии спелеоклуба нужна петля, похожая на восьмёрку-проводник, но с дополнительным полуоборотом.",
                "На стенде две петли. Одна — восьмёрка-проводник. Узел второй расходует больше шнура из-за лишнего полуоборота. Какой он?");

            Add("bunny-ears", Purpose.Attach,
                "Узел «Заячьи уши» даёт две отдельные петли с общим основанием на основе восьмёрки.",
                "На учебном щите два крючка. Как одним узлом сделать две петли, по одной для каждого крючка?",
                "Для демонстрации в спелеоклубе нужна двойная петля на основе восьмёрки. Оба ушка должны выходить из одного узла.");
            return tasks;
        }
    }
}
