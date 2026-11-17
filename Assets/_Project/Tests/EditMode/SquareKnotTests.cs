using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Прямой узел (схема № 6): оба полуузла вяжет конец A, прядь B неподвижна и лежит в итоговой форме.
    /// </summary>
    public class SquareKnotTests
    {
        private const int Seed = 20261118;

        private KnotDefinition _knot;

        [SetUp]
        public void SetUp()
        {
            _knot = SquareKnotRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        [Test]
        public void TwoStrands_AMoves_BIsFixedInFinalShape()
        {
            Assert.AreEqual("Прямой", _knot.displayName);
            CollectionAssert.IsEmpty(_knot.Validate());
            CollectionAssert.AreEqual(new[] { "A", "B" }, _knot.strands.Select(s => s.id).ToArray());
            Assert.IsFalse(_knot.strands[0].fixedOnly);
            Assert.IsTrue(_knot.strands[1].fixedOnly, "B лежит неподвижно");
            Assert.Greater(_knot.strands[1].startPath.Count, 10, "у B сразу итоговая форма");

            // Два полуузла и «затяни» — ход по точкам конца A; у B шагов нет.
            Assert.AreEqual(3, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep && s.strandId == "A"));
            foreach (var step in _knot.steps.Cast<TraceStep>())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(step.hint));
                Assert.Greater(step.points.Count, 10);
                Assert.Greater(step.tolerance, 0f);
            }
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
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
        public void EachHalfKnot_GoesOverBThenUnderB()
        {
            // Шаги 1 и 2 по схеме: «над B — и под B». Все перехлёсты — с прядью B.
            CollectionAssert.AreEqual(new[] { true, false }, Layers(0));
            CollectionAssert.AreEqual(new[] { true, false }, Layers(1));
            Assert.IsTrue(_knot.crossings.All(c => _knot.OtherStrandOf(c) == "B"));
        }

        [Test]
        public void SquareKnot_CanBeTiedOnNoisyTrajectory()
        {
            var session = new KnotSession(_knot);
            var path = Trajectory(_knot.steps.Count, Seed);
            Assert.IsTrue(session.PointerDown(path[0]));
            for (int i = 1; i < path.Count; i++)
            {
                session.PointerMove(path[i]);
                Assert.IsFalse(session.IsDeviating, $"отклонение в точке {i}: {path[i]}");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void GrabbingB_IsWrongStrand()
        {
            var session = new KnotSession(_knot);
            Assert.IsFalse(session.PointerDown(_knot.strands[1].startPath.Last()));
            Assert.AreEqual("B", session.WrongStrandId);
        }

        [Test]
        public void NotGranny_EachRopeLeavesOnTheSideOfItsStandingPart()
        {
            Vector2 center = Center();
            var a = _knot.strands[0];
            var b = _knot.strands[1];
            Vector2 aStanding = (a.startPath[0] - center).normalized;
            Vector2 aTail = (_knot.Trace(_knot.steps.Count - 1).points.Last() - center).normalized;
            Vector2 bStanding = (b.startPath[0] - center).normalized;
            Vector2 bTail = (b.startPath.Last() - center).normalized;

            Assert.Greater(Vector2.Dot(aStanding, aTail), 0.7f, "концы A выходят с разных сторон — бабий узел");
            Assert.Greater(Vector2.Dot(bStanding, bTail), 0.7f, "концы B выходят с разных сторон — бабий узел");
            Assert.Less(Vector2.Dot(aStanding, bStanding), 0f, "верёвки выходят навстречу друг другу");
        }

        [Test]
        public void LayersAlternateAlongEachStrand()
        {
            foreach (var strand in _knot.strands)
            {
                var passes = new List<(int part, float distance, bool over)>();
                foreach (var c in _knot.crossings)
                {
                    if (_knot.MovingStrandOf(c) == strand.id) passes.Add((c.stepIndex, c.distance, c.isOver));
                    if (_knot.OtherStrandOf(c) == strand.id) passes.Add((c.otherStepIndex, c.otherDistance, !c.isOver));
                }
                passes.Sort((x, y) => x.part != y.part ? x.part.CompareTo(y.part) : x.distance.CompareTo(y.distance));

                Assert.GreaterOrEqual(passes.Count, 4, $"прядь {strand.id}");
                for (int i = 1; i < passes.Count; i++)
                {
                    Assert.AreNotEqual(passes[i - 1].over, passes[i].over, $"прядь {strand.id}: проходы {i} и {i + 1}");
                }
            }
        }

        [Test]
        public void TypicalMistake_SecondHalfKnotSameWay_DoesNotPass()
        {
            // Бабий узел: второй полуузел в ту же сторону — конец уходит не вниз, а вверх (отражение шагов 2–3).
            var session = new KnotSession(_knot);
            var first = _knot.Trace(0).points;
            Assert.IsTrue(session.PointerDown(first[0]));
            foreach (var point in first.Skip(1)) session.PointerMove(point);
            Assert.AreEqual(1, session.CurrentStepIndex);

            float mirror = first.Last().y;
            bool deviated = false;
            for (int s = 1; s < _knot.steps.Count; s++)
            {
                foreach (var point in _knot.Trace(s).points)
                {
                    session.PointerMove(new Vector2(point.x, 2f * mirror - point.y));
                    deviated |= session.IsDeviating;
                }
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
            Assert.AreEqual(1, session.CurrentStepIndex, "второй полуузел не засчитан");
        }

        /// <summary>
        /// Путь шагов, сдвинутый поперёк на случайную величину в пределах трети допуска (фиксированный seed).
        /// </summary>
        private List<Vector2> Trajectory(int stepCount, int seed)
        {
            var random = new System.Random(seed);
            var result = new List<Vector2>();
            for (int s = 0; s < stepCount; s++)
            {
                var step = _knot.Trace(s);
                var points = step.points;
                float amplitude = step.tolerance / 3f;
                for (int i = s == 0 ? 0 : 1; i < points.Count; i++)
                {
                    Vector2 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                    Vector2 normal = new Vector2(-along.y, along.x).normalized;
                    // Начало и конец пути — без шума: там хват и стык шагов.
                    bool edge = (s == 0 && i == 0) || (s == stepCount - 1 && i == points.Count - 1);
                    float offset = edge ? 0f : ((float)random.NextDouble() * 2f - 1f) * amplitude;
                    result.Add(points[i] + normal * offset);
                }
            }
            return result;
        }

        private Vector2 Center()
        {
            Vector2 sum = Vector2.zero;
            foreach (var c in _knot.crossings) sum += c.position;
            return sum / _knot.crossings.Count;
        }

        private bool[] Layers(int step)
        {
            return _knot.crossings
                .Where(c => c.stepIndex == step)
                .OrderBy(c => c.distance)
                .Select(c => c.isOver)
                .ToArray();
        }
    }
}
