using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Знаковый угол поворота кончика вокруг центра: сумма приращений с корректным переходом через ±180°.
    /// Учитываются только точки в кольце [minRadius; maxRadius]. В Unity ось Y смотрит вверх,
    /// поэтому «по часовой» на экране — отрицательный угол.
    /// </summary>
    public sealed class TurnAccumulator
    {
        private readonly Vector2 _center;
        private readonly float _minRadius;
        private readonly float _maxRadius;
        private float _lastAngle;
        private bool _hasLast;

        public TurnAccumulator(Vector2 center, float minRadius, float maxRadius)
        {
            _center = center;
            _minRadius = minRadius;
            _maxRadius = maxRadius;
        }

        /// <summary>Накопленный угол в градусах: плюс — против часовой, минус — по часовой.</summary>
        public float Turn { get; private set; }

        /// <summary>Накопленный угол в нужную сторону: плюс — в сторону <paramref name="clockwise"/>.</summary>
        public float TurnToward(bool clockwise) => clockwise ? -Turn : Turn;

        public void Reset()
        {
            Turn = 0f;
            _hasLast = false;
        }

        /// <summary>Отпустили или взяли заново: следующий угол не продолжает старую дугу.</summary>
        public void Break()
        {
            _hasLast = false;
        }

        /// <summary>Добавляет точку. false — точка вне кольца: она не учитывается, и дуга через неё не продолжается.</summary>
        public bool Add(Vector2 position)
        {
            Vector2 offset = position - _center;
            float radius = offset.magnitude;
            if (radius < _minRadius || radius > _maxRadius)
            {
                _hasLast = false;
                return false;
            }

            float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            if (_hasLast) Turn += Mathf.DeltaAngle(_lastAngle, angle);
            _lastAngle = angle;
            _hasLast = true;
            return true;
        }
    }
}
