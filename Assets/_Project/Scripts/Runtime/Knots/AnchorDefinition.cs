using System;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Что за предмет: от него зависит, как опора выглядит и как о ней говорит подсказка.</summary>
    public enum AnchorKind
    {
        Post,
        Carabiner,
        Ring,
        Harness,
        Palm,
        Rope
    }

    public enum AnchorShapeKind
    {
        /// <summary>Круг в виде сверху: столб, кольцо, карабин. Верёвку обносят вокруг него.</summary>
        Circle,

        /// <summary>Толстый отрезок: перекладина, петля обвязки. Верёвка проходит над или под ним.</summary>
        Segment
    }

    /// <summary>
    /// Форма опоры в локальных координатах узла: круг (центр, радиус) или отрезок (концы, толщина).
    /// </summary>
    [Serializable]
    public struct AnchorShape
    {
        public AnchorShapeKind kind;

        [Tooltip("Центр круга")]
        public Vector2 center;

        [Tooltip("Радиус круга")]
        [Min(0.05f)]
        public float radius;

        [Tooltip("Начало осевой линии отрезка")]
        public Vector2 a;

        [Tooltip("Конец осевой линии отрезка")]
        public Vector2 b;

        [Tooltip("Толщина отрезка")]
        [Min(0.05f)]
        public float thickness;

        public Vector2 Center => kind == AnchorShapeKind.Circle ? center : (a + b) * 0.5f;

        /// <summary>Прямоугольник, в который опора помещается целиком.</summary>
        public void GetBounds(out Vector2 min, out Vector2 max)
        {
            if (kind == AnchorShapeKind.Circle)
            {
                min = center - Vector2.one * radius;
                max = center + Vector2.one * radius;
                return;
            }

            Vector2 half = Vector2.one * (thickness * 0.5f);
            min = Vector2.Min(a, b) - half;
            max = Vector2.Max(a, b) + half;
        }
    }

    /// <summary>
    /// Неподвижный предмет узла: опора, карабин, обвязка, ладонь, другая верёвка.
    /// Верёвка проходит над или под ним (за деревом — под) и обносится вокруг него.
    /// </summary>
    [Serializable]
    public class AnchorDefinition
    {
        [Tooltip("Имя опоры, на него ссылаются шаги и перехлёсты: \"bar\", \"carabiner\"")]
        public string id;

        public AnchorKind kind;

        public AnchorShape shape;

        [Tooltip("Сдвиг слоя отрисовки опоры: 0 — обычный. Участки верёвки «под» опорой всё равно рисуются ниже неё, «над» — выше.")]
        [Range(-2, 4)]
        public int layer;

        public static AnchorDefinition Circle(string id, AnchorKind kind, Vector2 center, float radius)
        {
            return new AnchorDefinition
            {
                id = id,
                kind = kind,
                shape = new AnchorShape { kind = AnchorShapeKind.Circle, center = center, radius = radius }
            };
        }

        public static AnchorDefinition Segment(string id, AnchorKind kind, Vector2 a, Vector2 b, float thickness)
        {
            return new AnchorDefinition
            {
                id = id,
                kind = kind,
                shape = new AnchorShape { kind = AnchorShapeKind.Segment, a = a, b = b, thickness = thickness }
            };
        }
    }
}
