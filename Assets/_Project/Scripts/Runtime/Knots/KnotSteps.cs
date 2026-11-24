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

        [Tooltip("Как прядь лежит до начала вязки, локальные координаты. Последняя точка — ходовой конец. " +
                 "У петли — осевая линия от хвостов (коренной части) к вершине изгиба.")]
        public List<Vector2> startPath = new List<Vector2>();

        [Tooltip("Петля: расстояние от осевой до каждой из двух ветвей (около толщины верёвки)")]
        [Min(0.01f)]
        public float bightHalfGap = 0.22f;

        [Tooltip("Середина верёвки: ходовой конец — точка середины, которую тянет игрок. От неё до конца этой " +
                 "(неподвижной) пряди тянется слабина — прямая. Пусто — слабины нет.")]
        public string slackToStrandId;

        [Tooltip("Изгиб на середине верёвки: изгиб — участок, уже уложенный шагом другой пряди (окно). " +
                 "С первого шага изгиба участок там не рисуется, коренные части изгиба — эта прядь по обе стороны.")]
        public BightSource middleOf = new BightSource();

        /// <summary>Неподвижная петля: лежит двумя ветвями, перехлёсты с ней — по каждой ветви.</summary>
        public bool IsFixedBight => fixedOnly && isBight;

        /// <summary>Ведомая петля: игрок ведёт вершину изгиба, шаги и перехлёсты считаются по осевой.</summary>
        public bool IsMovingBight => isBight && !fixedOnly;

        /// <summary>
        /// Изгиб на середине верёвки (<see cref="middleOf"/>): <see cref="startPath"/> — осевая от основания к вершине,
        /// своей коренной части нет — это прядь-источник по обе стороны от взятого участка.
        /// </summary>
        public bool IsMiddleBight => IsMovingBight && middleOf != null && middleOf.IsSet;

        /// <summary>У пряди есть слабина до другой пряди.</summary>
        public bool HasSlack => !string.IsNullOrEmpty(slackToStrandId);

        /// <summary>Свободные хвосты петли: слева и справа от начала осевой. Взять за них нельзя.</summary>
        public IReadOnlyList<Vector2> BightTails()
        {
            if (!isBight || startPath == null || startPath.Count < 2) return Array.Empty<Vector2>();
            return new[]
            {
                FollowGeometry.Offset(startPath, bightHalfGap)[0],
                FollowGeometry.Offset(startPath, -bightHalfGap)[0]
            };
        }

        /// <summary>
        /// Как исходное положение лежит на самом деле: у неподвижной петли — обе ветви и полукруг одной ломаной
        /// (<see cref="BightGeometry.Outline"/>), у остальных — <see cref="startPath"/>.
        /// </summary>
        public IReadOnlyList<Vector2> StandingLine()
        {
            // Изгиб на середине: коренные — прядь-источник, а осевая до первого шага лежит её участком (окном).
            if (IsMiddleBight) return Array.Empty<Vector2>();
            if (!IsFixedBight || startPath == null || startPath.Count < 2) return startPath;
            return BightGeometry.Outline(startPath, bightHalfGap, out _);
        }
    }

    /// <summary>
    /// Откуда взят изгиб на середине верёвки: участок [<see cref="from"/>, <see cref="to"/>] пути шага
    /// <see cref="stepIndex"/> пряди <see cref="strandId"/>.
    /// </summary>
    [Serializable]
    public class BightSource
    {
        [Tooltip("Прядь, из середины которой взят изгиб. Пусто — изгиб обычный.")]
        public string strandId;

        [Tooltip("Шаг этой пряди (индекс в общем списке шагов), уложивший участок")]
        public int stepIndex;

        [Tooltip("Начало участка вдоль пути шага: здесь основание изгиба, одна из коренных")]
        public float from;

        [Tooltip("Конец участка вдоль пути шага: здесь вторая коренная")]
        public float to;

        public bool IsSet => !string.IsNullOrEmpty(strandId);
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

        [Tooltip("Продеть под витки: шаг идёт сразу за обмоткой своей пряди вокруг линии и должен пройти " +
                 "под каждым её витком (внутри витков, вдоль обмотанной линии)")]
        public bool tuckUnderWraps;

        [Tooltip("Продеть под витки: насколько далеко от обмотанной линии (сверх толщины пучка) можно пересечь " +
                 "виток, чтобы это считалось проходом под ним. Дальше — поверх витка, шаг не засчитывается.")]
        [Min(0.05f)]
        public float tuckCorridor = 0.3f;

        /// <summary>Длина свободного хвоста у точки смены, если <see cref="tailOffset"/> не задан.</summary>
        public const float DefaultTailLength = 0.6f;

        [Tooltip("Смена «конец → петля»: с начала шага кончик пряди лежит неподвижно у точки смены, " +
                 "дальше игрок ведёт изгиб")]
        public bool asBight;

        [Tooltip("Смена: где лежит неподвижный кончик относительно точки смены (первой точки шага). " +
                 "Ноль — короткий хвост поперёк пути, слева по ходу.")]
        public Vector2 tailOffset;

        [Tooltip("Изгиб изгиба (asBight у пряди-петли): на каком расстоянии от пути лежит осевая каждого уха")]
        [Min(0.01f)]
        public float earOffset = 0.3f;

        [Tooltip("Ведение кончика: шаг ведёт кончик, оставшийся у точки смены, от того места, где он лежит. " +
                 "Уши или изгиб при этом неподвижны.")]
        public bool leadTip;

        /// <summary>Где лежит кончик, зафиксированный на этом шаге (<see cref="asBight"/>).</summary>
        public Vector2 PinnedTipPoint()
        {
            Vector2 from = points[0];
            if (tailOffset != Vector2.zero) return from + tailOffset;

            Vector2 forward = (points[1] - from).normalized;
            return from + new Vector2(-forward.y, forward.x) * DefaultTailLength;
        }

        public override IStepChecker CreateChecker(StepCheckerContext context)
        {
            var trace = new TraceChecker(points, tolerance * context.ToleranceScale, context.MaxAdvance, strandId);
            return tuckUnderWraps ? new TuckChecker(trace, strandId, tuckCorridor * context.ToleranceScale) : (IStepChecker)trace;
        }

        public override void Validate(KnotDefinition knot, int index, List<string> errors)
        {
            if (points == null || points.Count < 2) errors.Add($"Шаг {index + 1}: у пути меньше двух точек.");
            if (asBight)
            {
                if (knot.FindStrand(strandId)?.fixedOnly == true)
                {
                    errors.Add($"Шаг {index + 1}: неподвижную прядь «{strandId}» нельзя вести изгибом.");
                }
                else if (LeadForms.SwitchBefore(knot.steps, strandId, index) >= 0)
                {
                    errors.Add($"Шаг {index + 1}: прядь «{strandId}» уже сменила способ ведения, второй смены быть не может.");
                }
            }
            if (leadTip)
            {
                if (asBight)
                {
                    errors.Add($"Шаг {index + 1}: один шаг не может и сменить способ ведения, и вести кончик.");
                }
                else if (!LeadForms.HasPinnedTipBefore(knot.steps, index))
                {
                    errors.Add($"Шаг {index + 1}: вести кончик можно только после смены способа ведения своей пряди, один раз.");
                }
            }
            if (!tuckUnderWraps) return;

            var previous = index > 0 ? knot.steps[index - 1] as WrapStep : null;
            bool aroundCircle = previous != null && !string.IsNullOrEmpty(previous.targetAnchorId) &&
                                knot.FindAnchor(previous.targetAnchorId)?.shape.kind == AnchorShapeKind.Circle;
            if (previous == null || previous.strandId != strandId || aroundCircle)
            {
                errors.Add($"Шаг {index + 1}: «продеть под витки» должно идти сразу за обмоткой своей пряди " +
                           "вокруг линии (пряди или опоры-отрезка).");
            }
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
        [Tooltip("Вдоль какой пряди идём. Своя же прядь — только с alongStandingPart или alongSteps.")]
        public string alongStrandId = "A";

        [Tooltip("Идём вдоль коренной части пряди (её исходного положения), а не уложенного шагами")]
        public bool alongStandingPart;

        [Tooltip("Идём вдоль уложенного только первыми N шагами пряди; 0 — вдоль всего уложенного")]
        [Min(0)]
        public int alongSteps;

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

        /// <summary>Линия пряди, вдоль которой идём, до обрезки и разворота.</summary>
        public IReadOnlyList<Vector2> AlongPath(RopeState state)
        {
            if (alongStandingPart) return state.StartPath(alongStrandId);

            var worked = alongSteps > 0 ? state.WorkedSteps(alongStrandId, alongSteps) : state.Worked(alongStrandId);
            return worked.Count < 2 ? state.StartPath(alongStrandId) : worked;
        }

        public override void Validate(KnotDefinition knot, int index, List<string> errors)
        {
            if (knot.FindStrand(alongStrandId) == null)
            {
                errors.Add($"Шаг {index + 1}: прядь «{alongStrandId}», вдоль которой нужно идти, не найдена.");
            }
            else if (alongStrandId == strandId && !alongStandingPart && alongSteps == 0)
            {
                errors.Add($"Шаг {index + 1}: вдоль самой себя прядь идёт только по коренной части или по первым шагам.");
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

    public enum WrapAdvance
    {
        /// <summary>Витки ложатся в любую сторону вдоль линии.</summary>
        Any,

        /// <summary>Каждый следующий виток ближе к точке <see cref="WrapStep.advancePoint"/>.</summary>
        TowardPoint,

        /// <summary>Каждый следующий виток дальше от точки <see cref="WrapStep.advancePoint"/>.</summary>
        AwayFromPoint
    }

    /// <summary>
    /// Обмотка: конец обносят вокруг опоры или вокруг другой пряди нужное число оборотов в нужную сторону.
    /// Вокруг опоры-круга обороты считаются по углу поворота; вокруг линии (опора-отрезок, прядь) —
    /// по парам пересечений «над → под», и витки должны лежать рядом, а не друг на друге.
    /// </summary>
    [Serializable]
    public class WrapStep : KnotStep
    {
        /// <summary>0.8 толщины верёвки по умолчанию (<see cref="KnotVisualSettings.ropeWidth"/> = 0.22).</summary>
        public const float DefaultMinSpacing = 0.18f;

        [Tooltip("Вокруг какой опоры обматываем. Пусто — вокруг пряди targetStrandId (или пучка прядей).")]
        public string targetAnchorId;

        [Tooltip("Вокруг какой пряди обматываем, если опора не задана")]
        public string targetStrandId;

        [Tooltip("Пучок: какие ещё пряди обматываем вместе с targetStrandId. Линии, лежащие рядом, " +
                 "обматываются как одна толстая: один оборот вокруг пучка — один виток.")]
        public List<string> targetStrandIds = new List<string>();

        [Tooltip("Пучок: в него входит и коренная часть своей пряди (грейпвайн: чужая верёвка и свой отрезок)")]
        public bool includeOwnStandingPart;

        [Tooltip("Пучок: линии ближе этого (в юнитах) друг к другу считаются лежащими рядом")]
        [Min(0.05f)]
        public float bundleGap = 0.6f;

        [Tooltip("Обматываем только коренную часть пряди (её исходное положение), без уложенного шагами")]
        public bool standingPartOnly = true;

        [Tooltip("Сколько полных оборотов нужно сделать")]
        [Min(1)]
        public int turns = 1;

        [Tooltip("Вокруг круга — по часовой стрелке на экране. Вокруг линии — «над» идёт слева направо " +
                 "относительно направления линии, «под» — обратно.")]
        public bool clockwise = true;

        [Tooltip("Насколько (в юнитах) каждый следующий виток вокруг линии должен отступить от предыдущего")]
        [Min(0f)]
        public float minSpacing = DefaultMinSpacing;

        [Tooltip("В какую сторону вдоль линии ложатся витки")]
        public WrapAdvance advance = WrapAdvance.Any;

        [Tooltip("Точка для advance = TowardPoint / AwayFromPoint, в локальных координатах узла")]
        public Vector2 advancePoint;

        [Tooltip("Насколько далеко (в юнитах) от опоры или линии кончик может уйти, не считаясь ошибкой")]
        [Min(0.1f)]
        public float reach = 1.5f;

        [Tooltip("Пунктир-подсказка: как примерно провести конец, в локальных координатах узла. " +
                 "Пусто — без пунктира. Засчитываются по-прежнему витки, а не пройденный пунктир.")]
        public List<Vector2> guidePoints = new List<Vector2>();

        [Tooltip("Насколько далеко (в юнитах) кончик может отойти от пунктира, не считаясь ошибкой")]
        [Min(0.05f)]
        public float guideTolerance = 0.6f;

        public override IEnumerable<string> AnchorReferences =>
            string.IsNullOrEmpty(targetAnchorId) ? Array.Empty<string>() : new[] { targetAnchorId };

        public override IStepChecker CreateChecker(StepCheckerContext context)
        {
            return new WrapChecker(this, context);
        }

        /// <summary>Пряди, которые обматываем: targetStrandId, затем пучок, без повторов. Своя коренная — отдельно.</summary>
        public List<string> TargetStrandIds()
        {
            var ids = new List<string>();
            if (!string.IsNullOrEmpty(targetStrandId)) ids.Add(targetStrandId);
            if (targetStrandIds == null) return ids;
            foreach (var id in targetStrandIds)
            {
                if (!ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        public override void Validate(KnotDefinition knot, int index, List<string> errors)
        {
            bool hasAnchor = !string.IsNullOrEmpty(targetAnchorId);
            var strandIds = TargetStrandIds();
            bool hasStrand = strandIds.Count > 0 || includeOwnStandingPart;
            if (hasAnchor == hasStrand)
            {
                errors.Add($"Шаг {index + 1}: для обмотки нужно указать либо опору, либо прядь — ровно одно из двух.");
            }
            else if (!string.IsNullOrEmpty(targetStrandId) && knot.FindStrand(targetStrandId) == null)
            {
                errors.Add($"Шаг {index + 1}: прядь «{targetStrandId}», вокруг которой нужно обмотать, не найдена.");
            }

            foreach (var id in targetStrandIds ?? new List<string>())
            {
                if (string.IsNullOrEmpty(id)) errors.Add($"Шаг {index + 1}: в пучке обмотки пустое имя пряди.");
                else if (id != targetStrandId && knot.FindStrand(id) == null)
                {
                    errors.Add($"Шаг {index + 1}: прядь «{id}» из пучка обмотки не найдена среди прядей узла.");
                }
            }

            if (guidePoints != null && guidePoints.Count == 1)
            {
                errors.Add($"Шаг {index + 1}: у пунктира обмотки одна точка, нужно хотя бы две.");
            }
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

        /// <summary>Опоры узла: вокруг них обматывают. Пусто, если опор нет.</summary>
        public readonly IReadOnlyList<AnchorDefinition> Anchors;

        public StepCheckerContext(float toleranceScale, float maxAdvance, IReadOnlyList<AnchorDefinition> anchors = null)
        {
            ToleranceScale = toleranceScale;
            MaxAdvance = maxAdvance;
            Anchors = anchors ?? Array.Empty<AnchorDefinition>();
        }
    }
}
