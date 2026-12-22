using NUnit.Framework;

namespace CaveGame.Tests
{
    public class EchoIntroTests
    {
        [Test]
        public void OnlyNewHikesStartWithEcho()
        {
            var camp = new CampProgress();
            Assert.True(EchoIntro.ShouldStart(camp, false));
            Assert.False(EchoIntro.ShouldStart(camp, true));
            Assert.False(EchoIntro.ShouldStart(new CampProgress(0, HikeChapter.River), false));
            camp.Complete(0, KnotMode.Training);
            Assert.False(EchoIntro.ShouldStart(camp, false));
        }

        [Test]
        public void TourLeadsToFirstLessonAndCanBeSkippedFromAnyPage()
        {
            var page = EchoIntro.Page.Greeting;
            foreach (var next in new[] { EchoIntro.Page.Route, EchoIntro.Page.Deal, EchoIntro.Page.Lesson })
            {
                Assert.AreEqual(EchoIntro.Page.Lesson, EchoIntro.Next(page, true));
                Assert.AreEqual(next, EchoIntro.Next(page));
                page = next;
            }
            Assert.AreEqual("figure-eight", HikeChapter.Camp.Lessons[0].Id);
        }

        [Test]
        public void OnlyFirstGuidedEightGetsTheBackpackEnding()
        {
            var progress = new CampProgress();
            Assert.False(EchoIntro.FirstStar(progress, 1, KnotMode.Training));
            Assert.False(EchoIntro.FirstStar(progress, 0, KnotMode.SelfCheck));
            Assert.False(EchoIntro.FirstStar(new CampProgress(0, HikeChapter.River), 0, KnotMode.Training));
            Assert.True(EchoIntro.FirstStar(progress, 0, KnotMode.Training));
            progress.Complete(0, KnotMode.Training);
            Assert.False(EchoIntro.FirstStar(progress, 0, KnotMode.Training));
        }
    }
}
