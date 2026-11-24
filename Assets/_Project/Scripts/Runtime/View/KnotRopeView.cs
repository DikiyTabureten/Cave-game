using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Сколько узла пройдено: текущий шаг и сколько уложено на нём.</summary>
    public readonly struct KnotProgress
    {
        public readonly int CurrentStep;
        public readonly float StepDistance;
        public readonly bool Completed;
        // Для каждого шага — сколько начала его пути из данных не рисуется (его заменил стык от следа обмотки).
        private readonly IReadOnlyList<float> _joinFrom;

        /// <param name="stepDistance">Сколько уложено на текущем шаге вдоль его пути из данных.</param>
        /// <param name="joinFrom">По шагам: сколько начала пути из данных не рисуется; null — у всех 0.</param>
        public KnotProgress(int currentStep, float stepDistance, bool completed, IReadOnlyList<float> joinFrom = null)
        {
            CurrentStep = currentStep;
            StepDistance = stepDistance;
            Completed = completed;
            _joinFrom = joinFrom;
        }

        /// <summary>Сколько начала шага не рисуется: после обмотки шаг начат стыком от конца следа.</summary>
        public float JoinFrom(int stepIndex)
        {
            return _joinFrom != null && stepIndex >= 0 && stepIndex < _joinFrom.Count ? _joinFrom[stepIndex] : 0f;
        }

        /// <summary>Сколько уложено на шаге: весь (float.MaxValue), часть или ничего.</summary>
        public float Laid(int stepIndex)
        {
            if (stepIndex == KnotCrossing.StandingPart || Completed || stepIndex < CurrentStep) return float.MaxValue;
            return stepIndex == CurrentStep ? StepDistance : 0f;
        }
    }

    /// <summary>
    /// Рисует уложенную часть верёвки всех прядей по цепочкам <see cref="KnotLayout"/>: коренные части и ходы
    /// по точкам. Порядок слоёв — <see cref="KnotSorting"/>: обводка → участки верёвки (коренная часть и каждый шаг
    /// своим цветом) → опоры → в каждом перехлёсте (и там, где верёвка идёт над опорой) тень и верхний участок.
    /// Повтор пути и обмотку рисуют <see cref="FollowStrandView"/> и <see cref="WrapTrailView"/>.
    /// </summary>
    public sealed class KnotRopeView
    {
        private sealed class ChainView
        {
            public KnotLayout.Chain Chain;
            public LineRenderer Outline;
            // [k] — участок Chain.Parts[k].
            public LineRenderer[] Parts;
            // Ведомая петля: вместо Outline и Parts — двойная линия, [k] — участок Chain.Parts[k].
            public BightLineView[] BightOutlines;
            public BightLineView[] BightParts;
            public float BightHalfGap;
            // Прядь со сменой способа ведения: участки рисует этот вид.
            public FormedChainView Formed;
            public float Drawn;
            // Изгиб на середине верёвки: прядь, основание на первом участке цепочки (вдоль его пути).
            public Strand MiddleBight;
            public float MiddleBaseDistance;
            // Участки, из которых изгиб на середине берёт окно: вторая половина линии после окна.
            public LineRenderer HoleOutline;
            public LineRenderer[] PartsAfterHole;
            // Где сейчас окно вырезано из цепочки; MaxValue — не вырезано.
            public float HoleFrom = float.MaxValue;
            public float HoleTo = float.MaxValue;

            /// <summary>Участок [from, to] без вырезанного окна: верхний участок перехлёста не заходит в него.</summary>
            public void ClipToHole(float center, ref float from, ref float to)
            {
                if (HoleFrom == float.MaxValue) return;
                if (center <= HoleFrom) to = Mathf.Min(to, HoleFrom);
                else if (center >= HoleTo) from = Mathf.Max(from, HoleTo);
            }

            public bool IsBight => BightParts != null;

            /// <summary>Верхний участок перехлёста на этом шаге — обе ветви изгиба.</summary>
            public bool IsDoubleAt(int stepIndex) => IsBight || (Formed != null && Formed.IsDoubleAt(stepIndex));
        }

        private readonly KnotVisualSettings _settings;
        private readonly IReadOnlyList<Strand> _strands;
        private readonly IReadOnlyList<KnotStep> _steps;
        private readonly List<ChainView> _chains = new List<ChainView>();
        // Для каждой цепочки раскладки — её представление; null — цепочку здесь не рисуют.
        private readonly ChainView[] _byChain;
        private readonly List<KnotLayout.CrossingDraw> _crossings;
        private readonly LineRenderer[] _crossingShadows;
        private readonly LineRenderer[] _crossingTops;
        // Верхний участок на ведомой петле — обе ветви: закрывает все пересечения линий одним слоем.
        private readonly BightLineView[] _bightShadows;
        private readonly BightLineView[] _bightTops;
        // Верхний участок на ушах: первое ухо — в _bightTops, второе (если сверху оба) — здесь.
        private readonly BightLineView[] _secondEarShadows;
        private readonly BightLineView[] _secondEarTops;
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];

        public KnotRopeView(Transform parent, KnotDefinition knot, KnotLayout layout, Material material, KnotVisualSettings settings)
        {
            _settings = settings;
            _strands = knot.strands;
            _steps = knot.steps;

            var root = new GameObject("Rope").transform;
            root.SetParent(parent, false);

            float width = settings.ropeWidth;

            _byChain = new ChainView[layout.Chains.Count];
            for (int c = 0; c < layout.Chains.Count; c++)
            {
                var chain = layout.Chains[c];
                if (!IsDrawnHere(knot, c, chain)) continue;

                bool primary = IsPrimaryColored(knot, chain.StrandId);
                var chainRoot = c == 0 ? root : new GameObject($"Strand{chain.StrandId}_{c}").transform;
                if (c != 0) chainRoot.SetParent(root, false);

                // Неподвижную петлю двумя ветвями уже выкладывает KnotLayout: её цепочка рисуется как обычно.
                var strand = knot.FindStrand(chain.StrandId);
                if (strand != null && LeadForms.Changes(strand.id, knot.steps))
                {
                    var formedView = new ChainView
                    {
                        Chain = chain,
                        BightHalfGap = strand.bightHalfGap,
                        Formed = new FormedChainView(chainRoot, chain, knot, material, settings, primary)
                    };
                    _byChain[c] = formedView;
                    _chains.Add(formedView);
                    continue;
                }

                if (strand != null && strand.IsMovingBight)
                {
                    var bightView = CreateBightChain(chainRoot, chain, strand.bightHalfGap, material, settings, primary);
                    int firstPart = chain.Parts[0].StepIndex;
                    if (strand.IsMiddleBight && firstPart == MiddleOfRope.FirstStepOf(knot.steps, strand.id))
                    {
                        bightView.MiddleBight = strand;
                        bightView.MiddleBaseDistance = MiddleOfRope.BaseDistance(strand, knot.Trace(firstPart));
                    }
                    _byChain[c] = bightView;
                    _chains.Add(bightView);
                    continue;
                }

                var view = new ChainView
                {
                    Chain = chain,
                    Outline = LineFactory.Create(chainRoot, "Outline", material, width * settings.outlineScale,
                        settings.outlineColor, KnotSorting.OutlineOrder),
                    Parts = new LineRenderer[chain.Parts.Count]
                };
                for (int k = 0; k < chain.Parts.Count; k++)
                {
                    int step = chain.Parts[k].StepIndex;
                    string name = step == KnotCrossing.StandingPart ? "StandingPart" : $"Step{step + 1}";
                    view.Parts[k] = LineFactory.Create(chainRoot, name, material, width, PartColor(settings, primary, step),
                        KnotSorting.RopeOrder);
                    if (!IsMiddleSource(knot, step)) continue;

                    // Окно забирает изгиб на середине: линия шага рвётся на две половины.
                    view.PartsAfterHole = view.PartsAfterHole ?? new LineRenderer[chain.Parts.Count];
                    view.PartsAfterHole[k] = LineFactory.Create(chainRoot, $"{name}_AfterWindow", material, width,
                        PartColor(settings, primary, step), KnotSorting.RopeOrder);
                    view.HoleOutline = view.HoleOutline ?? LineFactory.Create(chainRoot, "Outline_AfterWindow", material,
                        width * settings.outlineScale, settings.outlineColor, KnotSorting.OutlineOrder);
                }
                _byChain[c] = view;
                _chains.Add(view);
            }

            // Где верёвка проходит ПОД опорой, рисовать поверх нечего: опора и так лежит выше всей верёвки
            // (KnotSorting.AnchorPassOrder). Перехлёсты на цепочках, которые рисуют другие, — тоже не здесь.
            _crossings = layout.DrawableCrossings(knot, settings.crossingHalfLength, width);
            int count = _crossings.Count;
            _crossingShadows = new LineRenderer[count];
            _crossingTops = new LineRenderer[count];
            _bightShadows = new BightLineView[count];
            _bightTops = new BightLineView[count];
            _secondEarShadows = new BightLineView[count];
            _secondEarTops = new BightLineView[count];
            for (int i = 0; i < count; i++)
            {
                var upperView = _byChain[_crossings[i].UpperChain];
                if (upperView == null) continue;
                // У каждого перехлёста своя пара слоёв: тень, над ней верхний участок.
                int order = KnotSorting.CrossingShadowOrder(i);
                // Верхний участок того же цвета, что и шаг, к которому он относится.
                bool primary = IsPrimaryColored(knot, _crossings[i].UpperStrandId);
                Color color = PartColor(settings, primary, _crossings[i].UpperStep);
                bool onEars = upperView.Formed != null && upperView.Formed.IsEarsAt(_crossings[i].UpperStep);
                if (onEars || upperView.IsDoubleAt(_crossings[i].UpperStep))
                {
                    _bightShadows[i] = new BightLineView(root, $"Crossing{i + 1}_Shadow", material, width * settings.shadowScale,
                        upperView.BightHalfGap, settings.shadowColor, order, flatEnds: true);
                    _bightTops[i] = new BightLineView(root, $"Crossing{i + 1}_Top", material, width,
                        upperView.BightHalfGap, color, KnotSorting.CrossingTopOrder(i));
                    if (onEars && UpperEar(_crossings[i]) == BightEar.None)
                    {
                        _secondEarShadows[i] = new BightLineView(root, $"Crossing{i + 1}_Shadow2", material,
                            width * settings.shadowScale, upperView.BightHalfGap, settings.shadowColor, order, flatEnds: true);
                        _secondEarTops[i] = new BightLineView(root, $"Crossing{i + 1}_Top2", material, width,
                            upperView.BightHalfGap, color, KnotSorting.CrossingTopOrder(i));
                    }
                    continue;
                }

                _crossingShadows[i] = CreateShadow(root, $"Crossing{i + 1}_Shadow", material, settings, order);
                _crossingTops[i] = LineFactory.Create(root, $"Crossing{i + 1}_Top", material,
                    width, color, KnotSorting.CrossingTopOrder(i));
            }
        }

        /// <summary>Какое ухо сверху в перехлёсте: None — сверху ведомый участок ушами, то есть оба.</summary>
        private static BightEar UpperEar(KnotLayout.CrossingDraw draw)
        {
            return draw.Crossing.isOver ? BightEar.None : draw.Crossing.otherEar;
        }

        /// <summary>Цепочка ведомой петли: коренная часть и шаги двойной линией, каждый участок своим цветом.</summary>
        private static ChainView CreateBightChain(Transform parent, KnotLayout.Chain chain, float halfGap, Material material,
            KnotVisualSettings settings, bool primary)
        {
            float width = settings.ropeWidth;
            var view = new ChainView
            {
                Chain = chain,
                BightHalfGap = halfGap,
                BightOutlines = new BightLineView[chain.Parts.Count],
                BightParts = new BightLineView[chain.Parts.Count]
            };
            for (int k = 0; k < chain.Parts.Count; k++)
            {
                int step = chain.Parts[k].StepIndex;
                string name = step == KnotCrossing.StandingPart ? "StandingPart" : $"Step{step + 1}";
                view.BightOutlines[k] = new BightLineView(parent, $"{name}_Outline", material, width * settings.outlineScale,
                    halfGap, settings.outlineColor, KnotSorting.OutlineOrder);
                view.BightParts[k] = new BightLineView(parent, name, material, width, halfGap,
                    PartColor(settings, primary, step), KnotSorting.RopeOrder);
            }
            return view;
        }

        private void RenderBightChain(ChainView view, KnotProgress progress)
        {
            for (int k = 0; k < view.BightParts.Length; k++)
            {
                var part = view.Chain.Parts[k];
                float to = Mathf.Min(part.End, view.Drawn);
                // Вершина изгиба — на участке, где сейчас кончается уложенное.
                bool hasApex = view.Drawn <= part.End;
                if (k == 0 && view.MiddleBight != null)
                {
                    RenderMiddleBightStart(view, progress, to, hasApex);
                    continue;
                }
                view.BightOutlines[k].Render(view.Chain.Rope, part.Start, to, hasApex);
                view.BightParts[k].Render(view.Chain.Rope, part.Start, to, hasApex);
            }
        }

        /// <summary>Первый участок изгиба на середине: от основания до вершины, а до начала его шага — ничего.</summary>
        private void RenderMiddleBightStart(ChainView view, KnotProgress progress, float to, bool hasApex)
        {
            if (!MiddleOfRope.HasBegun(_steps, view.MiddleBight, progress.CurrentStep, progress.Completed))
            {
                view.BightOutlines[0].Hide();
                view.BightParts[0].Hide();
                return;
            }

            MiddleOfRope.Centerline(view.Chain.Rope, view.Chain.Parts[0].Start, view.MiddleBaseDistance, to, _buffer);
            if (_buffer.Count < 2)
            {
                view.BightOutlines[0].Hide();
                view.BightParts[0].Hide();
                return;
            }
            var centerline = new Polyline(_buffer);
            view.BightOutlines[0].Render(centerline, 0f, centerline.Length, hasApex);
            view.BightParts[0].Render(centerline, 0f, centerline.Length, hasApex);
        }

        /// <summary>Обычная цепочка; если изгиб на середине забрал окно из её шага, линия рвётся на две половины.</summary>
        private void RenderPlainChain(ChainView view, KnotProgress progress)
        {
            // Цепочка после обмотки начинается её первым шагом; если он начат стыком от следа, начало не рисуется.
            float chainFrom = progress.JoinFrom(view.Chain.Parts[0].StepIndex);
            float holeFrom = float.MaxValue;
            float holeTo = float.MaxValue;
            for (int k = 0; k < view.Parts.Length; k++)
            {
                var part = view.Chain.Parts[k];
                float from = part.Start + progress.JoinFrom(part.StepIndex);
                float to = Mathf.Min(part.End, view.Drawn);
                var after = view.PartsAfterHole?[k];
                if (after != null && part.StepIndex >= 0 &&
                    MiddleOfRope.TryTakenRange(_strands, _steps, part.StepIndex, progress.CurrentStep, progress.Completed,
                        out float takenFrom, out float takenTo))
                {
                    holeFrom = part.Start + takenFrom;
                    holeTo = part.Start + takenTo;
                    SetRange(view.Parts[k], view.Chain.Rope, from, Mathf.Min(to, holeFrom));
                    SetRange(after, view.Chain.Rope, holeTo, to);
                    continue;
                }

                if (after != null) after.enabled = false;
                SetRange(view.Parts[k], view.Chain.Rope, from, to);
            }

            view.HoleFrom = holeFrom;
            view.HoleTo = holeTo;
            SetRange(view.Outline, view.Chain.Rope, chainFrom, Mathf.Min(view.Drawn, holeFrom));
            if (view.HoleOutline != null) SetRange(view.HoleOutline, view.Chain.Rope, holeTo, view.Drawn);
        }

        /// <summary>Шаг, из которого изгиб на середине берёт окно.</summary>
        private static bool IsMiddleSource(KnotDefinition knot, int stepIndex)
        {
            foreach (var strand in knot.strands)
            {
                if (strand.IsMiddleBight && strand.middleOf.stepIndex == stepIndex) return true;
            }
            return false;
        }

        /// <summary>Цвет главной пряди: у неё самой и у второй коренной той же верёвки (к ней тянется слабина).</summary>
        private static bool IsPrimaryColored(KnotDefinition knot, string strandId)
        {
            return (knot.PrimaryStrand != null && strandId == knot.PrimaryStrand.id) ||
                   MiddleOfRope.IsSlackTarget(knot.strands, strandId);
        }

        /// <summary>Сколько перехлёстов рисуется поверх верёвки.</summary>
        public int CrossingCount => _crossings.Count;

        /// <summary>Верхний участок i-го перехлёста лежит на главной цепочке (главная прядь от коренной части).</summary>
        public bool CrossingOnMainRope(int index) => _crossings[index].UpperChain == 0;

        /// <summary>Где вдоль своей цепочки лежит верхний участок i-го перехлёста.</summary>
        public float CrossingUpperDistance(int index) => _crossings[index].UpperDistance;

        /// <summary>Половина длины верхнего участка i-го перехлёста.</summary>
        public float CrossingHalfLength(int index) => _crossings[index].HalfLength;

        public void Render(KnotProgress progress)
        {
            foreach (var view in _chains)
            {
                view.Drawn = DrawnLength(view.Chain, progress);
            }

            for (int c = 0; c < _chains.Count; c++)
            {
                var view = _chains[c];
                if (view.Formed != null)
                {
                    view.Formed.Render(progress, view.Drawn);
                    continue;
                }

                if (view.IsBight)
                {
                    RenderBightChain(view, progress);
                    continue;
                }

                RenderPlainChain(view, progress);
            }

            float maxShadowHalf = _settings.ropeWidth * _settings.shadowLengthInWidths * 0.5f;
            for (int i = 0; i < _crossings.Count; i++)
            {
                var upperView = _byChain[_crossings[i].UpperChain];
                if (upperView == null) continue;

                var crossing = _crossings[i];
                float half = crossing.HalfLength;
                var movingView = _byChain[crossing.MovingChain];
                float movingDrawn = movingView != null ? movingView.Drawn : 0f;
                // Пока ведущийся конец не дошёл до пересечения, перехлёста ещё нет.
                bool doubleTop = _bightTops[i] != null;
                if (movingDrawn < crossing.MovingDistance - half)
                {
                    if (doubleTop)
                    {
                        _bightTops[i].Hide();
                        _bightShadows[i].Hide();
                        _secondEarTops[i]?.Hide();
                        _secondEarShadows[i]?.Hide();
                        continue;
                    }
                    _crossingTops[i].enabled = false;
                    _crossingShadows[i].enabled = false;
                    continue;
                }

                float center = crossing.UpperDistance;
                var rope = upperView.Chain.Rope;
                // Тень только в зоне самого пересечения, иначе она темнит фон вокруг верхнего участка.
                float shadowHalf = Mathf.Min(maxShadowHalf, half);
                if (upperView.Formed != null && upperView.Formed.IsEarsAt(crossing.UpperStep))
                {
                    var ear = UpperEar(crossing);
                    upperView.Formed.RenderEarTop(_bightTops[i], _bightShadows[i], crossing.UpperStep,
                        ear == BightEar.None ? BightEar.Left : ear, center, half, shadowHalf);
                    if (_secondEarTops[i] != null)
                    {
                        upperView.Formed.RenderEarTop(_secondEarTops[i], _secondEarShadows[i], crossing.UpperStep,
                            BightEar.Right, center, half, shadowHalf);
                    }
                    continue;
                }

                if (doubleTop)
                {
                    _bightTops[i].Render(rope, center - half, Mathf.Min(center + half, upperView.Drawn), showCap: false);
                    _bightShadows[i].Render(rope, center - shadowHalf, Mathf.Min(center + shadowHalf, upperView.Drawn), showCap: false);
                    continue;
                }

                float topFrom = center - half;
                float topTo = Mathf.Min(center + half, upperView.Drawn);
                float shadowFrom = center - shadowHalf;
                float shadowTo = Mathf.Min(center + shadowHalf, upperView.Drawn);
                upperView.ClipToHole(center, ref topFrom, ref topTo);
                upperView.ClipToHole(center, ref shadowFrom, ref shadowTo);
                SetRange(_crossingTops[i], rope, topFrom, topTo);
                SetRange(_crossingShadows[i], rope, shadowFrom, shadowTo);
            }
        }

        /// <summary>
        /// Тень под верхним участком перехлёста. Торцы плоские: тень короче верхнего участка,
        /// и круглые торцы торчали бы по бокам верёвки скобками.
        /// </summary>
        public static LineRenderer CreateShadow(Transform parent, string name, Material material, KnotVisualSettings settings,
            int sortingOrder)
        {
            var shadow = LineFactory.Create(parent, name, material, settings.ropeWidth * settings.shadowScale,
                settings.shadowColor, sortingOrder);
            shadow.numCapVertices = 0;
            return shadow;
        }

        /// <summary>
        /// Цепочку рисует этот вид, кроме коренной части второй пряди, которая начинается с повтора пути:
        /// её вместе с дорожкой рисует <see cref="FollowStrandView"/>.
        /// </summary>
        private static bool IsDrawnHere(KnotDefinition knot, int index, KnotLayout.Chain chain)
        {
            if (index == 0 || chain.HasSteps) return true;
            if (knot.PrimaryStrand != null && chain.StrandId == knot.PrimaryStrand.id) return true;
            var first = knot.steps.Find(s => s.strandId == chain.StrandId);
            return !(first is FollowStep);
        }

        internal static Color PartColor(KnotVisualSettings settings, bool primary, int stepIndex)
        {
            return stepIndex == KnotCrossing.StandingPart && !primary
                ? settings.secondStandingColor
                : settings.SegmentColor(stepIndex);
        }

        /// <summary>Докуда уложена цепочка: участки идут по порядку, первый неуложенный её обрывает.</summary>
        private static float DrawnLength(KnotLayout.Chain chain, KnotProgress progress)
        {
            float drawn = 0f;
            foreach (var part in chain.Parts)
            {
                float laid = progress.Laid(part.StepIndex);
                if (laid >= part.Length)
                {
                    drawn = part.End;
                    continue;
                }
                return laid > 0f ? part.Start + laid : drawn;
            }
            return drawn;
        }

        private void SetRange(LineRenderer line, Polyline rope, float from, float to)
        {
            from = Mathf.Max(0f, from);
            to = Mathf.Min(rope.Length, to);
            if (to - from <= 0.01f)
            {
                line.enabled = false;
                return;
            }

            rope.CopyRange(from, to, _buffer);
            LineFactory.SetPoints(line, _buffer, ref _positions);
            line.enabled = true;
        }
    }

    /// <summary>
    /// Общие настройки LineRenderer для верёвки, направляющей и прочих линий.
    /// </summary>
    public static class LineFactory
    {
        public static LineRenderer Create(Transform parent, string name, Material material, float width, Color color, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            line.numCornerVertices = 4;
            line.numCapVertices = 4;
            line.sortingOrder = sortingOrder;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 0;
            return line;
        }

        public static void SetColor(LineRenderer line, Color color)
        {
            line.startColor = line.endColor = color;
        }

        /// <param name="buffer">Переиспользуемый массив, при нехватке места увеличивается.</param>
        public static void SetPoints(LineRenderer line, List<Vector2> points, ref Vector3[] buffer)
        {
            if (buffer.Length < points.Count)
            {
                buffer = new Vector3[Mathf.NextPowerOfTwo(points.Count)];
            }

            for (int i = 0; i < points.Count; i++)
            {
                buffer[i] = points[i];
            }

            line.positionCount = points.Count;
            line.SetPositions(buffer);
        }
    }
}
