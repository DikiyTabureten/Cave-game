using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Смена «конец → петля»: с шага asBight кончик пряди лежит неподвижно у точки смены, дальше ведётся изгиб.
    /// </summary>
    public class EndToBightTests
    {
        private const float GrabRadius = 0.4f;
        private const float MaxAdvance = 0.8f;
        private const float HalfGap = 0.2f;
        private const float Spacing = 0.05f;

        private static readonly Vector2 SwitchPoint = new Vector2(2f, 0f);
        private static readonly Vector2 TailOffset = new Vector2(0f, -1.5f);

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        // Конец идёт от начала координат к точке смены, дальше вправо ведётся изгиб.
        private static List<KnotStep> Steps() => new List<KnotStep>
        {
            new TraceStep
            {
                strandId = "A", hint = "Концом",
                points = new List<Vector2> { Vector2.zero, new Vector2(1f, 0f), SwitchPoint }
            },
            new TraceStep
            {
                strandId = "A", hint = "Петлёй", asBight = true, tailOffset = TailOffset,
                points = new List<Vector2> { SwitchPoint, new Vector2(3f, 0f), new Vector2(4f, 0f), new Vector2(5f, 0f) }
            }
        };

        private static List<Strand> Strands() => new List<Strand>
        {
            new Strand
            {
                id = "A", bightHalfGap = HalfGap,
                startPath = new List<Vector2> { new Vector2(-3f, 0f), Vector2.zero }
            }
        };

        private static KnotSession Session() => new KnotSession(Strands(), Steps(), GrabRadius, MaxAdvance);

        // Ведёт указатель вдоль оси X мелкими шагами: за одно движение конец не перескакивает дальше maxAdvance.
        private static void MoveAlong(KnotSession session, float fromX, float toX)
        {
            for (float x = fromX + 0.25f; x < toX; x += 0.25f) session.PointerMove(new Vector2(x, 0f));
            session.PointerMove(new Vector2(toX, 0f));
        }

        private static KnotSession SessionAtSwitch()
        {
            var session = Session();
            session.PointerDown(Vector2.zero);
            MoveAlong(session, 0f, SwitchPoint.x);
            Assert.AreEqual(1, session.CurrentStepIndex, "дошли до шага смены");
            return session;
        }

        [Test]
        public void Forms_AreEndBeforeSwitch_AndBightFromIt()
        {
            var strands = Strands();
            var steps = Steps();

            Assert.AreEqual(LeadForm.End, LeadForms.At(strands, steps, 0));
            Assert.AreEqual(LeadForm.Bight, LeadForms.At(strands, steps, 1));
        }

        [Test]
        public void AfterSwitch_FreeTipStaysPinned_WhileBightIsLed()
        {
            var session = SessionAtSwitch();
            Vector2 tip = SwitchPoint + TailOffset;

            PolylineTests.AssertVector(tip, session.PinnedTip("A").Value);
            MoveAlong(session, 2f, 3f);
            PolylineTests.AssertVector(tip, session.PinnedTip("A").Value);
            PolylineTests.AssertVector(new Vector2(3f, 0f), session.EndPosition);
            MoveAlong(session, 3f, 4f);
            PolylineTests.AssertVector(tip, session.PinnedTip("A").Value);
        }

        [Test]
        public void BeforeSwitch_NothingIsPinned()
        {
            var session = Session();

            Assert.IsNull(session.PinnedTip("A"));
        }

        [Test]
        public void TailLength_DoesNotChangeDuringStep()
        {
            var session = SessionAtSwitch();
            float length = TailOffset.magnitude;

            foreach (float x in new[] { 2.5f, 3f, 3.5f, 4f, 4.5f })
            {
                session.PointerMove(new Vector2(x, 0f));
                Assert.AreEqual(length, Vector2.Distance(SwitchPoint, session.PinnedTip("A").Value), 1e-4f);
            }
        }

        [Test]
        public void DefaultTail_LiesBesideThePath_AtDefaultLength()
        {
            var step = new TraceStep
            {
                strandId = "A", asBight = true, points = new List<Vector2> { SwitchPoint, new Vector2(5f, 0f) }
            };

            Vector2 tip = step.PinnedTipPoint();

            Assert.AreEqual(TraceStep.DefaultTailLength, Vector2.Distance(SwitchPoint, tip), 1e-4f);
            Assert.AreEqual(SwitchPoint.x, tip.x, 1e-4f, "хвост лежит поперёк пути, а не на нём");
        }

        [Test]
        public void TailLine_ContinuesTheBranchOnTheTipSide_AndEndsAtTip()
        {
            var step = (TraceStep)Steps()[1];

            var tail = LeadForms.TailLine(step, HalfGap);

            PolylineTests.AssertVector(SwitchPoint + new Vector2(0f, -HalfGap), tail[0]);
            PolylineTests.AssertVector(step.PinnedTipPoint(), tail[tail.Count - 1]);
        }

        [Test]
        public void TailLine_LeavesBackAlongThePath_WithoutSharpTurns()
        {
            var tail = LeadForms.TailLine((TraceStep)Steps()[1], HalfGap);

            Assert.Greater(Vector2.Dot((tail[1] - tail[0]).normalized, Vector2.left), 0.95f, "хвост продолжает ветку назад");
            for (int i = 2; i < tail.Count; i++)
            {
                Assert.Less(Vector2.Angle(tail[i - 1] - tail[i - 2], tail[i] - tail[i - 1]), 30f, $"излом в точке {i}");
            }
        }

        private static List<KnotStep> StepsWithLedTail()
        {
            var steps = Steps();
            Vector2 tip = SwitchPoint + TailOffset;
            steps.Add(new TraceStep
            {
                strandId = "A", hint = "Хвостик", leadTip = true,
                points = new List<Vector2> { tip, tip + Vector2.left, tip + Vector2.left * 2f }
            });
            return steps;
        }

        [Test]
        public void LeadingTheFreeEnd_AfterSwitch_IsASingleLine()
        {
            var strands = Strands();
            var steps = StepsWithLedTail();

            Assert.AreEqual(LeadForm.Tail, LeadForms.At(strands, steps, 2));
            Assert.AreEqual(0f, LeadForms.HalfGapAt(strands, steps, "A", 2));
        }

        [Test]
        public void Validate_LeadingTheFreeEnd_AfterSwitch_IsAllowed()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            knot.strands = Strands();
            knot.steps = StepsWithLedTail();

            CollectionAssert.IsEmpty(knot.Validate());
        }

        [Test]
        public void GrabAfterSwitch_AtBightApex_Holds()
        {
            var session = SessionAtSwitch();
            MoveAlong(session, 2f, 3f);
            session.PointerUp();

            Assert.IsTrue(session.PointerDown(new Vector2(3f, 0f)));
            Assert.IsNull(session.WrongStrandId);
        }

        [Test]
        public void GrabAfterSwitch_AtPinnedTip_IsSoftError()
        {
            var session = SessionAtSwitch();
            MoveAlong(session, 2f, 3f);
            session.PointerUp();
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;
            Vector2 tip = SwitchPoint + TailOffset;

            Assert.IsFalse(session.PointerDown(tip));

            Assert.AreEqual("A", wrong);
            PolylineTests.AssertVector(tip, session.WrongGrabPosition);
            Assert.IsFalse(session.IsHolding);
        }

        [Test]
        public void GrabBeforeSwitch_AtFutureTipPosition_IsNotAnError()
        {
            var session = Session();

            Assert.IsFalse(session.PointerDown(SwitchPoint + TailOffset));
            Assert.IsNull(session.WrongStrandId);
        }

        // Осевая идёт вправо; после смены изгиб пересекает уложенное и опору.
        private KnotDefinition CrossingKnot(params AnchorDefinition[] anchors)
        {
            var built = new KnotPlan(Spacing, anchors)
                .AddStrand(new Strand { id = "A", bightHalfGap = HalfGap },
                    new[] { new Vector2(-6f, 0f), new Vector2(-4f, 0f) })
                .AddStrand(new Strand { id = "B", fixedOnly = true },
                    new[] { new Vector2(2f, -3f), new Vector2(2f, 3f) })
                .Trace(new TraceStep { strandId = "A" }, new[] { new Vector2(-2f, 0f), new Vector2(0f, 0f) })
                .Trace(new TraceStep { strandId = "A", asBight = true, tailOffset = new Vector2(0f, -1f) },
                    new[] { new Vector2(2f, 0f), new Vector2(4f, 0f) })
                .Build();

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            built.ApplyTo(knot);
            knot.anchors = anchors.ToList();
            return knot;
        }

        [Test]
        public void CrossingAfterSwitch_WithSingleLine_GivesTwoLineCrossings_WithCommonLayer()
        {
            var knot = CrossingKnot();
            var crossing = knot.crossings.Single();
            Assert.AreEqual(1, crossing.stepIndex);

            var lines = new KnotLayout(knot).LineCrossings(knot, crossing);

            Assert.AreEqual(2, lines.Count);
            Assert.IsTrue(lines.All(l => l.IsOver == crossing.isOver));
            CollectionAssert.AreEquivalent(new BightBranch?[] { BightBranch.Left, BightBranch.Right },
                lines.Select(l => l.MovingBranch).ToList());
        }

        [Test]
        public void CrossingBeforeSwitch_StaysSingleLine()
        {
            var built = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = "A", bightHalfGap = HalfGap },
                    new[] { new Vector2(-6f, 0f), new Vector2(-4f, 0f) })
                .AddStrand(new Strand { id = "B", fixedOnly = true },
                    new[] { new Vector2(-2f, -3f), new Vector2(-2f, 3f) })
                .Trace(new TraceStep { strandId = "A" }, new[] { new Vector2(-2f, 0f), new Vector2(0f, 0f) })
                .Trace(new TraceStep { strandId = "A", asBight = true, tailOffset = new Vector2(0f, -1f) },
                    new[] { new Vector2(2f, 0f), new Vector2(4f, 0f) })
                .Build();
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            built.ApplyTo(knot);

            var lines = new KnotLayout(knot).LineCrossings(knot, knot.crossings.Single());

            Assert.AreEqual(1, lines.Count);
            Assert.IsNull(lines[0].MovingBranch);
        }

        [Test]
        public void RopeView_DrawsSingleLineBeforeSwitch_DoubleAfter_AndTail()
        {
            var knot = CrossingKnot();
            var root = new GameObject("Root");
            var material = new Material(Shader.Find("Sprites/Default"));
            _created.Add(root);
            _created.Add(material);
            var view = new KnotRopeView(root.transform, knot, new KnotLayout(knot), material, new KnotVisualSettings());
            LineRenderer Line(string path) => root.transform.Find("Rope/" + path).GetComponent<LineRenderer>();

            view.Render(new KnotProgress(0, 1f, false));
            Assert.IsTrue(Line("Step1/Line").enabled, "до смены — одиночная линия");
            Assert.IsFalse(Line("Step2/Left").enabled, "изгиба ещё нет");
            Assert.IsFalse(Line("Step2_Tail/Line").enabled, "хвоста ещё нет");

            view.Render(new KnotProgress(1, 1f, false));
            Assert.IsTrue(Line("Step1/Line").enabled, "уложенное до смены остаётся одиночным");
            Assert.IsTrue(Line("Step2/Left").enabled && Line("Step2/Right").enabled, "после смены — двойная");
            Assert.IsTrue(Line("Step2/Cap").enabled, "вершина изгиба на конце");
            Assert.IsTrue(Line("Step2_Tail/Line").enabled, "хвост лежит у точки смены");
        }

        [Test]
        public void Validate_AsBightOnFixedStrand_ReportsClearError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            knot.strands = new List<Strand>
            {
                new Strand { id = "A", fixedOnly = true, startPath = new List<Vector2> { Vector2.zero, Vector2.one } }
            };
            knot.steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", asBight = true, points = new List<Vector2> { Vector2.one, Vector2.up } }
            };

            var errors = knot.Validate();

            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("неподвижн", errors[0]);
        }

        [Test]
        public void Validate_SecondSwitchOnPlainStrand_ReportsClearError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            knot.strands = Strands();
            knot.steps = Steps();
            knot.steps.Add(new TraceStep
            {
                strandId = "A", asBight = true, points = new List<Vector2> { new Vector2(5f, 0f), new Vector2(6f, 0f) }
            });

            var errors = knot.Validate();

            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("Шаг 3", errors[0]);
        }

        [Test]
        public void KnotWithoutSwitch_HasNoForms_AndKeepsPlainLeading()
        {
            var strands = Strands();
            var steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", points = new List<Vector2> { Vector2.zero, Vector2.right } }
            };

            Assert.IsFalse(LeadForms.Changes("A", steps));
            Assert.AreEqual(LeadForm.End, LeadForms.At(strands, steps, 0));
        }
    }
}
