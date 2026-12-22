using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    internal sealed partial class CampMenu
    {
        private const string IntroKey = "CaveGame.EchoIntro.v1";

        private void StartHike()
        {
            if (EchoIntro.ShouldStart(_progress, PlayerPrefs.HasKey(IntroKey))) MeetEcho();
            else ShowOverview();
        }

        private void MeetEcho()
        {
            LoadChapter(HikeChapter.Camp);
            Intro(EchoIntro.Page.Greeting);
        }

        private void Intro(EchoIntro.Page page)
        {
            if (page == EchoIntro.Page.Lesson)
            {
                if (EchoIntro.ShouldStart(_progress, PlayerPrefs.HasKey(IntroKey)))
                {
                    PlayerPrefs.SetInt(IntroKey, 1);
                    PlayerPrefs.Save();
                }
                OpenCampLesson(0);
                return;
            }

            Open(Page.Intro);
            bool route = page == EchoIntro.Page.Route;
            bool deal = page == EchoIntro.Page.Deal;
            if (route)
            {
                Panorama("HikeMap");
                MapTrail(Stops.Length - 1).Reveal();
                foreach (var chapter in HikeChapter.All)
                {
                    var p = Stops[chapter.Number - 1];
                    bool first = chapter == HikeChapter.Camp;
                    Pill(p, 338, 64, first ? Gold : MapInk);
                    Label(chapter.Name, p.x - 159, p.y - 27, 318, 54, 29,
                        first ? Ink : Cream, true, TextAnchor.MiddleCenter);
                }
                Box("Dialogue", 0, 758, 1600, 142, Dark);
                Label("Короткий… если лететь.", 60, 773, 755, 110, 50, Cream, true);
            }
            else
            {
                CampLight(deal);
                Label("ЭХО", 108, 205, 500, 60, 34, Gold, true);
                Label(deal ? "Я свечу, ты вяжешь." : "О, вот и мой напарник!",
                    105, 271, 850, 165, 72, Cream, true);
                Label(deal ? "Пешком без узлов не обойтись. А с крыльями их вязать неудобно. Договорились?"
                    : "Я Эхо. Знаю короткий путь к подземному озеру.", 109, 445, 800, 162, 42, Cream);
            }

            float x = route ? 820 : 108, y = route ? 780 : 650;
            ActionButton("EchoNext", route ? "А если пешком?" : deal ? "В путь!" : "Покажешь?",
                x, y, 389, () => Intro(EchoIntro.Next(page)), true);
            ActionButton("SkipIntro", "Пропустить", x + 412, y, 305, () => Intro(EchoIntro.Next(page, true)));
        }

        private void OpenCampLesson(int index)
        {
            // После панорамы возвращаем обычный фон главы.
            _background.texture = Resources.Load<Texture2D>(Chapter.Background);
            Select(index);
        }

        private void CampLight(bool backpack)
        {
            Panorama(HikeChapter.Camp.Background);
            var light = new GameObject("Headlamp", typeof(RectTransform), typeof(EchoLight)).GetComponent<EchoLight>();
            light.transform.SetParent(_page, false);
            light.raycastTarget = false;
            Place(light.rectTransform, Vector2.up, Vector2.zero, _page.sizeDelta);
            light.Backpack = backpack;
        }

        public void FirstStar()
        {
            LoadChapter(HikeChapter.Camp);
            Open(Page.FirstStar);
            CampLight(true);
            Mark(new Vector2(145, 230), 76, Gold, true);
            Label("ЭХО   /   ПЕРВАЯ ЗВЕЗДА", 207, 190, 760, 80, 34, Gold, true);
            Label("Вот теперь держится!", 105, 290, 875, 145, 68, Cream, true);
            Label("Попробуешь связать восьмёрку сам? Покажу, как провести конец над шнуром или под ним.",
                109, 445, 810, 160, 42, Cream);
            ActionButton("TryWithEcho", "Попробовать самому", 108, 650, 480, PracticeWithEcho, true);
            ActionButton("Camp", "Продолжить поход", 613, 650, 420, () => ShowChapter(HikeChapter.Camp));
        }

        private void PracticeWithEcho()
        {
            KnotSelection.PracticeWithEcho(_cards[0]);
            UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.KnotPrototype);
        }
    }
}
