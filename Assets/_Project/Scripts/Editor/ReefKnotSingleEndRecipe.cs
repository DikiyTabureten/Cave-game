using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Рифовый 14.1 (схема № 7 в claude/knots/KNOT-SCHEMES-2.0.md): вяжется одним концом. Раскладка и первый полуузел —
    /// <see cref="SquareKnotRecipe"/>. Во втором полуузле конец A проходит изгиб B, разворачивается за узлом и идёт
    /// обратно рядом со своей веткой, повторяя её НАД и ПОД. Сдвоение — два участка одной пряди, петель-прядей в узле нет.
    /// Старый рифовый (<see cref="ReefKnotRecipe"/>) остаётся отдельным узлом.
    /// </summary>
    public static class ReefKnotSingleEndRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/ReefKnotSingleEnd.asset";

        /// <summary>С какой стороны ветки «туда» (по ходу обратного пути) ложится обратный путь.</summary>
        public const FollowSide DefaultSide = FollowSide.Right;

        /// <summary>Расстояние между ветками — как у обратного пути восьмёрки одним концом.</summary>
        public const float LaneOffset = FigureEightFollowThroughTraceRecipe.LaneOffset;

        /// <summary>Допуск обратного пути: уже расстояния между ветками, иначе конец перескочит на другую сторону.</summary>
        public const float ReturnTolerance = FigureEightFollowThroughTraceRecipe.ReturnTolerance;

        /// <summary>Полуширина петельки разворота.</summary>
        public const float DefaultTurnRadius = 0.45f;

        private const float Spacing = SquareKnotRecipe.Spacing;
        private const float Tolerance = SquareKnotRecipe.Tolerance;

        // Контрольная точка шага «затяни» у прямого, за изгибом B: здесь конец разворачивается.
        private const int ExitControl = 2;
        // Сколько точек назад задают направление выхода из узла.
        private const int ExitDirectionPoints = 6;
        // Длина петельки вдоль выхода из узла.
        private const float TurnLength = 1.85f;
        // Хвостик: длина и насколько он отходит от своей ветки.
        private const float TailLength = 1f;
        private const float TailSpread = 0.4f;
        // Дальше этого перехлёст обратного пути не относится к перехлёсту соседней ветки.
        private const float NeighbourWindow = 0.6f;
        private const float SamePosition = 1e-2f;

        private const int ThereStep = 1;
        private const int ReturnStep = 3;

        // Подсказки — из схемы.
        private static readonly string[] Hints =
        {
            "Правый над левым — и под",
            "Второй полуузел — не до конца",
            "Развернись",
            "Обратно по своему следу",
            "Хвостик снаружи — за него развязывают"
        };

        /// <param name="side">Сторона обратного пути: один параметр, чтобы отразить его.</param>
        /// <param name="turnRadius">Размер петельки разворота.</param>
        public static KnotDefinition CreateDefinition(FollowSide side = DefaultSide, float turnRadius = DefaultTurnRadius)
        {
            var square = SquareKnotRecipe.CreateDefinition();
            try
            {
                return Compose(square, side, turnRadius);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(square);
            }
        }

        private static KnotDefinition Compose(KnotDefinition square, FollowSide side, float turnRadius)
        {
            var pass = PassThroughBight(square);
            var there = new List<Vector2>(square.Trace(ThereStep).points);
            there.AddRange(pass.Skip(1));

            var reference = FollowGeometry.Reference(pass, true, 0f, 0f);
            var lane = FollowGeometry.Offset(reference, LaneOffset * FollowGeometry.SideSign(side));
            var back = new List<Vector2>();
            lane.CopyRange(0f, lane.Length, back);

            var segments = new List<List<Vector2>>
            {
                new List<Vector2>(square.Trace(0).points),
                there,
                Turn(pass, lane, turnRadius),
                back,
                Tail(lane, side)
            };

            var steps = new List<KnotStep>();
            for (int i = 0; i < segments.Count; i++)
            {
                steps.Add(new TraceStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId, hint = Hints[i], points = segments[i],
                    tolerance = i == ReturnStep ? ReturnTolerance : Tolerance
                });
            }

            var strands = new List<Strand>
            {
                new Strand { id = KnotAssetUtility.PrimaryStrandId, startPath = new List<Vector2>(square.strands[0].startPath) },
                new Strand
                {
                    id = SquareKnotRecipe.SecondStrandId, fixedOnly = true,
                    startPath = new List<Vector2>(square.strands[1].startPath)
                }
            };

            var squareCrossings = square.crossings;
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "ReefKnotSingleEnd";
            knot.displayName = "Рифовый 14.1";
            // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверь».
            knot.description = "Прямой узел, в котором ходовой конец во втором полуузле не протянут до конца, " +
                               "а развёрнут и проведён обратно рядом с собой. Снаружи остаётся петелька, " +
                               "развязывается рывком за хвостик. " +
                               "Проверь: концы каждой верёвки выходят из узла вместе, с одной стороны.";
            knot.strands = strands;
            knot.steps = steps;
            knot.crossings = KnotCrossingFinder.FindWithLayerRule(strands, steps,
                segments.ConvertAll(s => (IReadOnlyList<Vector2>)s), new List<AnchorDefinition>(),
                crossing => LayerOf(crossing, squareCrossings));
            return knot;
        }

        /// <summary>Проход сквозь изгиб B: шаг «затяни» прямого, обрезанный сразу за изгибом.</summary>
        private static List<Vector2> PassThroughBight(KnotDefinition square)
        {
            var full = new Polyline(square.Trace(2).points);
            Vector2 exit = SquareKnotRecipe.StepControlsA()[2][ExitControl];
            var pass = new List<Vector2>();
            full.CopyRange(0f, full.ClosestDistance(exit, 0f, full.Length, out _), pass);
            return pass;
        }

        /// <summary>Петелька за узлом: расходится от горловины в обе стороны и сходится к началу обратного пути.</summary>
        private static List<Vector2> Turn(List<Vector2> pass, Polyline lane, float radius)
        {
            Vector2 exit = pass[pass.Count - 1];
            Vector2 before = pass[Mathf.Max(0, pass.Count - ExitDirectionPoints)];
            Vector2 forward = (exit - before).normalized;
            Vector2 toLane = (lane.Start - exit).normalized;
            float middle = LaneOffset / 2f;

            Vector2 At(float along, float across) => exit + forward * along + toLane * (middle + across);

            var controls = new List<Vector2>
            {
                before, exit,
                At(0.4f, -radius * 0.6f), At(1f, -radius), At(TurnLength - 0.25f, -radius * 0.55f),
                At(TurnLength, 0f),
                At(TurnLength - 0.25f, radius * 0.55f), At(1f, radius), At(0.4f, radius * 0.6f),
                lane.Start, lane.PointAt(0.5f)
            };
            var samples = CatmullRom.Sample(controls, Spacing, out var indices);
            int from = indices[1];
            int to = indices[controls.Count - 2];
            return samples.GetRange(from, to - from + 1);
        }

        /// <summary>Хвостик: продолжает обратный путь и отходит от своей ветки, узел не пересекает.</summary>
        private static List<Vector2> Tail(Polyline lane, FollowSide side)
        {
            Vector2 end = lane.End;
            Vector2 before = lane.PointAt(lane.Length - 0.5f);
            Vector2 along = (end - before).normalized;
            Vector2 away = new Vector2(-along.y, along.x) * FollowGeometry.SideSign(side);

            var controls = new List<Vector2>
            {
                before, end,
                end + along * (TailLength / 2f) + away * (TailSpread / 3f),
                end + along * TailLength + away * TailSpread
            };
            var samples = CatmullRom.Sample(controls, Spacing, out var indices);
            int from = indices[1];
            return samples.GetRange(from, samples.Count - from);
        }

        /// <summary>
        /// Слой перехлёста. До разворота — как у прямого, на обратном пути — как у соседней ветки (шаг 4 схемы).
        /// Разворот и хвостик узел не пересекают.
        /// </summary>
        private static bool LayerOf(KnotCrossing crossing, List<KnotCrossing> squareCrossings)
        {
            var nearest = squareCrossings.OrderBy(c => (c.position - crossing.position).sqrMagnitude).First();
            float gap = Vector2.Distance(nearest.position, crossing.position);

            if (crossing.stepIndex <= ThereStep && gap < SamePosition) return nearest.isOver;

            bool besideB = crossing.otherStepIndex == KnotCrossing.StandingPart &&
                           crossing.otherStrandId == SquareKnotRecipe.SecondStrandId;
            if (crossing.stepIndex == ReturnStep && besideB && gap < NeighbourWindow) return nearest.isOver;

            throw new InvalidOperationException($"Лишний перехлёст шага {crossing.stepIndex + 1} в {crossing.position}.");
        }

        [MenuItem("Tools/Cave Game/Create Reef Knot 14.1")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
