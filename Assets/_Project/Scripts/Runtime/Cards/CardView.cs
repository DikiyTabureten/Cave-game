using System;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame.Cards
{
    /// <summary>
    /// Одна карточка на столе — вклеенный каталожный листок: фон-спрайт по состоянию (9-slice), картинка узла
    /// или название, штамп ✓/✗. Только показывает состояние — что выделено и что угадано, решает <see cref="CardRound"/>.
    /// Анимации ведёт контроллер, здесь — кадры этих анимаций.
    /// </summary>
    public sealed class CardView
    {
        private readonly ArtStyleSettings _art;
        private readonly CardArtStyle _style;
        private readonly Image _back;
        private readonly Image _selectedBack;
        private readonly RectTransform _content;
        private readonly Image _stamp;
        private Text _cover;
        private readonly CanvasGroup _group;

        public RectTransform Root { get; }
        public CardRef Ref { get; }

        /// <summary>Наклон карточки, градусы. Задаётся при сборке раунда и не меняется.</summary>
        public float Tilt { get; }

        /// <summary>Место на столе (центр карточки в координатах сетки).</summary>
        public Vector2 Home { get; private set; }

        /// <param name="art">Спрайты и стиль; спрайтов может не быть — тогда рисуются простые прямоугольники.</param>
        /// <param name="font">Шрифт названия (Fira Sans Regular); null — встроенный.</param>
        public CardView(Transform parent, CardRef cardRef, RoundCard card, ArtStyleSettings art, float tilt,
            Action<CardRef> onClick, Font font = null)
        {
            Ref = cardRef;
            Tilt = tilt;
            _art = art;
            _style = art.cards;

            var go = new GameObject($"Card_{cardRef.Column}_{cardRef.Index}", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Root = (RectTransform)go.transform;
            Root.anchorMin = Root.anchorMax = new Vector2(0f, 1f);
            Root.pivot = new Vector2(0.5f, 0.5f);
            Root.sizeDelta = _style.cardSize;
            _group = go.GetComponent<CanvasGroup>();

            // Спрайт больше карточки: вокруг неё тень и свечение. Поля спрайта выходят за прямоугольник карточки.
            _back = CreateSpriteImage(Root, "Back", art.cardIdle);
            _selectedBack = CreateSpriteImage(Root, "BackSelected", art.cardSelected);
            _selectedBack.enabled = false;

            // Нажимается только сама карточка, без тени: поля спрайта соседних строк перекрываются.
            var button = CreatePlainButton(Root, "Hit", Color.clear, () => onClick(Ref));
            button.transition = Selectable.Transition.None;
            button.image.canvasRenderer.SetColor(Color.white);
            button.image.color = Color.clear;
            Stretch(button.image.rectTransform);

            _content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            _content.SetParent(Root, false);
            Stretch(_content);

            if (card.Content.Kind == CardContentKind.Image)
            {
                var image = CreateImage(_content, "Picture", Color.white);
                image.sprite = card.Content.Image;
                image.preserveAspect = true;
                image.raycastTarget = false;
                Stretch(image.rectTransform);
                image.rectTransform.offsetMin = Vector2.one * _style.picturePadding;
                image.rectTransform.offsetMax = -Vector2.one * _style.picturePadding;
            }
            else
            {
                var text = CreateText(_content, "Text", card.Content.Text, _style.cardTextSize,
                    font != null ? FontStyle.Normal : FontStyle.Bold, _style.ink, TextAnchor.MiddleCenter, font);
                // До трёх строк; длинное название уменьшается, а не обрезается.
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = _style.cardTextMinSize;
                text.resizeTextMaxSize = _style.cardTextSize;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                Stretch(text.rectTransform);
                text.rectTransform.offsetMin = Vector2.one * _style.textPadding;
                text.rectTransform.offsetMax = -Vector2.one * _style.textPadding;
            }

            // Штамп — центром на правом верхнем углу карточки, поверх всего.
            _stamp = CreateImage(Root, "Stamp", Color.white);
            _stamp.raycastTarget = false;
            _stamp.rectTransform.anchorMin = _stamp.rectTransform.anchorMax = Vector2.one;
            _stamp.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _stamp.rectTransform.anchoredPosition = Vector2.zero;
            _stamp.rectTransform.sizeDelta = Vector2.one * _style.stampSize;
            _stamp.enabled = false;
        }

        public void Cover(bool covered)
        {
            if (_cover == null)
            {
                _cover = CreateText(Root, "Cover", "?", _style.titleSize, FontStyle.Bold, _style.ink,
                    TextAnchor.MiddleCenter, ArtStyleSettings.Heading(_art));
                Stretch(_cover.rectTransform);
            }
            ShowNormal();
            _content.gameObject.SetActive(!covered);
            _cover.gameObject.SetActive(covered);
        }

        private Image CreateSpriteImage(RectTransform parent, string name, Sprite sprite)
        {
            var image = CreateImage(parent, name, sprite != null ? Color.white : PaperFallback);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            // Без спрайта — прямоугольник ровно по карточке, со спрайтом — с полями под тень.
            if (sprite != null)
            {
                var inset = _style.spriteInset; // слева, сверху, справа, снизу
                image.rectTransform.offsetMin = new Vector2(-inset.x, -inset.w);
                image.rectTransform.offsetMax = new Vector2(inset.z, inset.y);
            }
            return image;
        }

        private static readonly Color PaperFallback = new Color32(0xFB, 0xF5, 0xE2, 0xFF);

        /// <summary>Центр карточки в координатах сетки (от её левого верхнего угла, y вверх).</summary>
        public void Place(Vector2 center)
        {
            Home = center;
            Root.anchoredPosition = center;
        }

        /// <summary>Обычный вид: card_idle, без штампа, на месте, со своим наклоном.</summary>
        public void ShowNormal()
        {
            SetBack(_art.cardIdle);
            SetSelected(0f);
            _stamp.enabled = false;
            SetShake(0f);
            Root.localScale = Vector3.one;
            _group.alpha = 1f;
        }

        /// <summary>
        /// Выделение: 0 — обычная, 1 — выбрана (card_selected: поднята, жёлтое свечение). Промежуточные значения —
        /// плавный переход: выделенный фон проявляется, содержимое поднимается вместе с карточкой.
        /// </summary>
        public void SetSelected(float amount)
        {
            amount = Mathf.Clamp01(amount);
            _selectedBack.enabled = amount > 0f && _art.cardSelected != null;
            _selectedBack.canvasRenderer.SetAlpha(amount);
            _content.anchoredPosition = new Vector2(0f, _style.selectedLift * amount);
            if (amount > 0f) Root.SetAsLastSibling();
        }

        /// <summary>Вердикт пары: фон «верно» или «неверно» и штамп, повёрнутый на свой угол.</summary>
        public void ShowVerdict(bool correct)
        {
            SetSelected(0f);
            SetBack(correct ? _art.cardCorrect : _art.cardWrong);
            _stamp.sprite = correct ? _art.stampCorrect : _art.stampWrong;
            _stamp.color = _stamp.sprite != null ? Color.white : (correct ? Color.green : Color.red);
            _stamp.rectTransform.localEulerAngles = new Vector3(0f, 0f,
                correct ? _style.correctStampAngle : _style.wrongStampAngle);
            _stamp.enabled = true;
            SetStampScale(_style.stampStartScale);
            Root.SetAsLastSibling();
        }

        public void SetStampScale(float scale) => _stamp.rectTransform.localScale = Vector3.one * scale;

        /// <summary>Покачивание от −1 до 1: поворот и сдвиг вбок от своего места.</summary>
        public void SetShake(float shake)
        {
            Root.anchoredPosition = Home + new Vector2(shake * _style.shakeOffset, 0f);
            Root.localEulerAngles = new Vector3(0f, 0f, Tilt + shake * _style.shakeAngle);
        }

        /// <summary>Затухание: 0 — видна целиком, 1 — исчезла.</summary>
        public void SetFade(float t) => _group.alpha = 1f - Mathf.Clamp01(t);

        /// <summary>Убрана со стола: место остаётся пустым, нажатия не ловит.</summary>
        public void Hide()
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            Root.gameObject.SetActive(false);
        }

        private void SetBack(Sprite sprite)
        {
            if (sprite != null) _back.sprite = sprite;
        }
    }
}
