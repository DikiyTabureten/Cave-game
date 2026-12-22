using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    // Скругляем заливку, оставляя прямоугольную область касания.
    public sealed class ButtonSurface : Image
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            float radius = Mathf.Min(18f, Mathf.Min(rect.width, rect.height) * .25f);
            const int segments = 8;
            mesh.AddVert(rect.center, color, Vector2.zero);
            for (int corner = 0; corner < 4; corner++)
            {
                var center = new Vector2(corner < 2 ? rect.xMax - radius : rect.xMin + radius,
                    corner == 0 || corner == 3 ? rect.yMax - radius : rect.yMin + radius);
                for (int i = 0; i <= segments; i++)
                {
                    float angle = (corner + (float)i / segments) * Mathf.PI * .5f;
                    var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    mesh.AddVert(center + direction * radius, color, Vector2.zero);
                }
            }
            int count = mesh.currentVertCount - 1;
            for (int i = 1; i <= count; i++) mesh.AddTriangle(0, i, i % count + 1);
        }
    }
}
