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
        public BightLineView(Transform parent, Material material, float width, float halfGap, Color color, int sortingOrder)
        {
            _halfGap = halfGap;
            var root = new GameObject("Bight").transform;
            root.SetParent(parent, false);
            _left = LineFactory.Create(root, "Left", material, width, color, sortingOrder);
            _right = LineFactory.Create(root, "Right", material, width, color, sortingOrder);
            _cap = LineFactory.Create(root, "Cap", material, width, color, sortingOrder);
        }

        /// <summary>Рисует петлю вдоль участка [from, to] осевой.</summary>
        public void Render(Polyline centerline, float from, float to)
        {
            bool visible = to - from > 0.01f;
            _left.enabled = _right.enabled = _cap.enabled = visible;
            if (!visible) return;

            centerline.CopyRange(from, to, _centerline);
            var bight = BightGeometry.Build(_centerline, _halfGap, CapSegments);
            LineFactory.SetPoints(_left, bight.Left, ref _positions);
            LineFactory.SetPoints(_right, bight.Right, ref _positions);
            LineFactory.SetPoints(_cap, bight.Cap, ref _positions);
        }
    }
}
