using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Грейпвайн (схема № 10). Верёвки лежат внахлёст навстречу: A приходит слева (y &gt; 0), B — справа (y &lt; 0),
    /// в середине они рядом и обматываются как одна толстая линия (пучок). Конец A загибается вверх справа от центра,
    /// делает два витка вокруг обеих верёвок — каждый следующий ближе к коренной A — и проходит под витками обратно,
    /// в сторону своего конца; хвост выходит НАД верёвкой B. Вторая половина — та же, повёрнутая на 180° вокруг
    /// центра узла (<see cref="Turn"/>): так у готового узла крестики обеих половин — с одной стороны.
    /// Геометрия сразу затянутая: половины сходятся в середине (сведение половин — Промт 20).
    /// «Обучение» — ход по точкам; «Проверь себя» — обмотка пучка с пунктиром, продеть под витки, вывести конец;
    /// обмотка второй половины выводится из первой (<see cref="WrapMirror"/>).
    /// </summary>
    public static class GrapevineRecipe
    {
        public const string AssetPath = "Assets/_Project/Data/Knots/Grapevine.asset";
        public const string WrapAssetPath = "Assets/_Project/Data/Knots/GrapevineWrap.asset";
        public const string StrandA = "A";
        public const string StrandB = "B";

        private const float Spacing = 0.05f;
        private const float Tolerance = 0.35f;
        // Контрольные точки записаны в маленьком масштабе, в игре узел крупнее. Масштаб крупный, а коренные части
        // короткие: камера вписывает узел целиком, и витки с промежутками между ними видны крупно, а верёвка
        // на экране не тоньше, чем у других узлов.
        private const float Scale = 2.6f;
        // Половина расстояния между верёвками в масштабе контрольных точек: между ними видна щель шире верёвки.
        private const float Gap = 0.15f;

        /// <summary>
        /// Верёвки ближе этого друг к другу витки обматывают как одну (<see cref="WrapStep.bundleGap"/>):
        /// больше расстояния между верёвками (2 · <see cref="Gap"/> · <see cref="Scale"/> = 0.78) с запасом.
        /// </summary>
        public const float BundleGap = 1f;

        // Насколько далеко от пучка может уйти кончик при витках: верх первого витка — около 2 от осевой.
        private const float WrapReach = 2.5f;

        private const string WrapHint = "Два витка вокруг обеих";
        private const string TuckHint = "Протяни под витками";
        private const string TightenHint = "Затяни первую половину";
        private const string SecondWrapHint = "Теперь вторая верёвка — так же";
        private const string FinalHint = "Сведи половинки вместе";

        // Верёвка A: коренная слева, в середине — вдоль B, конец загибается вверх справа от центра.
        private static readonly Vector2[] StandingA =
        {
            new Vector2(-3.2f, Gap), new Vector2(-1.2f, Gap), new Vector2(1.2f, Gap), new Vector2(1.5f, 0.3f),
            new Vector2(1.65f, 0.55f)
        };

        // Два витка: вниз НАД обеими верёвками, внизу на шаг влево, вверх ПОД обеими; второй — левее, к коренной A.
        private static readonly Vector2[] Turns =
        {
            new Vector2(1.5f, 0.75f), new Vector2(1.2f, 0.72f), new Vector2(1.1f, 0.35f), new Vector2(1.1f, -0.35f),
            new Vector2(1f, -0.6f), new Vector2(0.9f, -0.35f), new Vector2(0.9f, 0.35f), new Vector2(0.78f, 0.6f),
            new Vector2(0.65f, 0.35f), new Vector2(0.65f, -0.35f), new Vector2(0.55f, -0.6f), new Vector2(0.45f, -0.35f),
            new Vector2(0.45f, 0.3f)
        };

        // Под витками: НАД своей верёвкой внутрь витков, вдоль верёвок между ними — в сторону своего конца.
        private static readonly Vector2[] Tuck =
        {
            new Vector2(0.32f, 0.3f), new Vector2(0.27f, 0.1f), new Vector2(0.38f, 0f), new Vector2(0.8f, 0f),
            new Vector2(1.25f, 0f), new Vector2(1.4f, -0.02f)
        };

        // Вывести конец: хвост выходит НАД верёвкой B.
        private static readonly Vector2[] Tail =
        {
            new Vector2(1.6f, -0.3f), new Vector2(1.85f, -0.5f), new Vector2(2.2f, -0.6f)
        };

        // Слои по ходу шага (одинаковы для обеих половин): «своя» — верёвка того, кто вяжет, «чужая» — другая.
        // Витки: НАД своей, НАД чужой, ПОД чужой, ПОД своей — дважды.
        private static readonly bool[] TurnLayers = { true, true, false, false, true, true, false, false };
        // Под витками: НАД своей верёвкой, затем НАД нижней половиной витка и ПОД верхней — у каждого витка.
        private static readonly bool[] TuckLayers = { true, true, false, true, false };
        // В «Проверь себя» витки — след игрока, перехлёсты с ними не ищутся: остаётся только своя верёвка.
        private static readonly bool[] TuckWrapLayers = { true };
        private static readonly bool[] TailLayers = { true };

        /// <summary>Вторая половина узла из первой: поворот на 180° вокруг центра.</summary>
        public static Vector2 Turn(Vector2 point) => -point;

        /// <summary>«Обучение»: обе половины — ход по точкам.</summary>
        public static KnotDefinition CreateDefinition()
        {
            var plan = new KnotPlan(Spacing).AddStrand(CreateStrandA()).AddStrand(CreateStrandB());
            AddHalf(plan, StrandA, WrapHint, TightenHint, false);
            AddHalf(plan, StrandB, SecondWrapHint, FinalHint, true);
            return Finish(plan, "Grapevine");
        }

        /// <summary>
        /// «Проверь себя»: два витка вокруг пучка (чужая верёвка и свой отрезок) к своей коренной, продеть под витки,
        /// вывести конец. Пунктир витков — путь «Обучения»; обмотка второй половины — зеркальная от первой.
        /// </summary>
        public static KnotDefinition CreateWrapDefinition()
        {
            var a = CreateStrandA();
            var b = CreateStrandB();
            var training = CreateDefinition();
            var guide = new List<Vector2>(training.Trace(0).points);
            Object.DestroyImmediate(training);

            var wrapA = new WrapStep
            {
                strandId = StrandA, hint = WrapHint,
                targetStrandIds = new List<string> { StrandB }, includeOwnStandingPart = true, standingPartOnly = true,
                bundleGap = BundleGap, reach = WrapReach,
                // Пучок идёт вдоль B (справа налево): «над» — сверху вниз, то есть справа налево — clockwise = false.
                turns = 2, clockwise = false, minSpacing = WrapStep.DefaultMinSpacing,
                advance = WrapAdvance.TowardPoint, advancePoint = a.startPath[0],
                guidePoints = guide
            };
            var wrapB = MirrorToSecondHalf(wrapA, new RopeState(new[] { a, b }));
            wrapB.hint = SecondWrapHint;

            var plan = new KnotPlan(Spacing).AddStrand(a).AddStrand(b);
            plan.Wrap(wrapA);
            Trace(plan, StrandA, TuckHint, Tuck, TuckWrapLayers, false, true);
            Trace(plan, StrandA, TightenHint, Tail, TailLayers, false);
            plan.Wrap(wrapB);
            Trace(plan, StrandB, TuckHint, Tuck, TuckWrapLayers, true, true);
            Trace(plan, StrandB, FinalHint, Tail, TailLayers, true);
            return Finish(plan, "GrapevineWrap");
        }

        /// <summary>
        /// Обмотка второй половины: отражение относительно поперечной оси (A → B) и затем вдоль оси узла —
        /// вместе это поворот на 180°. Направление витков выводит <see cref="WrapMirror"/> на каждом отражении.
        /// </summary>
        private static WrapStep MirrorToSecondHalf(WrapStep first, RopeState state)
        {
            var across = new MirrorAxis(Vector2.zero, Vector2.up);
            var along = new MirrorAxis(Vector2.zero, Vector2.right);
            var swap = new Dictionary<string, string> { { StrandA, StrandB }, { StrandB, StrandA } };
            return WrapMirror.Mirror(WrapMirror.Mirror(first, across, swap, state), along, null, state);
        }

        private static void AddHalf(KnotPlan plan, string strandId, string wrapHint, string tailHint, bool turned)
        {
            Trace(plan, strandId, wrapHint, Turns, TurnLayers, turned);
            Trace(plan, strandId, TuckHint, Tuck, TuckLayers, turned);
            Trace(plan, strandId, tailHint, Tail, TailLayers, turned);
        }

        private static void Trace(KnotPlan plan, string strandId, string hint, IEnumerable<Vector2> controls,
            IReadOnlyList<bool> layers, bool turned, bool tuckUnderWraps = false)
        {
            var points = controls.Select(Lay).Select(p => turned ? Turn(p) : p).ToArray();
            plan.Trace(new TraceStep { strandId = strandId, hint = hint, tolerance = Tolerance, tuckUnderWraps = tuckUnderWraps },
                points, layers);
        }

        private static KnotDefinition Finish(KnotPlan plan, string name)
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.name = name;
            knot.displayName = "Грейпвайн";
            // TODO: проверить инструктором — черновик по первой строке схемы и её пункту «проверка».
            knot.description = "Грейпвайн надёжно связывает две верёвки: каждая половина — двойной контрольный узел " +
                               "вокруг соседней верёвки. Проверь: с одной стороны узла видны крестики, с другой — " +
                               "параллельные витки.";
            plan.Build().ApplyTo(knot);
            return knot;
        }

        private static Strand CreateStrandA() => new Strand
        {
            id = StrandA, startPath = CatmullRom.Sample(StandingA.Select(Lay).ToArray(), Spacing, out _)
        };

        /// <summary>Верёвка B — верёвка A, повёрнутая на 180°: коренная справа, конец загибается вниз слева.</summary>
        private static Strand CreateStrandB() => new Strand
        {
            id = StrandB, startPath = CreateStrandA().startPath.Select(Turn).ToList()
        };

        private static Vector2 Lay(Vector2 point) => point * Scale;

        [MenuItem("Tools/Cave Game/Create Grapevine")]
        public static KnotDefinition CreateOrUpdateAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateDefinition(), AssetPath);
        }

        [MenuItem("Tools/Cave Game/Create Grapevine (Wrap)")]
        public static KnotDefinition CreateOrUpdateWrapAsset()
        {
            return KnotAssetUtility.SaveOrUpdate(CreateWrapDefinition(), WrapAssetPath);
        }
    }
}
