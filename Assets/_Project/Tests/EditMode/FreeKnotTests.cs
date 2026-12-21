using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    public class FreeKnotTests
    {
        private static KnotDefinition Load(string name) =>
            AssetDatabase.LoadAssetAtPath<KnotDefinition>("Assets/_Project/Data/Knots/" + name + ".asset");

        private static void Draw(FreeKnotSession game, Vector2 target, bool automatic)
        {
            game.Move(target);
            Assert.IsFalse(game.HasError, game.Message + " после " + game.Crossings.Count + " у " + target);
            if (!game.Waiting) return;
            Assert.IsFalse(automatic, "Автовыбор не должен останавливаться");
            int count = game.Crossings.Count;
            bool correct = game.ExpectedOver;
            game.Choose(!correct);
            Assert.IsTrue(game.HasError);
            Assert.AreEqual(count, game.Crossings.Count);
            game.Choose(correct);
            Assert.IsFalse(game.HasError);
            Assert.IsTrue(game.Grab(game.End));
            game.Move(target);
        }

        [TestCase("TwoHalfHitches", 11)]
        [TestCase("Bowline", 7)]
        [TestCase("CounterFigureEight", 4)]
        [TestCase("SquareKnot", 6)]
        [TestCase("SheetBend", 7)]
        [TestCase("DoubleSheetBend", 11)]
        [TestCase("Grapevine", 28)]
        [TestCase("CloveHitch", 7)]
        [TestCase("FigureEightFollowThroughTrace", 18)]
        [TestCase("FigureEightBight", 4)]
        [TestCase("FigureNine", 5)]
        [TestCase("ReefKnotSingleEnd", 8)]
        [TestCase("BunnyEars", 7)]
        [TestCase("AlpineButterfly", 9)]
        [TestCase("CloveLoops", 4)]
        [TestCase("Prusik", 14)]
        [TestCase("Klemheist", 24)]
        [TestCase("TautLine", 10)]
        [TestCase("CowHitch", 6)]
        public void CanTieWithBothSettingsAndRenderEveryCrossing(string name, int count)
        {
            var knot = Load(name);
            foreach (bool auto in new[] { false, true })
            {
                var game = new FreeKnotSession(knot);
                game.SetAutomatic(auto);
                var root = new GameObject("Test", typeof(RectTransform));
                try
                {
                    var view = new FreeKnotView(root.transform, (RectTransform)root.transform, game,
                        new KnotVisualSettings(), AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/LineUnlit.mat"),
                        null, 1, new KnotLayout(knot));
                    view.ShowGuide = !auto;
                    view.Render(100);
                    Assert.IsTrue(game.Grab(game.End));
                    foreach (var item in knot.steps)
                    {
                        if (!(item is TraceStep step)) break;
                        if (!game.Holding && !game.Completed)
                        {
                            Assert.AreEqual(step.strandId, game.ActiveStrand.id);
                            Assert.IsTrue(game.Grab(game.End));
                        }
                        foreach (var point in step.points)
                        {
                            if (game.Completed || game.Return != null || step.strandId != game.ActiveStrand.id) break;
                            int before = game.Crossings.Count;
                            Draw(game, point, auto);
                            if (game.Crossings.Count != before || !game.Holding) view.Render(100);
                        }
                    }
                    // При вязке по короткому учебному образцу можно отпустить конец раньше цели.
                    if (name == "BunnyEars" || name == "FigureEightFollowThroughTrace")
                    {
                        Assert.IsTrue(game.CanFinishOnRelease);
                        game.Release();
                    }
                    Assert.AreEqual(count, game.Crossings.Count, game.Message);
                    for (int i = 0; i < count; i++)
                        Assert.AreEqual(knot.crossings[i].isOver, game.Crossings[i].Over);
                    if (name == "CounterFigureEight")
                    {
                        Assert.IsNotNull(game.Return);
                        Assert.IsFalse(game.Holding || game.Completed);
                        Assert.IsTrue(game.Grab(game.End));
                        var route = game.Return.Lane;
                        for (int i = 1; i < route.Count; i++)
                        {
                            int before = game.Crossings.Count;
                            Draw(game, route[i], auto);
                            if (game.Crossings.Count != before) view.Render(100);
                        }
                        Assert.AreEqual(7, game.Crossings.Count - count);
                        for (int i = 0; i < 7; i++)
                            Assert.AreEqual(i % 2 == 1, game.Crossings[count + i].Over, $"Встречный проход {i + 1}");
                    }
                    Assert.IsTrue(game.Completed, game.Message);
                    if (game.Return == null)
                    {
                        var endPoints = knot.Trace(knot.steps.Count - 1).points;
                        var reach = Vector2.Distance(knot.crossings[count - 1].position, endPoints[endPoints.Count - 1]);
                        float drawn = Vector2.Distance(game.End, game.Crossings[count - 1].Position);
                        Assert.GreaterOrEqual(drawn, .8f * reach, name);
                    }
                    else
                    {
                        var passes = game.Return.Passes;
                        Assert.Greater(game.Return.Lane.Length - passes[passes.Count - 1].distance, 1.5f);
                    }
                    view.Render(100);
                    Assert.IsFalse(root.transform.Find("FreeActions").gameObject.activeSelf);
                    game.Reset();
                    view.Render(100);
                    Assert.AreEqual(0, game.Crossings.Count);
                    Assert.IsNull(game.Return);
                    Assert.AreEqual(auto, game.Automatic);
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        [TestCase("FigureEightFollowThroughTrace", 1.8f)]
        [TestCase("CloveLoops", 1.2f)]
        [TestCase("CowHitch", 1.2f)]
        [TestCase("Prusik", 1.2f)]
        [TestCase("TautLine", 1.2f)]
        [TestCase("Klemheist", 1.2f)]
        [TestCase("BunnyEars", 1.1f)]
        public void ShortTipsCanBePulledPastTheTrainingEndpoint(string name, float minimum)
        {
            var knot = Load(name);
            var layout = new KnotLayout(knot);
            var game = new FreeKnotSession(knot, 1, layout);
            var guide = new FreeGuidePath(game, layout);
            game.SetAutomatic(true);
            game.Grab(game.End);
            for (int i = 0; i < 1500 && !game.Completed; i++)
            {
                game.Move(guide.Current().PointAt(.16f));
                Assert.IsFalse(game.HasError, game.Message);
            }
            Assert.IsTrue(game.Completed, game.Message);
            Assert.Greater(Vector2.Distance(game.End, game.Crossings[game.PrimaryCount - 1].Position), minimum);
        }

        [TestCase("Bowline")]
        [TestCase("CloveLoops")]
        [TestCase("CounterFigureEight")]
        [TestCase("FigureEightBight")]
        [TestCase("FigureNine")]
        [TestCase("BunnyEars")]
        public void MirroredGuideLeadsToCompletion(string name)
        {
            var knot = Load(name);
            var layout = new KnotLayout(knot);
            var game = new FreeKnotSession(knot, 1, layout);
            var guide = new FreeGuidePath(game, layout);
            game.SetAutomatic(true);
            game.Grab(game.End);
            foreach (var p in knot.Trace(0).points)
            {
                game.Move(new Vector2(p.x, -p.y));
                if (game.Crossings.Count > 0) break;
            }
            Assert.AreEqual(1, game.Crossings.Count);
            for (int i = 0; i < 1500 && !game.Completed; i++)
            {
                if (name == "BunnyEars" && game.Crossings.Count == 7)
                    StringAssert.Contains("вверх", game.Message);
                if (!game.Holding) game.Grab(game.End);
                game.Move(guide.Current().PointAt(game.ReturnDistance + .16f));
                Assert.IsFalse(game.HasError, game.Message);
            }
            Assert.IsTrue(game.Completed, game.Message);
        }

        [TestCase("Bowline")]
        [TestCase("CounterFigureEight")]
        [TestCase("FigureEightBight")]
        [TestCase("FigureNine")]
        [TestCase("BunnyEars")]
        public void FreeStrandsAcceptDifferentHeightsAndReflection(string name)
        {
            var knot = Load(name);
            foreach (float height in new[] { .7f, 1.55f, -1f })
            {
                var game = new FreeKnotSession(knot);
                game.SetAutomatic(true);
                Assert.IsTrue(game.Grab(game.End));
                foreach (var step in knot.TraceSteps)
                {
                    if (game.Return != null) break;
                    foreach (var p in step.points)
                    {
                        game.Move(new Vector2(p.x, p.y * height));
                        if (game.Return != null) break;
                    }
                }
                game.Release();
                Assert.IsTrue(game.Completed || game.Return != null,
                    $"{name}, высота {height}, проход {game.Crossings.Count}: {game.Message}");
                if (game.Return == null) continue;
                game.Grab(game.End);
                var lane = game.Return.Lane;
                for (int i = 1; i < lane.Count; i++) game.Move(lane[i]);
                Assert.IsTrue(game.Completed, game.Message);
            }
        }

        [TestCase("Bowline")]
        [TestCase("FigureNine")]
        [TestCase("FigureEightBight")]
        [TestCase("BunnyEars")]
        [TestCase("CounterFigureEight")]
        [TestCase("FigureEightFollowThroughTrace")]
        public void CollapsedOpeningLoopCanBeUndone(string name)
        {
            var game = new FreeKnotSession(Load(name));
            game.SetAutomatic(true);
            var start = game.End;
            game.Grab(start);
            foreach (var point in new[] { new Vector2(6,0), new Vector2(6,.25f),
                new Vector2(1,.25f), new Vector2(1,-1) })
                game.Move(start + point);
            Assert.IsTrue(game.GeometryError, game.Message);
            Assert.AreEqual(0, game.Crossings.Count);
            game.Undo();
            Assert.IsFalse(game.HasError || game.GeometryError);
            Assert.IsTrue(game.Grab(start));
        }

        [TestCase("TwoHalfHitches")]
        [TestCase("CloveHitch")]
        [TestCase("SquareKnot")]
        [TestCase("ReefKnotSingleEnd")]
        public void RejectsExtremeDetourBeforeCrossingFixedBranch(string name)
        {
            var knot = Load(name);
            var game = new FreeKnotSession(knot);
            var start = game.End;
            game.Grab(start);
            game.Move(start + new Vector2(.1f, 7));
            game.Move(start + new Vector2(.3f, .05f));
            foreach (var p in knot.Trace(0).points)
                if (p.x > start.x + .32f) game.Move(p);
            Assert.IsTrue(game.GeometryError, game.Message);
            Assert.IsFalse(game.Waiting);
            game.Undo();
            Assert.IsFalse(game.GeometryError);
        }

        [Test]
        public void GrapevineChangesEndsWithoutAimingAtTemplateTail()
        {
            var knot = Load("Grapevine");
            var game = new FreeKnotSession(knot);
            game.SetAutomatic(true);
            game.Grab(game.End);
            foreach (var step in knot.TraceSteps)
                foreach (var point in step.points)
                {
                    if (game.Changing) break;
                    game.Move(point);
                }
            Assert.IsTrue(game.Changing);
            game.Move(game.End + new Vector2(1.7f, -0.5f));
            Assert.IsTrue(game.Changing);
            game.Release();
            Assert.AreEqual("B", game.ActiveStrand.id);
            Assert.IsFalse(game.Holding);
        }

        [Test]
        public void AlpineLoopMustExtendBeyondUpperWindow()
        {
            var knot = Load("AlpineButterfly");
            var game = new FreeKnotSession(knot);
            game.SetAutomatic(true);
            foreach (TraceStep step in knot.steps)
            {
                if (!game.Holding) game.Grab(game.End);
                foreach (var point in step.points)
                {
                    if (step.strandId != game.ActiveStrand.id) break;
                    game.Move(point);
                }
            }
            Assert.IsTrue(game.Completed);
            Assert.Greater(game.End.y, knot.strands[2].startPath[knot.strands[2].startPath.Count - 1].y);
        }

        [TestCase("Grapevine", "B")]
        [TestCase("AlpineButterfly", "W")]
        public void UndoAcrossStrandChangeRestoresDrawing(string name, string next)
        {
            var knot = Load(name);
            var game = new FreeKnotSession(knot);
            game.SetAutomatic(true);
            game.Grab(game.End);
            foreach (var step in knot.TraceSteps)
                foreach (var point in step.points) game.Move(point);
            Assert.AreEqual(next, game.ActiveStrand.id);
            Assert.IsFalse(game.Holding || game.Completed);
            int before = game.Crossings.Count;
            var start = game.End;
            Assert.IsTrue(game.Grab(start));
            game.Move(start + Vector2.left * 0.1f);
            game.Undo();
            Assert.AreEqual(start, game.End);
            game.Undo();
            Assert.AreEqual(knot.PrimaryStrand.id, game.ActiveStrand.id);
            Assert.AreEqual(before, game.Crossings.Count);
            Assert.IsTrue(game.Grab(game.End));
            game.Move(new KnotLayout(knot).Rope.End);
            Assert.AreEqual(next, game.ActiveStrand.id);
        }

        [TestCase("TwoHalfHitches")]
        [TestCase("Bowline")]
        [TestCase("SquareKnot")]
        [TestCase("SheetBend")]
        public void FreeDrawingAcceptsVariationAndUndoRestoresFirstQuestion(string name)
        {
            var knot = Load(name);
            var game = new FreeKnotSession(knot);
            Assert.IsTrue(game.Grab(game.End));
            var start = game.End;
            foreach (var point in knot.Trace(0).points)
            {
                game.Move(start + (point - start) * 1.07f);
                if (game.Waiting) break;
            }
            Assert.IsTrue(game.Waiting, game.Message);
            game.Choose(knot.crossings[0].isOver);
            game.Undo();
            Assert.IsTrue(game.Waiting);
            game.Undo();
            Assert.AreEqual(start, game.End);
        }

        [TestCase("TwoHalfHitches", -3f, -1f, -3f, 1f)]
        [TestCase("SquareKnot", -4.5f, -3f, 0f, 0f)]
        [TestCase("SheetBend", 4f, -2f, -1f, 0f)]
        public void EnteringViaWrongBranchFailsEvenWithAutomaticLayers(string name, float x, float y, float x2, float y2)
        {
            var game = new FreeKnotSession(Load(name));
            game.SetAutomatic(true);
            game.Grab(game.End);
            game.Move(new Vector2(x, y));
            game.Move(new Vector2(x2, y2));
            Assert.IsTrue(game.HasError, game.Message);
            Assert.AreEqual(0, game.Crossings.Count);
        }

        [Test]
        public void SheetBendFinishesWhenPulledUpThroughLastBranch()
        {
            var knot = Load("SheetBend");
            var game = new FreeKnotSession(knot);
            game.SetAutomatic(true);
            game.Grab(game.End);
            foreach (var step in knot.TraceSteps)
                foreach (var point in step.points)
                {
                    if (!game.CanChoose) break;
                    game.Move(point);
                }

            Assert.AreEqual(7, game.Crossings.Count);
            Assert.IsFalse(game.Completed);
            game.Move(game.End + Vector2.up * 1.3f);
            Assert.IsFalse(game.Completed);
            game.Release();
            Assert.IsTrue(game.Completed, game.Message);
        }

        [Test]
        public void CounterReturnUsesDrawnLoopAndUndoCanGoBackToFirstStrand()
        {
            var game = new FreeKnotSession(Load("CounterFigureEight"));
            game.SetAutomatic(true);
            game.Grab(game.End);
            foreach (var corner in new[] { new Vector2(3, 0), new Vector2(3, 2), new Vector2(-1, 2),
                new Vector2(-1, -1), new Vector2(-4, -1), new Vector2(-4, 1), new Vector2(1, 1),
                new Vector2(1, -1), new Vector2(3, -1) }) game.Move(corner);
            Assert.IsNull(game.Return);
            game.Release();
            Assert.IsNotNull(game.Return);
            var start = game.End;
            Assert.AreEqual(start, game.Return.Lane.Start);
            Assert.Less(Vector2.Distance(start, game.Points[game.Points.Count - 1]), 0.4f);
            Assert.IsFalse(game.Grab(new Vector2(-5, 0)));
            game.Grab(start);
            game.Move(start + Vector2.down * 2);
            Assert.IsTrue(game.HasError);
            game.Undo();
            Assert.AreEqual(start, game.End);
            game.Undo();
            Assert.IsNull(game.Return);
            Assert.AreEqual(4, game.Crossings.Count);
            Assert.IsTrue(game.Grab(game.End));
        }
    }
}
