using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Простой штык на обмотке: обнос перекладины (WrapStep вокруг опоры), три полуштыка вокруг коренной части
    /// (WrapStep вокруг линии) и хвост вдоль коренной (FollowStep). Вид сверху: коренная часть приходит слева,
    /// перекладина стоит вертикально (x = 0). Длина хвоста — в ассете <see cref="TwoHalfHitchesSettings"/>,
    /// шаг между полуштыками (minSpacing) — в инспекторе ассета узла.
    /// </summary>
    public static class TwoHalfHitchesRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/TwoHalfHitches.asset";
        public const string BarAnchorId = "bar";

        /// <summary>Длина прямого участка хвоста по умолчанию, в юнитах.</summary>
        public const float DefaultTailLength = 1.8f;

        private const float Spacing = 0.05f;
        private const int HalfHitchCount = 3;

        // Коренная часть слева до перекладины. Кончается левее перекладины: обнос — уже шаг игрока.
        private static readonly Vector2[] StandingControls =
        {
            new Vector2(-8.5f, 0f), new Vector2(-5f, 0f), new Vector2(-1.2f, 0f)
        };

        // Полуштыки ложатся вокруг коренной части дальше от перекладины, чем x ≈ −4.3 (для трёх витков с шагом 1.4).
        // Хвост начинается левее и идёт вдоль коренной прочь от перекладины, рядом с ней.
        private const float TailStartFromBar = 4.1f;
        private const float TailLaneOffset = 0.3f;
        private const float TailCorridor = 0.5f;

        // Насколько далеко кончик может уйти от линии при полуштыках: после обноса он ниже конца коренной части.
        private const float HitchReach = 2f;

        private const string TurnHint = "Обнеси конец вокруг перекладины: сначала ПОД ней, потом обратно НАД.";
        private const string HitchesHint =
            "Сделай три полуштыка вокруг коренной части: обведи конец НАД ней, потом ПОД и продень в петлю. " +
            "Каждый следующий полуштык — дальше от перекладины.";
        private const string TailHint = "Затяни: сдвинь полуштыки к перекладине, хвост оставь вдоль коренной.";

        /// <summary>Вертикальная перекладина: центр (0; −0.4), длина 3.6, толщина 0.4.</summary>
        public static AnchorDefinition CreateBar()
        {
            return AnchorDefinition.Segment(BarAnchorId, AnchorKind.Post, new Vector2(0f, -2.2f), new Vector2(0f, 1.4f), 0.4f);
        }

        /// <summary>Узел с длиной хвоста из ассета настроек (или по умолчанию, если ассета нет).</summary>
        public static KnotDefinition CreateDefinition()
        {
            return CreateDefinition(TwoHalfHitchesSettings.LoadOrDefault().tailLength);
        }

        public static KnotDefinition CreateDefinition(float tailLength)
        {
            var bar = CreateBar();
            var standing = CatmullRom.Sample(StandingControls, Spacing, out _);
            float standingLength = new Polyline(standing).Length;

            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = "TwoHalfHitches";
            knot.displayName = "Штык";
            knot.description = "Простой штык надёжно привязывает верёвку к опоре: перекладине, дереву или кольцу.";
            knot.strands = new List<Strand> { new Strand { id = KnotAssetUtility.PrimaryStrandId, startPath = standing } };
            knot.anchors = new List<AnchorDefinition> { bar };
            knot.crossings = new List<KnotCrossing>();
            knot.steps = new List<KnotStep>
            {
                // Перекладина смотрит вверх: «слева» от неё — сторона коренной части. Конец уходит вправо ПОД ней,
                // значит переход слева направо — «под», и clockwise = false.
                new WrapStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId, hint = TurnHint,
                    targetAnchorId = BarAnchorId, turns = 1, clockwise = false
                },
                // Коренная часть смотрит вправо: «слева» от неё — сверху. Полуштык поднимается снизу НАД ней,
                // это переход справа налево — «над» при clockwise = false.
                new WrapStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId, hint = HitchesHint,
                    targetStrandId = KnotAssetUtility.PrimaryStrandId, standingPartOnly = true,
                    turns = HalfHitchCount, clockwise = false, minSpacing = WrapStep.DefaultMinSpacing,
                    advance = WrapAdvance.AwayFromPoint, advancePoint = bar.shape.Center, reach = HitchReach
                },
                new FollowStep
                {
                    strandId = KnotAssetUtility.PrimaryStrandId, hint = TailHint,
                    alongStrandId = KnotAssetUtility.PrimaryStrandId, alongStandingPart = true, reverse = true,
                    trimStart = TailStartFromBar, trimEnd = Mathf.Max(0f, standingLength - TailStartFromBar - tailLength),
                    corridor = TailCorridor, side = FollowSide.Left, laneOffset = TailLaneOffset
                }
            };
            return knot;
        }

        [MenuItem("Tools/Cave Game/Create Two Half Hitches")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }
    }
}
