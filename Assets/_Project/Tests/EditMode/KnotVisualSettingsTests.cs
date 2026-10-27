using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    public class KnotVisualSettingsTests
    {
        [Test]
        public void SegmentColor_StandingPartUsesOwnColor()
        {
            var settings = new KnotVisualSettings();
            Assert.AreEqual(settings.standingColor, settings.SegmentColor(KnotCrossing.StandingPart));
        }

        [Test]
        public void SegmentColor_StepsUsePaletteInOrder()
        {
            var settings = new KnotVisualSettings();
            for (int i = 0; i < settings.stepColors.Length; i++)
            {
                Assert.AreEqual(settings.stepColors[i], settings.SegmentColor(i));
            }
        }

        [Test]
        public void SegmentColor_NeighbouringSegmentsDiffer()
        {
            var settings = new KnotVisualSettings();
            for (int i = KnotCrossing.StandingPart; i < 5; i++)
            {
                Assert.AreNotEqual(settings.SegmentColor(i), settings.SegmentColor(i + 1), $"участки {i} и {i + 1}");
            }
        }

        [Test]
        public void DefaultPalette_GivesEveryBowlineStepItsOwnColor()
        {
            // У булиня 5 шагов: ни один шаг не должен совпасть по цвету с другим.
            var settings = new KnotVisualSettings();
            for (int a = 0; a < 5; a++)
            {
                for (int b = a + 1; b < 5; b++)
                {
                    Assert.AreNotEqual(settings.SegmentColor(a), settings.SegmentColor(b), $"шаги {a + 1} и {b + 1}");
                }
            }
        }

        [Test]
        public void DefaultPalette_Has13DistinctColors_FirstFiveUnchanged()
        {
            var colors = new KnotVisualSettings().stepColors;
            Assert.AreEqual(13, colors.Length);
            for (int a = 0; a < colors.Length; a++)
            {
                for (int b = a + 1; b < colors.Length; b++)
                {
                    Assert.Greater(Distance(colors[a], colors[b]), 0.12f, $"цвета {a + 1} и {b + 1} слишком похожи");
                }
            }

            // Прежние цвета на месте: у существующих узлов шаги не перекрашиваются.
            Assert.AreEqual(new Color(1f, 0.65f, 0.2f), colors[0]);
            Assert.AreEqual(new Color(0.4f, 0.85f, 0.5f), colors[1]);
            Assert.AreEqual(new Color(0.72f, 0.55f, 1f), colors[2]);
            Assert.AreEqual(new Color(1f, 0.55f, 0.78f), colors[3]);
            Assert.AreEqual(new Color(0.95f, 0.9f, 0.35f), colors[4]);
        }

        [Test]
        public void DefaultPalette_AvoidsReservedColors()
        {
            // Коренные части, хват и ошибка не должны путаться с шагами.
            var settings = new KnotVisualSettings();
            var reserved = new[] { settings.standingColor, settings.secondStandingColor, settings.gripColor, settings.errorColor };
            foreach (var color in settings.stepColors)
            {
                foreach (var other in reserved)
                {
                    Assert.Greater(Distance(color, other), 0.12f, $"цвет шага {color} похож на служебный {other}");
                }
            }
        }

        [Test]
        public void EveryKnotInCatalog_HasNoRepeatedStepColors()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>("Assets/_Project/Data/KnotCatalog.asset");
            var settings = new KnotVisualSettings();
            var knots = catalog.Available(KnotMode.Training).Concat(catalog.Available(KnotMode.SelfCheck));
            foreach (var knot in knots)
            {
                var colors = Enumerable.Range(0, knot.steps.Count).Select(settings.SegmentColor).ToArray();
                Assert.AreEqual(colors.Length, colors.Distinct().Count(), $"{knot.displayName}: цвета шагов повторяются");
            }
        }

        private static float Distance(Color a, Color b)
        {
            return Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));
        }

        [Test]
        public void SegmentColor_PaletteRepeatsWhenStepsRunOut()
        {
            var settings = new KnotVisualSettings
            {
                stepColors = new[] { Color.green, Color.blue }
            };
            Assert.AreEqual(Color.green, settings.SegmentColor(2));
            Assert.AreEqual(Color.blue, settings.SegmentColor(3));
        }

        [Test]
        public void SegmentColor_EmptyPaletteFallsBackToRopeColor()
        {
            var settings = new KnotVisualSettings { stepColors = new Color[0] };
            Assert.AreEqual(settings.ropeColor, settings.SegmentColor(1));
        }
    }
}
