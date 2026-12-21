using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Перехлёст: ведущийся конец на шаге <see cref="stepIndex"/> пересекает уже уложенный участок.
    /// </summary>
    [Serializable]
    public struct KnotCrossing
    {
        /// <summary>Значение <see cref="otherStepIndex"/>, когда уложенный участок — коренная часть.</summary>
        public const int StandingPart = -1;

        /// <summary>Значение <see cref="otherStepIndex"/>, когда верёвка пересекает опору, а не саму себя.</summary>
        public const int Anchor = -2;

        [Tooltip("Шаг, на котором ведущийся конец проходит пересечение")]
        public int stepIndex;

        [Tooltip("Расстояние вдоль пути этого шага")]
        public float distance;

        [Tooltip("true — ведущийся конец проходит НАД уложенным участком (или опорой), false — ПОД ним")]
        public bool isOver;

        [Tooltip("Шаг уложенного участка (-1 — коренная часть, -2 — опора)")]
        public int otherStepIndex;

        [Tooltip("Прядь уложенного участка. Пусто у коренной части — главная прядь (так записаны старые ассеты).")]
        public string otherStrandId;

        [Tooltip("Опора, которую пересекает верёвка (только при otherStepIndex = -2)")]
        public string anchorId;

        [Tooltip("Расстояние вдоль пути уложенного участка (для опоры не используется)")]
        public float otherDistance;

        [Tooltip("Какое ухо уложенного участка пересекается (изгиб изгиба). None — участок лежит одной линией или изгибом.")]
        public BightEar otherEar;

        public Vector2 position;

        public bool IsAnchor => otherStepIndex == Anchor;
    }

    /// <summary>
    /// Описание узла: пряди, шаги вязки и порядок слоёв в перехлёстах.
    /// Первая прядь — главная. Ход по точкам есть у любой пряди и после любого шага; перехлёсты считаются
    /// по шагам хода по точкам всех прядей, их коренным частям и опорам (индексы шагов — в общем списке шагов).
    /// </summary>
    [CreateAssetMenu(menuName = "Cave Game/Knot Definition", fileName = "Knot")]
    public class KnotDefinition : ScriptableObject
    {
        public string displayName;
        [Tooltip("Первые четыре перехлёста образуют восьмёрку в режиме «Проверь себя».")]
        public bool checkFigureEightShape;

        [Tooltip("Использовать общие подсказки шагов и в свободной вязке.")]
        public bool useTraceHints;

        [TextArea(2, 5)]
        public string description;

        [Tooltip("Пряди узла. Первая — главная, её исходное положение — коренная часть.")]
        public List<Strand> strands = new List<Strand>();

        [SerializeReference]
        public List<KnotStep> steps = new List<KnotStep>();

        [Tooltip("Перехлёсты: индексы шагов — в общем списке шагов узла")]
        public List<KnotCrossing> crossings = new List<KnotCrossing>();

        [Tooltip("Неподвижные предметы узла: опоры, карабины, обвязка. У большинства узлов их нет.")]
        public List<AnchorDefinition> anchors = new List<AnchorDefinition>();

        public bool HasAnchors => anchors != null && anchors.Count > 0;

        [Header("Управление")]
        [Tooltip("Насколько близко к концу верёвки нужно нажать, чтобы его схватить")]
        [Min(0.05f)]
        public float grabRadius = 0.6f;

        [Tooltip("Насколько далеко вперёд по пути конец может продвинуться за одно движение указателя. " +
                 "Защищает от перескока на соседний виток пути.")]
        [Min(0.05f)]
        public float maxAdvance = 0.8f;

        public Strand PrimaryStrand => strands.Count > 0 ? strands[0] : null;

        /// <summary>Коренная часть: исходное положение главной пряди.</summary>
        public IReadOnlyList<Vector2> StandingPart => PrimaryStrand.startPath;

        /// <summary>Шаги главной пряди по точкам — те, что идут в начале списка подряд.</summary>
        public List<TraceStep> TraceSteps
        {
            get
            {
                var result = new List<TraceStep>();
                string primary = PrimaryStrand?.id;
                foreach (var step in steps)
                {
                    if (!(step is TraceStep trace) || trace.strandId != primary) break;
                    result.Add(trace);
                }
                return result;
            }
        }

        /// <summary>Шаг по точкам с данным индексом.</summary>
        public TraceStep Trace(int index) => (TraceStep)steps[index];

        public Strand FindStrand(string id) => strands.Find(s => s.id == id);

        public AnchorDefinition FindAnchor(string id) => anchors?.Find(a => a.id == id);

        /// <summary>Прядь уложенного участка перехлёста; пусто — перехлёст с опорой.</summary>
        public string OtherStrandOf(KnotCrossing crossing)
        {
            if (crossing.IsAnchor) return "";
            if (crossing.otherStepIndex >= 0) return steps[crossing.otherStepIndex].strandId;
            return string.IsNullOrEmpty(crossing.otherStrandId) ? PrimaryStrand?.id ?? "" : crossing.otherStrandId;
        }

        /// <summary>Прядь, которая проходит перехлёст на шаге <see cref="KnotCrossing.stepIndex"/>.</summary>
        public string MovingStrandOf(KnotCrossing crossing) => steps[crossing.stepIndex].strandId;

        /// <summary>
        /// Проверяет согласованность данных. Пустой список — всё в порядке.
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (strands.Count == 0) errors.Add("У узла нет ни одной пряди.");

            var ids = new HashSet<string>();
            foreach (var strand in strands)
            {
                if (string.IsNullOrEmpty(strand.id)) errors.Add("У пряди не задано имя.");
                else if (!ids.Add(strand.id)) errors.Add($"Прядь «{strand.id}» описана дважды.");

                if (strand.IsFixedBight && (strand.startPath == null || strand.startPath.Count < 2))
                {
                    errors.Add($"Прядь «{strand.id}» — неподвижная петля, но её осевая линия (startPath) не задана: " +
                               "нужно хотя бы две точки, от коренной части к кончику петли.");
                }
                if (strand.IsMovingBight && (strand.startPath == null || strand.startPath.Count < 2))
                {
                    errors.Add($"Прядь «{strand.id}» ведётся петлёй, но её осевая линия (startPath) не задана: " +
                               "нужно хотя бы две точки, от хвостов к вершине изгиба.");
                }
                MiddleOfRope.Validate(this, strand, errors);
            }

            var anchorIds = new HashSet<string>();
            foreach (var anchor in anchors ?? new List<AnchorDefinition>())
            {
                if (anchor == null || string.IsNullOrEmpty(anchor.id)) errors.Add("У опоры не задано имя.");
                else if (!anchorIds.Add(anchor.id)) errors.Add($"Опора «{anchor.id}» описана дважды.");
            }

            if (steps.Count == 0) errors.Add("У узла нет ни одного шага.");
            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (step == null)
                {
                    errors.Add($"Шаг {i + 1}: пустой.");
                    continue;
                }

                if (FindStrand(step.strandId) == null)
                {
                    errors.Add($"Шаг {i + 1}: прядь «{step.strandId}» не найдена среди прядей узла.");
                }
                foreach (var anchorId in step.AnchorReferences)
                {
                    if (FindAnchor(anchorId) == null)
                    {
                        errors.Add($"Шаг {i + 1}: опора «{anchorId}» не найдена среди опор узла.");
                    }
                }
                step.Validate(this, i, errors);
            }

            foreach (var crossing in crossings)
            {
                if (crossing.stepIndex < 0 || crossing.stepIndex >= steps.Count)
                {
                    errors.Add($"Перехлёст в {crossing.position}: шага {crossing.stepIndex + 1} нет.");
                }
                if (crossing.otherStepIndex >= steps.Count)
                {
                    errors.Add($"Перехлёст в {crossing.position}: уложенного шага {crossing.otherStepIndex + 1} нет.");
                }
                if (!string.IsNullOrEmpty(crossing.otherStrandId) && FindStrand(crossing.otherStrandId) == null)
                {
                    errors.Add($"Перехлёст в {crossing.position}: прядь «{crossing.otherStrandId}» не найдена.");
                }
                if (crossing.IsAnchor && FindAnchor(crossing.anchorId) == null)
                {
                    errors.Add($"Шаг {crossing.stepIndex + 1}: перехлёст с опорой «{crossing.anchorId}», а такой опоры у узла нет.");
                }
            }

            return errors;
        }
    }
}
