using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Рифовый 14.1 (схема № 7 в claude/knots/KNOT-SCHEMES-2.0.md): вяжется одним концом. Конец проходит второй полуузел,
    /// разворачивается за узлом и идёт обратно рядом со своей веткой. Старый рифовый остаётся отдельным узлом.
    /// </summary>
    public class ReefKnotSingleEndTests
    {
        private const int Seed = 20261118;

        private const int FirstHalfStep = 0;
        private const int ThereStep = 1;
        private const int TurnStep = 2;
        private const int ReturnStep = 3;
        private const int TailStep = 4;

        // Дальше этого перехлёст обратного пути не относится к перехлёсту соседней ветки.
        private const float NeighbourWindow = 0.6f;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        private KnotDefinition Knot(FollowSide side = ReefKnotSingleEndRecipe.DefaultSide)
        {
            var knot = ReefKnotSingleEndRecipe.CreateDefinition(side);
            _created.Add(knot);
            return knot;
        }

        private KnotDefinition Square()
        {
            var knot = SquareKnotRecipe.CreateDefinition();
            _created.Add(knot);
            return knot;
        }

        [Test]
        public void IsMarked14_1_WithHintsFromScheme()
        {
            var knot = Knot();

            Assert.AreEqual("Рифовый 14.1", knot.displayName);
            CollectionAssert.IsEmpty(knot.Validate());
            CollectionAssert.AreEqual(new[] { "A", "B" }, knot.strands.Select(s => s.id).ToArray());
            Assert.IsTrue(knot.strands[1].fixedOnly, "B лежит неподвижно");
            Assert.IsTrue(knot.steps.All(s => s is TraceStep && s.strandId == "A"), "весь узел вяжет один конец A");
            CollectionAssert.AreEqual(
                new[]
                {
                    "Правый над левым — и под", "Второй полуузел — не до конца", "Развернись",
                    "Обратно по своему следу", "Хвостик снаружи — за него развязывают"
                },
                knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(knot.description));
        }

        [Test]
        public void HasNoBights_AndNoEndToBightSwitch()
        {
            var knot = Knot();

            Assert.IsFalse(knot.strands.Any(s => s.isBight), "прядей-петель в узле нет");
            Assert.IsFalse(knot.steps.Cast<TraceStep>().Any(s => s.asBight), "смены «конец → петля» нет");
            Assert.IsFalse(knot.steps.Cast<TraceStep>().Any(s => s.leadTip), "кончик заново не берут");
        }

        [Test]
        public void OldReefKnot_StaysInTheEngine_WithItsBight()
        {
            var old = ReefKnotRecipe.CreateDefinition();
            _created.Add(old);

            Assert.AreEqual("Рифовый", old.displayName);
            Assert.IsTrue(old.steps.Cast<TraceStep>().Any(s => s.asBight));
        }

        [Test]
        public void FirstHalfKnot_AndStrands_LayLikeSquareKnot()
        {
            var knot = Knot();
            var square = Square();

            CollectionAssert.AreEqual(square.strands[0].startPath, knot.strands[0].startPath, "коренная часть A");
            CollectionAssert.AreEqual(square.strands[1].startPath, knot.strands[1].startPath, "форма B");
            CollectionAssert.AreEqual(square.Trace(0).points, knot.Trace(FirstHalfStep).points, "первый полуузел");

            var bend = square.Trace(1).points;
            CollectionAssert.AreEqual(bend, knot.Trace(ThereStep).points.Take(bend.Count).ToList(), "второй полуузел начинается как у прямого");
        }

        [Test]
        public void ForwardCrossings_RepeatSquareKnot()
        {
            var knot = Knot();
            var square = Square();
            var forward = knot.crossings.Where(c => c.stepIndex <= ThereStep).ToList();

            Assert.AreEqual(square.crossings.Count, forward.Count);
            foreach (var expected in square.crossings)
            {
                var actual = forward.OrderBy(c => (c.position - expected.position).sqrMagnitude).First();
                PolylineTests.AssertVector(expected.position, actual.position);
                Assert.AreEqual(expected.isOver, actual.isOver, $"перехлёст в {expected.position}");
            }
        }

        [Test]
        public void StepsAreContinuous()
        {
            var knot = Knot();

            PolylineTests.AssertVector(knot.StandingPart.Last(), knot.Trace(0).points[0]);
            for (int i = 1; i < knot.steps.Count; i++)
            {
                PolylineTests.AssertVector(knot.Trace(i - 1).points.Last(), knot.Trace(i).points[0]);
            }
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void CanBeTied_OnNoisyTrajectory(FollowSide side)
        {
            var knot = Knot(side);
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

        [Test]
        public void NotGranny_EachRopeLeavesOnTheSideOfItsStandingPart()
        {
            var knot = Knot();
            Vector2 center = knot.crossings.Aggregate(Vector2.zero, (sum, c) => sum + c.position) / knot.crossings.Count;
            Vector2 Out(Vector2 point) => (point - center).normalized;

            var a = knot.strands[0];
            var b = knot.strands[1];
            Vector2 aStanding = Out(a.startPath[0]);
            Vector2 aEnd = Out(knot.Trace(ThereStep).points.Last());
            Vector2 bStanding = Out(b.startPath[0]);
            Vector2 bEnd = Out(b.startPath.Last());

            Assert.Greater(Vector2.Dot(aStanding, aEnd), 0.7f, "концы A выходят с разных сторон — бабий узел");
            Assert.Greater(Vector2.Dot(bStanding, bEnd), 0.7f, "концы B выходят с разных сторон — бабий узел");
            Assert.Less(Vector2.Dot(aStanding, bStanding), 0f, "верёвки выходят навстречу друг другу");
        }

        [Test]
        public void GrannySecondHalfKnot_DoesNotPass()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            var first = knot.Trace(FirstHalfStep).points;
            Assert.IsTrue(session.PointerDown(first[0]));
            foreach (var point in first.Skip(1)) session.PointerMove(point);
            Assert.AreEqual(ThereStep, session.CurrentStepIndex);

            float mirror = first.Last().y;
            bool deviated = false;
            foreach (var point in knot.Trace(ThereStep).points)
            {
                session.PointerMove(new Vector2(point.x, 2f * mirror - point.y));
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreEqual(ThereStep, session.CurrentStepIndex, "второй полуузел не засчитан");
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void ReturnPath_LiesBesideThePass_OnTheGivenSide(FollowSide side)
        {
            var knot = Knot(side);
            var there = new Polyline(knot.Trace(ThereStep).points);
            var back = knot.Trace(ReturnStep).points;

            foreach (var point in back)
            {
                there.ClosestDistance(point, 0f, there.Length, out float gap);
                Assert.AreEqual(ReefKnotSingleEndRecipe.LaneOffset, gap, 0.04f, $"точка {point} не рядом со своей веткой");
            }

            Vector2 middle = back[back.Count / 2];
            Vector2 tangent = back[back.Count / 2 + 1] - back[back.Count / 2 - 1];
            Vector2 neighbour = there.PointAt(there.ClosestDistance(middle, 0f, there.Length, out _));
            Vector2 offset = neighbour - middle;
            float cross = tangent.x * offset.y - tangent.y * offset.x;
            Assert.AreEqual(side == FollowSide.Right, cross > 0f, "ветка лежит с заданной стороны от обратного пути");
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void ReturnPath_RepeatsLayersOfThePass_AndDoesNotCrossIt(FollowSide side)
        {
            var knot = Knot(side);
            var there = knot.crossings.Where(c => c.stepIndex == ThereStep).ToList();
            var back = knot.crossings.Where(c => c.stepIndex == ReturnStep).ToList();

            Assert.AreEqual(2, back.Count, "обратно конец проходит изгиб B: два перехлёста");
            foreach (var crossing in back)
            {
                Assert.AreEqual("B", knot.OtherStrandOf(crossing), "с соседней веткой перехлёстов нет");
                var nearest = there.OrderBy(c => (c.position - crossing.position).sqrMagnitude).First();
                Assert.Less(Vector2.Distance(nearest.position, crossing.position), NeighbourWindow);
                Assert.AreEqual(nearest.isOver, crossing.isOver, $"слой в {crossing.position} — как у соседней ветки");
            }
        }

        [Test]
        public void ReturnTolerance_IsNarrowerThanGapBetweenBranches()
        {
            var knot = Knot();

            Assert.AreEqual(ReefKnotSingleEndRecipe.ReturnTolerance, knot.Trace(ReturnStep).tolerance, 1e-5f);
            Assert.Less(ReefKnotSingleEndRecipe.ReturnTolerance, ReefKnotSingleEndRecipe.LaneOffset);
        }

        [Test]
        public void TypicalMistake_SwitchingToTheOtherSideOnTheWayBack_DoesNotPass()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Assert.IsTrue(session.PointerDown(knot.Trace(0).points[0]));
            for (int s = 0; s < ReturnStep; s++)
            {
                foreach (var point in knot.Trace(s).points.Skip(1)) session.PointerMove(point);
            }
            Assert.AreEqual(ReturnStep, session.CurrentStepIndex);

            var there = new Polyline(knot.Trace(ThereStep).points);
            var back = knot.Trace(ReturnStep).points;
            int middle = back.Count / 4;
            for (int i = 1; i < middle; i++) session.PointerMove(back[i]);
            Assert.IsFalse(session.IsDeviating, "до перехода конец идёт рядом со своей веткой");

            bool deviated = false;
            for (int i = middle; i < back.Count; i++)
            {
                Vector2 neighbour = there.PointAt(there.ClosestDistance(back[i], 0f, there.Length, out _));
                session.PointerMove(2f * neighbour - back[i]);
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход на другую сторону подсвечивается");
            Assert.AreEqual(ReturnStep, session.CurrentStepIndex, "шаг не засчитан");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void TurnLoop_LiesOutsideTheKnot_WithoutCrossings(FollowSide side)
        {
            var knot = Knot(side);

            Assert.IsFalse(knot.crossings.Any(c => c.stepIndex == TurnStep), "у разворота нет перехлёстов");
            Assert.IsFalse(knot.crossings.Any(c => c.otherStepIndex == TurnStep), "разворот никто не пересекает");

            float knotEdge = knot.strands[1].startPath.Min(p => p.x);
            Assert.Less(knot.Trace(TurnStep).points.Max(p => p.x), knotEdge, "петелька целиком за изгибом B");
        }

        [TestCase(FollowSide.Left)]
        [TestCase(FollowSide.Right)]
        public void Tail_HasNoCrossings(FollowSide side)
        {
            var knot = Knot(side);

            Assert.IsFalse(knot.crossings.Any(c => c.stepIndex == TailStep), "хвостик остаётся снаружи");
        }
    }
}
