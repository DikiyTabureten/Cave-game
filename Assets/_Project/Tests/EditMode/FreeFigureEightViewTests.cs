using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CaveGame.Tests
{
    public class FreeFigureEightViewTests
    {
        private GameObject _root;
        private FreeKnotSession _game;
        private FreeKnotView _view;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Free", typeof(RectTransform));
            var knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/FigureEight.asset");
            _game = new FreeKnotSession(knot);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/LineUnlit.mat");
            _view = new FreeKnotView(_root.transform, (RectTransform)_root.transform, _game,
                new KnotVisualSettings(), material, null, 1, new KnotLayout(knot));
            _view.Render(100);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private Button Action(string name) =>
            _root.GetComponentsInChildren<Button>().Single(b => b.name == name);

        private LineRenderer Line(string name) =>
            _root.GetComponentsInChildren<LineRenderer>().Single(l => l.name == name);

        [Test]
        public void SettingsCanBeChangedIndependentlyAndDoNotRestrictMovement()
        {
            Assert.IsFalse(_view.ShowGuide);
            Assert.IsTrue(Action("Over").interactable);
            Action("ShowGuide").onClick.Invoke();
            _view.Render(100);
            Assert.IsTrue(Line("Dash").enabled);
            Assert.IsFalse(_game.Automatic);
            _game.Grab(_game.End);
            var away = _game.End + Vector2.up * 2;
            _game.Move(away);
            _game.Release();
            Assert.AreEqual(away, _game.End);
            Assert.IsFalse(_game.HasError);

            Action("AutoLayer").onClick.Invoke();
            _view.Render(100);
            Assert.IsTrue(_game.Automatic && Line("Dash").enabled);
            Assert.IsFalse(Action("Over").interactable || Action("Under").interactable);
            Action("ShowGuide").onClick.Invoke();
            _view.Render(100);
            Assert.IsFalse(Line("Dash").enabled);
            Assert.IsTrue(_game.Automatic);
            Assert.AreEqual(away, _game.End);
            Assert.IsTrue(_root.transform.Find("FreeEnd/Fill").GetComponent<SpriteRenderer>().enabled);
            Action("AutoLayer").onClick.Invoke();
            _view.Render(100);
            Assert.IsTrue(Action("Over").interactable && Action("Under").interactable);
        }

        [Test]
        public void GuideAdvancesAtCrossingsAndRewindsOnUndo()
        {
            Action("ShowGuide").onClick.Invoke();
            _view.Render(100);
            var dash = Line("Dash");
            _game.Grab(_game.End);
            _game.Move(new Vector2(2, 0));
            _game.Move(new Vector2(2, 2));
            _game.Move(new Vector2(-1, 2));
            _game.Move(new Vector2(-1, -1));
            _view.Render(100);
            var firstTarget = dash.GetPosition(dash.positionCount - 1);
            _game.Choose(true);
            _view.Render(100);
            Assert.AreNotEqual(firstTarget, dash.GetPosition(dash.positionCount - 1));
            _game.Undo();
            _view.Render(100);
            Assert.AreEqual(firstTarget, dash.GetPosition(dash.positionCount - 1));
            _game.Reset();
            _view.Render(100);
            Assert.IsTrue(dash.enabled);
        }

        [Test]
        public void EveryFreeKnotCanBeCompletedFollowingMovingGuide()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>("Assets/_Project/Data/KnotCatalog.asset");
            foreach (var knot in catalog.freeKnots)
            {
                var layout = new KnotLayout(knot);
                var game = new FreeKnotSession(knot, 1, layout);
                var guide = new FreeGuidePath(game, layout);
                game.SetAutomatic(true);
                for (int i = 0; i < 1500 && !game.Completed; i++)
                {
                    if (!game.Holding) game.Grab(game.End);
                    var path = guide.Current();
                    var previous = game.End;
                    game.Move(path.PointAt(game.ReturnDistance + 0.16f));
                    if (game.HasError || game.End == previous) break;
                }
                Assert.IsTrue(game.Completed, $"{knot.name}, пересечений {game.Crossings.Count}, {game.End}, {game.Message}");
            }
        }

        [Test]
        public void GuideFollowsTipAndAimsThroughDrawnLoop()
        {
            _view.ShowGuide = true;
            _game.SetAutomatic(true);
            _game.Grab(_game.End);
            foreach (var p in new[] { new Vector2(3, 0), new Vector2(3, 4.5f), new Vector2(-1, 4.5f),
                new Vector2(-1, -1), new Vector2(-4, -1), new Vector2(-4, 1) }) _game.Move(p);
            Assert.AreEqual(2, _game.Crossings.Count);
            _view.Render(100);
            var dash = Line("Dash");
            Assert.AreEqual((Vector3)_game.End, dash.GetPosition(0));
            var target = dash.GetPosition(dash.positionCount - 1);
            Assert.Greater(target.x, -1f);
            Assert.Greater(target.y, 1.65f);
            _game.Move(new Vector2(-3, 1.3f));
            _view.Render(100);
            Assert.AreEqual((Vector3)_game.End, dash.GetPosition(0));
            Assert.AreEqual(target, dash.GetPosition(dash.positionCount - 1));
        }

        [Test]
        public void OnlyNewInstructionChangesColorAndUndoRestoresIt()
        {
            _game.Grab(_game.End);
            foreach (var p in new[] { new Vector2(2, 0), new Vector2(2, 2),
                new Vector2(-1, 2), new Vector2(-1, -1) }) _game.Move(p);
            _game.Choose(false);
            _view.Render(100);
            Assert.AreEqual(0, _game.HintIndex);
            _game.Choose(true);
            Assert.AreEqual(1, _game.HintIndex);
            _game.Grab(_game.End);
            _game.Move(new Vector2(-1, -1));
            _view.Render(100);
            var first = Line("FreeRope");
            var next = Line("FreeRope_1");
            Assert.IsTrue(first.enabled && next.enabled);
            Assert.AreNotEqual(first.startColor, next.startColor);
            Assert.AreEqual(first.startColor, Line("Crossing1_Top").startColor);
            _game.Undo();
            _game.Undo();
            _view.Render(100);
            Assert.AreEqual(0, _game.HintIndex);
            Assert.IsFalse(next.enabled);
        }

        [Test]
        public void SheetUsesMarginsAndBlocksOnlyActualPanels()
        {
            var paper = FreeSheet.Bounds(new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1080));
            Assert.Greater(paper.height, 860f);
            Assert.IsTrue(paper.Contains(new Vector2(320, 900)));
            Assert.IsTrue(paper.Contains(new Vector2(1600, 110)));
            Assert.IsFalse(paper.Contains(new Vector2(50, 540)));
            var button = new Rect(700, 0, 520, 160);
            var start = paper.center;
            var end = new Vector2(960, 100);
            Assert.Greater(FreeSheet.Avoid(start, end, button, 10).y, button.yMax);
            Assert.AreEqual(new Vector2(320, 100), FreeSheet.Avoid(start, new Vector2(320, 100), button, 10));
            var mobile = FreeSheet.Bounds(new Rect(0, 0, 900, 1600), new Rect(45, 50, 810, 1500));
            Assert.AreEqual(45, mobile.xMin, 0.1f);
            Assert.AreEqual(855, mobile.xMax, 0.1f);
        }

        [Test]
        public void SmallMotionMovesLastRenderedVertexAndMarkerTogether()
        {
            _game.Grab(_game.End);
            _game.Move(_game.End + Vector2.one * 0.005f);
            _view.Render(100);
            var line = Line("FreeRope");
            Assert.AreEqual((Vector3)_game.End, line.GetPosition(line.positionCount - 1));
            Assert.AreEqual((Vector3)_game.End, _root.transform.Find("FreeEnd/Fill").localPosition);
        }

        [Test]
        public void ButtonsCommitAndUndoVisibleCrossings()
        {
            Assert.IsFalse(Action("Undo").interactable);
            _game.Grab(_game.End);
            _game.Move(new Vector2(2, 0));
            _game.Move(new Vector2(2, 2));
            _game.Move(new Vector2(-1, 2));
            _game.Move(new Vector2(-1, -1));
            _game.Release();
            _view.Render(100);
            Action("Under").onClick.Invoke();
            _view.Render(100);
            Assert.IsFalse(Line("Crossing1_Top").enabled);
            Action("Over").onClick.Invoke();
            _game.Grab(_game.End);
            _game.Move(new Vector2(-1, -1));
            _game.Move(new Vector2(-4, -1));
            _game.Move(new Vector2(-4, 1));
            _game.Release();
            _view.Render(100);
            Action("Under").onClick.Invoke();
            _view.Render(100);

            var first = Line("Crossing1_Top");
            var second = Line("Crossing2_Top");
            Assert.IsTrue(first.enabled && second.enabled);
            Assert.Greater(first.GetPosition(0).y, first.GetPosition(first.positionCount - 1).y);
            Assert.Greater(second.GetPosition(second.positionCount - 1).x, second.GetPosition(0).x);
            Assert.IsTrue(Action("Undo").interactable);
            Action("Undo").onClick.Invoke();
            _view.Render(100);
            Assert.IsTrue(first.enabled);
            Assert.IsFalse(second.enabled);
            Assert.IsTrue(_game.Waiting);
        }
    }
}
