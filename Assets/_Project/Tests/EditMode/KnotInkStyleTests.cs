using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Стиль «тушь + заливка» для картинок карточек: четыре слоя на прядь, порядок над/под, смещения от толщины.
    /// </summary>
    public class KnotInkStyleTests
    {
        private const string CatalogPath = "Assets/_Project/Data/KnotCatalog.asset";

        private static readonly KnotInkStyle.Layer[] AllLayers =
        {
            KnotInkStyle.Layer.Hatch, KnotInkStyle.Layer.Contour, KnotInkStyle.Layer.Fill, KnotInkStyle.Layer.Highlight
        };

        [Test]
        public void SortingOrder_UpperStrand_AllLayersAboveAllLayersOfLower()
        {
            int lower = KnotSorting.RopeOrder;
            int upper = KnotSorting.CrossingTopOrder(0);

            int lowerMax = AllLayers.Max(l => KnotInkStyle.SortingOrder(lower, l));
            int upperMin = AllLayers.Min(l => KnotInkStyle.SortingOrder(upper, l));
            Assert.Greater(upperMin, lowerMax);

            // Соседние слои сортировки игры тоже не перемешиваются.
            int nextMin = AllLayers.Min(l => KnotInkStyle.SortingOrder(upper + 1, l));
            Assert.Greater(nextMin, AllLayers.Max(l => KnotInkStyle.SortingOrder(upper, l)));
        }

        [Test]
        public void SortingOrder_WithinStrand_HatchContourFillHighlight()
        {
            int order = KnotSorting.RopeOrder;
            Assert.Less(KnotInkStyle.SortingOrder(order, KnotInkStyle.Layer.Hatch), KnotInkStyle.SortingOrder(order, KnotInkStyle.Layer.Contour));
            Assert.Less(KnotInkStyle.SortingOrder(order, KnotInkStyle.Layer.Contour), KnotInkStyle.SortingOrder(order, KnotInkStyle.Layer.Fill));
            Assert.Less(KnotInkStyle.SortingOrder(order, KnotInkStyle.Layer.Fill), KnotInkStyle.SortingOrder(order, KnotInkStyle.Layer.Highlight));
        }

        [Test]
        public void Shapes_ScaleWithStrandWidth()
        {
            var style = new KnotInkStyle();
            foreach (var layer in AllLayers)
            {
                var one = style.Shape(layer, 1f, Color.red);
                var two = style.Shape(layer, 2f, Color.red);
                Assert.AreEqual(one.Width * 2f, two.Width, 1e-5f, $"{layer}: толщина");
                Assert.AreEqual(one.Offset.x * 2f, two.Offset.x, 1e-5f, $"{layer}: смещение x");
                Assert.AreEqual(one.Offset.y * 2f, two.Offset.y, 1e-5f, $"{layer}: смещение y");
            }
        }

        [Test]
        public void Shapes_DefaultsFromStyleSection()
        {
            var style = new KnotInkStyle();
            const float w = 0.2f;
            Color strand = new Color(0.4f, 0.85f, 0.5f);

            var hatch = style.Shape(KnotInkStyle.Layer.Hatch, w, strand);
            Assert.AreEqual(1.5f * w, hatch.Width, 1e-5f);
            Assert.AreEqual(0.3f * w, hatch.Offset.x, 1e-5f);
            Assert.AreEqual(-0.45f * w, hatch.Offset.y, 1e-5f);
            Assert.AreEqual(0.55f, hatch.Color.a, 1e-3f);
            Assert.AreEqual((Color)new Color32(0x2E, 0x28, 0x1D, 0xFF), new Color(hatch.Color.r, hatch.Color.g, hatch.Color.b));

            var contour = style.Shape(KnotInkStyle.Layer.Contour, w, strand);
            Assert.AreEqual(1.3f * w, contour.Width, 1e-5f);
            Assert.AreEqual(Vector2.zero, contour.Offset);
            Assert.AreEqual(1f, contour.Color.a, 1e-5f);

            var fill = style.Shape(KnotInkStyle.Layer.Fill, w, strand);
            Assert.AreEqual(w, fill.Width, 1e-5f);
            Assert.AreEqual(strand, fill.Color, "цвет пряди из игры");

            var highlight = style.Shape(KnotInkStyle.Layer.Highlight, w, strand);
            Assert.AreEqual(0.18f * w, highlight.Width, 1e-5f);
            Assert.AreEqual(-0.1f * w, highlight.Offset.x, 1e-5f);
            Assert.AreEqual(0.15f * w, highlight.Offset.y, 1e-5f);
            Assert.AreEqual(new Color(1f, 1f, 1f, 0.35f), highlight.Color);
        }

        [TestCase("FigureEight")]
        [TestCase("SquareKnot")]
        [TestCase("Bowline")]
        public void Stylizer_CrossingTops_AboveAllBaseRopeLayers(string name)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(CatalogPath);
            var knot = catalog.AvailableKnots.Single(k => k.name == name);
            var settings = new KnotVisualSettings();
            var root = new GameObject("InkTest");
            try
            {
                KnotCardScene.Build(root.transform, knot, null, settings);
                var styled = KnotInkStylizer.Apply(root.transform, new KnotInkStyle(), null, null, null, 0.01f);

                var tops = styled.Where(s => s.SourceOrder >= KnotSorting.CrossingTopOrder(0) && !s.IsAnchor).ToList();
                var bases = styled.Where(s => s.SourceOrder == KnotSorting.RopeOrder).ToList();
                Assert.That(tops.Count, Is.GreaterThan(0), "есть верхние участки перехлёстов");
                Assert.That(bases.Count, Is.GreaterThan(0), "есть верёвка");

                int baseMax = bases.Max(s => s.Line.sortingOrder);
                foreach (var top in tops)
                {
                    Assert.Greater(top.Line.sortingOrder, baseMax, $"{top.Line.name}: слой {top.Layer} верхней пряди ниже нижней");
                }

                // У каждой линии верёвки — все четыре слоя по одному пути.
                foreach (var group in styled.Where(s => !s.IsAnchor).GroupBy(s => s.Source))
                {
                    CollectionAssert.AreEquivalent(AllLayers, group.Select(s => s.Layer), group.Key.name);
                    int count = group.Key.positionCount;
                    foreach (var s in group)
                    {
                        // Тень верхнего участка перехлёста укорочена с концов — путь тот же, но короче.
                        if (s.Layer == KnotInkStyle.Layer.Hatch) Assert.LessOrEqual(s.Line.positionCount, count + 1);
                        else Assert.AreEqual(count, s.Line.positionCount, $"{s.Line.name}: тот же путь");
                    }
                }

                // Игровая обводка и исходные линии верёвки скрыты: их заменили слои стиля.
                foreach (var s in styled) Assert.IsTrue(s.Source.forceRenderingOff, $"{s.Source.name} должна быть скрыта");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
