using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Стремя одним концом (схема № 12 в claude/knots/KNOT-SCHEMES.md) на перекладине штыка.
    /// Вид сверху: перекладина стоит вертикально (x = 0), коренная часть приходит слева.
    /// Обороты — как у штыка: ПОД перекладиной вправо, разворот за ней и обратно НАД ней.
    /// Первый оборот ложится ниже коренной, крестик переводит конец НАД коренной наверх, второй оборот — выше
    /// коренной, рядом с первым. Конец уходит ПОД второй виток у самой перекладины и выходит рядом с коренной —
    /// как и она, ПОД крестиком: оба конца выходят из-под перекрёста.
    /// Контрольный узел (шаг 6 схемы) — текст на экране «Узел завязан».
    /// </summary>
    public static class CloveHitchRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/CloveHitch.asset";

        private const float Spacing = 0.05f;
        private const float Tolerance = 0.3f;

        /// <summary>
        /// Итоговая раскладка стремени на перекладине: коренная часть, контрольные точки шагов (без начальной),
        /// слои пересечений каждого шага (true — конец НАД) и опора. По ней же позже соберётся «Стремя двумя петлями».
        /// </summary>
        public sealed class CloveHitchLayout
        {
            public Vector2[] Standing;
            public Vector2[][] Steps;
            public bool[][] Layers;
            public AnchorDefinition Bar;
        }

        public static CloveHitchLayout Layout()
        {
            return new CloveHitchLayout
            {
                // Коренная часть слева, кончается у перекладины: оборот — уже шаг игрока.
                Standing = new[] { new Vector2(-8f, -0.5f), new Vector2(-4f, -0.5f), new Vector2(-0.6f, -0.5f) },
                Steps = new[]
                {
                    // 1. Обнеси опору: ПОД перекладиной вправо, разворот вниз, обратно НАД ней — ниже коренной.
                    new[]
                    {
                        new Vector2(0.3f, -0.5f), new Vector2(0.8f, -0.55f), new Vector2(1.05f, -0.9f),
                        new Vector2(0.8f, -1.25f), new Vector2(0f, -1.3f), new Vector2(-0.7f, -1.3f)
                    },
                    // 2. Крестик: конец уходит влево и вверх, НАД коренной.
                    new[]
                    {
                        new Vector2(-1.5f, -1.2f), new Vector2(-2.1f, -0.9f), new Vector2(-2.3f, -0.5f),
                        new Vector2(-2.1f, -0.05f)
                    },
                    // 3. Второй оборот — рядом, выше коренной: ПОД перекладиной вправо, разворот вверх, обратно НАД ней.
                    new[]
                    {
                        new Vector2(-1.4f, 0.35f), new Vector2(-0.6f, 0.45f), new Vector2(0.3f, 0.45f),
                        new Vector2(0.8f, 0.5f), new Vector2(1.05f, 0.8f), new Vector2(0.8f, 1.1f),
                        new Vector2(0f, 1.15f), new Vector2(-0.7f, 1.15f)
                    },
                    // 4. Под последний виток: вниз, ПОД вторым витком у самой перекладины.
                    new[]
                    {
                        new Vector2(-1.0f, 1.0f), new Vector2(-0.8f, 0.7f), new Vector2(-0.45f, 0.4f),
                        new Vector2(-0.4f, 0.1f), new Vector2(-0.65f, -0.1f)
                    },
                    // 5. Затяни: конец выходит влево рядом с коренной и, как она, ПОД крестиком.
                    new[]
                    {
                        new Vector2(-1.1f, -0.15f), new Vector2(-1.8f, -0.15f), new Vector2(-2.8f, -0.15f),
                        new Vector2(-3.8f, -0.15f)
                    }
                },
                Layers = new[]
                {
                    new[] { false, true }, // под перекладиной, обратно над
                    new[] { true },        // НАД коренной
                    new[] { false, true }, // под перекладиной, обратно над
                    new[] { false },       // ПОД последним витком
                    new[] { false }        // ПОД крестиком, как коренная
                },
                Bar = TwoHalfHitchesRecipe.CreateBar()
            };
        }

        // Подсказки — из схемы.
        private static readonly string[] Hints =
        {
            "Обнеси опору",
            "Сделай крестик",
            "Второй оборот — рядом",
            "Под последний виток",
            "Затяни"
        };

        public static KnotDefinition CreateDefinition()
        {
            var layout = Layout();
            var anchors = new List<AnchorDefinition> { layout.Bar };
            var built = KnotBuilder.Build(layout.Standing, layout.Steps, Spacing, layout.Layers, anchors);

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "CloveHitch";
            knot.displayName = "Стремя одним концом";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «контрольный узел».
            knot.description = "Стремя крепит верёвку к опоре двумя оборотами с перекрёстом. " +
                               "Проверь: оба оборота рядом, конец выходит из-под последнего витка. " +
                               "Контрольный узел завязывают вплотную к опоре.";
            KnotAssetUtility.FillSingleStrand(knot, built, Hints, Tolerance);
            knot.anchors = anchors;
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Clove Hitch")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
