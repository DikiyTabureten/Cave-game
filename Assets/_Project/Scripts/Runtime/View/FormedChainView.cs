using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Цепочка пряди, у которой меняется способ ведения (<see cref="LeadForms"/>): каждый участок рисуется по-своему —
    /// одиночной линией, двойной или двумя ушами. Зафиксированный кончик лежит у точки смены.
    /// </summary>
    public sealed class FormedChainView
    {
        private sealed class Ear
        {
            public Polyline Centerline;
            public BightLineView Outline;
            public BightLineView Line;
        }

        private sealed class Part
        {
            public KnotLayout.ChainPart Range;
            public LeadForm Form;
            // Следующий шаг, который ведёт ту же вершину: когда он начат, вершины здесь уже нет.
            public int NextHeadStep = -1;
            public LineRenderer Outline;
            public LineRenderer Line;
            public BightLineView BightOutline;
            public BightLineView Bight;
            public Ear EarLeft;
            public Ear EarRight;
            // Свободный хвост после смены «конец → петля».
            public LineRenderer TailOutline;
            public LineRenderer Tail;
            // Кончик изгиба после изгиба изгиба.
            public Polyline TipStub;
            public BightLineView TipOutline;
            public BightLineView Tip;
            public int TipStep = -1;
        }

        private readonly KnotLayout.Chain _chain;
        private readonly List<Part> _parts = new List<Part>();
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];
        private float _drawn;

        public FormedChainView(Transform parent, KnotLayout.Chain chain, KnotDefinition knot, Material material,
            KnotVisualSettings settings, bool primary)
        {
            _chain = chain;
            var strand = knot.FindStrand(chain.StrandId);
            float width = settings.ropeWidth;
            float outlineWidth = width * settings.outlineScale;
            float halfGap = strand.bightHalfGap;

            foreach (var range in chain.Parts)
            {
                int step = range.StepIndex;
                string name = step == KnotCrossing.StandingPart ? "StandingPart" : $"Step{step + 1}";
                Color color = KnotRopeView.PartColor(settings, primary, step);
                var part = new Part
                {
                    Range = range,
                    Form = step >= 0 ? LeadForms.At(knot.strands, knot.steps, step) : LeadForms.Start(strand),
                    NextHeadStep = step >= 0 ? LeadForms.NextHeadStep(knot.steps, step) : FirstHeadStep(knot, chain.StrandId)
                };

                switch (part.Form)
                {
                    case LeadForm.End:
                    case LeadForm.Tail:
                        var root = Holder(parent, name);
                        part.Outline = LineFactory.Create(root, "Outline", material, outlineWidth, settings.outlineColor,
                            KnotSorting.OutlineOrder);
                        part.Line = LineFactory.Create(root, "Line", material, width, color, KnotSorting.RopeOrder);
                        break;
                    case LeadForm.Ears:
                        float offset = LeadForms.EarOffsetAt(knot.strands, knot.steps, step);
                        part.EarLeft = CreateEar(parent, $"{name}_EarLeft", range, offset, material, settings, halfGap, color);
                        part.EarRight = CreateEar(parent, $"{name}_EarRight", range, -offset, material, settings, halfGap, color);
                        break;
                    default:
                        part.BightOutline = new BightLineView(parent, $"{name}_Outline", material, outlineWidth, halfGap,
                            settings.outlineColor, KnotSorting.OutlineOrder);
                        part.Bight = new BightLineView(parent, name, material, width, halfGap, color, KnotSorting.RopeOrder);
                        break;
                }

                if (step >= 0 && knot.steps[step] is TraceStep trace && trace.asBight)
                {
                    if (part.Form == LeadForm.Ears) CreateTipStub(part, parent, name, trace, knot, material, settings, halfGap, color);
                    else if (!LeadForms.HasLedTip(knot.steps, trace.strandId))
                    {
                        CreateTail(part, parent, name, trace, material, settings, color, halfGap);
                    }
                }
                _parts.Add(part);
            }
        }

        private static int FirstHeadStep(KnotDefinition knot, string strandId)
        {
            return knot.steps.FindIndex(s => s.strandId == strandId && s is TraceStep trace && !trace.leadTip);
        }

        private Ear CreateEar(Transform parent, string name, KnotLayout.ChainPart range, float offset, Material material,
            KnotVisualSettings settings, float halfGap, Color color)
        {
            var centerline = new List<Vector2>();
            _chain.Rope.CopyRange(range.Start, range.End, centerline);
            return new Ear
            {
                Centerline = new Polyline(FollowGeometry.Offset(centerline, offset)),
                Outline = new BightLineView(parent, $"{name}_Outline", material, settings.ropeWidth * settings.outlineScale,
                    halfGap, settings.outlineColor, KnotSorting.OutlineOrder),
                Line = new BightLineView(parent, name, material, settings.ropeWidth, halfGap, color, KnotSorting.RopeOrder)
            };
        }

        private void CreateTail(Part part, Transform parent, string name, TraceStep trace, Material material,
            KnotVisualSettings settings, Color color, float halfGap)
        {
            var root = Holder(parent, $"{name}_Tail");
            part.TailOutline = LineFactory.Create(root, "Outline", material, settings.ropeWidth * settings.outlineScale,
                settings.outlineColor, KnotSorting.OutlineOrder);
            part.Tail = LineFactory.Create(root, "Line", material, settings.ropeWidth, color, KnotSorting.RopeOrder);
            var line = LeadForms.TailLine(trace, halfGap);
            LineFactory.SetPoints(part.TailOutline, line, ref _positions);
            LineFactory.SetPoints(part.Tail, line, ref _positions);
        }

        private static void CreateTipStub(Part part, Transform parent, string name, TraceStep trace, KnotDefinition knot,
            Material material, KnotVisualSettings settings, float halfGap, Color color)
        {
            part.TipStub = new Polyline(new[] { trace.points[0], trace.PinnedTipPoint() });
            part.TipOutline = new BightLineView(parent, $"{name}_Tail_Outline", material,
                settings.ropeWidth * settings.outlineScale, halfGap, settings.outlineColor, KnotSorting.OutlineOrder);
            part.Tip = new BightLineView(parent, $"{name}_Tail", material, settings.ropeWidth, halfGap, color, KnotSorting.RopeOrder);
            part.TipStep = knot.steps.FindIndex(s => s.strandId == trace.strandId && s is TraceStep t && t.leadTip);
        }

        /// <summary>Двойная ли линия на участке шага: верхний участок перехлёста рисуется так же.</summary>
        public bool IsDoubleAt(int stepIndex)
        {
            var part = _parts.Find(p => p.Range.StepIndex == stepIndex);
            return part != null && (part.Form == LeadForm.Bight || part.Form == LeadForm.Tip);
        }

        /// <summary>Лежит ли участок шага двумя ушами: верхний участок перехлёста рисуется на ухе.</summary>
        public bool IsEarsAt(int stepIndex)
        {
            var part = _parts.Find(p => p.Range.StepIndex == stepIndex);
            return part != null && part.Form == LeadForm.Ears;
        }

        /// <summary>Рисует верхний участок перехлёста на ухе.</summary>
        /// <param name="center">Центр верхнего участка вдоль цепочки.</param>
        public void RenderEarTop(BightLineView top, BightLineView shadow, int stepIndex, BightEar ear, float center, float half,
            float shadowHalf)
        {
            var part = _parts.Find(p => p.Range.StepIndex == stepIndex);
            var line = (ear == BightEar.Right ? part.EarRight : part.EarLeft).Centerline;
            float scale = line.Length / Mathf.Max(part.Range.Length, 1e-4f);
            float at = (center - part.Range.Start) * scale;
            float limit = (Mathf.Min(part.Range.End, _drawn) - part.Range.Start) * scale;
            top.Render(line, at - half * scale, Mathf.Min(at + half * scale, limit), showCap: false);
            shadow.Render(line, at - shadowHalf * scale, Mathf.Min(at + shadowHalf * scale, limit), showCap: false);
        }

        /// <param name="drawn">Докуда цепочка уложена.</param>
        public void Render(KnotProgress progress, float drawn)
        {
            _drawn = drawn;
            foreach (var part in _parts)
            {
                float to = Mathf.Min(part.Range.End, drawn);
                // Вершина — на участке, где кончается уложенное, пока её не повели дальше другим шагом.
                bool hasApex = drawn <= part.Range.End &&
                               (part.NextHeadStep < 0 || progress.Laid(part.NextHeadStep) <= 0f);
                if (part.Bight != null)
                {
                    part.BightOutline.Render(_chain.Rope, part.Range.Start, to, hasApex);
                    part.Bight.Render(_chain.Rope, part.Range.Start, to, hasApex);
                }
                else if (part.EarLeft != null)
                {
                    float share = part.Range.Length > 0f ? (to - part.Range.Start) / part.Range.Length : 0f;
                    RenderEar(part.EarLeft, share, hasApex);
                    RenderEar(part.EarRight, share, hasApex);
                }
                else
                {
                    float from = part.Range.Start + progress.JoinFrom(part.Range.StepIndex);
                    SetRange(part.Outline, from, to);
                    SetRange(part.Line, from, to);
                }

                bool switched = progress.Completed || progress.CurrentStep >= part.Range.StepIndex;
                if (part.Tail != null) part.TailOutline.enabled = part.Tail.enabled = switched;
                if (part.Tip != null) RenderTipStub(part, progress, switched);
            }
        }

        private static void RenderEar(Ear ear, float share, bool hasApex)
        {
            float length = ear.Centerline.Length * Mathf.Clamp01(share);
            ear.Outline.Render(ear.Centerline, 0f, length, hasApex);
            ear.Line.Render(ear.Centerline, 0f, length, hasApex);
        }

        private static void RenderTipStub(Part part, KnotProgress progress, bool switched)
        {
            if (!switched)
            {
                part.TipOutline.Hide();
                part.Tip.Hide();
                return;
            }

            // Пока кончик лежит, вершина изгиба — на его конце; когда его повели, вершина уходит с ним.
            bool hasApex = part.TipStep < 0 || progress.Laid(part.TipStep) <= 0f;
            part.TipOutline.Render(part.TipStub, 0f, part.TipStub.Length, hasApex);
            part.Tip.Render(part.TipStub, 0f, part.TipStub.Length, hasApex);
        }

        private static Transform Holder(Transform parent, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            return root;
        }

        private void SetRange(LineRenderer line, float from, float to)
        {
            if (to - from <= 0.01f)
            {
                line.enabled = false;
                return;
            }

            _chain.Rope.CopyRange(from, to, _buffer);
            LineFactory.SetPoints(line, _buffer, ref _positions);
            line.enabled = true;
        }
    }
}
