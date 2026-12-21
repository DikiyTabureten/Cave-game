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
            mesh.Clear();
            var d = _end - _start;
            var control = _start + d * .56f + new Vector2(-d.y, d.x) * .22f;
            var tangent = (_end - control).normalized;
            var normal = new Vector2(-tangent.y, tangent.x);
            Stroke(10, new Color32(255, 246, 208, 235));
            Stroke(5, color);

            void Stroke(float width, Color32 ink)
            {
                Vector2 prev = _start;
                for (int i = 1; i <= 24; i++)
                {
                    float t = i / 24f;
                    var point = (1-t)*(1-t)*_start + 2*t*(1-t)*control + t*t*_end;
                    Segment(prev, point, width * (1 - .25f*t), ink);
                    prev = point;
                }
                Segment(_end, _end - tangent * 21 - normal * 12, width, ink);
                Segment(_end, _end - tangent * 23 + normal * 10, width, ink);
            }

            void Segment(Vector2 a, Vector2 b, float width, Color32 ink)
            {
                var along = (b-a).normalized;
                var side = new Vector2(-along.y, along.x) * (width * .5f);
                int n = mesh.currentVertCount;
                mesh.AddVert(a - along + side, ink, Vector2.zero);
                mesh.AddVert(b + along + side, ink, Vector2.zero);
                mesh.AddVert(b + along - side, ink, Vector2.zero);
                mesh.AddVert(a - along - side, ink, Vector2.zero);
                mesh.AddTriangle(n, n+1, n+2);
                mesh.AddTriangle(n, n+2, n+3);
            }
        }
    }
}
