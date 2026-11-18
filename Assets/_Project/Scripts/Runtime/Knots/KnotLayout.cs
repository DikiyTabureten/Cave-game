using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Уложенная по данным верёвка всех прядей, разбитая на «цепочки» — непрерывные ломаные. Цепочка — коренная часть
    /// пряди и/или её ходы по точкам подряд, пока между ними нет обмотки или повтора пути этой пряди (их рисуют свои
    /// представления). Переводит «шаг + расстояние внутри шага» в расстояние вдоль цепочки и обратно.
    /// Цепочка 0 — главная прядь от начала коренной части: с ней работают старые методы (<see cref="Rope"/> и т. п.).
    /// </summary>
    public sealed class KnotLayout
    {
        // Точки ближе этого считаются одной: стык шагов.
        private const float JointDistance = 1e-4f;

        /// <summary>Участок цепочки: коренная часть или шаг.</summary>
        public readonly struct ChainPart
        {
            /// <summary>Индекс шага или <see cref="KnotCrossing.StandingPart"/>.</summary>
            public readonly int StepIndex;
            public readonly float Start;
            public readonly float Length;

            public ChainPart(int stepIndex, float start, float length)
            {
                StepIndex = stepIndex;
                Start = start;
                Length = length;
            }

            public float End => Start + Length;
        }

        public sealed class Chain
        {
            public string StrandId;
            public Polyline Rope;
            public List<ChainPart> Parts = new List<ChainPart>();

            public bool HasStanding => Parts.Count > 0 && Parts[0].StepIndex == KnotCrossing.StandingPart;

            /// <summary>Есть ли в цепочке шаги, а не только коренная часть.</summary>
            public bool HasSteps => Parts.Exists(p => p.StepIndex != KnotCrossing.StandingPart);
        }

        /// <summary>Как рисуется перехлёст: где верхний участок, когда он появляется и какой он длины.</summary>
        public readonly struct CrossingDraw
        {
            public readonly KnotCrossing Crossing;
            public readonly string UpperStrandId;
            /// <summary>Шаг верхнего участка или <see cref="KnotCrossing.StandingPart"/>.</summary>
            public readonly int UpperStep;
            public readonly int UpperChain;
            /// <summary>Центр верхнего участка вдоль его цепочки.</summary>
            public readonly float UpperDistance;
            public readonly int MovingChain;
            /// <summary>Где вдоль своей цепочки ведомая прядь проходит пересечение.</summary>
            public readonly float MovingDistance;
            public readonly float HalfLength;

            public CrossingDraw(KnotCrossing crossing, string upperStrandId, int upperStep, int upperChain, float upperDistance,
                int movingChain, float movingDistance, float halfLength)
            {
                Crossing = crossing;
                UpperStrandId = upperStrandId;
                UpperStep = upperStep;
                UpperChain = upperChain;
                UpperDistance = upperDistance;
                MovingChain = movingChain;
                MovingDistance = movingDistance;
                HalfLength = halfLength;
            }
        }

        private readonly List<Chain> _chains = new List<Chain>();
        // Где лежит каждый участок: (прядь, шаг) → (цепочка, участок).
        private readonly Dictionary<(string, int), (int chain, int part)> _index = new Dictionary<(string, int), (int, int)>();

        public KnotLayout(KnotDefinition knot) : this(knot.strands, knot.steps)
        {
        }

        public KnotLayout(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps)
        {
            foreach (var strand in strands)
            {
                var points = new List<Vector2>();
                var parts = new List<(int step, int count)>();
                bool afterTip = false;
                // Неподвижная петля — обе ветви и полукруг одной ломаной: так она и рисуется двойной линией.
                var standing = strand.StandingLine();
                if (standing != null && standing.Count >= 2)
                {
                    points.AddRange(standing);
                    parts.Add((KnotCrossing.StandingPart, standing.Count));
                }

                for (int i = 0; i < steps.Count; i++)
                {
                    if (steps[i].strandId != strand.id) continue;
                    if (!(steps[i] is TraceStep trace) || trace.points == null || trace.points.Count < 2)
                    {
                        // Обмотка, повтор пути: дальше пряди — новая цепочка.
                        Flush(strand.id, points, parts);
                        continue;
                    }

                    // Ведение кончика — отдельная линия: уши остаются на месте, следующий шаг продолжает их, а не кончик.
                    if (trace.leadTip || afterTip ||
                        (points.Count > 0 && Vector2.Distance(points[points.Count - 1], trace.points[0]) > JointDistance))
                    {
                        Flush(strand.id, points, parts);
                    }
                    afterTip = trace.leadTip;
                    parts.Add((i, trace.points.Count));
                    points.AddRange(trace.points);
                }
                Flush(strand.id, points, parts);
            }
        }

        public IReadOnlyList<Chain> Chains => _chains;

        /// <summary>Главная прядь от начала коренной части и её ходы по точкам подряд (цепочка 0).</summary>
        public Polyline Rope => _chains[0].Rope;

        public Polyline StandingPart => new Polyline(CopyPart(0, 0));

        /// <summary>Сколько шагов в цепочке 0, кроме коренной части.</summary>
        public int StepCount => _chains[0].Parts.Count - (_chains[0].HasStanding ? 1 : 0);

        /// <summary>Цепочка и расстояние вдоль неё для места на участке; false — участок не уложен в цепочки.</summary>
        public bool TryLocate(string strandId, int stepIndex, float distance, out int chain, out float chainDistance)
        {
            if (_index.TryGetValue((strandId, stepIndex), out var at))
            {
                chain = at.chain;
                chainDistance = _chains[at.chain].Parts[at.part].Start + distance;
                return true;
            }

            chain = -1;
            chainDistance = 0f;
            return false;
        }

        /// <summary>Участок цепочки, на котором лежит расстояние (шаг или коренная часть).</summary>
        public int StepAt(int chain, float chainDistance)
        {
            var parts = _chains[chain].Parts;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                if (chainDistance >= parts[i].Start) return parts[i].StepIndex;
            }
            return parts[0].StepIndex;
        }

        /// <summary>Расстояние вдоль цепочки 0 (главной пряди) для места на её участке.</summary>
        /// <param name="stepIndex">Индекс шага или <see cref="KnotCrossing.StandingPart"/>.</param>
        public float ToRopeDistance(int stepIndex, float distance)
        {
            foreach (var part in _chains[0].Parts)
            {
                if (part.StepIndex == stepIndex) return part.Start + distance;
            }
            throw new System.ArgumentException($"Шаг {stepIndex + 1} не лежит на главной цепочке.", nameof(stepIndex));
        }

        /// <summary>
        /// Где вдоль главной цепочки лежит верхний участок перехлёста — тот, что рисуется поверх.
        /// Для пересечения с опорой имеет смысл, только если верёвка проходит над ней.
        /// </summary>
        public float UpperRopeDistance(KnotCrossing crossing)
        {
            if (crossing.IsAnchor && !crossing.isOver)
            {
                throw new System.ArgumentException("Верёвка проходит под опорой: верхний участок — сама опора.", nameof(crossing));
            }

            return crossing.isOver
                ? ToRopeDistance(crossing.stepIndex, crossing.distance)
                : ToRopeDistance(crossing.otherStepIndex, crossing.otherDistance);
        }

        /// <summary>
        /// Перехлёсты, поверх которых что-то рисуется (верёвка под опорой не в счёт: опора и так выше), по порядку данных.
        /// Длина верхнего участка ограничена соседними проходами на той же цепочке.
        /// </summary>
        public List<CrossingDraw> DrawableCrossings(KnotDefinition knot, float maxHalf, float ropeWidth)
        {
            var located = new List<(KnotCrossing crossing, int movingChain, float moving, int otherChain, float other)>();
            var passes = new Dictionary<int, List<float>>();
            foreach (var crossing in knot.crossings)
            {
                if (!TryLocate(knot.MovingStrandOf(crossing), crossing.stepIndex, crossing.distance,
                        out int movingChain, out float moving)) continue;
                int otherChain = -1;
                float other = 0f;
                if (!crossing.IsAnchor &&
                    !TryLocate(knot.OtherStrandOf(crossing), crossing.otherStepIndex, crossing.otherDistance,
                        out otherChain, out other)) continue;

                located.Add((crossing, movingChain, moving, otherChain, other));
                AddPass(passes, movingChain, moving);
                if (!crossing.IsAnchor) AddPass(passes, otherChain, other);
            }

            var result = new List<CrossingDraw>();
            foreach (var (crossing, movingChain, moving, otherChain, other) in located)
            {
                if (crossing.IsAnchor && !crossing.isOver) continue;
                int upperChain = crossing.isOver ? movingChain : otherChain;
                float upper = crossing.isOver ? moving : other;
                float half = Mathf.Max(CrossingBridge.HalfLength(upper, passes[upperChain], maxHalf, ropeWidth),
                    BightCoverHalf(knot, crossing, upper, ropeWidth));
                result.Add(new CrossingDraw(crossing, _chains[upperChain].StrandId, StepAt(upperChain, upper), upperChain, upper,
                    movingChain, moving, half));
            }
            return result;
        }

        /// <summary>
        /// Пересечения настоящих линий в перехлёсте: у ведомой петли две ветви, поэтому перехлёст её осевой
        /// раскрывается в четыре пересечения с другой петлёй и в два — с одиночной прядью или опорой. Слой у всех общий.
        /// </summary>
        public List<BightLineCrossing> LineCrossings(KnotDefinition knot, KnotCrossing crossing)
        {
            var none = new List<BightLineCrossing>();
            string movingId = knot.MovingStrandOf(crossing);
            if (!TryLocate(movingId, crossing.stepIndex, crossing.distance, out int movingChain, out float moving)) return none;

            Polyline other;
            float otherDistance;
            float otherHalfGap = 0f;
            float otherEarOffset = 0f;
            if (crossing.IsAnchor)
            {
                other = AnchorLine(knot.FindAnchor(crossing.anchorId));
                if (other == null) return none;
                otherDistance = other.ClosestDistance(crossing.position, 0f, other.Length, out _);
            }
            else
            {
                string otherId = knot.OtherStrandOf(crossing);
                if (!TryLocate(otherId, crossing.otherStepIndex, crossing.otherDistance, out int otherChain, out otherDistance))
                {
                    return none;
                }
                other = _chains[otherChain].Rope;
                otherHalfGap = LineHalfGap(knot, otherId, crossing.otherStepIndex);
                otherEarOffset = LeadForms.EarOffsetAt(knot.strands, knot.steps, crossing.otherStepIndex);
            }

            return BightCrossings.Expand(_chains[movingChain].Rope, moving, LineHalfGap(knot, movingId, crossing.stepIndex),
                other, otherDistance, otherHalfGap, crossing.isOver,
                LeadForms.EarOffsetAt(knot.strands, knot.steps, crossing.stepIndex), otherEarOffset, crossing.otherEar);
        }

        /// <summary>
        /// Полуширина линии на осевой: у изгиба на этом участке — до ветви. Неподвижная петля уже лежит двумя ветвями.
        /// </summary>
        private static float LineHalfGap(KnotDefinition knot, string strandId, int stepIndex)
        {
            return LeadForms.HalfGapAt(knot.strands, knot.steps, strandId, stepIndex);
        }

        private static Polyline AnchorLine(AnchorDefinition anchor)
        {
            if (anchor == null) return null;
            if (anchor.shape.kind == AnchorShapeKind.Segment) return new Polyline(new[] { anchor.shape.a, anchor.shape.b });
            return RingContour.IsRing(anchor) ? RingContour.Contour(anchor.shape) : null;
        }

        /// <summary>
        /// Какой длины должен быть верхний участок, чтобы закрыть все пересечения линий с ведомой петлёй; 0 — петли в перехлёсте нет.
        /// </summary>
        private float BightCoverHalf(KnotDefinition knot, KnotCrossing crossing, float upper, float ropeWidth)
        {
            bool hasBight = LineHalfGap(knot, knot.MovingStrandOf(crossing), crossing.stepIndex) > 0f ||
                            (!crossing.IsAnchor &&
                             LineHalfGap(knot, knot.OtherStrandOf(crossing), crossing.otherStepIndex) > 0f);
            if (!hasBight) return 0f;

            float cover = 0f;
            foreach (var line in LineCrossings(knot, crossing))
            {
                float along = crossing.isOver ? line.MovingDistance : line.OtherDistance;
                cover = Mathf.Max(cover, Mathf.Abs(along - upper) + ropeWidth);
            }
            return cover;
        }

        private static void AddPass(Dictionary<int, List<float>> passes, int chain, float distance)
        {
            if (!passes.TryGetValue(chain, out var list)) passes[chain] = list = new List<float>();
            list.Add(distance);
        }

        private List<Vector2> CopyPart(int chain, int part)
        {
            var result = new List<Vector2>();
            var range = _chains[chain].Parts[part];
            _chains[chain].Rope.CopyRange(range.Start, range.End, result);
            return result;
        }

        /// <summary>Закрывает цепочку из накопленных участков. Первая точка шага — последняя предыдущего: не дублируем.</summary>
        private void Flush(string strandId, List<Vector2> points, List<(int step, int count)> parts)
        {
            if (parts.Count == 0)
            {
                points.Clear();
                return;
            }

            var rope = new List<Vector2>();
            var chain = new Chain { StrandId = strandId };
            int read = 0;
            for (int k = 0; k < parts.Count; k++)
            {
                int skip = rope.Count > 0 ? 1 : 0;
                float start = rope.Count > 0 ? Length(rope) : 0f;
                for (int i = read + skip; i < read + parts[k].count; i++) rope.Add(points[i]);
                read += parts[k].count;
                chain.Parts.Add(new ChainPart(parts[k].step, start, 0f));
            }

            chain.Rope = new Polyline(rope);
            for (int k = 0; k < chain.Parts.Count; k++)
            {
                float start = chain.Parts[k].Start;
                float end = k + 1 < chain.Parts.Count ? chain.Parts[k + 1].Start : chain.Rope.Length;
                chain.Parts[k] = new ChainPart(chain.Parts[k].StepIndex, start, end - start);
                _index[(strandId, chain.Parts[k].StepIndex)] = (_chains.Count, k);
            }
            _chains.Add(chain);

            points.Clear();
            parts.Clear();
        }

        private static float Length(List<Vector2> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++) length += Vector2.Distance(points[i - 1], points[i]);
            return length;
        }
    }
}
