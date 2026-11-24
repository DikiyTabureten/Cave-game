using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Переносит ассеты узлов на текущую схему данных (пряди, полиморфные шаги, опоры): пересобирает их
    /// из рецептов на месте, GUID и ссылки из каталога сохраняются. Геометрия и тексты не меняются — их задают рецепты.
    /// </summary>
    public static class KnotMigration
    {
        [MenuItem("Tools/Cave Game/Migrate Knots To Current Schema")]
        public static void MigrateAll()
        {
            Check(FigureEightRecipe.CreateOrUpdateAsset());
            Check(TwoHalfHitchesRecipe.CreateOrUpdateAsset());
            Check(TwoHalfHitchesWrapRecipe.CreateOrUpdateAsset());
            Check(BowlineRecipe.CreateOrUpdateAsset());
            Check(CounterFigureEightRecipe.CreateOrUpdateAsset());
            Check(FigureEightFollowThroughRecipe.CreateOrUpdateAsset());
            Check(SquareKnotRecipe.CreateOrUpdateAsset());
            Check(SheetBendRecipe.CreateOrUpdateAsset());
            Check(SheetBendRecipe.CreateOrUpdateDoubleAsset());
            Check(GrapevineRecipe.CreateOrUpdateAsset());
            Check(GrapevineRecipe.CreateOrUpdateWrapAsset());
            Check(CloveHitchRecipe.CreateOrUpdateAsset());
            Check(FigureEightFollowThroughTraceRecipe.CreateOrUpdateAsset());
            Check(FigureEightBightRecipe.CreateOrUpdateAsset());
            Check(FigureNineRecipe.CreateOrUpdateAsset());
            Check(ReefKnotSingleEndRecipe.CreateOrUpdateAsset());
            Check(BunnyEarsRecipe.CreateOrUpdateAsset());
            Check(AlpineButterflyRecipe.CreateOrUpdateAsset());
            KnotCatalogBuilder.CreateOrUpdate();
        }

        private static void Check(KnotDefinition knot)
        {
            foreach (var error in knot.Validate())
            {
                Debug.LogError($"{knot.name}: {error}", knot);
            }
        }
    }
}
