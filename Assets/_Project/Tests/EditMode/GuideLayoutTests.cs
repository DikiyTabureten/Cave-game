using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Расстановка шевронов вдоль пунктира и перевод пикселей кадра 1080 в юниты.
    /// Пути здесь задаются в пикселях: функция не зависит от единиц.
    /// </summary>
    public class GuideLayoutTests
    {
        private const float First = 70f;
        private const float Spacing = 120f;
        private const float Clearance = 60f;
        private const float ShortPath = 200f;

        private static List<GuideLayout.Chevron> Place(IReadOnlyList<Vector2> path)
        {
            var result = new List<GuideLayout.Chevron>();
            GuideLayout.PlaceChevrons(path, First, Spacing, Clearance, ShortPath, result);
            return result;
        }

        [Test]
        public void StraightPath1000_ChevronsEvery120From70_AllAnglesZero()
        {
            var path = new List<Vector2> { Vector2.zero, new Vector2(400f, 0f), new Vector2(1000f, 0f) };
            var chevrons = Place(path);

            // 70, 190, … 910; следующий (1030) за концом, а 910 — в 90 px от цели.
            Assert.AreEqual(8, chevrons.Count);
            for (int i = 0; i < chevrons.Count; i++)
            {
                Assert.AreEqual(First + Spacing * i, chevrons[i].Position.x, 1e-3f);
                Assert.AreEqual(0f, chevrons[i].Position.y, 1e-3f);
                Assert.AreEqual(0f, chevrons[i].AngleDegrees, 1e-3f);
            }
            Assert.GreaterOrEqual(1000f - chevrons[chevrons.Count - 1].Position.x, Clearance);
        }

        [Test]
        public void StraightPath_LastChevronNeverCloserThanClearance()
        {
            // 70, 190, 310, 430 — следующий был бы 550, а цель на 600: ближе 60 px, его нет.
            var path = new List<Vector2> { Vector2.zero, new Vector2(600f, 0f) };
            var chevrons = Place(path);
            Assert.AreEqual(4, chevrons.Count);
            Assert.AreEqual(430f, chevrons[3].Position.x, 1e-3f);

            // Ровно 60 px до цели — можно.
            path = new List<Vector2> { Vector2.zero, new Vector2(610f, 0f) };
            chevrons = Place(path);
            Assert.AreEqual(5, chevrons.Count);
            Assert.AreEqual(550f, chevrons[4].Position.x, 1e-3f);

            path = new List<Vector2> { Vector2.zero, new Vector2(609f, 0f) };
            Assert.AreEqual(4, Place(path).Count);
        }

        [Test]
        public void HalfCircle_AnglesFollowTangentInDirectionOfTravel()
        {
            const float radius = 300f;
            const int segments = 360;
            var path = new List<Vector2>();
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments;
                path.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }

            var chevrons = Place(path);
            Assert.Greater(chevrons.Count, 5);
            foreach (var chevron in chevrons)
            {
                // Против часовой стрелки: касательная повёрнута на +90° от радиуса.
                float polar = Mathf.Atan2(chevron.Position.y, chevron.Position.x) * Mathf.Rad2Deg;
                float expected = polar + 90f;
                Assert.AreEqual(0f, Mathf.DeltaAngle(expected, chevron.AngleDegrees), 2f,
                    $"Шеврон в {chevron.Position}: угол {chevron.AngleDegrees}, касательная {expected}");
                Assert.AreEqual(radius, chevron.Position.magnitude, 0.5f);
            }
        }

        [Test]
        public void ReversedHalfCircle_AnglesPointBackwards()
        {
            const float radius = 300f;
            var path = new List<Vector2>();
            for (int i = 180; i >= 0; i--)
            {
                float a = Mathf.PI * i / 180;
                path.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }

            foreach (var chevron in Place(path))
            {
                float polar = Mathf.Atan2(chevron.Position.y, chevron.Position.x) * Mathf.Rad2Deg;
                Assert.AreEqual(0f, Mathf.DeltaAngle(polar - 90f, chevron.AngleDegrees), 2f);
            }
        }

        [Test]
        public void ShortPath150_ExactlyOneChevronInTheMiddle()
        {
            var path = new List<Vector2> { Vector2.zero, new Vector2(0f, 100f), new Vector2(50f, 100f) };
            var chevrons = Place(path);

            Assert.AreEqual(1, chevrons.Count);
            Assert.AreEqual(0f, chevrons[0].Position.x, 1e-3f);
            Assert.AreEqual(75f, chevrons[0].Position.y, 1e-3f);
            Assert.AreEqual(90f, chevrons[0].AngleDegrees, 1e-3f);
        }

        [Test]
        public void DegeneratePath_NoChevrons()
        {
            Assert.AreEqual(0, Place(new List<Vector2>()).Count);
            Assert.AreEqual(0, Place(new List<Vector2> { Vector2.one }).Count);
            Assert.AreEqual(0, Place(new List<Vector2> { Vector2.one, Vector2.one }).Count);
        }

        [Test]
        public void PlaceChevrons_ClearsPreviousResult()
        {
            var result = new List<GuideLayout.Chevron> { new GuideLayout.Chevron(Vector2.one, 45f) };
            GuideLayout.PlaceChevrons(new List<Vector2> { Vector2.zero, new Vector2(150f, 0f) },
                First, Spacing, Clearance, ShortPath, result);
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(75f, result[0].Position.x, 1e-3f);
        }

        [Test]
        public void PixelsToUnits_Ppu100And50()
        {
            Assert.AreEqual(0.06f, GuideLayout.PixelsToUnits(6f, 100f), 1e-6f);
            Assert.AreEqual(0.32f, GuideLayout.PixelsToUnits(32f, 100f), 1e-6f);
            Assert.AreEqual(0.12f, GuideLayout.PixelsToUnits(6f, 50f), 1e-6f);
            Assert.AreEqual(0.64f, GuideLayout.PixelsToUnits(32f, 50f), 1e-6f);
        }

        [Test]
        public void PixelsPerUnit_FromCameraSize()
        {
            Assert.AreEqual(100f, GuideLayout.PixelsPerUnit(5.4f), 1e-4f);
            Assert.AreEqual(50f, GuideLayout.PixelsPerUnit(10.8f), 1e-4f);
        }

        [Test]
        public void DashStart_KeepsPatternFixedOnPath_AndScrollsTowardTarget()
        {
            const float period = 32f;
            // Без бега штрихи привязаны к пути: начало линии — на ближайшей кратной периоду точке позади.
            Assert.AreEqual(64f, GuideLayout.DashStart(70f, period, 0f), 1e-4f);
            Assert.AreEqual(64f, GuideLayout.DashStart(64f, period, 0f), 1e-4f);
            // Рисунок сдвинулся на 10 px к цели: начало линии тоже сдвинулось на 10 (по модулю периода).
            Assert.AreEqual(42f, GuideLayout.DashStart(70f, period, 10f), 1e-4f);
            // Начало линии никогда не впереди конца верёвки и не дальше периода позади.
            for (float shift = 0f; shift < 200f; shift += 7f)
            {
                float start = GuideLayout.DashStart(70f, period, shift);
                Assert.LessOrEqual(start, 70f + 1e-4f);
                Assert.Greater(start, 70f - period - 1e-4f);
            }
        }
    }
}
