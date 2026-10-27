using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class StrandsTests
    {
        private static KnotDefinition KnotWithStrands(params string[] strandIds)
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = strandIds.Select(id => new Strand
            {
                id = id,
                startPath = new List<Vector2> { new Vector2(-2f, 0f), Vector2.zero }
            }).ToList();
            return knot;
        }

        private static TraceStep Trace(string strandId)
        {
            return new TraceStep
            {
                strandId = strandId,
                hint = "тест",
                points = new List<Vector2> { Vector2.zero, new Vector2(1f, 0f) }
            };
        }

        [Test]
        public void ValidKnot_PassesValidation()
        {
            var knot = KnotWithStrands("A");
            knot.steps.Add(Trace("A"));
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
        public void StepWithUnknownStrand_FailsValidationWithClearMessage()
        {
            var knot = KnotWithStrands("A");
            knot.steps.Add(Trace("A"));
            knot.steps.Add(Trace("Б"));
            try
            {
                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count);
                StringAssert.Contains("Шаг 2", errors[0]);
                StringAssert.Contains("«Б»", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void FollowStepAlongUnknownStrand_FailsValidation()
        {
            var knot = KnotWithStrands("A", "B");
            knot.steps.Add(Trace("A"));
            knot.steps.Add(new FollowStep { strandId = "B", hint = "тест", alongStrandId = "C" });
            try
            {
                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count);
                StringAssert.Contains("«C»", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void DuplicateStrandIds_FailValidation()
        {
            var knot = KnotWithStrands("A", "A");
            knot.steps.Add(Trace("A"));
            try
            {
                Assert.AreEqual(1, knot.Validate().Count);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [Test]
        public void ExistingKnots_HaveSingleStrandA_AndOnlyTraceSteps()
        {
            var knots = new[]
            {
                FigureEightRecipe.CreateDefinition(),
                BowlineRecipe.CreateDefinition(),
                TwoHalfHitchesRecipe.CreateDefinition(TwoHalfHitchesRecipe.DefaultTailLength)
            };
            try
            {
                foreach (var knot in knots)
                {
                    Assert.AreEqual(1, knot.strands.Count, knot.displayName);
                    Assert.AreEqual("A", knot.strands[0].id);
                    Assert.IsTrue(knot.steps.All(s => s is TraceStep && s.strandId == "A"), knot.displayName);
                    CollectionAssert.IsEmpty(knot.Validate(), knot.displayName);
                }
            }
            finally
            {
                foreach (var knot in knots) Object.DestroyImmediate(knot);
            }
        }
    }
}
