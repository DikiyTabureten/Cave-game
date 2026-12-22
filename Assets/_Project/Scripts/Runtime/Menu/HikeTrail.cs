using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    // Один меш для всего пунктира. Координаты отсчитываются от левого верхнего угла.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HikeTrail : MaskableGraphic
    {
        private Vector2[] _stops;
        private int _reached;
        private float _visibleLength = float.PositiveInfinity;
        private float _drawn;

        public void Reveal() => StartCoroutine(Trace());

        private System.Collections.IEnumerator Trace()
        {
            for (float time = 0; time < 3; time += Time.unscaledDeltaTime)
            {
                _visibleLength = time * 850;
                SetVerticesDirty();
                yield return null;
            }
            _visibleLength = float.PositiveInfinity;
            SetVerticesDirty();
        }

        public void SetRoute(Vector2[] stops, int reached)
        {
            _stops = stops;
            _reached = reached;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_stops == null) return;
            _drawn = 0;
            Curve(mesh, 1, _stops[0], new Vector2(424, 408), new Vector2(473, 300), _stops[1]);
            Curve(mesh, 2, _stops[1], new Vector2(925, 318), new Vector2(966, 378), _stops[2]);
            var bend = new Vector2(1210, 505);
            Curve(mesh, 3, _stops[2], new Vector2(1442, 374), new Vector2(1405, 494), bend);
            Curve(mesh, 3, bend, new Vector2(1015, 516), new Vector2(937, 533), _stops[3]);
            Curve(mesh, 4, _stops[3], new Vector2(875, 715), new Vector2(614, 594), _stops[4]);
        }

        private void Curve(VertexHelper mesh, int destination, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            bool reached = destination <= _reached;
            Color32 tint = reached ? new Color32(255, 196, 96, 255) : new Color32(161, 185, 195, 255);
            float interval = reached ? 24 : 18;
            float distance = 0;
            Vector2 previous = a;
            for (int i = 1; i <= 160; i++)
            {
                float t = i / 160f, u = 1 - t;
                var point = u*u*u*a + 3*u*u*t*b + 3*u*t*t*c + t*t*t*d;
                var step = point - previous;
                previous = point;
                float length = step.magnitude;
                _drawn += length;
                if (_drawn > _visibleLength) return;
                distance += length;
                if (distance < interval) continue;
                distance -= interval;
                var position = new Vector2(point.x, -point.y);
                var axis = new Vector2(step.x, -step.y).normalized;
                Dash(mesh, position, axis, reached ? 5 : 2, 5, new Color32(10, 23, 30, 145));
                Dash(mesh, position, axis, reached ? 4 : 1, 3.5f, tint);
            }
        }

        private static void Dash(VertexHelper mesh, Vector2 center, Vector2 axis, float halfLength, float radius, Color32 tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            for (int i = 0; i < 14; i++)
            {
                float angle = Mathf.PI * ((i % 7) / 6f + i / 7);
                var offset = axis * (i < 7 ? halfLength : -halfLength);
                offset += radius * (Mathf.Sin(angle) * axis + Mathf.Cos(angle) * Vector2.Perpendicular(axis));
                mesh.AddVert(center + offset, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 14);
            }
        }
    }
}
