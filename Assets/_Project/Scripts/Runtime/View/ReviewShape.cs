using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ReviewShape : MaskableGraphic
    {
        public enum Shape { Disc, Echo, Ring, Paper }
        public Shape Kind { get; set; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            float scale = Mathf.Max(.01f, rectTransform.lossyScale.x);
            var pen = new ReviewInk(mesh, scale);
            var rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * .5f;
            switch (Kind)
            {
                case Shape.Echo:
                    DrawEcho(pen, rect.center, radius / 60);
                    break;
                case Shape.Ring:
                    Ring(6.5f / scale, Color.white);
                    Ring(3.5f / scale, color);
                    break;
                case Shape.Paper:
                    pen.Triangle(rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, color);
                    pen.Triangle(rect.min, new Vector2(rect.xMax, rect.yMin), rect.max, color);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 Corner(int j) => new Vector2(j % 4 < 2 ? rect.xMin : rect.xMax,
                            j == 1 || j == 2 ? rect.yMax : rect.yMin);
                        pen.Line(Corner(i), Corner(i+1), 1 / scale, color);
                    }
                    break;
                default:
                    pen.Disc(rect.center, radius, color);
                    break;
            }

            void Ring(float halfWidth, Color32 ink)
            {
                int count = Mathf.Clamp(Mathf.CeilToInt(12 * Mathf.Sqrt(radius * scale)), 48, 192);
                for (int i = 0; i <= count; i++)
                {
                    float a = i * 2 * Mathf.PI / count;
                    var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    pen.Strip(rect.center + dir * radius, dir, halfWidth, ink, i == 0);
                }
            }
        }

        private static void DrawEcho(ReviewInk pen, Vector2 center, float s)
        {
            var ink = new Color32(41, 31, 25, 255);
            var fur = new Color32(91, 75, 61, 255);
            var gold = new Color32(233, 169, 50, 255);
            Vector2 P(float x, float y) => center + new Vector2(x, -y + 5) * s;
            void Line(Vector2 a, Vector2 b) => pen.Line(a, b, 2.5f * s, ink);
            void Dome(float width, float height, Color32 fill)
            {
                var prev = P(-width, 0);
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * Mathf.PI / 48;
                    var p = P(-width * Mathf.Cos(a), height * Mathf.Sin(a));
                    if (i > 0) pen.Triangle(P(0, 0), prev, p, fill);
                    prev = p;
                }
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * Mathf.PI / 48;
                    var p = P(-width * Mathf.Cos(a), height * Mathf.Sin(a));
                    var normal = new Vector2(-height * Mathf.Cos(a), width * Mathf.Sin(a)).normalized;
                    pen.Strip(p, normal, 2.5f * s, ink, i == 0);
                }
            }

            for (int d = -1; d <= 1; d += 2)
            {
                var tip = P(47*d, -57);
                var outer = P(36*d, 0);
                var inner = P(9*d, -24);
                pen.Triangle(tip, outer, inner, fur);
                Line(tip, outer);
                Line(tip, inner);
            }
            Dome(37, 46, fur);
            Dome(43, -38, gold);
            Line(P(-49, 0), P(49, 0));
            pen.Disc(P(0, -33), 15.5f*s, ink);
            pen.Disc(P(0, -33), 10.5f*s, new Color32(255, 241, 188, 255));
            for (int d = -1; d <= 1; d += 2)
            {
                Line(P(26*d, 8), P(9*d, 14));
                pen.Disc(P(16*d, 21), 8*s, ink);
                pen.Disc(P(16*d, 21), 6*s, new Color32(243, 196, 105, 255));
                Line(P(16*d, 20), P(16*d, 22));
            }
            Line(P(-4, 32), P(4, 32));
            pen.Disc(P(0, 34), 3*s, ink);
        }
    }
}
