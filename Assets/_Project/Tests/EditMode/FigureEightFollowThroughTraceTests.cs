using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Восьмёрка одним концом в «Обучении» (схема № 14): восьмёрка, продевание сквозь карабин и обратный путь рядом
    /// с первым проходом — всё ходами по точкам.
    /// </summary>
    public class FigureEightFollowThroughTraceTests
    {
        private const int Seed = 20261118;

        private const int EightSteps = 4;
        private const int ThroughStep = 4;
        private const int FirstReturnStep = 5;
        private const int ReturnSteps = 3;
        // Дальше этого вдоль верёвки — уже не своя соседняя ветка, а другая часть узла.
        private const float NeighbourWindow = 1.2f;

        private KnotDefinition _knot;
        private KnotDefinition _eight;

        [SetUp]
        public void SetUp()
        {
            _knot = FigureEightFollowThroughTraceRecipe.CreateDefinition();
            _eight = FigureEightRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
            Object.DestroyImmediate(_eight);
        }

        [Test]
        public void AllStepsAreTraces_WithHintsFromScheme()
        {
            Assert.AreEqual("Восьмёрка одним концом", _knot.displayName);
            CollectionAssert.IsEmpty(_knot.Validate());
            Assert.AreEqual(EightSteps + 1 + ReturnSteps, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep), "весь узел — ходы по точкам");
            CollectionAssert.AreEqual(
                new[]
                {
                    "Восьмёрка — не затягивай", "Восьмёрка — не затягивай", "Восьмёрка — не затягивай",
                    "Восьмёрка — не затягивай", "Обнеси опору", "Иди по своему следу",
                    "Не перескакивай на другую сторону", "Расправь и затяни"
                },
                _knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
        }

        [Test]
        public void ReusesFigureEightPath()
        {
            CollectionAssert.AreEqual(_eight.StandingPart, _knot.StandingPart);
            for (int i = 0; i < EightSteps; i++)
            {
                CollectionAssert.AreEqual(_eight.Trace(i).points, _knot.Trace(i).points, $"шаг {i + 1}");
            }
        }

        [Test]
        public void EightKeepsItsCrossings()
        {
            var own = _knot.crossings.Where(c => c.stepIndex < EightSteps).ToList();
            Assert.AreEqual(_eight.crossings.Count, own.Count);
            for (int i = 0; i < own.Count; i++)
            {
                Assert.AreEqual(_eight.crossings[i].isOver, own[i].isOver, $"перехлёст {i + 1}");
                PolylineTests.AssertVector(_eight.crossings[i].position, own[i].position);
            }
        }

        [Test]
        public void StepsAreContinuous()
        {
            PolylineTests.AssertVector(_knot.StandingPart.Last(), _knot.Trace(0).points[0]);
            for (int i = 1; i < _knot.steps.Count; i++)
            {
                PolylineTests.AssertVector(_knot.Trace(i - 1).points.Last(), _knot.Trace(i).points[0]);
            }
        }

        [Test]
        public void ThroughCarabiner_CrossesContourTwice_WithOppositeLayers()
        {
            var crossings = _knot.crossings.Where(c => c.stepIndex == ThroughStep).OrderBy(c => c.distance).ToArray();
            Assert.AreEqual(2, crossings.Length, "сквозь кольцо — два пересечения контура, других на этом шаге нет");
            Assert.IsTrue(crossings.All(c => c.IsAnchor));
            Assert.AreNotEqual(crossings[0].isOver, crossings[1].isOver, "над одной стороной кольца, под другой");

            var carabiner = _knot.anchors.Single();
            Assert.AreEqual(AnchorKind.Carabiner, carabiner.kind);
            Assert.IsTrue(RingContour.IsRing(carabiner));
            Assert.AreEqual(crossings[0].anchorId, carabiner.id);
        }

        [Test]
        public void Carabiner_IsTheSameAsInSelfCheckVariant_WhichStaysWrapAndFollow()
        {
            var selfCheck = FigureEightFollowThroughRecipe.CreateDefinition();
            try
            {
                var theirs = selfCheck.anchors.Single();
                var ours = _knot.anchors.Single();
                Assert.AreEqual(theirs.id, ours.id);
                PolylineTests.AssertVector(theirs.shape.center, ours.shape.center);
                Assert.AreEqual(theirs.shape.radius, ours.shape.radius, 1e-5f);

                Assert.IsInstanceOf<WrapStep>(selfCheck.steps[EightSteps], "«Проверь себя»: обнос снаружи");
                var follow = (FollowStep)selfCheck.steps[EightSteps + 1];
                Assert.AreEqual(FollowSide.Any, follow.side);
            }
            finally
            {
                Object.DestroyImmediate(selfCheck);
            }
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void ReturnPath_LiesBesideFirstPass_OnTheGivenSide(FollowSide side)
        {
            var knot = FigureEightFollowThroughTraceRecipe.CreateDefinition(side);
            try
            {
                var lane = Lane(knot, side, out var reference);
                foreach (var point in ReturnPoints(knot))
                {
                    lane.ClosestDistance(point, 0f, lane.Length, out float gap);
                    Assert.Less(gap, 1e-3f, $"точка {point} не на дорожке");
                }

                PolylineTests.AssertVector(reference.Start + (lane.Start - reference.Start), knot.Trace(FirstReturnStep).points[0]);
                Assert.AreEqual(FigureEightFollowThroughTraceRecipe.LaneOffset, Vector2.Distance(lane[10], reference[10]), 1e-3f);

                Vector2 tangent = reference[11] - reference[9];
                Vector2 offset = lane[10] - reference[10];
                float cross = tangent.x * offset.y - tangent.y * offset.x;
                Assert.AreEqual(side == FollowSide.Left, cross > 0f, "дорожка на заданной стороне");
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void ReturnPath_RepeatsCrossingsOfTheFirstPass_WithSameLayers()
        {
            var rope = Rope(_knot);
            var passes = BasePasses(_knot, rope);
            var returnCrossings = ReturnCrossings(_knot).ToList();
            Assert.AreEqual(3 * _eight.crossings.Count, returnCrossings.Count,
                "на каждый перехлёст восьмёрки — три новых: новая × старая, старая × новая, новая × новая");

            foreach (var crossing in returnCrossings)
            {
                float neighbour = NeighbourDistance(_knot, FigureEightFollowThroughTraceRecipe.DefaultSide, crossing);
                var nearest = passes.OrderBy(p => Mathf.Abs(p.distance - neighbour)).First();
                Assert.Less(Mathf.Abs(nearest.distance - neighbour), NeighbourWindow, $"перехлёст в {crossing.position}");
                Assert.AreEqual(nearest.isOver, crossing.isOver, $"слой в {crossing.position} — как у соседней ветки");
            }
        }

        [Test]
        public void ReturnPath_DoesNotCrossItsOwnNeighbourBranch()
        {
            var rope = Rope(_knot);
            float standing = new Polyline(_knot.StandingPart).Length;
            foreach (var crossing in ReturnCrossings(_knot).Where(c => c.otherStepIndex < EightSteps))
            {
                float other = crossing.otherStepIndex == KnotCrossing.StandingPart
                    ? crossing.otherDistance
                    : standing + StepStart(_knot, crossing.otherStepIndex) + crossing.otherDistance;
                float neighbour = NeighbourDistance(_knot, FigureEightFollowThroughTraceRecipe.DefaultSide, crossing);
                Assert.Greater(Mathf.Abs(other - neighbour), NeighbourWindow / 2f,
                    $"в {crossing.position} обратный путь пересёк свою же соседнюю ветку (длина верёвки {rope.Length:0.0})");
            }
        }

        [Test]
        public void ReturnTolerance_IsNarrowerThanGapBetweenBranches()
        {
            for (int i = 0; i < ReturnSteps; i++)
            {
                Assert.AreEqual(FigureEightFollowThroughTraceRecipe.ReturnTolerance, _knot.Trace(FirstReturnStep + i).tolerance, 1e-5f);
            }
            Assert.Less(FigureEightFollowThroughTraceRecipe.ReturnTolerance, FigureEightFollowThroughTraceRecipe.LaneOffset);
            Assert.AreEqual(FigureEightRecipe.StepTolerance, _knot.Trace(0).tolerance, 1e-5f, "у восьмёрки допуск узла");
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void CanBeTiedOnNoisyTrajectory(FollowSide side)
        {
            var knot = FigureEightFollowThroughTraceRecipe.CreateDefinition(side);
            try
            {
                var session = new KnotSession(knot);
                var path = KnotTrajectories.Noisy(knot, knot.steps.Count, Seed);
                Assert.IsTrue(session.PointerDown(path[0]));
                for (int i = 1; i < path.Count; i++)
                {
                    session.PointerMove(path[i]);
                    Assert.IsFalse(session.IsDeviating, $"отклонение в точке {i}: {path[i]}");
                }

                Assert.AreEqual(KnotSessionState.Completed, session.State);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void TypicalMistake_SwitchingToTheOtherSideMidReturn_DoesNotPass()
        {
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(_knot.Trace(0).points[0]));
            for (int s = 0; s < FirstReturnStep; s++)
            {
                foreach (var point in _knot.Trace(s).points.Skip(1)) session.PointerMove(point);
            }
            Assert.AreEqual(FirstReturnStep, session.CurrentStepIndex);

            var lane = Lane(_knot, FigureEightFollowThroughTraceRecipe.DefaultSide, out var reference);
            int middle = lane.Count / 4;
            for (int i = 1; i < middle; i++) session.PointerMove(lane[i]);
            Assert.IsFalse(session.IsDeviating, "до перехода конец идёт по дорожке");

            bool deviated = false;
            for (int i = middle; i < lane.Count; i++)
            {
                // Та же дорожка по другую сторону ветки.
                session.PointerMove(2f * reference[i] - lane[i]);
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход на другую сторону подсвечивается");
            Assert.AreEqual(FirstReturnStep, session.CurrentStepIndex, "шаг не засчитан");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CrossingFinder_TakesLayersFromTheGivenRule(bool over)
        {
            var strands = new List<Strand>
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), new Vector2(2f, 0f) } }
            };
            var path = new List<Vector2> { new Vector2(0f, 1f), new Vector2(0f, -1f) };
            var steps = new List<KnotStep> { new TraceStep { strandId = "A", points = path } };

            var crossings = KnotCrossingFinder.FindWithLayerRule(strands, steps, new List<IReadOnlyList<Vector2>> { path }, null,
                _ => over);

            Assert.AreEqual(1, crossings.Count);
            Assert.AreEqual(over, crossings[0].isOver);
        }

        // Первый проход: коренная часть и шаги восьмёрки одной ломаной.
        private static Polyline Rope(KnotDefinition knot)
        {
            var points = new List<Vector2>(knot.StandingPart);
            for (int s = 0; s < EightSteps; s++) points.AddRange(knot.Trace(s).points.Skip(1));
            return new Polyline(points);
        }

        private static Polyline Lane(KnotDefinition knot, FollowSide side, out Polyline reference)
        {
            var rope = new List<Vector2>();
            var line = Rope(knot);
            for (int i = 0; i < line.Count; i++) rope.Add(line[i]);
            reference = FollowGeometry.Reference(rope, true, 0f, FigureEightFollowThroughTraceRecipe.StandingLeft);
            return FollowGeometry.Offset(reference, FigureEightFollowThroughTraceRecipe.LaneOffset * FollowGeometry.SideSign(side));
        }

        private static IEnumerable<Vector2> ReturnPoints(KnotDefinition knot)
        {
            for (int s = FirstReturnStep; s < knot.steps.Count; s++)
            {
                foreach (var point in knot.Trace(s).points) yield return point;
            }
        }

        private static IEnumerable<KnotCrossing> ReturnCrossings(KnotDefinition knot)
        {
            return knot.crossings.Where(c => c.stepIndex >= FirstReturnStep);
        }

        private static float StepStart(KnotDefinition knot, int step)
        {
            float start = 0f;
            for (int s = 0; s < step; s++) start += new Polyline(knot.Trace(s).points).Length;
            return start;
        }

        /// <summary>Оба прохода каждого перехлёста восьмёрки: где вдоль первого прохода и сверху ли он.</summary>
        private List<(float distance, bool isOver)> BasePasses(KnotDefinition knot, Polyline rope)
        {
            float standing = new Polyline(knot.StandingPart).Length;
            var passes = new List<(float distance, bool isOver)>();
            foreach (var crossing in knot.crossings.Where(c => c.stepIndex < EightSteps))
            {
                passes.Add((standing + StepStart(knot, crossing.stepIndex) + crossing.distance, crossing.isOver));
                float other = crossing.otherStepIndex == KnotCrossing.StandingPart
                    ? crossing.otherDistance
                    : standing + StepStart(knot, crossing.otherStepIndex) + crossing.otherDistance;
                passes.Add((other, !crossing.isOver));
            }
            Assert.LessOrEqual(passes.Max(p => p.distance), rope.Length + 1e-3f);
            return passes;
        }

        /// <summary>Где вдоль первого прохода лежит соседняя ветка обратного пути в месте перехлёста.</summary>
        private static float NeighbourDistance(KnotDefinition knot, FollowSide side, KnotCrossing crossing)
        {
            var lane = Lane(knot, side, out var reference);
            float along = crossing.distance;
            for (int s = FirstReturnStep; s < crossing.stepIndex; s++) along += new Polyline(knot.Trace(s).points).Length;
            return Rope(knot).Length - lane.MapDistance(along, reference);
        }
    }
}
