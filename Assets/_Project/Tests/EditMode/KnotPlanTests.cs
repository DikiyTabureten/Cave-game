using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Посегментная сборка геометрии: ход по точкам для любой пряди и после любого шага,
    /// перехлёсты со всеми уложенными участками всех прядей.
    /// </summary>
    public class KnotPlanTests
    {
        private const float Spacing = 0.05f;
        private const float Joint = 1e-4f;

        // Прядь A лежит по y = 0 от x = −6 до x = 6 и не двигается.
        private static readonly Vector2[] AStanding = { new Vector2(-6f, 0f), new Vector2(0f, 0f), new Vector2(6f, 0f) };

        private static Strand A => new Strand { id = "A", fixedOnly = true };
        private static Strand B => new Strand { id = "B" };

        private static TraceStep Trace(string strand) => new TraceStep { strandId = strand, hint = strand };

        [Test]
        public void SecondStrandTrace_CrossesFirst_GeometryAndLayerAreBuilt()
        {
            // B снизу вверх поперёк A при x = 1.
            var result = new KnotPlan(Spacing)
                .AddStrand(A, AStanding)
                .AddStrand(B, new[] { new Vector2(1f, -4f), new Vector2(1f, -2f) })
                .Trace(Trace("B"), new[] { new Vector2(1f, 2f), new Vector2(1f, 4f) })
                .Build();

            var stepB = (TraceStep)result.Steps[0];
            Assert.Greater(stepB.points.Count, 10);
            PolylineTests.AssertVector(result.Strands[1].startPath.Last(), stepB.points[0], Joint);
            PolylineTests.AssertVector(new Vector2(1f, 4f), stepB.points.Last(), Joint);

            Assert.AreEqual(1, result.Crossings.Count);
            var crossing = result.Crossings[0];
            Assert.AreEqual(0, crossing.stepIndex);
            Assert.AreEqual(KnotCrossing.StandingPart, crossing.otherStepIndex);
            Assert.AreEqual("A", crossing.otherStrandId);
            Assert.IsTrue(crossing.isOver, "первый проход ведомой пряди — НАД");
            PolylineTests.AssertVector(new Vector2(1f, 0f), crossing.position, 0.01f);
            Assert.AreEqual(7f, crossing.otherDistance, 0.02f, "место на коренной A: 7 от её начала");
        }

        [Test]
        public void StepsABA_ThirdStepContinuesWhereAEndedFirst()
        {
            var aStanding = new[] { new Vector2(-6f, 0f), new Vector2(-4f, 0f) };
            var a1 = new[] { new Vector2(-2f, 0f), new Vector2(0f, 1f) };
            var a3 = new[] { new Vector2(2f, 2f), new Vector2(4f, 2f) };

            var result = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = "A" }, aStanding)
                .AddStrand(B, new[] { new Vector2(5f, -5f), new Vector2(5f, -3f) })
                .Trace(Trace("A"), a1)
                .Trace(Trace("B"), new[] { new Vector2(5f, -1f) })
                .Trace(Trace("A"), a3)
                .Build();

            var first = ((TraceStep)result.Steps[0]).points;
            var third = ((TraceStep)result.Steps[2]).points;
            PolylineTests.AssertVector(first.Last(), third[0], Joint);

            // Шаги одной пряди — один сплайн: то же, что у пряди A без шага B посередине.
            var alone = KnotBuilder.Build(aStanding, new IReadOnlyList<Vector2>[] { a1, a3 }, Spacing);
            CollectionAssert.AreEqual(alone.Steps[0], first);
            CollectionAssert.AreEqual(alone.Steps[1], third);
        }

        [Test]
        public void TraceAfterWrapWithGuide_StartsAtLastGuidePoint()
        {
            var guide = new List<Vector2> { new Vector2(-1f, 0f), new Vector2(0f, 0.8f), new Vector2(0.8f, 0f), new Vector2(0f, -1f) };
            var result = new KnotPlan(Spacing, new[] { AnchorDefinition.Circle("ring", AnchorKind.Ring, Vector2.zero, 0.4f) })
                .AddStrand(new Strand { id = "A" }, new[] { new Vector2(-4f, 0f), new Vector2(-1f, 0f) })
                .Wrap(new WrapStep { strandId = "A", hint = "A", targetAnchorId = "ring", guidePoints = guide })
                .Trace(Trace("A"), new[] { new Vector2(-1f, -2f), new Vector2(-3f, -2f) })
                .Build();

            PolylineTests.AssertVector(guide.Last(), ((TraceStep)result.Steps[1]).points[0], Joint);
        }

        [Test]
        public void TraceAfterWrapWithoutGuide_StartsAtRecipePoint()
        {
            var end = new Vector2(0.2f, -1f);
            var result = new KnotPlan(Spacing, new[] { AnchorDefinition.Circle("ring", AnchorKind.Ring, Vector2.zero, 0.4f) })
                .AddStrand(new Strand { id = "A" }, new[] { new Vector2(-4f, 0f), new Vector2(-1f, 0f) })
                .Wrap(new WrapStep { strandId = "A", hint = "A", targetAnchorId = "ring" }, end)
                .Trace(Trace("A"), new[] { new Vector2(-1f, -2f), new Vector2(-3f, -2f) })
                .Build();

            PolylineTests.AssertVector(end, ((TraceStep)result.Steps[1]).points[0], Joint);
        }

        [Test]
        public void TraceAfterFollow_StartsAtEndOfLane()
        {
            var follow = new FollowStep
            {
                strandId = "A", hint = "A", alongStrandId = "A", alongSteps = 1, reverse = true, laneOffset = 0.3f
            };
            var result = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = "A" }, new[] { new Vector2(-4f, 0f), new Vector2(0f, 0f) })
                .Trace(Trace("A"), new[] { new Vector2(2f, 1f), new Vector2(4f, 0f) })
                .Follow(follow)
                .Trace(Trace("A"), new[] { new Vector2(-1f, -2f), new Vector2(-3f, -3f) })
                .Build();

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            try
            {
                result.ApplyTo(knot);
                var lane = new KnotGeometry(knot).Segment(1);
                Assert.Greater(lane.Count, 2);
                PolylineTests.AssertVector(lane.Last(), ((TraceStep)result.Steps[2]).points[0], Joint);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void SecondStrand_ExplicitLayersAreApplied()
        {
            // B поднимается через A при x = 1 и опускается обратно при x = 3.
            var result = new KnotPlan(Spacing)
                .AddStrand(A, AStanding)
                .AddStrand(B, new[] { new Vector2(1f, -4f), new Vector2(1f, -2f) })
                .Trace(Trace("B"), new[] { new Vector2(1f, 2f), new Vector2(3f, 2f), new Vector2(3f, -2f) },
                    new[] { false, false })
                .Build();

            Assert.AreEqual(2, result.Crossings.Count);
            Assert.IsTrue(result.Crossings.All(c => !c.isOver));
            Assert.IsTrue(result.Crossings.All(c => c.otherStrandId == "A"));
        }

        [Test]
        public void SecondStrand_AutomaticLayersAlternateAlongEachStrand()
        {
            // B: вверх через A (x = 0), вправо, вниз через A (x = 3), влево через свою же начальную часть.
            var result = new KnotPlan(Spacing)
                .AddStrand(A, AStanding)
                .AddStrand(B, new[] { new Vector2(0f, -5f), new Vector2(0f, -3f) })
                .Trace(Trace("B"), new[]
                {
                    new Vector2(0f, 2f), new Vector2(3f, 2f), new Vector2(3f, -2f), new Vector2(-2f, -1.6f)
                })
                .Build();

            Assert.AreEqual(3, result.Crossings.Count);
            AssertAlternates(result, "B");
            AssertAlternates(result, "A");
        }

        [Test]
        public void SecondStrand_Layout_DrawsCrossingOnTheUpperStrand()
        {
            var result = new KnotPlan(Spacing)
                .AddStrand(A, AStanding)
                .AddStrand(B, new[] { new Vector2(1f, -4f), new Vector2(1f, -2f) })
                .Trace(Trace("B"), new[] { new Vector2(1f, 2f), new Vector2(1f, 4f) })
                .Build();

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            try
            {
                result.ApplyTo(knot);
                CollectionAssert.IsEmpty(knot.Validate());
                var layout = new KnotLayout(knot);
                var draws = layout.DrawableCrossings(knot, 0.55f, 0.22f);
                Assert.AreEqual(1, draws.Count);
                Assert.AreEqual("B", draws[0].UpperStrandId);
                Assert.AreEqual(0, draws[0].UpperStep);
                var chain = layout.Chains[draws[0].UpperChain];
                PolylineTests.AssertVector(new Vector2(1f, 0f), chain.Rope.PointAt(draws[0].UpperDistance), 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void SecondStrandTrace_CanBeTiedInSession()
        {
            var result = new KnotPlan(Spacing)
                .AddStrand(A, AStanding)
                .AddStrand(B, new[] { new Vector2(1f, -4f), new Vector2(1f, -2f) })
                .Trace(Trace("B"), new[] { new Vector2(1f, 2f), new Vector2(1f, 4f) })
                .Build();

            var session = new KnotSession(result.Strands, result.Steps, 0.5f, 0.8f);
            var points = ((TraceStep)result.Steps[0]).points;
            Assert.IsTrue(session.PointerDown(points[0]));
            foreach (var p in points) session.PointerMove(p);
            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        /// <summary>Вдоль пряди проходы через пересечения чередуются: над, под, над…</summary>
        private static void AssertAlternates(KnotPlan.Result result, string strandId)
        {
            var passes = new List<(int part, float distance, bool over)>();
            foreach (var c in result.Crossings)
            {
                if (result.Steps[c.stepIndex].strandId == strandId) passes.Add((c.stepIndex, c.distance, c.isOver));
                if (c.otherStrandId == strandId) passes.Add((c.otherStepIndex, c.otherDistance, !c.isOver));
            }

            var ordered = passes.OrderBy(p => p.part).ThenBy(p => p.distance).ToList();
            Assert.Greater(ordered.Count, 1, $"у пряди {strandId} мало проходов");
            for (int i = 1; i < ordered.Count; i++)
            {
                Assert.AreNotEqual(ordered[i - 1].over, ordered[i].over, $"прядь {strandId}: проходы {i - 1} и {i} не чередуются");
            }
        }
    }
}
