using System.Linq;
using CaveGame.Cards;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    public class CaveChapterTests
    {
        [Test]
        public void TrailSkipsCaptionAndStarsButLeavesSideDots()
        {
            var stop = new Vector2(1014, 377);
            Assert.IsFalse(CampMark.AllowsDot(stop, stop + new Vector2(-60, 97)));
            Assert.IsFalse(CampMark.AllowsDot(stop, stop + new Vector2(35, -85)));
            Assert.IsTrue(CampMark.AllowsDot(stop, stop + new Vector2(115, 10)));
        }

        [Test]
        public void CaveRequiresBothPreviousFinalsAndKeepsSeparateSaves()
        {
            var camp = new CampProgress(0x90999);
            var river = new CampProgress(0x1111, HikeChapter.River);
            Assert.AreSame(HikeChapter.River, HikeChapter.Unlocked(camp, river));
            while (!river.Finished)
            {
                Assert.AreSame(HikeChapter.River, HikeChapter.Unlocked(camp, river));
                Assert.IsTrue(river.Answer(river.Question));
            }
            Assert.AreSame(HikeChapter.Camp, HikeChapter.Unlocked(new CampProgress(), river));
            Assert.AreSame(HikeChapter.Cave, HikeChapter.Unlocked(camp, river));
            Assert.AreSame(HikeChapter.Cave, HikeChapter.River.Next);
            Assert.AreSame(HikeChapter.River, HikeChapter.Cave.Previous);
            Assert.AreSame(HikeChapter.Vertical, HikeChapter.Cave.Next);
            Assert.AreEqual("CaveGame.BaseCamp.v1", HikeChapter.Camp.SaveKey);
            Assert.AreEqual("CaveGame.RiverCrossing.v1", HikeChapter.River.SaveKey);
            Assert.AreEqual(HikeChapter.All.Count, HikeChapter.All.Select(c => c.SaveKey).Distinct().Count());
        }

        [Test]
        public void VerticalHallRequiresAllPreviousFinals()
        {
            var camp = new CampProgress(0x90999);
            var river = new CampProgress(0x9999, HikeChapter.River);
            var cave = new CampProgress(0x1111, HikeChapter.Cave);
            Assert.AreSame(HikeChapter.Cave, HikeChapter.Vertical.Previous);
            Assert.AreEqual("CaveGame.CaveEntrance.v1", cave.Chapter.SaveKey);
            while (!cave.Finished)
            {
                Assert.AreSame(HikeChapter.Cave, HikeChapter.Unlocked(camp, river, cave));
                Assert.IsTrue(cave.Answer(cave.Question));
            }
            Assert.AreSame(HikeChapter.River, HikeChapter.Unlocked(camp, null, cave));
            Assert.AreSame(HikeChapter.Vertical, HikeChapter.Unlocked(camp, river, cave));
            CollectionAssert.AreEqual(new[] { "clove-loops", "clove-hitch", "prusik", "klemheist" },
                HikeChapter.Vertical.Lessons.Select(l => l.Id));
        }

        [Test]
        public void LakeOpensAfterVerticalFinalAndCompletesTheCatalog()
        {
            var history = new[] { new CampProgress(0x90999), new CampProgress(0x9999, HikeChapter.River),
                new CampProgress(0x9999, HikeChapter.Cave), new CampProgress(0x1111, HikeChapter.Vertical) };
            var hall = history[3];
            for (int i = 0; i < 4; i++)
            {
                Assert.AreSame(HikeChapter.Vertical, HikeChapter.Unlocked(history));
                Assert.IsTrue(hall.Answer(hall.Question));
            }
            Assert.AreSame(HikeChapter.Lake, HikeChapter.Unlocked(history));
            Assert.AreSame(HikeChapter.Lake, HikeChapter.Vertical.Next);
            Assert.AreSame(HikeChapter.Vertical, HikeChapter.Lake.Previous);
            CollectionAssert.AreEqual(new[] { "counter-figure-eight", "grapevine", "figure-nine" },
                HikeChapter.Lake.Lessons.Select(l => l.Id));
            var cards = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            CollectionAssert.AreEquivalent(cards.entries.Where(c => c.IsPlayable).Select(c => c.knotId),
                HikeChapter.All.SelectMany(c => c.Lessons).Select(l => l.Id));
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void CaveChaptersHavePlayableKnotsAndRestoreEveryQuizStep(int number)
        {
            var chapter = HikeChapter.All.Single(c => c.Number == number);
            var cards = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(KnotCatalogBuilder.AssetPath);
            Assert.NotNull(Resources.Load<Texture2D>(chapter.Background));
            int count = chapter.Lessons.Count;
            var progress = new CampProgress(0, chapter);
            for (int i = 0; i < chapter.Lessons.Count; i++)
            {
                var lesson = chapter.Lessons[i];
                var card = cards.entries.Single(c => c.knotId == lesson.Id);
                Assert.IsTrue(card.IsPlayable);
                Assert.NotNull(card.image);
                Assert.Contains(card.knot, catalog.Available(KnotMode.Training).ToList());
                Assert.Contains(card.knot, catalog.Available(KnotMode.SelfCheck).ToList());
                try
                {
                    KnotSelection.SelectCamp(card, KnotMode.Training, chapter);
                    Assert.AreSame(chapter, KnotSelection.Chapter);
                    Assert.AreEqual(i, KnotSelection.CampLesson);
                }
                finally { KnotSelection.Reset(); }
                Assert.IsTrue(progress.Unlocked(i));
                Assert.IsFalse(progress.Unlocked(i + 1));
                progress.Complete(i, KnotMode.Training);
                progress = new CampProgress(progress.Data, chapter);
            }
            for (int i = 0; i < count; i++)
            {
                int answer = progress.Question;
                Assert.IsFalse(progress.Answer((answer + 1) % count));
                Assert.IsTrue(progress.Answer(answer));
                progress = new CampProgress(progress.Data, chapter);
                Assert.AreEqual(i + 1, progress.Solved);
            }
            Assert.IsTrue(progress.Finished);
            Assert.AreEqual(count, progress.TotalStars);
            for (int i = 0; i < count; i++) progress.Complete(i, KnotMode.SelfCheck, true, false);
            Assert.AreEqual(count * 3, new CampProgress(progress.Data, chapter).TotalStars);
        }
    }
}
