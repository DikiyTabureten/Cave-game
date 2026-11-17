using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Доработки обмотки и карабина (Промт 7): слой витка виден до закрытия оборота, ход по точкам после обмотки
    /// начинается из реального конца следа, путь сквозь кольцо пересекает его контур дважды с разными слоями.
    /// </summary>
    public class WrapRefinementTests
    {
        private static readonly Vector2 PostCenter = new Vector2(3f, 0f);
        private const float PostRadius = 0.4f;
        private const float TraceTolerance = 0.35f;

        private static readonly Vector2 RingCenter = new Vector2(3f, 0f);
        private const float RingRadius = 0.45f;

        private static Strand StrandA()
        {
            return new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), new Vector2(2f, 0f) } };
        }

        private static void AddSegment(List<Vector2> points, Vector2 from, Vector2 to, int count = 20)
        {
            for (int i = points.Count == 0 ? 0 : 1; i <= count; i++) points.Add(Vector2.Lerp(from, to, i / (float)count));
        }

        // --- 1. Слой витка известен до закрытия оборота ---

        [Test]
        public void LineWrap_LayerOfFirstCrossingIsKnownBeforeTurnCloses()
        {
            var anchors = new[] { AnchorDefinition.Segment("bar", AnchorKind.Post, new Vector2(-3f, 0f), new Vector2(3f, 0f), 0.3f) };
            var step = new WrapStep { targetAnchorId = "bar", turns = 1, clockwise = true };
            var checker = (WrapChecker)step.CreateChecker(new StepCheckerContext(1f, 0.8f, anchors));
            checker.Begin(null);

            // Сверху вниз через линию y = 0: при clockwise это «над». Оборот ещё не закрыт.
            var points = new List<Vector2>();
            AddSegment(points, new Vector2(0f, 0.6f), new Vector2(0f, -0.6f));
            foreach (var point in points) checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));

            Assert.AreEqual(0, checker.CompletedTurns);
            Assert.AreEqual(0, checker.Crossings.Count, "засчитанных витков нет");
            Assert.AreEqual(1, checker.LiveCrossings.Count, "пересечение видно сразу");
            Assert.IsTrue(checker.LiveCrossings[0].IsOver);

            // Закрываем виток снизу вверх: второе пересечение — «под», виток засчитан.
            points.Clear();
            AddSegment(points, new Vector2(0f, -0.6f), new Vector2(0.5f, -0.6f));
            AddSegment(points, new Vector2(0.5f, -0.6f), new Vector2(0.5f, 0.6f));
            foreach (var point in points) checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));

            Assert.AreEqual(1, checker.CompletedTurns);
            Assert.AreEqual(2, checker.LiveCrossings.Count);
            Assert.IsFalse(checker.LiveCrossings[1].IsOver);
        }

        // --- 2. Стык следа обмотки со следующим ходом по точкам ---

        private static KnotSession WrapThenTraceSession(TraceStep trace)
        {
            var steps = new List<KnotStep>
            {
                new WrapStep { strandId = "A", targetAnchorId = "post", turns = 1, clockwise = true },
                trace
            };
            var anchors = new[] { AnchorDefinition.Circle("post", AnchorKind.Post, PostCenter, PostRadius) };
            return new KnotSession(new[] { StrandA() }, steps, 0.6f, 0.8f, 1f, anchors);
        }

        private static TraceStep TraceDown()
        {
            return new TraceStep
            {
                strandId = "A", tolerance = TraceTolerance,
                points = new List<Vector2> { new Vector2(2f, 0f), new Vector2(2f, -1f), new Vector2(2f, -2f) }
            };
        }

        /// <summary>Обнос по часовой на радиусе 1.2: след кончается в (1.8, 0), а не там, где начинается следующий шаг.</summary>
        private static void WrapWideOfStart(KnotSession session)
        {
            Assert.IsTrue(session.PointerDown(new Vector2(2f, 0f)));
            var arc = LoopCheckerTests.Arc(PostCenter, 1.2f, true, 360f, 96, startDegrees: 180f);
            for (int i = 0; i < arc.Count && session.CurrentStepIndex == 0; i++) session.PointerMove(arc[i]);
            Assert.AreEqual(1, session.CurrentStepIndex, "обнос засчитан");
        }

        [Test]
        public void TraceAfterWrap_StartsAtTrailEnd_WithoutLongJump()
        {
            var session = WrapThenTraceSession(TraceDown());
            WrapWideOfStart(session);

            var trail = ((WrapChecker)session.Checker(0)).Trail;
            Vector2 trailEnd = trail[trail.Count - 1];
            var path = session.CurrentPath;
            PolylineTests.AssertVector(trailEnd, path.Start);
            PolylineTests.AssertVector(trailEnd, session.EndPosition);
            Assert.LessOrEqual(Vector2.Distance(path[0], path[1]), TraceTolerance, "стык не длиннее допуска");

            // Довести конец по пути без отклонений и проверить, что в уложенной пряди нет скачков.
            for (float d = 0.05f; d <= path.Length + 0.05f && session.State != KnotSessionState.Completed; d += 0.05f)
            {
                session.PointerMove(path.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение на {d:0.00}");
            }
            Assert.AreEqual(KnotSessionState.Completed, session.State);

            // В уложенной пряди за последней точкой следа сразу идёт стык, без скачка к началу пути данных.
            var worked = session.Rope.Worked("A");
            int joint = trail.Count - 1;
            PolylineTests.AssertVector(trailEnd, worked[joint]);
            Assert.LessOrEqual(Vector2.Distance(worked[joint], worked[joint + 1]), TraceTolerance);
            PolylineTests.AssertVector(new Vector2(2f, -2f), worked[worked.Count - 1]);
        }

        [Test]
        public void TraceAfterWrap_MapsLaidDistanceBackToDataPath()
        {
            var session = WrapThenTraceSession(TraceDown());
            WrapWideOfStart(session);

            var trail = ((WrapChecker)session.Checker(0)).Trail;
            Vector2 trailEnd = trail[trail.Count - 1];
            var data = new Polyline(TraceDown().points);
            float expectedFrom = data.ClosestDistance(trailEnd, 0f, data.Length, out float expectedGap);

            var joined = (IJoinedPathChecker)session.CurrentChecker;
            Assert.AreEqual(expectedFrom, joined.JoinFrom, 1e-3f, "стык ведёт в ближайшую точку пути данных");
            Assert.AreEqual(expectedGap, joined.JoinLength, 1e-3f);
            Assert.AreEqual(expectedFrom, joined.DataDistance(joined.JoinLength * 0.5f), 1e-4f, "на стыке путь данных ещё не уложен");
            Assert.AreEqual(expectedFrom + 1f, joined.DataDistance(joined.JoinLength + 1f), 1e-4f);
        }

        [Test]
        public void TraceAfterTrace_IsNotRebuilt()
        {
            // Без обмотки шаг берёт путь из данных как есть, даже если его начало не совпало с концом пряди.
            var steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", points = new List<Vector2> { new Vector2(2f, 0f), new Vector2(3f, 0f) } },
                new TraceStep { strandId = "A", points = new List<Vector2> { new Vector2(3.1f, 0f), new Vector2(3.1f, -1f) } }
            };
            var session = new KnotSession(new[] { StrandA() }, steps, 0.6f, 0.8f);
            Assert.IsTrue(session.PointerDown(new Vector2(2f, 0f)));
            for (float x = 2.05f; x <= 3.01f && session.CurrentStepIndex == 0; x += 0.05f) session.PointerMove(new Vector2(x, 0f));
            Assert.AreEqual(1, session.CurrentStepIndex);

            PolylineTests.AssertVector(new Vector2(3.1f, 0f), session.CurrentPath.Start);
            Assert.AreEqual(0f, ((IJoinedPathChecker)session.CurrentChecker).JoinLength);
        }

        // --- 3. Сквозь кольцо ---

        [Test]
        public void PathThroughRing_CrossesContourTwice_WithOppositeLayers()
        {
            var ring = AnchorDefinition.Circle("carabiner", AnchorKind.Carabiner, RingCenter, RingRadius);
            var path = new Polyline(new[] { new Vector2(1f, 0.1f), new Vector2(5f, 0.1f) });

            var crossings = RingContour.Crossings(path, ring);

            Assert.AreEqual(2, crossings.Count);
            Assert.AreNotEqual(crossings[0].IsOver, crossings[1].IsOver);
            Assert.IsTrue(crossings[0].IsOver, "по умолчанию первая сторона — над");
            Assert.Less(crossings[0].Distance, crossings[1].Distance);
            float contourRadius = RingContour.ContourRadius(ring.shape);
            Assert.AreEqual(contourRadius, Vector2.Distance(crossings[0].Position, RingCenter), 0.01f);
        }

        [Test]
        public void PathPastRing_DoesNotCrossIt_AndPostIsNotARing()
        {
            var ring = AnchorDefinition.Circle("carabiner", AnchorKind.Carabiner, RingCenter, RingRadius);
            var past = new Polyline(new[] { new Vector2(1f, 1f), new Vector2(5f, 1f) });
            Assert.AreEqual(0, RingContour.Crossings(past, ring).Count);

            Assert.IsTrue(RingContour.IsRing(ring));
            Assert.IsTrue(RingContour.IsRing(AnchorDefinition.Circle("ring", AnchorKind.Ring, RingCenter, RingRadius)));
            Assert.IsFalse(RingContour.IsRing(AnchorDefinition.Circle("post", AnchorKind.Post, RingCenter, RingRadius)));
        }

        [Test]
        public void CrossingFinder_TraceThroughRing_GetsTwoAnchorCrossingsWithOppositeLayers()
        {
            var strands = new[] { StrandA() };
            var steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", points = new List<Vector2> { new Vector2(2f, 0f), new Vector2(3f, 0.1f), new Vector2(4.5f, 0.1f) } }
            };
            var segments = new List<IReadOnlyList<Vector2>> { ((TraceStep)steps[0]).points };
            var anchors = new[] { AnchorDefinition.Circle("carabiner", AnchorKind.Carabiner, RingCenter, RingRadius) };

            var crossings = KnotCrossingFinder.Find(strands, steps, segments, anchors, null);

            Assert.AreEqual(2, crossings.Count);
            Assert.IsTrue(crossings.TrueForAll(c => c.IsAnchor && c.anchorId == "carabiner"));
            Assert.IsTrue(crossings[0].isOver);
            Assert.IsFalse(crossings[1].isOver);
        }

        [Test]
        public void CrossingFinder_TracePastPost_HasNoCrossings()
        {
            var strands = new[] { StrandA() };
            var steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", points = new List<Vector2> { new Vector2(2f, 0f), new Vector2(4.5f, 0f) } }
            };
            var segments = new List<IReadOnlyList<Vector2>> { ((TraceStep)steps[0]).points };
            var anchors = new[] { AnchorDefinition.Circle("post", AnchorKind.Post, RingCenter, RingRadius) };

            Assert.AreEqual(0, KnotCrossingFinder.Find(strands, steps, segments, anchors, null).Count);
        }

        [Test]
        public void WrapAroundCarabiner_ThroughTheHole_CountsTurn_AndCrossesRingTwice()
        {
            var ring = AnchorDefinition.Circle("carabiner", AnchorKind.Carabiner, RingCenter, RingRadius);
            var step = new WrapStep { targetAnchorId = "carabiner", turns = 1, clockwise = true };
            var checker = (WrapChecker)step.CreateChecker(new StepCheckerContext(1f, 0.8f, new[] { ring }));
            checker.Begin(null);

            // Сквозь отверстие слева направо чуть выше центра, затем снаружи снизу обратно влево.
            var points = new List<Vector2>();
            AddSegment(points, new Vector2(2f, 0.1f), new Vector2(4f, 0.1f), 40);
            var arc = LoopCheckerTests.Arc(RingCenter, 1f, true, 200f, 48, startDegrees: 6f);
            points.AddRange(arc);

            var status = StepStatus.InProgress;
            foreach (var point in points)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                if (status != StepStatus.InProgress) break;
            }

            Assert.AreEqual(StepStatus.Completed, status, "обнос сквозь карабин засчитан");
            Assert.AreSame(ring, checker.Ring);
            var crossings = RingContour.Crossings(new Polyline(checker.Trail), ring);
            Assert.AreEqual(2, crossings.Count);
            Assert.AreNotEqual(crossings[0].IsOver, crossings[1].IsOver);
        }
    }
}
