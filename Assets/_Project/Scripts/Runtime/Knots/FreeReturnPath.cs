using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Обратный проход второй верёвки вдоль фактически уложенной части первой.</summary>
    public sealed class FreeReturnPath
    {
        public Polyline Lane { get; }
        private readonly List<(float distance, bool over)> _passes = new List<(float, bool)>();
        public IReadOnlyList<(float distance, bool over)> Passes => _passes;

        internal FreeReturnPath(FreeKnotSession game, float standing, FollowStep step)
        {
            float total = game.Lengths[game.Lengths.Count - 1];
            // Продолжаем возврат по коренной части, оставляя зазор до ближайшего
            // предыдущего пересечения. Новых вопросов «Над / Под» здесь нет.
            float trim = Mathf.Max(0f, standing - 1.4f);
            foreach (var hit in game.Crossings)
                if (hit.Earlier <= standing) trim = Mathf.Max(trim, hit.Earlier + .5f);
            var reference = FollowGeometry.Reference(game.Points, true, 0, Mathf.Min(standing, trim));
            Lane = FollowGeometry.Offset(reference, step.laneOffset * FollowGeometry.SideSign(step.side) * (game.Mirrored ? -1 : 1));

            // Уложенный участок проходит одно и то же пересечение с двух сторон.
            // На обратном пути каждая сторона сохраняет свой слой.
            for (int i = 0; i < game.Crossings.Count; i++)
            {
                var hit = game.Crossings[i];
                bool over = game.LayerAt(i);
                AddPass(hit.Later, over);
                if (hit.Earlier > standing) AddPass(hit.Earlier, !over);
            }
            _passes.Sort((a, b) => a.distance.CompareTo(b.distance));

            void AddPass(float at, bool over) =>
                _passes.Add((reference.MapDistance(total - at, Lane), over));
        }
    }
}
