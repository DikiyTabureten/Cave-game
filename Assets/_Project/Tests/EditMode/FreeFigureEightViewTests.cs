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
                Assert.IsNull(game.Accuracy);
                Assert.IsTrue(game.Completed, $"{knot.name}, пересечений {game.Crossings.Count}, {game.End}, {game.Message}");
            }
        }

        private static void DrawForReview(FreeKnotSession game, KnotLayout layout, bool mixed)
        {
            var guide = new FreeGuidePath(game, layout);
            for (int i = 0; i < 2000 && !game.Failed && !game.Reviewing && !game.Completed; i++)
            {
                if (game.Waiting)
                {
                    bool expected = game.ExpectedOver;
                    int index = game.Crossings.Count;
                    if (mixed && index == 1) game.SetAutomatic(true);
                    else game.Choose(mixed && index > 1 ? expected : !expected);
                    game.SetAutomatic(false);
                    Assert.IsFalse(game.HasError);
                }
                if (!game.Holding) game.Grab(game.End);
                game.Move(guide.Current().PointAt(game.ReturnDistance + .16f));
                Assert.IsFalse(game.HasError, game.Message);
            }
        }

        [Test]
        public void VectorRopeDrawsEveryFreeKnotAndClearsBridgesOnReset()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>("Assets/_Project/Data/KnotCatalog.asset");
            var material = Line("FreeRope").sharedMaterial;
            foreach (var knot in catalog.freeKnots)
            {
                var layout = new KnotLayout(knot);
                var game = new FreeKnotSession(knot, 1, layout, checkAtEnd: true);
                var root = new GameObject(knot.name, typeof(RectTransform)).transform;
                root.SetParent(_root.transform, false);
                var view = new FreeKnotView(root, (RectTransform)root, game, new KnotVisualSettings(),
                    material, null, 1, layout);
                using var ink = new KnotInkRenderer(root, null, null, null, null, .01f,
                    Resources.Load<Shader>("VectorRope"));
                DrawForReview(game, layout, false);
                view.Render(100);
                ink.Sync();
                var body = root.Find("VectorRope").GetComponent<MeshFilter>().sharedMesh;
                var top = root.Find("VectorBridges").GetComponent<MeshFilter>().sharedMesh;
                Assert.Greater(body.vertexCount, 0, knot.name);
                Assert.IsTrue(body.vertices.All(p => p.sqrMagnitude < 10000), knot.name);
                Assert.IsTrue(top.vertices.All(p => p.sqrMagnitude < 10000), knot.name);
                game.Reset();
                view.Render(100);
                ink.Sync();
                Assert.AreEqual(0, top.vertexCount, knot.name);
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void ReviewAllKnots_CorrectInPlaceIncludingReturnPass()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>("Assets/_Project/Data/KnotCatalog.asset");
            foreach (var knot in catalog.freeKnots)
            {
                var layout = new KnotLayout(knot);
                var game = new FreeKnotSession(knot, 1, layout, checkAtEnd: true);
                DrawForReview(game, layout, false);
                Assert.IsTrue(game.Failed, knot.name);
                Assert.IsFalse(game.Completed || game.Reviewing || game.CanUndo);
                Assert.IsFalse(game.Grab(game.End));
                game.NextError();
                game.FocusAt(game.Crossings[0].Position);
                game.Choose(!game.Crossings[0].Over);
                game.Undo();
                Assert.AreEqual(-1, game.Focus);
                Assert.IsTrue(game.Failed);
                game.BeginReview();
                Assert.IsFalse(game.Failed);
                Assert.AreEqual(1, game.ErrorNumber(game.Focus));
                Assert.IsTrue(game.Reviewing, knot.name);
                Assert.IsFalse(game.Grab(game.End));
                Assert.AreEqual(game.Crossings.Count, game.ErrorsLeft);
                Assert.AreEqual(0, game.Accuracy);
                var end = game.End;
                game.NextError();
                Assert.AreEqual(1, game.Focus);
                Assert.AreEqual(2, game.ErrorNumber(game.Focus));
                game.FocusAt(game.Crossings[0].Position);
                Assert.AreEqual(0, game.Focus);
                game.Choose(game.Crossings[0].Over);
                Assert.AreEqual(game.Crossings.Count, game.ErrorsLeft);
                for (int i = 0; i < game.Crossings.Count; i++)
                {
                    int at = game.Focus;
                    bool expected = at < game.PrimaryCount ? knot.crossings[at].isOver
                        : (at - game.PrimaryCount) % 2 == 1;
                    game.Choose(expected);
                    Assert.AreEqual(game.Crossings.Count - i - 1, game.ErrorsLeft, knot.name);
                }
                Assert.IsTrue(game.Completed);
                Assert.AreEqual(end, game.End);
                Assert.AreEqual(0, game.Accuracy);
                game.Reset();
                Assert.IsFalse(game.Completed || game.Reviewing);
                Assert.IsNull(game.Accuracy);
            }
        }

        [Test]
        public void ReviewButtons_HideGuide_ExcludeAuto_AndKeepInitialScore()
        {
            var knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/FigureEight.asset");
            var layout = new KnotLayout(knot);
            var game = new FreeKnotSession(knot, 1, layout, checkAtEnd: true);
            var root = new GameObject("Review", typeof(RectTransform));
            root.transform.SetParent(_root.transform, false);
            var view = new FreeKnotView(root.transform, (RectTransform)root.transform, game,
                new KnotVisualSettings(), Line("FreeRope").sharedMaterial, null, 1, layout);
            view.ShowGuide = true;
            DrawForReview(game, layout, true);
            view.Render(100);
            Assert.AreEqual(67, game.Accuracy);
            Assert.IsTrue(root.transform.Find("Failure").gameObject.activeSelf);
            CollectionAssert.AreEquivalent(new[] { "ShowErrors", "RetryKnot" },
                root.GetComponentsInChildren<Button>().Select(b => b.name));
            Assert.IsFalse(root.GetComponentsInChildren<ReviewShape>().Any());
            root.GetComponentsInChildren<Button>().Single(b => b.name == "ShowErrors").onClick.Invoke();
            view.Render(100);
            Assert.IsFalse(root.transform.Find("Failure").gameObject.activeSelf);
            Assert.IsTrue(root.GetComponentsInChildren<ReviewShape>().Any(l => l.name == "Echo"));
            var buttons = root.GetComponentsInChildren<Button>();
            Assert.IsFalse(buttons.Any(b => b.name == "ShowGuide" || b.name == "AutoLayer"));
            Assert.IsFalse(buttons.Single(b => b.name == "NextError").interactable);
            Assert.IsFalse(root.GetComponentsInChildren<LineRenderer>().Any(l => l.name == "Dash" && l.enabled));
            Assert.IsFalse(root.GetComponentsInChildren<ReviewShape>().Single(l => l.name == "ReviewRing").raycastTarget);
            root.GetComponentsInChildren<Button>().Single(b => b.name == "Over").onClick.Invoke();
            var line = root.GetComponentsInChildren<LineRenderer>().Single(l => l.name == "FreeOutline");
            var before = new Vector3[line.positionCount];
            line.GetPositions(before);
            view.Render(100, .25f);
            Assert.IsFalse(view.Tightened);
            Assert.IsTrue(before.Where((p, i) => Vector3.Distance(p, line.GetPosition(i)) > .01f).Any());
            view.Render(100, 1f);
            Assert.IsTrue(game.Completed);
            Assert.AreEqual(67, game.Accuracy);
            Assert.IsTrue(view.Tightened);
            game.Reset();
            view.Render(100);
            Assert.IsFalse(view.Tightened);
            DrawForReview(game, layout, true);
            view.Render(100);
            root.GetComponentsInChildren<Button>().Single(b => b.name == "RetryKnot").onClick.Invoke();
            view.Render(100);
            Assert.IsFalse(game.Failed || game.Reviewing || game.Completed);
            Assert.AreEqual(0, game.Crossings.Count);
            Assert.IsNull(game.Accuracy);
            Assert.IsFalse(root.transform.Find("Failure").gameObject.activeSelf);
        }

        [Test]
        public void ReviewUndo_RestoresOriginalAnswerAndAllowsChangingIt()
        {
            var knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/FigureEight.asset");
            var layout = new KnotLayout(knot);
            var game = new FreeKnotSession(knot, 1, layout, checkAtEnd: true);
            DrawForReview(game, layout, false);
            game.BeginReview();
            game.Choose(true);
            Assert.AreEqual(3, game.ErrorsLeft);
            Assert.AreEqual(2, game.ErrorNumber(game.Focus));
            game.Undo();
            Assert.AreEqual(4, game.ErrorsLeft);
            Assert.AreEqual(0, game.Focus);
            Assert.AreEqual(1, game.ErrorNumber(game.Focus));
            game.Undo();
            Assert.IsFalse(game.Reviewing);
            Assert.AreEqual(0, game.ErrorNumber(0));
            Assert.IsNull(game.Accuracy);
        }

        [Test]
        public void SelectingAnotherVisibleErrorKeepsTheSameLabelOrder()
        {
            var wrong = new[] { 1, 4, 6, 8, 11 };
            foreach (int i in new[] { 1, 4, 6 })
                Assert.AreEqual(0, ReviewLayout.Start(wrong, i));
            Assert.AreEqual(3, ReviewLayout.Start(wrong, 8));
            Assert.AreEqual(3, ReviewLayout.Start(wrong, 11));
        }

        [Test]
        public void ReviewLabelsStayOnPaperAndAvoidTheHudAndEachOther()
        {
            var sheet = new Rect(0, 0, 1100, 720);
            var occupied = new System.Collections.Generic.List<Rect>
            {
                new Rect(0, 560, 630, 160), new Rect(0, 0, 1100, 120)
            };
            foreach (var hit in new[] { new Vector2(505, 390), new Vector2(527, 400), new Vector2(10, 178) })
            {
                Assert.IsTrue(ReviewLayout.TryPlace(hit, sheet, occupied, new[] { hit }, out var label));
                Assert.IsTrue(sheet.Contains(label.center));
                Assert.IsFalse(label.Contains(hit));
                Assert.IsFalse(occupied.Any(r => r.Overlaps(label)));
                occupied.Add(label);
            }
            Assert.IsFalse(ReviewLayout.TryPlace(sheet.center, sheet, new[] { sheet },
                new Vector2[0], out _));
        }

        [Test]
        public void ReviewArtworkAndCyrillicAreIncluded()
        {
            Assert.IsTrue(Resources.Load<Font>("Caveat").HasCharacter('Э'));
            var canvas = _root.AddComponent<Canvas>();
            var rect = new GameObject("Portrait", typeof(RectTransform));
            rect.transform.SetParent(canvas.transform, false);
            var echo = rect.AddComponent<ReviewShape>();
            echo.Kind = ReviewShape.Shape.Echo;
            var arrow = new GameObject("Arrow", typeof(RectTransform)).AddComponent<ReviewArrow>();
            arrow.transform.SetParent(canvas.transform, false);
            arrow.Point(Vector2.zero, new Vector2(220, 100), 30);
            foreach (Graphic graphic in new Graphic[] { echo, arrow })
            {
                graphic.Rebuild(CanvasUpdate.PreRender);
                var colors = graphic.canvasRenderer.GetMesh().colors32;
                Assert.IsTrue(colors.Any(c => c.a == 0));
                Assert.IsTrue(colors.Any(c => c.a == 255));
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
