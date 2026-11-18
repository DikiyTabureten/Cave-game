using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Посегментная сборка узла для рецептов. Пряди и шаги добавляются по порядку; каждый шаг ложится от того места,
    /// где сейчас кончик его пряди (после любого предыдущего шага — хода, повтора пути, обмотки).
    /// Ход по точкам задаётся контрольными точками: шаги одной пряди, идущие без её обмотки или повтора пути
    /// между ними (шаги других прядей не мешают), — один сплайн Catmull-Rom, вместе с коренной частью, если
    /// с них прядь начинается. Перехлёсты ищутся для каждого хода по точкам со всеми уже уложенными ходами
    /// по точкам всех прядей, коренными частями и опорами-отрезками.
    /// </summary>
    public sealed class KnotPlan
    {
        public sealed class Result
        {
            public List<Strand> Strands;
            public List<KnotStep> Steps;
            public List<KnotCrossing> Crossings;

            /// <summary>Записывает пряди, шаги и перехлёсты в узел.</summary>
            public void ApplyTo(KnotDefinition knot)
            {
                knot.strands = Strands;
                knot.steps = Steps;
                knot.crossings = Crossings;
            }
        }

        private sealed class StrandEntry
        {
            public Strand Strand;
            public IReadOnlyList<Vector2> StandingControls;
        }

        private sealed class StepEntry
        {
            public KnotStep Step;
            public IReadOnlyList<Vector2> Controls;
            public IReadOnlyList<bool> Layers;
            public Vector2? End;
            public List<Vector2> Segment;
        }

        private readonly float _spacing;
        private readonly IReadOnlyList<AnchorDefinition> _anchors;
        private readonly List<StrandEntry> _strands = new List<StrandEntry>();
        private readonly List<StepEntry> _steps = new List<StepEntry>();

        /// <param name="spacing">Максимальное расстояние между точками путей.</param>
        /// <param name="anchors">Опоры узла: пересечения с опорами-отрезками входят в слои шагов.</param>
        public KnotPlan(float spacing, IReadOnlyList<AnchorDefinition> anchors = null)
        {
            _spacing = spacing;
            _anchors = anchors ?? Array.Empty<AnchorDefinition>();
        }

        /// <param name="standingControls">
        /// Контрольные точки коренной части. null — берётся готовое <see cref="Strand.startPath"/>.
        /// </param>
        public KnotPlan AddStrand(Strand strand, IReadOnlyList<Vector2> standingControls = null)
        {
            _strands.Add(new StrandEntry { Strand = strand, StandingControls = standingControls });
            return this;
        }

        /// <param name="controls">Контрольные точки без начальной: шаг начинается там, где сейчас кончик пряди.</param>
        /// <param name="layers">
        /// Слои пересечений шага по порядку вдоль него (true — НАД). Если слои заданы хоть у одного шага,
        /// они нужны у каждого шага с пересечениями; если ни у одного — слои чередуются автоматически.
        /// </param>
        public KnotPlan Trace(TraceStep step, IReadOnlyList<Vector2> controls, IReadOnlyList<bool> layers = null)
        {
            _steps.Add(new StepEntry { Step = step, Controls = controls, Layers = layers });
            return this;
        }

        /// <param name="end">
        /// Где кончик окажется после обмотки, если у неё нет пунктира: отсюда начнётся следующий шаг пряди.
        /// С пунктиром — его последняя точка.
        /// </param>
        public KnotPlan Wrap(WrapStep step, Vector2? end = null)
        {
            _steps.Add(new StepEntry { Step = step, End = end });
            return this;
        }

        /// <summary>Повтор пути: кончик пряди окажется в конце дорожки рядом с опорной линией.</summary>
        public KnotPlan Follow(FollowStep step)
        {
            _steps.Add(new StepEntry { Step = step });
            return this;
        }

        /// <summary>Шаг без своей линии (например, петля): кончик пряди остаётся на месте.</summary>
        public KnotPlan Add(KnotStep step)
        {
            if (step is TraceStep) throw new ArgumentException("Ход по точкам добавляется через Trace.", nameof(step));
            _steps.Add(new StepEntry { Step = step });
            return this;
        }

        public Result Build()
        {
            foreach (var entry in _steps)
            {
                if (FindStrand(entry.Step.strandId) == null)
                {
                    throw new InvalidOperationException($"Шаг пряди «{entry.Step.strandId}»: такой пряди нет.");
                }
            }

            // Коренные части. Если прядь начинается с хода по точкам, коренная часть и этот ход — один сплайн.
            foreach (var strand in _strands)
            {
                if (strand.StandingControls == null) continue;
                int first = _steps.FindIndex(s => s.Step.strandId == strand.Strand.id);
                if (first >= 0 && _steps[first].Step is TraceStep)
                {
                    SampleRun(first, strand.StandingControls, null, out var standing);
                    strand.Strand.startPath = standing;
                }
                else
                {
                    strand.Strand.startPath = CatmullRom.Sample(strand.StandingControls, _spacing, out _);
                }
            }

            var strands = _strands.ConvertAll(s => s.Strand);
            var allSteps = _steps.ConvertAll(s => s.Step);
            var state = new RopeState(strands);
            for (int i = 0; i < _steps.Count; i++)
            {
                var entry = _steps[i];
                string id = entry.Step.strandId;
                Vector2 tip = state.EndOf(id);
                switch (entry.Step)
                {
                    case TraceStep lead when lead.leadTip:
                        // Кончик ведут от того места, где он лежит; уши и их вершина остаются на месте.
                        SampleRun(i, new[] { LeadForms.TipStart(allSteps, i) }, null, out _);
                        continue;
                    case TraceStep _:
                        if (entry.Segment == null) SampleRun(i, new[] { tip }, PreviousPoint(state, id), out _);
                        break;
                    case WrapStep wrap:
                        entry.Segment = wrap.guidePoints != null && wrap.guidePoints.Count >= 2
                            ? new List<Vector2>(wrap.guidePoints)
                            : entry.End.HasValue ? new List<Vector2> { tip, entry.End.Value } : new List<Vector2> { tip };
                        break;
                    case FollowStep follow:
                        entry.Segment = KnotGeometry.FollowLane(follow, state);
                        break;
                    default:
                        entry.Segment = new List<Vector2> { tip };
                        break;
                }
                state.Append(id, entry.Segment);
            }

            var steps = _steps.ConvertAll(s => s.Step);
            var segments = _steps.ConvertAll(s => s.Step is TraceStep ? s.Segment : null);
            bool explicitLayers = _steps.Exists(s => s.Layers != null);
            var layers = explicitLayers ? _steps.ConvertAll(s => s.Layers) : null;

            return new Result
            {
                Strands = strands,
                Steps = steps,
                Crossings = KnotCrossingFinder.Find(strands, steps, segments, _anchors, layers)
            };
        }

        private StrandEntry FindStrand(string id) => _strands.Find(s => s.Strand.id == id);

        /// <summary>Предпоследняя точка уложенного пряди: по ней сплайн продолжает направление, а не ломается.</summary>
        private static Vector2? PreviousPoint(RopeState state, string strandId)
        {
            var worked = state.Worked(strandId);
            var line = worked.Count > 0 ? worked : state.StartPath(strandId);
            return line.Count >= 2 ? line[line.Count - 2] : (Vector2?)null;
        }

        /// <summary>
        /// Сэмплирует ход по точкам, начиная с шага <paramref name="first"/>, и следующие шаги той же пряди,
        /// пока между ними нет её обмотки или повтора пути. <paramref name="head"/> — коренная часть
        /// (её контрольные точки) или текущий кончик; <paramref name="previous"/> — точка перед ним для направления.
        /// </summary>
        private void SampleRun(int first, IReadOnlyList<Vector2> head, Vector2? previous, out List<Vector2> headSamples)
        {
            string strandId = _steps[first].Step.strandId;
            var run = new List<int>();
            for (int i = first; i < _steps.Count; i++)
            {
                if (_steps[i].Step.strandId != strandId) continue;
                if (!(_steps[i].Step is TraceStep trace)) break;
                // Ведение кончика — свой сплайн: и с предыдущими шагами, и со следующими он не связан.
                if (trace.leadTip && i != first) break;
                run.Add(i);
                if (trace.leadTip) break;
            }

            var controls = new List<Vector2>();
            if (previous.HasValue && (previous.Value - head[0]).sqrMagnitude > 1e-10f) controls.Add(previous.Value);
            int lead = controls.Count;
            controls.AddRange(head);
            var boundaries = new List<int> { controls.Count - 1 };
            foreach (int i in run)
            {
                controls.AddRange(_steps[i].Controls);
                boundaries.Add(controls.Count - 1);
            }

            var samples = CatmullRom.Sample(controls, _spacing, out var indices);
            int headStart = indices[lead];
            headSamples = samples.GetRange(headStart, indices[boundaries[0]] - headStart + 1);
            for (int k = 0; k < run.Count; k++)
            {
                int from = indices[boundaries[k]];
                int to = indices[boundaries[k + 1]];
                var points = samples.GetRange(from, to - from + 1);
                _steps[run[k]].Segment = points;
                ((TraceStep)_steps[run[k]].Step).points = points;
            }
        }
    }
}
