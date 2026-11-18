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

        // Хвостик лежит вплотную к подходящей одинарной линии, с внешней стороны изгиба: как продолжение двойной линии.
        private const float TailLength = 1.1f;
        private const float TailGap = HalfGap * 2f;
        // С какой стороны от хода пряди лежит хвостик: у A внешняя сторона изгиба слева, у B — справа.
        private const FollowSide OuterSideA = FollowSide.Left;
        private const FollowSide OuterSideB = FollowSide.Right;

        // Подсказки — из схемы.
        private static readonly string[] Hints =
        {
            "Правый над левым — и под",
            "Протяни петлёй, а не концом",
            "Хвостик снаружи — за него развязывают"
        };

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
                    asBight = i == SwitchStep
                }, controls[i]);
            }

            if (bothBights)
            {
                plan.Trace(new TraceStep
                {
                    strandId = SquareKnotRecipe.SecondStrandId,
                    hint = Hints[SwitchStep],
                    tolerance = SquareKnotRecipe.Tolerance,
                    asBight = true
                }, shapeB.Skip(SquareKnotRecipe.ShapeBLowerBendCount).ToArray());
            }

            var built = plan.Build();
            LayTailBeside((TraceStep)built.Steps[SwitchStep], ((TraceStep)built.Steps[0]).points, OuterSideA);
            if (bothBights)
            {
                LayTailBeside((TraceStep)built.Steps[controls.Length], built.Strands[1].startPath, OuterSideB);
            }

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "ReefKnot";
            knot.displayName = "Рифовый";
            // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверь».
            knot.description = "Прямой узел, в котором конец во втором полуузле протянут петлёй. " +
                               "Развязывается рывком за свободный хвостик. " +
                               "Проверь: концы каждой верёвки выходят из узла вместе, с одной стороны.";
            built.ApplyTo(knot);
            return knot;
        }

        // Кончик хвостика: рядом с подходящей линией, на длину хвостика назад от точки смены.
        private static void LayTailBeside(TraceStep step, System.Collections.Generic.IReadOnlyList<Vector2> incoming,
            FollowSide outerSide)
        {
            var beside = new Polyline(FollowGeometry.Offset(incoming, TailGap * FollowGeometry.SideSign(outerSide)));
            step.tailSide = outerSide;
            step.tailOffset = beside.PointAt(beside.Length - TailLength) - step.points[0];
        }

        [MenuItem("Tools/Cave Game/Create Reef Knot")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
