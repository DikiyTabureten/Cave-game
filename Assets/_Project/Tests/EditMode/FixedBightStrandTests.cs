using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Неподвижная прядь-петля (шкотовый): осевая в данных, две ветви и полукруг на кончике в геометрии.
    /// Перехлёсты — по каждой ветви отдельно, обмотка — вокруг горла петли как вокруг одной толстой линии.
    /// </summary>
    public class FixedBightStrandTests
    {
        private const float Spacing = 0.05f;
        private const float HalfGap = 0.25f;

        // Осевая петли A: от коренной части при x = −4 к кончику при x = 0. Левая ветвь — сверху (y > 0).
        private static readonly Vector2[] Centerline = { new Vector2(-4f, 0f), new Vector2(-2f, 0f), new Vector2(0f, 0f) };

        private static Strand Bight => new Strand { id = "A", fixedOnly = true, isBight = true, bightHalfGap = HalfGap };
        private static Strand B => new Strand { id = "B" };

        private static TraceStep Trace(string strand) => new TraceStep { strandId = strand, hint = strand };

        private static float TipDistance()
        {
            BightGeometry.Outline(Centerline.ToList(), HalfGap, out float tip);
            return tip;
        }

        [Test]
        public void TraceAcrossBight_GivesOneCrossingPerBranch()
        {
            // B снизу вверх поперёк петли при x = −2.
            var result = new KnotPlan(Spacing)
                .AddStrand(Bight, Centerline)
                .AddStrand(B, new[] { new Vector2(-2f, -3f), new Vector2(-2f, -1.5f) })
                .Trace(Trace("B"), new[] { new Vector2(-2f, 1.5f), new Vector2(-2f, 3f) })
                .Build();

            Assert.AreEqual(2, result.Crossings.Count);
            float tip = TipDistance();
            var branches = result.Crossings.Select(c => BightGeometry.BranchAt(c.otherDistance, tip)).ToList();
            CollectionAssert.AreEquivalent(new[] { BightBranch.Left, BightBranch.Right }, branches);

            foreach (var crossing in result.Crossings)
            {
                Assert.AreEqual("A", crossing.otherStrandId);
                Assert.AreEqual(KnotCrossing.StandingPart, crossing.otherStepIndex);
                Assert.AreEqual(-2f, crossing.position.x, 0.01f);
                Assert.AreEqual(HalfGap, Mathf.Abs(crossing.position.y), 0.01f, "пересечение на ветви, а не на осевой");
            }

            // Снизу вверх первой встречается правая ветвь (y < 0).
            Assert.Less(result.Crossings[0].position.y, 0f);
            Assert.AreEqual(BightBranch.Right, BightGeometry.BranchAt(result.Crossings[0].otherDistance, tip));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void ExplicitLayers_AreIndependentPerBranch(bool rightOver, bool leftOver)
        {
            var result = new KnotPlan(Spacing)
                .AddStrand(Bight, Centerline)
                .AddStrand(B, new[] { new Vector2(-2f, -3f), new Vector2(-2f, -1.5f) })
                .Trace(Trace("B"), new[] { new Vector2(-2f, 1.5f), new Vector2(-2f, 3f) }, new[] { rightOver, leftOver })
                .Build();

            float tip = TipDistance();
            var right = result.Crossings.Single(c => BightGeometry.BranchAt(c.otherDistance, tip) == BightBranch.Right);
            var left = result.Crossings.Single(c => BightGeometry.BranchAt(c.otherDistance, tip) == BightBranch.Left);
            Assert.AreEqual(rightOver, right.isOver);
            Assert.AreEqual(leftOver, left.isOver);
        }

        [Test]
        public void AutoLayers_AlternateAlongMovingStrandThroughBothBranches()
        {
            // B снизу вверх через петлю при x = −2, разворот сверху и обратно вниз при x = −1.
            var result = new KnotPlan(Spacing)
                .AddStrand(Bight, Centerline)
                .AddStrand(B, new[] { new Vector2(-2f, -3f), new Vector2(-2f, -1.5f) })
                .Trace(Trace("B"), new[]
                {
                    new Vector2(-2f, 1.5f), new Vector2(-1.5f, 2.2f), new Vector2(-1f, 1.5f), new Vector2(-1f, -1.5f),
                    new Vector2(-1f, -3f)
                })
                .Build();

            Assert.AreEqual(4, result.Crossings.Count, "по два перехлёста на каждый проход через петлю");
            var alongB = result.Crossings.OrderBy(c => c.distance).Select(c => c.isOver).ToList();
            CollectionAssert.AreEqual(new[] { true, false, true, false }, alongB);

            // Вдоль самой петли (ветвь за ветвью) слои тоже чередуются: каждая пара — над/под.
            var alongBight = result.Crossings.OrderBy(c => c.otherDistance).Select(c => !c.isOver).ToList();
            for (int i = 1; i < alongBight.Count; i++) Assert.AreNotEqual(alongBight[i - 1], alongBight[i]);
        }

        [Test]
        public void Layout_DrawsBightAsDoubleLineWithCap_AndLocatesCrossings()
        {
            var result = new KnotPlan(Spacing)
                .AddStrand(Bight, Centerline)
                .AddStrand(B, new[] { new Vector2(-2f, -3f), new Vector2(-2f, -1.5f) })
                .Trace(Trace("B"), new[] { new Vector2(-2f, 1.5f), new Vector2(-2f, 3f) })
                .Build();
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            try
            {
                result.ApplyTo(knot);
                var layout = new KnotLayout(knot);
                var chain = layout.Chains.Single(c => c.StrandId == "A");

                // Две ветви по 4 и полукруг радиуса HalfGap.
                Assert.AreEqual(2f * 4f + Mathf.PI * HalfGap, chain.Rope.Length, 0.02f);
                PolylineTests.AssertVector(new Vector2(-4f, HalfGap), chain.Rope[0], 1e-3f);
                PolylineTests.AssertVector(new Vector2(-4f, -HalfGap), chain.Rope[chain.Rope.Count - 1], 1e-3f);

                var draws = layout.DrawableCrossings(knot, 0.55f, 0.22f);
                Assert.AreEqual(2, draws.Count);
                foreach (var draw in draws)
                {
                    int bightChain = layout.Chains.ToList().IndexOf(chain);
                    float onBight = draw.UpperChain == bightChain ? draw.UpperDistance : draw.Crossing.otherDistance;
                    var point = chain.Rope.PointAt(onBight);
                    Assert.AreEqual(draw.Crossing.position.x, point.x, 0.02f);
                    Assert.AreEqual(draw.Crossing.position.y, point.y, 0.02f);
                }
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        // Виток вокруг горла петли: сверху вниз через обе ветви при x, сдвиг, обратно вверх при x + shift.
        private static List<Vector2> ThroatTurn(float x, float shift)
        {
            var points = new List<Vector2>();
            const float height = 0.8f;
            Add(points, new Vector2(x, height), new Vector2(x, -height));
            Add(points, new Vector2(x, -height), new Vector2(x + shift, -height));
            Add(points, new Vector2(x + shift, -height), new Vector2(x + shift, height));
            return points;
        }

        private static void Add(List<Vector2> points, Vector2 from, Vector2 to, int count = 24)
        {
            for (int i = points.Count == 0 ? 0 : 1; i <= count; i++) points.Add(Vector2.Lerp(from, to, i / (float)count));
        }

        private static WrapChecker BeginWrap(int turns)
        {
            var bight = Bight;
            bight.startPath = Centerline.ToList();
            var strands = new[]
            {
                bight,
                new Strand { id = "B", startPath = new List<Vector2> { new Vector2(-2f, 3f), new Vector2(-2f, 1f) } }
            };
            var step = new WrapStep { strandId = "B", targetStrandId = "A", turns = turns, clockwise = true, minSpacing = 0.2f };
            var checker = (WrapChecker)step.CreateChecker(new StepCheckerContext(1f, 0.8f));
            checker.Begin(new RopeState(strands));
            return checker;
        }

        [Test]
        public void WrapAroundBight_OneTurnAroundThroat_IsOneTurn()
        {
            var checker = BeginWrap(2);
            StepStatus status = StepStatus.InProgress;
            foreach (var point in ThroatTurn(-2f, 0.3f))
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
            }

            Assert.AreEqual(StepStatus.InProgress, status);
            Assert.AreEqual(1, checker.CompletedTurns, "обе ветви обматываются разом: один оборот — один виток");
        }

        [Test]
        public void WrapAroundBight_OneTurnCompletesOneTurnStep()
        {
            var checker = BeginWrap(1);
            StepStatus status = StepStatus.InProgress;
            foreach (var point in ThroatTurn(-2f, 0.3f))
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                if (status != StepStatus.InProgress) break;
            }
            Assert.AreEqual(StepStatus.Completed, status);
        }

        [Test]
        public void Validate_FixedBightWithoutCenterline_ReportsClearError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            try
            {
                knot.strands = new List<Strand>
                {
                    new Strand { id = "A", fixedOnly = true, isBight = true },
                    new Strand { id = "B", startPath = new List<Vector2> { Vector2.zero, Vector2.one } }
                };
                knot.steps = new List<KnotStep>
                {
                    new TraceStep { strandId = "B", points = new List<Vector2> { Vector2.one, new Vector2(2f, 1f) } }
                };

                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
                StringAssert.Contains("«A»", errors[0]);
                StringAssert.Contains("петл", errors[0]);
                StringAssert.Contains("осев", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }
    }
}
