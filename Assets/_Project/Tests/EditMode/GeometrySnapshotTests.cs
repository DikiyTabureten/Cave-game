using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Эталонный снимок геометрии готовых узлов: рефакторинг сборки геометрии не должен их менять.
    /// Эталон обновляется только осознанно — меню Tools/Cave Game/Update Geometry Snapshots.
    /// </summary>
    public class GeometrySnapshotTests
    {
        private const float Tolerance = 1e-4f;

        private static IEnumerable<string> KnotNames => KnotGeometrySnapshot.Knots.Select(k => k.name);

        [TestCaseSource(nameof(KnotNames))]
        public void Recipe_MatchesSnapshot(string name)
        {
            var entry = KnotGeometrySnapshot.Knots.Single(k => k.name == name);
            var knot = entry.create();
            try
            {
                AssertSameAsSnapshot(name, KnotGeometrySnapshot.Capture(knot));
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        [TestCaseSource(nameof(KnotNames))]
        public void Asset_MatchesSnapshot(string name)
        {
            var entry = KnotGeometrySnapshot.Knots.Single(k => k.name == name);
            var knot = AssetDatabase.LoadAssetAtPath<KnotDefinition>(entry.assetPath);
            Assert.IsNotNull(knot, $"нет ассета {entry.assetPath}");
            AssertSameAsSnapshot(name, KnotGeometrySnapshot.Capture(knot));
        }

        private static void AssertSameAsSnapshot(string name, string actual)
        {
            string path = KnotGeometrySnapshot.PathOf(name);
            Assert.IsTrue(File.Exists(path), $"нет эталона {path}");
            var expectedLines = Lines(File.ReadAllText(path));
            var actualLines = Lines(actual);

            Assert.AreEqual(expectedLines.Length, actualLines.Length, $"{name}: другое число строк снимка");
            for (int i = 0; i < expectedLines.Length; i++)
            {
                Assert.IsTrue(SameLine(expectedLines[i], actualLines[i]),
                    $"{name}, строка {i + 1}:\n  эталон: {expectedLines[i]}\n  сейчас: {actualLines[i]}");
            }
        }

        private static string[] Lines(string text) =>
            text.Replace("\r", "").Split('\n').Where(l => l.Length > 0).ToArray();

        /// <summary>Слова совпадают, числа — с допуском (в том числе «ключ=число»).</summary>
        private static bool SameLine(string expected, string actual)
        {
            var a = expected.Split(' ');
            var b = actual.Split(' ');
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == b[i]) continue;
                if (!TrySplitNumber(a[i], out string keyA, out float valueA) ||
                    !TrySplitNumber(b[i], out string keyB, out float valueB) ||
                    keyA != keyB || Mathf.Abs(valueA - valueB) > Tolerance) return false;
            }
            return true;
        }

        private static bool TrySplitNumber(string token, out string key, out float value)
        {
            int eq = token.IndexOf('=');
            key = eq >= 0 ? token.Substring(0, eq) : "";
            return float.TryParse(eq >= 0 ? token.Substring(eq + 1) : token, NumberStyles.Float,
                CultureInfo.InvariantCulture, out value);
        }
    }
}
