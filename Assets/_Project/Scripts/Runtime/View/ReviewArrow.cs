using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ReviewArrow : MaskableGraphic
    {
        private Vector2 _start, _end;

        public void Point(Vector2 start, Vector2 target, float clearance)
        {
            var direction = (target - start).normalized;
            _start = start + direction * 38;
            _end = target - direction * clearance;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            float scale = rectTransform.lossyScale.x;
            var pen = new ReviewInk(mesh, scale);
            var d = _end - _start;
            var control = _start + d * .56f + Vector2.Perpendicular(d) * .22f;
            var tangent = (_end - control).normalized;
            var normal = Vector2.Perpendicular(tangent);
            int steps = Mathf.Clamp(Mathf.CeilToInt(2 * Mathf.Sqrt(d.magnitude * scale)), 16, 120);
            Stroke(5, new Color32(255, 246, 208, 255));
            Stroke(2.5f, color);

            void Stroke(float radius, Color32 ink)
            {
                pen.Disc(_start, radius, ink);
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    var a = Vector2.Lerp(_start, control, t);
                    var b = Vector2.Lerp(control, _end, t);
                    pen.Strip(Vector2.Lerp(a, b, t), Vector2.Perpendicular(b-a).normalized,
                        radius * (1 - .25f*t), ink, i == 0);
                }
                pen.Line(_end, _end - tangent * 21 - normal * 12, radius, ink);
                pen.Line(_end, _end - tangent * 23 + normal * 10, radius, ink);
            }
        }
    }
}
