using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Изгиб изгиба и ведение кончика: вершина изгиба остаётся у точки смены, середина ведётся двумя ушами,
    /// потом оставшийся кончик ведут поперёк неподвижных ушей.
    /// </summary>
    public class BightOfBightTests
    {
        private const float HalfGap = 0.12f;
        private const float EarOffset = 0.4f;
        private const float Spacing = 0.05f;

        private static readonly Vector2 SwitchPoint = new Vector2(2f, 0f);
        private static readonly Vector2 TailOffset = new Vector2(0f, -2f);
        private static readonly Vector2 Tip = SwitchPoint + TailOffset;
        private static readonly Vector2 EarsHead = new Vector2(6f, 0f);

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        // Шаг 0 — изгиб к точке смены, 1 — уши вправо, 2 — кончик поперёк ушей при x = 4, 3 — снова уши.
        private KnotDefinition Knot(bool tipOver = true)
        {
            var built = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = "A", isBight = true, bightHalfGap = HalfGap },
                    new[] { new Vector2(-4f, 0f), new Vector2(-2f, 0f) })
                .Trace(new TraceStep { strandId = "A", hint = "Изгиб" }, new[] { Vector2.zero, SwitchPoint })
                .Trace(new TraceStep
                {
                    strandId = "A", hint = "Уши", asBight = true, tailOffset = TailOffset, earOffset = EarOffset
                }, new[] { new Vector2(4f, 0f), EarsHead })
                .Trace(new TraceStep { strandId = "A", hint = "Кончик", leadTip = true }, new[]
                {
                    new Vector2(3f, -2f), new Vector2(4f, -1.5f), new Vector2(4f, 0f), new Vector2(4f, 1.5f),
                    new Vector2(4f, 3f)
                }, new[] { tipOver, tipOver })
                .Trace(new TraceStep { strandId = "A", hint = "Вывести уши" }, new[] { new Vector2(8f, 0f) })
                .Build();

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            built.ApplyTo(knot);
            return knot;
        }

        // Проходит шаги с from по to−1 точками их пути; берёт верёвку заново, если её отпустили между шагами.
        private static void Drive(KnotSession session, KnotDefinition knot, int from, int to)
        {
            for (int s = from; s < to; s++)
            {
                var points = knot.Trace(s).points;
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(points[0]), $"шаг {s + 1}: взять верёвку");
                foreach (var point in points) session.PointerMove(point);
            }
        }

        [Test]
        public void Forms_FollowTheSteps()
        {
            var knot = Knot();

            Assert.AreEqual(LeadForm.Bight, LeadForms.At(knot.strands, knot.steps, 0));
            Assert.AreEqual(LeadForm.Ears, LeadForms.At(knot.strands, knot.steps, 1));
            Assert.AreEqual(LeadForm.Tip, LeadForms.At(knot.strands, knot.steps, 2));
            Assert.AreEqual(LeadForm.Ears, LeadForms.At(knot.strands, knot.steps, 3));
        }

        [Test]
        public void DuringEars_OldApexStaysPinned_AndTipLengthIsConstant()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, 0, 1);
            Assert.AreEqual(1, session.CurrentStepIndex);
            float length = TailOffset.magnitude;

            foreach (var point in knot.Trace(1).points.Take(knot.Trace(1).points.Count - 1))
            {
                session.PointerMove(point);
                PolylineTests.AssertVector(Tip, session.PinnedTip("A").Value);
                Assert.AreEqual(length, Vector2.Distance(knot.Trace(1).points[0], session.PinnedTip("A").Value), 1e-3f);
            }
        }

        [Test]
        public void EachEar_HasItsOwnContour()
        {
            var ears = Knot().Trace(1);

            var left = LeadForms.EarOutline(ears, BightEar.Left, HalfGap);
            var right = LeadForms.EarOutline(ears, BightEar.Right, HalfGap);

            Assert.IsTrue(left.All(p => Mathf.Abs(p.y - EarOffset) <= HalfGap + 1e-3f), "левое ухо вокруг своей осевой");
            Assert.IsTrue(right.All(p => Mathf.Abs(p.y + EarOffset) <= HalfGap + 1e-3f), "правое ухо вокруг своей осевой");
        }

        [Test]
        public void TipStep_ReleasesGrip_AndGrabAtTipHolds()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, 0, 2);

            Assert.AreEqual(2, session.CurrentStepIndex);
            Assert.IsFalse(session.IsHolding, "кончик лежит в другом месте: его берут заново");
            PolylineTests.AssertVector(Tip, session.EndPosition);

            Assert.IsTrue(session.PointerDown(Tip));
            Assert.IsNull(session.WrongStrandId);
        }

        [Test]
        public void TipStep_GrabAtEars_IsSoftError()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, 0, 2);
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsFalse(session.PointerDown(EarsHead));

            Assert.AreEqual("A", wrong);
            PolylineTests.AssertVector(EarsHead, session.WrongGrabPosition);
            Assert.IsFalse(session.IsHolding);
        }

        [Test]
        public void EarsStep_GrabAtPinnedTip_IsSoftError()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, 0, 1);
            session.PointerUp();

            Assert.IsFalse(session.PointerDown(Tip));

            Assert.AreEqual("A", session.WrongStrandId);
        }

        [Test]
        public void TipStep_DoesNotMoveTheEars()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, 0, 3);

            Assert.AreEqual(3, session.CurrentStepIndex);
            PolylineTests.AssertVector(EarsHead, session.Rope.EndOf("A"));
            PolylineTests.AssertVector(EarsHead, session.EndPosition);
        }

        [Test]
        public void WholeKnot_IsPassed()
        {
            var knot = Knot();
            var session = new KnotSession(knot);

            Drive(session, knot, 0, knot.steps.Count);

            Assert.AreEqual(KnotSessionState.Completed, session.State);
            Assert.IsEmpty(knot.Validate());
        }

        [Test]
        public void TipAcrossEars_GivesOneCrossingPerEar()
        {
            var knot = Knot();

            var crossings = knot.crossings.Where(c => c.stepIndex == 2).ToList();

            Assert.AreEqual(2, crossings.Count);
            CollectionAssert.AreEquivalent(new[] { BightEar.Left, BightEar.Right }, crossings.Select(c => c.otherEar));
            Assert.IsTrue(crossings.All(c => c.otherStepIndex == 1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TipAcrossEar_CrossesBothBranchesOfThatEar_WithCommonLayer(bool over)
        {
            var knot = Knot(over);
            var layout = new KnotLayout(knot);

            foreach (var crossing in knot.crossings.Where(c => c.stepIndex == 2))
            {
                var lines = layout.LineCrossings(knot, crossing);

                Assert.IsTrue(lines.All(l => l.OtherEar == crossing.otherEar), "только своё ухо");
                CollectionAssert.AreEquivalent(new BightBranch?[] { BightBranch.Left, BightBranch.Right },
                    lines.Select(l => l.OtherBranch).Distinct().ToList());
                Assert.IsTrue(lines.All(l => l.IsOver == over));
                float earY = crossing.otherEar == BightEar.Left ? EarOffset : -EarOffset;
                foreach (var line in lines) Assert.AreEqual(HalfGap, Mathf.Abs(line.Position.y - earY), 0.02f);
            }
        }

        [Test]
        public void RopeView_DrawsTwoEars_PinnedTip_AndLedTip()
        {
            var knot = Knot();
            var root = new GameObject("Root");
            var material = new Material(Shader.Find("Sprites/Default"));
            _created.Add(root);
            _created.Add(material);
            var view = new KnotRopeView(root.transform, knot, new KnotLayout(knot), material, new KnotVisualSettings());
            LineRenderer Line(string path)
            {
                var found = root.GetComponentsInChildren<Transform>(true).First(t =>
                    t.name == path.Split('/')[1] && t.parent.name == path.Split('/')[0]);
                return found.GetComponent<LineRenderer>();
            }

            view.Render(new KnotProgress(1, 1f, false));
            Assert.IsTrue(Line("Step2_EarLeft/Left").enabled && Line("Step2_EarLeft/Right").enabled, "левое ухо двойное");
            Assert.IsTrue(Line("Step2_EarRight/Left").enabled && Line("Step2_EarRight/Right").enabled, "правое ухо двойное");
            Assert.IsTrue(Line("Step2_Tail/Left").enabled && Line("Step2_Tail/Cap").enabled, "кончик лежит изгибом");
            Assert.IsFalse(Line("Step3/Left").enabled, "кончик ещё не ведут");

            view.Render(new KnotProgress(2, 1f, false));
            Assert.IsTrue(Line("Step3/Left").enabled && Line("Step3/Cap").enabled, "кончик ведётся двойной линией");
            Assert.IsFalse(Line("Step2_Tail/Cap").enabled, "вершина ушла с места смены");

            view.Render(new KnotProgress(3, 1f, false));
            Assert.IsFalse(Line("Step2_EarLeft/Cap").enabled, "вершина уха ушла на следующий шаг");
            Assert.IsTrue(Line("Step4_EarLeft/Cap").enabled);
        }

        [Test]
        public void Validate_LeadTipWithoutEars_ReportsClearError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            _created.Add(knot);
            knot.strands = new List<Strand>
            {
                new Strand { id = "A", isBight = true, startPath = new List<Vector2> { Vector2.left, Vector2.zero } }
            };
            knot.steps = new List<KnotStep>
            {
                new TraceStep { strandId = "A", leadTip = true, points = new List<Vector2> { Vector2.zero, Vector2.one } }
            };

            var errors = knot.Validate();

            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("кончик", errors[0]);
        }

        [Test]
        public void Validate_AsBightTogetherWithLeadTip_ReportsClearError()
        {
            var knot = Knot();
            knot.Trace(2).asBight = true;

            var errors = knot.Validate();

            Assert.IsTrue(errors.Exists(e => e.Contains("Шаг 3")), string.Join("\n", errors));
        }
    }
}
