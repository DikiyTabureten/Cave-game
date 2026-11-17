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
            public float Drawn;
        }

        private readonly KnotVisualSettings _settings;
        private readonly List<ChainView> _chains = new List<ChainView>();
        // Для каждой цепочки раскладки — её представление; null — цепочку здесь не рисуют.
        private readonly ChainView[] _byChain;
        private readonly List<KnotLayout.CrossingDraw> _crossings;
        private readonly LineRenderer[] _crossingShadows;
        private readonly LineRenderer[] _crossingTops;
        private readonly List<Vector2> _buffer = new List<Vector2>();
        // Главная прядь — петля: рабочая часть рисуется двойной линией (перехлёсты пока одинарные).
        private readonly BightLineView _bight;
        private Vector3[] _positions = new Vector3[256];

        public KnotRopeView(Transform parent, KnotDefinition knot, KnotLayout layout, Material material, KnotVisualSettings settings)
        {
            _settings = settings;

            var root = new GameObject("Rope").transform;
            root.SetParent(parent, false);

            float width = settings.ropeWidth;
            // Неподвижную петлю двумя ветвями уже выкладывает KnotLayout: её цепочка рисуется как обычно.
            if (knot.PrimaryStrand != null && knot.PrimaryStrand.isBight && !knot.PrimaryStrand.fixedOnly)
            {
                _bight = new BightLineView(root, material, width, width, settings.SegmentColor(0), KnotSorting.RopeOrder);
            }

            _byChain = new ChainView[layout.Chains.Count];
            for (int c = 0; c < layout.Chains.Count; c++)
            {
                var chain = layout.Chains[c];
                if (!IsDrawnHere(knot, c, chain)) continue;

                bool primary = knot.PrimaryStrand != null && chain.StrandId == knot.PrimaryStrand.id;
                var chainRoot = c == 0 ? root : new GameObject($"Strand{chain.StrandId}_{c}").transform;
                if (c != 0) chainRoot.SetParent(root, false);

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
            for (int i = 0; i < count; i++)
            {
                if (_byChain[_crossings[i].UpperChain] == null) continue;
                // У каждого перехлёста своя пара слоёв: тень, над ней верхний участок.
                int order = KnotSorting.CrossingShadowOrder(i);
                _crossingShadows[i] = CreateShadow(root, $"Crossing{i + 1}_Shadow", material, settings, order);
                // Верхний участок того же цвета, что и шаг, к которому он относится.
                bool primary = knot.PrimaryStrand != null && _crossings[i].UpperStrandId == knot.PrimaryStrand.id;
                _crossingTops[i] = LineFactory.Create(root, $"Crossing{i + 1}_Top", material,
                    width, PartColor(settings, primary, _crossings[i].UpperStep), KnotSorting.CrossingTopOrder(i));
            }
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
                if (c == 0 && _bight != null)
                {
                    // Коренная часть — обычной линией, дальше петля из двух линий.
                    float standingEnd = view.Chain.HasStanding ? view.Chain.Parts[0].End : 0f;
                    SetRange(view.Outline, view.Chain.Rope, 0f, standingEnd);
                    for (int k = 0; k < view.Parts.Length; k++)
                    {
                        if (k == 0 && view.Chain.HasStanding) SetRange(view.Parts[k], view.Chain.Rope, 0f, standingEnd);
                        else view.Parts[k].enabled = false;
                    }
                    _bight.Render(view.Chain.Rope, standingEnd, view.Drawn);
                    continue;
                }

                // Цепочка после обмотки начинается её первым шагом; если он начат стыком от следа, начало не рисуется.
                float chainFrom = progress.JoinFrom(view.Chain.Parts[0].StepIndex);
                SetRange(view.Outline, view.Chain.Rope, chainFrom, view.Drawn);
                for (int k = 0; k < view.Parts.Length; k++)
                {
                    var part = view.Chain.Parts[k];
                    SetRange(view.Parts[k], view.Chain.Rope, part.Start + progress.JoinFrom(part.StepIndex),
                        Mathf.Min(part.End, view.Drawn));
                }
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
                if (movingDrawn < crossing.MovingDistance - half)
                {
                    _crossingTops[i].enabled = false;
                    _crossingShadows[i].enabled = false;
                    continue;
                }

                float center = crossing.UpperDistance;
                var rope = upperView.Chain.Rope;
                SetRange(_crossingTops[i], rope, center - half, Mathf.Min(center + half, upperView.Drawn));
                // Тень только в зоне самого пересечения, иначе она темнит фон вокруг верхнего участка.
                float shadowHalf = Mathf.Min(maxShadowHalf, half);
                SetRange(_crossingShadows[i], rope, center - shadowHalf, Mathf.Min(center + shadowHalf, upperView.Drawn));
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

        private static Color PartColor(KnotVisualSettings settings, bool primary, int stepIndex)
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
