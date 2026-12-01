using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Живой стиль «тушь + заливка» для верёвки в сцене вязки: слои повторяют линии игры каждый кадр.
    /// </summary>
    public class KnotInkRendererTests
    {
        private const string CatalogPath = "Assets/_Project/Data/KnotCatalog.asset";

        private GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("InkRoot");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private LineRenderer AddLine(string name, int order, Color color, float width, params Vector3[] points)
        {
            var line = LineFactory.Create(_root.transform, name, null, width, color, order);
            line.positionCount = points.Length;
            line.SetPositions(points);
            return line;
        }

        private KnotInkRenderer NewRenderer() => new KnotInkRenderer(_root.transform, new KnotInkStyle(), null, null, null, 0.01f);

        [Test]
        public void Sync_RopeLine_GetsFourLayers_SourceNotRendered()
        {
            var rope = AddLine("Step1", KnotSorting.RopeOrder, Color.green, 0.2f, Vector3.zero, Vector3.right);
            var ink = NewRenderer();
            ink.Sync();

            var layers = ink.Styled.Where(s => s.Source == rope).ToList();
            Assert.AreEqual(KnotInkStyle.LayerCount, layers.Count);
            Assert.IsTrue(rope.forceRenderingOff, "исходная линия не рисуется");
            Assert.IsTrue(rope.enabled, "но вид игры по-прежнему управляет ею");
            var fill = layers.Single(s => s.Layer == KnotInkStyle.Layer.Fill).Line;
            Assert.AreEqual(Color.green, fill.startColor);
            Assert.AreEqual(0.2f, fill.widthMultiplier, 1e-5f);
        }

        [Test]
        public void Sync_FollowsSourceChanges_EveryFrame()
        {
            var rope = AddLine("Step1", KnotSorting.RopeOrder, Color.green, 0.2f, Vector3.zero, Vector3.right);
            var ink = NewRenderer();
            ink.Sync();
            var fill = ink.Styled.Single(s => s.Source == rope && s.Layer == KnotInkStyle.Layer.Fill).Line;

            // Верёвку дотянули дальше и перекрасили.
            rope.positionCount = 3;
            rope.SetPositions(new[] { Vector3.zero, Vector3.right, new Vector3(2f, 1f, 0f) });
            rope.startColor = rope.endColor = Color.blue;
            ink.Sync();
            Assert.AreEqual(3, fill.positionCount);
            Assert.AreEqual(new Vector3(2f, 1f, 0f), fill.GetPosition(2));
            Assert.AreEqual(Color.blue, fill.startColor);

            // Участок ещё не уложен — вид игры его выключил.
            rope.enabled = false;
            ink.Sync();
            Assert.IsTrue(ink.Styled.Where(s => s.Source == rope).All(s => !s.Line.enabled));

            rope.enabled = true;
            ink.Sync();
            Assert.IsTrue(ink.Styled.Where(s => s.Source == rope).All(s => s.Line.enabled));
        }

        [Test]
        public void Sync_PicksUpLinesCreatedLater()
        {
            var ink = NewRenderer();
            ink.Sync();
            Assert.AreEqual(0, ink.Styled.Count);

            // Так по ходу вязки появляются верхние участки перехлёстов обмотки.
            var top = AddLine("Crossing1_Top", KnotSorting.CrossingTopOrder(0), Color.red, 0.2f, Vector3.zero, Vector3.up);
            ink.Sync();
            Assert.AreEqual(KnotInkStyle.LayerCount, ink.Styled.Count(s => s.Source == top));

            ink.Sync();
            Assert.AreEqual(KnotInkStyle.LayerCount, ink.Styled.Count, "повторная синхронизация не плодит слои");
        }

        [Test]
        public void Sync_HidesGameOutlineAndShadows_LeavesGuideAndOverlay()
        {
            var outline = AddLine("Outline", KnotSorting.OutlineOrder, Color.black, 0.3f, Vector3.zero, Vector3.right);
            var shadow = AddLine("Crossing1_Shadow", KnotSorting.CrossingShadowOrder(0), Color.black, 0.3f, Vector3.zero, Vector3.right);
            var guide = AddLine("Path", -1, Color.white, 0.1f, Vector3.zero, Vector3.right);
            var tether = AddLine("Tether", KnotSorting.OverlayOrder, Color.red, 0.05f, Vector3.zero, Vector3.right);

            var ink = NewRenderer();
            ink.Sync();

            Assert.IsTrue(outline.forceRenderingOff, "обводку игры заменяет контур тушью");
            Assert.IsTrue(shadow.forceRenderingOff, "тень перехлёста заменяет штриховка");
            Assert.IsFalse(guide.forceRenderingOff, "пунктир пути не трогаем");
            Assert.IsFalse(tether.forceRenderingOff, "направляющую не трогаем");
            Assert.AreEqual(0, ink.Styled.Count);
        }

        [TestCase("FigureEight")]
        [TestCase("CloveHitch")]
        [TestCase("SheetBend")]
        public void RealKnot_StyledLayers_StayBelowOverlay(string name)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(CatalogPath);
            var knot = catalog.AvailableKnots.Single(k => k.name == name);
            var settings = new KnotVisualSettings();
            var layout = new KnotLayout(knot);
            if (knot.HasAnchors) new KnotAnchorView(_root.transform, knot.anchors, null, settings);
            var rope = new KnotRopeView(_root.transform, knot, layout, null, settings);
            rope.Render(new KnotProgress(knot.steps.Count, 0f, completed: true));

            var ink = NewRenderer();
            ink.Sync();
            Assert.That(ink.Styled.Count, Is.GreaterThan(0));
            Assert.Less(ink.Styled.Max(s => s.Line.sortingOrder), KnotSorting.OverlayOrder,
                "направляющая и хват остаются поверх верёвки");
        }
    }
}
