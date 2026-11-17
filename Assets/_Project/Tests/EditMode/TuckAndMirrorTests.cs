using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Промт 5: ход по точкам «под витками» сразу после обмотки, зеркальная обмотка,
    /// обмотки двух прядей друг вокруг друга.
    /// </summary>
    public class TuckAndMirrorTests
    {
        // Неподвижная прядь T лежит вдоль y = 0 слева направо: «слева» от неё — сверху (y > 0).
        private const float Height = 0.6f;
        private const float MinSpacing = 0.2f;
        private static readonly Vector2 LineStart = new Vector2(-4f, 0f);
        private static readonly Vector2 LineEnd = new Vector2(4f, 0f);
        private static readonly Vector2 WrapStart = new Vector2(0f, Height);

        private static Strand StrandT() =>
            new Strand { id = "T", fixedOnly = true, startPath = new List<Vector2> { LineStart, LineEnd } };

        private static Strand StrandA() =>
            new Strand { id = "A", startPath = new List<Vector2> { new Vector2(0f, 2f), WrapStart } };

        /// <summary>Два витка вокруг T при clockwise: НАД в x = 0 и x = −0.8, витки идут влево.</summary>
        private static WrapStep TwoTurnsLeft() => new WrapStep
        {
            strandId = "A", targetStrandId = "T", turns = 2, clockwise = true, minSpacing = MinSpacing,
            advance = WrapAdvance.TowardPoint, advancePoint = LineStart
        };

        /// <summary>
        /// Один виток вокруг горизонтальной линии y = 0 при clockwise = true: сверху вниз НАД линией в x,
        /// сдвиг на <paramref name="shift"/> снизу, обратно вверх ПОД линией.
        /// </summary>
        private static List<Vector2> LineTurn(float x, float shift)
        {
            var points = new List<Vector2>();
            AddSegment(points, new Vector2(x, Height), new Vector2(x, -Height));
            AddSegment(points, new Vector2(x, -Height), new Vector2(x + shift, -Height));
            AddSegment(points, new Vector2(x + shift, -Height), new Vector2(x + shift, Height));
            return points;
        }

        private static List<Vector2> TwoTurnsTrajectory() => Join(LineTurn(0f, -0.4f), LineTurn(-0.8f, -0.4f));

        private static void AddSegment(List<Vector2> points, Vector2 from, Vector2 to, int count = 12)
        {
            for (int i = points.Count == 0 ? 0 : 1; i <= count; i++) points.Add(Vector2.Lerp(from, to, i / (float)count));
        }

        private static List<Vector2> Join(params List<Vector2>[] parts)
        {
            var points = new List<Vector2>();
            foreach (var part in parts)
            {
                if (points.Count > 0) AddSegment(points, points[points.Count - 1], part[0]);
                points.AddRange(part);
            }
            return points;
        }

        /// <summary>Ломаная по опорным точкам, густо, как ведёт мышь.</summary>
        private static List<Vector2> Dense(params Vector2[] corners)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Length; i++) AddSegment(points, corners[i - 1], corners[i], 20);
            return points;
        }

        private static List<Vector2> Reflect(IEnumerable<Vector2> points, MirrorAxis axis)
        {
            var result = new List<Vector2>();
            foreach (var point in points) result.Add(axis.Reflect(point));
            return result;
        }

        private static List<Vector2> Shift(IEnumerable<Vector2> points, Vector2 offset)
        {
            var result = new List<Vector2>();
            foreach (var point in points) result.Add(point + offset);
            return result;
        }

        private static StepStatus Feed(IStepChecker checker, IEnumerable<Vector2> points, out bool sawDeviation)
        {
            var status = StepStatus.InProgress;
            sawDeviation = false;
            foreach (var point in points)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                sawDeviation |= checker.IsDeviating;
                if (status != StepStatus.InProgress) break;
            }
            return status;
        }

        private static StepStatus Feed(IStepChecker checker, IEnumerable<Vector2> points) => Feed(checker, points, out _);

        private static readonly StepCheckerContext Context = new StepCheckerContext(1f, 0.8f);

        /// <summary>Состояние после двух витков A вокруг T: обмотка записана в RopeState.</summary>
        private static RopeState StateAfterTwoTurns()
        {
            var state = new RopeState(new[] { StrandA(), StrandT() });
            var wrap = (WrapChecker)TwoTurnsLeft().CreateChecker(Context);
            wrap.Begin(state);
            Assert.AreEqual(StepStatus.Completed, Feed(wrap, TwoTurnsTrajectory()));
            state.RecordWrap("A", WrapRecord.From(wrap));
            state.Append("A", wrap.Trail);
            return state;
        }

        private static TraceStep Tuck(params Vector2[] corners) => new TraceStep
        {
            strandId = "A", points = new List<Vector2>(corners), tolerance = 0.35f, tuckUnderWraps = true
        };

        // Конец после обмотки — в (−1.2, 0.6). Внутри витков — вдоль линии, чуть выше неё, в сторону своего конца.
        private static readonly Vector2[] UnderRoute =
        {
            new Vector2(-1.2f, Height), new Vector2(-1.5f, 0.05f), new Vector2(0.6f, 0.05f), new Vector2(1f, 0.4f)
        };

        // Тот же путь, но витки пройдены поверху: далеко от линии, по их верхней части.
        private static readonly Vector2[] OverRoute =
        {
            new Vector2(-1.2f, Height), new Vector2(-1.5f, 0.05f), new Vector2(-1f, 0.05f), new Vector2(-1f, 0.5f),
            new Vector2(0.6f, 0.5f), new Vector2(1f, 0.4f)
        };

        // ---------- Продеть под витки ----------

        [Test]
        public void WrapLayers_AreInRopeState_RightAfterTheWrap()
        {
            var record = StateAfterTwoTurns().LastWrap("A");

            Assert.IsNotNull(record);
            Assert.AreEqual(4, record.Crossings.Count, "два витка — по два пересечения");
            Assert.AreEqual(new[] { true, false, true, false },
                new[] { record.Crossings[0].IsOver, record.Crossings[1].IsOver, record.Crossings[2].IsOver, record.Crossings[3].IsOver });
            Assert.AreEqual(2, record.Turns);
        }

        [Test]
        public void TuckUnderTwoTurns_Completes_AndBothCrossingsAreUnder()
        {
            var state = StateAfterTwoTurns();
            var checker = (TuckChecker)Tuck(UnderRoute).CreateChecker(Context);
            checker.Begin(state);

            Assert.AreEqual(StepStatus.Completed, Feed(checker, Dense(UnderRoute)));
            Assert.AreEqual(2, checker.Crossings.Count, "по перехлёсту на каждый виток");
            foreach (var crossing in checker.Crossings) Assert.IsFalse(crossing.IsOver, "под витком");
            Assert.Less(checker.Crossings[0].Distance, checker.Crossings[1].Distance, "по порядку вдоль хода");
        }

        [Test]
        public void TuckOverTheTurns_IsNotCounted()
        {
            var state = StateAfterTwoTurns();
            var checker = Tuck(OverRoute).CreateChecker(Context);
            checker.Begin(state);

            Assert.AreEqual(StepStatus.Failed, Feed(checker, Dense(OverRoute), out bool deviation));
            Assert.IsTrue(deviation);
        }

        [Test]
        public void TuckThatMissesATurn_IsNotCounted()
        {
            // Проходит только под ближним к концу витком (x = −0.8) и выходит наружу до второго.
            var route = new[] { new Vector2(-1.2f, Height), new Vector2(-1.5f, 0.05f), new Vector2(-0.6f, 0.05f), new Vector2(-0.6f, 1.2f) };
            var state = StateAfterTwoTurns();
            var checker = Tuck(route).CreateChecker(Context);
            checker.Begin(state);

            Assert.AreNotEqual(StepStatus.Completed, Feed(checker, Dense(route)));
        }

        [Test]
        public void Session_WrapThenTuck_PassesEndToEnd()
        {
            var steps = new List<KnotStep> { TwoTurnsLeft(), Tuck(UnderRoute) };
            var session = new KnotSession(new[] { StrandA(), StrandT() }, steps, 0.6f, 0.8f);

            Assert.IsTrue(session.PointerDown(WrapStart));
            foreach (var point in TwoTurnsTrajectory())
            {
                if (session.CurrentStepIndex != 0) break;
                session.PointerMove(point);
            }
            Assert.AreEqual(1, session.CurrentStepIndex);
            Assert.IsNotNull(session.Rope.LastWrap("A"), "слой витков виден сразу после обмотки");

            foreach (var point in Dense(UnderRoute)) session.PointerMove(point);
            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void Validation_TuckMustFollowAWrapOfItsStrand()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand> { StrandA(), StrandT() };
            knot.steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", points = new List<Vector2> { WrapStart, Vector2.zero } },
                Tuck(UnderRoute)
            };

            var errors = knot.Validate();

            Assert.IsTrue(errors.Exists(e => e.Contains("Шаг 2") && e.Contains("под витки")), string.Join("\n", errors));
            Object.DestroyImmediate(knot);
        }

        [Test]
        public void Validation_TuckRightAfterWrap_IsFine()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand> { StrandA(), StrandT() };
            knot.steps = new List<KnotStep> { TwoTurnsLeft(), Tuck(UnderRoute) };

            CollectionAssert.IsEmpty(knot.Validate());
            Object.DestroyImmediate(knot);
        }

        // ---------- Зеркальная обмотка ----------

        [Test]
        public void MirroredWrap_AroundTheSameLine_ReflectedTrajectoryPasses_UnreflectedDoesNot()
        {
            // Ось узла — вертикаль x = 1. Первая половина витками идёт влево, вторая должна идти вправо.
            var axis = new MirrorAxis(new Vector2(1f, 0f), Vector2.up);
            var state = new RopeState(new[] { StrandA(), StrandT() });
            var source = TwoTurnsLeft();
            var mirrored = WrapMirror.Mirror(source, axis, null, state);

            PolylineTests.AssertVector(new Vector2(6f, 0f), mirrored.advancePoint);
            Assert.AreEqual(WrapAdvance.TowardPoint, mirrored.advance);
            Assert.AreEqual(source.turns, mirrored.turns);

            var reflected = (WrapChecker)mirrored.CreateChecker(Context);
            reflected.Begin(state);
            Assert.AreEqual(StepStatus.Completed, Feed(reflected, Reflect(TwoTurnsTrajectory(), axis)));

            // Та же траектория без отражения, просто перенесённая на место второй половины.
            var shifted = (WrapChecker)mirrored.CreateChecker(Context);
            shifted.Begin(state);
            Assert.AreNotEqual(StepStatus.Completed, Feed(shifted, Shift(TwoTurnsTrajectory(), new Vector2(2f, 0f))));
        }

        [Test]
        public void MirroredWrap_AroundMirroredLine_FlipsDirection()
        {
            // Вертикальные пряди P (x = −2) и Q (x = 2) направлены одинаково, вверх: отражение через x = 0
            // переводит P в Q с тем же направлением, и «над» меняет сторону — clockwise выводится обратным.
            var p = new Strand { id = "P", fixedOnly = true, startPath = new List<Vector2> { new Vector2(-2f, -3f), new Vector2(-2f, 3f) } };
            var q = new Strand { id = "Q", fixedOnly = true, startPath = new List<Vector2> { new Vector2(2f, -3f), new Vector2(2f, 3f) } };
            var a = new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-4f, 0f), new Vector2(-2.6f, 0f) } };
            var b = new Strand { id = "B", startPath = new List<Vector2> { new Vector2(4f, 0f), new Vector2(2.6f, 0f) } };
            var state = new RopeState(new[] { p, q, a, b });
            var axis = new MirrorAxis(Vector2.zero, Vector2.up);
            var source = new WrapStep { strandId = "A", targetStrandId = "P", turns = 1, clockwise = true, minSpacing = MinSpacing };

            var mirrored = WrapMirror.Mirror(source, axis, new Dictionary<string, string> { { "A", "B" }, { "P", "Q" } }, state);

            Assert.AreEqual("B", mirrored.strandId);
            Assert.AreEqual("Q", mirrored.targetStrandId);
            Assert.IsFalse(mirrored.clockwise);

            // Виток вокруг P: НАД — слева направо относительно «вверх», то есть с −x на +x.
            var turn = Dense(new Vector2(-2.6f, 0f), new Vector2(-1.4f, 0f), new Vector2(-1.4f, 0.4f), new Vector2(-2.6f, 0.4f));
            var first = (WrapChecker)source.CreateChecker(Context);
            first.Begin(state);
            Assert.AreEqual(StepStatus.Completed, Feed(first, turn));
            Assert.IsTrue(first.Crossings[0].IsOver);

            var second = (WrapChecker)mirrored.CreateChecker(Context);
            second.Begin(state);
            Assert.AreEqual(StepStatus.Completed, Feed(second, Reflect(turn, axis)));
            Assert.IsTrue(second.Crossings[0].IsOver, "отражённый виток — тоже сначала НАД");
        }

        [Test]
        public void MirroredWrap_ReflectsGuide()
        {
            var source = TwoTurnsLeft();
            source.guidePoints = new List<Vector2> { new Vector2(0f, 1f), new Vector2(-1f, -1f) };
            var axis = new MirrorAxis(new Vector2(2f, 0f), Vector2.up);

            var mirrored = WrapMirror.Mirror(source, axis, null, new RopeState(new[] { StrandA(), StrandT() }));

            Assert.AreEqual(2, mirrored.guidePoints.Count);
            PolylineTests.AssertVector(new Vector2(4f, 1f), mirrored.guidePoints[0]);
            PolylineTests.AssertVector(new Vector2(5f, -1f), mirrored.guidePoints[1]);
            Assert.AreNotSame(source.guidePoints, mirrored.guidePoints);
        }

        // ---------- Обмотка пряди, которая потом сама станет ходовой ----------

        [Test]
        public void WrapBAroundA_ThenAAroundB_NeitherDisturbsTheOther()
        {
            // A лежит вдоль y = 0, B — вдоль x = 0; конец каждой торчит в сторону.
            var a = new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-4f, 0f), new Vector2(-1f, 0f), new Vector2(-1f, Height) } };
            var b = new Strand { id = "B", startPath = new List<Vector2> { new Vector2(0f, -4f), new Vector2(0f, 2f), new Vector2(Height, 2f) } };
            var bAroundA = new WrapStep { strandId = "B", targetStrandId = "A", turns = 1, clockwise = true, minSpacing = MinSpacing };
            var aAroundB = new WrapStep { strandId = "A", targetStrandId = "B", turns = 1, clockwise = true, minSpacing = MinSpacing };
            var session = new KnotSession(new[] { a, b }, new List<KnotStep> { bAroundA, aAroundB }, 0.6f, 0.8f);

            // B: от своего конца к линии A, виток вокруг A в x = −2.5 (сверху вниз — НАД).
            var bTurn = Join(Dense(new Vector2(Height, 2f), new Vector2(-2.5f, Height)), LineTurn(-2.5f, -0.4f));
            Assert.IsTrue(session.PointerDown(bTurn[0]));
            foreach (var point in bTurn) session.PointerMove(point);
            Assert.AreEqual(1, session.CurrentStepIndex);
            var bTrail = new List<Vector2>(session.Rope.Worked("B"));

            // A: от своего конца к линии B, виток вокруг B в y = −2 (B идёт вверх: НАД — с −x на +x).
            var aTurn = Dense(new Vector2(-1f, Height), new Vector2(-0.6f, -2f), new Vector2(0.6f, -2f),
                new Vector2(0.6f, -2.4f), new Vector2(-0.6f, -2.4f));
            Assert.IsTrue(session.PointerDown(aTurn[0]));
            foreach (var point in aTurn) session.PointerMove(point);
            Assert.AreEqual(KnotSessionState.Completed, session.State);

            CollectionAssert.AreEqual(bTrail, session.Rope.Worked("B"), "обмотка A не сдвинула след B");
            var aroundA = session.Rope.LastWrap("B").Line;
            var aroundB = session.Rope.LastWrap("A").Line;
            Assert.AreEqual(a.startPath.Count, aroundA.Count, "B обматывала коренную часть A, как она лежала");
            Assert.AreEqual(b.startPath.Count, aroundB.Count, "A обматывала коренную часть B, как она лежала");
            PolylineTests.AssertVector(a.startPath[0], aroundA.Start);
            PolylineTests.AssertVector(b.startPath[0], aroundB.Start);
        }

        [Test]
        public void WrapAroundStrandWithWorkedPart_TakesItAsLaidAtThatMoment()
        {
            var state = new RopeState(new[] { StrandA(), StrandT() });
            state.Append("T", new[] { LineEnd, new Vector2(4f, 2f) });
            var step = new WrapStep { strandId = "A", targetStrandId = "T", standingPartOnly = false, turns = 1 };
            var checker = (WrapChecker)step.CreateChecker(Context);
            checker.Begin(state);

            state.Append("T", new[] { new Vector2(4f, 2f), new Vector2(0f, 2f) });

            Assert.AreEqual(3, checker.Line.Count, "линия снята при начале обмотки и потом не меняется");
            PolylineTests.AssertVector(new Vector2(4f, 2f), checker.Line.End);
        }
    }
}
