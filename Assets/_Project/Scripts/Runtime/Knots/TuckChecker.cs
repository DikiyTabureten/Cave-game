using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// «Продеть под витки»: ход по точкам сразу после обмотки, который должен пройти внутри витков — между ними
    /// и обмотанной линией. В виде сверху это значит: след обмотки пересекается там, где виток лежит НАД линией,
    /// и не дальше <c>tuckCorridor</c> от неё (сверх полуширины пучка). Пересечь виток дальше от линии — пройти
    /// поверх него: шаг проваливается. Шаг засчитывается, когда пройден весь путь и под каждым витком.
    /// Пересечения с нижними половинами витков (они под линией) не учитываются: конец лежит над ними.
    /// </summary>
    public sealed class TuckChecker : IJoinedPathChecker
    {
        // Стык со следом: начало и конец следа обмотки — не витки.
        private const float JointSkip = 0.1f;

        private readonly TraceChecker _trace;
        private readonly string _strandId;
        private readonly float _corridor;
        private readonly List<WrapCrossing> _crossings = new List<WrapCrossing>();

        private WrapRecord _wrap;
        // Для каждого пересечения обмотки с линией — где оно вдоль следа.
        private float[] _trailDistances;
        // Какие витки уже пройдены снизу (по номеру витка).
        private bool[] _passed;
        private Vector2 _last;
        private bool _hasLast;

        public TuckChecker(TraceChecker trace, string strandId, float corridor)
        {
            _trace = trace;
            _strandId = strandId;
            _corridor = corridor;
        }

        public Polyline Path => _trace.Path;
        public float Distance => _trace.Distance;
        public float Tolerance => _trace.Tolerance;
        public float JoinFrom => _trace.JoinFrom;
        public float JoinLength => _trace.JoinLength;
        public float DataDistance(float pathDistance) => _trace.DataDistance(pathDistance);
        public bool IsDeviating { get; private set; }

        /// <summary>Перехлёсты с витками по порядку вдоль хода: расстояние — вдоль пути шага, слой — всегда «под».</summary>
        public IReadOnlyList<WrapCrossing> Crossings => _crossings;

        /// <summary>Сколько витков нужно пройти снизу; 0 — обмотки перед шагом нет.</summary>
        public int WrapCount => _passed?.Length ?? 0;

        public void Begin(RopeState state)
        {
            _trace.Begin(state);
            IsDeviating = false;
            _hasLast = false;
            _crossings.Clear();
            _wrap = state?.LastWrap(_strandId);
            if (_wrap == null)
            {
                _passed = null;
                return;
            }

            var trail = _wrap.Trail;
            _trailDistances = new float[_wrap.Crossings.Count];
            for (int i = 0; i < _trailDistances.Length; i++)
            {
                _trailDistances[i] = trail.ClosestDistance(_wrap.Crossings[i].Position, 0f, trail.Length, out _);
            }
            _passed = new bool[_wrap.Turns];
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            var status = _trace.OnPointer(sample);
            IsDeviating = _trace.IsDeviating;
            if (_wrap == null) return status;

            if (sample.Phase != PointerPhase.Moved || _trace.IsDeviating)
            {
                // Взяли заново или ушли с пути: отрезок через эти точки — не движение конца.
                _hasLast = false;
                return status;
            }

            Vector2 position = sample.Position;
            if (_hasLast)
            {
                foreach (var (distance, point) in _wrap.Trail.FindIntersections(_last, position))
                {
                    if (!PassUnder(distance, point))
                    {
                        IsDeviating = true;
                        return StepStatus.Failed;
                    }
                }
            }
            _last = position;
            _hasLast = true;

            if (status == StepStatus.Completed && !AllPassed())
            {
                // Дошли до конца пути, но не через все витки.
                IsDeviating = true;
                return StepStatus.Failed;
            }
            return status;
        }

        /// <summary>Пересекли след обмотки в точке <paramref name="point"/>. false — прошли поверх витка.</summary>
        private bool PassUnder(float trailDistance, Vector2 point)
        {
            var trail = _wrap.Trail;
            if (trailDistance < JointSkip || trailDistance > trail.Length - JointSkip) return true;

            _wrap.Line.ClosestDistance(point, 0f, _wrap.Line.Length, out float gap);
            if (gap > _wrap.Target.HalfWidth + _corridor) return false;

            // Какой половине какого витка принадлежит это место следа: ближайшее вдоль следа пересечение с линией.
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < _trailDistances.Length; i++)
            {
                float d = Mathf.Abs(_trailDistances[i] - trailDistance);
                if (d < best)
                {
                    best = d;
                    nearest = i;
                }
            }
            if (nearest < 0 || !_wrap.Crossings[nearest].IsOver) return true;

            int turn = nearest / 2;
            if (turn >= _passed.Length || _passed[turn]) return true;
            _passed[turn] = true;
            _crossings.Add(new WrapCrossing(Path.ClosestDistance(point, 0f, Path.Length, out _), point, false));
            return true;
        }

        private bool AllPassed()
        {
            foreach (bool passed in _passed)
            {
                if (!passed) return false;
            }
            return true;
        }
    }
}
