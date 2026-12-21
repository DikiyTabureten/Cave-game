using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    // Круглые метки тропы и звёзды не зависят от наличия символов в шрифте.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CampMark : MaskableGraphic
    {
        public bool star;

        public static Rect Caption(Vector2 center) => new Rect(center.x - 161, center.y + 68, 322, 58);

        public static bool AllowsDot(Vector2 center, Vector2 point)
        {
            var dot = new Rect(point.x - 5, point.y - 5, 10, 10);
            var stars = new Rect(center.x - 52, center.y - 103, 104, 36);
            return !dot.Overlaps(Caption(center)) && !dot.Overlaps(stars);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            int count = star ? 10 : 48;
            float radius = Mathf.Min(rect.width, rect.height) * .5f;
            mesh.AddVert(rect.center, color, Vector2.zero);
            for (int i = 0; i < count; i++)
            {
                float a = 2 * Mathf.PI * i / count;
                float r = star && i % 2 == 1 ? radius * .48f : radius;
                mesh.AddVert(rect.center + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r, color, Vector2.zero);
            }
            for (int i = 0; i < count; i++) mesh.AddTriangle(0, i + 1, (i + 1) % count + 1);
        }
    }
}
