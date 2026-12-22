using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Выбор узла, который живёт между сценами: меню записывает, сцена вязки читает.
    /// </summary>
    public static class KnotSelection
    {
        /// <summary>Навигатор с выбранным узлом или null, если узел ещё не выбирали (сцену вязки открыли напрямую).</summary>
        public static KnotNavigator Navigator { get; private set; }

        /// <summary>Вкладка меню, из которой выбран узел: в неё же возвращаемся из сцены вязки.</summary>
        public static KnotMode Mode { get; private set; }
        public static int? CampLesson { get; private set; }
        public static HikeChapter Chapter { get; private set; }
        internal static bool ShowFirstStar { get; set; }
        internal static bool WithEcho { get; private set; }

        internal static void PracticeWithEcho(Cards.KnotCardEntry eight)
        {
            SelectCamp(eight, KnotMode.SelfCheck, HikeChapter.Camp);
            WithEcho = CampLesson == 0;
        }

        public static void SelectCamp(Cards.KnotCardEntry card, KnotMode mode, HikeChapter chapter = null)
        {
            chapter ??= HikeChapter.Camp;
            for (int i = 0; i < chapter.Lessons.Count; i++)
            {
                if (chapter.Lessons[i].Id != card.knotId) continue;
                Select(new[] { card.knot }, 0, mode);
                CampLesson = i;
                Chapter = chapter;
                return;
            }
            throw new System.ArgumentException($"Узел не входит в главу «{chapter.Name}».", nameof(card));
        }

        public static void Select(IReadOnlyList<KnotDefinition> knots, int index, KnotMode mode = KnotMode.Training)
        {
            Navigator = new KnotNavigator(knots, index);
            WithEcho = false;
            ShowFirstStar = false;
            CampLesson = null;
            Chapter = null;
            Mode = mode;
        }

        // Сбрасываем при каждом входе в Play Mode, даже если перезагрузка домена отключена.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Navigator = null;
            WithEcho = false;
            ShowFirstStar = false;
            CampLesson = null;
            Chapter = null;
            Mode = KnotMode.Training;
        }
    }
}
