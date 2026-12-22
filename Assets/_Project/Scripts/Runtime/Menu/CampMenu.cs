using System;
using System.Linq;
using CaveGame.Cards;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    /// <summary>Навигация по главам похода. Вязка открывается в общей сцене, тренировка сохраняет свою вкладку.</summary>
    internal sealed partial class CampMenu
    {
        private enum Page { Home, Training, Overview, Map, Lesson, Storm, Finish, Intro, FirstStar, ResetSave }
        private static readonly Color Gold = new Color32(249, 183, 65, 255);
        private static readonly Color Cream = new Color32(255, 242, 211, 255);
        private static readonly Color Ink = new Color32(26, 34, 39, 255);
        private static readonly Color Muted = new Color32(183, 202, 206, 255);
        private static readonly Color Dark = new Color32(14, 23, 28, 228);
        private static readonly Vector2[] CampTrail =
        {
            new Vector2(220, 393), new Vector2(560, 324), new Vector2(914, 391),
            new Vector2(679, 683), new Vector2(251, 731)
        };

        private readonly RectTransform _root, _training;
        private static readonly Vector2[] RiverTrail =
        {
            new Vector2(206, 379), new Vector2(574, 359), new Vector2(951, 435),
            new Vector2(671, 699), new Vector2(232, 707)
        };

        private static readonly Vector2[] CaveTrail =
        {
            new Vector2(231, 363), new Vector2(609, 405), new Vector2(1014, 377),
            new Vector2(816, 710), new Vector2(350, 688)
        };

        private readonly KnotCardCatalog _catalog;
        private readonly RawImage _background;
        private KnotCardEntry[] _cards;
        private CampProgress _progress;
        private HikeChapter Chapter => _progress.Chapter;
        private static readonly Vector2[] VerticalTrail =
        {
            new Vector2(210, 363), new Vector2(610, 398), new Vector2(998, 360),
            new Vector2(673, 698), new Vector2(224, 716)
        };
        private string LessonTitle(int i) => _cards[i].knotId == "clove-loops" ? "Стремя петлями" : _cards[i].Title;
        private static readonly Vector2[] LakeTrail =
        {
            new Vector2(253, 367), new Vector2(711, 392),
            new Vector2(815, 700), new Vector2(319, 677)
        };
        private Vector2[] Trail => Chapter == HikeChapter.Lake ? LakeTrail :
            Chapter == HikeChapter.Vertical ? VerticalTrail :
            Chapter == HikeChapter.Cave ? CaveTrail :
            Chapter == HikeChapter.River ? RiverTrail : CampTrail;
        private readonly ArtStyleSettings _art;
        private RectTransform _page;
        private Page _current;

        public CampMenu(Transform parent, KnotCardCatalog catalog, ArtStyleSettings art, RectTransform training)
        {
            _training = training;
            _art = art;
            _catalog = catalog;
            _root = CreateCanvas(parent, "Expedition");
            var canvas = _root.GetComponentInParent<CanvasScaler>();
            canvas.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var bg = new GameObject("Landscape", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            bg.transform.SetParent(_root, false);
            _background = bg;
            bg.raycastTarget = false;
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f / 9;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        private void Open(Page page)
        {
            _current = page;
            _training.gameObject.SetActive(page == Page.Training);
            _root.gameObject.SetActive(page != Page.Training);
            if (_page != null)
            {
                _page.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_page.gameObject);
            }
            if (page == Page.Training) return;
            _page = new GameObject(page.ToString(), typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_root, false);
            _page.sizeDelta = ReferenceResolution;
        }

        private RectTransform Box(string id, float x, float y, float w, float h, Color color)
        {
            var image = CreateImage(_page, id, color);
            image.raycastTarget = false;
            Place(image.rectTransform, Vector2.up, new Vector2(x, -y), new Vector2(w, h));
            return image.rectTransform;
        }

        private Text Label(string value, float x, float y, float w, float h, int size, Color color,
            bool heading = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var font = heading ? ArtStyleSettings.Heading(_art) : ArtStyleSettings.Body(_art);
            var t = CreateText(_page, "Text", value, size, font == null ? FontStyle.Bold : FontStyle.Normal,
                color, align, font);
            Place(t.rectTransform, Vector2.up, new Vector2(x, -y), new Vector2(w, h));
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Math.Min(22, size);
            t.resizeTextMaxSize = size;
            if (color == Cream || color == Gold) t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -3);
            return t;
        }

        private Button ActionButton(string id, string label, float x, float y, float w,
            Action action, bool primary = false, float height = 100)
        {
            var button = CreateButton(_page, id, label, 36, primary ? Gold : Dark, action, ArtStyleSettings.Button(_art));
            Place((RectTransform)button.transform, Vector2.up, new Vector2(x, -y), new Vector2(w, height));
            button.GetComponentInChildren<Text>().color = primary ? Ink : Cream;
            return button;
        }

        private CampMark Mark(Vector2 center, float size, Color color, bool star = false)
        {
            var m = new GameObject(star ? "Star" : "Dot", typeof(RectTransform), typeof(CampMark)).GetComponent<CampMark>();
            m.transform.SetParent(_page, false);
            m.color = color;
            m.star = star;
            m.raycastTarget = false;
            Place(m.rectTransform, Vector2.up, new Vector2(center.x - size / 2, -center.y + size / 2), Vector2.one * size);
            return m;
        }

        private void Stars(float x, float y, int count, float size)
        {
            for (int i = 0; i < 3; i++)
                Mark(new Vector2(x + (i - 1) * size * 1.14f, y), size, i < count ? Gold : new Color32(103,120,128,255), true);
        }

        private void LoadChapter(HikeChapter chapter)
        {
            _progress = CampSave.Load(chapter);
            _cards = chapter.Lessons.Select(l => _catalog.entries.Find(c => c.knotId == l.Id)).ToArray();
            _background.texture = Resources.Load<Texture2D>(chapter.Background);
        }

        public void ShowChapter(HikeChapter chapter)
        {
            var unlocked = CampSave.Latest();
            LoadChapter(chapter != null && chapter.Number <= unlocked.Number ? chapter : unlocked);
            ShowMap();
        }

        public void Home()
        {
            LoadChapter(CampSave.Latest());
            Open(Page.Home);
            Label("Cave Game", 123, 194, 940, 190, 142, Cream, true);
            Box("Rule", 135, 393, 126, 6, Gold);
            Label("Узлы, которые держат", 135, 416, 840, 78, 48, Cream);
            var start = _progress.Finished ? "Карта похода" : _progress.Next > 0 || Chapter.Number > 1 ? "Продолжить поход" : "Начать поход";
            var hike = ActionButton("Hike", start, 135, 568, 587, StartHike, true, 116);
            ActionButton("Training", "Свободная тренировка", 135, 704, 587, Training, false, 116);
            bool ready = _cards.All(c => c != null && c.IsPlayable && c.knot != null);
            if (ready && !EchoIntro.ShouldStart(_progress, PlayerPrefs.HasKey(HikeProgress.IntroKey)))
                ActionButton("ReplayEcho", "Знакомство с Эхо", 135, 937, 587, MeetEcho, false, 90);
            if (PlayerPrefs.HasKey(HikeProgress.IntroKey) || HikeChapter.All.Any(c => PlayerPrefs.HasKey(c.SaveKey)))
                ActionButton("ResetSave", "Сбросить прогресс", 1345, 937, 460, AskReset, false, 90);
            hike.interactable = ready;
            Label(ready ? $"{Chapter.Name}   /   {_progress.Next} из {_cards.Length} уроков" : "Не все карточки главы доступны",
                140, 852, 800, 54, 31, Cream);
        }

        private void AskReset()
        {
            Open(Page.ResetSave);
            Box("Confirmation", 370, 245, 1180, 590, Dark);
            Label("Сбросить прогресс похода?", 430, 290, 1060, 96, 59, Cream, true);
            Label("Все пройденные уроки, звёзды и нашивки будут удалены без возможности восстановления.",
                430, 399, 1060, 110, 38, Cream);
            Label("Поход начнётся со знакомства с Эхо. Настройки свободной тренировки сохранятся.",
                430, 523, 1060, 104, 34, Muted);
            ActionButton("CancelReset", "Отмена", 430, 676, 490, Home, true);
            ActionButton("ConfirmReset", "Удалить прогресс", 975, 676, 515, () =>
            {
                HikeProgress.ResetSave(PlayerPrefs.DeleteKey);
                PlayerPrefs.Save();
                Home();
            });
        }

        public void Training() => Open(Page.Training);

        public bool Back()
        {
            if (_current == Page.Home) return false;
            if (_current == Page.Training || _current == Page.Overview || _current == Page.Intro || _current == Page.ResetSave) Home();
            else if (_current == Page.FirstStar) ShowChapter(HikeChapter.Camp);
            else if (_current == Page.Map) ShowOverview();
            else ShowMap();
            return true;
        }

        public void ShowMap()
        {
            Open(Page.Map);
            ActionButton("Overview", "Все главы", 92, 54, 216, ShowOverview, false, 81);
            Label($"ГЛАВА  {Chapter.Number:00}", 340, 60, 176, 68, 32, Gold);
            if (Chapter.Previous != null)
                ActionButton("PreviousChapter", Chapter.Previous.Direction, 526, 54, 220,
                    () => ShowChapter(Chapter.Previous), false, 81);
            if (_progress.Finished && Chapter.Next != null)
                ActionButton("NextChapter", Chapter.Next.Direction, Chapter.Previous == null ? 526 : 768, 54, 224,
                    () => ShowChapter(Chapter.Next), true, 81);
            Mark(new Vector2(1050, 95), 52, Gold, true);
            Label($"{_progress.TotalStars} / {_cards.Length * 3}", 1093, 58, 202, 72, 39, Cream, true);
            Label(Chapter.Name, 93, 143, 960, 106, 76, Cream, true);
            for (int i = 1; i < Trail.Length; i++)
            {
                var a = Trail[i-1];
                var b = Trail[i];
                int n = Mathf.RoundToInt(Vector2.Distance(a, b) / 26);
                for (int j = 1; j < n; j++)
                {
                    float t = (float)j / n;
                    var point = Vector2.Lerp(a, b, t) + Vector2.up * (32 * Mathf.Sin(t * Mathf.PI));
                    if (!CampMark.AllowsDot(a, point) || !CampMark.AllowsDot(b, point)) continue;
                    Mark(point, 9, i <= _progress.Next ? Gold : Muted);
                }
            }
            for (int i = 0; i < Trail.Length; i++) Node(i);
            bool final = _progress.Next == _cards.Length;
            // Оставляем видимым снаряжение на уступе справа.
            bool compact = Chapter == HikeChapter.Vertical || Chapter == HikeChapter.Lake;
            float buttonX = compact ? 790 : 1350;
            Box("Route", 84, 904, buttonX + 486 - 84, 134, Dark);
            string caption = _progress.Finished ? "Нашивка получена" : final ? "Испытание главы" : $"Урок {_progress.Next+1} из {_cards.Length}";
            string title = _progress.Finished ? Chapter.Badge : final ? Chapter.FinalTitle : LessonTitle(_progress.Next);
            Label(caption, 128, 913, compact ? 355 : 690, 44, 28, Gold);
            Label(title, 126, 949, compact ? 640 : 870, 77, 43, Cream, true);
            string count = $"Пройдено  {_progress.Next} / {_cards.Length}";
            if (compact) Label(count, 513, 913, 255, 44, 28, Cream);
            else Label(count, 979, 935, 326, 72, 31, Cream);
            ActionButton("Continue", _progress.Finished ? "Итоги главы" : final ? "К испытанию" : "К уроку",
                buttonX, 922, 464, () => Select(_progress.Next), true, 98);
        }

        private void Node(int i)
        {
            var pos = Trail[i];
            bool current = i == _progress.Next && !_progress.Finished;
            bool available = i <= _progress.Next;
            bool final = i == _cards.Length;
            if (current) Mark(pos, 150, Gold);
            Mark(pos, 138, Ink);
            var circle = Mark(pos, 118, current ? Gold : available ? Cream : new Color32(59,76,87,255));
            circle.name = "Stop" + i;
            circle.raycastTarget = true;
            var button = circle.gameObject.AddComponent<Button>();
            button.targetGraphic = circle;
            button.interactable = available;
            button.onClick.AddListener(() => Select(i));
            Label(final ? "Финал" : (i+1).ToString(), pos.x-55, pos.y-50, 110, 97, final ? 29 : 57, available ? Ink : Muted,
                true, TextAnchor.MiddleCenter);
            if (!final) Stars(pos.x, pos.y-85, _progress.Stars(i), 29);
            string caption = final ? Chapter.Challenge : LessonTitle(i);
            var rect = CampMark.Caption(pos);
            Label(caption, rect.x, rect.y, rect.width, rect.height, 32, available ? Cream : Muted, false, TextAnchor.MiddleCenter);
        }

        private void Select(int i)
        {
            if (i == _cards.Length)
            {
                if (_progress.Finished) Finish();
                else if (_progress.Question >= 0) Storm();
                return;
            }
            if (!_progress.Unlocked(i)) return;
            Open(Page.Lesson);
            ActionButton("Map", "К карте", 91, 55, 215, ShowMap, false, 80);
            Label($"УРОК  {i+1} / {_cards.Length}", 348, 57, 300, 75, 35, Gold);
            Stars(901, 92, _progress.Stars(i), 59);
            Label(LessonTitle(i), 98, 148, 1050, 114, 71, Cream, true);
            var paper = Box("Paper", 104, 287, 937, 291, Cream);
            var picture = CreateImage(paper, "Knot", Color.white);
            picture.sprite = _cards[i].image;
            picture.preserveAspect = true;
            Place(picture.rectTransform, Vector2.up, new Vector2(25, -18), new Vector2(887, 255));
            Label(Chapter.Lessons[i].Task, 105, 600, 953, 148, 38, Cream);
            bool passed = _progress.Stars(i) > 0;
            if (passed && Chapter == HikeChapter.Camp && i == 0)
                ActionButton("EchoPractice", "Вверх ногами", 1050, 53, 342, PracticeWithEcho, false, 82);
            ActionButton("Guided", passed ? "Повторить по шагам" : "Вязать по шагам", 105, 782, 451,
                () => Launch(i, KnotMode.Training), !passed);
            if (passed)
                ActionButton("Manual", "Вязать самому", 580, 782, 460, () => Launch(i, KnotMode.SelfCheck), true);
            else Label("Откроет следующий этап", 588, 782, 530, 100, 31, Gold);
            string hint = !passed ? "Первая звезда — за вязку по пунктиру." :
                _progress.Stars(i) == 3 ? "Все три звезды получены." :
                _progress.Independent(i) ? "Для третьей звезды реши задачу в финале главы." :
                "Вторая звезда — за ручной выбор. Третья — за вязку без подсказок и верный ответ в финале.";
            Label(hint, 107, 909, 974, 115, 32, Cream);
        }

        private void Launch(int i, KnotMode mode)
        {
            KnotSelection.SelectCamp(_cards[i], mode, Chapter);
            SceneManager.LoadScene(SceneNames.KnotPrototype);
        }

        private void Storm()
        {
            Open(Page.Storm);
            int answer = _progress.Question;
            var lesson = Chapter.Lessons[answer];
            ActionButton("Map", "К карте", 91, 55, 215, ShowMap, false, 80);
            Label($"ИСПЫТАНИЕ    /    {_progress.Solved+1} ИЗ {_cards.Length}", 352, 58, 670, 73, 33, Gold);
            bool visual = Chapter == HikeChapter.Vertical;
            bool stacked = _cards.Length == 3;
            int offset = visual ? 48 : stacked ? 84 : 0;
            if (visual)
            {
                Label(Chapter.FinalTitle, 95, 132, 1100, 88, 70, Cream, true);
                var paper = Box("QuestionPaper", 99, 230, 1000, 318, Cream);
                var sample = CreateImage(paper, "Specimen", Color.white);
                sample.sprite = _cards[answer].image;
                sample.preserveAspect = true;
                sample.raycastTarget = false;
                Place(sample.rectTransform, Vector2.up, new Vector2(16, -6), new Vector2(968, 212));
                Label(lesson.Question, 125, 450, 948, 92, 35, Ink);
            }
            else
            {
                Label(Chapter.FinalTitle, 95, 155, 1100, 115, 77, Cream, true);
                Box("QuestionPaper", 99, 302, 1000, 186, Cream);
                Label(lesson.Question, 138, 316, 924, 156, 37, Ink);
            }
            var feedback = Label(visual ? "Рассмотри схему и выбери ответ." : "Выбери узел для этой ситуации.",
                104, 843 + offset, 982, 113, 35, Cream);
            var options = new Button[_cards.Length];
            bool resolved = false;
            for (int i = 0; i < _cards.Length; i++)
            {
                int choice = i;
                int x = stacked ? 100 : 100 + i%2*510;
                int y = stacked ? 506 + i*102 : 518 + offset + i/2*106;
                options[i] = ActionButton("Answer" + i, LessonTitle(i), x, y, stacked ? 998 : 488, () =>
                    {
                        if (resolved) return;
                        if (!_progress.Answer(choice))
                        {
                            MarkAnswer(options[choice], new Color32(109, 49, 39, 255));
                            feedback.text = Chapter.Lessons[choice].Feedback + " Попробуй ещё раз.";
                            feedback.color = Gold;
                            return;
                        }
                        resolved = true;
                        CampSave.Write(_progress);
                        for (int j = 0; j < options.Length; j++)
                            MarkAnswer(options[j], j == answer ? new Color32(34, 96, 70, 255) : Dark);
                        feedback.text = "Верно! " + lesson.Feedback;
                        feedback.color = Gold;
                        ActionButton("Advance", _progress.Finished ? "Получить нашивку" : "Дальше",
                            610, 730 + offset, 488, () => { if (_progress.Finished) Finish(); else Storm(); }, true, 92);
                    }, false, 92);
            }
        }

        private static void MarkAnswer(Button button, Color background)
        {
            var colors = button.colors;
            colors.disabledColor = background;
            button.colors = colors;
            button.interactable = false;
        }

        private void Finish()
        {
            Open(Page.Finish);
            Label($"ГЛАВА  {Chapter.Number:00}    /    ПРОЙДЕНА", 110, 125, 790, 79, 35, Gold);
            Label(Chapter.Badge, 104, 218, 975, 131, 98, Cream, true);
            Mark(new Vector2(220, 499), 204, Gold);
            Mark(new Vector2(220, 499), 182, Ink);
            Mark(new Vector2(220, 499), 133, Gold, true);
            Label($"Нашивка «{Chapter.Badge}»", 373, 421, 803, 79, 48, Cream, true);
            Label($"{_cards.Length} урока   /   {_cards.Length} задачи   /   {_progress.TotalStars} из {_cards.Length * 3} звёзд", 375, 508, 787, 76, 35, Cream);
            Label($"Эхо   «{Chapter.Echo}»", 110, 661, 1060, 81, 41, Gold);
            ActionButton("Map", "К карте", 109, 813, 419, ShowMap);
            if (Chapter.Next != null)
                ActionButton("NextChapter", Chapter.Next.Direction, 564, 813, 419, () => ShowChapter(Chapter.Next), true);
            else ActionButton("Overview", "Карта похода", 564, 813, 419, ShowOverview, true);
        }
    }
}
