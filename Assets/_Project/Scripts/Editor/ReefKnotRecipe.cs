using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Рифовый узел (схема № 7 в claude/knots/KNOT-SCHEMES.md): раскладка <see cref="SquareKnotRecipe"/>, но второй полуузел
    /// A протягивается петлёй — по тем же пересечениям двойной линией, а свободный хвостик остаётся снаружи узла.
    /// По умолчанию петля одна. Вторая (вариант «уточнить у клуба») — ходовой конец B, он ведётся последним шагом.
    /// </summary>
    public static class ReefKnotRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/ReefKnot.asset";

        /// <summary>Сколько концов протягивается петлёй: 1 или 2.</summary>
        public const int DefaultBightCount = 1;

        /// <summary>От осевой до каждой ветви петли.</summary>
        public const float HalfGap = FigureEightBightRecipe.HalfGap;

        // Внешняя сторона изгиба по ходу пряди: у A слева (вверх), у B справа (вниз).
        private const float OuterSideA = 1f;
        private const float OuterSideB = -1f;

        // Путь хвостика от точки смены: назад вдоль верёвки и наружу от узла. Записан для A, у B отражён по вертикали.
        private static readonly Vector2[] TailPath =
        {
            new Vector2(-0.45f, 0.14f), new Vector2(-0.85f, 0.36f), new Vector2(-1.1f, 0.7f)
        };

        // Подсказки — из схемы.
        private static readonly string[] Hints =
        {
            "Правый над левым — и под",
            "Протяни петлёй, а не концом",
            "Затяни"
        };

        private const string TailHint = "Хвостик снаружи — за него развязывают";

        private const int SwitchStep = 1;

        /// <param name="bightCount">Сколько концов протянуто петлёй: 1 — только A, 2 — A и B.</param>
        public static KnotDefinition CreateDefinition(int bightCount = DefaultBightCount)
        {
            if (bightCount < 1 || bightCount > 2)
            {
                throw new ArgumentOutOfRangeException(nameof(bightCount), bightCount, "Петель может быть одна или две.");
            }

            bool bothBights = bightCount == 2;
            var shapeB = SquareKnotRecipe.ShapeControlsB();
            var strandB = new Strand { id = SquareKnotRecipe.SecondStrandId, fixedOnly = !bothBights, bightHalfGap = HalfGap };

            var plan = new KnotPlan(SquareKnotRecipe.Spacing)
                .AddStrand(new Strand { id = KnotAssetUtility.PrimaryStrandId, bightHalfGap = HalfGap },
                    SquareKnotRecipe.StandingControlsA())
                .AddStrand(strandB, bothBights ? shapeB.Take(SquareKnotRecipe.ShapeBLowerBendCount).ToArray() : shapeB);

            var controls = SquareKnotRecipe.StepControlsA();
            for (int i = 0; i < controls.Length; i++)
            {
                plan.Trace(new TraceStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId,
                    hint = Hints[i],
                    tolerance = SquareKnotRecipe.Tolerance,
                    asBight = i == SwitchStep,
                    tailOffset = i == SwitchStep
                        ? RestOffset(controls[0][controls[0].Length - 2], controls[SwitchStep][0], OuterSideA)
                        : Vector2.zero
                }, controls[i]);
            }
            AddTailStep(plan, KnotAssetUtility.PrimaryStrandId, controls[0][controls[0].Length - 1], OuterSideA);

            if (bothBights)
            {
                int bend = SquareKnotRecipe.ShapeBLowerBendCount;
                plan.Trace(new TraceStep
                {
                    strandId = SquareKnotRecipe.SecondStrandId,
                    hint = Hints[SwitchStep],
                    tolerance = SquareKnotRecipe.Tolerance,
                    asBight = true,
                    tailOffset = RestOffset(shapeB[bend - 2], shapeB[bend], OuterSideB)
                }, shapeB.Skip(bend).ToArray());
                AddTailStep(plan, SquareKnotRecipe.SecondStrandId, shapeB[bend - 1], OuterSideB);
            }

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "ReefKnot";
            knot.displayName = "Рифовый";
            // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверь».
            knot.description = "Прямой узел, в котором конец во втором полуузле протянут петлёй. " +
                               "Развязывается рывком за свободный хвостик. " +
                               "Проверь: концы каждой верёвки выходят из узла вместе, с одной стороны.";
            plan.Build().ApplyTo(knot);
            return knot;
        }

        // Пока хвостик не вели, свободный конец лежит в начале внешней ветви изгиба, у конца одинарной линии.
        private static Vector2 RestOffset(Vector2 before, Vector2 after, float outerSide)
        {
            Vector2 along = (after - before).normalized;
            return new Vector2(-along.y, along.x) * (HalfGap * outerSide);
        }

        // Хвостик — отдельный шаг: игрок берёт свободный конец и выводит его наружу узла.
        private static void AddTailStep(KnotPlan plan, string strandId, Vector2 switchPoint, float outerSide)
        {
            plan.Trace(new TraceStep
            {
                strandId = strandId,
                hint = TailHint,
                tolerance = SquareKnotRecipe.Tolerance,
                leadTip = true
            }, TailPath.Select(p => switchPoint + new Vector2(p.x, p.y * outerSide)).ToArray());
        }

        [MenuItem("Tools/Cave Game/Create Reef Knot")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
