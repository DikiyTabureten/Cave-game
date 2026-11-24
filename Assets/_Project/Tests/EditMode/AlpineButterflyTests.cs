using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Австрийский проводник (схема № 3, способ «петля и перекрут»), вяжется серединой верёвки. Петля и перекрут —
    /// одиночная линия: игрок тянет точку середины, за ней — слабина до второй коренной. Верхнее окно — изгиб на
    /// середине: складывается вниз за нижнюю часть восьмёрки (ПОД ней) и продевается сквозь нижнее окно
    /// (входит ПОД краем окна, выходит НАД ним).
    /// </summary>
    public class AlpineButterflyTests
    {
        private const int Seed = 20261125;

        private const int LoopStep = 0;
        private const int TwistStep = 1;
        private const int FoldStep = 2;
        private const int ThroughStep = 3;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        private KnotDefinition Knot(bool mirrorTwist = false)
        {
            var knot = AlpineButterflyRecipe.CreateDefinition(mirrorTwist);
            _created.Add(knot);
            return knot;
        }

        [Test]
        public void MiddleOfRope_TwoStandingParts_FiveStepsWithHintsFromScheme()
        {
            var knot = Knot();

            Assert.AreEqual("Австрийский проводник", knot.displayName);
            CollectionAssert.IsEmpty(knot.Validate());
            Assert.IsFalse(string.IsNullOrWhiteSpace(knot.description));
            CollectionAssert.AreEqual(
                new[] { "Сделай петлю", "Перекрути — получится восьмёрка", "Верхнее окно — вниз", "Продень в нижнее окно",
                    "Тяни петлю и концы" },
                knot.steps.Select(s => s.hint).ToArray());
            Assert.IsTrue(knot.steps.All(s => s is TraceStep));

            var rope = knot.strands[0];
            var other = knot.FindStrand(rope.slackToStrandId);
            Assert.IsNotNull(other, "от середины тянется слабина ко второй коренной");
            Assert.IsTrue(other.fixedOnly);
            var window = knot.strands.Single(s => s.IsMiddleBight);
            Assert.AreEqual(rope.id, window.middleOf.strandId);
            Assert.AreEqual(LoopStep, window.middleOf.stepIndex, "окно — петля из шага 1");

            Assert.AreEqual(rope.id, knot.steps[LoopStep].strandId);
            Assert.AreEqual(rope.id, knot.steps[TwistStep].strandId);
            Assert.IsTrue(knot.steps.Skip(FoldStep).All(s => s.strandId == window.id), "дальше ведут окно");
        }

        [Test]
        public void StandingParts_LeaveInOppositeDirections_AndTheTwistEndsAtTheSecondOne()
        {
            var knot = Knot();
            var rope = knot.strands[0];
            var other = knot.FindStrand(rope.slackToStrandId);

            Assert.Less(rope.startPath[0].x, rope.startPath.Last().x, "первая коренная уходит влево");
            Assert.Greater(other.startPath[0].x, other.startPath.Last().x, "вторая — вправо");
            PolylineTests.AssertVector(other.startPath.Last(), knot.Trace(TwistStep).points.Last());
        }

        [Test]
        public void LoopAndTwist_MakeTwoWindows_LayersAlternateAlongTheRope()
        {
            var knot = Knot();
            var loop = knot.crossings.Single(c => c.stepIndex == LoopStep);
            var twist = knot.crossings.Single(c => c.stepIndex == TwistStep);

            Assert.AreEqual(LoopStep, loop.otherStepIndex, "петля — верёвка пересекает сама себя");
            Assert.AreEqual(LoopStep, twist.otherStepIndex, "перекрут — второе пересечение, второе окно");
            Assert.Greater(loop.position.y, twist.position.y, "верхнее окно — петля, нижнее — перекрут");
            Assert.AreNotEqual(loop.isOver, twist.isOver, "вдоль верёвки слои чередуются");

            var mirrored = Knot(mirrorTwist: true);
            Assert.AreNotEqual(loop.isOver, mirrored.crossings.Single(c => c.stepIndex == LoopStep).isOver);
            Assert.AreNotEqual(twist.isOver, mirrored.crossings.Single(c => c.stepIndex == TwistStep).isOver);
        }

        [Test]
        public void Window_IsTheUpperLoop_TakenFromTheRope()
        {
            var knot = Knot();
            var window = knot.strands.Single(s => s.IsMiddleBight);
            var loopPath = new Polyline(knot.Trace(LoopStep).points);
            var loop = knot.crossings.Single(c => c.stepIndex == LoopStep);

            Assert.Less(loop.otherDistance, window.middleOf.from, "окно — над пересечением петли");
            Assert.Greater(loop.distance, window.middleOf.to);
            PolylineTests.AssertVector(window.startPath.Last(), knot.Trace(FoldStep).points[0]);
            Assert.Greater(window.startPath.Last().y, loopPath.PointAt(window.middleOf.from).y, "вершина окна — вверху");

            foreach (var crossing in knot.crossings.Where(c => c.stepIndex >= FoldStep))
            {
                bool onTakenWindow = crossing.otherStepIndex == LoopStep &&
                                     crossing.otherDistance > window.middleOf.from && crossing.otherDistance < window.middleOf.to;
                Assert.IsFalse(onTakenWindow, $"перехлёст в {crossing.position} с окном, которого там уже нет");
            }
        }

        [Test]
        public void Fold_PassesTheBase_AndGoesBehindTheLowerPart()
        {
            var knot = Knot();
            var window = knot.strands.Single(s => s.IsMiddleBight);
            var fold = knot.Trace(FoldStep);

            new Polyline(fold.points).ClosestDistance(window.startPath[0], 0f, new Polyline(fold.points).Length, out float gap);
            Assert.Less(gap, 1e-3f, "окно складывается через основание");
            var behind = knot.crossings.Where(c => c.stepIndex == FoldStep).ToList();
            Assert.GreaterOrEqual(behind.Count, 2, "окно уходит за нижнюю часть восьмёрки");
            Assert.IsTrue(behind.All(c => !c.isOver), "за нижнюю часть — ПОД ней");
        }

        [Test]
        public void ThroughTheLowerWindow_EntersFromBehind_ExitsInFront()
        {
            var knot = Knot();
            var through = knot.crossings.Where(c => c.stepIndex == ThroughStep).OrderBy(c => c.distance).ToList();

            Assert.GreaterOrEqual(through.Count, 2);
            Assert.IsFalse(through.First().isOver, "в окно — сзади, ПОД краем");
            Assert.IsTrue(through.Last().isOver, "из окна — спереди, НАД краем");
            int firstOver = through.FindIndex(c => c.isOver);
            Assert.IsTrue(through.Skip(firstOver).All(c => c.isOver), "вышло вперёд — дальше только НАД");
            Assert.IsFalse(knot.crossings.Any(c => c.stepIndex > ThroughStep), "петлю тянут наружу, ничего не пересекая");
        }

        [Test]
        public void CanBeTied_OnNoisyTrajectory()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            var random = new System.Random(Seed);

            for (int s = 0; s < knot.steps.Count; s++)
            {
                var points = knot.Trace(s).points;
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(points[0]), $"шаг {s + 1}: хват в начале пути");
                float amplitude = knot.Trace(s).tolerance / 3f;
                for (int i = 1; i < points.Count; i++)
                {
                    Vector2 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[i - 1];
                    Vector2 normal = new Vector2(-along.y, along.x).normalized;
                    float offset = i == points.Count - 1 ? 0f : ((float)random.NextDouble() * 2f - 1f) * amplitude;
                    session.PointerMove(points[i] + normal * offset);
                    Assert.IsFalse(session.IsDeviating, $"шаг {s + 1}, точка {i}: {points[i]}");
                }
                Assert.AreEqual(s + 1 == knot.steps.Count ? knot.steps.Count - 1 : s + 1, session.CurrentStepIndex);
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void TypicalMistake_WindowThreadedFromTheOtherSide_DoesNotCountStep()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            for (int s = 0; s < ThroughStep; s++)
            {
                var points = knot.Trace(s).points;
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(points[0]));
                foreach (var point in points.Skip(1)) session.PointerMove(point);
            }
            Assert.AreEqual(ThroughStep, session.CurrentStepIndex);

            // «Ложная бабочка»: окно ведут вокруг нижней части с другой стороны — путь, отражённый поперёк узла.
            var through = knot.Trace(ThroughStep).points;
            float axis = through[0].x;
            bool deviated = false;
            foreach (var point in through.Skip(1))
            {
                session.PointerMove(new Vector2(2f * axis - point.x, point.y));
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreEqual(ThroughStep, session.CurrentStepIndex, "шаг «продень в нижнее окно» не засчитан");
        }
    }
}
