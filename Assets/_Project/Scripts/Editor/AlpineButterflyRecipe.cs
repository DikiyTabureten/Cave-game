using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Австрийский проводник (схема № 3 в claude/knots/KNOT-SCHEMES.md), способ «петля и перекрут», вяжется серединой
    /// верёвки (Промт 16, вариант Б). Верёвка лежит слева направо: коренная <see cref="RopeId"/> слева, вторая коренная
    /// <see cref="OtherStandingId"/> справа, между ними — середина.
    /// <list type="number">
    /// <item>«Сделай петлю»: игрок тянет точку середины вверх, она образует узкое верхнее окно и перекрещивается сама с собой.
    /// За точкой до второй коренной тянется слабина.</item>
    /// <item>«Перекрути»: ниже — второе пересечение, нижнее окно; точка доходит до второй коренной.</item>
    /// <item>«Верхнее окно — вниз»: окно становится изгибом на середине (<see cref="WindowId"/>) и складывается через своё
    /// основание вниз, за нижнюю часть восьмёрки — ПОД ней.</item>
    /// <item>«Продень в нижнее окно»: изгиб разворачивается под узлом и идёт вверх сквозь нижнее окно — входит ПОД его
    /// краем, выходит НАД ним — и наружу.</item>
    /// <item>«Тяни петлю и концы» — по правилу «затяни»: петлю выводят дальше вверх.</item>
    /// </list>
    /// Сторона перекрута в схеме не задана: по умолчанию слои вдоль верёвки чередуются, начиная с «над» (петля сверху),
    /// <c>mirrorTwist</c> отражает оба.
    /// </summary>
    public static class AlpineButterflyRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/AlpineButterfly.asset";

        public const string RopeId = "A";
        public const string OtherStandingId = "R";
        public const string WindowId = "W";

        /// <summary>От осевой окна до каждой ветви — как у восьмёрки-проводника.</summary>
        public const float HalfGap = FigureEightBightRecipe.HalfGap;

        private const float Spacing = FigureEightRecipe.PathSpacing;
        private const float Tolerance = FigureEightRecipe.StepTolerance;
        private const float H = HalfGap;

        // Основание окна и его вершина: окно — узкий «палец», точно по контуру изгиба.
        private static readonly Vector2 WindowBase = new Vector2(0f, 2.75f);
        private static readonly Vector2 WindowApex = new Vector2(0f, 3.6f);
        // Правый край нижнего окна: выше — край, через который изгиб выходит вперёд.
        private const float LowerWindowMiddle = 1.6f;

        private static readonly Vector2[] StandingControls =
        {
            new Vector2(-4f, 0f), new Vector2(-2f, 0f), new Vector2(-0.7f, 0f)
        };

        private static readonly Vector2[] OtherStandingControls =
        {
            new Vector2(4f, 0f), new Vector2(2f, 0f), new Vector2(0.7f, 0f)
        };

        // Петля: вверх направо, вверх налево, окно-палец, вниз налево — пересекает себя у основания окна.
        private static readonly Vector2[] LoopControls =
        {
            new Vector2(-0.25f, 0.5f), new Vector2(0.3f, 1.1f), new Vector2(0.85f, 1.6f), new Vector2(0.35f, 2.1f),
            new Vector2(-H, WindowBase.y), new Vector2(-H, WindowApex.y), WindowApex + new Vector2(0f, H),
            new Vector2(H, WindowApex.y), new Vector2(H, WindowBase.y), new Vector2(-0.35f, 2.1f), new Vector2(-0.85f, 1.6f)
        };

        // Перекрут: вниз направо, второе пересечение — до второй коренной.
        private static readonly Vector2[] TwistControls =
        {
            new Vector2(-0.3f, 1.1f), new Vector2(0.25f, 0.5f), OtherStandingControls[OtherStandingControls.Length - 1]
        };

        // Окно вниз: вершина к основанию, дальше влево вниз, за нижнюю часть восьмёрки.
        private static readonly Vector2[] FoldControls =
        {
            WindowApex, new Vector2(0f, 3.15f), WindowBase, new Vector2(-0.4f, 2.45f), new Vector2(-0.38f, 1.7f),
            new Vector2(-0.32f, 1f), new Vector2(-0.28f, 0.3f), new Vector2(-0.25f, -0.5f)
        };

        // Под узлом разворот вправо и вверх сквозь нижнее окно.
        private static readonly Vector2[] ThroughControls =
        {
            new Vector2(0.05f, -0.8f), new Vector2(0.4f, -0.5f), new Vector2(0.48f, 0.2f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 2f), new Vector2(0.48f, 2.8f)
        };

        private static readonly Vector2[] PullControls =
        {
            new Vector2(0.45f, 3.6f), new Vector2(0.45f, 4.2f)
        };

        private static readonly string[] Hints =
        {
            "Сделай петлю", "Перекрути — получится восьмёрка", "Верхнее окно — вниз", "Продень в нижнее окно",
            "Тяни петлю и концы"
        };

        private const int LoopStep = 0;
        private const int TwistStep = 1;
        private const int FoldStep = 2;
        private const int ThroughStep = 3;

        /// <param name="mirrorTwist">Перекрутить в другую сторону: слои петли и перекрута меняются местами.</param>
        public static KnotDefinition CreateDefinition(bool mirrorTwist = false)
        {
            // Коренная, петля и перекрут — один сплайн; окно — тоже один, от вершины до конца.
            var ropeControls = StandingControls.Concat(LoopControls).Concat(TwistControls).ToList();
            var rope = CatmullRom.Sample(ropeControls, Spacing, out var ropeIndices);
            int loopStart = ropeIndices[StandingControls.Length - 1];
            int twistStart = ropeIndices[StandingControls.Length + LoopControls.Length - 1];
            var standing = rope.GetRange(0, loopStart + 1);
            var loop = rope.GetRange(loopStart, twistStart - loopStart + 1);
            var twist = rope.GetRange(twistStart, rope.Count - twistStart);

            var windowControls = FoldControls.Concat(ThroughControls).Concat(PullControls).ToList();
            var window = CatmullRom.Sample(windowControls, Spacing, out var windowIndices);
            int throughStart = windowIndices[FoldControls.Length - 1];
            int pullStart = windowIndices[FoldControls.Length + ThroughControls.Length - 1];
            var segments = new List<List<Vector2>>
            {
                loop,
                twist,
                window.GetRange(0, throughStart + 1),
                window.GetRange(throughStart, pullStart - throughStart + 1),
                window.GetRange(pullStart, window.Count - pullStart)
            };

            var loopLine = new Polyline(loop);
            float takenFrom = loopLine.ClosestDistance(new Vector2(-H, WindowBase.y), 0f, loopLine.Length, out _);
            float takenTo = loopLine.ClosestDistance(new Vector2(H, WindowBase.y), takenFrom, loopLine.Length, out _);

            var strands = new List<Strand>
            {
                new Strand { id = RopeId, startPath = standing, slackToStrandId = OtherStandingId },
                new Strand
                {
                    id = OtherStandingId, fixedOnly = true,
                    startPath = CatmullRom.Sample(OtherStandingControls, Spacing, out _)
                },
                new Strand
                {
                    id = WindowId, isBight = true, bightHalfGap = HalfGap,
                    startPath = CatmullRom.Sample(new[] { WindowBase, WindowApex }, Spacing, out _),
                    middleOf = new BightSource { strandId = RopeId, stepIndex = LoopStep, from = takenFrom, to = takenTo }
                }
            };

            var steps = new List<KnotStep>();
            for (int i = 0; i < segments.Count; i++)
            {
                steps.Add(new TraceStep
                {
                    strandId = i <= TwistStep ? RopeId : WindowId, hint = Hints[i], points = segments[i], tolerance = Tolerance
                });
            }

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "AlpineButterfly";
            knot.displayName = "Австрийский проводник";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «затяни».
            knot.description = "Надёжная петля в середине верёвки: держит нагрузку в любую из трёх сторон. " +
                               "Затяни, растягивая петлю и оба конца.";
            knot.strands = strands;
            knot.steps = steps;
            knot.crossings = KnotCrossingFinder.FindWithLayerRule(strands, steps,
                segments.ConvertAll(s => (IReadOnlyList<Vector2>)s), new List<AnchorDefinition>(),
                crossing => LayerOf(crossing, mirrorTwist, takenFrom, takenTo));
            return knot;
        }

        /// <summary>
        /// Слой перехлёста: петля и перекрут чередуются (петля НАД, перекрут ПОД, или наоборот при mirrorTwist), окно вниз —
        /// ПОД всем, сквозь нижнее окно — ПОД до входа, НАД после выхода. Остальное — ошибка геометрии.
        /// </summary>
        private static bool LayerOf(KnotCrossing crossing, bool mirrorTwist, float takenFrom, float takenTo)
        {
            bool onTakenWindow = crossing.stepIndex >= FoldStep && crossing.otherStepIndex == LoopStep &&
                                 crossing.otherStrandId == RopeId &&
                                 crossing.otherDistance > takenFrom && crossing.otherDistance < takenTo;
            if (!onTakenWindow)
            {
                switch (crossing.stepIndex)
                {
                    case LoopStep when crossing.otherStepIndex == LoopStep:
                        return !mirrorTwist;
                    case TwistStep when crossing.otherStepIndex == LoopStep:
                        return mirrorTwist;
                    case FoldStep when crossing.otherStrandId == RopeId:
                        return false;
                    case ThroughStep when crossing.otherStrandId == RopeId:
                        return crossing.position.y > LowerWindowMiddle;
                }
            }

            throw new InvalidOperationException($"Лишний перехлёст шага {crossing.stepIndex + 1} в {crossing.position}: " +
                $"на {crossing.distance:0.00}, с шагом {crossing.otherStepIndex + 1} пряди «{crossing.otherStrandId}» " +
                $"на {crossing.otherDistance:0.00} (окно {takenFrom:0.00}–{takenTo:0.00}).");
        }

        [MenuItem("Tools/Cave Game/Create Alpine Butterfly")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
