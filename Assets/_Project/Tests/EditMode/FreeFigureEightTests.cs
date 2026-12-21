using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    public class FreeFigureEightTests
    {
        private KnotDefinition _knot;
        private FreeKnotSession _game;

        [SetUp]
        public void SetUp()
        {
            _knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/FigureEight.asset");
            _game = new FreeKnotSession(_knot);
        }

        [Test]
        public void AutomaticAnswersFollowRecipeWithoutStoppingOrRegrabbing()
        {
            Assert.IsFalse(_game.Automatic);
            _game.Choose(false);
            _game.SetAutomatic(true);
            Assert.IsNull(_game.SelectedOver);
            _game.Choose(false);
            Assert.IsNull(_game.SelectedOver);
            _game.Grab(_game.End);
            foreach (var step in _knot.TraceSteps)
                foreach (var point in step.points)
                    _game.Move(point);
            Assert.IsTrue(_game.Completed, _game.Message);
            Assert.AreEqual(4, _game.Crossings.Count);
            for (int i = 0; i < 4; i++)
                Assert.AreEqual(_knot.crossings[i].isOver, _game.Crossings[i].Over);
            _game.Reset();
            Assert.IsTrue(_game.Automatic);
        }

        [Test]
        public void AutomaticResolvesPendingErrorAndCanBeSwitchedOffMidAttempt()
        {
            Loop();
            var end = _game.End;
            _game.Choose(false);
            Assert.IsTrue(_game.HasError);
            _game.SetAutomatic(true);
            Assert.IsFalse(_game.Waiting || _game.HasError);
            Assert.AreEqual(end, _game.End);
            Assert.IsTrue(_game.Crossings[0].Over);
            _game.SetAutomatic(false);
            Assert.IsTrue(_game.Grab(end));
            _game.Move(new Vector2(-1, -1));
            _game.Move(new Vector2(-4, -1));
            _game.Move(new Vector2(-4, 1));
            Assert.IsTrue(_game.Waiting);
            Assert.AreEqual(1, _game.Crossings.Count);
        }

        [Test]
        public void AutomaticStillRejectsWrongBranchAndUndoNeverRequiresManualAnswer()
        {
            _game.SetAutomatic(true);
            Loop();
            _game.Move(new Vector2(1, -1));
            _game.Move(new Vector2(1, 1));
            Assert.IsTrue(_game.HasError);
            _game.Undo();
            Assert.IsFalse(_game.HasError || _game.Waiting);
            Assert.AreEqual(1, _game.Crossings.Count);
            _game.Undo();
            Assert.IsFalse(_game.Waiting);
            Assert.AreEqual(0, _game.Crossings.Count);
            Assert.IsTrue(_game.Automatic);
        }

        [Test]
        public void AutomaticUndoSkipsOldManualQuestions()
        {
            Loop();
            _game.Choose(true);
            _game.SetAutomatic(true);
            _game.Undo();
            Assert.IsFalse(_game.Waiting);
            Assert.AreEqual(0, _game.Crossings.Count);
            Assert.IsTrue(_game.Grab(_game.End));
        }

        [Test]
        public void LiveTipTracksSmallMovesAndRegrabDoesNotDraw()
        {
            var start = _game.End;
            Assert.IsFalse(_game.Grab(start + Vector2.up * 2));
            _game.Move(Vector2.zero);
            Assert.AreEqual(start, _game.End);
            Assert.IsTrue(_game.Grab(start));
            _game.Move(start + Vector2.right * 0.01f);
            var end = _game.End;
            Assert.AreEqual(start + Vector2.right * 0.01f, end);
            _game.Release();
            var finger = end + Vector2.up * 0.3f;
            Assert.IsTrue(_game.Grab(finger));
            _game.Move(finger);
            Assert.Less(Vector2.Distance(end, _game.End), 0.0001f);
            _game.Move(finger + Vector2.right);
            Assert.Less(Vector2.Distance(end + Vector2.right, _game.End), 0.0001f);
            _game.Undo();
            Assert.AreEqual(end, _game.End);
            _game.Undo();
            Assert.AreEqual(start, _game.End);
            Assert.IsFalse(_game.CanUndo);
        }

        [Test]
        public void LongMoveIsSubdividedAndCornerIsRounded()
        {
            _game.Grab(_game.End);
            _game.Move(Vector2.right * 2);
            _game.Move(new Vector2(2, 2));
            var points = _game.Points;
            for (int i = 1; i < points.Count; i++)
            {
                Assert.Less(Vector2.Distance(points[i - 1], points[i]), 0.2f);
                Assert.Greater(Vector2.Distance(points[i], Vector2.right * 2), 0.025f);
            }
            Assert.AreEqual(new Vector2(2, 2), _game.End);
        }

        private void DrawAutomatic(params Vector2[] path)
        {
            _game.SetAutomatic(true);
            Assert.IsTrue(_game.Grab(_game.End));
            foreach (var point in path) _game.Move(point);
            _game.Release();
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_AllowsRecipeAndItsReflection(int side)
        {
            _game.SetAutomatic(true);
            _game.Grab(_game.End);
            foreach (var step in _knot.TraceSteps)
                foreach (var point in step.points)
                    _game.Move(new Vector2(point.x, point.y * side));
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_ExitThroughNarrowRightLoopFromPlayMode(int side)
        {
            // Слева размах 5,6, справа всего 1,7. Раньше требовалось отступить на 1,96.
            var path = new[]
            {
                new Vector2(-.47f,-.04f), new Vector2(2.78f,.24f), new Vector2(3.24f,.39f),
                new Vector2(3.36f,.58f), new Vector2(3.61f,2.06f), new Vector2(3.35f,2.30f),
                new Vector2(2.71f,2.30f), new Vector2(2.16f,1.87f), new Vector2(1.92f,1.12f),
                new Vector2(1.88f,-.40f), new Vector2(1.49f,-1.10f), new Vector2(1.04f,-1.54f),
                new Vector2(-.10f,-1.87f), new Vector2(-1.69f,-1.88f), new Vector2(-3.17f,-1.60f),
                new Vector2(-3.58f,-1.14f), new Vector2(-3.67f,.04f), new Vector2(-2.99f,2.09f),
                new Vector2(-2.36f,2.79f), new Vector2(-1.23f,3.11f), new Vector2(-.11f,3.06f),
                new Vector2(1.60f,2.71f), new Vector2(2.30f,2.52f), new Vector2(2.85f,2.17f),
                new Vector2(3.03f,1.11f), new Vector2(2.98f,.32f), new Vector2(2.98f,-.4f),
                new Vector2(5,-.4f)
            };
            for (int i = 0; i < path.Length; i++) path[i].y *= side;
            DrawAutomatic(path);
            Assert.AreEqual(4, _game.Crossings.Count, _game.Message);
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_AllowsObliqueExit(int side)
        {
            DrawAutomatic(new Vector2(-1,0), new Vector2(0,1.25f * side),
                new Vector2(2,1.25f * side), new Vector2(2,3 * side), new Vector2(-1,3 * side),
                new Vector2(-1,-side), new Vector2(-3.6f,-side), new Vector2(-3.6f,2 * side),
                new Vector2(.05f,2 * side), new Vector2(.05f,.6f * side), new Vector2(3,.6f * side));
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_AllowsSmallFirstLoopAndCloseTurn(int side)
        {
            DrawAutomatic(new Vector2(-.75f, 0), new Vector2(-.75f, .8f * side),
                new Vector2(-1.6f, .8f * side), new Vector2(-1.6f, -side),
                new Vector2(-2.15f, -side), new Vector2(-2.15f, side));
            Assert.AreEqual(2, _game.Crossings.Count, _game.Message);
            Assert.IsFalse(_game.HasError);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_AllowsLowEntryCloseExitAndSlantedTail(int side)
        {
            DrawAutomatic(new Vector2(2, 0), new Vector2(2, 2 * side),
                new Vector2(-1, 2 * side), new Vector2(-1, -side),
                new Vector2(-3.6f, -side), new Vector2(-3.6f, .42f * side),
                new Vector2(-.16f, .42f * side), new Vector2(-.16f, -1.6f * side),
                new Vector2(2, -1.6f * side));
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_AllowsCompactLoopWithNearbyTurn(int side)
        {
            DrawAutomatic(new Vector2(-1, 0), new Vector2(-1, .7f * side),
                new Vector2(-1.7f, .7f * side), new Vector2(-1.7f, -side),
                new Vector2(-2.12f, -side), new Vector2(-2.12f, side));
            Assert.AreEqual(2, _game.Crossings.Count, _game.Message);
            Assert.IsFalse(_game.HasError);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_AllowsCloserEntryExitAndLongerBend(int side)
        {
            DrawAutomatic(new Vector2(2, 0), new Vector2(2, 2 * side),
                new Vector2(-1, 2 * side), new Vector2(-1, -side),
                new Vector2(-4.4f, -side), new Vector2(-4.4f, .43f * side),
                new Vector2(-.3f, .43f * side), new Vector2(-.3f, -2f * side),
                new Vector2(2, -2f * side));
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [Test]
        public void Geometry_RejectsSkewedAttemptFromPlayMode()
        {
            // Реальный ход с четырьмя верными слоями, упрощённый с допуском 0,13.
            DrawAutomatic(new Vector2(-1.42f,-1.46f), new Vector2(-.57f,-1.75f),
                new Vector2(.20f,-.88f), new Vector2(.19f,-.58f), new Vector2(-.12f,-.35f),
                new Vector2(-.90f,-.26f), new Vector2(-2.74f,-.99f), new Vector2(-3.20f,-.90f),
                new Vector2(-3.39f,-.66f), new Vector2(-3.54f,.37f), new Vector2(-3.34f,.88f),
                new Vector2(-2.91f,1.04f), new Vector2(-2.05f,.93f), new Vector2(-1.32f,.01f),
                new Vector2(-.36f,-.70f), new Vector2(-.57f,-1.25f), new Vector2(-1.37f,-1.67f),
                new Vector2(-1.03f,-2.15f), new Vector2(-.4f,-2.34f));
            Assert.IsFalse(_game.Completed);
            Assert.IsTrue(_game.GeometryError, _game.Message);
            Assert.IsFalse(_game.Holding || _game.Waiting || _game.Reviewing);
            _game.Undo();
            Assert.IsFalse(_game.HasError || _game.GeometryError);
            Assert.IsTrue(_game.Grab(_game.End));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_RejectsFlatLoopEvenWhenLongEnough(int side)
        {
            DrawAutomatic(new Vector2(4,0), new Vector2(4,.25f * side),
                new Vector2(-1,.25f * side), new Vector2(-1,-side));
            Assert.IsTrue(_game.GeometryError, _game.Message);
            Assert.AreEqual(0, _game.Crossings.Count);
            _game.Reset();
            Assert.IsFalse(_game.HasError || _game.GeometryError);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Geometry_SteepTailCanBeRedrawnWithoutLosingCrossings(int side)
        {
            DrawAutomatic(new Vector2(2,0), new Vector2(2,2*side), new Vector2(-1,2*side),
                new Vector2(-1,-side), new Vector2(-3.6f,-side), new Vector2(-3.6f,side),
                new Vector2(1,side), new Vector2(1,-2.4f*side), new Vector2(3,-2.4f*side));
            Assert.IsTrue(_game.GeometryError, _game.Message);
            Assert.AreEqual(4, _game.Crossings.Count);
            Assert.IsFalse(_game.Completed);
            _game.Undo();
            Assert.AreEqual(4, _game.Crossings.Count);
            DrawAutomatic(new Vector2(1,-.8f * side), new Vector2(3,-.8f * side));
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [Test]
        public void Geometry_MirroredLoopReflectsRemainingGuide()
        {
            DrawAutomatic(new Vector2(2,0), new Vector2(2,-2), new Vector2(-1,-2), new Vector2(-1,1));
            var guide = new FreeGuidePath(_game, new KnotLayout(_knot));
            Assert.Less(guide.Current().End.y, 0);
        }

        private void Loop(float scale = 1)
        {
            Assert.IsTrue(_game.Grab(_game.End));
            _game.Move(new Vector2(2, 0) * scale);
            _game.Move(new Vector2(2, 2) * scale);
            _game.Move(new Vector2(-1, 2) * scale);
            _game.Move(new Vector2(-1, -1) * scale);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void TailRemainsInHandUntilNearGuideEndOrRelease(int side)
        {
            _game.SetAutomatic(true);
            _game.Grab(_game.End);
            foreach (var step in _knot.TraceSteps)
                foreach (var point in step.points)
                {
                    if (_game.Crossings.Count == 4) break;
                    _game.Move(new Vector2(point.x, point.y * side));
                }
            var last = _game.Crossings[3].Position;
            _game.Release();
            Assert.IsFalse(_game.Completed);
            Assert.IsTrue(_game.Grab(_game.End));
            _game.Move(last + new Vector2(.3f, -side));
            _game.Move(last + new Vector2(2, -side));
            Assert.IsTrue(_game.Holding && _game.CanFinishOnRelease);
            Assert.IsFalse(_game.Completed);
            if (side == 1) _game.Release();
            else _game.Move(last + new Vector2(5, -side));
            Assert.IsTrue(_game.Completed, _game.Message);
            Assert.Greater(_game.End.x - last.x, side == 1 ? 1.8f : 3.8f);
        }

        [Test]
        public void TouchAndRetreatDoNotAskForLayer()
        {
            _game.Grab(_game.End);
            _game.Move(new Vector2(2, 0));
            _game.Move(new Vector2(2, 2));
            _game.Move(new Vector2(-1, 2));
            _game.Move(new Vector2(-1, -0.01f));
            _game.Move(new Vector2(-1, 1));
            Assert.IsFalse(_game.Waiting);
            Assert.IsFalse(_game.HasError);
            Assert.AreEqual(0, _game.Crossings.Count);
        }

        [Test]
        public void CrossingPausesWrongAnswerCanBeCorrectedAndUndone()
        {
            Loop();
            Assert.IsTrue(_game.Waiting);
            _game.Release();
            var paused = _game.End;
            Assert.IsFalse(_game.Grab(paused));
            _game.Move(Vector2.one * 4);
            Assert.AreEqual(paused, _game.End);
            _game.Choose(false);
            Assert.IsTrue(_game.HasError);
            Assert.IsTrue(_game.Waiting);
            Assert.AreEqual(0, _game.Crossings.Count);
            _game.Choose(true);
            Assert.IsFalse(_game.HasError);
            Assert.IsTrue(_game.Crossings[0].Over);
            _game.Undo();
            Assert.IsTrue(_game.Waiting);
            Assert.AreEqual(0, _game.Crossings.Count);
            _game.Undo();
            Assert.IsFalse(_game.Waiting);
            Assert.AreEqual(_knot.StandingPart[_knot.StandingPart.Count - 1], _game.End);
        }

        [TestCase(0.7f, 1)]
        [TestCase(1.2f, 60)]
        public void FreeShapePassesWithDifferentSizesAndInputDensity(float scale, int samples)
        {
            var answers = new[] { true, false, true, false };
            _game.Grab(_game.End);
            foreach (var corner in new[] {
                new Vector2(2, 0), new Vector2(2, 2), new Vector2(-1, 2), new Vector2(-1, -1),
                new Vector2(-3.6f, -1), new Vector2(-3.6f, 1), new Vector2(1, 1),
                new Vector2(1, -1), new Vector2(3, -1) })
            {
                var start = _game.End;
                for (int i = 1; i <= samples; i++)
                {
                    if (!_game.SelectedOver.HasValue && _game.Crossings.Count < 4)
                        _game.Choose(answers[_game.Crossings.Count]);
                    _game.Move(Vector2.Lerp(start, corner * scale, (float)i / samples));
                    Assert.IsFalse(_game.HasError, _game.Message);
                    Assert.IsFalse(_game.Waiting);
                }
            }
            _game.Release();
            Assert.IsTrue(_game.Completed, _game.Message);
            Assert.AreEqual(4, _game.Crossings.Count);
            _game.Reset();
            Assert.IsFalse(_game.Completed);
            Assert.IsFalse(_game.CanUndo);
            Assert.IsNull(_game.SelectedOver);
        }

        [Test]
        public void RecipeCanBeTiedByAnsweringAtEachCrossing()
        {
            _game.Grab(_game.End);
            foreach (var step in _knot.TraceSteps)
            {
                foreach (var point in step.points)
                {
                    _game.Move(point);
                    if (!_game.Waiting) continue;
                    bool expected = _knot.crossings[_game.Crossings.Count].isOver;
                    _game.Release();
                    _game.Choose(!expected);
                    Assert.IsTrue(_game.HasError);
                    _game.Choose(expected);
                    Assert.IsTrue(_game.Grab(_game.End));
                    _game.Move(point);
                }
            }
            Assert.IsTrue(_game.Completed, _game.Message);
        }

        [Test]
        public void WrongBranchStopsAndUndoRestoresPreviousCrossing()
        {
            Loop();
            _game.Choose(true);
            var first = _game.End;
            _game.Grab(first);
            _game.Move(new Vector2(1, -1));
            _game.Move(new Vector2(1, 1));
            Assert.IsTrue(_game.HasError);
            Assert.IsFalse(_game.Waiting);
            Assert.AreEqual(1, _game.Crossings.Count);
            _game.Undo();
            Assert.AreEqual(first, _game.End);
            Assert.IsFalse(_game.HasError);
            Assert.AreEqual(1, _game.Crossings.Count);
        }

        [Test]
        public void OneFastMoveCannotSkipTheEntryOrReuseTheChoice()
        {
            Loop();
            _game.Choose(true);
            _game.Grab(_game.End);
            _game.Move(new Vector2(-1, -1));
            _game.Move(new Vector2(-4, -1));
            _game.Choose(false);
            _game.Move(new Vector2(-4, 1));
            Assert.AreEqual(2, _game.Crossings.Count);
            _game.Choose(true);
            _game.Move(new Vector2(4, 1));
            Assert.AreEqual(3, _game.Crossings.Count);
            Assert.IsTrue(_game.Waiting, _game.Message);
            Assert.IsNull(_game.SelectedOver);
            _game.Choose(false);
            _game.Grab(_game.End);
            _game.Move(new Vector2(4, 1));
            _game.Release();
            Assert.IsTrue(_game.Completed);
        }
    }
}
