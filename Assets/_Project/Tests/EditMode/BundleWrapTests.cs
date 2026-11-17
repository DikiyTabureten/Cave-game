using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Промт 5: обмотка пучка — несколько линий рядом обматываются как одна толстая (грейпвайн, схема № 10).
    /// </summary>
    public class BundleWrapTests
    {
        private const float Height = 0.8f;
        private const float HalfGap = 0.15f;

        // P и Q лежат рядом вдоль y = ±0.15 навстречу друг другу, как верёвки грейпвайна внахлёст.
        private static Strand StrandP() => new Strand
        {
            id = "P", fixedOnly = true, startPath = new List<Vector2> { new Vector2(-4f, HalfGap), new Vector2(4f, HalfGap) }
        };

        private static Strand StrandQ() => new Strand
        {
            id = "Q", fixedOnly = true, startPath = new List<Vector2> { new Vector2(4f, -HalfGap), new Vector2(-4f, -HalfGap) }
        };

        private static Strand StrandA() =>
            new Strand { id = "A", startPath = new List<Vector2> { new Vector2(0f, 2f), new Vector2(0f, Height) } };

        private static readonly StepCheckerContext Context = new StepCheckerContext(1f, 0.8f);

        private static WrapChecker Begin(WrapStep step, params Strand[] strands)
        {
            var checker = (WrapChecker)step.CreateChecker(Context);
            checker.Begin(new RopeState(strands));
            return checker;
        }

        private static WrapStep AroundBundle(params string[] ids) => new WrapStep
        {
            strandId = "A", targetStrandIds = new List<string>(ids), turns = 1, clockwise = true, minSpacing = 0.2f
        };

        private static List<Vector2> Dense(params Vector2[] corners)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Length; i++)
            {
                for (int k = 1; k <= 20; k++) points.Add(Vector2.Lerp(corners[i - 1], corners[i], k / 20f));
            }
            return points;
        }

        // Полный оборот вокруг обеих: сверху вниз в x, сдвиг снизу, обратно вверх.
        private static List<Vector2> TurnAroundBoth(float x) => Dense(
            new Vector2(x, Height), new Vector2(x, -Height), new Vector2(x - 0.4f, -Height), new Vector2(x - 0.4f, Height));

        // Оборот только вокруг верхней P: вниз до щели между линиями и обратно вверх.
        private static List<Vector2> TurnAroundUpperOnly(float x) => Dense(
            new Vector2(x, Height), new Vector2(x, 0f), new Vector2(x - 0.4f, 0f), new Vector2(x - 0.4f, Height));

        private static StepStatus Feed(IStepChecker checker, IEnumerable<Vector2> points)
        {
            var status = StepStatus.InProgress;
            foreach (var point in points)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                if (status != StepStatus.InProgress) break;
            }
            return status;
        }

        [Test]
        public void Bundle_IsOneThickLine_BetweenItsMembers()
        {
            var checker = Begin(AroundBundle("P", "Q"), StrandA(), StrandP(), StrandQ());

            Assert.AreEqual(2, checker.Target.Members.Count);
            Assert.AreEqual(HalfGap, checker.Target.HalfWidth, 0.01f);
            checker.Line.ClosestDistance(Vector2.zero, 0f, checker.Line.Length, out float gap);
            Assert.AreEqual(0f, gap, 0.01f, "осевая пучка — посередине между линиями");
        }

        [Test]
        public void OneTurnAroundBoth_IsOneTurn()
        {
            var checker = Begin(AroundBundle("P", "Q"), StrandA(), StrandP(), StrandQ());

            Assert.AreEqual(StepStatus.Completed, Feed(checker, TurnAroundBoth(0f)));
            Assert.AreEqual(1, checker.CompletedTurns);
            Assert.AreEqual(2, checker.Crossings.Count, "пучок пересекается как одна линия: два пересечения на виток");
            Assert.IsTrue(checker.Crossings[0].IsOver);
            Assert.IsFalse(checker.Crossings[1].IsOver);
        }

        [Test]
        public void TurnAroundOnlyOneOfThem_IsNotATurn()
        {
            var checker = Begin(AroundBundle("P", "Q"), StrandA(), StrandP(), StrandQ());

            Assert.AreEqual(StepStatus.InProgress, Feed(checker, TurnAroundUpperOnly(0f)));
            Assert.AreEqual(0, checker.CompletedTurns);
        }

        [Test]
        public void SingleLineInList_BehavesLikeTargetStrandId()
        {
            // Одна прядь в списке — обычная линия: оборот вокруг одной P засчитывается.
            var checker = Begin(AroundBundle("P"), StrandA(), StrandP(), StrandQ());

            Assert.AreEqual(0f, checker.Target.HalfWidth);
            Assert.AreEqual(StepStatus.Completed, Feed(checker, TurnAroundUpperOnly(0f)));
        }

        [Test]
        public void OldTargetStrandId_PlusList_FormOneBundle()
        {
            var step = AroundBundle("Q");
            step.targetStrandId = "P";
            var checker = Begin(step, StrandA(), StrandP(), StrandQ());

            Assert.AreEqual(2, checker.Target.Members.Count);
            Assert.AreEqual(StepStatus.InProgress, Feed(checker, TurnAroundUpperOnly(0f)));
        }

        [Test]
        public void OwnStandingPart_JoinsTheBundle()
        {
            // Коренная часть A лежит под P (y = −0.15), конец загибается вверх у x = 1.
            var a = new Strand
            {
                id = "A",
                startPath = new List<Vector2> { new Vector2(-4f, -HalfGap), new Vector2(1f, -HalfGap), new Vector2(1f, Height) }
            };
            var step = AroundBundle("P");
            step.includeOwnStandingPart = true;

            var around = Begin(step, a, StrandP());
            Assert.AreEqual(2, around.Target.Members.Count);
            Assert.AreEqual(StepStatus.Completed, Feed(around, TurnAroundBoth(-1f)));

            var onlyP = Begin(step, a, StrandP());
            Assert.AreEqual(StepStatus.InProgress, Feed(onlyP, TurnAroundUpperOnly(-1f)));
        }

        [Test]
        public void Validation_UnknownStrandInBundle_IsClearError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand> { StrandA(), StrandP() };
            knot.steps = new List<KnotStep> { AroundBundle("P", "X") };

            var errors = knot.Validate();

            Assert.IsTrue(errors.Exists(e => e.Contains("Шаг 1") && e.Contains("«X»") && e.Contains("пучк")), string.Join("\n", errors));
            Object.DestroyImmediate(knot);
        }

        [Test]
        public void Validation_BundleOfKnownStrands_IsFine()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand> { StrandA(), StrandP(), StrandQ() };
            var step = AroundBundle("P", "Q");
            step.includeOwnStandingPart = true;
            knot.steps = new List<KnotStep> { step };

            CollectionAssert.IsEmpty(knot.Validate());
            Object.DestroyImmediate(knot);
        }

        [Test]
        public void Validation_BundleAndAnchorTogether_IsError()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand> { StrandA(), StrandP() };
            knot.anchors = new List<AnchorDefinition> { AnchorDefinition.Circle("post", AnchorKind.Post, Vector2.zero, 0.3f) };
            var step = AroundBundle("P");
            step.targetAnchorId = "post";
            knot.steps = new List<KnotStep> { step };

            Assert.IsTrue(knot.Validate().Exists(e => e.Contains("Шаг 1") && e.Contains("ровно одно")));
            Object.DestroyImmediate(knot);
        }

        [Test]
        public void Mirror_MapsBundleStrands()
        {
            var step = AroundBundle("P");
            step.includeOwnStandingPart = true;
            var state = new RopeState(new[] { StrandA(), StrandP(), StrandQ(),
                new Strand { id = "B", startPath = new List<Vector2> { new Vector2(0f, -2f), new Vector2(0f, -Height) } } });

            var mirrored = WrapMirror.Mirror(step, new MirrorAxis(Vector2.zero, Vector2.right),
                new Dictionary<string, string> { { "A", "B" }, { "P", "Q" } }, state);

            Assert.AreEqual("B", mirrored.strandId);
            CollectionAssert.AreEqual(new[] { "Q" }, mirrored.targetStrandIds);
            Assert.IsTrue(mirrored.includeOwnStandingPart);
            Assert.AreEqual(step.bundleGap, mirrored.bundleGap);
        }
    }
}
