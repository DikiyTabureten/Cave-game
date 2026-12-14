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
        private FreeFigureEight _game;
        private FreeFigureEightView _view;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Free", typeof(RectTransform));
            var knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/FigureEight.asset");
            _game = new FreeFigureEight(knot);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/LineUnlit.mat");
            _view = new FreeFigureEightView(_root.transform, (RectTransform)_root.transform, _game,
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
            var firstTarget = dash.GetPosition(dash.positionCount - 1);
            _game.Grab(_game.End);
            _game.Move(new Vector2(2, 0));
            _game.Move(new Vector2(2, 2));
            _game.Move(new Vector2(-1, 2));
            _game.Move(new Vector2(-1, -1));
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
