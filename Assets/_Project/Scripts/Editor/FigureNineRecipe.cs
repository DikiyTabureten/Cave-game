using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Девятка (схема № 2 в claude/knots/KNOT-SCHEMES.md): раскладка восьмёрки-проводника
    /// (<see cref="FigureEightBightRecipe.LayoutControls"/>), затем лишний полуоборот вокруг сдвоенной коренной,
    /// дальше от петли, чем первый обвод. После него изгиб оказывается под коренной и входит в петлю снизу.
    /// </summary>
    public static class FigureNineRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/FigureNine.asset";

        private static readonly string[] LayoutHints = { "Сделай петлю", "Обведи вокруг" };

        private static readonly string[] FinishHints =
        {
            "Ещё один оборот — это и есть девятка", "Теперь в петлю", "Расправь и затяни"
        };

        private static readonly IReadOnlyList<Vector2>[] FinishControls =
        {
            // Лишний полуоборот: разворот над первым обводом и вниз НАД коренной, левее него.
            new[]
            {
                new Vector2(-1.25f, 2.3f), new Vector2(-1.55f, 2.95f), new Vector2(-2.6f, 3.2f),
                new Vector2(-3.9f, 2.7f), new Vector2(-4.7f, 1.4f), new Vector2(-4.8f, 0f), new Vector2(-4.5f, -1.4f)
            },
            // Понизу вправо, снизу в петлю ПОД коренной и наружу НАД её верхним краем.
            new[]
            {
                new Vector2(-3.6f, -2.7f), new Vector2(-2.2f, -3.2f), new Vector2(-0.6f, -3.0f),
                new Vector2(0.6f, -2.0f), new Vector2(0.95f, -0.9f), new Vector2(1f, 1.3f), new Vector2(1f, 3.4f)
            },
            // Затягиваем: изгиб уходит прочь от узла.
            new[]
            {
                new Vector2(1.3f, 4.1f), new Vector2(2.2f, 4.4f), new Vector2(3.4f, 4.4f)
            }
        };

        // Слои явно: автоматическое чередование начинает с коренной и отразило бы порядок восьмёрки-проводника.
        // Вдоль изгиба: над коренной, под ней, над ней, в петлю под коренной, из петли над её краем.
        private static readonly IReadOnlyList<bool>[] StepLayers =
        {
            new[] { true }, new[] { false }, new[] { true }, new[] { false, true }, new bool[0]
        };

        public static KnotDefinition CreateDefinition()
        {
            var knot = FigureEightBightRecipe.Compose(FinishControls, FinishHints, LayoutHints, StepLayers);
            knot.name = "FigureNine";
            knot.displayName = "Девятка";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «затяни».
            knot.description = "Петля на конце верёвки, как восьмёрка-проводник, но с лишним полуоборотом. " +
                               "Популярна у спелеологов. Затягивая, прижми внешние витки к веткам, которые они обнимают.";
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Figure Nine")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
