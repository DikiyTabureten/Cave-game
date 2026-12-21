using System;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    internal sealed class KnotFailureDialog
    {
        private readonly RectTransform _shade, _paper;
        private readonly Text _score;

        public KnotFailureDialog(RectTransform parent, ArtStyleSettings art, Action review, Action retry)
        {
            _shade = CreateImage(parent, "Failure", new Color32(16, 13, 9, 185)).rectTransform;
            Stretch(_shade);
            // HUD находится на другом холсте. Перекрываем и подсказку, и кнопку меню.
            if (parent.GetComponentInParent<Canvas>() != null)
            {
                var overlay = _shade.gameObject.AddComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingOrder = 20;
                _shade.gameObject.AddComponent<GraphicRaycaster>();
            }

            _paper = CreateImage(_shade, "Paper", new Color32(252, 244, 221, 255)).rectTransform;
            _paper.sizeDelta = new Vector2(1020, 432);
            var red = new Color32(152, 37, 39, 255);
            var ink = new Color32(40, 35, 29, 255);
            var stripe = CreateImage(_paper, "Stripe", red);
            Place(stripe.rectTransform, Vector2.up, Vector2.zero, new Vector2(1020, 12));

            var heading = ArtStyleSettings.Heading(art);
            var title = CreateText(_paper, "Title", "Узел завязан неправильно", 59,
                heading == null ? FontStyle.Bold : FontStyle.Normal, red, TextAnchor.MiddleCenter, heading);
            Place(title.rectTransform, Vector2.up, new Vector2(30, -42), new Vector2(960, 90));
            title.resizeTextMinSize = 34;
            title.resizeTextMaxSize = 59;
            title.resizeTextForBestFit = true;
            title.verticalOverflow = VerticalWrapMode.Truncate;

            _score = CreateText(_paper, "Count", "", 36, FontStyle.Normal, ink,
                TextAnchor.MiddleCenter, ArtStyleSettings.Body(art));
            Place(_score.rectTransform, Vector2.up, new Vector2(30, -137), new Vector2(960, 60));
            var text = CreateText(_paper, "Help", "Можно исправить перехлёсты или связать узел заново.",
                31, FontStyle.Normal, ink, TextAnchor.MiddleCenter, ArtStyleSettings.Body(art));
            Place(text.rectTransform, Vector2.up, new Vector2(30, -198), new Vector2(960, 53));

            var font = ArtStyleSettings.Button(art);
            var again = CreateButton(_paper, "RetryKnot", "Начать заново", 35,
                new Color32(226, 214, 185, 255), retry, font);
            again.GetComponentInChildren<Text>().color = ink;
            Place((RectTransform)again.transform, Vector2.up, new Vector2(54, -278), new Vector2(387, 106));
            var next = CreateButton(_paper, "ShowErrors", "Показать ошибки", 37,
                new Color32(35, 66, 94, 255), review, font);
            Place((RectTransform)next.transform, Vector2.up, new Vector2(465, -278), new Vector2(501, 106));
            _shade.gameObject.SetActive(false);
        }

        public void Show(bool visible, int errors)
        {
            if (_shade.gameObject.activeSelf != visible)
            {
                _shade.gameObject.SetActive(visible);
                if (visible) _score.text = $"Ошибок в выборе «Над / Под» — {errors}";
            }
            if (!visible) return;
            Vector2 size = ((RectTransform)_shade.parent).rect.size;
            _paper.localScale = Vector3.one * Mathf.Min(1f, size.x / 1090f, size.y / 490f);
        }
    }
}
