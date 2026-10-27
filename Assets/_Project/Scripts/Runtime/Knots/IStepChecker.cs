using UnityEngine;

namespace CaveGame
{
    public enum StepStatus
    {
        InProgress,
        Completed,
        Failed
    }

    /// <summary>
    /// Указатель в координатах узла: нажат / двигается / отпущен.
    /// </summary>
    public readonly struct KnotPointerSample
    {
        public readonly PointerPhase Phase;
        public readonly Vector2 Position;

        public KnotPointerSample(PointerPhase phase, Vector2 position)
        {
            Phase = phase;
            Position = position;
        }
    }

    /// <summary>
    /// Проверка одного шага вязки. Чистая логика: получает указатель, отвечает, как идёт шаг.
    /// </summary>
    public interface IStepChecker
    {
        /// <summary>Шаг стал текущим (или начат заново). <paramref name="state"/> — как лежат все пряди.</summary>
        void Begin(RopeState state);

        StepStatus OnPointer(KnotPointerSample sample);

        /// <summary>Указатель ушёл с того, что требует шаг: подсвечиваем ошибку.</summary>
        bool IsDeviating { get; }
    }

    /// <summary>
    /// Шаг, у которого конец ложится вдоль известной линии: её показывает направляющая и по ней рисуется верёвка.
    /// </summary>
    public interface IPathStepChecker : IStepChecker
    {
        /// <summary>Линия, по которой ложится конец. Известна после <see cref="IStepChecker.Begin"/>.</summary>
        Polyline Path { get; }

        /// <summary>Сколько линии уже уложено.</summary>
        float Distance { get; }

        /// <summary>Допустимое отклонение указателя.</summary>
        float Tolerance { get; }
    }
}
