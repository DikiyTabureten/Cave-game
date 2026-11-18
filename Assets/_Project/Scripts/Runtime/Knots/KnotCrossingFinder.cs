using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Ищет перехлёсты узла и раздаёт им слои. Ведомый участок — шаг хода по точкам; уложенный — его же
    /// раньше пройденная часть, более ранний ход по точкам любой пряди, коренная часть любой пряди, опора-отрезок
    /// или контур опоры-кольца (карабин, кольцо).
    /// Слои — строгое чередование «над/под» вдоль каждой пряди или явно заданные для каждого шага.
    /// </summary>
    public static class KnotCrossingFinder
    {
        // Точки ближе этого считаются одной: стык шага с концом предыдущего участка пряди.
        private const float JointDistance = 1e-4f;

        private sealed class Part
        {
            public string StrandId;
            public int StepIndex;
            public Polyline Line;
            // Участок лежит двумя ушами на таком расстоянии от пути; 0 — ушей нет.
            public float EarOffset;
        }

        /// <summary>Проход пряди через пересечение: какой участок и где вдоль него.</summary>
        private readonly struct Pass
        {
            public readonly int Crossing;
            public readonly bool IsMoving;
            public readonly int Part;
            public readonly float Distance;

            public Pass(int crossing, bool isMoving, int part, float distance)
            {
                Crossing = crossing;
                IsMoving = isMoving;
                Part = part;
                Distance = distance;
            }
        }

        /// <param name="segments">Для каждого шага — его путь, если это ход по точкам, иначе null.</param>
        /// <param name="stepLayers">
        /// null — слои чередуются автоматически (пересекать опоры тогда нельзя). Иначе для каждого шага — слои
        /// его пересечений по порядку вдоль шага (true — НАД) или null, если пересечений у шага нет.
        /// </param>
        public static List<KnotCrossing> Find(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps,
            IReadOnlyList<IReadOnlyList<Vector2>> segments, IReadOnlyList<AnchorDefinition> anchors,
            IReadOnlyList<IReadOnlyList<bool>> stepLayers)
        {
            CollectParts(strands, steps, segments, out var standing, out var traces);

            var crossings = FindRopeCrossings(standing, traces);
            var anchorCrossings = FindAnchorCrossings(standing, traces, anchors);
            var ringCrossings = FindRingCrossings(traces, anchors);

            if (stepLayers == null)
            {
                AssignAlternatingLayers(crossings, steps, requireAlternation: true);
                if (anchorCrossings.Count > 0)
                {
                    throw new InvalidOperationException("Верёвка пересекает опору: слои над/под нужно задать явно.");
                }
                // Сквозь кольцо слои известны сами: над одной его стороной, под другой.
                crossings.AddRange(ringCrossings);
                Sort(crossings);
                return crossings;
            }

            AssignAlternatingLayers(crossings, steps, requireAlternation: false);
            crossings.AddRange(anchorCrossings);
            crossings.AddRange(ringCrossings);
            ApplyLayers(crossings, stepLayers);
            Sort(crossings);
            return crossings;
        }

        /// <summary>
        /// Те же пересечения, но слой каждого решает <paramref name="layerOf"/> (true — НАД): когда слои зависят от
        /// места, а не от порядка вдоль шага (ветка, идущая рядом с другой, повторяет её слои). Правилу приходит
        /// пересечение с уже найденным слоем кольца; у верёвки и опор-отрезков слой ещё не задан.
        /// </summary>
        public static List<KnotCrossing> FindWithLayerRule(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps,
            IReadOnlyList<IReadOnlyList<Vector2>> segments, IReadOnlyList<AnchorDefinition> anchors,
            Func<KnotCrossing, bool> layerOf)
        {
            CollectParts(strands, steps, segments, out var standing, out var traces);

            var crossings = FindRopeCrossings(standing, traces);
            crossings.AddRange(FindAnchorCrossings(standing, traces, anchors));
            crossings.AddRange(FindRingCrossings(traces, anchors));
            for (int i = 0; i < crossings.Count; i++)
            {
                var crossing = crossings[i];
                crossing.isOver = layerOf(crossing);
                crossings[i] = crossing;
            }
            Sort(crossings);
            return crossings;
        }

        private static void CollectParts(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps,
            IReadOnlyList<IReadOnlyList<Vector2>> segments, out List<Part> standing, out List<Part> traces)
        {
            standing = new List<Part>();
            foreach (var strand in strands)
            {
                // У неподвижной петли — обе ветви одной ломаной: пересечь петлю поперёк — два перехлёста.
                var line = strand.StandingLine();
                if (line != null && line.Count >= 2)
                {
                    standing.Add(new Part
                    {
                        StrandId = strand.id, StepIndex = KnotCrossing.StandingPart, Line = new Polyline(line)
                    });
                }
            }

            traces = new List<Part>();
            for (int i = 0; i < steps.Count; i++)
            {
                if (segments[i] == null || segments[i].Count < 2) continue;
                traces.Add(new Part
                {
                    StrandId = steps[i].strandId, StepIndex = i, Line = new Polyline(segments[i]),
                    EarOffset = LeadForms.EarOffsetAt(strands, steps, i)
                });
            }
        }

        /// <summary>
        /// Переписывает слои пересечений по явному списку: для шага k — по порядку вдоль шага.
        /// </summary>
        public static void ApplyLayers(List<KnotCrossing> crossings, IReadOnlyList<IReadOnlyList<bool>> stepLayers)
        {
            for (int step = 0; step < stepLayers.Count; step++)
            {
                var indices = new List<int>();
                for (int i = 0; i < crossings.Count; i++)
                {
                    if (crossings[i].stepIndex == step) indices.Add(i);
                }
                if (indices.Count == 0 && stepLayers[step] == null) continue;
                indices.Sort((a, b) => crossings[a].distance.CompareTo(crossings[b].distance));

                int given = stepLayers[step]?.Count ?? 0;
                if (indices.Count != given)
                {
                    throw new InvalidOperationException(
                        $"Шаг {step + 1}: в геометрии {indices.Count} пересечений, а слоёв задано {given}.");
                }

                for (int k = 0; k < indices.Count; k++)
                {
                    var crossing = crossings[indices[k]];
                    crossing.isOver = stepLayers[step][k];
                    crossings[indices[k]] = crossing;
                }
            }

            foreach (var crossing in crossings)
            {
                if (crossing.stepIndex >= stepLayers.Count)
                {
                    throw new InvalidOperationException($"Шаг {crossing.stepIndex + 1}: пересечение есть, а слои не заданы.");
                }
            }
        }

        private static List<KnotCrossing> FindRopeCrossings(List<Part> standing, List<Part> traces)
        {
            var crossings = new List<KnotCrossing>();
            for (int t = 0; t < traces.Count; t++)
            {
                var moving = traces[t];

                // С самим собой: уложенный — более ранний проход того же шага.
                foreach (var hit in moving.Line.FindSelfIntersections())
                {
                    crossings.Add(Crossing(moving, hit.SecondDistance, moving, hit.FirstDistance, hit.Position));
                }

                var laid = new List<Part>(standing);
                laid.AddRange(traces.GetRange(0, t));
                foreach (var other in laid)
                {
                    bool joined = other.StrandId == moving.StrandId &&
                                  Vector2.Distance(other.Line.End, moving.Line.Start) < JointDistance;
                    if (other.EarOffset > 0f && !joined)
                    {
                        AddEarCrossings(crossings, moving, other, BightEar.Left);
                        AddEarCrossings(crossings, moving, other, BightEar.Right);
                        continue;
                    }

                    foreach (var (distance, otherDistance, position) in moving.Line.FindIntersections(other.Line, joined))
                    {
                        crossings.Add(Crossing(moving, distance, other, otherDistance, position));
                    }
                }
            }
            return crossings;
        }

        /// <summary>
        /// Перехлёсты с осевой одного уха: у каждого уха свой слой. Место на уложенном — вдоль пути шага,
        /// по нему перехлёст находится в цепочке.
        /// </summary>
        private static void AddEarCrossings(List<KnotCrossing> crossings, Part moving, Part other, BightEar ear)
        {
            var earLine = FollowGeometry.Offset(other.Line, other.EarOffset * LeadForms.EarSign(ear));
            foreach (var (distance, _, position) in moving.Line.FindIntersections(earLine))
            {
                var crossing = Crossing(moving, distance, other, other.Line.ClosestDistance(position, 0f, other.Line.Length, out _),
                    position);
                crossing.otherEar = ear;
                crossings.Add(crossing);
            }
        }

        private static KnotCrossing Crossing(Part moving, float distance, Part other, float otherDistance, Vector2 position)
        {
            return new KnotCrossing
            {
                stepIndex = moving.StepIndex,
                distance = distance,
                otherStepIndex = other.StepIndex,
                otherStrandId = other.StrandId,
                otherDistance = otherDistance,
                position = position
            };
        }

        /// <summary>
        /// Пересечения ходов по точкам с осями опор-отрезков. Опоры-круги не пересекаются: верёвку обносят вокруг них.
        /// Слой (isOver) задаётся потом, вместе со слоями шагов.
        /// </summary>
        private static List<KnotCrossing> FindAnchorCrossings(List<Part> standing, List<Part> traces,
            IReadOnlyList<AnchorDefinition> anchors)
        {
            var crossings = new List<KnotCrossing>();
            if (anchors == null) return crossings;

            foreach (var anchor in anchors)
            {
                if (anchor.shape.kind != AnchorShapeKind.Segment) continue;

                foreach (var part in standing)
                {
                    var hits = part.Line.FindIntersections(anchor.shape.a, anchor.shape.b);
                    if (hits.Count > 0)
                    {
                        throw new InvalidOperationException(
                            $"Коренная часть пересекает опору «{anchor.id}» в {hits[0].position}: её нужно отодвинуть.");
                    }
                }

                foreach (var part in traces)
                {
                    foreach (var (distance, position) in part.Line.FindIntersections(anchor.shape.a, anchor.shape.b))
                    {
                        crossings.Add(new KnotCrossing
                        {
                            stepIndex = part.StepIndex,
                            distance = distance,
                            otherStepIndex = KnotCrossing.Anchor,
                            anchorId = anchor.id,
                            position = position
                        });
                    }
                }
            }
            return crossings;
        }

        /// <summary>
        /// Пересечения ходов по точкам с контуром опор-колец (<see cref="RingContour"/>): продетая верёвка идёт над
        /// одной стороной кольца и под другой, слои вдоль шага чередуются, первый — НАД. Явные слои шага их переписывают.
        /// Опоры-круги, в которые не продевают (столб), по-прежнему не пересекаются.
        /// </summary>
        private static List<KnotCrossing> FindRingCrossings(List<Part> traces, IReadOnlyList<AnchorDefinition> anchors)
        {
            var crossings = new List<KnotCrossing>();
            if (anchors == null) return crossings;

            foreach (var anchor in anchors)
            {
                if (!RingContour.IsRing(anchor)) continue;
                foreach (var part in traces)
                {
                    foreach (var hit in RingContour.Crossings(part.Line, anchor))
                    {
                        crossings.Add(new KnotCrossing
                        {
                            stepIndex = part.StepIndex,
                            distance = hit.Distance,
                            otherStepIndex = KnotCrossing.Anchor,
                            anchorId = anchor.id,
                            position = hit.Position,
                            isOver = hit.IsOver
                        });
                    }
                }
            }
            return crossings;
        }

        /// <summary>
        /// Раздаёт слои так, чтобы вдоль каждой пряди проходы чередовались: над, под, над… Пряди идут по порядку
        /// их первого хода по точкам. Прядь, которую пересекают уже размеченные, подстраивается под первое такое
        /// пересечение; иначе её первый проход — НАД.
        /// </summary>
        private static void AssignAlternatingLayers(List<KnotCrossing> crossings, IReadOnlyList<KnotStep> steps,
            bool requireAlternation)
        {
            // У каждого пересечения два прохода: ведомый и уложенный — каждый на своей пряди.
            var byStrand = new Dictionary<string, List<Pass>>();
            var order = new List<string>();
            for (int c = 0; c < crossings.Count; c++)
            {
                var crossing = crossings[c];
                Add(byStrand, order, steps[crossing.stepIndex].strandId,
                    new Pass(c, true, crossing.stepIndex, crossing.distance));
                Add(byStrand, order, crossing.otherStrandId,
                    new Pass(c, false, crossing.otherStepIndex, crossing.otherDistance));
            }

            int FirstTrace(string strand)
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    if (steps[i] is TraceStep && steps[i].strandId == strand) return i;
                }
                return int.MaxValue;
            }

            var ordered = new List<string>(order);
            ordered.Sort((a, b) =>
            {
                int byStep = FirstTrace(a).CompareTo(FirstTrace(b));
                return byStep != 0 ? byStep : order.IndexOf(a).CompareTo(order.IndexOf(b));
            });

            var movingOver = new bool?[crossings.Count];
            var otherOver = new bool?[crossings.Count];
            foreach (string strand in ordered)
            {
                var passes = byStrand[strand];
                passes.Sort((a, b) => a.Part != b.Part ? a.Part.CompareTo(b.Part) : a.Distance.CompareTo(b.Distance));

                // С какого слоя начать: по первому проходу, чей напарник уже размечен.
                bool startOver = true;
                for (int p = 0; p < passes.Count; p++)
                {
                    var pass = passes[p];
                    bool? partner = pass.IsMoving ? otherOver[pass.Crossing] : movingOver[pass.Crossing];
                    if (partner == null) continue;
                    bool over = !partner.Value;
                    startOver = p % 2 == 0 ? over : !over;
                    break;
                }

                for (int p = 0; p < passes.Count; p++)
                {
                    bool over = (p % 2 == 0) == startOver;
                    if (passes[p].IsMoving) movingOver[passes[p].Crossing] = over;
                    else otherOver[passes[p].Crossing] = over;
                }
            }

            for (int c = 0; c < crossings.Count; c++)
            {
                if (requireAlternation && movingOver[c] == otherOver[c])
                {
                    throw new InvalidOperationException(
                        $"Пересечение в {crossings[c].position} не удаётся сделать чередующимся над/под.");
                }

                var crossing = crossings[c];
                crossing.isOver = movingOver[c] ?? true;
                crossings[c] = crossing;
            }
        }

        private static void Add(Dictionary<string, List<Pass>> byStrand, List<string> order, string strand, Pass pass)
        {
            if (!byStrand.TryGetValue(strand, out var list))
            {
                list = new List<Pass>();
                byStrand[strand] = list;
                order.Add(strand);
            }
            list.Add(pass);
        }

        private static void Sort(List<KnotCrossing> crossings)
        {
            crossings.Sort((a, b) => a.stepIndex != b.stepIndex
                ? a.stepIndex.CompareTo(b.stepIndex)
                : a.distance.CompareTo(b.distance));
        }
    }
}
