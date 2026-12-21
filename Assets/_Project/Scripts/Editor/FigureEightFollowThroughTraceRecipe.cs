using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Восьмёрка одним концом для «Обучения» (схема № 14 в claude/knots/KNOT-SCHEMES.md): весь узел — ходы по точкам.
    /// Восьмёрка — путь из <see cref="FigureEightRecipe"/>, карабин — тот же, что в варианте «Проверь себя». Конец
    /// продевается сквозь карабин и возвращается дорожкой рядом с первым проходом, от хвоста к коренной части.
    /// В каждом перехлёсте дорожка ложится так же НАД или ПОД, как соседняя ветка.
    /// Контрольный узел (шаг 6 схемы) — текст на экране «Узел завязан».
    /// </summary>
    public static class FigureEightFollowThroughTraceRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/FigureEightFollowThroughTrace.asset";

        /// <summary>С какой стороны первого прохода (по ходу обратного пути) ложится дорожка.</summary>
        public const FollowSide DefaultSide = FollowSide.Left;

        /// <summary>Расстояние между ветками: чуть больше толщины верёвки, как у встречной восьмёрки.</summary>
        public const float LaneOffset = 0.26f;

        /// <summary>Допуск обратного пути: уже расстояния между ветками, иначе конец перескочит на другую сторону.</summary>
        public const float ReturnTolerance = 0.2f;

        /// <summary>Сколько коренной части остаётся свободной за концом дорожки.</summary>
        public const float StandingLeft = 1.4f;

        private const float Spacing = 0.05f;
        // Дальше этого вдоль верёвки перехлёст дорожки не относится к перехлёсту первого прохода: ошибка геометрии.
        private const float NeighbourWindow = 1.2f;
        // Сколько точек хвоста назад задают направление входа в карабин (как в варианте «Проверь себя»).
        private const int TailDirectionPoints = 6;

        // Обратный путь — три шага: хвост и продевание, обход вокруг коренной, вдоль коренной.
        private const int ReturnStages = 3;

        private const string EightHint = "Восьмёрка — не затягивай";

        // Подсказки — из схемы.
        private static readonly string[] Hints =
        {
            EightHint, EightHint, EightHint, EightHint,
            "Обнеси опору",
            "Иди по своему следу",
            "Не перескакивай на другую сторону",
            "Расправь и затяни"
        };

        /// <param name="side">Сторона дорожки: один параметр, чтобы отразить обратный путь.</param>
        public static KnotDefinition CreateDefinition(FollowSide side = DefaultSide)
        {
            var built = FigureEightRecipe.Build();
            var carabiner = FigureEightFollowThroughRecipe.CreateCarabiner(built);

            var rope = FirstPass(built);
            var reference = FollowGeometry.Reference(ToList(rope), true, 0f, StandingLeft);
            var lane = FollowGeometry.Offset(reference, LaneOffset * FollowGeometry.SideSign(side));

            var segments = new List<List<Vector2>>(built.Steps) { ThroughCarabiner(built, carabiner, lane, side) };
            int firstReturn = segments.Count;
            var stageStarts = StageStarts(built, reference, lane);
            for (int stage = 0; stage < ReturnStages; stage++)
            {
                var points = new List<Vector2>();
                lane.CopyRange(stageStarts[stage], stageStarts[stage + 1], points);
                segments.Add(points);
            }

            var steps = new List<KnotStep>();
            for (int i = 0; i < segments.Count; i++)
            {
                steps.Add(new TraceStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId, hint = Hints[i], points = segments[i],
                    tolerance = i >= firstReturn ? ReturnTolerance : FigureEightRecipe.StepTolerance
                });
            }

            var strands = new List<Strand>
            {
                new Strand { id = KnotAssetUtility.PrimaryStrandId, startPath = built.StandingPart }
            };
            var anchors = new List<AnchorDefinition> { carabiner };
            var passes = FirstPassLayers(built);

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "FigureEightFollowThroughTrace";
            knot.checkFigureEightShape = true;
            knot.displayName = "Восьмёрка одним концом";
            // TODO: проверить инструктором — черновик по первой строке схемы и её шагу «контрольный узел».
            knot.description = "Петля-восьмёрка, завязанная вокруг опоры, карабина или обвязки, когда петлю нельзя накинуть. " +
                               "Проверь: в каждой части узла две параллельные ветки. " +
                               "Контрольный узел на хвосте завязывают вплотную к восьмёрке.";
            knot.strands = strands;
            knot.steps = steps;
            knot.anchors = anchors;
            knot.crossings = KnotCrossingFinder.FindWithLayerRule(strands, steps, segments.ConvertAll(s => (IReadOnlyList<Vector2>)s),
                anchors, crossing => LayerOf(crossing, built, firstReturn, stageStarts, rope, reference, lane, passes));
            return knot;
        }

        /// <summary>Первый проход одной ломаной: коренная часть и шаги восьмёрки.</summary>
        private static Polyline FirstPass(KnotBuilder.Result built)
        {
            var points = new List<Vector2>(built.StandingPart);
            foreach (var step in built.Steps) points.AddRange(step.GetRange(1, step.Count - 1));
            return new Polyline(points);
        }

        private static List<Vector2> ToList(Polyline line)
        {
            var points = new List<Vector2>(line.Count);
            for (int i = 0; i < line.Count; i++) points.Add(line[i]);
            return points;
        }

        /// <summary>
        /// Продевание: от конца хвоста прямо сквозь отверстие карабина, разворот за ним и обратно мимо его края —
        /// к началу дорожки. Контур кольца пересекается дважды, разворот огибает кольцо с той стороны, где лежит дорожка.
        /// </summary>
        private static List<Vector2> ThroughCarabiner(KnotBuilder.Result built, AnchorDefinition carabiner, Polyline lane,
            FollowSide side)
        {
            var tail = built.Steps[built.Steps.Count - 1];
            Vector2 tailEnd = tail[tail.Count - 1];
            Vector2 before = tail[Mathf.Max(0, tail.Count - TailDirectionPoints)];
            Vector2 forward = (carabiner.shape.center - tailEnd).normalized;
            // Дорожка слева по ходу назад — это справа по ходу к карабину.
            Vector2 toLane = new Vector2(forward.y, -forward.x) * FollowGeometry.SideSign(side);

            Vector2 At(float along, float across) => tailEnd + forward * along + toLane * across;

            var controls = new List<Vector2>
            {
                before, tailEnd,
                carabiner.shape.center,
                At(1.85f, 0.1f), At(2.05f, 0.6f), At(1.65f, 1.1f), At(0.9f, 1.2f), At(0.35f, 0.85f),
                lane.Start, lane.PointAt(0.5f)
            };
            var samples = CatmullRom.Sample(controls, Spacing, out var indices);
            int from = indices[1];
            int to = indices[controls.Count - 2];
            return samples.GetRange(from, to - from + 1);
        }

        /// <summary>Границы шагов обратного пути вдоль дорожки: хвост и шаг 3, шаги 2 и 1, коренная часть.</summary>
        private static float[] StageStarts(KnotBuilder.Result built, Polyline reference, Polyline lane)
        {
            float Length(int step) => new Polyline(built.Steps[step]).Length;

            float tailAndTuck = Length(3) + Length(2);
            float aroundStanding = tailAndTuck + Length(1) + Length(0);
            return new[]
            {
                0f,
                reference.MapDistance(tailAndTuck, lane),
                reference.MapDistance(aroundStanding, lane),
                lane.Length
            };
        }

        /// <summary>Оба прохода каждого перехлёста восьмёрки: где вдоль первого прохода и сверху ли эта ветка.</summary>
        private static List<(float distance, bool isOver)> FirstPassLayers(KnotBuilder.Result built)
        {
            float standing = new Polyline(built.StandingPart).Length;
            var starts = new List<float>();
            float start = standing;
            foreach (var step in built.Steps)
            {
                starts.Add(start);
                start += new Polyline(step).Length;
            }

            var passes = new List<(float distance, bool isOver)>();
            foreach (var crossing in built.Crossings)
            {
                passes.Add((starts[crossing.stepIndex] + crossing.distance, crossing.isOver));
                float other = crossing.otherStepIndex == KnotCrossing.StandingPart
                    ? crossing.otherDistance
                    : starts[crossing.otherStepIndex] + crossing.otherDistance;
                passes.Add((other, !crossing.isOver));
            }
            return passes;
        }

        /// <summary>
        /// Слой перехлёста. Восьмёрка — как в её рецепте, кольцо — как нашёл поиск, дорожка — как соседняя ветка
        /// в ближайшем перехлёсте первого прохода (шаг 4 схемы).
        /// </summary>
        private static bool LayerOf(KnotCrossing crossing, KnotBuilder.Result built, int firstReturn, float[] stageStarts,
            Polyline rope, Polyline reference, Polyline lane, List<(float distance, bool isOver)> passes)
        {
            if (crossing.IsAnchor) return crossing.isOver;

            if (crossing.stepIndex < built.Steps.Count)
            {
                foreach (var own in built.Crossings)
                {
                    if (own.stepIndex == crossing.stepIndex && Mathf.Abs(own.distance - crossing.distance) < 1e-3f) return own.isOver;
                }
                throw new InvalidOperationException($"Перехлёст восьмёрки в {crossing.position} не найден в её рецепте.");
            }

            if (crossing.stepIndex < firstReturn)
            {
                throw new InvalidOperationException($"Продевание пересекает верёвку в {crossing.position}: его нужно отодвинуть.");
            }

            float along = stageStarts[crossing.stepIndex - firstReturn] + crossing.distance;
            float neighbour = rope.Length - lane.MapDistance(along, reference);
            float best = float.MaxValue;
            bool isOver = false;
            foreach (var (distance, over) in passes)
            {
                float gap = Mathf.Abs(distance - neighbour);
                if (gap >= best) continue;
                best = gap;
                isOver = over;
            }

            if (best > NeighbourWindow)
            {
                throw new InvalidOperationException($"Дорожка пересекает верёвку в {crossing.position}, где у первого прохода перехлёста нет.");
            }
            return isOver;
        }

        [MenuItem("Tools/Cave Game/Create Figure Eight Follow Through (Trace)")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
