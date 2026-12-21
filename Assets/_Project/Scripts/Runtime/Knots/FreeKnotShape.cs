using UnityEngine;
using Crossing = CaveGame.FreeKnotSession.Crossing;

namespace CaveGame
{
    // Размеры берём из геометрии текущей пряди. Координаты игрока не привязаны к образцу.
    internal static class FreeKnotShape
    {
        public static string CheckCrossing(FreeKnotSession game, Crossing hit)
        {
            var pattern = game.Pattern;
            int n = game.Crossings.Count;
            var path = game.Switched ? pattern.SecondPath : pattern.FirstPath;
            int start = game.Switched ? pattern.Split : 0;
            float referenceStart = game.Switched ? pattern.SecondStart : pattern.FirstStart;
            float from = n == start ? referenceStart : pattern.Later(n - 1);
            float actualFrom = n == start ? (game.ActiveStrand.IsMiddleBight ? 0f : referenceStart)
                : game.Crossings[n - 1].Later;
            float expectedLength = pattern.Later(n) - from;
            float drawnLength = hit.Later - actualFrom;

            // Запас на свободное положение следующей ветви, особенно у коротких витков.
            if (drawnLength > 4f * expectedLength + 2.5f)
                return "Слишком длинный обход. Отмени ход и проведи конец ближе к узлу.";

            // Между двумя проходами через опору или вторую прядь должен оставаться изгиб.
            // Прямые участки (например, внутри нескольких витков) не требуют изгиба.
            if (n > start && hit.External && game.Crossings[n - 1].External)
            {
                float chord = Vector2.Distance(path.PointAt(from), path.PointAt(pattern.Later(n)));
                float drawnChord = Vector2.Distance(game.Crossings[n - 1].Position, hit.Position);
                if (expectedLength - chord > .6f && drawnLength - drawnChord < .08f)
                    return "Виток слишком плоский. Отмени ход и сделай изгиб шире.";
            }

            // Участок между разными верёвками не образует замкнутую петлю одной пряди.
            if (hit.External) return null;
            float referenceLoop = pattern.Later(n) - pattern.Earlier(n);
            float perimeter = hit.Later - hit.Earlier;
            if (perimeter < .18f * referenceLoop)
                return "Петля слишком мала. Отмени ход и расширь её.";

            // На составных петлях площади встречных витков могут взаимно погашаться.
            // Оцениваем просвет только у простой петли без промежуточных пересечений.
            if (n > start && game.Crossings[n - 1].Later > hit.Earlier) return null;
            float twiceArea = 0f;
            Vector2 previous = Vector2.zero;
            for (int i = game.Points.Count - 1; i >= 0 && game.Lengths[i] > hit.Earlier; i--)
            {
                Vector2 v = game.Points[i] - hit.Position;
                twiceArea += previous.x * v.y - previous.y * v.x;
                previous = v;
            }
            // Порог уменьшается вместе с маленькими витками образца.
            float minWidth = Mathf.Min(.25f, referenceLoop * .04f);
            return Mathf.Abs(twiceArea) < minWidth * perimeter
                ? "Петля почти закрылась. Отмени ход и сделай её шире." : null;
        }

        public static bool TailFits(Vector2 offset, Vector2 exit) =>
            Vector2.Dot(offset, exit) >= .17f * offset.magnitude;
    }
}
