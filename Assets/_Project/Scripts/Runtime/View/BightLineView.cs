using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Прядь-петля: вместо одной линии — две параллельные и полукруг на кончике (<see cref="BightGeometry"/>).
    /// </summary>
    public sealed class BightLineView
    {
        private const int CapSegments = BightGeometry.DefaultCapSegments;

        private readonly float _halfGap;
        private readonly LineRenderer _left;
        private readonly LineRenderer _right;
        private readonly LineRenderer _cap;
        private readonly List<Vector2> _centerline = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];

        /// <param name="halfGap">Расстояние от осевой до каждой из линий.</param>
        /// <param name="flatEnds">Плоские торцы: для тени, у которой круглые торцы торчали бы по бокам.</param>
        public BightLineView(Transform parent, string name, Material material, float width, float halfGap, Color color,
            int sortingOrder, bool flatEnds = false)
        {
            _halfGap = halfGap;
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            _left = LineFactory.Create(root, "Left", material, width, color, sortingOrder);
            _right = LineFactory.Create(root, "Right", material, width, color, sortingOrder);
            _cap = LineFactory.Create(root, "Cap", material, width, color, sortingOrder);
            if (flatEnds) _left.numCapVertices = _right.numCapVertices = 0;
        }

        /// <summary>Рисует петлю вдоль участка [from, to] осевой.</summary>
        /// <param name="showCap">Рисовать полукруг на конце участка: только там, где сейчас вершина изгиба.</param>
        public void Render(Polyline centerline, float from, float to, bool showCap = true)
        {
            from = Mathf.Max(0f, from);
            to = Mathf.Min(centerline.Length, to);
            bool visible = to - from > 0.01f;
            _left.enabled = _right.enabled = visible;
            _cap.enabled = visible && showCap;
            if (!visible) return;

            centerline.CopyRange(from, to, _centerline);
            var bight = BightGeometry.Build(_centerline, _halfGap, CapSegments);
            LineFactory.SetPoints(_left, bight.Left, ref _positions);
            LineFactory.SetPoints(_right, bight.Right, ref _positions);
            if (showCap) LineFactory.SetPoints(_cap, bight.Cap, ref _positions);
        }

        public void SetColor(Color color)
        {
            LineFactory.SetColor(_left, color);
            LineFactory.SetColor(_right, color);
            LineFactory.SetColor(_cap, color);
        }

        public void Hide()
        {
            _left.enabled = _right.enabled = _cap.enabled = false;
        }
    }
}
