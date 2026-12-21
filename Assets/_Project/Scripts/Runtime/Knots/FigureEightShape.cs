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
        private const float MaxAreaRatio = 12f;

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
                if (-x < .5f || Mathf.Abs(y) > -1.2f * x)
                    return "Отмени ход и обведи коренную часть левее первой петли.";
                return null;
            }

            float span = Vector2.Dot(first.Position - crossings[1].Position, _axis);
            if (crossings.Count == 2)
            {
                // На входе в первую петлю замыкается вторая. Её граница идёт
                // от первого пересечения до нового и обратно по общей ветви.
                if (y < Mathf.Max(.33f, .15f * span) || Mathf.Abs(x) > span)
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
                float minExit = .28f * Mathf.Min(span, rightWidth);
                // Разрешаем отклонение от оси примерно до 59° в обе стороны.
                if (x < minExit || x > 3.5f * span || Mathf.Abs(y) > 1.65f * x)
                    return "Отмени ход и выйди через дальнюю ветвь петли справа от центра.";
            }
            return null;
        }

        public bool TailFits(Vector2 offset)
        {
            // После выхода допустим изгиб, но не почти вертикальный хвост.
            return Mathf.Abs(Vector2.Dot(offset, _normal)) <= 2.1f * Vector2.Dot(offset, _axis);
        }

        private readonly struct LoopSize
        {
            public readonly float Area;
            public readonly bool Compact;

            public LoopSize(float area, float perimeter)
            {
                Area = area;
                // 4πA/P² равно единице у круга и стремится к нулю у сплющенной петли.
                Compact = area >= .6f && 4f * Mathf.PI * area >= .17f * perimeter * perimeter;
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
