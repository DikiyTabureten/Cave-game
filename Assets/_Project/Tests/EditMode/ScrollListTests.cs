using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CaveGame.Tests
{
    /// <summary>Прокручиваемый список меню: колесо мыши, перетаскивание пальцем и полоса прокрутки.</summary>
    public class ScrollListTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Root", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void ContentHeight_IsCardsAndGapsBetweenThem()
        {
            Assert.AreEqual(0f, UiFactory.ListHeight(0, 130f, 24f));
            Assert.AreEqual(130f, UiFactory.ListHeight(1, 130f, 24f));
            Assert.AreEqual(3 * 130f + 2 * 24f, UiFactory.ListHeight(3, 130f, 24f));
        }

        [Test]
        public void ScrollList_IsVerticalOnly_WithScrollbar_AndClipping()
        {
            var scroll = UiFactory.CreateScrollList(_root.transform, "List");

            Assert.IsTrue(scroll.vertical);
            Assert.IsFalse(scroll.horizontal);
            Assert.AreEqual(ScrollRect.MovementType.Clamped, scroll.movementType, "не утягивается за края");
            Assert.Greater(scroll.scrollSensitivity, 1f, "колесо мыши прокручивает заметно");

            Assert.IsNotNull(scroll.viewport);
            Assert.IsNotNull(scroll.viewport.GetComponent<RectMask2D>(), "карточки за краем списка не видны");
            // Пустое место между карточками тоже ловит перетаскивание.
            Assert.IsNotNull(scroll.viewport.GetComponent<Image>());

            Assert.IsNotNull(scroll.content);
            Assert.AreEqual(scroll.viewport, scroll.content.parent);
            Assert.AreEqual(1f, scroll.content.pivot.y, "список растёт вниз от верхнего края");

            var bar = scroll.verticalScrollbar;
            Assert.IsNotNull(bar, "есть полоса прокрутки");
            Assert.AreEqual(Scrollbar.Direction.BottomToTop, bar.direction);
            Assert.IsNotNull(bar.handleRect);
            Assert.GreaterOrEqual(((RectTransform)bar.transform).sizeDelta.x, 24f, "полосу можно взять пальцем");
        }

        [Test]
        public void SetListHeight_ResizesContent_AndScrollsToTop()
        {
            var scroll = UiFactory.CreateScrollList(_root.transform, "List");
            scroll.content.anchoredPosition = new Vector2(0f, 300f);

            UiFactory.SetListHeight(scroll, 900f);

            Assert.AreEqual(900f, scroll.content.sizeDelta.y);
            Assert.AreEqual(0f, scroll.content.anchoredPosition.y, "новая вкладка открывается с начала списка");
        }
    }
}
