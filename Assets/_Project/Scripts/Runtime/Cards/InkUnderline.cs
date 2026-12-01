using UnityEngine;
using UnityEngine.UI;

namespace CaveGame.Cards
{
    /// <summary>
    /// Тонкая неровная линия, «проведённая от руки», на всю ширину своего прямоугольника, по его центру.
    /// Форма постоянная (без случайности), толщина чуть гуляет, концы сужаются.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InkUnderline : MaskableGraphic
    {
        private const int Segments = 32;

        [SerializeField] private float thickness = 3f;
        [SerializeField] private float wobble = 1.5f;

        public void Configure(float lineThickness, float lineWobble)
        {
            thickness = lineThickness;
            wobble = lineWobble;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0f) return;

            Color32 c = color;
            for (int i = 0; i <= Segments; i++)
            {
                float k = (float)i / Segments;
                float x = rect.xMin + rect.width * k;
                // Две синусоиды разной частоты — линия плавно «плывёт», без зубцов.
                float y = rect.center.y + wobble * (Mathf.Sin(k * 7.3f + 0.4f) + 0.6f * Mathf.Sin(k * 17.1f + 1.9f)) * 0.6f;
                // Нажим: тоньше на концах, чуть гуляет посередине.
                float taper = Mathf.Clamp01(Mathf.Min(k, 1f - k) * 8f);
                float half = thickness * 0.5f * Mathf.Lerp(0.35f, 1f, taper) * (1f + 0.15f * Mathf.Sin(k * 11.7f));

                vh.AddVert(new Vector3(x, y - half), c, Vector2.zero);
                vh.AddVert(new Vector3(x, y + half), c, Vector2.zero);
                if (i > 0)
                {
                    int v = i * 2;
                    vh.AddTriangle(v - 2, v - 1, v + 1);
                    vh.AddTriangle(v - 2, v + 1, v);
                }
            }
        }
    }
}
