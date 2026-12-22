using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class HikeMapTests
    {
        [Test]
        public void FreshMapStartsAtCampAndHasAllLessons()
        {
            Assert.NotNull(Resources.Load<Texture2D>("HikeMap"));
            var map = new HikeProgress(c => new CampProgress(0, c));
            Assert.AreSame(HikeChapter.Camp, map.Current);
            Assert.AreEqual(0, map.Knots);
            Assert.AreEqual(0, map.Stars);
            Assert.AreEqual(19, map.Total);
            Assert.IsFalse(map.CanOpen(HikeChapter.River));
        }

        [Test]
        public void OverviewCountsGuidedLessonsOnceAndIgnoresUnreachableSaves()
        {
            var map = new HikeProgress(c => new CampProgress(c == HikeChapter.Camp ? 0xF0FFF :
                c == HikeChapter.River ? 0xBBFF : c == HikeChapter.Cave ? 0x777 : 0xFFF, c));
            Assert.AreSame(HikeChapter.Cave, map.Current);
            Assert.AreEqual(11, map.Knots);
            Assert.AreEqual(28, map.Stars);
            Assert.AreEqual(6, map.StarsFor(HikeChapter.Cave));
            Assert.IsTrue(map.CanOpen(HikeChapter.Camp));
            Assert.IsTrue(map.CanOpen(HikeChapter.Cave));
            Assert.IsFalse(map.CanOpen(HikeChapter.Vertical));
            Assert.IsFalse(map.CanOpen(HikeChapter.Lake));
        }

        [Test]
        public void LastQuizClosesTheRouteButKeepsEveryChapterReplayable()
        {
            var map = new HikeProgress(c => new CampProgress(c == HikeChapter.Camp ? 0xF0FFF :
                c == HikeChapter.Lake ? 0xFFF : 0xFFFF, c));
            Assert.IsNull(map.Current);
            Assert.AreEqual(19, map.Knots);
            Assert.AreEqual(57, map.Stars);
            foreach (var c in HikeChapter.All) Assert.IsTrue(map.CanOpen(c));
        }
    }
}
