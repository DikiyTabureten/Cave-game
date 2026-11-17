using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Брамшкотовый (схема № 9): шкотовый с ещё одним оборотом рядом с первым, ближе к вершине петли.
    /// Общие проверки — в <see cref="SheetBendTests"/> с двумя оборотами.
    /// </summary>
    public class DoubleSheetBendTests
    {
        private KnotDefinition _single;
        private KnotDefinition _double;

        [SetUp]
        public void SetUp()
        {
            _single = SheetBendRecipe.CreateDefinition(1);
            _double = SheetBendRecipe.CreateDoubleDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_single);
            Object.DestroyImmediate(_double);
        }

        [Test]
        public void IsDoubleSheetBend_WithOneMoreStep()
        {
            Assert.AreEqual("Брамшкотовый", _double.displayName);
            Assert.AreEqual(_single.steps.Count + 1, _double.steps.Count);
            Assert.AreEqual("Второй оборот — рядом с первым", _double.Trace(2).hint);
            Assert.AreEqual("Под себя", _double.Trace(3).hint);
        }

        [Test]
        public void ReusesSheetBendPath()
        {
            // Петля A, коренная часть B и первые два шага — те же, что у шкотового.
            for (int s = 0; s < _single.strands.Count; s++)
            {
                CollectionAssert.AreEqual(_single.strands[s].startPath, _double.strands[s].startPath);
            }
            var a = _single.Trace(0).points;
            var b = _double.Trace(0).points;
            Assert.AreEqual(a.Count, b.Count);
            for (int k = 0; k < a.Count; k++) PolylineTests.AssertVector(a[k], b[k]);

            // Шаг 2 — с тех же контрольных точек; сплайн у конца зависит от следующего шага, поэтому сверяем концы.
            PolylineTests.AssertVector(_single.Trace(1).points[0], _double.Trace(1).points[0]);
            PolylineTests.AssertVector(_single.Trace(1).points.Last(), _double.Trace(1).points.Last());
        }

        [Test]
        public void SecondTurn_LiesNextToFirst_CloserToBightTip()
        {
            // Проходы «сзади, под обеими ветками»: первый оборот — шаг 2, второй — шаг 3.
            float first = BehindX(1);
            float second = BehindX(2);
            float tolerance = _double.Trace(2).tolerance;

            Assert.Greater(second, first, "второй оборот ближе к вершине петли (она справа)");
            Assert.Greater(second - first, 2f * tolerance, "витки не ложатся друг на друга");
            Assert.Less(second - first, 4f * _double.strands.Single(s => s.isBight).bightHalfGap, "витки рядом");

            // Под себя конец уходит один раз — после второго оборота.
            var selfCrossings = _double.crossings.Where(c => _double.OtherStrandOf(c) == "B").ToList();
            Assert.AreEqual(1, selfCrossings.Count);
            Assert.AreEqual(3, selfCrossings[0].stepIndex);
            Assert.IsFalse(selfCrossings[0].isOver);
        }

        private float BehindX(int step)
        {
            return _double.crossings
                .Where(c => c.stepIndex == step && !c.isOver && _double.OtherStrandOf(c) == "A")
                .Average(c => c.position.x);
        }
    }
}
