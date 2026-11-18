using System;
using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CaveGame.Tests
{
    /// <summary>
    /// Рифовый узел (схема № 7): раскладка прямого, но второй полуузел A протягивается петлёй, хвостик остаётся снаружи.
    /// Число петель — параметр рецепта: вторая петля — ходовой конец B.
    /// </summary>
    public class ReefKnotTests
    {
        private const int Seed = 20261118;
        private const int SwitchStep = 1;
        private const int TailStep = 3;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        private KnotDefinition Knot(int bights = ReefKnotRecipe.DefaultBightCount)
        {
            var knot = ReefKnotRecipe.CreateDefinition(bights);
            _created.Add(knot);
            return knot;
        }

        private KnotDefinition Square()
        {
            var knot = SquareKnotRecipe.CreateDefinition();
            _created.Add(knot);
            return knot;
        }

        [Test]
        public void Default_OneBight_AMoves_BIsFixed()
        {
            var knot = Knot();

            Assert.AreEqual(1, ReefKnotRecipe.DefaultBightCount);
            Assert.AreEqual("Рифовый", knot.displayName);
            CollectionAssert.IsEmpty(knot.Validate());
            CollectionAssert.AreEqual(new[] { "A", "B" }, knot.strands.Select(s => s.id).ToArray());
            Assert.IsFalse(knot.strands[0].fixedOnly);
            Assert.IsTrue(knot.strands[1].fixedOnly, "B лежит неподвижно");
            Assert.AreEqual(ReefKnotRecipe.HalfGap, knot.strands[0].bightHalfGap, 1e-5f);

            Assert.AreEqual(4, knot.steps.Count);
            Assert.IsTrue(knot.steps.All(s => s is TraceStep && s.strandId == "A"));
            CollectionAssert.AreEqual(new[] { false, true, false, false },
                knot.steps.Cast<TraceStep>().Select(s => s.asBight).ToArray(), "петлёй — со второго полуузла");
            CollectionAssert.AreEqual(new[] { false, false, false, true },
                knot.steps.Cast<TraceStep>().Select(s => s.leadTip).ToArray(), "хвостик — отдельным последним шагом");
            CollectionAssert.AreEqual(
                new[] { "Правый над левым — и под", "Протяни петлёй, а не концом", "Затяни", "Хвостик снаружи — за него развязывают" },
                knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(knot.description));
        }

        [Test]
        public void TwoBights_SecondBightIsTheEndOfB()
        {
            var knot = Knot(2);

            CollectionAssert.IsEmpty(knot.Validate());
            Assert.IsFalse(knot.strands[1].fixedOnly, "конец B теперь ведут");
            Assert.AreEqual(ReefKnotRecipe.HalfGap, knot.strands[1].bightHalfGap, 1e-5f);
            Assert.AreEqual(6, knot.steps.Count);
            Assert.AreEqual("B", knot.Trace(4).strandId);
            Assert.IsTrue(knot.Trace(4).asBight);
            Assert.AreEqual("B", knot.Trace(5).strandId);
            Assert.IsTrue(knot.Trace(5).leadTip, "хвостик B — тоже отдельным шагом");
        }

        [TestCase(0)]
        [TestCase(3)]
        public void WrongBightCount_IsRejected(int bights)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ReefKnotRecipe.CreateDefinition(bights));
        }

        [Test]
        public void OneBight_LaysExactlyLikeSquareKnot()
        {
            var knot = Knot();
            var square = Square();

            for (int i = 0; i < square.steps.Count; i++)
            {
                // Шаги прямого — первые шаги рифового, хвостик идёт после них.
                CollectionAssert.AreEqual(square.Trace(i).points, knot.Trace(i).points, $"шаг {i + 1}");
            }
            CollectionAssert.AreEqual(square.strands[1].startPath, knot.strands[1].startPath, "форма B");
            CollectionAssert.AreEqual(square.crossings.Select(c => c.isOver).ToArray(),
                knot.crossings.Select(c => c.isOver).ToArray(), "петля ложится по тем же пересечениям");
        }

        [TestCase(1)]
        [TestCase(2)]
        public void EveryCrossing_HasTheSameTopRopeAsSquareKnot(int bights)
        {
            var knot = Knot(bights);
            var square = Square();

            Assert.AreEqual(square.crossings.Count, knot.crossings.Count);
            foreach (var expected in square.crossings)
            {
                var actual = knot.crossings.OrderBy(c => (c.position - expected.position).sqrMagnitude).First();
                PolylineTests.AssertVector(expected.position, actual.position);
                Assert.AreEqual(TopStrand(square, expected), TopStrand(knot, actual), $"перехлёст в {expected.position}");
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        public void CanBeTied_OnNoisyTrajectory(int bights)
        {
            var knot = Knot(bights);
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

        [TestCase(1)]
        [TestCase(2)]
        public void NotGranny_EachRopeLeavesOnTheSideOfItsStandingPart(int bights)
        {
            var knot = Knot(bights);
            Vector2 center = knot.crossings.Aggregate(Vector2.zero, (sum, c) => sum + c.position) / knot.crossings.Count;
            Vector2 Out(Vector2 point) => (point - center).normalized;

            var a = knot.strands[0];
            var b = knot.strands[1];
            Vector2 aStanding = Out(a.startPath[0]);
            Vector2 aEnd = Out(knot.Trace(2).points.Last());
            Vector2 bStanding = Out(b.startPath[0]);
            Vector2 bEnd = Out(bights == 2 ? knot.Trace(4).points.Last() : b.startPath.Last());

            Assert.Greater(Vector2.Dot(aStanding, aEnd), 0.7f, "концы A выходят с разных сторон — бабий узел");
            Assert.Greater(Vector2.Dot(bStanding, bEnd), 0.7f, "концы B выходят с разных сторон — бабий узел");
            Assert.Less(Vector2.Dot(aStanding, bStanding), 0f, "верёвки выходят навстречу друг другу");
        }

        [Test]
        public void GrannySecondHalfKnot_DoesNotPass()
        {
            // Второй полуузел в ту же сторону: путь шагов 2–3, отражённый относительно конца первого полуузла.
            var knot = Knot();
            var session = new KnotSession(knot);
            var first = knot.Trace(0).points;
            Assert.IsTrue(session.PointerDown(first[0]));
            foreach (var point in first.Skip(1)) session.PointerMove(point);
            Assert.AreEqual(SwitchStep, session.CurrentStepIndex);

            float mirror = first.Last().y;
            bool deviated = false;
            for (int s = SwitchStep; s < knot.steps.Count; s++)
            {
                foreach (var point in knot.Trace(s).points)
                {
                    session.PointerMove(new Vector2(point.x, 2f * mirror - point.y));
                    deviated |= session.IsDeviating;
                }
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreEqual(SwitchStep, session.CurrentStepIndex, "второй полуузел не засчитан");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void AfterSwitch_TipStaysPinned_WhileBightIsLed()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            var first = knot.Trace(0).points;
            Assert.IsNull(session.PinnedTip("A"), "до смены кончик ведут");
            session.PointerDown(first[0]);
            foreach (var point in first.Skip(1)) session.PointerMove(point);

            Vector2 tip = knot.Trace(SwitchStep).PinnedTipPoint();
            foreach (var point in knot.Trace(SwitchStep).points.Skip(1))
            {
                session.PointerMove(point);
                PolylineTests.AssertVector(tip, session.PinnedTip("A").Value);
            }
        }

        [Test]
        public void GrabbingFreeEnd_AfterBightLeftTheSwitch_IsSoftError()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, SwitchStep);
            var second = knot.Trace(SwitchStep).points;
            foreach (var point in second.Take(second.Count / 2)) session.PointerMove(point);
            session.PointerUp();

            Assert.IsFalse(session.PointerDown(knot.Trace(SwitchStep).PinnedTipPoint()));

            Assert.AreEqual("A", session.WrongStrandId);
            Assert.AreEqual(SwitchStep, session.CurrentStepIndex);
        }

        [Test]
        public void RegrabRightAtTheSwitch_OnTheFreeEndSide_TakesTheBight()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, SwitchStep);
            session.PointerUp();

            Assert.IsTrue(session.PointerDown(knot.Trace(SwitchStep).PinnedTipPoint()), "у точки смены берётся петля");
            Assert.IsNull(session.WrongStrandId);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void FreeEnd_RestsWhereTheSingleLineEnds_UntilItIsLed(int bights)
        {
            foreach (var step in Knot(bights).steps.Cast<TraceStep>().Where(s => s.asBight))
            {
                Vector2 from = step.points[0];
                Vector2 rest = step.PinnedTipPoint();
                float outer = step.strandId == "A" ? 1f : -1f;

                Assert.AreEqual(ReefKnotRecipe.HalfGap, Vector2.Distance(from, rest), 1e-3f,
                    $"свободный конец пряди {step.strandId} лежит у точки смены");
                Assert.Greater((rest - from).y * outer, 0f, $"свободный конец пряди {step.strandId} — на внешней ветке");
            }
        }

        [Test]
        public void KnotIsNotFinished_UntilTheTailIsLed()
        {
            var knot = Knot();
            var session = new KnotSession(knot);

            Drive(session, knot, TailStep);

            Assert.AreEqual(TailStep, session.CurrentStepIndex);
            Assert.AreEqual(KnotSessionState.InProgress, session.State);
            Assert.IsFalse(session.IsHolding, "хвостик берут заново");
            PolylineTests.AssertVector(knot.Trace(SwitchStep).PinnedTipPoint(), session.EndPosition);
        }

        [Test]
        public void TailStep_GrabAtBightApex_IsSoftError()
        {
            var knot = Knot();
            var session = new KnotSession(knot);
            Drive(session, knot, TailStep);

            Assert.IsFalse(session.PointerDown(knot.Trace(TailStep - 1).points.Last()));

            Assert.AreEqual("A", session.WrongStrandId);
        }

        [Test]
        public void TailStep_MovesTheFreeEnd_AndLeavesTheBightInPlace()
        {
            // Вариант с двумя петлями: после хвостика A узел продолжается, и видно, где он остался лежать.
            var knot = Knot(2);
            var session = new KnotSession(knot);
            Vector2 apex = knot.Trace(TailStep - 1).points.Last();

            Drive(session, knot, TailStep + 1);

            Assert.AreEqual(TailStep + 1, session.CurrentStepIndex);
            PolylineTests.AssertVector(apex, session.Rope.EndOf("A"));
            PolylineTests.AssertVector(knot.Trace(TailStep).points.Last(), session.PinnedTip("A").Value);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void LedTail_StaysOutsideTheKnot(int bights)
        {
            var knot = Knot(bights);
            var lines = RopeLines(knot);

            foreach (var step in knot.steps.Cast<TraceStep>().Where(s => s.leadTip))
            {
                Vector2 tip = step.points.Last();
                // Начало хвоста лежит на своей ветке: там верёвка продолжается, это не пересечение.
                var tail = new Polyline(step.points.Where(p => Vector2.Distance(p, step.points[0]) > 0.05f).ToList());

                foreach (var line in lines)
                {
                    CollectionAssert.IsEmpty(tail.FindIntersections(new Polyline(line)),
                        $"хвостик пряди {step.strandId} пересекает узел");
                }

                float side = Mathf.Sign(tip.y);
                float outermost = lines.SelectMany(l => l).Max(p => p.y * side);
                Assert.Greater(tip.y * side, outermost, $"кончик пряди {step.strandId} лежит снаружи узла");
            }
        }

        [TestCase(1, "StrandA_1/Step4/Line")]
        [TestCase(2, "StrandB_3/Step6/Line")]
        public void RopeView_DrawsTail_OnlyWhenItIsLed(int bights, string lastTail)
        {
            var knot = Knot(bights);
            var root = new GameObject("Root");
            var material = new Material(Shader.Find("Sprites/Default"));
            _created.Add(root);
            _created.Add(material);
            var view = new KnotRopeView(root.transform, knot, new KnotLayout(knot), material, new KnotVisualSettings());
            LineRenderer Line(string path) => root.transform.Find("Rope/" + path).GetComponent<LineRenderer>();

            Assert.IsNull(root.transform.Find("Rope/Step2_Tail"), "сам по себе хвостик не появляется");

            view.Render(new KnotProgress(TailStep - 1, 1f, false));
            Assert.IsTrue(Line("Step2/Left").enabled && Line("Step2/Right").enabled, "после смены — двойная линия");
            Assert.IsFalse(Line("StrandA_1/Step4/Line").enabled, "хвостик ещё не вели");

            view.Render(new KnotProgress(TailStep, 1f, false));
            Assert.IsTrue(Line("StrandA_1/Step4/Line").enabled, "хвостик ведётся одиночной линией");

            view.Render(new KnotProgress(knot.steps.Count - 1, 1f, false));
            Assert.IsTrue(Line(lastTail).enabled, "хвостик последней петли виден");
        }

        [TestCase(1)]
        [TestCase(2)]
        public void LayersAlternateAlongEachStrand(int bights)
        {
            var knot = Knot(bights);
            foreach (var strand in knot.strands)
            {
                var passes = new List<(int part, float distance, bool over)>();
                foreach (var c in knot.crossings)
                {
                    if (knot.MovingStrandOf(c) == strand.id) passes.Add((c.stepIndex, c.distance, c.isOver));
                    if (knot.OtherStrandOf(c) == strand.id) passes.Add((c.otherStepIndex, c.otherDistance, !c.isOver));
                }
                passes.Sort((x, y) => x.part != y.part ? x.part.CompareTo(y.part) : x.distance.CompareTo(y.distance));

                Assert.GreaterOrEqual(passes.Count, 4, $"прядь {strand.id}");
                for (int i = 1; i < passes.Count; i++)
                {
                    Assert.AreNotEqual(passes[i - 1].over, passes[i].over, $"прядь {strand.id}: проходы {i} и {i + 1}");
                }
            }
        }

        // Проходит шаги до шага с индексом to; берёт верёвку заново, если её отпустили между шагами.
        private static void Drive(KnotSession session, KnotDefinition knot, int to)
        {
            for (int s = session.CurrentStepIndex; s < to; s++)
            {
                var points = knot.Trace(s).points;
                if (!session.IsHolding) Assert.IsTrue(session.PointerDown(points[0]), $"шаг {s + 1}: взять верёвку");
                foreach (var point in points.Skip(1)) session.PointerMove(point);
            }
        }

        private static string TopStrand(KnotDefinition knot, KnotCrossing crossing)
        {
            return crossing.isOver ? knot.MovingStrandOf(crossing) : knot.OtherStrandOf(crossing);
        }

        // Все линии готового узла: одиночные — по оси, после смены — обе ветви изгиба.
        private static List<List<Vector2>> RopeLines(KnotDefinition knot)
        {
            var lines = knot.strands.Select(s => s.startPath.ToList()).ToList();
            for (int i = 0; i < knot.steps.Count; i++)
            {
                var step = knot.Trace(i);
                if (step.leadTip) continue;
                float halfGap = LeadForms.HalfGapAt(knot.strands, knot.steps, step.strandId, i);
                if (halfGap <= 0f)
                {
                    lines.Add(step.points.ToList());
                    continue;
                }
                lines.Add(FollowGeometry.Offset(step.points, halfGap).ToList());
                lines.Add(FollowGeometry.Offset(step.points, -halfGap).ToList());
            }
            return lines;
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
