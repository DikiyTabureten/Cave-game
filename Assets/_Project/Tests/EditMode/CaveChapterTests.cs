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
            Assert.IsNull(HikeChapter.Cave.Next);
            Assert.AreEqual("CaveGame.BaseCamp.v1", HikeChapter.Camp.SaveKey);
            Assert.AreEqual("CaveGame.RiverCrossing.v1", HikeChapter.River.SaveKey);
            Assert.AreEqual(3, HikeChapter.All.Select(c => c.SaveKey).Distinct().Count());
        }

        [Test]
        public void CaveHasNewPlayableKnotsAndRestoresEveryQuizStep()
        {
            var chapter = HikeChapter.Cave;
            var cards = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(KnotCatalogBuilder.AssetPath);
            Assert.NotNull(Resources.Load<Texture2D>(chapter.Background));
            Assert.AreEqual(12, HikeChapter.All.SelectMany(c => c.Lessons).Select(l => l.Id).Distinct().Count());
            var progress = new CampProgress(0, chapter);
            for (int i = 0; i < chapter.Lessons.Count; i++)
            {
                var lesson = chapter.Lessons[i];
                var card = cards.entries.Single(c => c.knotId == lesson.Id);
                Assert.IsTrue(card.IsPlayable);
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
            for (int i = 0; i < 4; i++)
            {
                int answer = progress.Question;
                Assert.IsFalse(progress.Answer((answer + 1) % 4));
                Assert.IsTrue(progress.Answer(answer));
                progress = new CampProgress(progress.Data, chapter);
                Assert.AreEqual(i + 1, progress.Solved);
            }
            Assert.IsTrue(progress.Finished);
            Assert.AreEqual(4, progress.TotalStars);
            for (int i = 0; i < 4; i++) progress.Complete(i, KnotMode.SelfCheck, true, false);
            Assert.AreEqual(12, new CampProgress(progress.Data, chapter).TotalStars);
        }
    }
}
