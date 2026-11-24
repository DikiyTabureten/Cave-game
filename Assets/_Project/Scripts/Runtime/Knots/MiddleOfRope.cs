using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Вязка серединой верёвки (австрийский проводник). Чистая логика для раннера и отрисовки:
    /// <list type="bullet">
    /// <item>слабина — от ведомой точки середины (<see cref="Strand.slackToStrandId"/>) прямой до второй коренной;</item>
    /// <item>изгиб на середине (<see cref="Strand.middleOf"/>) — участок, уложенный шагом другой пряди (окно), с первого шага
    /// изгиба ведётся вершиной, а у источника не рисуется. Изгиб всегда рисуется от основания (первой точки
    /// <see cref="Strand.startPath"/>) до вершины; если путь первого шага проходит через основание, до него изгиб
    /// складывается (вершина идёт к основанию), после — растёт вдоль пути.</item>
    /// </list>
    /// </summary>
    public static class MiddleOfRope
    {
        /// <summary>Первый шаг пряди; −1 — шагов нет.</summary>
        public static int FirstStepOf(IReadOnlyList<KnotStep> steps, string strandId)
        {
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i].strandId == strandId) return i;
            }
            return -1;
        }

        /// <summary>Изгиб на середине уже есть: его первый шаг начат (или узел завязан).</summary>
        public static bool HasBegun(IReadOnlyList<KnotStep> steps, Strand strand, int currentStep, bool completed)
        {
            if (completed) return true;
            int first = FirstStepOf(steps, strand.id);
            return first >= 0 && currentStep >= first;
        }

        /// <summary>
        /// Какой участок шага <paramref name="stepIndex"/> взят изгибом на середине и больше не рисуется у своей пряди.
        /// false — шаг целиком лежит (изгиб из него не брали или его первый шаг ещё не начат).
        /// </summary>
        public static bool TryTakenRange(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps, int stepIndex,
            int currentStep, bool completed, out float from, out float to)
        {
            foreach (var strand in strands)
            {
                if (!strand.IsMiddleBight || strand.middleOf.stepIndex != stepIndex) continue;
                if (!HasBegun(steps, strand, currentStep, completed)) continue;
                from = strand.middleOf.from;
                to = strand.middleOf.to;
                return true;
            }

            from = to = 0f;
            return false;
        }

        /// <summary>Где вдоль пути первого шага изгиба лежит его основание.</summary>
        public static float BaseDistance(Strand strand, TraceStep firstStep)
        {
            var path = new Polyline(firstStep.points);
            return path.ClosestDistance(strand.startPath[0], 0f, path.Length, out _);
        }

        /// <summary>
        /// Осевая изгиба на первом шаге: от основания (<paramref name="partStart"/> + <paramref name="baseDistance"/> вдоль
        /// <paramref name="rope"/>) до вершины (<paramref name="drawn"/>). Пока вершина не дошла до основания, осевая идёт
        /// по пути назад — окно складывается.
        /// </summary>
        public static void Centerline(Polyline rope, float partStart, float baseDistance, float drawn, List<Vector2> result)
        {
            float basePoint = partStart + baseDistance;
            if (drawn >= basePoint)
            {
                rope.CopyRange(basePoint, drawn, result);
                return;
            }

            rope.CopyRange(drawn, basePoint, result);
            result.Reverse();
        }

        /// <summary>Слабина пряди: от ведомой точки <paramref name="head"/> до конца второй коренной; null — слабины нет.</summary>
        public static List<Vector2> Slack(IReadOnlyList<Strand> strands, Strand strand, Vector2 head, RopeState state)
        {
            if (strand == null || !strand.HasSlack || !state.Has(strand.slackToStrandId)) return null;
            return new List<Vector2> { head, state.EndOf(strand.slackToStrandId) };
        }

        /// <summary>К этой пряди тянется слабина другой: это вторая коренная той же верёвки.</summary>
        public static bool IsSlackTarget(IReadOnlyList<Strand> strands, string strandId)
        {
            foreach (var strand in strands)
            {
                if (strand.HasSlack && strand.slackToStrandId == strandId) return true;
            }
            return false;
        }

        /// <summary>Проверки пряди: слабина и изгиб на середине.</summary>
        public static void Validate(KnotDefinition knot, Strand strand, List<string> errors)
        {
            if (strand.HasSlack)
            {
                var target = knot.FindStrand(strand.slackToStrandId);
                if (target == null || target == strand)
                {
                    errors.Add($"Прядь «{strand.id}»: слабина тянется к пряди «{strand.slackToStrandId}», " +
                               "а это должна быть другая прядь узла.");
                }
            }

            if (strand.middleOf == null || !strand.middleOf.IsSet) return;

            var source = strand.middleOf;
            string prefix = $"Прядь «{strand.id}»: изгиб на середине верёвки";
            if (!strand.IsMovingBight)
            {
                errors.Add($"{prefix} — только у ведомой петли (isBight без fixedOnly).");
                return;
            }

            int first = FirstStepOf(knot.steps, strand.id);
            bool sourceIsTrace = source.stepIndex >= 0 && source.stepIndex < knot.steps.Count &&
                                 knot.steps[source.stepIndex] is TraceStep sourceTrace &&
                                 sourceTrace.strandId == source.strandId && source.strandId != strand.id &&
                                 sourceTrace.points != null && sourceTrace.points.Count >= 2;
            if (!sourceIsTrace)
            {
                errors.Add($"{prefix}: шаг {source.stepIndex + 1} не ход по точкам пряди «{source.strandId}».");
                return;
            }

            float length = new Polyline(((TraceStep)knot.steps[source.stepIndex]).points).Length;
            if (source.from < 0f || source.to > length + 1e-4f || source.from >= source.to)
            {
                errors.Add($"{prefix}: участок [{source.from:0.00}; {source.to:0.00}] не лежит на пути шага " +
                           $"{source.stepIndex + 1} (длина {length:0.00}).");
            }
            if (first <= source.stepIndex || !(knot.steps[first] is TraceStep))
            {
                errors.Add($"{prefix}: первый шаг изгиба — ход по точкам, и он идёт после шага {source.stepIndex + 1}.");
            }
        }
    }
}
