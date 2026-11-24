using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Заячьи уши (схема № 5): раскладка восьмёрки-проводника, в петлю проталкивается только середина изгиба —
    /// два уха, оставшийся снаружи кончик накидывается НАД ушами и опускается за узел, потом уши выводятся.
    /// </summary>
    public class BunnyEarsTests
    {
        private const int Seed = 20261125;

        private const int EarsStep = 2;
        private const int TipStep = 3;
        private const int FinishStep = 4;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        private KnotDefinition Knot()
        {
            var knot = BunnyEarsRecipe.CreateDefinition();
            _created.Add(knot);
            return knot;
        }

        private KnotDefinition Track(KnotDefinition knot)
        {
            _created.Add(knot);
            return knot;
        }

        [Test]
        public void OneMovingBight_FiveTraceSteps_HintsFromScheme()
        {
            var knot = Knot();

            Assert.AreEqual("Заячьи уши", knot.displayName);
            CollectionAssert.IsEmpty(knot.Validate());
            var strand = knot.strands.Single();
            Assert.IsTrue(strand.IsMovingBight, "сложенная вдвое верёвка, ведётся изгиб");
            Assert.IsTrue(knot.steps.All(s => s is TraceStep));
            CollectionAssert.AreEqual(
                new[]
                {
                    "Петля: изгиб сверху", "Обведи сзади", "Протолкни только середину — это уши",
                    "Накинь кончик на уши", "Затяни за уши"
                },
                knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(knot.description));
        }

        [Test]
        public void Steps_UseBightOfBight_ThenLeadTip()
        {
            var knot = Knot();

            CollectionAssert.AreEqual(new[] { LeadForm.Bight, LeadForm.Bight, LeadForm.Ears, LeadForm.Tip, LeadForm.Ears },
                Enumerable.Range(0, knot.steps.Count).Select(i => LeadForms.At(knot.strands, knot.steps, i)).ToArray());
            Assert.IsTrue(knot.Trace(EarsStep).asBight);
            Assert.IsTrue(knot.Trace(TipStep).leadTip);
        }

        [Test]
        public void Layout_IsTheLayoutOfFigureEightBight()
        {
            var knot = Knot();
            var bight = Track(FigureEightBightRecipe.CreateDefinition());

            CollectionAssert.AreEqual(bight.StandingPart, knot.StandingPart);
            Assert.AreEqual(bight.strands[0].bightHalfGap, knot.strands[0].bightHalfGap, 1e-5f);
            for (int s = 0; s < EarsStep; s++)
            {
                CollectionAssert.AreEqual(bight.Trace(s).points, knot.Trace(s).points, $"шаг {s + 1}");
            }
        }

        [Test]
        public void EarsGoIntoTheLoop_LikeTheBightOfFigureEightBight()
        {
            var knot = Knot();
            var bight = Track(FigureEightBightRecipe.CreateDefinition());

            var expected = bight.crossings.Where(c => c.stepIndex <= EarsStep).ToList();
            var actual = knot.crossings.Where(c => c.stepIndex <= EarsStep).ToList();
            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.AreEqual(expected[i].stepIndex, actual[i].stepIndex);
                Assert.AreEqual(expected[i].isOver, actual[i].isOver, $"перехлёст {i + 1}");
                Assert.Less(Vector2.Distance(expected[i].position, actual[i].position), 0.1f, $"перехлёст {i + 1}");
            }
        }

        [Test]
        public void Tip_GoesOverBothEars_OverBothBranchesOfEach()
        {
            var knot = Knot();
            var layout = new KnotLayout(knot);

            var crossings = knot.crossings.Where(c => c.stepIndex == TipStep).ToList();
            Assert.AreEqual(2, crossings.Count, "кончик пересекает только уши, по одному перехлёсту на ухо");
            CollectionAssert.AreEquivalent(new[] { BightEar.Left, BightEar.Right }, crossings.Select(c => c.otherEar));
            Assert.IsTrue(crossings.All(c => c.otherStepIndex == EarsStep));
            Assert.IsTrue(crossings.All(c => c.isOver), "кончик НАД ушами");

            foreach (var crossing in crossings)
            {
                var lines = layout.LineCrossings(knot, crossing);
                CollectionAssert.AreEquivalent(new BightBranch?[] { BightBranch.Left, BightBranch.Right },
                    lines.Select(l => l.OtherBranch).Distinct().ToList(), $"обе ветви уха {crossing.otherEar}");
                Assert.IsTrue(lines.All(l => l.IsOver), $"НАД обеими ветвями уха {crossing.otherEar}");
            }
        }

        [Test]
        public void FinishStep_LeadsTheEarsOutOfTheKnot_WithoutCrossings()
        {
            var knot = Knot();

            Assert.IsFalse(knot.crossings.Any(c => c.stepIndex == FinishStep));
            PolylineTests.AssertVector(knot.Trace(EarsStep).points.Last(), knot.Trace(FinishStep).points[0]);
        }

        [Test]
        public void CanBeTied_OnNoisyTrajectory()
        {
            var knot = Knot();
            var session = new KnotSession(knot);

            for (int s = 0; s < knot.steps.Count; s++)
            {
                var path = NoisyStep(knot.Trace(s), Seed + s);
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(path[0]), $"шаг {s + 1}: хват");
                foreach (var point in path.Skip(1))
                {
                    session.PointerMove(point);
                    Assert.IsFalse(session.IsDeviating, $"шаг {s + 1}: отклонение в {point}");
                }
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void TypicalMistake_TipLedPastTheEars_DoesNotCountStep()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            for (int s = 0; s < TipStep; s++)
            {
                var points = knot.Trace(s).points;
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(points[0]));
                foreach (var point in points.Skip(1)) session.PointerMove(point);
            }
            Assert.AreEqual(TipStep, session.CurrentStepIndex);

            var tip = knot.Trace(TipStep).points;
            Assert.IsTrue(session.PointerDown(tip[0]), "кончик взят");
            bool deviated = false;
            // Кончик уводят прочь от ушей: тот же путь, развёрнутый вокруг места, где кончик лежал.
            foreach (var point in tip.Skip(1))
            {
                session.PointerMove(2f * tip[0] - point);
                deviated |= session.IsDeviating;
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreEqual(TipStep, session.CurrentStepIndex, "шаг «накинь кончик» не засчитан");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
        }

        // Путь шага, сдвинутый поперёк в пределах трети допуска. Концы без шума: там хват и стык шагов.
        private static List<Vector2> NoisyStep(TraceStep step, int seed)
        {
            var random = new System.Random(seed);
            var points = step.points;
            var result = new List<Vector2>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                bool edge = i == 0 || i == points.Count - 1;
                Vector2 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector2 normal = new Vector2(-along.y, along.x).normalized;
                float offset = edge ? 0f : ((float)random.NextDouble() * 2f - 1f) * step.tolerance / 3f;
                result.Add(points[i] + normal * offset);
            }
            return result;
        }
    }
}
