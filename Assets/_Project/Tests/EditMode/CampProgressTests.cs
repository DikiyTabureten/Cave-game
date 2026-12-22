using System.Linq;
using CaveGame.Cards;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;

namespace CaveGame.Tests
{
    public class CampProgressTests
    {
        [Test]
        public void ResetClearsEveryChapterAndIntroButKeepsTrainingSettings()
        {
            var saved = HikeChapter.All.ToDictionary(c => c.SaveKey, c => 1);
            saved["CaveGame.EchoIntro.v1"] = 1;
            saved["CaveGame.FreeFigureEight.ShowGuide"] = 1;
            saved["CaveGame.FreeFigureEight.AutoLayer"] = 1;
            saved["Other"] = 7;

            HikeProgress.ResetSave(key => saved.Remove(key));

            CollectionAssert.AreEquivalent(new[] { "CaveGame.FreeFigureEight.ShowGuide",
                "CaveGame.FreeFigureEight.AutoLayer", "Other" }, saved.Keys);
            var map = new HikeProgress(c => new CampProgress(saved.TryGetValue(c.SaveKey, out int data) ? data : 0, c));
            Assert.AreSame(HikeChapter.Camp, map.Current);
            Assert.AreEqual(0, map.Knots);
            Assert.AreEqual(0, map.Stars);
            Assert.True(EchoIntro.ShouldStart(new CampProgress(), saved.ContainsKey("CaveGame.EchoIntro.v1")));
        }

        [Test]
        public void FourDistinctLessonsHavePlayableCardsAndBothModes()
        {
            var cards = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(KnotCatalogBuilder.AssetPath);
            Assert.AreEqual(4, CampProgress.Lessons.Select(l => l.Id).Distinct().Count());
            foreach (var lesson in CampProgress.Lessons)
            {
                var card = cards.entries.Single(c => c.knotId == lesson.Id);
                Assert.IsTrue(card.IsPlayable);
                Assert.Contains(card.knot, catalog.AvailableKnots);
                Assert.IsTrue(catalog.IsFree(KnotMode.SelfCheck, card.knot));
            }
        }

        [Test]
        public void OnlyGuidedCompletionOpensTheNextLesson()
        {
            var p = new CampProgress();
            Assert.AreEqual(0, p.Next);
            Assert.IsFalse(p.Unlocked(1));
            p.Complete(1, KnotMode.Training);
            p.Complete(0, KnotMode.SelfCheck, true);
            Assert.AreEqual(0, p.TotalStars);
            Assert.IsFalse(p.Answer(2));
            p.Complete(0, KnotMode.Training);
            p.Complete(0, KnotMode.Training);
            var saved = new CampProgress(p.Data);
            Assert.AreEqual(1, saved.Next);
            Assert.IsTrue(saved.Unlocked(1));
            Assert.AreEqual(1, saved.TotalStars);
        }

        [Test]
        public void AssistanceAndReplayNeverOverwriteBestResult()
        {
            var p = new CampProgress();
            p.Complete(0, KnotMode.Training);
            p.Complete(0, KnotMode.SelfCheck, false);
            Assert.AreEqual(1, p.Stars(0));
            p.Complete(0, KnotMode.SelfCheck, true, true);
            Assert.AreEqual(2, p.Stars(0));
            Assert.IsFalse(p.Independent(0));
            p.Complete(0, KnotMode.SelfCheck, true, false);
            p.Complete(0, KnotMode.Training);
            p.Complete(0, KnotMode.SelfCheck, false);
            Assert.IsTrue(p.Independent(0));
            Assert.AreEqual(2, p.Stars(0));
        }

        [Test]
        public void LegacySaveKeepsTentStarsAndSkipsRemovedLesson()
        {
            Assert.AreEqual("taut-line", CampProgress.Lessons[3].Id);
            var partial = new CampProgress(0x07111);
            Assert.AreEqual(3, partial.Next);
            Assert.AreEqual(0, partial.Stars(3));
            var saved = new CampProgress(0x31111);
            Assert.AreEqual(2, saved.Stars(3));
            Assert.AreEqual(4, saved.Next);
            Assert.AreEqual(12, new CampProgress(0xFFFFF).TotalStars);
            Assert.AreEqual(3, new CampProgress(0x91919).Solved);
        }

        [Test]
        public void StormResumesAfterEachAnswerAndAllowsLaterMastery()
        {
            var p = new CampProgress();
            for (int i = 0; i < 4; i++) p.Complete(i, KnotMode.Training);
            Assert.AreEqual(4, p.Next);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsFalse(p.Answer((p.Question + 1) % 4));
                Assert.AreEqual(i, p.Solved);
                Assert.IsTrue(p.Answer(p.Question));
                p = new CampProgress(p.Data);
            }
            Assert.IsTrue(p.Finished);
            Assert.IsFalse(p.Answer(0));
            Assert.AreEqual(4, p.TotalStars);
            for (int i = 0; i < 4; i++) p.Complete(i, KnotMode.SelfCheck, true, false);
            Assert.AreEqual(12, new CampProgress(p.Data).TotalStars);
        }

        [Test]
        public void NormalSelectionAndPlayResetLeaveTheTrip()
        {
            var cards = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            var first = cards.entries.Single(c => c.knotId == CampProgress.Lessons[0].Id);
            try
            {
                KnotSelection.SelectCamp(first, KnotMode.Training);
                Assert.AreEqual(0, KnotSelection.CampLesson);
                Assert.IsFalse(KnotSelection.Navigator.HasNext);
                KnotSelection.Select(new[] { first.knot }, 0, KnotMode.SelfCheck);
                Assert.IsNull(KnotSelection.CampLesson);
                KnotSelection.SelectCamp(first, KnotMode.SelfCheck);
                Assert.AreEqual(KnotMode.SelfCheck, KnotSelection.Mode);
            }
            finally { KnotSelection.Reset(); }
            Assert.IsNull(KnotSelection.CampLesson);
        }

        [Test]
        public void MapMarkersHaveACanvasRenderer()
        {
            var dot = new UnityEngine.GameObject("Mark", typeof(UnityEngine.RectTransform), typeof(CampMark));
            try { Assert.NotNull(dot.GetComponent<UnityEngine.CanvasRenderer>()); }
            finally { UnityEngine.Object.DestroyImmediate(dot); }
        }

        [Test]
        public void InvalidSaveCannotUnlockLaterLessons()
        {
            Assert.AreEqual(0, new CampProgress(-1).TotalStars);
            Assert.AreEqual(0, new CampProgress(1 << 8).TotalStars);
        }
    }
}
