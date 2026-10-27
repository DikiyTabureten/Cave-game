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
        public const int Support = -2;

        [Tooltip("Шаг, на котором ведущийся конец проходит пересечение")]
        public int stepIndex;

        [Tooltip("Расстояние вдоль пути этого шага")]
        public float distance;

        [Tooltip("true — ведущийся конец проходит НАД уложенным участком (или опорой), false — ПОД ним")]
        public bool isOver;

        [Tooltip("Шаг уложенного участка (-1 — коренная часть, -2 — опора)")]
        public int otherStepIndex;

        [Tooltip("Расстояние вдоль пути уложенного участка (для опоры не используется)")]
        public float otherDistance;

        public Vector2 position;

        public bool IsSupport => otherStepIndex == Support;
    }

    public enum KnotSupportShape
    {
        None,
        Bar
    }

    /// <summary>
    /// Неподвижная опора, к которой крепится узел (например, перекладина). У большинства узлов её нет.
    /// </summary>
    [Serializable]
    public class KnotSupport
    {
        public KnotSupportShape shape = KnotSupportShape.None;

        [Tooltip("Центр опоры в локальных координатах узла")]
        public Vector2 position;

        [Tooltip("Длина перекладины")]
        [Min(0.1f)]
        public float length = 4f;

        [Tooltip("Толщина перекладины")]
        [Min(0.05f)]
        public float thickness = 0.4f;

        [Tooltip("Направление перекладины в градусах: 0 — горизонтально, 90 — вертикально")]
        public float angle = 90f;

        /// <summary>Концы осевой линии перекладины.</summary>
        public void GetSegment(out Vector2 start, out Vector2 end)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector2 half = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * (length * 0.5f);
            start = position - half;
            end = position + half;
        }
    }

    /// <summary>
    /// Описание узла: пряди, шаги вязки и порядок слоёв в перехлёстах.
    /// Первая прядь — главная: её исходное положение — коренная часть, её шаги по точкам идут первыми
    /// и вместе с коренной частью образуют путь, по которому считаются перехлёсты.
    /// </summary>
    [CreateAssetMenu(menuName = "Cave Game/Knot Definition", fileName = "Knot")]
    public class KnotDefinition : ScriptableObject
    {
        public string displayName;

        [TextArea(2, 5)]
        public string description;

        [Tooltip("Пряди узла. Первая — главная, её исходное положение — коренная часть.")]
        public List<Strand> strands = new List<Strand>();

        [SerializeReference]
        public List<KnotStep> steps = new List<KnotStep>();

        [Tooltip("Перехлёсты главной пряди: индексы шагов — среди её шагов по точкам")]
        public List<KnotCrossing> crossings = new List<KnotCrossing>();

        [Tooltip("Опора, к которой крепится узел. Shape = None — опоры нет.")]
        public KnotSupport support = new KnotSupport();

        public bool HasSupport => support != null && support.shape != KnotSupportShape.None;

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
                step.Validate(this, i, errors);
            }

            return errors;
        }
    }
}
