using System.Collections.Generic;
using UnityEngine;
using Crossing = CaveGame.FreeKnotSession.Crossing;

namespace CaveGame
{
    // Координаты отсчитываются от первого перехлёста вдоль коренной части.
    // Первый проход выбирает сторону рисунка для всей попытки.
    internal sealed class FigureEightShape
    {
        private readonly Vector2 _axis;
        private readonly Vector2 _normal;
        // Расширяем диапазон вокруг исходных игровых допусков.
        private const float Relaxation = .4f;
        private const float MinScale = 1f - Relaxation;
        private const float MaxScale = 1f + Relaxation;
        private const float MaxAreaRatio = 12f * MaxScale;

        public FigureEightShape(IReadOnlyList<Vector2> standing)
        {
            _axis = (standing[standing.Count - 1] - standing[0]).normalized;
            _normal = Vector2.Perpendicular(_axis);
        }

        public string CheckCrossing(FreeKnotSession game, Crossing hit)
        {
            var crossings = game.Crossings;
            if (crossings.Count == 0)
            {
                var loop = Loop(game, hit);
                return loop.Compact ? null : "Петля слишком узкая. Отмени ход и сделай её шире.";
            }

            var first = crossings[0];
            var delta = hit.Position - first.Position;
            float x = Vector2.Dot(delta, _axis);
            float y = -first.Direction * Vector2.Dot(delta, _normal);
            if (crossings.Count == 1)
            {
                if (-x < .5f * MinScale || Mathf.Abs(y) > -1.2f * MaxScale * x)
                    return "Отмени ход и обведи коренную часть левее первой петли.";
                return null;
            }

            float span = Vector2.Dot(first.Position - crossings[1].Position, _axis);
            if (crossings.Count == 2)
            {
                // На входе в первую петлю замыкается вторая. Её граница идёт
                // от первого пересечения до нового и обратно по общей ветви.
                if (y < MinScale * Mathf.Max(.33f, .15f * span) || Mathf.Abs(x) > MaxScale * span)
                    return "Отмени ход и войди в первую петлю через боковую ветвь, дальше от центра.";
                var right = Loop(game, first);
                var left = Loop(game, hit);
                if (!left.Compact || left.Area * MaxAreaRatio < right.Area)
                    return "Отмени ход и расширь левую петлю.";
                if (left.Area > MaxAreaRatio * right.Area)
                    return "Отмени ход и сделай левую петлю меньше.";
            }
            if (crossings.Count == 3)
            {
                // Широкая левая петля не должна сдвигать выход за край правой.
                float rightWidth = 0f;
                for (int i = 0; i < game.Points.Count; i++)
                {
                    if (game.Lengths[i] <= first.Earlier) continue;
                    if (game.Lengths[i] >= first.Later) break;
                    rightWidth = Mathf.Max(rightWidth, Vector2.Dot(game.Points[i] - first.Position, _axis));
                }
                float minExit = .28f * MinScale * Mathf.Min(span, rightWidth);
                // При низком входе выход не должен уходить почти целиком под центр петли.
                float entryHeight = Mathf.Abs(Vector2.Dot(crossings[2].Position - first.Position, _normal));
                bool lowEntry = entryHeight < Mathf.Max(.33f, .15f * span);
                bool skewed = lowEntry && -y > x && -y > 2.5f * entryHeight;
                if (skewed || x < minExit || x > 3.5f * MaxScale * span || Mathf.Abs(y) > 1.65f * MaxScale * x)
                    return "Отмени ход и выйди через дальнюю ветвь петли справа от центра.";
            }
            return null;
        }

        public bool TailFits(Vector2 offset)
        {
            // Сохраняем предел около 70°, чтобы почти вертикальный хвост можно было исправить.
            float slope = Mathf.Min(2.1f * MaxScale, 2.7f);
            return Mathf.Abs(Vector2.Dot(offset, _normal)) <= slope * Vector2.Dot(offset, _axis);
        }

        private readonly struct LoopSize
        {
            public readonly float Area;
            public readonly bool Compact;

            public LoopSize(float area, float perimeter)
            {
                Area = area;
                // 4πA/P² равно единице у круга и стремится к нулю у сплющенной петли.
                // У очень длинной плоской петли ширина просвета близка к 2A/P.
                Compact = area >= .6f * MinScale && 2f * area >= .25f * perimeter &&
                    4f * Mathf.PI * area >= .17f * MinScale * perimeter * perimeter;
            }
        }

        private static LoopSize Loop(FreeKnotSession game, Crossing hit)
        {
            float twiceArea = 0f;
            Vector2 previous = Vector2.zero;
            for (int i = 0; i < game.Points.Count; i++)
            {
                if (game.Lengths[i] <= hit.Earlier) continue;
                if (game.Lengths[i] >= hit.Later) break;
                Vector2 v = game.Points[i] - hit.Position;
                twiceArea += previous.x * v.y - previous.y * v.x;
                previous = v;
            }
            return new LoopSize(.5f * Mathf.Abs(twiceArea), hit.Later - hit.Earlier);
        }
    }
}
