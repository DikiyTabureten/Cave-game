using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Восьмёрка одним концом (восьмёрка-проводник, связанная концом через карабин): прядь A вяжет обычную восьмёрку
    /// (путь из <see cref="FigureEightRecipe"/>), обносит карабин за концом хвоста и возвращается вдоль уложенной
    /// восьмёрки до её начала. Своей геометрии у обноса и повтора пути нет: обнос — след игрока, повтор строится из пути A.
    /// </summary>
    public static class FigureEightFollowThroughRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/FigureEightFollowThrough.asset";
        public const string CarabinerAnchorId = "carabiner";

        // Карабин за концом хвоста восьмёрки, по его направлению.
        private const float CarabinerDistance = 1f;
        private const float CarabinerRadius = 0.45f;

        // Как у встречной восьмёрки: прядь ложится рядом с первой, на толщину верёвки.
        private const float LaneOffset = 0.26f;
        private const float Corridor = 0.5f;

        private const string LastStepHint = "Выведи конец в сторону, прочь от коренной части: к карабину.";
        private const string WrapHint = "Обнеси конец вокруг карабина по часовой стрелке и верни его к узлу.";
        private const string FollowHint =
            "Веди конец обратно рядом с восьмёркой и повтори весь её путь до коренной части.";

        public static KnotDefinition CreateDefinition()
        {
            var built = FigureEightRecipe.Build();
            var hints = new List<string>(FigureEightRecipe.Hints);
            hints[hints.Count - 1] = LastStepHint;

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "FigureEightFollowThrough";
            knot.displayName = "Восьмёрка одним концом";
            knot.description = "Восьмёрка-проводник, завязанная одним концом: так верёвку крепят к карабину или обвязке. " +
                               "Сначала простая восьмёрка, затем конец обносят вокруг опоры и ведут обратно по её пути.";
            KnotAssetUtility.FillSingleStrand(knot, built, hints, FigureEightRecipe.StepTolerance);
            int traceCount = knot.steps.Count;

            var tail = built.Steps[built.Steps.Count - 1];
            Vector2 tailEnd = tail[tail.Count - 1];
            Vector2 tailDirection = (tailEnd - tail[Mathf.Max(0, tail.Count - 6)]).normalized;
            knot.anchors = new List<AnchorDefinition>
            {
                AnchorDefinition.Circle(CarabinerAnchorId, AnchorKind.Carabiner,
                    tailEnd + tailDirection * CarabinerDistance, CarabinerRadius)
            };

            knot.steps.Add(new WrapStep
            {
                strandId = KnotAssetUtility.PrimaryStrandId, hint = WrapHint,
                targetAnchorId = CarabinerAnchorId, turns = 1, clockwise = true
            });
            // По часовой конец возвращается к хвосту снизу: при движении назад (влево) это левая сторона.
            knot.steps.Add(new FollowStep
            {
                strandId = KnotAssetUtility.PrimaryStrandId, hint = FollowHint,
                alongStrandId = KnotAssetUtility.PrimaryStrandId, alongSteps = traceCount, reverse = true,
                corridor = Corridor, side = FollowSide.Any, laneOffset = LaneOffset
            });
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Figure Eight Follow Through")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
