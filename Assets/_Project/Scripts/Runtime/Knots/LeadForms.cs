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
        Bight,

        /// <summary>Изгиб изгиба: середина изгиба ведётся двумя ушами, каждое — двойная линия.</summary>
        Ears,

        /// <summary>Кончик, оставшийся у точки смены: двойная линия, уши неподвижны.</summary>
        Tip,

        /// <summary>Свободный конец после смены «конец → петля»: одиночная линия, изгиб неподвижен.</summary>
        Tail
    }

    /// <summary>Ухо изгиба изгиба: слева или справа от пути по ходу движения.</summary>
    public enum BightEar
    {
        None,
        Left,
        Right
    }

    /// <summary>
    /// Как меняется способ ведения пряди вдоль шагов: всё следует из данных узла
    /// (<see cref="TraceStep.asBight"/>, <see cref="TraceStep.leadTip"/>).
    /// </summary>
    public static class LeadForms
    {
        // Форма свободного хвоста: на сколько отрезков он разбит и какую долю пути идёт назад вдоль верёвки.
        private const int TailSegments = 16;
        private const float TailBendShare = 0.5f;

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
                if (steps[i].strandId != strandId || !(steps[i] is TraceStep trace) || !trace.asBight) continue;
                form = form == LeadForm.End ? LeadForm.Bight : LeadForm.Ears;
            }
            if (!(steps[index] is TraceStep current) || !current.leadTip) return form;
            return form == LeadForm.Ears ? LeadForm.Tip : LeadForm.Tail;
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

        /// <summary>Шаг, который вёл кончик пряди раньше шага <paramref name="index"/>; −1 — такого не было.</summary>
        public static int TipStepBefore(IReadOnlyList<KnotStep> steps, string strandId, int index)
        {
            for (int i = Mathf.Min(index, steps.Count) - 1; i >= 0; i--)
            {
                if (steps[i].strandId == strandId && steps[i] is TraceStep trace && trace.leadTip) return i;
            }
            return -1;
        }

        /// <summary>Перед шагом кончик его пряди уже зафиксирован сменой, а вести его ещё не вели.</summary>
        public static bool HasPinnedTipBefore(IReadOnlyList<KnotStep> steps, int index)
        {
            string strandId = steps[index].strandId;
            return SwitchBefore(steps, strandId, index) >= 0 && TipStepBefore(steps, strandId, index) < 0;
        }

        /// <summary>Ведут ли свободный конец пряди отдельным шагом: тогда сам по себе он не рисуется.</summary>
        public static bool HasLedTip(IReadOnlyList<KnotStep> steps, string strandId)
        {
            return TipStepBefore(steps, strandId, steps.Count) >= 0;
        }

        /// <summary>
        /// Где лежит неподвижный кончик пряди на шаге <paramref name="index"/>; null — смены ещё не было
        /// или кончик ведут на этом шаге. После ведения кончик лежит там, куда его довели.
        /// </summary>
        public static Vector2? PinnedTip(IReadOnlyList<KnotStep> steps, string strandId, int index)
        {
            if (index < steps.Count && steps[index].strandId == strandId && steps[index] is TraceStep current && current.leadTip)
            {
                return null;
            }

            int led = TipStepBefore(steps, strandId, index);
            if (led >= 0)
            {
                var points = ((TraceStep)steps[led]).points;
                return points[points.Count - 1];
            }

            int change = SwitchBefore(steps, strandId, index + 1);
            return change >= 0 ? ((TraceStep)steps[change]).PinnedTipPoint() : (Vector2?)null;
        }

        /// <summary>Откуда начинается ведение кончика на шаге <paramref name="index"/>.</summary>
        public static Vector2 TipStart(IReadOnlyList<KnotStep> steps, int index)
        {
            string strandId = steps[index].strandId;
            int change = SwitchBefore(steps, strandId, index);
            if (change < 0)
            {
                throw new System.InvalidOperationException($"Шаг {index + 1}: кончик пряди «{strandId}» ещё не зафиксирован.");
            }
            return ((TraceStep)steps[change]).PinnedTipPoint();
        }

        /// <summary>
        /// Линия свободного хвоста после смены «конец → петля»: хвост — продолжение той ветви изгиба, что ближе к кончику.
        /// Выходит из её начала назад вдоль пути и плавно отводится к зафиксированному кончику.
        /// </summary>
        public static List<Vector2> TailLine(TraceStep step, float halfGap)
        {
            Vector2 tip = step.PinnedTipPoint();
            Vector2 left = FollowGeometry.Offset(step.points, halfGap)[0];
            Vector2 right = FollowGeometry.Offset(step.points, -halfGap)[0];
            Vector2 start = Vector2.Distance(left, tip) <= Vector2.Distance(right, tip) ? left : right;
            Vector2 back = (step.points[0] - step.points[1]).normalized;
            Vector2 control = start + back * (Vector2.Distance(start, tip) * TailBendShare);

            var line = new List<Vector2>(TailSegments + 1);
            for (int i = 0; i <= TailSegments; i++)
            {
                float t = i / (float)TailSegments;
                float u = 1f - t;
                line.Add(u * u * start + 2f * u * t * control + t * t * tip);
            }
            return line;
        }

        /// <summary>Следующий шаг пряди, который ведёт ту же вершину; −1 — такого нет.</summary>
        public static int NextHeadStep(IReadOnlyList<KnotStep> steps, int index)
        {
            for (int i = index + 1; i < steps.Count; i++)
            {
                if (steps[i].strandId != steps[index].strandId || !(steps[i] is TraceStep trace)) continue;
                if (!trace.leadTip) return i;
            }
            return -1;
        }

        /// <summary>Полуширина линии на участке пряди: у изгиба и уха — до ветви, у одиночной линии — 0.</summary>
        /// <param name="stepIndex">Индекс шага или <see cref="KnotCrossing.StandingPart"/>.</param>
        public static float HalfGapAt(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps, string strandId, int stepIndex)
        {
            var strand = Find(strands, strandId);
            if (strand == null) return 0f;
            var form = stepIndex >= 0 ? At(strands, steps, stepIndex) : Start(strand);
            return form == LeadForm.End || form == LeadForm.Tail ? 0f : strand.bightHalfGap;
        }

        /// <summary>На каком расстоянии от пути лежат осевые ушей на шаге; 0 — на шаге нет ушей.</summary>
        public static float EarOffsetAt(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps, int stepIndex)
        {
            if (stepIndex < 0 || !(steps[stepIndex] is TraceStep trace)) return 0f;
            if (At(strands, steps, stepIndex) != LeadForm.Ears) return 0f;

            // Уши продолжаются и на шагах после смены: расстояние задано на самой смене.
            int change = SwitchBefore(steps, trace.strandId, stepIndex + 1);
            return ((TraceStep)steps[change]).earOffset;
        }

        /// <summary>Знак сдвига уха от пути: левое — положительный.</summary>
        public static float EarSign(BightEar ear) => ear == BightEar.Right ? -1f : 1f;

        /// <summary>Осевая уха на шаге: путь шага, сдвинутый вбок.</summary>
        public static List<Vector2> EarCenterline(TraceStep step, BightEar ear)
        {
            return FollowGeometry.Offset(step.points, step.earOffset * EarSign(ear));
        }

        /// <summary>Контур уха одной ломаной: обе ветви и полукруг на вершине.</summary>
        public static List<Vector2> EarOutline(TraceStep step, BightEar ear, float halfGap)
        {
            return BightGeometry.Outline(EarCenterline(step, ear), halfGap, out _);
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
