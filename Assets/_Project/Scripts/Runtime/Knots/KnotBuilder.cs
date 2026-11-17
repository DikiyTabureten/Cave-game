using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Путь узла из одной пряди по контрольным точкам: один сплайн Catmull-Rom на всю верёвку,
    /// разрезанный на коренную часть и шаги, плюс перехлёсты. Слои над/под — либо строгое чередование
    /// вдоль верёвки, либо явно заданные для каждого шага (у некоторых узлов, например булиня,
    /// конец проходит над двумя участками подряд). Узлы из нескольких прядей и с другими шагами — <see cref="KnotPlan"/>.
    /// </summary>
    public static class KnotBuilder
    {
        public const string StrandId = "A";

        public sealed class Result
        {
            public List<Vector2> StandingPart;
            public List<List<Vector2>> Steps;
            public List<KnotCrossing> Crossings;
        }

        /// <param name="standingControls">Контрольные точки коренной части.</param>
        /// <param name="stepControls">Контрольные точки каждого шага без начальной (она равна концу предыдущего участка).</param>
        /// <param name="spacing">Максимальное расстояние между точками итогового пути.</param>
        /// <param name="stepLayers">
        /// Необязательно: для каждого шага — слои его пересечений по порядку вдоль шага
        /// (true — ведущийся конец НАД). Если не задано, слои чередуются автоматически.
        /// </param>
        /// <param name="anchors">
        /// Необязательно: опоры узла. Пересечения верёвки с опорами-отрезками входят в слои шагов наравне
        /// с перехлёстами, поэтому с такими опорами слои нужно задать явно.
        /// </param>
        public static Result Build(
            IReadOnlyList<Vector2> standingControls,
            IReadOnlyList<IReadOnlyList<Vector2>> stepControls,
            float spacing,
            IReadOnlyList<IReadOnlyList<bool>> stepLayers = null,
            IReadOnlyList<AnchorDefinition> anchors = null)
        {
            var plan = new KnotPlan(spacing, anchors).AddStrand(new Strand { id = StrandId }, standingControls);
            for (int i = 0; i < stepControls.Count; i++)
            {
                // Слои заданы списком короче шагов: у остальных шагов их нет (пересечения там — ошибка данных).
                var layers = stepLayers == null ? null : i < stepLayers.Count ? stepLayers[i] : null;
                if (stepLayers != null && layers == null) layers = NoLayersGiven;
                plan.Trace(new TraceStep { strandId = StrandId }, stepControls[i], layers);
            }

            var built = plan.Build();
            var result = new Result
            {
                StandingPart = built.Strands[0].startPath,
                Steps = new List<List<Vector2>>(),
                Crossings = built.Crossings
            };
            foreach (var step in built.Steps) result.Steps.Add(((TraceStep)step).points);
            return result;
        }

        // Пустой маркер «слоёв нет»: пересечение на таком шаге — ошибка «слои не заданы».
        private static readonly IReadOnlyList<bool> NoLayersGiven = new bool[0];
    }
}
