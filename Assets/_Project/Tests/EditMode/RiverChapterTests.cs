using System.Linq;
using CaveGame.Cards;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    public class RiverChapterTests
    {
        private static KnotCardCatalog Cards =>
            AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);

        [Test]
        public void RiverOpensAfterTheCampQuizEvenWithOneStarPerKnot()
        {
            var camp = new CampProgress();
            foreach (var lesson in CampProgress.Lessons) camp.Complete(camp.Next, KnotMode.Training);
            Assert.AreSame(HikeChapter.Camp, HikeChapter.Unlocked(camp));
            while (!camp.Finished)
            {
                Assert.AreSame(HikeChapter.Camp, HikeChapter.Unlocked(camp));
                Assert.IsTrue(camp.Answer(camp.Question));
            }
            Assert.AreSame(HikeChapter.River, HikeChapter.Unlocked(new CampProgress(camp.Data)));
            Assert.AreNotEqual(HikeChapter.Camp.SaveKey, HikeChapter.River.SaveKey);
        }

        [Test]
        public void RiverHasFourNewPlayableLessonsAndItsOwnMap()
        {
            var river = HikeChapter.River;
            Assert.IsNotNull(Resources.Load<Texture2D>(river.Background));
            Assert.AreNotEqual(HikeChapter.Camp.Background, river.Background);
            var ids = river.Lessons.Select(l => l.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "two-half-hitches", "bowline", "sheet-bend", "double-sheet-bend" }, ids);
            CollectionAssert.IsEmpty(ids.Intersect(CampProgress.Lessons.Select(l => l.Id)));
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(KnotCatalogBuilder.AssetPath);
            foreach (var lesson in river.Lessons)
            {
                var card = Cards.entries.Single(c => c.knotId == lesson.Id);
                Assert.IsTrue(card.IsPlayable);
                Assert.Contains(card.knot, catalog.Available(KnotMode.Training).ToList());
                Assert.Contains(card.knot, catalog.Available(KnotMode.SelfCheck).ToList());
                Assert.IsNotEmpty(lesson.Task);
                Assert.IsNotEmpty(lesson.Question);
                Assert.IsNotEmpty(lesson.Feedback);
            }
        }

        [Test]
        public void RiverResumesLessonsAndQuizWithoutBorrowingCampStars()
        {
            var river = HikeChapter.River;
            var p = new CampProgress(0, river);
            p.Complete(2, KnotMode.Training);
            Assert.Zero(p.TotalStars);
            Assert.AreEqual(-1, p.Question);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(i, p.Next);
                p.Complete(i, KnotMode.Training);
                p.Complete(i, KnotMode.SelfCheck, true, false);
                p = new CampProgress(p.Data, river);
                Assert.AreEqual(2, p.Stars(i));
            }
            for (int i = 0; i < 4; i++)
            {
                int answer = p.Question;
                Assert.IsFalse(p.Answer((answer + 1) % 4));
                Assert.AreEqual(answer, p.Question);
                Assert.IsTrue(p.Answer(answer));
                p = new CampProgress(p.Data, river);
                Assert.AreEqual(i + 1, p.Solved);
                Assert.AreEqual(3, p.Stars(answer));
            }
            Assert.IsTrue(p.Finished);
            Assert.AreEqual(12, p.TotalStars);
            Assert.AreEqual(0xFFFF, p.Data);
            Assert.IsFalse(new CampProgress(p.Data).Finished);
        }

        [Test]
        public void SceneSelectionCarriesTheChapterOnlyDuringTheHike()
        {
            var card = Cards.entries.Single(c => c.knotId == "bowline");
            try
            {
                KnotSelection.SelectCamp(card, KnotMode.SelfCheck, HikeChapter.River);
                Assert.AreSame(HikeChapter.River, KnotSelection.Chapter);
                Assert.AreEqual(1, KnotSelection.CampLesson);
                KnotSelection.Select(new[] { card.knot }, 0);
                Assert.IsNull(KnotSelection.Chapter);
                Assert.IsNull(KnotSelection.CampLesson);
            }
            finally { KnotSelection.Reset(); }
        }
    }
}
