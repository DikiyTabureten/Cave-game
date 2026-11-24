using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Эталонный снимок геометрии узлов: точки всех прядей по шагам, перехлёсты и то, как они рисуются
    /// (какой участок сверху, где, какой длины). Нужен, чтобы рефакторинг сборки геометрии не менял готовые узлы:
    /// тест сравнивает свежий снимок с сохранённым. Обновлять эталон — только осознанно, меню
    /// <c>Tools/Cave Game/Update Geometry Snapshots</c>.
    /// </summary>
    public static class KnotGeometrySnapshot
    {
        public const string Folder = "Assets/_Project/Tests/EditMode/Snapshots";

        /// <summary>Узлы под эталоном: имя файла, рецепт и ассет.</summary>
        public static readonly (string name, Func<KnotDefinition> create, string assetPath)[] Knots =
        {
            ("FigureEight", FigureEightRecipe.CreateDefinition, FigureEightRecipe.AssetPath),
            ("TwoHalfHitches", () => TwoHalfHitchesRecipe.CreateDefinition(TwoHalfHitchesRecipe.DefaultTailLength),
                TwoHalfHitchesRecipe.AssetPath),
            ("TwoHalfHitchesWrap", () => TwoHalfHitchesWrapRecipe.CreateDefinition(TwoHalfHitchesRecipe.DefaultTailLength),
                TwoHalfHitchesWrapRecipe.AssetPath),
            ("Bowline", BowlineRecipe.CreateDefinition, BowlineRecipe.AssetPath),
            ("CounterFigureEight", () => CounterFigureEightRecipe.CreateDefinition(), CounterFigureEightRecipe.AssetPath),
            ("FigureEightFollowThrough", FigureEightFollowThroughRecipe.CreateDefinition, FigureEightFollowThroughRecipe.AssetPath),
            ("SquareKnot", SquareKnotRecipe.CreateDefinition, SquareKnotRecipe.AssetPath),
            ("SheetBend", SheetBendRecipe.CreateDefinition, SheetBendRecipe.AssetPath),
            ("DoubleSheetBend", SheetBendRecipe.CreateDoubleDefinition, SheetBendRecipe.DoubleAssetPath),
            ("Grapevine", GrapevineRecipe.CreateDefinition, GrapevineRecipe.AssetPath),
            ("GrapevineWrap", GrapevineRecipe.CreateWrapDefinition, GrapevineRecipe.WrapAssetPath),
            ("CloveHitch", CloveHitchRecipe.CreateDefinition, CloveHitchRecipe.AssetPath),
            ("FigureEightFollowThroughTrace", () => FigureEightFollowThroughTraceRecipe.CreateDefinition(),
                FigureEightFollowThroughTraceRecipe.AssetPath),
            ("FigureEightBight", FigureEightBightRecipe.CreateDefinition, FigureEightBightRecipe.AssetPath),
            ("FigureNine", FigureNineRecipe.CreateDefinition, FigureNineRecipe.AssetPath),
            ("ReefKnotSingleEnd", () => ReefKnotSingleEndRecipe.CreateDefinition(), ReefKnotSingleEndRecipe.AssetPath),
            ("BunnyEars", () => BunnyEarsRecipe.CreateDefinition(), BunnyEarsRecipe.AssetPath),
            ("AlpineButterfly", () => AlpineButterflyRecipe.CreateDefinition(), AlpineButterflyRecipe.AssetPath)
        };

        public static string PathOf(string name) => $"{Folder}/{name}.txt";

        /// <summary>Снимок геометрии узла: одна строка — одна запись, числа с пятью знаками.</summary>
        public static string Capture(KnotDefinition knot)
        {
            var text = new StringBuilder();
            text.AppendLine($"knot {knot.name}");

            foreach (var strand in knot.strands)
            {
                text.AppendLine($"strand {strand.id} fixed={Flag(strand.fixedOnly)} bight={Flag(strand.isBight)}");
                // Середина верёвки: строки есть только у таких прядей, эталон остальных узлов не меняется.
                if (strand.HasSlack) text.AppendLine($"slack to={strand.slackToStrandId}");
                if (strand.IsMiddleBight)
                {
                    var source = strand.middleOf;
                    text.AppendLine($"middle of={source.strandId} step={source.stepIndex} from={F(source.from)} to={F(source.to)}");
                }
                AppendPoints(text, strand.startPath);
            }

            var geometry = new KnotGeometry(knot);
            for (int i = 0; i < knot.steps.Count; i++)
            {
                var step = knot.steps[i];
                text.AppendLine($"step {i} {step.GetType().Name} {step.strandId}");
                AppendPoints(text, geometry.Segment(i));
            }

            foreach (var c in knot.crossings)
            {
                text.AppendLine($"crossing step={c.stepIndex} d={F(c.distance)} over={Flag(c.isOver)} " +
                                $"other={c.otherStepIndex} otherStrand={knot.OtherStrandOf(c)} " +
                                $"anchor={c.anchorId ?? ""} otherD={F(c.otherDistance)} " +
                                $"at {F(c.position.x)} {F(c.position.y)}");
            }

            var layout = new KnotLayout(knot);
            var settings = new KnotVisualSettings();
            foreach (var draw in layout.DrawableCrossings(knot, settings.crossingHalfLength, settings.ropeWidth))
            {
                text.AppendLine($"draw strand={draw.UpperStrandId} upperStep={draw.UpperStep} upper={F(draw.UpperDistance)} " +
                                $"moving={F(draw.MovingDistance)} half={F(draw.HalfLength)}");
            }

            return text.ToString();
        }

        [MenuItem("Tools/Cave Game/Update Geometry Snapshots")]
        public static void UpdateAll()
        {
            Directory.CreateDirectory(Folder);
            foreach (var (name, create, _) in Knots)
            {
                var knot = create();
                File.WriteAllText(PathOf(name), Capture(knot), new UTF8Encoding(false));
                UnityEngine.Object.DestroyImmediate(knot);
            }
            AssetDatabase.Refresh();
            Debug.Log($"Эталон геометрии узлов обновлён: {Folder}");
        }

        private static void AppendPoints(StringBuilder text, IReadOnlyList<Vector2> points)
        {
            foreach (var p in points) text.AppendLine($"p {F(p.x)} {F(p.y)}");
        }

        private static string Flag(bool value) => value ? "1" : "0";

        private static string F(float value) => value.ToString("F5", CultureInfo.InvariantCulture);
    }
}
