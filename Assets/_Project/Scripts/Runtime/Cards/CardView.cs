using System;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame.Cards
{
    /// <summary>
    /// Одна карточка на столе: лицевая сторона с картинкой или названием и рамка выделения.
    /// Только показывает состояние — что выделено и что угадано, решает <see cref="CardRound"/>.
    /// </summary>
    public sealed class CardView
    {
        private const float FrameWidth = 8f;
        private const float ContentPadding = 12f;
        private const float SelectedScale = 1.06f;

        public static readonly Color FaceColor = ButtonColor;
        public static readonly Color MatchColor = new Color(0.3f, 0.78f, 0.42f);

        private readonly Image _frame;
        private readonly Image _face;
        private readonly CanvasGroup _group;

        public RectTransform Root { get; }
        public CardRef Ref { get; }

        /// <param name="font">Шрифт названия (Fira Sans Regular); null — встроенный полужирный.</param>
        public CardView(Transform parent, CardRef cardRef, RoundCard card, Color selectColor, Action<CardRef> onClick,
            Font font = null)
        {
            Ref = cardRef;
            var go = new GameObject($"Card_{cardRef.Column}_{cardRef.Index}", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Root = (RectTransform)go.transform;
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(0.5f, 0.5f);
            _group = go.GetComponent<CanvasGroup>();

            // Рамка чуть шире карточки: видна вокруг неё, только когда карточка выделена.
            _frame = CreateImage(Root, "Frame", selectColor);
            Stretch(_frame.rectTransform);
            _frame.rectTransform.offsetMin = -Vector2.one * FrameWidth;
            _frame.rectTransform.offsetMax = Vector2.one * FrameWidth;
            _frame.raycastTarget = false;
            _frame.enabled = false;

            // Цвет задаём сами (подсветки верно/неверно), поэтому у кнопки нет своей смены цвета.
            var button = CreatePlainButton(Root, "Face", FaceColor, () => onClick(Ref));
            button.transition = Selectable.Transition.None;
            _face = button.image;
            // CreatePlainButton красит через CanvasRenderer (оттенок кнопки); здесь цвет — только у Image.
            _face.canvasRenderer.SetColor(Color.white);
            _face.color = FaceColor;
            Stretch(_face.rectTransform);

            if (card.Content.Kind == CardContentKind.Image)
            {
                var image = CreateImage(_face.transform, "Picture", Color.white);
                image.sprite = card.Content.Image;
                image.preserveAspect = true;
                image.raycastTarget = false;
                Stretch(image.rectTransform);
                image.rectTransform.offsetMin = Vector2.one * ContentPadding;
                image.rectTransform.offsetMax = -Vector2.one * ContentPadding;
            }
            else
            {
                var text = CreateText(_face.transform, "Text", card.Content.Text, 52,
                    font != null ? FontStyle.Normal : FontStyle.Bold, TextColor, TextAnchor.MiddleCenter, font);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 26;
                text.resizeTextMaxSize = 52;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                Stretch(text.rectTransform);
                text.rectTransform.offsetMin = Vector2.one * (ContentPadding * 2f);
                text.rectTransform.offsetMax = -Vector2.one * (ContentPadding * 2f);
            }
        }

        /// <summary>Место и размер на столе (центр — относительно центра стола).</summary>
        public Vector2 Home { get; private set; }

        public void Place(Vector2 center, Vector2 size)
        {
            Home = center;
            Root.anchoredPosition = center;
            Root.sizeDelta = size;
        }

        /// <summary>Обычный вид: без рамки, своего цвета, на месте.</summary>
        public void ShowNormal()
        {
            _frame.enabled = false;
            _face.color = FaceColor;
            Root.localScale = Vector3.one;
            Root.anchoredPosition = Home;
            _group.alpha = 1f;
        }

        /// <summary>Выделена: рамка и «подъём» — карточка чуть крупнее.</summary>
        public void ShowSelected()
        {
            ShowNormal();
            _frame.enabled = true;
            Root.localScale = Vector3.one * SelectedScale;
            Root.SetAsLastSibling();
        }

        /// <summary>Подсветка «верно» или «неверно»: лицо и рамка цвета <paramref name="color"/>.</summary>
        public void ShowHighlight(Color color)
        {
            _frame.enabled = true;
            _frame.color = color;
            _face.color = Color.Lerp(FaceColor, color, 0.55f);
        }

        /// <summary>Возвращает рамке цвет выделения после подсветки.</summary>
        public void ResetFrameColor(Color selectColor) => _frame.color = selectColor;

        /// <summary>Сдвиг от своего места (покачивание).</summary>
        public void SetOffset(float x) => Root.anchoredPosition = Home + new Vector2(x, 0f);

        /// <summary>Исчезновение: 0 — видна целиком, 1 — исчезла.</summary>
        public void SetVanish(float t)
        {
            _group.alpha = 1f - t;
            Root.localScale = Vector3.one * Mathf.Lerp(1f, 0.85f, t);
        }

        /// <summary>Убрана со стола: место остаётся пустым, нажатия не ловит.</summary>
        public void Hide()
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            Root.gameObject.SetActive(false);
        }
    }
}
