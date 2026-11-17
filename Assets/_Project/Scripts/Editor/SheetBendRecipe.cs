using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Шкотовый (схема № 8) и брамшкотовый (схема № 9) узлы в режиме «Обучение» — общий рецепт с числом оборотов.
    /// Верёвка A сложена петлёй и лежит неподвижно (кончик петли справа, обе ветви уходят влево; верхняя, левая
    /// по ходу к кончику ветвь — свободный конец A). Конец B приходит справа: ПОД вершиной петли в окно, наружу
    /// НАД короткой веткой, сзади вокруг обеих веток, затем спереди НАД петлёй и ПОД свою ветку, вышедшую из окна.
    /// Хвост B выходит наверх — с той же стороны, что и свободный конец A.
    /// Брамшкотовый: после первого оборота ещё один — спереди НАД обеими ветками и сзади ПОД ними, ближе
    /// к вершине петли; под себя конец уходит один раз, после второго оборота (вариант из схемы).
    /// Слои заданы явно: «над/под» по схеме (как у булиня, с которым шкотовый совпадает по устройству).
    /// </summary>
    public static class SheetBendRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/SheetBend.asset";
        public const string DoubleAssetPath = "Assets/_Project/Data/Knots/DoubleSheetBend.asset";
        public const string MovingStrandId = "B";
        public const string BightStrandId = "A";

        /// <summary>Какая ветвь петли A — её свободный конец (короткая ветка).</summary>
        public const BightBranch FreeBranch = BightBranch.Left;

        private const float Spacing = 0.05f;
        private const float Tolerance = 0.35f;
        // Контрольные точки записаны в маленьком масштабе, в игре узел крупнее.
        private const float Scale = 1.6f;
        // Половина ширины петли A в масштабе контрольных точек: ветви при y = ±0.7.
        private const float HalfGap = 0.7f;

        // Осевая петли A: от коренной части (слева) к кончику.
        private static readonly Vector2[] BightAxis =
        {
            new Vector2(-6f, 0f), new Vector2(-3f, 0f), new Vector2(1.6f, 0f)
        };

        // Коренная часть B: справа, к вершине петли.
        private static readonly Vector2[] StandingB =
        {
            new Vector2(6f, 0f), new Vector2(4.5f, 0f), new Vector2(3f, 0f)
        };

        // 1. Снизу в петлю: ПОД вершиной петли в окно, наружу НАД короткой (верхней) веткой.
        private static readonly Vector2[] Enter =
        {
            new Vector2(1.6f, 0.05f), new Vector2(0.4f, 0.15f), new Vector2(-0.4f, 0.4f), new Vector2(-0.8f, 0.7f),
            new Vector2(-1.1f, 1.3f), new Vector2(-1.6f, 1.6f)
        };

        // 2. Сзади вокруг обеих веток: сначала ПОД короткой, затем ПОД длинной.
        private static readonly Vector2[] AroundBehind =
        {
            new Vector2(-2.3f, 1.4f), new Vector2(-2.6f, 0.7f), new Vector2(-2.6f, -0.7f), new Vector2(-2.4f, -1.3f)
        };

        // 3. Ещё один оборот (брамшкотовый): спереди НАД обеими ветками вверх, маленькой дугой под дугой
        //    первого оборота и сзади ПОД обеими вниз — рядом с первым, ближе к вершине петли.
        private static readonly Vector2[] ExtraTurn =
        {
            new Vector2(-2.1f, -0.9f), new Vector2(-2.0f, 0f), new Vector2(-2.0f, 0.7f), new Vector2(-1.9f, 1.0f),
            new Vector2(-1.7f, 1.1f), new Vector2(-1.5f, 1.0f), new Vector2(-1.4f, 0.7f), new Vector2(-1.4f, 0f),
            new Vector2(-1.4f, -0.7f), new Vector2(-1.2f, -1.3f)
        };

        // Под себя: спереди НАД длинной веткой в окно и ПОД свою ветку шага 1.
        private static readonly Vector2[] Tuck =
        {
            new Vector2(-0.6f, -1.4f), new Vector2(0f, -0.7f), new Vector2(0.5f, 0f), new Vector2(0.9f, 0.45f)
        };

        // Затянуть: хвост выходит наверх НАД короткой веткой — с той же стороны, что и свободный конец A.
        private static readonly Vector2[] Tighten =
        {
            new Vector2(1.1f, 0.7f), new Vector2(1.0f, 1.4f), new Vector2(0.4f, 1.9f), new Vector2(-0.4f, 2.0f)
        };

        public static KnotDefinition CreateDefinition() => CreateDefinition(1);

        public static KnotDefinition CreateDoubleDefinition() => CreateDefinition(2);

        /// <param name="turns">Сколько оборотов вокруг петли: 1 — шкотовый, 2 — брамшкотовый.</param>
        public static KnotDefinition CreateDefinition(int turns)
        {
            if (turns < 1 || turns > 2) throw new System.ArgumentOutOfRangeException(nameof(turns), "Оборотов — 1 или 2.");
            var bight = new Strand { id = BightStrandId, fixedOnly = true, isBight = true, bightHalfGap = HalfGap * Scale };
            var plan = new KnotPlan(Spacing)
                .AddStrand(new Strand { id = MovingStrandId }, StandingB.Select(Lay).ToArray())
                .AddStrand(bight, BightAxis.Select(Lay).ToArray());

            bool single = turns <= 1;
            Trace(plan, single ? "Снизу в петлю" : "Как шкотовый: снизу в петлю", Enter, false, true);
            Trace(plan, single ? "Обведи петлю сзади" : "Как шкотовый: обведи петлю сзади", AroundBehind, false, false);
            if (!single) Trace(plan, "Второй оборот — рядом с первым", ExtraTurn, true, true, false, false);
            Trace(plan, "Под себя", Tuck, true, false);
            Trace(plan, single ? "Затяни" : "Затяни: хвосты — с одной стороны", Tighten, true);

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            if (single)
            {
                knot.name = "SheetBend";
                knot.displayName = "Шкотовый";
                // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверь».
                knot.description = "Шкотовый узел связывает две верёвки, в том числе разной толщины. " +
                                   "Проверь: свободные концы обеих верёвок выходят с одной стороны узла.";
            }
            else
            {
                knot.name = "DoubleSheetBend";
                knot.displayName = "Брамшкотовый";
                // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверь».
                knot.description = "Брамшкотовый — шкотовый с дополнительным оборотом: надёжнее, особенно для верёвок " +
                                   "сильно разной толщины. Проверь: хвосты обеих верёвок выходят с одной стороны узла.";
            }
            plan.Build().ApplyTo(knot);
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Sheet Bend")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(1), AssetPath);
        }

        [MenuItem("Tools/Cave Game/Create Double Sheet Bend")]
        public static KnotDefinition CreateOrUpdateDoubleAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDoubleDefinition(), DoubleAssetPath);
        }

        private static void Trace(KnotPlan plan, string hint, IEnumerable<Vector2> controls, params bool[] layers)
        {
            plan.Trace(new TraceStep { strandId = MovingStrandId, hint = hint, tolerance = Tolerance },
                controls.Select(Lay).ToArray(), layers);
        }

        private static Vector2 Lay(Vector2 point) => point * Scale;
    }
}
