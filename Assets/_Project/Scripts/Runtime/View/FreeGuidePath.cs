using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Деформирует только подсказку. Решение проверяется по фактическим пересечениям.</summary>
    public sealed class FreeGuidePath
    {
        private readonly FreeKnotSession _game;
        private readonly FreeKnotPattern _pattern;
        private readonly Polyline[] _paths;
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Polyline _cached;
        private Polyline[] _reflected;
        private int _index = -1;
        private Vector2 _end;
        private int _points;
        private float _progress;

        public FreeGuidePath(FreeKnotSession game, KnotLayout layout)
        {
            _game = game;
            _pattern = game.Pattern;
            _paths = game.BuildGuides(layout);
        }

        public Polyline Current()
        {
            if (_game.Return != null) return _game.Return.Lane;
            int n = _game.Crossings.Count;
            int index = n + (_game.Switched ? 1 : 0);
            if (_index == index && _end == _game.End && _points == _game.Points.Count) return _cached;
            bool continuation = _index == index && _points <= _game.Points.Count;
            float advance = Vector2.Distance(_end, _game.End);
            _index = index;
            _points = _game.Points.Count;
            _end = _game.End;
            var path = _paths[index];
            if (_game.Shape != null && n > 0 && _game.Crossings[0].Direction > 0)
            {
                _reflected ??= new Polyline[_paths.Length];
                if (_reflected[index] == null)
                {
                    var points = new Vector2[path.Count];
                    var originY = _paths[0].Start.y;
                    for (int i = 0; i < path.Count; i++)
                        points[i] = new Vector2(path[i].x, 2f * originY - path[i].y);
                    _reflected[index] = new Polyline(points);
                }
                path = _reflected[index];
            }
            int first = _game.Switched ? _game.Split : 0;
            float start = n == first ? (_game.Switched ? _pattern.SecondStart : _pattern.FirstStart)
                : _game.Crossings[n - 1].Later;
            Vector2 origin = n == first ? _game.ActiveStrand.startPath[_game.ActiveStrand.startPath.Count - 1]
                : _game.Crossings[n - 1].Position;
            if (n == first && _game.ActiveStrand.IsMiddleBight) origin = _game.Points[0];
            float walked = Mathf.Max(0, _game.Lengths[_points - 1] - start);
            var offset = origin - path.Start;
            var finish = offset;
            float pivot = path.Length;
            if (_game.CanChoose)
            {
                pivot = Mathf.Max(0, path.Length - 0.45f);
                if (_pattern.External(n))
                {
                    finish = _game.HasSlack && _game.Switched
                        ? MapBranch(n, 0, _game.Split, _game.Other) - path.PointAt(pivot)
                        : Vector2.zero;
                }
                else
                {
                    float earlier = _pattern.Earlier(n);
                    float standing = _game.Switched ? _pattern.SecondStart : _pattern.FirstStart;
                    if (earlier <= standing) finish = Vector2.zero;
                    else if (earlier + 0.25f < _game.Lengths[_points - 1] || n > first)
                        finish = MapBranch(n, first, n, null) - path.PointAt(pivot);
                }
            }
            else if (_game.Changing && _game.HasSlack) finish = Vector2.zero;

            // Поиск рядом с пройденным расстоянием не перескакивает на выход из замкнутой петли.
            float min = continuation ? _progress : Mathf.Max(0, walked * 0.6f - 0.3f);
            float max = continuation ? _progress + advance * 1.6f + 0.05f : walked * 1.35f + 0.2f;
            float progress = path.ClosestDistance(_end - offset, min, max, out _);
            _progress = progress;
            if (progress >= pivot - 0.13f)
                return _cached = new Polyline(new[] { _end, path.End + finish });
            var correction = _end - path.PointAt(progress);
            _buffer.Clear();
            _buffer.Add(_end);
            for (int i = 1; i < path.Count; i++)
            {
                float at = path.DistanceAt(i);
                if (at <= progress) continue;
                float t = Mathf.InverseLerp(progress, pivot, at);
                _buffer.Add(path[i] + Vector2.Lerp(correction, finish, Mathf.SmoothStep(0, 1, t)));
            }
            return _cached = new Polyline(_buffer);
        }

        // Привязываем ветвь образца к участку между теми же перехлёстами игрока.
        private Vector2 MapBranch(int next, int first, int limit, Polyline frozen)
        {
            float at = _pattern.Earlier(next);
            float lo = first == 0 ? _pattern.FirstStart : _pattern.SecondStart;
            float hi = float.PositiveInfinity, from = lo, to = hi;
            for (int i = first; i < limit; i++)
            {
                var hit = _game.Crossings[i];
                if (!_pattern.External(i)) Match(_pattern.Earlier(i), hit.Earlier);
                Match(_pattern.Later(i), hit.Later);
            }
            float distance = float.IsInfinity(hi) ? from + (at - lo) :
                Mathf.Lerp(from, to, Mathf.InverseLerp(lo, hi, at));
            if (frozen != null) return frozen.PointAt(distance);
            var lengths = _game.Lengths;
            if (lengths.Count < 2 || distance > lengths[lengths.Count - 1])
                return (_game.Switched ? _pattern.SecondPath : _pattern.FirstPath).PointAt(at);
            int j = 1;
            while (j < lengths.Count - 1 && lengths[j] < distance) j++;
            return Vector2.Lerp(_game.Points[j - 1], _game.Points[j],
                Mathf.InverseLerp(lengths[j - 1], lengths[j], distance));

            void Match(float sample, float actual)
            {
                if (sample < at && sample > lo) { lo = sample; from = actual; }
                if (sample >= at && sample < hi) { hi = sample; to = actual; }
            }
        }
    }
}
