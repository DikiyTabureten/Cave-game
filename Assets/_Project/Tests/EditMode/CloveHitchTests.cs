using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Стремя одним концом (схема № 12): обнос перекладины, крестик НАД коренной, второй оборот рядом,
    /// конец ПОД последний виток, «затяни». Опора — перекладина штыка.
    /// </summary>
    public class CloveHitchTests
    {
        private const int Seed = 20261118;

        private const int FirstTurnStep = 0;
        private const int CrossStep = 1;
        private const int SecondTurnStep = 2;
        private const int TuckStep = 3;
        private const int TightenStep = 4;

        private KnotDefinition _knot;

        [SetUp]
        public void SetUp()
        {
            _knot = CloveHitchRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        [Test]
        public void OneStrand_FiveTraceSteps_HintsFromScheme()
        {
            Assert.AreEqual("Стремя одним концом", _knot.displayName);
            CollectionAssert.IsEmpty(_knot.Validate());
            Assert.AreEqual(1, _knot.strands.Count);
            Assert.AreEqual(5, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep));
            CollectionAssert.AreEqual(
                new[] { "Обнеси опору", "Сделай крестик", "Второй оборот — рядом", "Под последний виток", "Затяни" },
                _knot.steps.Select(s => s.hint).ToArray());
            foreach (var step in _knot.steps.Cast<TraceStep>())
            {
                Assert.Greater(step.points.Count, 10);
                Assert.Greater(step.tolerance, 0f);
            }
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
        }

        [Test]
        public void Bar_IsTheSameAsTwoHalfHitches()
        {
            var bar = TwoHalfHitchesRecipe.CreateBar();
            Assert.AreEqual(1, _knot.anchors.Count);
            Assert.AreEqual(bar.id, _knot.anchors[0].id);
            Assert.AreEqual(AnchorShapeKind.Segment, _knot.anchors[0].shape.kind);
            PolylineTests.AssertVector(bar.shape.a, _knot.anchors[0].shape.a);
            PolylineTests.AssertVector(bar.shape.b, _knot.anchors[0].shape.b);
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

        [TestCase(FirstTurnStep)]
        [TestCase(SecondTurnStep)]
        public void Turn_GoesUnderBarThenOver_LikeTwoHalfHitches(int step)
        {
            var crossings = StepCrossings(step);
            Assert.AreEqual(2, crossings.Length);
            Assert.IsTrue(crossings.All(c => c.IsAnchor), "оборот пересекает только опору");
            Assert.IsFalse(crossings[0].isOver);
            Assert.IsTrue(crossings[1].isOver);
        }

        [Test]
        public void Cross_GoesOverStandingPart()
        {
            var crossings = StepCrossings(CrossStep);
            Assert.AreEqual(1, crossings.Length);
            Assert.AreEqual(KnotCrossing.StandingPart, crossings[0].otherStepIndex);
            Assert.IsTrue(crossings[0].isOver, "крестик — НАД коренной");
        }

        [Test]
        public void Tuck_GoesUnderSecondTurn_BetweenTurnAndBar()
        {
            var crossings = StepCrossings(TuckStep);
            Assert.AreEqual(1, crossings.Length);
            Assert.AreEqual(SecondTurnStep, crossings[0].otherStepIndex);
            Assert.IsFalse(crossings[0].isOver, "конец уходит ПОД последний виток");

            // Между витком и опорой: место прохода ближе к перекладине, чем крестик.
            float bar = _knot.anchors[0].shape.Center.x;
            float cross = StepCrossings(CrossStep)[0].position.x;
            Assert.Less(Mathf.Abs(crossings[0].position.x - bar), Mathf.Abs(cross - bar));
        }

        [Test]
        public void Tighten_GoesUnderCross_LikeStandingPart()
        {
            // Оба конца выходят из-под перекрёста: хвост, как и коренная, проходит ПОД крестиком.
            var crossings = StepCrossings(TightenStep);
            Assert.AreEqual(1, crossings.Length);
            Assert.AreEqual(CrossStep, crossings[0].otherStepIndex);
            Assert.IsFalse(crossings[0].isOver, "хвост — ПОД крестиком");
        }

        [Test]
        public void Tail_RunsBesideStandingPart_PastTheCross()
        {
            var tail = _knot.Trace(TightenStep).points;
            float cross = StepCrossings(CrossStep)[0].position.x;
            Assert.Less(tail.Last().x, cross - 1f, "хвост выходит за крестик");

            // Рядом с коренной, но не на ней: зазор больше ширины верёвки.
            var standing = new Polyline(_knot.StandingPart);
            foreach (var point in tail)
            {
                if (point.x > cross + 0.3f || point.x < standing.PointAt(0f).x) continue;
                float y = _knot.StandingPart.OrderBy(p => Mathf.Abs(p.x - point.x)).First().y;
                Assert.Greater(Mathf.Abs(point.y - y), 0.25f, $"хвост в {point} слишком близко к коренной");
            }
        }

        [Test]
        public void Tighten_EndLiesBesideStandingPart()
        {
            var tail = _knot.Trace(TightenStep).points;
            Vector2 direction = tail.Last() - tail[0];
            Vector2 standingAway = _knot.StandingPart[0] - _knot.StandingPart.Last();
            Assert.Greater(Vector2.Dot(direction.normalized, standingAway.normalized), 0.8f,
                "конец выходит рядом с коренной, в ту же сторону");
        }

        [Test]
        public void TurnsLieSideBySideOnBar()
        {
            // Оба оборота — на перекладине, по разные стороны от коренной части, не накладываются.
            float standingY = _knot.StandingPart.Last().y;
            var first = StepCrossings(FirstTurnStep).Select(c => c.position.y - standingY).ToArray();
            var second = StepCrossings(SecondTurnStep).Select(c => c.position.y - standingY).ToArray();
            Assert.IsTrue(first.All(y => y <= 0.01f) || first.All(y => y >= -0.01f));
            float firstSide = Mathf.Sign(first.Sum());
            Assert.IsTrue(second.All(y => Mathf.Sign(y) == -firstSide), "второй оборот — по другую сторону коренной");
        }

        [Test]
        public void Layout_IsShared_ForFutureTwoLoopsVariant()
        {
            var layout = CloveHitchRecipe.Layout();
            Assert.Greater(layout.Standing.Length, 1);
            Assert.AreEqual(5, layout.Steps.Length);
            Assert.AreEqual(5, layout.Layers.Length);
            Assert.AreEqual(TwoHalfHitchesRecipe.BarAnchorId, layout.Bar.id);
        }

        [Test]
        public void CloveHitch_CanBeTiedOnNoisyTrajectory()
        {
            var session = new KnotSession(_knot);
            var path = KnotTrajectories.Noisy(_knot, _knot.steps.Count, Seed);
            Assert.IsTrue(session.PointerDown(path[0]));
            for (int i = 1; i < path.Count; i++)
            {
                session.PointerMove(path[i]);
                Assert.IsFalse(session.IsDeviating, $"отклонение в точке {i}: {path[i]}");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void TypicalMistake_SecondTurnTheOtherWay_DoesNotPass()
        {
            // Второй оборот в другую сторону: траектория шага 3 отражена относительно линии через его начало
            // вдоль коренной части — оборот ложится на сторону первого оборота и обходит опору навстречу.
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(_knot.Trace(0).points[0]));
            for (int s = 0; s < SecondTurnStep; s++)
            {
                foreach (var point in _knot.Trace(s).points.Skip(1)) session.PointerMove(point);
            }
            Assert.AreEqual(SecondTurnStep, session.CurrentStepIndex);

            var turn = _knot.Trace(SecondTurnStep).points;
            float mirror = turn[0].y;
            bool deviated = false;
            for (int s = SecondTurnStep; s < _knot.steps.Count; s++)
            {
                foreach (var point in _knot.Trace(s).points)
                {
                    session.PointerMove(new Vector2(point.x, 2f * mirror - point.y));
                    deviated |= session.IsDeviating;
                }
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
            Assert.AreEqual(SecondTurnStep, session.CurrentStepIndex, "второй оборот не засчитан");
        }

        private KnotCrossing[] StepCrossings(int step)
        {
            return _knot.crossings.Where(c => c.stepIndex == step).OrderBy(c => c.distance).ToArray();
        }
    }
}
