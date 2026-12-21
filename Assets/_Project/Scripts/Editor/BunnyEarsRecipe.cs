using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Заячьи уши (схема № 5 в claude/knots/KNOT-SCHEMES.md): двойная петля на основе восьмёрки-проводника, вяжется
    /// непрерывно одним изгибом. «Сложи пополам, изгиб подлиннее» — исходное состояние пряди. Раскладка шагов 2–3 —
    /// <see cref="FigureEightBightRecipe"/>. Шаг 4: изгиб проходит в петлю путём восьмёрки, разворачивается за узлом
    /// (это уши) и возвращается сквозь петлю рядом с собой, повторяя её НАД и ПОД, — из двух линий получается четыре.
    /// Шаг 5: кончик изгиба накидывается НАД ушами у входа в петлю и опускается за узел. «Затяни, подравняй уши» —
    /// текст на экране «Узел завязан».
    /// </summary>
    public static class BunnyEarsRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/BunnyEars.asset";

        /// <summary>От осевой пути туда до осевой обратного пути: четыре линии лежат с одинаковым шагом.</summary>
        public const float LaneOffset = 4f * FigureEightBightRecipe.HalfGap;

        /// <summary>Насколько уши выходят за узел.</summary>
        public const float DefaultEarLength = 1.3f;

        private const int IntoLoopStep = 2;
        private const float Spacing = FigureEightRecipe.PathSpacing;
        private const float Tolerance = FigureEightRecipe.StepTolerance;

        // Откуда вдоль пути туда начинается обратный путь: сразу за входом в петлю, чтобы кончику хватило места.
        private static readonly Vector2 WayBackEnd = new Vector2(-1.15f, 1.65f);
        // Сколько точек назад задают направление выхода из узла.
        private const int ExitDirectionPoints = 6;
        // Обратный путь начинается чуть дальше от горловины: разворот входит в него плавно, без петельки на стыке.
        private const float LaneJoin = 0.3f;
        // Полуширина разворота сверх расстояния между путями.
        private const float TurnSpread = 0.25f;
        // Дальше этого перехлёст обратного пути не относится к перехлёсту пути туда.
        private const float NeighbourWindow = 0.9f;
        private const float SamePosition = 1e-2f;

        // Кончик: с конца обратного пути влево, поперёк ушей у входа в петлю и вниз, за узел.
        private static readonly Vector2[] TipControls =
        {
            new Vector2(-1.3f, 2.2f), new Vector2(-1.4f, 1.75f), new Vector2(-1.45f, 1.25f), new Vector2(-1.6f, 0.8f)
        };

        private static readonly string[] FinishHints = { "Протолкни только середину — это уши", "Накинь кончик на уши" };

        /// <param name="earLength">Насколько уши выходят за узел.</param>
        public static KnotDefinition CreateDefinition(float earLength = DefaultEarLength)
        {
            var bight = FigureEightBightRecipe.CreateDefinition();
            try
            {
                return Compose(bight, earLength);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bight);
            }
        }

        private static KnotDefinition Compose(KnotDefinition bight, float earLength)
        {
            var into = bight.Trace(IntoLoopStep).points;
            var intoLine = new Polyline(into);
            float backTo = intoLine.ClosestDistance(WayBackEnd, 0f, intoLine.Length, out _);

            // Обратный путь лежит слева от пути туда (по его ходу) — справа по своему ходу.
            var reference = FollowGeometry.Reference(into, true, 0f, backTo);
            var lane = FollowGeometry.Offset(reference, -LaneOffset);

            var ears = new List<Vector2>(into);
            ears.AddRange(Turn(into, lane, earLength).Skip(1));
            var back = new List<Vector2>();
            lane.CopyRange(LaneJoin, lane.Length, back);
            ears.AddRange(back.Skip(1));

            var segments = new List<List<Vector2>>
            {
                new List<Vector2>(bight.Trace(0).points),
                new List<Vector2>(bight.Trace(1).points),
                ears,
                Tip(lane)
            };
            var hints = FigureEightBightRecipe.LayoutHints.Concat(FinishHints).ToList();

            var steps = new List<KnotStep>();
            for (int i = 0; i < segments.Count; i++)
            {
                steps.Add(new TraceStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId, hint = hints[i], points = segments[i], tolerance = Tolerance
                });
            }

            var strands = new List<Strand>
            {
                new Strand
                {
                    id = KnotAssetUtility.PrimaryStrandId, isBight = true, bightHalfGap = FigureEightBightRecipe.HalfGap,
                    startPath = new List<Vector2>(bight.strands[0].startPath)
                }
            };

            var bightCrossings = bight.crossings;
            float intoLength = intoLine.Length;
            float backFrom = new Polyline(ears).Length - (lane.Length - LaneJoin);

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "BunnyEars";
            knot.checkFigureEightShape = true;
            knot.displayName = "Заячьи уши (перепроверить)";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «затяни, подравняй уши».
            knot.description = "Две петли («уши») в одном узле на основе восьмёрки. Используется в спелеологии, " +
                               "чтобы закрепить верёвку на двух точках. Затяни, потянув за уши, и подравняй их: " +
                               "перетяни верёвку из одного уха в другое.";
            knot.strands = strands;
            knot.steps = steps;
            knot.crossings = KnotCrossingFinder.FindWithLayerRule(strands, steps,
                segments.ConvertAll(s => (IReadOnlyList<Vector2>)s), new List<AnchorDefinition>(),
                crossing => LayerOf(crossing, bightCrossings, intoLength, backFrom));
            return knot;
        }

        /// <summary>Разворот за узлом: уши. Расходится от горловины и сходится к началу обратного пути.</summary>
        private static List<Vector2> Turn(List<Vector2> into, Polyline lane, float length)
        {
            Vector2 exit = into[into.Count - 1];
            Vector2 before = into[Mathf.Max(0, into.Count - ExitDirectionPoints)];
            Vector2 forward = (exit - before).normalized;
            Vector2 toLane = (lane.Start - exit).normalized;
            float middle = LaneOffset / 2f;
            float half = middle + TurnSpread;

            Vector2 At(float along, float across) => exit + forward * along + toLane * (middle + across);

            var controls = new List<Vector2>
            {
                before, exit,
                At(length * 0.3f, -half * 0.8f), At(length * 0.75f, -half), At(length, 0f),
                At(length * 0.75f, half), At(length * 0.3f, half * 0.8f),
                lane.PointAt(LaneJoin), lane.PointAt(LaneJoin + 0.5f)
            };
            var samples = CatmullRom.Sample(controls, Spacing, out var indices);
            return samples.GetRange(indices[1], indices[controls.Count - 2] - indices[1] + 1);
        }

        /// <summary>Кончик: продолжает обратный путь, накидывается на уши и уходит за узел.</summary>
        private static List<Vector2> Tip(Polyline lane)
        {
            var controls = new List<Vector2> { lane.PointAt(lane.Length - 0.5f), lane.End };
            controls.AddRange(TipControls);
            var samples = CatmullRom.Sample(controls, Spacing, out var indices);
            return samples.GetRange(indices[1], samples.Count - indices[1]);
        }

        /// <summary>
        /// Слой перехлёста. Раскладка и путь в петлю — как у восьмёрки-проводника, обратный путь — как у соседней ветки,
        /// кончик — НАД ушами (по схеме). Разворот и лишние перехлёсты — ошибка геометрии.
        /// </summary>
        private static bool LayerOf(KnotCrossing crossing, List<KnotCrossing> bightCrossings, float intoLength, float backFrom)
        {
            int step = crossing.stepIndex;
            bool layout = step < IntoLoopStep || (step == IntoLoopStep && crossing.distance <= intoLength);
            if (layout)
            {
                var same = bightCrossings.Where(c => c.stepIndex == step)
                    .OrderBy(c => (c.position - crossing.position).sqrMagnitude).FirstOrDefault();
                if (Vector2.Distance(same.position, crossing.position) < SamePosition) return same.isOver;
            }
            else if (step == IntoLoopStep && crossing.distance >= backFrom && crossing.otherStepIndex != IntoLoopStep)
            {
                var neighbour = bightCrossings.Where(c => c.stepIndex == IntoLoopStep)
                    .OrderBy(c => (c.position - crossing.position).sqrMagnitude).First();
                if (Vector2.Distance(neighbour.position, crossing.position) < NeighbourWindow) return neighbour.isOver;
            }
            else if (step == IntoLoopStep + 1 && crossing.otherStepIndex == IntoLoopStep && crossing.otherDistance <= intoLength)
            {
                return true;
            }

            throw new InvalidOperationException($"Лишний перехлёст шага {step + 1} в {crossing.position}: " +
                $"на {crossing.distance:0.00} (путь туда {intoLength:0.00}, обратно с {backFrom:0.00}), " +
                $"с шагом {crossing.otherStepIndex + 1} на {crossing.otherDistance:0.00}.");
        }

        [MenuItem("Tools/Cave Game/Create Bunny Ears")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
