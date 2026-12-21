using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Восьмёрка-проводник (схема № 1 в claude/knots/KNOT-SCHEMES.md): путь <see cref="FigureEightRecipe"/>, но ведётся
    /// вершина изгиба сложенной вдвое верёвки. «Сложи верёвку пополам» — исходное состояние пряди, отдельного шага нет.
    /// Раскладка шагов 2–3 схемы (<see cref="LayoutControls"/>) и сборка <see cref="Compose"/> — общие для узлов петлёй
    /// на основе восьмёрки: девятки и заячьих ушей.
    /// </summary>
    public static class FigureEightBightRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/FigureEightBight.asset";

        /// <summary>От осевой до каждой ветви: ветви лежат рядом, с тем же шагом, что дорожка у восьмёрки одним концом.</summary>
        public const float HalfGap = 0.13f;

        // Шаги 2–3 схемы — первые два шага пути восьмёрки.
        private const int LayoutStepCount = 2;

        /// <summary>Подсказки раскладки: шаги 2–3 схемы.</summary>
        public static readonly IReadOnlyList<string> LayoutHints = new[] { "Петля: изгиб сверху", "Обведи сзади" };

        private static readonly string[] FinishHints = { "Теперь в петлю", "Расправь и затяни" };

        /// <summary>Контрольные точки раскладки: изгиб ложится петлёй НАД сдвоенной коренной и обводится ПОД ней.</summary>
        public static IReadOnlyList<IReadOnlyList<Vector2>> LayoutControls()
        {
            return FigureEightRecipe.PathControls.Take(LayoutStepCount).ToList();
        }

        /// <summary>
        /// Узел петлёй: раскладка восьмёрки-проводника и свои шаги после неё. Имя и описание задаёт вызывающий.
        /// <paramref name="layoutHints"/> — подсказки раскладки из схемы узла; без них берутся <see cref="LayoutHints"/>.
        /// <paramref name="stepLayers"/> — слои всех шагов по порядку (true — изгиб НАД); без них слои чередуются автоматически.
        /// </summary>
        public static KnotDefinition Compose(IReadOnlyList<IReadOnlyList<Vector2>> finishControls,
            IReadOnlyList<string> finishHints, IReadOnlyList<string> layoutHints = null,
            IReadOnlyList<IReadOnlyList<bool>> stepLayers = null)
        {
            var controls = LayoutControls().Concat(finishControls).ToList();
            var hints = (layoutHints ?? LayoutHints).Concat(finishHints).ToList();
            var built = KnotBuilder.Build(FigureEightRecipe.StandingPath, controls, FigureEightRecipe.PathSpacing, stepLayers);

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            KnotAssetUtility.FillSingleStrand(knot, built, hints, FigureEightRecipe.StepTolerance);
            knot.strands[0].isBight = true;
            knot.strands[0].bightHalfGap = HalfGap;
            return knot;
        }

        public static KnotDefinition CreateDefinition()
        {
            var finish = FigureEightRecipe.PathControls.Skip(LayoutStepCount).ToList();

            var knot = Compose(finish, FinishHints);
            knot.name = "FigureEightBight";
            knot.checkFigureEightShape = true;
            knot.displayName = "Восьмёрка-проводник";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «затяни».
            knot.description = "Незатягивающаяся петля на конце верёвки, завязанная сложенной вдвое верёвкой. " +
                               "Проверь: везде две ветки лежат рядом и не перекрещиваются.";
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Figure Eight Bight")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
