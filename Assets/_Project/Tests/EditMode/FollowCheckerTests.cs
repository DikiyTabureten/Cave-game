using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class FollowCheckerTests
    {
        private const float Corridor = 0.5f;
        private const float MaxAdvance = 0.8f;

        // Опорная прядь «A» — прямая (0,0) → (6,0), уложена одним шагом.
        private static readonly Vector2[] Straight = { Vector2.zero, new Vector2(6f, 0f) };

        private static FollowChecker Begin(IReadOnlyList<Vector2> along, FollowSide side = FollowSide.Any)
        {
            var step = new FollowStep { strandId = "B", alongStrandId = "A", corridor = Corridor, side = side };
            var checker = (FollowChecker)step.CreateChecker(new StepCheckerContext(1f, MaxAdvance));
            checker.Begin(StateWith(along));
            return checker;
        }

        private static RopeState StateWith(IReadOnlyList<Vector2> along)
        {
            var state = new RopeState(new[]
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), along[0] } },
                new Strand { id = "B", startPath = new List<Vector2> { new Vector2(8f, 1f), along[0] } }
            });
            state.Append("A", Dense(along));
            return state;
        }

        /// <summary>Густые точки по ломаной, как у настоящего пути узла.</summary>
        private static List<Vector2> Dense(IReadOnlyList<Vector2> corners, float spacing = 0.05f)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Count; i++)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(corners[i - 1], corners[i]) / spacing));
                for (int k = 1; k <= count; k++)
                {
                    points.Add(Vector2.Lerp(corners[i - 1], corners[i], (float)k / count));
                }
            }
            return points;
        }

        /// <summary>Ведёт указатель мелкими шагами, возвращает последний статус.</summary>
        private static StepStatus Drag(IStepChecker checker, Vector2 from, Vector2 to, float stepSize = 0.1f)
        {
            var status = StepStatus.InProgress;
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / stepSize));
            for (int k = 1; k <= count; k++)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, Vector2.Lerp(from, to, (float)k / count)));
                if (status != StepStatus.InProgress) break;
            }
            return status;
        }

        private static StepStatus DragAlong(IStepChecker checker, IReadOnlyList<Vector2> points, Vector2 shift)
        {
            var status = StepStatus.InProgress;
            for (int i = 1; i < points.Count && status == StepStatus.InProgress; i++)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, points[i] + shift));
            }
            return status;
        }

        [Test]
        public void ExactlyAlongReference_Completes()
        {
            var checker = Begin(Straight);
            Assert.AreEqual(StepStatus.Completed, DragAlong(checker, Dense(Straight), Vector2.zero));
            Assert.IsFalse(checker.IsDeviating);
        }

        [Test]
        public void ShiftedInsideCorridor_Completes()
        {
            var checker = Begin(Straight);
            Assert.AreEqual(StepStatus.Completed, DragAlong(checker, Dense(Straight), new Vector2(0f, 0.8f * Corridor)));
        }

        [Test]
        public void LeavingCorridor_StopsProgressAndFlags_ReturningCompletes()
        {
            var checker = Begin(Straight);
            Drag(checker, Vector2.zero, new Vector2(3f, 0f));
            Drag(checker, new Vector2(3f, 0f), new Vector2(3f, 2f));
            float before = checker.Progress;

            // Вне коридора вдоль линии: отклонение, прогресс стоит.
            Drag(checker, new Vector2(3f, 2f), new Vector2(5f, 2f));
            Assert.IsTrue(checker.IsDeviating);
            Assert.AreEqual(before, checker.Progress, 1e-4f);
            Assert.AreEqual(3f, before, 0.05f);

            checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, new Vector2(3.1f, 0.1f)));
            Assert.IsFalse(checker.IsDeviating);
            Assert.AreEqual(StepStatus.Completed, Drag(checker, new Vector2(3.1f, 0.1f), new Vector2(6f, 0f)));
        }

        [Test]
        public void JumpStraightToEnd_DoesNotComplete()
        {
            var checker = Begin(Straight);
            var status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, new Vector2(6f, 0f)));

            Assert.AreEqual(StepStatus.InProgress, status);
            Assert.Less(checker.Progress, 1f);
        }

        [Test]
        public void MovingBackwards_DoesNotReduceProgress()
        {
            var checker = Begin(Straight);
            Drag(checker, Vector2.zero, new Vector2(3f, 0f));
            float before = checker.Progress;

            Drag(checker, new Vector2(3f, 0f), new Vector2(1.5f, 0f));

            Assert.AreEqual(before, checker.Progress, 1e-4f);
            Assert.AreEqual(3f, before, 0.1f);
        }

        [Test]
        public void SideLeft_TipOnTheRight_IsNotCounted()
        {
            var checker = Begin(Straight, FollowSide.Left);
            // Опорная линия идёт вправо (+x): слева от неё — +y, справа — −y.
            var status = DragAlong(checker, Dense(Straight), new Vector2(0f, -0.3f));

            Assert.AreEqual(StepStatus.InProgress, status);
            Assert.IsTrue(checker.IsDeviating);
            Assert.Less(checker.Progress, 0.2f);
        }

        [Test]
        public void SideLeft_TipOnTheLeft_Completes()
        {
            var checker = Begin(Straight, FollowSide.Left);
            Assert.AreEqual(StepStatus.Completed, DragAlong(checker, Dense(Straight), new Vector2(0f, 0.3f)));
        }

        [Test]
        public void SelfCrossingReference_ProgressDoesNotJumpToOtherBranch()
        {
            // Петля: вправо по y=0, вверх, влево и вниз через уже пройденную прямую в точке (2,0), дальше вниз.
            var loop = new[]
            {
                Vector2.zero, new Vector2(4f, 0f), new Vector2(4f, 2f), new Vector2(2f, 2f), new Vector2(2f, -2f)
            };
            var dense = Dense(loop);
            var checker = Begin(loop);

            // Идём точно по линии до (2,0) на первом проходе: там же лежит ветка, пройденная бы много позже.
            Drag(checker, Vector2.zero, new Vector2(2f, 0f));
            Assert.AreEqual(2f, checker.Progress, 0.1f, "прогресс остаётся на первой ветке");

            // Доходим по линии до конца — шаг засчитан.
            Drag(checker, new Vector2(2f, 0f), new Vector2(4f, 0f));
            Assert.AreEqual(StepStatus.Completed, DragAlong(checker, dense.GetRange(80, dense.Count - 80), Vector2.zero));
        }

        [Test]
        public void ReverseFollow_StartsAtEndOfStrand()
        {
            var step = new FollowStep { strandId = "B", alongStrandId = "A", corridor = Corridor, reverse = true };
            var checker = (FollowChecker)step.CreateChecker(new StepCheckerContext(1f, MaxAdvance));
            checker.Begin(StateWith(Straight));

            PolylineTests.AssertVector(new Vector2(6f, 0f), checker.Reference.Start, 1e-3f);
            Assert.AreEqual(StepStatus.Completed, Drag(checker, new Vector2(6f, 0f), Vector2.zero));
        }

        [Test]
        public void Lane_LiesBesideReference_AndEndPositionFollowsProgress()
        {
            var step = new FollowStep { strandId = "B", alongStrandId = "A", corridor = Corridor, laneOffset = 0.25f };
            var checker = (FollowChecker)step.CreateChecker(new StepCheckerContext(1f, MaxAdvance));
            checker.Begin(StateWith(Straight));
            Drag(checker, Vector2.zero, new Vector2(3f, 0f));

            Vector2 end = checker.Path.PointAt(checker.Distance);
            Assert.AreEqual(3f, end.x, 0.1f);
            Assert.AreEqual(0.25f, Mathf.Abs(end.y), 1e-3f, "прядь лежит рядом со сдвигом, а не поверх");
        }

        [Test]
        public void TrimStart_SkipsBeginningOfReference()
        {
            var step = new FollowStep { strandId = "B", alongStrandId = "A", corridor = Corridor, trimStart = 2f };
            var checker = (FollowChecker)step.CreateChecker(new StepCheckerContext(1f, MaxAdvance));
            checker.Begin(StateWith(Straight));

            Assert.AreEqual(4f, checker.Reference.Length, 1e-3f);
            PolylineTests.AssertVector(new Vector2(2f, 0f), checker.Reference.Start, 1e-3f);
        }
    }
}
