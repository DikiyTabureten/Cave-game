using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class BackgroundFitterTests
    {
        private const float OrthoSize = 5f;
        private const float Eps = 1e-4f;

        // Фон 1920×1080 при PPU = 1080 / (2 · orthoSize) по высоте ровно равен кадру.
        private static readonly Vector2 Sprite = new Vector2(1920f, 1080f) / BackgroundImport.PixelsPerUnit(1080, OrthoSize);

        private static Vector2 View(float aspect) => new Vector2(2f * OrthoSize * aspect, 2f * OrthoSize);

        [Test]
        public void PixelsPerUnit_FollowsCameraSize()
        {
            Assert.AreEqual(100f, BackgroundImport.PixelsPerUnit(1080, 5.4f), Eps);
            Assert.AreEqual(108f, BackgroundImport.PixelsPerUnit(1080, 5f), Eps);
        }

        [Test]
        public void Wide16x9_ScaleOne_ExactlyCoversFrame()
        {
            var view = View(16f / 9f);
            float scale = BackgroundFitter.CoverScale(view, Sprite);

            Assert.AreEqual(1f, scale, Eps);
            Assert.AreEqual(view.x, Sprite.x * scale, Eps);
            Assert.AreEqual(view.y, Sprite.y * scale, Eps);
        }

        [TestCase(9f / 19.5f, false)] // телефон в портрете: ровно по высоте, по ширине с запасом
        [TestCase(21f / 9f, true)]    // сверхширокий: ровно по ширине, по высоте с запасом
        public void OtherAspects_CoverWholeFrame(float aspect, bool exactByWidth)
        {
            var view = View(aspect);
            float scale = BackgroundFitter.CoverScale(view, Sprite);
            var covered = Sprite * scale;

            Assert.GreaterOrEqual(covered.x, view.x - Eps);
            Assert.GreaterOrEqual(covered.y, view.y - Eps);

            if (exactByWidth)
            {
                Assert.AreEqual(view.x, covered.x, Eps);
                Assert.Greater(covered.y, view.y + Eps);
            }
            else
            {
                Assert.AreEqual(view.y, covered.y, Eps);
                Assert.Greater(covered.x, view.x + Eps);
            }
        }

        [Test]
        public void DegenerateSprite_ReturnsOne()
        {
            Assert.AreEqual(1f, BackgroundFitter.CoverScale(View(16f / 9f), Vector2.zero), Eps);
        }
    }
}
