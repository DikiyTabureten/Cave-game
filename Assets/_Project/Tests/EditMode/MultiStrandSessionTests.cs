using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class MultiStrandSessionTests
    {
        private const float GrabRadius = 0.5f;
        private const float MaxAdvance = 0.8f;

        // Прядь A: шаг (0,0) → (3,0). Прядь B лежит справа, её конец — у конца A со сдвигом;
        // затем B идёт вдоль A навстречу, от (3,0) к (0,0).
        private static KnotSession TwoStrandSession()
        {
            var strands = new List<Strand>
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), Vector2.zero } },
                new Strand { id = "B", startPath = new List<Vector2> { new Vector2(5f, -0.25f), new Vector2(3f, -0.25f) } }
            };
            var steps = new List<KnotStep>
            {
                new TraceStep
                {
                    strandId = "A", hint = "A",
                    points = new List<Vector2> { Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 0f), new Vector2(3f, 0f) }
                },
                new FollowStep { strandId = "B", hint = "B", alongStrandId = "A", reverse = true, corridor = 0.5f }
            };
            return new KnotSession(strands, steps, GrabRadius, MaxAdvance);
        }

        private static void DragTo(KnotSession session, Vector2 from, Vector2 to, float stepSize = 0.1f)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / stepSize));
            for (int k = 1; k <= count; k++)
            {
                session.PointerMove(Vector2.Lerp(from, to, (float)k / count));
            }
        }

        private static KnotSession AfterStrandA()
        {
            var session = TwoStrandSession();
            session.PointerDown(Vector2.zero);
            DragTo(session, Vector2.zero, new Vector2(3f, 0f));
            return session;
        }

        [Test]
        public void AfterLastStepOfA_StrandBBecomesActive()
        {
            var session = AfterStrandA();

            Assert.AreEqual(1, session.CurrentStepIndex);
            Assert.AreEqual("B", session.CurrentStrandId);
            Assert.IsFalse(session.IsHolding, "конец B нужно взять заново");
            Assert.AreEqual(KnotSessionState.InProgress, session.State);
        }

        [Test]
        public void GrabbingEndOfA_OnStepOfB_RaisesWrongStrandAndKeepsProgress()
        {
            var session = AfterStrandA();
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;
            float before = session.StepProgress;

            // Конец A сейчас в (3,0), конец B — в (3,−0.25): берём точно за A, но B тоже рядом —
            // поэтому жмём чуть выше, где только A.
            Assert.IsFalse(session.PointerDown(new Vector2(3.2f, 0.4f)));

            Assert.AreEqual("A", wrong);
            Assert.AreEqual("A", session.WrongStrandId);
            Assert.IsFalse(session.IsHolding);
            Assert.AreEqual(before, session.StepProgress);

            session.PointerUp();
            Assert.IsNull(session.WrongStrandId);
        }

        [Test]
        public void GrabbingEndOfB_OnStepOfA_RaisesWrongStrand()
        {
            var session = TwoStrandSession();
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsFalse(session.PointerDown(new Vector2(3f, -0.3f)));
            Assert.AreEqual("B", wrong);
        }

        [Test]
        public void GrabbingEndOfFixedStrand_RaisesWrongStrand_AndDoesNotTakeIt()
        {
            // B неподвижна (fixedOnly) и шагов не имеет: её конец взять нельзя, но захват — мягкая ошибка.
            var strands = new List<Strand>
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), Vector2.zero } },
                new Strand
                {
                    id = "B", fixedOnly = true,
                    startPath = new List<Vector2> { new Vector2(5f, 2f), new Vector2(3f, 2f) }
                }
            };
            var steps = new List<KnotStep>
            {
                new TraceStep
                {
                    strandId = "A", hint = "A",
                    points = new List<Vector2> { Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 0f) }
                }
            };
            var session = new KnotSession(strands, steps, GrabRadius, MaxAdvance);
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsFalse(session.PointerDown(new Vector2(3f, 2f)));
            Assert.AreEqual("B", wrong);
            Assert.AreEqual("B", session.WrongStrandId);
            Assert.IsFalse(session.IsHolding);
            Assert.AreEqual("A", session.CurrentStrandId);
        }

        [Test]
        public void StrandB_FollowsA_AndCompletesKnot()
        {
            var session = AfterStrandA();
            Assert.IsTrue(session.PointerDown(session.EndPosition));
            DragTo(session, new Vector2(3f, 0f), Vector2.zero);

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void StrandEnds_ReportedForEveryMovableStrand()
        {
            var session = TwoStrandSession();
            PolylineTests.AssertVector(Vector2.zero, session.StrandEnd("A"));
            PolylineTests.AssertVector(new Vector2(3f, -0.25f), session.StrandEnd("B"));
        }
    }
}
