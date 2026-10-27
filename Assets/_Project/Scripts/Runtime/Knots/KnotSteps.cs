using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Прядь узла: верёвка со своим ходовым концом. У встречных узлов их две, у большинства — одна.
    /// </summary>
    [Serializable]
    public class Strand
    {
        [Tooltip("Имя пряди, на него ссылаются шаги: \"A\", \"B\"")]
        public string id = "A";

        [Tooltip("Ведём не конец, а изгиб сложенной вдвое верёвки (петлю)")]
        public bool isBight;

        [Tooltip("Неподвижная прядь: её конец нельзя взять (опора, основная верёвка)")]
        public bool fixedOnly;

        [Tooltip("Как прядь лежит до начала вязки, локальные координаты. Последняя точка — ходовой конец.")]
        public List<Vector2> startPath = new List<Vector2>();
    }

    /// <summary>
    /// Шаг вязки. Конкретный тип шага задаёт, что должен сделать игрок, и создаёт свой проверяльщик.
    /// </summary>
    [Serializable]
    public abstract class KnotStep
    {
        [Tooltip("Прядь, конец которой ведёт игрок на этом шаге")]
        public string strandId = "A";

        [Tooltip("Подсказка для игрока")]
        [TextArea(2, 4)]
        public string hint;

        public abstract IStepChecker CreateChecker(StepCheckerContext context);

        /// <summary>Опоры, на которые ссылается шаг: их наличие проверяет <see cref="KnotDefinition.Validate"/>.</summary>
        public virtual IEnumerable<string> AnchorReferences => Array.Empty<string>();

        /// <summary>Проверки, свойственные типу шага. <paramref name="index"/> — номер шага с нуля.</summary>
        public virtual void Validate(KnotDefinition knot, int index, List<string> errors)
        {
        }
    }

    /// <summary>
    /// Ход по точкам: участок пути, по которому игрок ведёт ходовой конец.
    /// </summary>
    [Serializable]
    public class TraceStep : KnotStep
    {
        [Tooltip("Точки пути в локальных координатах узла. Первая совпадает с концом предыдущего шага.")]
        public List<Vector2> points = new List<Vector2>();

        [Tooltip("Насколько далеко (в юнитах) указатель может отойти от пути, не считаясь ошибкой")]
        [Min(0.01f)]
        public float tolerance = 0.35f;

        public override IStepChecker CreateChecker(StepCheckerContext context)
        {
            return new TraceChecker(points, tolerance * context.ToleranceScale, context.MaxAdvance);
        }

        public override void Validate(KnotDefinition knot, int index, List<string> errors)
        {
            if (points == null || points.Count < 2) errors.Add($"Шаг {index + 1}: у пути меньше двух точек.");
        }
    }

    public enum FollowSide
    {
        Any,
        Left,
        Right
    }

    /// <summary>
    /// Повтор пути: конец идёт вдоль уже уложенной пряди (встречная восьмёрка, проводник через опору).
    /// Своей геометрии у шага нет: она строится из пути опорной пряди.
    /// </summary>
    [Serializable]
    public class FollowStep : KnotStep
    {
        [Tooltip("Вдоль какой пряди идём")]
        public string alongStrandId = "A";

        [Tooltip("Насколько далеко (в юнитах) кончик может отойти от опорной пряди, не считаясь ошибкой")]
        [Min(0.05f)]
        public float corridor = 0.5f;

        [Tooltip("С какой стороны от опорной пряди держаться (по ходу движения)")]
        public FollowSide side = FollowSide.Any;

        [Tooltip("Идти навстречу: от конца опорной пряди к её началу")]
        public bool reverse;

        [Tooltip("Сколько (в юнитах) пропустить в начале опорной линии: там, например, лежит коренная часть этой пряди")]
        [Min(0f)]
        public float trimStart;

        [Tooltip("Сколько (в юнитах) не доходить до конца опорной линии")]
        [Min(0f)]
        public float trimEnd;

        [Tooltip("На каком расстоянии от опорной пряди ложится эта: около толщины верёвки. " +
                 "Сторона — по side, при Any слева.")]
        [Min(0f)]
        public float laneOffset = 0.25f;

        public override IStepChecker CreateChecker(StepCheckerContext context)
        {
            return new FollowChecker(this, context.ToleranceScale, context.MaxAdvance);
        }

        public override void Validate(KnotDefinition knot, int index, List<string> errors)
        {
            if (knot.FindStrand(alongStrandId) == null)
            {
                errors.Add($"Шаг {index + 1}: прядь «{alongStrandId}», вдоль которой нужно идти, не найдена.");
            }
            else if (alongStrandId == strandId)
            {
                errors.Add($"Шаг {index + 1}: прядь не может идти вдоль самой себя.");
            }
        }
    }

    /// <summary>
    /// «Сделать петлю»: конец обводят вокруг точки в нужную сторону. Пока только логика —
    /// в игре шаг не используется (понадобится для бабочки и выбленочного).
    /// </summary>
    [Serializable]
    public class LoopStep : KnotStep
    {
        [Tooltip("Центр петли в локальных координатах узла")]
        public Vector2 center;

        [Tooltip("Ближе к центру движение не учитывается")]
        [Min(0f)]
        public float minRadius = 0.3f;

        [Tooltip("Дальше от центра движение не учитывается")]
        [Min(0.01f)]
        public float maxRadius = 2f;

        [Tooltip("Петлю кладут по часовой стрелке (на экране)")]
        public bool clockwise = true;

        [Tooltip("Сколько градусов нужно обвести, чтобы петля засчиталась")]
        [Range(90f, 720f)]
        public float requiredTurn = 300f;

        public override IStepChecker CreateChecker(StepCheckerContext context)
        {
            return new LoopChecker(this);
        }

        public override void Validate(KnotDefinition knot, int index, List<string> errors)
        {
            if (maxRadius <= minRadius) errors.Add($"Шаг {index + 1}: внешний радиус петли должен быть больше внутреннего.");
        }
    }

    /// <summary>
    /// Общие для всех проверяльщиков настройки управления.
    /// </summary>
    public readonly struct StepCheckerContext
    {
        /// <summary>Множитель допуска: на тач-экране палец толще курсора.</summary>
        public readonly float ToleranceScale;

        /// <summary>Окно поиска вдоль пути за одно движение: защищает от перескока.</summary>
        public readonly float MaxAdvance;

        public StepCheckerContext(float toleranceScale, float maxAdvance)
        {
            ToleranceScale = toleranceScale;
            MaxAdvance = maxAdvance;
        }
    }
}
