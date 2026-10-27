using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Встречная восьмёрка: прядь A вяжет обычную восьмёрку (путь из <see cref="FigureEightRecipe"/>),
    /// прядь B приходит справа вдоль хвоста A и идёт навстречу, повторяя восьмёрку до коренной части A.
    /// Своей геометрии у B нет, кроме коренной части: она строится из пути A.
    /// </summary>
    public static class CounterFigureEightRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/CounterFigureEight.asset";
        public const string SecondStrandId = "B";

        /// <summary>Ширина коридора по умолчанию: насколько кончик B может отойти от A.</summary>
        public const float DefaultCorridor = 0.5f;

        // Расстояние между прядями — чуть больше толщины верёвки, чтобы они лежали рядом, а не друг на друге.
        private const float LaneOffset = 0.26f;
        // Насколько коренная часть B выходит дальше хвоста A.
        private const float StandingExtension = 1.5f;

        private const string LastStepHint =
            "Выведи конец в сторону, прочь от коренной части: навстречу ему придёт вторая верёвка.";
        private const string FollowHint =
            "Вторая верёвка: веди её конец навстречу, рядом с первой, и повтори всю восьмёрку до её коренной части.";

        public static KnotDefinition CreateDefinition(float corridor = DefaultCorridor)
        {
            var built = FigureEightRecipe.Build();
            var hints = new List<string>(FigureEightRecipe.Hints);
            hints[hints.Count - 1] = LastStepHint;

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "CounterFigureEight";
            knot.displayName = "Встречная восьмёрка";
            knot.description = "Связывает две верёвки: на одной вяжут восьмёрку, второй повторяют её путь навстречу. " +
                               "Надёжный узел, который легко проверить на глаз.";
            KnotAssetUtility.FillSingleStrand(knot, built, hints, FigureEightRecipe.StepTolerance);

            // B идёт вдоль восьмёрки A навстречу, пропуская хвост A: вдоль него лежит коренная часть B.
            var state = new RopeState(knot.strands);
            foreach (var trace in knot.TraceSteps) state.Append(trace.strandId, trace.points);
            var worked = state.Worked(KnotAssetUtility.PrimaryStrandId);
            float tailLength = new Polyline(built.Steps[built.Steps.Count - 1]).Length;

            var follow = new FollowStep
            {
                strandId = SecondStrandId,
                hint = FollowHint,
                alongStrandId = KnotAssetUtility.PrimaryStrandId,
                corridor = corridor,
                side = FollowSide.Any,
                reverse = true,
                trimStart = tailLength,
                laneOffset = LaneOffset
            };

            knot.strands.Add(new Strand
            {
                id = SecondStrandId,
                startPath = StandingPartOfB(worked, follow)
            });
            knot.steps.Add(follow);
            return knot;
        }

        /// <summary>
        /// Коренная часть B: рядом с хвостом A, продолжена за его конец; кончается ровно там, где начинается
        /// дорожка повтора пути.
        /// </summary>
        private static List<Vector2> StandingPartOfB(IReadOnlyList<Vector2> worked, FollowStep follow)
        {
            float sign = FollowGeometry.SideSign(follow.side);
            var tail = FollowGeometry.Reference(worked, true, 0f, new Polyline(worked).Length - follow.trimStart);
            var tailLane = FollowGeometry.Offset(tail, follow.laneOffset * sign);
            var reference = FollowGeometry.Reference(worked, true, follow.trimStart, follow.trimEnd);
            var lane = FollowGeometry.Offset(reference, follow.laneOffset * sign);

            Vector2 outward = (tailLane[0] - tailLane[Mathf.Min(5, tailLane.Count - 1)]).normalized;
            var points = new List<Vector2> { tailLane[0] + outward * StandingExtension };
            for (int i = 0; i < tailLane.Count - 1; i++) points.Add(tailLane[i]);
            points.Add(lane.Start);
            return points;
        }

        [MenuItem("Tools/Cave Game/Create Counter Figure Eight")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
