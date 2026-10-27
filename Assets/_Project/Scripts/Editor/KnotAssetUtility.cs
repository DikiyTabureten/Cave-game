using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    public static class KnotAssetUtility
    {
        public const string PrimaryStrandId = "A";

        /// <summary>
        /// Заполняет узел из одной пряди «A»: коренная часть — её исходное положение, шаги — ход по точкам.
        /// </summary>
        public static void FillSingleStrand(KnotDefinition knot, KnotBuilder.Result built, IReadOnlyList<string> hints,
            float tolerance)
        {
            knot.strands = new List<Strand>
            {
                new Strand { id = PrimaryStrandId, startPath = built.StandingPart }
            };
            knot.crossings = built.Crossings;
            knot.steps = new List<KnotStep>();
            for (int i = 0; i < built.Steps.Count; i++)
            {
                knot.steps.Add(new TraceStep
                {
                    strandId = PrimaryStrandId, hint = hints[i], points = built.Steps[i], tolerance = tolerance
                });
            }
        }

        /// <summary>
        /// Сохраняет свежесгенерированный узел в ассет. Если ассет уже есть — обновляет его на месте,
        /// чтобы не потерять GUID и ссылки из каталога и сцен.
        /// </summary>
        public static KnotDefinition SaveOrUpdate(KnotDefinition fresh, string assetPath)
        {
            string name = fresh.name;
            var existing = AssetDatabase.LoadAssetAtPath<KnotDefinition>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(fresh, existing);
                existing.name = name;
                Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
                Debug.Log($"Узел обновлён: {assetPath}");
                return existing;
            }

            AssetDatabase.CreateAsset(fresh, assetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Узел создан: {assetPath}");
            return fresh;
        }
    }
}
