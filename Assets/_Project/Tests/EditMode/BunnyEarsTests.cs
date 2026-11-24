using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Заячьи уши (схема № 5): вяжутся непрерывно одним изгибом. Раскладка восьмёрки-проводника, затем изгиб проходит
    /// в петлю, разворачивается за узлом (это уши) и возвращается сквозь петлю рядом с собой — из двух линий получается
    /// четыре. Кончик изгиба накидывается НАД ушами и опускается за узел. Смены способа ведения нет.
    /// </summary>
    public class BunnyEarsTests
    {
        private const int Seed = 20261125;

        private const int EarsStep = 2;
        private const int TipStep = 3;

        // Дальше этого перехлёст обратного пути не относится к перехлёсту соседней ветки.
        private const float NeighbourWindow = 0.9f;
        // Сколько точек обратного пути у разворота не проверяем на расстояние до пути туда.
        private const int JoinPoints = 10;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        private KnotDefinition Track(KnotDefinition knot)
        {
            _created.Add(knot);
            return knot;
        }

        private KnotDefinition Knot() => Track(BunnyEarsRecipe.CreateDefinition());

        private KnotDefinition Bight() => Track(FigureEightBightRecipe.CreateDefinition());

        [Test]
        public void OneMovingBight_FourTraceSteps_HintsFromScheme()
        {
            var knot = Knot();

            Assert.AreEqual("Заячьи уши (перепроверить)", knot.displayName);
            CollectionAssert.IsEmpty(knot.Validate());
            Assert.IsTrue(knot.strands.Single().IsMovingBight, "сложенная вдвое верёвка, ведётся изгиб");
            Assert.IsTrue(knot.steps.All(s => s is TraceStep));
            CollectionAssert.AreEqual(
                new[] { "Петля: изгиб сверху", "Обведи сзади", "Протолкни только середину — это уши", "Накинь кончик на уши" },
                knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(knot.description));
        }

        [Test]
        public void TiedContinuously_WithoutChangingTheWayOfLeading()
        {
            var knot = Knot();

            Assert.IsFalse(knot.steps.Cast<TraceStep>().Any(s => s.asBight), "уши складывает сам игрок, без изгиба изгиба");
            Assert.IsFalse(knot.steps.Cast<TraceStep>().Any(s => s.leadTip), "кончик не берут заново");
            Assert.IsTrue(Enumerable.Range(0, knot.steps.Count)
                .All(i => LeadForms.At(knot.strands, knot.steps, i) == LeadForm.Bight), "весь узел ведётся одним изгибом");

            PolylineTests.AssertVector(knot.StandingPart.Last(), knot.Trace(0).points[0]);
            for (int i = 1; i < knot.steps.Count; i++)
            {
                PolylineTests.AssertVector(knot.Trace(i - 1).points.Last(), knot.Trace(i).points[0]);
            }
        }

        [Test]
        public void Layout_AndEntryIntoTheLoop_AreThoseOfFigureEightBight()
        {
            var knot = Knot();
            var bight = Bight();

            CollectionAssert.AreEqual(bight.StandingPart, knot.StandingPart);
            Assert.AreEqual(bight.strands[0].bightHalfGap, knot.strands[0].bightHalfGap, 1e-5f);
            for (int s = 0; s < EarsStep; s++)
            {
                CollectionAssert.AreEqual(bight.Trace(s).points, knot.Trace(s).points, $"шаг {s + 1}");
            }

            var into = bight.Trace(EarsStep).points;
            CollectionAssert.AreEqual(into, knot.Trace(EarsStep).points.Take(into.Count).ToList(), "в петлю — путём восьмёрки");

            foreach (var expected in bight.crossings.Where(c => c.stepIndex <= EarsStep))
            {
                var actual = knot.crossings.Where(c => c.stepIndex == expected.stepIndex)
                    .OrderBy(c => (c.position - expected.position).sqrMagnitude).First();
                PolylineTests.AssertVector(expected.position, actual.position);
                Assert.AreEqual(expected.isOver, actual.isOver, $"перехлёст в {expected.position}");
            }
        }

        [Test]
        public void WayBack_LiesBesideTheWayIn_MakingFourLines()
        {
            var knot = Knot();
            var into = new Polyline(Bight().Trace(EarsStep).points);
            var back = WayBack(knot, into);

            Assert.Greater(back.Count, 20, "обратный путь сквозь петлю есть");
            foreach (var point in back)
            {
                into.ClosestDistance(point, 0f, into.Length, out float gap);
                Assert.AreEqual(BunnyEarsRecipe.LaneOffset, gap, 0.04f, $"точка {point} не рядом со своей веткой");
            }
            Assert.AreEqual(4f * FigureEightBightRecipe.HalfGap, BunnyEarsRecipe.LaneOffset, 1e-5f,
                "четыре линии лежат с одинаковым шагом");
        }

        [Test]
        public void WayBack_RepeatsLayersOfTheWayIn()
        {
            var knot = Knot();
            var into = new Polyline(Bight().Trace(EarsStep).points);
            float intoLength = into.Length;
            var step = knot.crossings.Where(c => c.stepIndex == EarsStep).ToList();
            var wayIn = step.Where(c => c.distance <= intoLength + 1e-3f).ToList();
            var wayBack = step.Where(c => c.distance > intoLength + 1e-3f).ToList();

            Assert.AreEqual(wayIn.Count, wayBack.Count, "обратно — те же перехлёсты, что туда");
            foreach (var crossing in wayBack)
            {
                Assert.AreNotEqual(EarsStep, crossing.otherStepIndex, "обратный путь не пересекает путь туда");
                var nearest = wayIn.OrderBy(c => (c.position - crossing.position).sqrMagnitude).First();
                Assert.Less(Vector2.Distance(nearest.position, crossing.position), NeighbourWindow);
                Assert.AreEqual(nearest.isOver, crossing.isOver, $"слой в {crossing.position} — как у соседней ветки");
            }
        }

        [Test]
        public void Tip_GoesOverBothEars_OverBothBranchesOfEach()
        {
            var knot = Knot();
            var layout = new KnotLayout(knot);
            float intoLength = new Polyline(Bight().Trace(EarsStep).points).Length;

            var crossing = knot.crossings.Single(c => c.stepIndex == TipStep);
            Assert.AreEqual(EarsStep, crossing.otherStepIndex, "кончик пересекает только уши");
            Assert.Less(crossing.otherDistance, intoLength, "уши у входа в петлю — путь туда");
            Assert.IsTrue(crossing.isOver, "кончик НАД ушами");

            var lines = layout.LineCrossings(knot, crossing);
            Assert.AreEqual(4, lines.Count, "две ветви кончика × две линии ушей");
            CollectionAssert.AreEquivalent(new BightBranch?[] { BightBranch.Left, BightBranch.Right },
                lines.Select(l => l.OtherBranch).Distinct().ToList(), "обе линии ушей");
            Assert.IsTrue(lines.All(l => l.IsOver), "НАД каждой линией");
        }

        [Test]
        public void CanBeTied_OnNoisyTrajectory_WithoutLettingGo()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            var path = KnotTrajectories.Noisy(knot, knot.steps.Count, Seed);

            Assert.IsTrue(session.PointerDown(path[0]));
            for (int i = 1; i < path.Count; i++)
            {
                session.PointerMove(path[i]);
                Assert.IsFalse(session.IsDeviating, $"отклонение в точке {i}: {path[i]}");
                Assert.IsTrue(session.IsHolding || session.State == KnotSessionState.Completed, "изгиб не отпускают");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void TypicalMistake_TipLedPastTheEars_DoesNotCountStep()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Assert.IsTrue(session.PointerDown(knot.Trace(0).points[0]));
            for (int s = 0; s < TipStep; s++)
            {
                foreach (var point in knot.Trace(s).points.Skip(1)) session.PointerMove(point);
            }
            Assert.AreEqual(TipStep, session.CurrentStepIndex);

            var tip = knot.Trace(TipStep).points;
            bool deviated = false;
            // Кончик уводят прочь от ушей: тот же путь, развёрнутый вокруг его начала.
            foreach (var point in tip.Skip(1))
            {
                session.PointerMove(2f * tip[0] - point);
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreEqual(TipStep, session.CurrentStepIndex, "шаг «накинь кончик» не засчитан");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
        }

        // Точки шага ушей после разворота: от конца назад, пока они лежат на расстоянии дорожки от пути туда.
        private static List<Vector2> WayBack(KnotDefinition knot, Polyline into)
        {
            var points = knot.Trace(EarsStep).points;
            var back = new List<Vector2>();
            for (int i = points.Count - 1; i >= 0; i--)
            {
                into.ClosestDistance(points[i], 0f, into.Length, out float gap);
                if (gap < BunnyEarsRecipe.LaneOffset * 0.8f || gap > BunnyEarsRecipe.LaneOffset * 1.2f) break;
                back.Add(points[i]);
            }
            // Последние точки — стык с разворотом: он только подходит к дорожке.
            return back.Take(back.Count - JoinPoints).ToList();
        }
    }
}
