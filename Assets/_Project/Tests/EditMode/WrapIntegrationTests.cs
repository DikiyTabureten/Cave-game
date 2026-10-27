using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Обмотка в раннере и повтор пути вдоль своей же пряди: то, на чём собраны восьмёрка одним концом и штык.
    /// </summary>
    public class WrapIntegrationTests
    {
        private static readonly Vector2 PostCenter = new Vector2(3f, 0f);
        private const float PostRadius = 0.4f;

        private static Strand StrandA()
        {
            return new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), new Vector2(2f, 0f) } };
        }

        private static KnotSession WrapThenFollowSession(out WrapStep wrap)
        {
            wrap = new WrapStep { strandId = "A", targetAnchorId = "post", turns = 1, clockwise = true };
            var steps = new List<KnotStep>
            {
                wrap,
                new FollowStep { strandId = "A", alongStrandId = "A", alongStandingPart = true, reverse = true, corridor = 0.5f }
            };
            var anchors = new[] { AnchorDefinition.Circle("post", AnchorKind.Post, PostCenter, PostRadius) };
            return new KnotSession(new[] { StrandA() }, steps, 0.6f, 0.8f, 1f, anchors);
        }

        [Test]
        public void RopeState_RemembersWorkedPiecesOfEachStep()
        {
            var state = new RopeState(new[] { StrandA() });
            state.Append("A", new[] { new Vector2(2f, 0f), new Vector2(3f, 0f) });
            state.Append("A", new[] { new Vector2(3f, 0f), new Vector2(3f, 1f), new Vector2(2f, 1f) });

            Assert.AreEqual(2, state.WorkedStepCount("A"));
            CollectionAssert.AreEqual(new[] { new Vector2(2f, 0f), new Vector2(3f, 0f) }, state.WorkedSteps("A", 1));
            Assert.AreEqual(4, state.WorkedSteps("A", 2).Count);
        }

        [Test]
        public void WrapStep_RopeEndFollowsPointer_AndTrailIsLaidOnCompletion()
        {
            var session = WrapThenFollowSession(out _);
            Vector2 start = new Vector2(2f, 0f);
            Assert.IsTrue(session.PointerDown(start));

            // По часовой от левой точки опоры: вверх, вправо, вниз и обратно влево.
            var arc = LoopCheckerTests.Arc(PostCenter, 1f, true, 360f, 72, startDegrees: 180f);
            for (int i = 1; i < arc.Count && session.CurrentStepIndex == 0; i++)
            {
                session.PointerMove(arc[i]);
                if (session.CurrentStepIndex == 0)
                {
                    PolylineTests.AssertVector(arc[i], session.EndPosition);
                    Assert.Greater(session.StepProgress, -0.01f);
                }
            }

            Assert.AreEqual(1, session.CurrentStepIndex, "обнос засчитан");
            var worked = session.Rope.Worked("A");
            Assert.Greater(worked.Count, 50, "след обмотки уложен в прядь");
            PolylineTests.AssertVector(start, worked[0]);
        }

        [Test]
        public void WrapStepWithGuide_ShowsGuide_ButLaysTheTrail()
        {
            var session = WrapThenFollowSession(out var wrap);
            var arc = LoopCheckerTests.Arc(PostCenter, 1f, true, 360f, 72, startDegrees: 180f);
            wrap.guidePoints = arc;
            session = new KnotSession(session.Strands, new List<KnotStep> { wrap }, 0.6f, 0.8f, 1f,
                new[] { AnchorDefinition.Circle("post", AnchorKind.Post, PostCenter, PostRadius) });

            Assert.IsNotNull(session.CurrentPath, "пунктир есть");
            PolylineTests.AssertVector(arc[0], session.CurrentPath.Start);

            // Ведём рядом с пунктиром, но не по нему: уложиться должен след, а не пунктир.
            Assert.IsTrue(session.PointerDown(new Vector2(2f, 0f)));
            var drawn = LoopCheckerTests.Arc(PostCenter, 1.2f, true, 360f, 72, startDegrees: 180f);
            foreach (var point in drawn) session.PointerMove(point);

            Assert.AreEqual(KnotSessionState.Completed, session.State);
            var worked = session.Rope.Worked("A");
            Assert.AreEqual(1.2f, Vector2.Distance(worked[worked.Count / 2], PostCenter), 0.05f);
        }

        [Test]
        public void WrapStep_ProgressGrowsWithTurns()
        {
            var session = WrapThenFollowSession(out var wrap);
            wrap.turns = 2;
            session = new KnotSession(session.Strands, new List<KnotStep> { wrap }, 0.6f, 0.8f, 1f,
                new[] { AnchorDefinition.Circle("post", AnchorKind.Post, PostCenter, PostRadius) });
            Assert.IsTrue(session.PointerDown(new Vector2(2f, 0f)));

            var arc = LoopCheckerTests.Arc(PostCenter, 1f, true, 360f, 72, startDegrees: 180f);
            for (int i = 1; i < arc.Count; i++) session.PointerMove(arc[i]);

            Assert.AreEqual(0.5f, session.StepProgress, 0.01f);
        }

        [Test]
        public void FollowAlongOwnStandingPart_StartsAtItsFarEndWhenReversed()
        {
            var session = WrapThenFollowSession(out _);
            Assert.IsTrue(session.PointerDown(new Vector2(2f, 0f)));
            var arc = LoopCheckerTests.Arc(PostCenter, 1f, true, 360f, 72, startDegrees: 180f);
            for (int i = 1; i < arc.Count && session.CurrentStepIndex == 0; i++) session.PointerMove(arc[i]);

            var follow = (FollowChecker)session.CurrentChecker;
            PolylineTests.AssertVector(new Vector2(2f, 0f), follow.Reference.Start);
            PolylineTests.AssertVector(new Vector2(-2f, 0f), follow.Reference.End);

            for (float d = 0.05f; d <= follow.Reference.Length && session.State != KnotSessionState.Completed; d += 0.05f)
            {
                session.PointerMove(follow.Reference.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение на повторе пути, {d:0.00}");
            }
            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void FollowAlongFirstStepsOfOwnStrand_IgnoresLaterPieces()
        {
            var state = new RopeState(new[] { StrandA() });
            state.Append("A", new[] { new Vector2(2f, 0f), new Vector2(4f, 0f) });
            state.Append("A", new[] { new Vector2(4f, 0f), new Vector2(4f, 3f) });

            var step = new FollowStep { strandId = "A", alongStrandId = "A", alongSteps = 1, reverse = true };
            var checker = (FollowChecker)step.CreateChecker(new StepCheckerContext(1f, 0.8f));
            checker.Begin(state);

            PolylineTests.AssertVector(new Vector2(4f, 0f), checker.Reference.Start);
            PolylineTests.AssertVector(new Vector2(2f, 0f), checker.Reference.End);
        }

        [Test]
        public void FollowAlongItself_IsValidOnlyForStandingPartOrFirstSteps()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand> { StrandA() };
            knot.steps.Add(new FollowStep { strandId = "A", alongStrandId = "A" });
            knot.steps.Add(new FollowStep { strandId = "A", alongStrandId = "A", alongStandingPart = true });
            knot.steps.Add(new FollowStep { strandId = "A", alongStrandId = "A", alongSteps = 1 });
            try
            {
                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count);
                StringAssert.Contains("Шаг 1", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }
    }
}
