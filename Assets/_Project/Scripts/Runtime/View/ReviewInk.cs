using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    // Мягкая кромка в один экранный пиксель без зависимости от MSAA камеры.
    internal readonly struct ReviewInk
    {
        private readonly VertexHelper _mesh;
        private readonly float _edge;

        public ReviewInk(VertexHelper mesh, float scale)
        {
            _mesh = mesh;
            _edge = .65f / Mathf.Max(.01f, scale);
            mesh.Clear();
        }

        private void Vertex(Vector2 p, Color32 c) => _mesh.AddVert(p, c, Vector2.zero);

        private void Join(int n, int stride)
        {
            _mesh.AddTriangle(n - stride, n, n + 1);
            _mesh.AddTriangle(n - stride, n + 1, n - stride + 1);
        }

        public void Disc(Vector2 center, float radius, Color32 ink)
        {
            int start = _mesh.currentVertCount;
            Vertex(center, ink);
            var clear = ink;
            clear.a = 0;
            int count = Mathf.Clamp(Mathf.CeilToInt(11 * Mathf.Sqrt(radius / _edge)), 16, 160);
            for (int i = 0; i <= count; i++)
            {
                float a = i * 2 * Mathf.PI / count;
                var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                int n = _mesh.currentVertCount;
                Vertex(center + dir * Mathf.Max(0, radius - _edge), ink);
                Vertex(center + dir * (radius + _edge), clear);
                if (i == 0) continue;
                _mesh.AddTriangle(start, n - 2, n);
                Join(n, 2);
            }
        }

        public void Strip(Vector2 p, Vector2 normal, float radius, Color32 ink, bool first)
        {
            int n = _mesh.currentVertCount;
            var clear = ink;
            clear.a = 0;
            var inner = normal * Mathf.Max(0, radius - _edge);
            var outer = normal * (radius + _edge);
            Vertex(p - outer, clear);
            Vertex(p - inner, ink);
            Vertex(p + inner, ink);
            Vertex(p + outer, clear);
            if (!first)
                for (int j = 0; j < 3; j++) Join(n + j, 4);
        }

        public void Line(Vector2 a, Vector2 b, float radius, Color32 color)
        {
            var normal = Vector2.Perpendicular(b - a).normalized;
            Strip(a, normal, radius, color, true);
            Strip(b, normal, radius, color, false);
            Disc(a, radius, color);
            Disc(b, radius, color);
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int n = _mesh.currentVertCount;
            Vertex(a, color);
            Vertex(b, color);
            Vertex(c, color);
            _mesh.AddTriangle(n, n+1, n+2);
        }
    }
}
