using System.Collections.Generic;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Стиль «тушь + заливка» для картинки карточки: узел, уже нарисованный видами игры (<see cref="KnotCardScene"/>),
    /// один раз переводится в слои <see cref="KnotInkRenderer"/> — тем же кодом, что и верёвка в сцене вязки.
    /// </summary>
    public static class KnotInkStylizer
    {
        // Материал и сетки нужны до конца съёмки, затем их освобождает вызывающий код.
        public static KnotInkRenderer ApplyVector(Transform root, Material material,
            KnotCardImageRenderer.InkStyle ink, float worldPerPixel)
        {
            var shader = Resources.Load<Shader>("VectorRope");
            if (shader == null || !shader.isSupported)
                throw new System.InvalidOperationException("Для съёмки карточек нужен шейдер VectorRope.");
            var renderer = new KnotInkRenderer(root, ink.Style, material, ink.Hatch, ink.Lay, worldPerPixel, shader);
            try
            {
                renderer.Sync();
                return renderer;
            }
            catch
            {
                renderer.Dispose();
                throw;
            }
        }

        /// <param name="lineMaterial">Материал контура и блика; null — материал исходной линии.</param>
        /// <param name="hatchMaterial">Материал с ink_hatch; null — материал исходной линии.</param>
        /// <param name="layMaterial">Материал с rope_lay; null — материал исходной линии.</param>
        /// <param name="worldPerPixel">Размер пикселя картинки в мировых единицах: для контура опор в пикселях.</param>
        public static IReadOnlyList<KnotInkRenderer.Layered> Apply(Transform root, KnotInkStyle style, Material lineMaterial,
            Material hatchMaterial, Material layMaterial, float worldPerPixel)
        {
            var renderer = new KnotInkRenderer(root, style, lineMaterial, hatchMaterial, layMaterial, worldPerPixel);
            renderer.Sync();
            return renderer.Styled;
        }
    }
}
