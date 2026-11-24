using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Заячьи уши (схема № 5 в claude/knots/KNOT-SCHEMES.md): двойная петля на основе восьмёрки-проводника.
    /// «Сложи пополам, изгиб подлиннее» — исходное состояние пряди. Раскладка шагов 2–3 —
    /// <see cref="FigureEightBightRecipe.LayoutControls"/>. Дальше в петлю проталкивается только середина изгиба
    /// (изгиб изгиба, два уха) по пути восьмёрки, кончик изгиба, оставшийся у входа в петлю, накидывается НАД ушами
    /// и опускается за узел, затем уши выводятся из узла, как конец восьмёрки. Подравнивание ушей — текст на экране
    /// «Узел завязан».
    /// </summary>
    public static class BunnyEarsRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/BunnyEars.asset";

        /// <summary>От пути до осевой каждого уха: ветви ушей лежат рядом, с тем же шагом, что ветви изгиба.</summary>
        public const float EarOffset = 2f * FigureEightBightRecipe.HalfGap;

        /// <summary>Где лежит кончик изгиба от точки смены: коротко, слева по ходу, снаружи узла.</summary>
        public static readonly Vector2 TailOffset = new Vector2(0.25f, 0.55f);

        // Путь восьмёрки: шаг 3 — в петлю (здесь — уши), шаг 4 — вывести конец (здесь — вывести уши).
        private const int IntoLoopStep = 2;
        private const int FinishStep = 3;

        private static readonly string[] FinishHints =
        {
            "Протолкни только середину — это уши", "Накинь кончик на уши", "Затяни за уши"
        };

        // Кончик: от места, где лежит, поперёк обоих ушей у входа в петлю и вниз, за узел.
        private static readonly Vector2[] TipControls =
        {
            new Vector2(-1.3f, 2.15f), new Vector2(-1.25f, 1.7f), new Vector2(-1.35f, 1.2f), new Vector2(-1.55f, 0.75f)
        };

        // Слои явно (по схеме): раскладка и уши — как у восьмёрки-проводника, кончик — НАД обоими ушами.
        private static readonly IReadOnlyList<bool>[] StepLayers =
        {
            new[] { true }, new[] { false }, new[] { true, false }, new[] { true, true }, null
        };

        public static KnotDefinition CreateDefinition()
        {
            var layout = FigureEightBightRecipe.LayoutControls();
            var path = FigureEightRecipe.PathControls;
            float tolerance = FigureEightRecipe.StepTolerance;
            string id = KnotAssetUtility.PrimaryStrandId;

            var plan = new KnotPlan(FigureEightRecipe.PathSpacing).AddStrand(
                new Strand { id = id, isBight = true, bightHalfGap = FigureEightBightRecipe.HalfGap },
                FigureEightRecipe.StandingPath);
            for (int i = 0; i < layout.Count; i++)
            {
                plan.Trace(new TraceStep { strandId = id, hint = FigureEightBightRecipe.LayoutHints[i], tolerance = tolerance },
                    layout[i], StepLayers[i]);
            }

            int step = layout.Count;
            plan.Trace(new TraceStep
            {
                strandId = id, hint = FinishHints[0], tolerance = tolerance,
                asBight = true, tailOffset = TailOffset, earOffset = EarOffset
            }, path[IntoLoopStep], StepLayers[step]);
            plan.Trace(new TraceStep { strandId = id, hint = FinishHints[1], tolerance = tolerance, leadTip = true },
                TipControls, StepLayers[step + 1]);
            plan.Trace(new TraceStep { strandId = id, hint = FinishHints[2], tolerance = tolerance },
                path[FinishStep], StepLayers[step + 2]);

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "BunnyEars";
            knot.displayName = "Заячьи уши";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «подравняй уши».
            knot.description = "Две петли («уши») в одном узле на основе восьмёрки. Используется в спелеологии, " +
                               "чтобы закрепить верёвку на двух точках. Затянув, подравняй уши: перетяни верёвку " +
                               "из одного уха в другое.";
            plan.Build().ApplyTo(knot);
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Bunny Ears")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
