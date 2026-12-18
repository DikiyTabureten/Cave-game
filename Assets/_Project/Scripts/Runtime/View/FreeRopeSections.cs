using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Один цвет на инструкцию. Границы берутся из принятых ответов, включая отмену.</summary>
    internal sealed class FreeRopeSections
    {
        private readonly FreeKnotSession _game;
        private readonly KnotVisualSettings _settings;
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private readonly List<BightLineView> _folds = new List<BightLineView>();
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[128];
        private int _used, _foldCount;

        public FreeRopeSections(FreeKnotSession game, KnotVisualSettings settings, LineRenderer first)
        {
            _game = game;
            _settings = settings;
            _lines.Add(first);
        }

        public void Hide()
        {
            foreach (var line in _lines) line.enabled = false;
            foreach (var fold in _folds) fold.Hide();
        }

        public void Draw(Polyline path, bool second, bool folded, float offset = 0f)
        {
            Hide();
            _used = _foldCount = 0;
            int split = _game.HasReturn ? _game.PrimaryCount : _game.Split;
            int first = second ? split : 0;
            int end = _game.Crossings.Count;
            if (!second && split >= 0) end = Mathf.Min(split, end);
            int hint = _game.HintAt(first, second);
            float start = 0;
            for (int i = first; i < end; i++)
            {
                float at = _game.Crossings[i].Later + offset;
                if (at >= path.Length) break;
                int next = _game.HintAt(i + 1, second);
                if (next == hint) continue;
                Section(path, start, at, hint, folded, false);
                start = at;
                hint = next;
            }
            Section(path, start, path.Length, hint, folded, true);
        }

        private void Section(Polyline path, float from, float to, int hint, bool folded, bool last)
        {
            if (to <= from) return;
            var source = _lines[0];
            Color color = _settings.SegmentColor(hint);
            if (folded)
            {
                if (_foldCount == _folds.Count)
                    _folds.Add(new BightLineView(source.transform.parent, "FreeFold_" + _foldCount,
                        source.sharedMaterial, _settings.ropeWidth, _game.MovingBight.bightHalfGap,
                        color, KnotSorting.RopeOrder));
                var fold = _folds[_foldCount++];
                fold.SetColor(color);
                fold.Render(path, from, to, last);
                return;
            }
            if (_used == _lines.Count)
                _lines.Add(LineFactory.Create(source.transform.parent, source.name + "_" + _used,
                    source.sharedMaterial, _settings.ropeWidth, color, KnotSorting.RopeOrder));
            var line = _lines[_used++];
            line.enabled = true;
            LineFactory.SetColor(line, color);
            path.CopyRange(from, to, _buffer);
            LineFactory.SetPoints(line, _buffer, ref _positions);
        }
    }
}
