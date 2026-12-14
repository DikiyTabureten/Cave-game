using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Создаёт каталог узлов Data/KnotCatalog.asset. «Обучение»: Восьмёрка (концом), Штык, Булинь, Встречная восьмёрка, Прямой, Шкотовый, Брамшкотовый,
    /// Грейпвайн, Стремя одним концом, Восьмёрка одним концом, Восьмёрка-проводник, Девятка, Рифовый, Заячьи уши, Австрийский проводник; «Проверь себя»: Штык, Восьмёрка одним концом и Грейпвайн на обмотке. Дальше в каждой вкладке — узлы, добавленные
    /// в каталог вручную, в своём порядке.
    /// </summary>
    public static class KnotCatalogBuilder
    {
        public const string AssetPath = "Assets/_Project/Data/KnotCatalog.asset";

        [MenuItem("Tools/Cave Game/Create Knot Catalog")]
        public static KnotCatalog CreateOrUpdate()
        {
            var ordered = new List<KnotDefinition>
            {
                LoadOrCreate(FigureEightRecipe.AssetPath, FigureEightRecipe.CreateOrUpdateAsset),
                LoadOrCreate(TwoHalfHitchesRecipe.AssetPath, TwoHalfHitchesRecipe.CreateOrUpdateAsset),
                LoadOrCreate(BowlineRecipe.AssetPath, BowlineRecipe.CreateOrUpdateAsset),
                LoadOrCreate(CounterFigureEightRecipe.AssetPath, CounterFigureEightRecipe.CreateOrUpdateAsset),
                LoadOrCreate(SquareKnotRecipe.AssetPath, SquareKnotRecipe.CreateOrUpdateAsset),
                LoadOrCreate(SheetBendRecipe.AssetPath, SheetBendRecipe.CreateOrUpdateAsset),
                LoadOrCreate(SheetBendRecipe.DoubleAssetPath, SheetBendRecipe.CreateOrUpdateDoubleAsset),
                LoadOrCreate(GrapevineRecipe.AssetPath, GrapevineRecipe.CreateOrUpdateAsset),
                LoadOrCreate(CloveHitchRecipe.AssetPath, CloveHitchRecipe.CreateOrUpdateAsset),
                LoadOrCreate(FigureEightFollowThroughTraceRecipe.AssetPath, FigureEightFollowThroughTraceRecipe.CreateOrUpdateAsset),
                LoadOrCreate(FigureEightBightRecipe.AssetPath, FigureEightBightRecipe.CreateOrUpdateAsset),
                LoadOrCreate(FigureNineRecipe.AssetPath, FigureNineRecipe.CreateOrUpdateAsset),
                LoadOrCreate(ReefKnotSingleEndRecipe.AssetPath, ReefKnotSingleEndRecipe.CreateOrUpdateAsset),
                LoadOrCreate(BunnyEarsRecipe.AssetPath, BunnyEarsRecipe.CreateOrUpdateAsset),
                LoadOrCreate(AlpineButterflyRecipe.AssetPath, AlpineButterflyRecipe.CreateOrUpdateAsset)
            };
            var selfCheck = new List<KnotDefinition>
            {
                LoadOrCreate(TwoHalfHitchesWrapRecipe.AssetPath, TwoHalfHitchesWrapRecipe.CreateOrUpdateAsset),
                LoadOrCreate(FigureEightFollowThroughRecipe.AssetPath, FigureEightFollowThroughRecipe.CreateOrUpdateAsset),
                LoadOrCreate(GrapevineRecipe.WrapAssetPath, GrapevineRecipe.CreateOrUpdateWrapAsset)
            };

            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(AssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<KnotCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }

            // Свои узлы — в начале в заданном порядке, добавленные вручную — следом, как были.
            // Узел, переехавший в другую вкладку, из старой убирается.
            catalog.knots = Merge(ordered, catalog.knots, selfCheck);
            catalog.selfCheckKnots = Merge(selfCheck, catalog.selfCheckKnots, ordered);
            catalog.freeFigureEight = AssetDatabase.LoadAssetAtPath<KnotDefinition>(FigureEightRecipe.AssetPath);

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static List<KnotDefinition> Merge(List<KnotDefinition> own, List<KnotDefinition> existing,
            List<KnotDefinition> otherTab)
        {
            var result = new List<KnotDefinition>(own);
            foreach (var knot in existing ?? new List<KnotDefinition>())
            {
                if (knot != null && !result.Contains(knot) && !otherTab.Contains(knot)) result.Add(knot);
            }
            return result;
        }

        private static KnotDefinition LoadOrCreate(string path, System.Func<KnotDefinition> create)
        {
            var knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>(path);
            return knot != null ? knot : create();
        }
    }
}
