namespace CaveGame
{
    public static class EchoIntro
    {
        public enum Page { Greeting, Route, Deal, Lesson }

        public static bool ShouldStart(CampProgress progress, bool seen) =>
            !seen && progress.Chapter == HikeChapter.Camp && progress.Next == 0;

        public static Page Next(Page page, bool skip = false) => skip ? Page.Lesson : page switch
        {
            Page.Greeting => Page.Route,
            Page.Route => Page.Deal,
            _ => Page.Lesson
        };

        public static bool FirstStar(CampProgress progress, int lesson, KnotMode mode) =>
            lesson == 0 && mode == KnotMode.Training && ShouldStart(progress, false);
    }
}
