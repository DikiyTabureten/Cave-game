using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Состояние главы без ссылок на объекты сцены. Индексы уроков закреплены в формате v1.</summary>
    public sealed class CampProgress
    {
        public readonly struct Lesson
        {
            public readonly string Id, Task, Question, Feedback;
            public Lesson(string id, string task, string question, string feedback)
            {
                Id = id;
                Task = task;
                Question = question;
                Feedback = feedback;
            }
        }

        public static readonly IReadOnlyList<Lesson> Lessons = System.Array.AsReadOnly(new[]
        {
            new Lesson("figure-eight", "Шнур утяжки рюкзака выскальзывает из фиксатора. Сделай на конце стопор.",
                "Ветер дёргает шнур чехла. Какой стопор на самом конце не даст шнуру выскочить из фиксатора?",
                "Восьмёрка утолщает конец шнура."),
            new Lesson("square-knot", "Стяни свёрнутый спальник шнуром. Завяжи два полуузла навстречу друг другу.",
                "Нужно перевязать свёрток двумя встречными полуузлами. Оба конца вытягиваем полностью. Что выберешь?",
                "В прямом узле оба конца протянуты полностью."),
            new Lesson("reef-knot-single-end", "Перевяжи чехол дождевика так, чтобы его можно было быстро открыть за один хвостик.",
                "Дождь уже начался. Как перевязать чехол, чтобы распустить обвязку одним движением?",
                "В рифовом узле оставляют петлю для быстрого развязывания."),
            new Lesson("cow-hitch", "Пометь гермомешок. Проследи, как шнур бирки охватывает ручку.",
                "Петлю бирки обернули вокруг ручки гермомешка и пропустили в неё всю бирку. Какой узел получился?",
                "У коровьего узла две ветви выходят из-под общей перемычки."),
            new Lesson("taut-line", "Тент провис. Сделай регулируемую оттяжку, чтобы не переставлять колышек.",
                "Ливень растянул тент. Какой узел можно сдвинуть по оттяжке и снова натянуть её?",
                "Палаточный узел позволяет регулировать длину оттяжки.")
        });

        // По четыре флага на урок. Сохранение не зависит от порядка узлов в общем каталоге.
        private const int Guided = 1, Manual = 2, Blind = 4, Quiz = 8;
        private static readonly int[] Order = { 2, 0, 4, 1, 3 };
        public int Data { get; private set; }

        public CampProgress(int data = 0)
        {
            if (data < 0 || data >> (Lessons.Count * 4) != 0) return;
            for (int i = 0; i < Lessons.Count; i++)
            {
                int flags = (data >> (4 * i)) & 7;
                if (flags != 1 && flags != 3 && flags != 7) break;
                Mark(i, flags);
            }
            if (Next == Lessons.Count)
                foreach (int i in Order)
                {
                    if ((data & (Quiz << (4 * i))) == 0) break;
                    Mark(i, Quiz);
                }
        }

        private bool Has(int index, int flag) => (Data & (flag << (4 * index))) != 0;
        private void Mark(int index, int flags) => Data |= flags << (4 * index);
        public int Next
        {
            get
            {
                for (int i = 0; i < Lessons.Count; i++) if (!Has(i, Guided)) return i;
                return Lessons.Count;
            }
        }

        public bool Unlocked(int index) => index >= 0 && index < Lessons.Count && index <= Next;
        public bool Independent(int index) => Has(index, Blind);
        public int Stars(int index) => !Has(index, Guided) ? 0 : !Has(index, Manual) ? 1 :
            Independent(index) && Has(index, Quiz) ? 3 : 2;
        public int TotalStars
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Lessons.Count; i++) sum += Stars(i);
                return sum;
            }
        }

        public void Complete(int index, KnotMode mode, bool allManual = false, bool usedGuide = true)
        {
            if (!Unlocked(index)) return;
            if (mode == KnotMode.Training) Mark(index, Guided);
            else if (Has(index, Guided) && allManual) Mark(index, Manual | (usedGuide ? 0 : Blind));
        }

        public int Solved
        {
            get
            {
                int count = 0;
                while (count < Order.Length && Has(Order[count], Quiz)) count++;
                return count;
            }
        }

        public bool Finished => Solved == Order.Length;
        public int Question => Next == Lessons.Count && !Finished ? Order[Solved] : -1;
        public bool Answer(int index)
        {
            if (index < 0 || index != Question) return false;
            Mark(index, Quiz);
            return true;
        }
    }

    internal static class CampSave
    {
        private const string Key = "CaveGame.BaseCamp.v1";
        public static CampProgress Load() => new CampProgress(PlayerPrefs.GetInt(Key, 0));
        public static void Write(CampProgress progress)
        {
            PlayerPrefs.SetInt(Key, progress.Data);
            PlayerPrefs.Save();
        }
    }
}
