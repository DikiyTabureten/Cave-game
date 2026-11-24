using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Изгиб на середине верёвки (Промт 16, вариант Б). Верёвка A ведётся одиночной линией — точкой середины, от неё
    /// до второй коренной R тянется слабина. Потом окно, уложенное шагом A, становится ведомым изгибом M: две коренные
    /// (A до окна и A после него) неподвижны и уходят от основания в разные стороны, хват — только у вершины.
    /// </summary>
    public class MiddleOfRopeTests
    {
        private const float GrabRadius = 0.5f;
        private const float MaxAdvance = 0.8f;
        private const float HalfGap = 0.13f;

        private static readonly Vector2 LeftBase = new Vector2(-0.5f, 0f);
        private static readonly Vector2 RightBase = new Vector2(0.5f, 0f);
        private static readonly Vector2 Base = new Vector2(0f, 1f);
        private static readonly Vector2 Apex = new Vector2(0f, 2f);

        // Шаг A: от левой коренной вверх, окно-палец (две линии в HalfGap от оси и полукруг), вниз к правой коренной.
        private static List<Vector2> WindowPath()
        {
            var points = new List<Vector2> { LeftBase, new Vector2(-HalfGap, 1f), new Vector2(-HalfGap, 2f) };
            for (int i = 1; i < 10; i++)
            {
                float angle = Mathf.PI - Mathf.PI * i / 10f;
                points.Add(Apex + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * HalfGap);
            }
            points.Add(new Vector2(HalfGap, 2f));
            points.Add(new Vector2(HalfGap, 1f));
            points.Add(RightBase);
            return Densify(points, 0.05f);
        }

        private static List<Vector2> Densify(List<Vector2> controls, float spacing)
        {
            var result = new List<Vector2> { controls[0] };
            for (int i = 1; i < controls.Count; i++)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(controls[i - 1], controls[i]) / spacing));
                for (int k = 1; k <= count; k++) result.Add(Vector2.Lerp(controls[i - 1], controls[i], (float)k / count));
            }
            return result;
        }

        private static float DistanceOf(List<Vector2> path, Vector2 point)
        {
            var line = new Polyline(path);
            return line.ClosestDistance(point, 0f, line.Length, out _);
        }

        private static KnotDefinition Knot()
        {
            var window = WindowPath();
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.grabRadius = GrabRadius;
            knot.maxAdvance = MaxAdvance;
            knot.strands = new List<Strand>
            {
                new Strand
                {
                    id = "A", slackToStrandId = "R",
                    startPath = new List<Vector2> { new Vector2(-2f, 0f), LeftBase }
                },
                new Strand
                {
                    id = "R", fixedOnly = true,
                    startPath = new List<Vector2> { new Vector2(2f, 0f), RightBase }
                },
                new Strand
                {
                    id = "M", isBight = true, bightHalfGap = HalfGap,
                    startPath = Densify(new List<Vector2> { Base, Apex }, 0.05f),
                    middleOf = new BightSource
                    {
                        strandId = "A", stepIndex = 0,
                        from = DistanceOf(window, new Vector2(-HalfGap, 1f)),
                        to = DistanceOf(window, new Vector2(HalfGap, 1f))
                    }
                }
            };
            knot.steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", hint = "петля", points = window },
                // Окно складывают вниз: вершина проходит через основание и уходит дальше.
                new TraceStep { strandId = "M", hint = "вниз", points = Densify(new List<Vector2> { Apex, Base, new Vector2(0f, -1f) }, 0.05f) },
                new TraceStep { strandId = "M", hint = "вбок", points = Densify(new List<Vector2> { new Vector2(0f, -1f), new Vector2(1f, -1f) }, 0.05f) }
            };
            knot.crossings = new List<KnotCrossing>();
            return knot;
        }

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

        private static void Trace(KnotSession session, IReadOnlyList<Vector2> points)
        {
            foreach (var point in points.Skip(1)) session.PointerMove(point);
        }

        private static KnotSession OnFoldStep(KnotDefinition knot)
        {
            var session = new KnotSession(knot);
            Assert.IsTrue(session.PointerDown(LeftBase));
            Trace(session, knot.Trace(0).points);
            Assert.AreEqual(1, session.CurrentStepIndex);
            return session;
        }

        [Test]
        public void ValidKnot_HasNoErrors()
        {
            CollectionAssert.IsEmpty(Track(Knot()).Validate());
        }

        [Test]
        public void Validate_CatchesBrokenMiddleAndSlack()
        {
            var knot = Track(Knot());
            knot.strands[0].slackToStrandId = "X";
            knot.strands[2].middleOf.from = 5f;
            knot.strands[2].middleOf.to = 1f;
            var errors = knot.Validate();
            Assert.IsTrue(errors.Any(e => e.Contains("слабин")), string.Join("\n", errors));
            Assert.IsTrue(errors.Any(e => e.Contains("середин")), string.Join("\n", errors));

            knot = Track(Knot());
            knot.strands[2].isBight = false;
            Assert.IsTrue(knot.Validate().Any(e => e.Contains("середин")), "из середины берут только изгиб");

            knot = Track(Knot());
            knot.strands[2].middleOf.strandId = "R";
            Assert.IsTrue(knot.Validate().Any(e => e.Contains("середин")), "шаг 1 не принадлежит пряди R");

            knot = Track(Knot());
            knot.strands[0].slackToStrandId = "A";
            Assert.IsTrue(knot.Validate().Any(e => e.Contains("слабин")), "слабина к самой себе");
        }

        [Test]
        public void MiddleBight_HasNoStandingLineOfItsOwn()
        {
            var knot = Track(Knot());
            var bight = knot.strands[2];

            Assert.IsTrue(bight.IsMiddleBight);
            CollectionAssert.IsEmpty(bight.StandingLine(), "коренные части изгиба — верёвка A, своей нет");
            var layout = new KnotLayout(knot);
            Assert.IsFalse(layout.Chains.Any(c => c.StrandId == "M" && c.HasStanding));
        }

        [Test]
        public void BothStandingParts_AreFixed_AndLeaveTheBaseInDifferentDirections()
        {
            var knot = Track(Knot());
            var source = knot.strands[2].middleOf;
            var path = new Polyline(knot.Trace(0).points);

            // Обе — от основания наружу.
            Vector2 leftLeg = path.PointAt(source.from - 0.5f) - path.PointAt(source.from);
            Vector2 rightLeg = path.PointAt(source.to + 0.5f) - path.PointAt(source.to);
            Assert.Less(Vector2.Dot(leftLeg.normalized, rightLeg.normalized), 0.9f, "коренные расходятся от основания");
            Assert.Less(leftLeg.x, 0f, "левая коренная уходит влево");
            Assert.Greater(rightLeg.x, 0f, "правая коренная уходит вправо");

            var tails = knot.strands[2].BightTails();
            Assert.AreEqual(2, tails.Count);
            Assert.AreEqual(path.PointAt(source.from).x, tails.Min(t => t.x), 1e-3f, "ветви изгиба продолжают коренные");
            Assert.AreEqual(path.PointAt(source.to).x, tails.Max(t => t.x), 1e-3f);
        }

        [Test]
        public void BeforeItsFirstStep_MiddleBightCannotBeGrabbedEvenByMistake()
        {
            var session = new KnotSession(Track(Knot()));
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsFalse(session.PointerDown(Base), "окна ещё нет");
            Assert.IsNull(wrong);
            session.PointerUp();
            Assert.IsFalse(session.PointerDown(Apex));
            Assert.IsNull(wrong, "конца изгиба ещё нет");
        }

        [Test]
        public void OnBightStep_GrabAtApexHolds_GrabAtEitherStandingPartIsSoftError()
        {
            var knot = Track(Knot());
            var session = OnFoldStep(knot);
            Assert.IsFalse(session.IsHolding, "изгиб берут заново");
            var wrongs = new List<string>();
            session.WrongStrandGrabbed += id => wrongs.Add(id);

            foreach (var tail in knot.strands[2].BightTails())
            {
                Assert.IsFalse(session.PointerDown(tail));
                session.PointerUp();
            }
            Assert.IsFalse(session.PointerDown(new Vector2(0.6f, -0.3f)), "место, где сходятся A и R");
            session.PointerUp();

            Assert.AreEqual(3, wrongs.Count);
            Assert.AreEqual(1, session.CurrentStepIndex);
            Assert.AreEqual(0f, session.StepProgress, 1e-5f, "прогресс не меняется");

            Assert.IsTrue(session.PointerDown(Apex), "хват — у вершины изгиба");
        }

        [Test]
        public void CanBeTiedToTheEnd()
        {
            var knot = Track(Knot());
            var session = OnFoldStep(knot);
            Assert.IsTrue(session.PointerDown(Apex));
            Trace(session, knot.Trace(1).points);
            Trace(session, knot.Trace(2).points);
            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void TakenWindow_HiddenFromSourceOnlyFromFirstStepOfTheBight()
        {
            var knot = Track(Knot());
            var source = knot.strands[2].middleOf;

            Assert.IsFalse(MiddleOfRope.TryTakenRange(knot.strands, knot.steps, 0, 0, false, out _, out _), "окно ещё лежит");
            Assert.IsTrue(MiddleOfRope.TryTakenRange(knot.strands, knot.steps, 0, 1, false, out float from, out float to));
            Assert.AreEqual(source.from, from, 1e-5f);
            Assert.AreEqual(source.to, to, 1e-5f);
            Assert.IsTrue(MiddleOfRope.TryTakenRange(knot.strands, knot.steps, 0, 0, true, out _, out _), "узел завязан");
            Assert.IsFalse(MiddleOfRope.TryTakenRange(knot.strands, knot.steps, 1, 2, false, out _, out _), "у шага M ничего не берут");
        }

        [Test]
        public void Centerline_GoesFromTheBaseToTheApex_WhileFolding()
        {
            var knot = Track(Knot());
            var fold = new Polyline(knot.Trace(1).points);
            float baseDistance = MiddleOfRope.BaseDistance(knot.strands[2], knot.Trace(1));
            Assert.AreEqual(1f, baseDistance, 1e-3f, "вершина проходит основание через 1 от начала");

            var line = new List<Vector2>();
            MiddleOfRope.Centerline(fold, 0f, baseDistance, 0f, line);
            PolylineTests.AssertVector(Base, line[0]);
            PolylineTests.AssertVector(Apex, line[line.Count - 1]);

            MiddleOfRope.Centerline(fold, 0f, baseDistance, 0.6f, line);
            PolylineTests.AssertVector(Base, line[0]);
            PolylineTests.AssertVector(new Vector2(0f, 1.4f), line[line.Count - 1]);

            MiddleOfRope.Centerline(fold, 0f, baseDistance, 1.7f, line);
            PolylineTests.AssertVector(Base, line[0]);
            PolylineTests.AssertVector(new Vector2(0f, 0.3f), line[line.Count - 1]);
        }

        [Test]
        public void Slack_RunsFromTheLedPointToTheOtherStandingPart()
        {
            var knot = Track(Knot());
            var state = new RopeState(knot.strands);

            var slack = MiddleOfRope.Slack(knot.strands, knot.strands[0], new Vector2(0f, 1.5f), state);
            Assert.AreEqual(2, slack.Count);
            PolylineTests.AssertVector(new Vector2(0f, 1.5f), slack[0]);
            PolylineTests.AssertVector(RightBase, slack[1]);
            Assert.IsNull(MiddleOfRope.Slack(knot.strands, knot.strands[1], RightBase, state), "у R слабины нет");
            Assert.IsTrue(MiddleOfRope.IsSlackTarget(knot.strands, "R"));
            Assert.IsFalse(MiddleOfRope.IsSlackTarget(knot.strands, "A"));
        }
    }
}
