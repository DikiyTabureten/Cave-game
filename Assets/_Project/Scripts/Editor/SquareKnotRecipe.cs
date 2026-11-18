using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Прямой узел (схема № 6 в claude/knots/KNOT-SCHEMES.md), основной способ — два полуузла концами.
    /// По решению после аудита оба полуузла вяжет конец A, а прядь B неподвижна и сразу лежит в итоговой форме:
    /// изгиб, повёрнутый влево, оба её конца уходят вправо. A приходит слева и огибает изгиб B своим изгибом,
    /// её конец уходит обратно влево — рядом с коренной частью (так прямой отличается от бабьего узла).
    /// Вдоль каждой пряди перехлёсты чередуются: слои считаются автоматически.
    /// </summary>
    public static class SquareKnotRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/SquareKnot.asset";
        public const string SecondStrandId = "B";

        /// <summary>Сколько контрольных точек B лежит до нижнего края её изгиба: дальше — ветка к ходовому концу.</summary>
        internal const int ShapeBLowerBendCount = 10;

        internal const float Spacing = 0.05f;
        internal const float Tolerance = 0.35f;
        // Контрольные точки записаны в маленьком масштабе, в игре узел крупнее.
        private const float Scale = 1.6f;

        // Коренная часть A: слева, к узлу.
        private static readonly Vector2[] StandingA =
        {
            new Vector2(-6f, 0.25f), new Vector2(-4f, 0.25f), new Vector2(-2.6f, 0.25f)
        };

        // Шаги A (без начальной точки — она равна концу предыдущего участка).
        private static readonly Vector2[][] StepControls =
        {
            // 1. Первый полуузел: НАД изгибом B, затем ПОД верхней веткой B.
            new[] { new Vector2(-1.2f, 0.3f), new Vector2(0f, 0.6f), new Vector2(1.1f, 1.0f) },
            // 2. Второй полуузел в обратную сторону: изгиб A — НАД верхней веткой B, ПОД нижней.
            new[] { new Vector2(1.9f, 0.8f), new Vector2(2.25f, 0f), new Vector2(1.9f, -0.8f), new Vector2(1.1f, -1.0f) },
            // 3. Затянуть: конец выходит влево, рядом со своей коренной частью (НАД веткой B, ПОД изгибом B).
            new[] { new Vector2(0f, -0.6f), new Vector2(-1.2f, -0.3f), new Vector2(-2.6f, -0.25f), new Vector2(-4f, -0.25f) }
        };

        // B — итоговая форма: коренная часть справа сверху, изгиб слева, ходовой конец уходит вправо снизу.
        private static readonly Vector2[] ShapeB =
        {
            new Vector2(6f, 0.25f), new Vector2(4f, 0.25f), new Vector2(2.6f, 0.25f), new Vector2(1.2f, 0.3f),
            new Vector2(0f, 0.6f), new Vector2(-1.1f, 1.0f), new Vector2(-1.9f, 0.8f), new Vector2(-2.25f, 0f),
            new Vector2(-1.9f, -0.8f), new Vector2(-1.1f, -1.0f), new Vector2(0f, -0.6f), new Vector2(1.2f, -0.3f),
            new Vector2(2.6f, -0.25f), new Vector2(4f, -0.25f)
        };

        // Подсказки — из схемы.
        private static readonly string[] Hints =
        {
            "Правый над левым — и под",
            "Левый над правым — и под",
            "Затяни"
        };

        public static KnotDefinition CreateDefinition()
        {
            var plan = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = KnotAssetUtility.PrimaryStrandId }, StandingA.Select(Lay).ToArray())
                .AddStrand(new Strand { id = SecondStrandId, fixedOnly = true }, ShapeB.Select(Lay).ToArray());
            for (int i = 0; i < StepControls.Length; i++)
            {
                plan.Trace(new TraceStep { strandId = KnotAssetUtility.PrimaryStrandId, hint = Hints[i], tolerance = Tolerance },
                    StepControls[i].Select(Lay).ToArray());
            }

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "SquareKnot";
            knot.displayName = "Прямой";
            // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверь».
            knot.description = "Прямой узел связывает две верёвки одинаковой толщины. " +
                               "Проверь: концы каждой верёвки выходят из узла вместе, с одной стороны.";
            plan.Build().ApplyTo(knot);
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Square Knot")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }

        /// <summary>Коренная часть A в координатах узла: раскладка общая с рифовым.</summary>
        internal static Vector2[] StandingControlsA() => StandingA.Select(Lay).ToArray();

        /// <summary>Контрольные точки шагов A в координатах узла.</summary>
        internal static Vector2[][] StepControlsA() => StepControls.Select(s => s.Select(Lay).ToArray()).ToArray();

        /// <summary>Итоговая форма B в координатах узла.</summary>
        internal static Vector2[] ShapeControlsB() => ShapeB.Select(Lay).ToArray();

        private static Vector2 Lay(Vector2 point) => point * Scale;
    }
}
