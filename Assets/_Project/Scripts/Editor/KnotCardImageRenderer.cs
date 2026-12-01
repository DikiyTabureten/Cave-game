using System.Collections.Generic;
using System.IO;
using System.Text;
using CaveGame.Cards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Картинки карточек из игры: каждый узел вкладки «Обучение» в итоговом виде, нарисованный видами игры
    /// (<see cref="KnotCardScene"/>) и переведённый в стиль «тушь + заливка» (<see cref="KnotInkStylizer"/>), снимается ортографической камерой в превью-сцене редактора и сохраняется в PNG
    /// 512×512 с прозрачным фоном. Затем создаётся или обновляется каталог карточек (<see cref="KnotCardCatalogSync"/>).
    /// Вариантов «Проверь себя» нет: их обмотка — след игрока, а сами узлы те же, что в «Обучении».
    /// </summary>
    public static class KnotCardImageRenderer
    {
        public const string Folder = "Assets/_Project/Art/KnotCards/Game";
        public const string CardCatalogPath = "Assets/_Project/Data/KnotCardCatalog.asset";
        public const int ImageSize = 512;
        // Сглаживание: снимаем крупнее и усредняем блоки (MSAA в настройках URP выключен).
        private const int Supersample = 4;

        /// <summary>Идентификатор, который не выводится из имени ассета: варианты одного узла — один knotId.</summary>
        private static readonly Dictionary<string, string> KnotIdOverrides = new Dictionary<string, string>
        {
            { "FigureEightFollowThroughTrace", "figure-eight-follow-through" }
        };

        /// <summary>Название новой записи, если оно отличается от названия узла в игре.</summary>
        private static readonly Dictionary<string, string> TitleOverrides = new Dictionary<string, string>
        {
            // В игре — с пометкой «(перепроверить)», на карточке пометка подсказывала бы ответ.
            { "BunnyEars", "Заячьи уши" }
        };

        [MenuItem("Tools/Cave Game/Render Knot Card Images")]
        public static void RenderAll()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(KnotCatalogBuilder.AssetPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(KnotPrototypeSceneBuilder.MaterialPath);
            if (catalog == null || material == null)
            {
                Debug.LogError("Render Knot Card Images: нет каталога узлов или материала линий. " +
                               "Сначала Tools/Cave Game/Build All Scenes.");
                return;
            }

            Directory.CreateDirectory(Folder);
            var settings = new KnotVisualSettings();
            var art = ArtStyleAssets.CreateOrLoadSettings();
            var (hatch, lay) = KnotStyleAssets.CreateOrLoadMaterials(material);
            var ink = new InkStyle(art.knotInk, hatch, lay);
            var rendered = new List<(KnotDefinition knot, string id, string path)>();
            var ids = new HashSet<string>();
            try
            {
                var knots = catalog.AvailableKnots;
                for (int i = 0; i < knots.Count; i++)
                {
                    var knot = knots[i];
                    string id = KnotIdOf(knot.name);
                    if (!ids.Add(id))
                    {
                        Debug.LogWarning($"Render Knot Card Images: knotId «{id}» уже занят, «{knot.name}» пропущен.");
                        continue;
                    }

                    EditorUtility.DisplayProgressBar("Картинки карточек", knot.displayName, (float)i / knots.Count);
                    string path = $"{Folder}/{id}.png";
                    File.WriteAllBytes(path, Render(knot, material, settings, ImageSize, ink).EncodeToPNG());
                    rendered.Add((knot, id, path));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.Refresh();
            var generated = new List<KnotCardCatalogSync.Generated>();
            foreach (var (knot, id, path) in rendered)
            {
                ConfigureImporter(path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                TitleOverrides.TryGetValue(knot.name, out string title);
                generated.Add(new KnotCardCatalogSync.Generated(id, knot, sprite, title));
            }

            var cards = LoadOrCreateCardCatalog();
            KnotCardCatalogSync.Sync(cards.entries, generated);
            EditorUtility.SetDirty(cards);
            AssetDatabase.SaveAssets();
            Debug.Log($"Картинки карточек: {rendered.Count} шт. в {Folder}, каталог — {CardCatalogPath}");
        }

        /// <summary>Стабильный идентификатор узла из имени ассета: FigureEight → figure-eight.</summary>
        public static string KnotIdOf(string assetName)
        {
            if (KnotIdOverrides.TryGetValue(assetName, out string id)) return id;

            var text = new StringBuilder(assetName.Length + 8);
            for (int i = 0; i < assetName.Length; i++)
            {
                char c = assetName[i];
                if (char.IsUpper(c) && i > 0) text.Append('-');
                text.Append(char.ToLowerInvariant(c));
            }
            return text.ToString();
        }

        /// <summary>Стиль «тушь + заливка» и его материалы.</summary>
        public sealed class InkStyle
        {
            public readonly KnotInkStyle Style;
            public readonly Material Hatch;
            public readonly Material Lay;

            public InkStyle(KnotInkStyle style, Material hatch, Material lay)
            {
                Style = style;
                Hatch = hatch;
                Lay = lay;
            }
        }

        /// <summary>
        /// Снимок итогового узла: квадрат <paramref name="size"/> пикселей, прозрачный фон.
        /// С <paramref name="ink"/> узел рисуется в стиле «тушь + заливка», без него — как в игре.
        /// </summary>
        public static Texture2D Render(KnotDefinition knot, Material material, KnotVisualSettings settings, int size,
            InkStyle ink = null)
        {
            var frame = KnotCardShape.Build(knot, settings).Frame(KnotCardShape.DefaultPadding);
            int big = size * Supersample;

            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(new RenderTextureDescriptor(big, big, RenderTextureFormat.ARGB32, 24)
            {
                sRGB = true,
                msaaSamples = 1
            });
            var previous = RenderTexture.active;
            try
            {
                var root = new GameObject("Knot");
                SceneManager.MoveGameObjectToScene(root, scene);
                KnotCardScene.Build(root.transform, knot, material, settings);
                if (ink != null)
                {
                    KnotInkStylizer.Apply(root.transform, ink.Style, material, ink.Hatch, ink.Lay, frame.height / size);
                }

                var cameraGo = new GameObject("CardCamera");
                SceneManager.MoveGameObjectToScene(cameraGo, scene);
                var camera = cameraGo.AddComponent<Camera>();
                camera.scene = scene;
                camera.orthographic = true;
                camera.orthographicSize = frame.height * 0.5f;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.3f;
                camera.farClipPlane = 100f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.transform.position = new Vector3(frame.center.x, frame.center.y, -10f);
                var data = cameraGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;

                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;

                RenderTexture.active = target;
                var full = new Texture2D(big, big, TextureFormat.RGBA32, false, false);
                full.ReadPixels(new Rect(0, 0, big, big), 0, 0);
                full.Apply();
                var result = Downsample(full, Supersample);
                Object.DestroyImmediate(full);
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.DestroyImmediate(target);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>Усреднение блоков factor×factor с учётом прозрачности: края линий не темнеют.</summary>
        private static Texture2D Downsample(Texture2D source, int factor)
        {
            int size = source.width / factor;
            var pixels = source.GetPixels32();
            var result = new Color32[size * size];
            int stride = source.width;
            float count = factor * factor;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int dy = 0; dy < factor; dy++)
                    {
                        int row = (y * factor + dy) * stride + x * factor;
                        for (int dx = 0; dx < factor; dx++)
                        {
                            var p = pixels[row + dx];
                            r += p.r * p.a;
                            g += p.g * p.a;
                            b += p.b * p.a;
                            a += p.a;
                        }
                    }
                    result[y * size + x] = a <= 0f
                        ? new Color32(0, 0, 0, 0)
                        : new Color32((byte)Mathf.RoundToInt(r / a), (byte)Mathf.RoundToInt(g / a),
                            (byte)Mathf.RoundToInt(b / a), (byte)Mathf.RoundToInt(a / count));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            texture.SetPixels32(result);
            texture.Apply();
            return texture;
        }

        private static void ConfigureImporter(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = ImageSize;
            // Без сжатия: тонкие линии и края «над/под» не мылятся (15 картинок ≈ 15 МБ памяти — решено, что приемлемо).
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static KnotCardCatalog LoadOrCreateCardCatalog()
        {
            var cards = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(CardCatalogPath);
            if (cards != null) return cards;

            cards = ScriptableObject.CreateInstance<KnotCardCatalog>();
            AssetDatabase.CreateAsset(cards, CardCatalogPath);
            return cards;
        }
    }
}
