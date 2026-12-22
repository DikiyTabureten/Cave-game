using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CaveGame
{
    /// <summary>
    /// Сборка uGUI кодом: холст под 1920×1080, тексты, кнопки, раскладка. Общая для меню и сцены вязки.
    /// </summary>
    public static class UiFactory
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1920, 1080);
        public const float MatchWidthOrHeight = 0.5f;

        public static readonly Color Gold = new Color32(249, 183, 65, 255);
        public static readonly Color DarkInk = new Color32(26, 34, 39, 255);
        public static readonly Color TextColor = new Color32(255, 242, 211, 255);
        public static readonly Color MutedTextColor = new Color32(183, 202, 206, 255);
        public static readonly Color ButtonColor = new Color32(30, 55, 70, 255);
        public static readonly Color PanelColor = new Color32(15, 30, 42, 244);
        public static readonly Color ErrorInk = new Color32(152, 37, 39, 255);
        public static readonly Color SuccessInk = new Color32(34, 96, 70, 255);

        private static Font _font;

        public static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>Минимальная высота кнопки в координатах 1920×1080 — под палец.</summary>
        public const float MinButtonHeight = 120f;

        /// <summary>
        /// Холст Screen Space Overlay: Scale With Screen Size, 1920×1080, Match = 0.5.
        /// Возвращает контейнер внутри холста, вписанный в Screen.safeArea, — весь интерфейс кладётся в него.
        /// </summary>
        public static RectTransform CreateCanvas(Transform parent, string name)
        {
            EnsureEventSystem();

            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = MatchWidthOrHeight;

            // Вырезы камеры и закругления экрана: интерфейс живёт только в безопасной области.
            var safeArea = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeArea));
            safeArea.transform.SetParent(go.transform, false);
            return (RectTransform)safeArea.transform;
        }

        /// <param name="font">Шрифт из <see cref="ArtStyleSettings"/>; null — встроенный.</param>
        public static Text CreateText(Transform parent, string name, string value, int size, FontStyle style,
            Color color, TextAnchor anchor, Font font = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font != null ? font : Font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>Кнопка с подписью по центру. Подпись — первый дочерний Text.</summary>
        public static Button CreateButton(Transform parent, string name, string label, int fontSize, Action onClick,
            Font font = null)
        {
            return CreateButton(parent, name, label, fontSize, ButtonColor, onClick, font);
        }

        /// <param name="font">Шрифт подписи; null — встроенный полужирный. Свой шрифт уже нужного начертания,
        /// поэтому он не утолщается.</param>
        public static Button CreateButton(Transform parent, string name, string label, int fontSize, Color color,
            Action onClick, Font font = null)
        {
            var button = CreatePlainButton(parent, name, color, onClick);
            var style = font != null ? FontStyle.Normal : FontStyle.Bold;
            var text = CreateText(button.transform, "Label", label, fontSize, style, LabelColor(color), TextAnchor.MiddleCenter, font);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(10, 0);
            text.rectTransform.offsetMax = new Vector2(-10, 0);
            text.resizeTextMinSize = Mathf.Min(22, fontSize);
            text.resizeTextMaxSize = fontSize;
            text.resizeTextForBestFit = true;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return button;
        }

        private static Color LabelColor(Color fill) => fill == Gold ? DarkInk : TextColor;

        public static void SetActionColor(Button button, Color fill)
        {
            if (button.colors.normalColor == fill) return;
            SetButtonTint(button, fill);
            button.GetComponentInChildren<Text>(true).color = LabelColor(fill);
        }

        /// <summary>Кнопка без подписи — содержимое добавляет вызывающий код.</summary>
        public static Button CreatePlainButton(Transform parent, string name, Color color, Action onClick)
        {
            // Картинка белая, цвет задаёт сама кнопка — так работают подсветка и нажатие.
            var image = new GameObject(name, typeof(RectTransform), typeof(ButtonSurface)).GetComponent<ButtonSurface>();
            image.transform.SetParent(parent, false);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            SetButtonTint(button, color);
            button.onClick.AddListener(() => onClick());
            return button;
        }

        private static void SetButtonTint(Button button, Color color)
        {
            var colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.12f);
            colors.selectedColor = color;
            colors.pressedColor = Color.Lerp(color, Color.black, 0.3f);
            button.colors = colors;
            // Сразу в обычный цвет: иначе кнопка первые кадры плавно темнеет из белого.
            button.targetGraphic.CrossFadeColor(color, 0f, true, true);
        }

        /// <summary>
        /// Ставит элемент относительно точки привязки <paramref name="anchor"/>:
        /// <paramref name="topLeft"/> — смещение левого верхнего угла от неё, <paramref name="size"/> — размер.
        /// </summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
        }

        /// <summary>Ширина полосы прокрутки в координатах 1920×1080: тонкая, но её можно взять пальцем.</summary>
        public const float ScrollbarWidth = 28f;

        /// <summary>Отступ между списком и полосой прокрутки.</summary>
        public const float ScrollbarGap = 16f;

        /// <summary>
        /// Вертикальный прокручиваемый список: колесо мыши, перетаскивание пальцем или мышью, полоса прокрутки
        /// справа (видна, только когда список не помещается). Видимая область растянута на весь объект, полоса
        /// занимает правые <see cref="ScrollbarWidth"/>. Элементы кладутся в <see cref="ScrollRect.content"/>
        /// от его верхнего края; высоту содержимого задаёт <see cref="SetListHeight"/>.
        /// </summary>
        public static ScrollRect CreateScrollList(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(ScrollRect));
            go.transform.SetParent(parent, false);
            var scroll = go.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 60f;

            // Видимая область: прозрачная картинка ловит перетаскивание и между карточками, маска обрезает края.
            var viewport = CreateImage(go.transform, "Viewport", Color.clear);
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportRect = viewport.rectTransform;
            Stretch(viewportRect);
            viewportRect.offsetMax = new Vector2(-(ScrollbarWidth + ScrollbarGap), 0f);
            scroll.viewport = viewportRect;

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewportRect, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            scroll.content = content;

            scroll.verticalScrollbar = CreateScrollbar(go.transform);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        /// <summary>Высота содержимого списка и прокрутка к его началу.</summary>
        public static void SetListHeight(ScrollRect scroll, float height)
        {
            scroll.StopMovement();
            scroll.content.sizeDelta = new Vector2(scroll.content.sizeDelta.x, height);
            scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, 0f);
        }

        /// <summary>Высота списка из <paramref name="count"/> одинаковых элементов с промежутками между ними.</summary>
        public static float ListHeight(int count, float itemHeight, float spacing)
        {
            return count <= 0 ? 0f : count * itemHeight + (count - 1) * spacing;
        }

        private static Scrollbar CreateScrollbar(Transform parent)
        {
            var track = CreateImage(parent, "Scrollbar", PanelColor);
            var rect = track.rectTransform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(ScrollbarWidth, 0f);

            var area = new GameObject("Sliding Area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(rect, false);
            Stretch(area);

            var handle = CreateImage(area, "Handle", Color.white);
            Stretch(handle.rectTransform);

            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            var colors = bar.colors;
            colors.normalColor = colors.selectedColor = Gold;
            colors.highlightedColor = Color.Lerp(Gold, Color.white, 0.2f);
            colors.pressedColor = Color.Lerp(Gold, Color.white, 0.35f);
            bar.colors = colors;
            handle.CrossFadeColor(Gold, 0f, true, true);
            return bar;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            UnityEngine.Object.DontDestroyOnLoad(go);
        }
    }
}
