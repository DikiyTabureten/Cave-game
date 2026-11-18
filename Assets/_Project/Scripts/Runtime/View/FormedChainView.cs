using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Цепочка пряди, у которой меняется способ ведения (<see cref="LeadForms"/>): каждый участок рисуется по-своему —
    /// до смены одиночной линией, после неё двойной. Свободный хвост лежит у точки смены.
    /// </summary>
    public sealed class FormedChainView
    {
        private sealed class Part
        {
            public KnotLayout.ChainPart Range;
            public LeadForm Form;
            public LineRenderer Outline;
            public LineRenderer Line;
            public BightLineView BightOutline;
            public BightLineView Bight;
            public LineRenderer TailOutline;
            public LineRenderer Tail;
        }

        private readonly KnotLayout.Chain _chain;
        private readonly List<Part> _parts = new List<Part>();
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];

        public FormedChainView(Transform parent, KnotLayout.Chain chain, KnotDefinition knot, Material material,
            KnotVisualSettings settings, bool primary)
        {
            _chain = chain;
            var strand = knot.FindStrand(chain.StrandId);
            float width = settings.ropeWidth;
            float outlineWidth = width * settings.outlineScale;

            foreach (var range in chain.Parts)
            {
                int step = range.StepIndex;
                string name = step == KnotCrossing.StandingPart ? "StandingPart" : $"Step{step + 1}";
                Color color = KnotRopeView.PartColor(settings, primary, step);
                var part = new Part
                {
                    Range = range,
                    Form = step >= 0 ? LeadForms.At(knot.strands, knot.steps, step) : LeadForms.Start(strand)
                };

                if (part.Form == LeadForm.Bight)
                {
                    part.BightOutline = new BightLineView(parent, $"{name}_Outline", material, outlineWidth,
                        strand.bightHalfGap, settings.outlineColor, KnotSorting.OutlineOrder);
                    part.Bight = new BightLineView(parent, name, material, width, strand.bightHalfGap, color,
                        KnotSorting.RopeOrder);
                }
                else
                {
                    var root = Holder(parent, name);
                    part.Outline = LineFactory.Create(root, "Outline", material, outlineWidth, settings.outlineColor,
                        KnotSorting.OutlineOrder);
                    part.Line = LineFactory.Create(root, "Line", material, width, color, KnotSorting.RopeOrder);
                }

                if (step >= 0 && knot.steps[step] is TraceStep trace && trace.asBight)
                {
                    var root = Holder(parent, $"{name}_Tail");
                    part.TailOutline = LineFactory.Create(root, "Outline", material, outlineWidth, settings.outlineColor,
                        KnotSorting.OutlineOrder);
                    part.Tail = LineFactory.Create(root, "Line", material, width, color, KnotSorting.RopeOrder);
                    _buffer.Clear();
                    _buffer.Add(trace.points[0]);
                    _buffer.Add(trace.PinnedTipPoint());
                    LineFactory.SetPoints(part.TailOutline, _buffer, ref _positions);
                    LineFactory.SetPoints(part.Tail, _buffer, ref _positions);
                }
                _parts.Add(part);
            }
        }

        /// <summary>Двойная ли линия на участке шага: верхний участок перехлёста рисуется так же.</summary>
        public bool IsDoubleAt(int stepIndex)
        {
            var part = _parts.Find(p => p.Range.StepIndex == stepIndex);
            return part != null && part.Form == LeadForm.Bight;
        }

        /// <param name="drawn">Докуда цепочка уложена.</param>
        public void Render(KnotProgress progress, float drawn)
        {
            foreach (var part in _parts)
            {
                float to = Mathf.Min(part.Range.End, drawn);
                if (part.Bight != null)
                {
                    // Вершина изгиба — на участке, где сейчас кончается уложенное.
                    bool hasApex = drawn <= part.Range.End;
                    part.BightOutline.Render(_chain.Rope, part.Range.Start, to, hasApex);
                    part.Bight.Render(_chain.Rope, part.Range.Start, to, hasApex);
                }
                else
                {
                    float from = part.Range.Start + progress.JoinFrom(part.Range.StepIndex);
                    SetRange(part.Outline, from, to);
                    SetRange(part.Line, from, to);
                }

                if (part.Tail == null) continue;
                bool switched = progress.Completed || progress.CurrentStep >= part.Range.StepIndex;
                part.TailOutline.enabled = part.Tail.enabled = switched;
            }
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
