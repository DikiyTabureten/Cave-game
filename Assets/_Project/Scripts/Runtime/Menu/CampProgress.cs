using System.Collections.Generic;
using System.Linq;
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

        public static IReadOnlyList<Lesson> Lessons => HikeChapter.Camp.Lessons;
        public HikeChapter Chapter { get; }
        private int Count => Chapter.Lessons.Count;
        private IReadOnlyList<int> Order => Chapter.Order;

        // По четыре флага на урок. Сохранение не зависит от порядка узлов в общем каталоге.
        private const int Guided = 1, Manual = 2, Blind = 4, Quiz = 8;
        private int Shift(int index) => Chapter.Slots[index] * 4;
        public int Data { get; private set; }

        public CampProgress(int data = 0, HikeChapter chapter = null)
        {
            Chapter = chapter ?? HikeChapter.Camp;
            if (data < 0 || data >> (Shift(Count - 1) + 4) != 0) return;
            for (int i = 0; i < Count; i++)
            {
                int flags = (data >> Shift(i)) & 7;
                if (flags != 1 && flags != 3 && flags != 7) break;
                Mark(i, flags);
            }
            if (Next == Count)
                foreach (int i in Order)
                {
                    if ((data & (Quiz << Shift(i))) == 0) break;
                    Mark(i, Quiz);
                }
        }

        private bool Has(int index, int flag) => (Data & (flag << Shift(index))) != 0;
        private void Mark(int index, int flags) => Data |= flags << Shift(index);
        public int Next
        {
            get
            {
                for (int i = 0; i < Count; i++) if (!Has(i, Guided)) return i;
                return Count;
            }
        }

        public bool Unlocked(int index) => index >= 0 && index < Count && index <= Next;
        public bool Independent(int index) => Has(index, Blind);
        public int Stars(int index) => !Has(index, Guided) ? 0 : !Has(index, Manual) ? 1 :
            Independent(index) && Has(index, Quiz) ? 3 : 2;
        public int TotalStars
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Count; i++) sum += Stars(i);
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
                while (count < Order.Count && Has(Order[count], Quiz)) count++;
                return count;
            }
        }

        public bool Finished => Solved == Order.Count;
        public int Question => Next == Count && !Finished ? Order[Solved] : -1;
        public bool Answer(int index)
        {
            if (index < 0 || index != Question) return false;
            Mark(index, Quiz);
            return true;
        }
    }

    // Снимок для общей карты. Считаем только доступные главы, включая текущую.
    public sealed class HikeProgress
    {
        internal const string IntroKey = "CaveGame.EchoIntro.v1";

        public static void ResetSave(System.Action<string> deleteKey)
        {
            foreach (var chapter in HikeChapter.All) deleteKey(chapter.SaveKey);
            deleteKey(IntroKey);
        }

        private readonly CampProgress[] _chapters;
        public HikeChapter Current { get; }
        public int Knots { get; }
        public int Total { get; }
        public int Stars { get; }

        public HikeProgress(System.Func<HikeChapter, CampProgress> load)
        {
            _chapters = HikeChapter.All.Select(load).ToArray();
            var last = HikeChapter.Unlocked(_chapters);
            Current = _chapters[last.Number - 1].Finished ? null : last;
            foreach (var progress in _chapters)
            {
                Total += progress.Chapter.Lessons.Count;
                if (!CanOpen(progress.Chapter)) continue;
                Knots += progress.Next;
                Stars += progress.TotalStars;
            }
        }

        public bool CanOpen(HikeChapter chapter) => Current == null || chapter.Number <= Current.Number;
        public int StarsFor(HikeChapter chapter) => CanOpen(chapter) ? _chapters[chapter.Number - 1].TotalStars : 0;
    }

    internal static class CampSave
    {
        public static HikeChapter Latest() => HikeChapter.Unlocked(HikeChapter.All.Select(Load).ToArray());

        public static CampProgress Load(HikeChapter chapter = null)
        {
            chapter ??= HikeChapter.Camp;
            return new CampProgress(PlayerPrefs.GetInt(chapter.SaveKey, 0), chapter);
        }

        public static void Write(CampProgress progress)
        {
            PlayerPrefs.SetInt(progress.Chapter.SaveKey, progress.Data);
            PlayerPrefs.Save();
        }
    }
}
