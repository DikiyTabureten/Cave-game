using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Что ведёт игрок на шаге пряди.</summary>
    public enum LeadForm
    {
        /// <summary>Конец верёвки: одиночная линия.</summary>
        End,

        /// <summary>Изгиб сложенной вдвое верёвки: двойная линия.</summary>
        Bight
    }

    /// <summary>
    /// Как меняется способ ведения пряди вдоль шагов: всё следует из данных узла (<see cref="TraceStep.asBight"/>).
    /// </summary>
    public static class LeadForms
    {
        /// <summary>С чего прядь начинается: ведомая петля — с изгиба, остальные — с конца.</summary>
        public static LeadForm Start(Strand strand)
        {
            return strand != null && strand.IsMovingBight ? LeadForm.Bight : LeadForm.End;
        }

        /// <summary>Способ ведения на шаге <paramref name="index"/>.</summary>
        public static LeadForm At(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps, int index)
        {
            string strandId = steps[index].strandId;
            var form = Start(Find(strands, strandId));
            for (int i = 0; i <= index; i++)
            {
                if (steps[i].strandId == strandId && steps[i] is TraceStep trace && trace.asBight) form = LeadForm.Bight;
            }
            return form;
        }

        /// <summary>Есть ли у пряди смена способа ведения.</summary>
        public static bool Changes(string strandId, IReadOnlyList<KnotStep> steps)
        {
            return SwitchBefore(steps, strandId, steps.Count) >= 0;
        }

        /// <summary>Последняя смена пряди раньше шага <paramref name="index"/>; −1 — смены не было.</summary>
        public static int SwitchBefore(IReadOnlyList<KnotStep> steps, string strandId, int index)
        {
            for (int i = Mathf.Min(index, steps.Count) - 1; i >= 0; i--)
            {
                if (steps[i].strandId == strandId && steps[i] is TraceStep trace && trace.asBight) return i;
            }
            return -1;
        }

        /// <summary>Где лежит зафиксированный кончик пряди на шаге <paramref name="index"/>; null — смены ещё не было.</summary>
        public static Vector2? PinnedTip(IReadOnlyList<KnotStep> steps, string strandId, int index)
        {
            int change = SwitchBefore(steps, strandId, index + 1);
            return change >= 0 ? ((TraceStep)steps[change]).PinnedTipPoint() : (Vector2?)null;
        }

        /// <summary>Полуширина линии на участке пряди: у изгиба — до ветви, у одиночной линии — 0.</summary>
        /// <param name="stepIndex">Индекс шага или <see cref="KnotCrossing.StandingPart"/>.</param>
        public static float HalfGapAt(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps, string strandId, int stepIndex)
        {
            var strand = Find(strands, strandId);
            if (strand == null) return 0f;
            var form = stepIndex >= 0 ? At(strands, steps, stepIndex) : Start(strand);
            return form == LeadForm.Bight ? strand.bightHalfGap : 0f;
        }

        private static Strand Find(IReadOnlyList<Strand> strands, string strandId)
        {
            foreach (var strand in strands)
            {
                if (strand.id == strandId) return strand;
            }
            return null;
        }
    }
}
