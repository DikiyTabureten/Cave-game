using NUnit.Framework;
using UnityEditor;

namespace CaveGame.Tests
{
    public class EchoPracticeTests
    {
        private KnotDefinition _knot;
        private FreeKnotSession _game;
        private EchoPractice _lesson;

        [SetUp]
        public void SetUp()
        {
            _knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/FigureEight.asset");
            _game = new FreeKnotSession(_knot, checkAtEnd: true);
            _lesson = new EchoPractice(_game, (TraceStep)_knot.steps[0]);
        }

        [Test]
        public void DemonstrationWaitsForManualChoiceAndUndoRestoresSameCrossing()
        {
            _lesson.Tick(.5f);
            Assert.True(_game.Holding);
            _lesson.Tick(3);
            Assert.True(_game.Waiting);
            var position = _game.End;
            _lesson.Act(EchoPractice.Action.Under);
            Assert.True(_game.Waiting);
            _lesson.Act(EchoPractice.Action.Over);
            Assert.True(_game.Crossings[0].Over);
            _lesson.Act(EchoPractice.Action.Undo);
            Assert.True(_game.Waiting);
            Assert.AreEqual(position, _game.End);
            _lesson.Act(EchoPractice.Action.Under);
            Assert.False(_game.Crossings[0].Over);
            Assert.True(_lesson.Locked);
            _lesson.Continue();
            Assert.False(_lesson.Locked);
            Assert.True(_game.Grab(_game.End));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SkipClearsDemoAndReleasesControls(int stage)
        {
            var start = _game.End;
            _lesson.Tick(stage == 0 ? .4f : 3);
            if (stage >= 2) _lesson.Act(EchoPractice.Action.Over);
            if (stage >= 3) _lesson.Act(EchoPractice.Action.Undo);
            if (stage >= 4) _lesson.Act(EchoPractice.Action.Under);
            _lesson.Skip();
            Assert.False(_lesson.Locked || _game.Waiting || _game.CanUndo || _game.Automatic);
            Assert.AreEqual(start, _game.End);
            Assert.True(_game.Grab(start));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GuidedStartCanFinishWithFourManualLayersAndOnlyTwoStars(bool correctMistake)
        {
            _lesson.Tick(3);
            _lesson.Act(EchoPractice.Action.Over);
            _lesson.Act(EchoPractice.Action.Undo);
            _lesson.Act(EchoPractice.Action.Under);
            _lesson.Continue();
            Assert.False(_game.IsWrong(0));
            Assert.True(_game.ExpectedOver);
            int skip = _lesson.PointsShown;
            foreach (TraceStep step in _knot.steps)
            {
                foreach (var point in step.points)
                {
                    if (_game.Completed || _game.Failed) break;
                    if (skip-- > 0) continue;
                    if (!_game.Holding) Assert.True(_game.Grab(_game.End));
                    _game.Move(point);
                    if (_game.Waiting)
                    {
                        bool wrong = correctMistake && _game.Crossings.Count == 2;
                        _game.Choose(wrong ^ _game.ExpectedOver);
                    }
                    Assert.False(_game.HasError, _game.Message);
                }
            }
            _game.Release();
            if (correctMistake)
            {
                Assert.True(_game.Failed);
                _game.BeginReview();
                Assert.AreEqual(2, _game.Focus);
                _game.Choose(false);
            }
            Assert.True(_game.Completed, _game.Message);
            Assert.AreEqual(4, _game.ManualCount);
            var progress = new CampProgress(1);
            progress.Complete(0, KnotMode.SelfCheck, true, true);
            Assert.AreEqual(2, progress.Stars(0));
            Assert.False(progress.Independent(0));
        }
    }
}
