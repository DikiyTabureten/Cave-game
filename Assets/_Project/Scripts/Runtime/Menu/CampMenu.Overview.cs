using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    internal sealed partial class CampMenu
    {
        private static readonly Color MapInk = new Color32(15, 30, 42, 244);
        private static readonly Vector2[] Stops =
        {
            new Vector2(238, 375), new Vector2(712, 375), new Vector2(1214, 375),
            new Vector2(909, 649), new Vector2(398, 688)
        };

        private void ShowOverview() => DrawOverview(new HikeProgress(CampSave.Load));

        private void Panorama(string resource)
        {
            // Фон и метки вписаны в одну рамку макета даже на экранах другого формата.
            _background.texture = Texture2D.blackTexture;
            _page.sizeDelta = new Vector2(1600, 900);
            _page.localScale = Vector3.one * (ReferenceResolution.x / _page.sizeDelta.x);
            var art = new GameObject("Panorama", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(_page, false);
            art.texture = Resources.Load<Texture2D>(resource);
            art.raycastTarget = false;
            Place(art.rectTransform, Vector2.up, Vector2.zero, _page.sizeDelta);

        }

        private HikeTrail MapTrail(int reached)
        {
            var trail = new GameObject("Trail", typeof(RectTransform), typeof(HikeTrail)).GetComponent<HikeTrail>();
            trail.transform.SetParent(_page, false);
            Place(trail.rectTransform, Vector2.up, Vector2.zero, _page.sizeDelta);
            trail.raycastTarget = false;
            trail.SetRoute(Stops, reached);
            return trail;
        }

        private void DrawOverview(HikeProgress progress)
        {
            Open(Page.Overview);
            Panorama("HikeMap");
            MapTrail((progress.Current?.Number ?? Stops.Length) - 1);

            var back = new Vector2(66, 49);
            var disc = Mark(back, 62, MapInk);
            Stroke(back + new Vector2(-13, 0), back + new Vector2(14, 0), Cream, 5);
            Stroke(back + new Vector2(-13, 0), back + new Vector2(-1, -12), Cream, 5);
            Stroke(back + new Vector2(-13, 0), back + new Vector2(-1, 12), Cream, 5);
            MapButton("Home", back, 100, 92, disc, Home);
            Label("Карта похода", 117, 12, 610, 74, 46, Cream, true);
            Pill(new Vector2(1319, 49), 474, 62, MapInk);
            Label("УЗЛЫ", 1104, 22, 97, 54, 23, Muted);
            Label($"{progress.Knots} / {progress.Total}", 1201, 20, 140, 58, 31, Cream, true);
            Box("Divider", 1346, 30, 2, 38, Muted);
            Mark(new Vector2(1404, 49), 38, Gold, true);
            Label($"{progress.Stars} / {progress.Total * 3}", 1435, 20, 120, 58, 31, Cream, true);
            foreach (var chapter in HikeChapter.All) ChapterStop(chapter, progress);
        }

        private void ChapterStop(HikeChapter chapter, HikeProgress progress)
        {
            var p = Stops[chapter.Number - 1];
            bool current = chapter == progress.Current;
            bool open = progress.CanOpen(chapter);
            Graphic target;
            if (current)
            {
                Pill(p, 264, 70, Ink);
                target = Pill(p, 252, 58, Gold);
                string action = progress.Knots == 0 ? "Начать" : "Продолжить";
                Label(action, p.x - 116, p.y - 28, 197, 56, 27, Ink, true, TextAnchor.MiddleCenter);
                Stroke(p + new Vector2(88, -9), p + new Vector2(98, 0), Ink, 5);
                Stroke(p + new Vector2(88, 9), p + new Vector2(98, 0), Ink, 5);
            }
            else if (open)
            {
                Mark(p, 74, MapInk);
                target = Mark(p, 59, new Color32(127, 198, 144, 255));
                Stroke(p + new Vector2(-13, 0), p + new Vector2(-4, 10), Ink, 7);
                Stroke(p + new Vector2(-4, 10), p + new Vector2(15, -11), Ink, 7);
            }
            else
            {
                Mark(p, 72, new Color32(115, 153, 173, 255));
                target = Mark(p, 65, MapInk);
                Mark(p + Vector2.down * 8, 24, Muted);
                Mark(p + Vector2.down * 8, 15, MapInk);
                Box("Lock", p.x - 15, p.y - 5, 30, 21, Muted);
                Mark(p + Vector2.up * 5, 7, Ink);
                Pill(p + Vector2.up * 66, 326, 52, MapInk);
            }
            bool underground = chapter == HikeChapter.Vertical || chapter == HikeChapter.Lake;
            if (open && underground) Pill(p + Vector2.up * 77, 352, 88, MapInk);
            Label(chapter.Name, p.x - 160, p.y + (open ? 31 : 40), 320, 52,
                open && !underground ? 32 : 28, current ? Gold : Cream, true, TextAnchor.MiddleCenter);
            if (!open) return;
            Mark(p + new Vector2(-50, 92), 28, Gold, true);
            Label($"{progress.StarsFor(chapter)} / {chapter.Lessons.Count * 3}", p.x - 26, p.y + 71,
                104, 42, 25, Cream, true);
            MapButton("Chapter" + chapter.Number, p + Vector2.up * 32, 326, 156, target, () => ShowChapter(chapter));
        }

        private void MapButton(string id, Vector2 center, float width, float height, Graphic target, System.Action action)
        {
            var hit = Box(id, center.x - width / 2, center.y - height / 2, width, height, Color.clear);
            hit.GetComponent<Image>().raycastTarget = true;
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
            colors.pressedColor = Color.gray;
            button.colors = colors;
            button.onClick.AddListener(() => action());
        }

        private CampMark Pill(Vector2 center, float width, float height, Color color)
        {
            var shape = Mark(center, height, color);
            shape.rectTransform.pivot = Vector2.one * .5f;
            shape.rectTransform.anchoredPosition = new Vector2(center.x, -center.y);
            shape.rectTransform.sizeDelta = new Vector2(width, height);
            return shape;
        }

        private void Stroke(Vector2 a, Vector2 b, Color color, float width)
        {
            var segment = Pill((a + b) / 2, (b - a).magnitude + width, width, color);
            segment.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(a.y - b.y, b.x - a.x) * Mathf.Rad2Deg);
        }
    }
}
