using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class AnchorTests
    {
        /// <summary>Шаг-заглушка, который ссылается на опору: проверяем общую валидацию ссылок.</summary>
        private sealed class AnchorProbeStep : KnotStep
        {
            public string anchorId;

            public override IEnumerable<string> AnchorReferences => new[] { anchorId };

            public override IStepChecker CreateChecker(StepCheckerContext context) => null;
        }

        private static KnotDefinition KnotWithAnchor(string anchorId)
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand>
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), Vector2.zero } }
            };
            knot.anchors = new List<AnchorDefinition> { AnchorDefinition.Circle(anchorId, AnchorKind.Post, Vector2.zero, 0.5f) };
            return knot;
        }

        [Test]
        public void StepReferencingMissingAnchor_FailsValidationWithClearMessage()
        {
            var knot = KnotWithAnchor("post");
            knot.steps.Add(new AnchorProbeStep { strandId = "A", anchorId = "carabiner" });
            try
            {
                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count);
                StringAssert.Contains("Шаг 1", errors[0]);
                StringAssert.Contains("«carabiner»", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void StepReferencingExistingAnchor_PassesValidation()
        {
            var knot = KnotWithAnchor("post");
            knot.steps.Add(new AnchorProbeStep { strandId = "A", anchorId = "post" });
            try
            {
                CollectionAssert.IsEmpty(knot.Validate());
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void CrossingWithMissingAnchor_FailsValidation()
        {
            var knot = KnotWithAnchor("post");
            knot.steps.Add(new AnchorProbeStep { strandId = "A", anchorId = "post" });
            knot.crossings.Add(new KnotCrossing { stepIndex = 0, otherStepIndex = KnotCrossing.Anchor, anchorId = "bar" });
            try
            {
                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count);
                StringAssert.Contains("«bar»", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void DuplicateAnchorIds_FailValidation()
        {
            var knot = KnotWithAnchor("post");
            knot.anchors.Add(AnchorDefinition.Circle("post", AnchorKind.Ring, Vector2.one, 0.3f));
            knot.steps.Add(new AnchorProbeStep { strandId = "A", anchorId = "post" });
            try
            {
                Assert.AreEqual(1, knot.Validate().Count);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [TestCase(-2)]
        [TestCase(0)]
        [TestCase(3)]
        public void PassUnderAnchor_IsDrawnBelowIt_PassOver_Above(int layer)
        {
            var anchor = AnchorDefinition.Segment("bar", AnchorKind.Post, new Vector2(0f, -1f), new Vector2(0f, 1f), 0.4f);
            anchor.layer = layer;
            int anchorOrder = KnotSorting.AnchorOrder(anchor);

            for (int drawIndex = 0; drawIndex < 20; drawIndex++)
            {
                Assert.Less(KnotSorting.AnchorPassOrder(false, drawIndex), anchorOrder, "под опорой — ниже неё");
                Assert.Greater(KnotSorting.AnchorPassOrder(true, drawIndex), anchorOrder, "над опорой — выше неё");
            }
            Assert.Greater(KnotSorting.AnchorOutlineOrder(anchor), KnotSorting.RopeOrder, "обводка опоры не прячется под верёвку");
        }

        [Test]
        public void SegmentAnchor_CrossingsCarryAnchorId()
        {
            var standing = new[] { new Vector2(-4, 0), new Vector2(-2, 0), new Vector2(0, 0) };
            var steps = new IReadOnlyList<Vector2>[] { new[] { new Vector2(2, 0), new Vector2(4, 0) } };
            var anchors = new[]
            {
                AnchorDefinition.Segment("left", AnchorKind.Post, new Vector2(1f, -1f), new Vector2(1f, 1f), 0.3f),
                AnchorDefinition.Segment("right", AnchorKind.Post, new Vector2(3f, -1f), new Vector2(3f, 1f), 0.3f)
            };
            var layers = new IReadOnlyList<bool>[] { new[] { false, true } };

            var result = KnotBuilder.Build(standing, steps, 0.05f, layers, anchors);

            CollectionAssert.AreEqual(new[] { "left", "right" }, result.Crossings.Select(c => c.anchorId).ToArray());
            Assert.IsTrue(result.Crossings.All(c => c.IsAnchor));
            Assert.IsFalse(result.Crossings[0].isOver);
            Assert.IsTrue(result.Crossings[1].isOver);
        }

        [Test]
        public void TwoHalfHitches_AnchorIsTheOldBar()
        {
            // Перенос без изменения поведения: перекладина там же, где была опора (центр (0; −0.4), длина 3.6, вертикально).
            var knot = TwoHalfHitchesRecipe.CreateDefinition(TwoHalfHitchesRecipe.DefaultTailLength);
            try
            {
                Assert.AreEqual(1, knot.anchors.Count);
                var bar = knot.anchors[0];
                Assert.AreEqual(AnchorShapeKind.Segment, bar.shape.kind);
                PolylineTests.AssertVector(new Vector2(0f, -2.2f), bar.shape.a);
                PolylineTests.AssertVector(new Vector2(0f, 1.4f), bar.shape.b);
                Assert.AreEqual(0.4f, bar.shape.thickness, 1e-4f);
                Assert.IsTrue(knot.crossings.Where(c => c.IsAnchor).All(c => c.anchorId == bar.id));
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }
    }
}
