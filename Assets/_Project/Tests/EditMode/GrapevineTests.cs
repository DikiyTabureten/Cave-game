using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>Общее для тестов грейпвайна: сгенерированные траектории с шумом (фиксированный seed).</summary>
    internal static class GrapevineTrajectory
    {
        public const int Seed = 20261118;

        /// <summary>Точки пути, сдвинутые поперёк на случайную величину до <paramref name="amplitude"/>; концы — без шума.</summary>
        public static List<Vector2> Noisy(IReadOnlyList<Vector2> points, float amplitude, System.Random random)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector2 normal = new Vector2(-along.y, along.x).normalized;
                bool edge = i == 0 || i == points.Count - 1;
                float offset = edge ? 0f : ((float)random.NextDouble() * 2f - 1f) * amplitude;
                result.Add(points[i] + normal * offset);
            }
            return result;
        }

        /// <summary>Ведёт кончик по пунктиру обмотки с шумом, пока шаг не сменится.</summary>
        public static void FollowGuide(KnotSession session, System.Random random)
        {
            int step = session.CurrentStepIndex;
            var guide = session.CurrentPath;
            Assert.IsNotNull(guide, $"шаг {step + 1}: у обмотки нет пунктира");
            for (float d = 0.05f; d <= guide.Length && session.CurrentStepIndex == step; d += 0.05f)
            {
                Vector2 along = guide.PointAt(d + 0.05f) - guide.PointAt(d - 0.05f);
                Vector2 normal = new Vector2(-along.y, along.x).normalized;
                float offset = ((float)random.NextDouble() * 2f - 1f) * 0.1f;
                session.PointerMove(guide.PointAt(d) + normal * offset);
                Assert.IsFalse(session.IsDeviating, $"шаг {step + 1}: отклонение от пунктира, {d:0.00}");
            }
        }

        /// <summary>Ведёт кончик по ходу по точкам с шумом в трети допуска.</summary>
        public static void Trace(KnotSession session, TraceStep step, System.Random random)
        {
            foreach (var point in Noisy(step.points, step.tolerance / 3f, random).Skip(1))
            {
                session.PointerMove(point);
                Assert.IsFalse(session.IsDeviating, $"«{step.hint}»: отклонение в точке {point}");
            }
        }
    }

    /// <summary>
    /// Грейпвайн (схема № 10), «Обучение»: две верёвки внахлёст навстречу; каждая половина — два витка ходового
    /// конца вокруг обеих верёвок к своей коренной части и проход под витками. Вторая половина — первая,
    /// повёрнутая на 180° вокруг центра узла. Всё — ходом по точкам.
    /// </summary>
    public class GrapevineTests
    {
        private KnotDefinition _knot;

        [SetUp]
        public void SetUp()
        {
            _knot = GrapevineRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        private Strand StrandOf(string id) => _knot.strands.Single(s => s.id == id);

        [Test]
        public void TwoMovingStrands_SixTraceSteps_HintsFromScheme()
        {
            CollectionAssert.IsEmpty(_knot.Validate());
            Assert.AreEqual("Грейпвайн", _knot.displayName);
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
            CollectionAssert.AreEqual(new[] { "A", "B" }, _knot.strands.Select(s => s.id).ToArray());
            Assert.IsTrue(_knot.strands.All(s => !s.fixedOnly && !s.isBight));

            Assert.AreEqual(6, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep));
            CollectionAssert.AreEqual(new[] { "A", "A", "A", "B", "B", "B" }, _knot.steps.Select(s => s.strandId).ToArray());
            CollectionAssert.AreEqual(
                new[]
                {
                    "Два витка вокруг обеих", "Протяни под витками", "Затяни первую половину",
                    "Теперь вторая верёвка — так же", "Протяни под витками", "Сведи половинки вместе"
                },
                _knot.steps.Select(s => s.hint).ToArray());
        }

        [Test]
        public void StepsAreContinuous_FromTheirStrandEnds()
        {
            PolylineTests.AssertVector(StrandOf("A").startPath.Last(), _knot.Trace(0).points[0]);
            PolylineTests.AssertVector(StrandOf("B").startPath.Last(), _knot.Trace(3).points[0]);
            foreach (int i in new[] { 1, 2, 4, 5 })
            {
                PolylineTests.AssertVector(_knot.Trace(i - 1).points.Last(), _knot.Trace(i).points[0]);
            }
        }

        [Test]
        public void RopesLieSideBySide_EndsTowardEachOther()
        {
            var a = StrandOf("A").startPath;
            var b = StrandOf("B").startPath;
            Assert.Less(a[0].x, 0f, "коренная A — слева");
            Assert.Greater(b[0].x, 0f, "коренная B — справа");
            // В середине верёвки лежат рядом, ближе зазора пучка: витки обматывают их как одну.
            var lineB = new Polyline(b);
            lineB.ClosestDistance(new Vector2(0f, a[0].y), 0f, lineB.Length, out float gap);
            Assert.Less(gap, GrapevineRecipe.BundleGap);
            Assert.Greater(gap, 3f * new KnotVisualSettings().ropeWidth, "между верёвками видна щель шире верёвки");
        }

        [Test]
        public void SecondHalf_IsFirstHalfTurnedAroundTheCenter()
        {
            for (int i = 0; i < 3; i++)
            {
                var first = _knot.Trace(i).points;
                var second = _knot.Trace(i + 3).points;
                Assert.AreEqual(first.Count, second.Count, $"шаг {i + 4}");
                for (int k = 0; k < first.Count; k++) PolylineTests.AssertVector(GrapevineRecipe.Turn(first[k]), second[k]);
            }
        }

        [Test]
        public void TurnsGoTowardOwnStandingPart_AndHalvesMeetInTheMiddle()
        {
            // Витки A — там, где её путь пересекает коренную B: каждый следующий ближе к коренной A (левее).
            var bCrossings = _knot.crossings
                .Where(c => c.stepIndex == 0 && _knot.OtherStrandOf(c) == "B" && c.otherStepIndex == KnotCrossing.StandingPart)
                .OrderBy(c => c.distance).Select(c => c.position.x).ToArray();
            Assert.AreEqual(4, bCrossings.Length, "два витка — по два пересечения с B");
            Assert.Less(bCrossings[2], bCrossings[0], "второй виток ближе к коренной A");
            float ropeWidth = new KnotVisualSettings().ropeWidth;
            Assert.Greater(bCrossings[0] - bCrossings[1], 2f * ropeWidth, "между ветвями витка видна щель");
            Assert.Greater(bCrossings[1] - bCrossings[2], 2f * ropeWidth, "между витками видна щель");

            // Половины затянуты и сходятся: первая — справа от центра, вторая — слева, между ними меньше витка.
            float firstHalf = Enumerable.Range(0, 3).SelectMany(i => _knot.Trace(i).points).Min(p => p.x);
            float secondHalf = Enumerable.Range(3, 3).SelectMany(i => _knot.Trace(i).points).Max(p => p.x);
            Assert.Greater(firstHalf, 0f);
            Assert.Less(secondHalf, 0f);
            Assert.Less(firstHalf - secondHalf, 1.5f * (bCrossings[0] - bCrossings[2]), "меньше полутора витков");
        }

        [Test]
        public void OverUnder_FollowsScheme()
        {
            foreach (var (half, other) in new[] { (0, "B"), (3, "A") })
            {
                string own = half == 0 ? "A" : "B";
                // Два витка вокруг обеих верёвок: НАД обеими, ПОД обеими — дважды.
                AssertLayers(half, (true, own), (true, other), (false, other), (false, own),
                    (true, own), (true, other), (false, other), (false, own));
                // Под витками: НАД своей верёвкой — внутрь витков; ПОД каждой верхней половиной витка,
                // НАД нижней (она под верёвками).
                AssertLayers(half + 1, (true, own), (true, own), (false, own), (true, own), (false, own));
                // Хвост выходит НАД чужой верёвкой.
                AssertLayers(half + 2, (true, other));
            }

            var underTurns = _knot.crossings.Where(c => c.stepIndex == 1 && !c.isOver).ToArray();
            Assert.IsTrue(underTurns.All(c => c.otherStepIndex == 0), "под витками своего первого шага");
        }

        [Test]
        public void CanBeTiedOnNoisyTrajectory()
        {
            var session = new KnotSession(_knot);
            var random = new System.Random(GrapevineTrajectory.Seed);
            for (int s = 0; s < _knot.steps.Count; s++)
            {
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(_knot.Trace(s).points[0]), $"захват перед шагом {s + 1}");
                GrapevineTrajectory.Trace(session, _knot.Trace(s), random);
                if (s < _knot.steps.Count - 1) Assert.AreEqual(s + 1, session.CurrentStepIndex, $"шаг {s + 1} засчитан");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void SecondHalf_StartsWithGrabbingB()
        {
            var session = new KnotSession(_knot);
            Assert.IsFalse(session.PointerDown(StrandOf("B").startPath.Last()), "сначала вяжет A");
            Assert.AreEqual("B", session.WrongStrandId);
        }

        private void AssertLayers(int step, params (bool over, string other)[] expected)
        {
            var actual = _knot.crossings
                .Where(c => c.stepIndex == step)
                .OrderBy(c => c.distance)
                .Select(c => (c.isOver, _knot.OtherStrandOf(c)))
                .ToArray();
            CollectionAssert.AreEqual(expected, actual, $"шаг {step + 1}");
        }
    }

    /// <summary>
    /// Грейпвайн, «Проверь себя»: обмотка пучка (чужая верёвка + свой отрезок, два витка), продеть под витки,
    /// вывести конец; вторая половина — те же шаги, выведенные зеркальной обмоткой.
    /// </summary>
    public class GrapevineWrapTests
    {
        private const int WrapA = 0;
        private const int TuckA = 1;
        private const int WrapB = 3;

        private KnotDefinition _knot;

        [SetUp]
        public void SetUp()
        {
            _knot = GrapevineRecipe.CreateWrapDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        private WrapStep Wrap(int index) => (WrapStep)_knot.steps[index];

        [Test]
        public void Steps_WrapTuckTail_ForEachHalf_BundleCoversBothRopes()
        {
            CollectionAssert.IsEmpty(_knot.Validate());
            Assert.AreEqual("Грейпвайн", _knot.displayName);
            Assert.AreEqual(6, _knot.steps.Count);
            CollectionAssert.AreEqual(new[] { "A", "A", "A", "B", "B", "B" }, _knot.steps.Select(s => s.strandId).ToArray());

            foreach (var (wrap, other) in new[] { (WrapA, "B"), (WrapB, "A") })
            {
                var step = Wrap(wrap);
                Assert.AreEqual(2, step.turns);
                CollectionAssert.AreEqual(new[] { other }, step.TargetStrandIds(), "чужая верёвка");
                Assert.IsTrue(step.includeOwnStandingPart, "и свой отрезок — пучок");
                Assert.AreEqual(GrapevineRecipe.BundleGap, step.bundleGap);
                // Кончик на всём пунктире витков достаточно близко к пучку, чтобы движение учитывалось.
                Assert.Greater(step.reach, 2f);
                Assert.IsTrue(step.standingPartOnly);
                Assert.AreEqual(WrapAdvance.TowardPoint, step.advance, "витки идут к своей коренной");
                Assert.Greater(step.guidePoints.Count, 10);
                Assert.Greater(step.minSpacing, 0f);

                Assert.IsTrue(((TraceStep)_knot.steps[wrap + 1]).tuckUnderWraps, "продеть под витки");
                Assert.IsFalse(((TraceStep)_knot.steps[wrap + 2]).tuckUnderWraps);
            }
        }

        [Test]
        public void SecondWrap_IsDerivedFromFirst()
        {
            var a = Wrap(WrapA);
            var b = Wrap(WrapB);
            Assert.AreEqual(a.clockwise, b.clockwise, "поворот на 180° сохраняет направление витков");
            PolylineTests.AssertVector(GrapevineRecipe.Turn(a.advancePoint), b.advancePoint);
            Assert.AreEqual(a.guidePoints.Count, b.guidePoints.Count);
            for (int i = 0; i < a.guidePoints.Count; i++)
            {
                PolylineTests.AssertVector(GrapevineRecipe.Turn(a.guidePoints[i]), b.guidePoints[i]);
            }
        }

        [Test]
        public void GuideAndTraces_MatchTrainingGeometry()
        {
            var training = GrapevineRecipe.CreateDefinition();
            try
            {
                CollectionAssert.AreEqual(training.Trace(0).points, Wrap(WrapA).guidePoints, "пунктир витков — как в «Обучении»");
                CollectionAssert.AreEqual(training.strands[0].startPath, _knot.strands[0].startPath);
                CollectionAssert.AreEqual(training.strands[1].startPath, _knot.strands[1].startPath);
            }
            finally
            {
                Object.DestroyImmediate(training);
            }
        }

        [Test]
        public void CanBeTiedOnGeneratedTrajectory()
        {
            var session = new KnotSession(_knot);
            var random = new System.Random(GrapevineTrajectory.Seed);
            for (int s = 0; s < _knot.steps.Count; s++)
            {
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(session.EndPosition), $"захват перед шагом {s + 1}");
                if (_knot.steps[s] is WrapStep) GrapevineTrajectory.FollowGuide(session, random);
                else GrapevineTrajectory.Trace(session, (TraceStep)_knot.steps[s], random);

                if (s == WrapA || s == WrapB) Assert.IsNotNull(session.Rope.LastWrap(_knot.steps[s].strandId), "витки записаны");
                if (s < _knot.steps.Count - 1) Assert.AreEqual(s + 1, session.CurrentStepIndex, $"шаг {s + 1} засчитан");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
            foreach (int tuck in new[] { TuckA, WrapB + 1 })
            {
                var checker = (TuckChecker)session.Checker(tuck);
                Assert.AreEqual(2, checker.Crossings.Count, $"шаг {tuck + 1}: под обоими витками");
                Assert.IsTrue(checker.Crossings.All(c => !c.IsOver));
            }
        }

        [Test]
        public void SecondHalfTurns_AgainstTheirDirection_AreNotCounted()
        {
            // Витки B, идущие не к коренной B, а к середине узла (как у первой половины): отражение пунктира
            // относительно поперечной оси через середину витков. Без пунктира, чтобы считались только витки.
            var state = StateBeforeSecondHalf();
            var step = Wrap(WrapB);
            var guide = new List<Vector2>(step.guidePoints);
            step.guidePoints = new List<Vector2>();

            var correct = (WrapChecker)step.CreateChecker(Context);
            correct.Begin(state);
            Assert.AreEqual(StepStatus.Completed, Feed(correct, guide), "пунктир сам по себе засчитывается");

            float middle = MiddleOfTurns(correct);
            var reflected = guide.Select(p => new Vector2(2f * middle - p.x, p.y)).ToList();
            var wrong = (WrapChecker)step.CreateChecker(Context);
            wrong.Begin(state);

            Assert.AreNotEqual(StepStatus.Completed, Feed(wrong, reflected));
            Assert.Less(wrong.CompletedTurns, 2);
        }

        [Test]
        public void EndOverTheTurns_DoesNotCountTuck()
        {
            var session = new KnotSession(_knot);
            var random = new System.Random(GrapevineTrajectory.Seed);
            Assert.IsTrue(session.PointerDown(session.EndPosition));
            GrapevineTrajectory.FollowGuide(session, random);
            Assert.AreEqual(TuckA, session.CurrentStepIndex);

            // Конец проходит не внутри витков, а поверху: над верхними половинами витков, далеко от верёвок.
            var wrap = session.Rope.LastWrap("A");
            float from = wrap.Crossings.Min(c => c.Position.x) - 0.2f;
            float to = wrap.Crossings.Max(c => c.Position.x) + 0.2f;
            bool deviated = false;
            foreach (var point in _knot.Trace(TuckA).points.Skip(1))
            {
                bool overTurns = point.x > from && point.x < to && point.y < 0.3f;
                session.PointerMove(overTurns ? new Vector2(point.x, 1.1f) : point);
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreEqual(TuckA, session.CurrentStepIndex, "продевание не засчитано");
        }

        private static readonly StepCheckerContext Context = new StepCheckerContext(1f, 0.8f);

        /// <summary>Как лежат пряди перед второй половиной: для обмотки B важна только коренная часть A.</summary>
        private RopeState StateBeforeSecondHalf() => new RopeState(_knot.strands);

        private static float MiddleOfTurns(WrapChecker checker) =>
            (checker.Crossings.Min(c => c.Position.x) + checker.Crossings.Max(c => c.Position.x)) * 0.5f;

        private static StepStatus Feed(IStepChecker checker, IEnumerable<Vector2> points)
        {
            var status = StepStatus.InProgress;
            foreach (var point in points)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                if (status != StepStatus.InProgress) break;
            }
            return status;
        }
    }
}
