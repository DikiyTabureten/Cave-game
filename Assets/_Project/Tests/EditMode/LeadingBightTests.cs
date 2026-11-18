using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Ведение петлёй: игрок ведёт вершину изгиба сложенной вдвое верёвки. Проверка — по осевой,
    /// хвосты взять нельзя, перехлёст осевых раскрывается в пересечения линий с общим слоем.
    /// </summary>
    public class LeadingBightTests
    {
        private const float GrabRadius = 0.5f;
        private const float MaxAdvance = 0.8f;
        private const float HalfGap = 0.2f;
        private const float Spacing = 0.05f;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        // Осевая от хвостов при x = −4 к вершине изгиба в начале координат.
        private static Strand Bight() => new Strand
        {
            id = "A", isBight = true, bightHalfGap = HalfGap,
            startPath = new List<Vector2> { new Vector2(-4f, 0f), Vector2.zero }
        };

        private static KnotSession Session(float toleranceScale = 1f)
        {
            var steps = new List<KnotStep>
            {
                new TraceStep
                {
                    strandId = "A", hint = "A",
                    points = new List<Vector2> { Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 0f), new Vector2(3f, 0f) }
                }
            };
            return new KnotSession(new List<Strand> { Bight() }, steps, GrabRadius, MaxAdvance, toleranceScale);
        }

        private KnotDefinition Knot(KnotPlan.Result built, params AnchorDefinition[] anchors)
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            built.ApplyTo(knot);
            knot.anchors = anchors.ToList();
            return knot;
        }

        [Test]
        public void Tails_LieOnBothSidesOfCenterlineStart()
        {
            var tails = Bight().BightTails();

            Assert.AreEqual(2, tails.Count);
            PolylineTests.AssertVector(new Vector2(-4f, HalfGap), tails[0]);
            PolylineTests.AssertVector(new Vector2(-4f, -HalfGap), tails[1]);
        }

        [Test]
        public void GrabAtApex_Holds()
        {
            var session = Session();
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsTrue(session.PointerDown(new Vector2(0.2f, 0.1f)));
            Assert.IsTrue(session.IsHolding);
            Assert.IsNull(wrong);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void GrabAtTail_IsSoftError_AndDoesNotHold(float side)
        {
            var session = Session();
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;
            var tail = new Vector2(-4f, HalfGap * side);

            Assert.IsFalse(session.PointerDown(tail));

            Assert.AreEqual("A", wrong);
            Assert.AreEqual("A", session.WrongStrandId);
            PolylineTests.AssertVector(tail, session.WrongGrabPosition);
            Assert.IsFalse(session.IsHolding);
            Assert.AreEqual(0f, session.StepProgress);

            session.PointerUp();
            Assert.IsNull(session.WrongStrandId);
        }

        [Test]
        public void GrabAtMiddleOfBight_IsNotAnError()
        {
            var session = Session();
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsFalse(session.PointerDown(new Vector2(-2f, 0f)));
            Assert.IsNull(wrong);
        }

        [Test]
        public void TouchScreen_WidensApexAndTailGrab_LikeAnEnd()
        {
            var nearApex = new Vector2(0f, 0.7f);
            Assert.IsFalse(Session().PointerDown(nearApex));
            Assert.IsTrue(Session(1.5f).PointerDown(nearApex));

            var nearTail = new Vector2(-4.7f, HalfGap);
            var desktop = Session();
            desktop.PointerDown(nearTail);
            Assert.IsNull(desktop.WrongStrandId);

            var touch = Session(1.5f);
            touch.PointerDown(nearTail);
            Assert.AreEqual("A", touch.WrongStrandId);
        }

        [Test]
        public void FigureEightPath_IsPassedByBightStrand_WithSamePoints()
        {
            var plain = FigureEightRecipe.CreateDefinition();
            var knot = FigureEightRecipe.CreateDefinition();
            _created.Add(plain);
            _created.Add(knot);
            knot.strands[0].isBight = true;

            for (int s = 0; s < knot.steps.Count; s++)
            {
                CollectionAssert.AreEqual(plain.Trace(s).points, knot.Trace(s).points);
            }

            var session = new KnotSession(knot);
            var trajectory = KnotTrajectories.Noisy(knot, knot.steps.Count, seed: 10);
            Assert.IsTrue(session.PointerDown(trajectory[0]));
            foreach (var point in trajectory) session.PointerMove(point);

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void LeavingThePath_DoesNotAdvanceBight()
        {
            var session = Session();
            session.PointerDown(Vector2.zero);

            session.PointerMove(new Vector2(1f, 2f));

            Assert.IsTrue(session.IsDeviating);
            Assert.AreEqual(0f, session.StepDistance);
        }

        // Осевая идёт вправо, делает петлю и пересекает себя сверху вниз около начала координат.
        private KnotDefinition SelfCrossingBight()
        {
            var built = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = "A", isBight = true, bightHalfGap = HalfGap },
                    new[] { new Vector2(-5f, 0f), new Vector2(-3f, 0f) })
                .Trace(new TraceStep { strandId = "A" }, new[]
                {
                    new Vector2(-1f, 0f), new Vector2(1.5f, 0f), new Vector2(3f, 1.5f), new Vector2(1.5f, 3f),
                    new Vector2(0f, 1.5f), new Vector2(0f, -1f), new Vector2(0f, -3f)
                })
                .Build();
            return Knot(built);
        }

        [Test]
        public void SelfCrossingOfCenterlines_GivesFourLineCrossings_WithCommonLayer()
        {
            var knot = SelfCrossingBight();
            var crossing = knot.crossings.Single();

            var lines = new KnotLayout(knot).LineCrossings(knot, crossing);

            Assert.AreEqual(4, lines.Count);
            Assert.IsTrue(lines.All(l => l.IsOver == crossing.isOver), "слой один на все четыре");
            CollectionAssert.AreEquivalent(
                new (BightBranch?, BightBranch?)[]
                {
                    (BightBranch.Left, BightBranch.Left), (BightBranch.Left, BightBranch.Right),
                    (BightBranch.Right, BightBranch.Left), (BightBranch.Right, BightBranch.Right)
                },
                lines.Select(l => (l.MovingBranch, l.OtherBranch)).ToList());
            foreach (var line in lines)
            {
                Assert.Less(Vector2.Distance(line.Position, crossing.position), HalfGap * 2f, "рядом с перехлёстом осевых");
            }
        }

        [Test]
        public void SelfCrossing_StaysOneCrossingOfCenterlines_InData()
        {
            Assert.AreEqual(1, SelfCrossingBight().crossings.Count);
        }

        [Test]
        public void SingleStrandAcrossBight_GivesTwoLineCrossings_WithCommonLayer()
        {
            var built = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = "A", isBight = true, bightHalfGap = HalfGap },
                    new[] { new Vector2(-4f, 0f), new Vector2(4f, 0f) })
                .AddStrand(new Strand { id = "B" }, new[] { new Vector2(0f, -3f), new Vector2(0f, -1.5f) })
                .Trace(new TraceStep { strandId = "B" }, new[] { new Vector2(0f, 1.5f), new Vector2(0f, 3f) })
                .Build();
            var knot = Knot(built);
            var crossing = knot.crossings.Single();

            var lines = new KnotLayout(knot).LineCrossings(knot, crossing);

            Assert.AreEqual(2, lines.Count);
            Assert.IsTrue(lines.All(l => l.IsOver == crossing.isOver));
            Assert.IsTrue(lines.All(l => l.MovingBranch == null), "одиночная прядь — одна линия");
            CollectionAssert.AreEquivalent(new BightBranch?[] { BightBranch.Left, BightBranch.Right },
                lines.Select(l => l.OtherBranch).ToList());
            foreach (var line in lines) Assert.AreEqual(HalfGap, Mathf.Abs(line.Position.y), 0.01f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BightAcrossAnchor_GivesTwoLineCrossings_WithCommonLayer(bool over)
        {
            var bar = AnchorDefinition.Segment("bar", AnchorKind.Post, new Vector2(0f, -2f), new Vector2(0f, 2f), 0.3f);
            var built = new KnotPlan(Spacing, new[] { bar })
                .AddStrand(new Strand { id = "A", isBight = true, bightHalfGap = HalfGap },
                    new[] { new Vector2(-4f, 0f), new Vector2(-2f, 0f) })
                .Trace(new TraceStep { strandId = "A" }, new[] { new Vector2(2f, 0f), new Vector2(4f, 0f) }, new[] { over })
                .Build();
            var knot = Knot(built, bar);
            var crossing = knot.crossings.Single();

            var lines = new KnotLayout(knot).LineCrossings(knot, crossing);

            Assert.AreEqual(2, lines.Count);
            Assert.IsTrue(lines.All(l => l.IsOver == over));
            Assert.IsTrue(lines.All(l => l.OtherBranch == null), "у опоры нет ветвей");
            CollectionAssert.AreEquivalent(new BightBranch?[] { BightBranch.Left, BightBranch.Right },
                lines.Select(l => l.MovingBranch).ToList());
        }

        [Test]
        public void CrossingTop_CoversAllFourLineCrossings()
        {
            var knot = SelfCrossingBight();
            const float ropeWidth = 0.22f;
            var layout = new KnotLayout(knot);

            // Обычная половина верхнего участка намеренно мала: двойную линию она не закрыла бы.
            var draw = layout.DrawableCrossings(knot, 0.05f, ropeWidth).Single();

            foreach (var line in layout.LineCrossings(knot, draw.Crossing))
            {
                float along = draw.Crossing.isOver ? line.MovingDistance : line.OtherDistance;
                Assert.Less(Mathf.Abs(along - draw.UpperDistance), draw.HalfLength, "пересечение линий под верхним участком");
            }
        }

        [Test]
        public void RopeView_DrawsDoubleLine_ApexCapOnTip_AndBothBranchesOnCrossing()
        {
            var knot = SelfCrossingBight();
            var root = new GameObject("Root");
            var material = new Material(Shader.Find("Sprites/Default"));
            _created.Add(root);
            _created.Add(material);
            var view = new KnotRopeView(root.transform, knot, new KnotLayout(knot), material, new KnotVisualSettings());
            LineRenderer Line(string path) => root.transform.Find("Rope/" + path).GetComponent<LineRenderer>();

            view.Render(new KnotProgress(0, 0f, false));
            Assert.IsTrue(Line("StandingPart/Left").enabled && Line("StandingPart/Right").enabled, "коренная часть — двойная");
            Assert.IsTrue(Line("StandingPart/Cap").enabled, "вершина изгиба пока на конце коренной части");
            Assert.IsFalse(Line("Step1/Left").enabled, "шаг ещё не уложен");
            Assert.IsFalse(Line("Crossing1_Top/Left").enabled, "до перехлёста ещё не дошли");

            view.Render(new KnotProgress(0, 0f, true));
            Assert.IsFalse(Line("StandingPart/Cap").enabled, "вершина ушла дальше");
            Assert.IsTrue(Line("Step1/Left").enabled && Line("Step1/Right").enabled && Line("Step1/Cap").enabled);
            Assert.IsTrue(Line("Crossing1_Top/Left").enabled && Line("Crossing1_Top/Right").enabled, "поверх — обе ветви");
            Assert.IsFalse(Line("Crossing1_Top/Cap").enabled, "на перехлёсте вершины нет");
        }

        [Test]
        public void Layout_KeepsCenterlineOfMovingBight_NotItsOutline()
        {
            var knot = SelfCrossingBight();
            var layout = new KnotLayout(knot);

            PolylineTests.AssertVector(knot.strands[0].startPath[0], layout.Rope.Start);
            PolylineTests.AssertVector(knot.Trace(0).points.Last(), layout.Rope.End);
        }

        [Test]
        public void Validate_MovingBightWithoutCenterline_ReportsClearError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            knot.strands = new List<Strand> { new Strand { id = "A", isBight = true } };
            knot.steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", points = new List<Vector2> { Vector2.zero, Vector2.one } }
            };

            var errors = knot.Validate();

            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("«A»", errors[0]);
            StringAssert.Contains("осев", errors[0]);
        }
    }
}
