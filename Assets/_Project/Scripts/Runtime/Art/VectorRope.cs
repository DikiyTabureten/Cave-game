using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    // Два пакета геометрии: основная верёвка под опорами и мостики над ними.
    // Линии игры остаются источником пути, цвета и порядка наложения.
    internal sealed class VectorRope : System.IDisposable
    {
        private sealed class Strand
        {
            public LineRenderer Source;
            public Vector3[] Points = new Vector3[16];
            public int Count, Order;
            public float Width, Length;
            public Color32 Color;
            public bool Top => Order >= KnotSorting.CrossingShadowOrder(0);
            public Vector3 Start => Points[0];
            public Vector3 End => Points[Count - 1];

            public bool Read(Transform root, ref Vector3[] buffer)
            {
                var line = Source;
                int n = line && line.enabled && line.gameObject.activeInHierarchy ? line.positionCount : 0;
                if (n < 2 || line.widthMultiplier <= 0)
                {
                    bool hide = Count > 0;
                    Count = 0;
                    return hide;
                }
                if (buffer.Length < n) buffer = new Vector3[Mathf.NextPowerOfTwo(n)];
                if (Points.Length <= n) Points = new Vector3[Mathf.NextPowerOfTwo(n + 1)];
                line.GetPositions(buffer);
                var matrix = root.worldToLocalMatrix;
                if (!line.useWorldSpace) matrix *= line.transform.localToWorldMatrix;
                Color32 color = line.startColor;
                bool changed = Order != line.sortingOrder || Width != line.widthMultiplier ||
                    Color.r != color.r || Color.g != color.g || Color.b != color.b || Color.a != color.a;
                Order = line.sortingOrder;
                Width = line.widthMultiplier;
                Color = color;
                Length = 0;
                int used = 0;
                int count = line.loop ? n + 1 : n;
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = matrix.MultiplyPoint3x4(buffer[i == n ? 0 : i]);
                    if (used > 0)
                    {
                        float distance = Vector3.Distance(p, Points[used - 1]);
                        if (distance < .00001f) continue;
                        Length += distance;
                    }
                    changed |= !Points[used].Equals(p);
                    Points[used++] = p;
                }
                int previous = Count;
                Count = used < 2 ? 0 : used;
                return changed || previous != Count;
            }
        }

        private readonly Transform _root;
        private readonly Material _material;
        private readonly Mesh _rope, _bridges;
        private readonly List<Strand> _sources = new List<Strand>();
        private readonly List<Strand> _body = new List<Strand>(), _tops = new List<Strand>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector4> _uv = new List<Vector4>();
        private readonly List<Vector2> _ends = new List<Vector2>();
        private readonly List<Vector4> _pattern = new List<Vector4>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _indices = new List<int>();
        private Vector3[] _buffer = new Vector3[128];

        public VectorRope(Transform root, Shader shader)
        {
            _root = root;
            _material = new Material(shader) { name = "Vector Rope" };
            _rope = Create("VectorRope", KnotInkStyle.SortingOrder(KnotSorting.RopeOrder, KnotInkStyle.Layer.Fill));
            _bridges = Create("VectorBridges", KnotInkStyle.SortingOrder(KnotSorting.CrossingTopOrder(0), KnotInkStyle.Layer.Fill));
        }

        private Mesh Create(string name, int order)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root, false);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        public void Add(LineRenderer source)
        {
            source.forceRenderingOff = true;
            _sources.Add(new Strand { Source = source });
        }

        public void Sync()
        {
            bool dirty = false;
            foreach (var s in _sources) dirty |= s.Read(_root, ref _buffer);
            if (!dirty) return;
            _body.Clear();
            _tops.Clear();
            foreach (var s in _sources)
                if (s.Count > 1) (s.Top ? _tops : _body).Add(s);
            _tops.Sort((a,b) => a.Order.CompareTo(b.Order));
            // Контуры лежат под всеми цветными секциями, без тёмных швов на стыках.
            foreach (var s in _body) Draw(s, 0, Vector2.zero, 0);
            foreach (var s in _body)
            {
                var ends = new Vector2(Exposed(s, true), Exposed(s, false));
                Draw(s, 1, ends, 0);
            }
            Upload(_rope);
            foreach (var s in _tops)
            {
                float phase = Phase(s);
                Draw(s, 0, Vector2.zero, phase);
                Draw(s, 1, Vector2.zero, phase);
            }
            Upload(_bridges);
        }

        private float Exposed(Strand s, bool start)
        {
            Vector3 p = start ? s.Start : s.End;
            float tolerance = .25f * s.Width * s.Width;
            foreach (var other in _body)
            {
                if ((other != s || !start) && (p - other.Start).sqrMagnitude < tolerance) return 0;
                if ((other != s || start) && (p - other.End).sqrMagnitude < tolerance) return 0;
            }
            return 1;
        }

        // Мостик — повторный рисунок отрезка основной линии. Отсчёт узора берём с неё.
        private float Phase(Strand top)
        {
            float best = top.Width * top.Width, phase = 0;
            var forward = (top.Points[1] - top.Start).normalized;
            foreach (var s in _body)
            {
                float distance = 0;
                for (int i = 1; i < s.Count; i++)
                {
                    var d = s.Points[i] - s.Points[i-1];
                    float length = d.magnitude;
                    var delta = top.Start - s.Points[i-1];
                    float t = Mathf.Clamp01(Vector3.Dot(delta, d) / d.sqrMagnitude);
                    float error = (delta - d*t).sqrMagnitude;
                    if (error < best && Vector3.Dot(d, forward) > .5f * length)
                    {
                        best = error;
                        phase = (distance + length*t) / s.Width;
                        if (error < 1e-10f) return phase;
                    }
                    distance += length;
                }
            }
            return phase;
        }

        // UV0: пройденная длина, поперечная координата, длина участка, слой.
        // Все расстояния выражены в диаметрах, поэтому шаг оплётки не зависит от числа точек.
        private void Draw(Strand s, int layer, Vector2 ends, float phase)
        {
            int first = _vertices.Count;
            float w = s.Width, length = s.Length / w;
            var pattern = new Vector4(phase, s.Top ? 1 : 0, 0, 0);
            float extent = layer == 0 ? 1.12f : .59f;
            Vector3 dir = (s.Points[1] - s.Start).normalized;
            Vector3 normal = new Vector3(-dir.y, dir.x);
            if (!s.Top) Pair(s.Start - dir * (w * extent), normal, -extent);
            Pair(s.Start, normal, 0);
            float along = 0;
            for (int i = 1; i < s.Count-1; i++)
            {
                var p = s.Points[i];
                along += Vector3.Distance(p, s.Points[i-1]) / w;
                dir = (s.Points[i+1] - p).normalized;
                var next = new Vector3(-dir.y, dir.x);
                float dot = Vector3.Dot(normal, next);
                if (dot < -.5f)
                {
                    Pair(p, normal, along);
                    Pair(p, next, along);
                }
                else Pair(p, (normal + next) / (1 + dot), along);
                normal = next;
            }
            Pair(s.End, normal, length);
            if (!s.Top) Pair(s.End + dir * (w * extent), normal, length + extent);

            void Pair(Vector3 p, Vector3 side, float x)
            {
                int n = _vertices.Count;
                pattern.z = side.x;
                pattern.w = side.y;
                for (int j = -1; j <= 1; j += 2)
                {
                    _vertices.Add(p + side * (w * extent * j));
                    _uv.Add(new Vector4(x, extent * j, length, layer));
                    _ends.Add(ends);
                    _pattern.Add(pattern);
                    _colors.Add(s.Color);
                }
                if (n == first) return;
                _indices.Add(n-2); _indices.Add(n-1); _indices.Add(n);
                _indices.Add(n); _indices.Add(n-1); _indices.Add(n+1);
            }
        }

        private void Upload(Mesh mesh)
        {
            mesh.Clear();
            if (_vertices.Count == 0) return;
            if (_vertices.Count > 65535 && mesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv);
            mesh.SetUVs(1, _ends);
            mesh.SetUVs(2, _pattern);
            mesh.SetTriangles(_indices, 0);
            _vertices.Clear(); _colors.Clear(); _indices.Clear();
            _uv.Clear(); _ends.Clear(); _pattern.Clear();
        }

        public void Dispose()
        {
            Release(_rope);
            Release(_bridges);
            Release(_material);
        }

        private static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
