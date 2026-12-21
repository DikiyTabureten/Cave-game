using System.Collections.Generic;
using System.Linq;
using CaveGame.Cards;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Картинки карточек из игры: итоговая геометрия узла, рамка кадра и обновление каталога карточек.
    /// Файлы здесь не сохраняются.
    /// </summary>
    public class KnotCardImageTests
    {
        private const string CatalogPath = "Assets/_Project/Data/KnotCatalog.asset";

        private static KnotCatalog Catalog => AssetDatabase.LoadAssetAtPath<KnotCatalog>(CatalogPath);

        private static IEnumerable<string> TrainingKnots => Catalog.AvailableKnots.Select(k => k.name);

        private static KnotDefinition Load(string name) => Catalog.AvailableKnots.Single(k => k.name == name);

        [TestCaseSource(nameof(TrainingKnots))]
        public void CardUsesTheGameRopeMesh(string name)
        {
            var root = new GameObject("CardTest");
            try
            {
                KnotCardScene.Build(root.transform, Load(name), null, new KnotVisualSettings());
                using var ink = KnotInkStylizer.ApplyVector(root.transform, null,
                    new KnotCardImageRenderer.InkStyle(new KnotInkStyle(), null, null), .01f);
                var mesh = root.transform.Find("VectorRope").GetComponent<MeshFilter>().sharedMesh;
                Assert.Greater(mesh.vertexCount, 0, name);
                Assert.IsTrue(mesh.colors32.Any(c => c.a > 0));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCaseSource(nameof(TrainingKnots))]
        public void FinalGeometry_BuildsWithoutErrors_AndIsNotEmpty(string name)
        {
            var knot = Load(name);
            var settings = new KnotVisualSettings();

            var shape = KnotCardShape.Build(knot, settings);
            Assert.That(shape.Lines.Count, Is.GreaterThan(0), "нет ни одной линии");
            foreach (var line in shape.Lines)
            {
                Assert.That(line.Points.Count, Is.GreaterThanOrEqualTo(2));
                foreach (var p in line.Points)
                {
                    Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y),
                        "точка не число");
                }
            }
            Assert.That(shape.Max.x - shape.Min.x, Is.GreaterThan(0.1f));
            Assert.That(shape.Max.y - shape.Min.y, Is.GreaterThan(0.1f));

            var root = new GameObject("CardTest");
            try
            {
                KnotCardScene.Build(root.transform, knot, null, settings);
                var lines = root.GetComponentsInChildren<LineRenderer>().Where(l => l.enabled && l.positionCount >= 2).ToList();
                Assert.That(lines.Count, Is.GreaterThan(0), "видами игры ничего не нарисовано");
                Assert.IsFalse(root.GetComponentsInChildren<Canvas>().Any(), "на картинке не должно быть интерфейса");
                Assert.IsFalse(lines.Any(KnotCardScene.IsShadow), "тени перехлёстов на картинке не рисуются");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [TestCaseSource(nameof(TrainingKnots))]
        public void Frame_ContainsAllStrandsAndAnchors(string name)
        {
            var knot = Load(name);
            var settings = new KnotVisualSettings();
            var shape = KnotCardShape.Build(knot, settings);
            var frame = shape.Frame(KnotCardShape.DefaultPadding);

            Assert.AreEqual(frame.width, frame.height, 1e-4f, "кадр квадратный");

            foreach (var strand in knot.strands)
            {
                foreach (var p in strand.startPath) AssertInside(frame, p, $"исходное положение пряди {strand.id}");
            }
            foreach (var chain in new KnotLayout(knot).Chains)
            {
                for (int i = 0; i < chain.Rope.Count; i++) AssertInside(frame, chain.Rope[i], $"прядь {chain.StrandId}");
            }
            foreach (var anchor in knot.anchors)
            {
                anchor.shape.GetBounds(out Vector2 min, out Vector2 max);
                AssertInside(frame, min, $"опора {anchor.id}");
                AssertInside(frame, max, $"опора {anchor.id}");
            }

            // Всё, что на самом деле нарисовали виды игры, тоже в кадре (с половиной толщины линии).
            var root = new GameObject("CardTest");
            try
            {
                KnotCardScene.Build(root.transform, knot, null, settings);
                foreach (var line in root.GetComponentsInChildren<LineRenderer>())
                {
                    if (!line.enabled) continue;
                    float half = line.widthMultiplier * 0.5f;
                    for (int i = 0; i < line.positionCount; i++)
                    {
                        Vector2 p = line.transform.TransformPoint(line.GetPosition(i));
                        var inner = new Rect(frame.xMin + half, frame.yMin + half, frame.width - 2f * half, frame.height - 2f * half);
                        AssertInside(inner, p, line.name);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            // Узел занимает почти весь кадр: по длинной стороне отступ около 8% с каждой стороны.
            float contentSide = Mathf.Max(shape.Max.x - shape.Min.x, shape.Max.y - shape.Min.y);
            Assert.AreEqual(1f - 2f * KnotCardShape.DefaultPadding, contentSide / frame.width, 1e-3f);
            Vector2 center = (shape.Min + shape.Max) * 0.5f;
            Assert.AreEqual(center.x, frame.center.x, 1e-4f, "узел по центру");
            Assert.AreEqual(center.y, frame.center.y, 1e-4f, "узел по центру");
        }

        [TestCaseSource(nameof(TrainingKnots))]
        public void CardFrame_HasCardAspect_AndKnotFillsIt(string name)
        {
            var knot = Load(name);
            var shape = KnotCardShape.Build(knot, new KnotVisualSettings());
            const float aspect = 422f / 132f;
            const float padding = 0.03f;
            const float margin = 0.1f;

            var frame = shape.Frame(padding, aspect, margin);
            Assert.AreEqual(aspect, frame.width / frame.height, 1e-3f, "пропорции места под картинку в карточке");

            Vector2 min = shape.Min - Vector2.one * margin;
            Vector2 max = shape.Max + Vector2.one * margin;
            AssertInside(frame, min, "узел с запасом");
            AssertInside(frame, max, "узел с запасом");

            // По ограничивающей стороне узел занимает кадр без лишних полей: только отступ padding.
            Vector2 size = max - min;
            float fill = Mathf.Max(size.x / frame.width, size.y / frame.height);
            Assert.AreEqual(1f - 2f * padding, fill, 1e-3f);

            Vector2 center = (min + max) * 0.5f;
            Assert.AreEqual(center.x, frame.center.x, 1e-4f, "узел по центру");
            Assert.AreEqual(center.y, frame.center.y, 1e-4f, "узел по центру");
        }

        [Test]
        public void CardImageSize_MatchesCardPictureArea()
        {
            var style = new CardArtStyle();
            Vector2Int size = KnotCardImageRenderer.ImageSizeFor(style);
            Vector2 area = style.cardSize - Vector2.one * (2f * style.picturePadding);
            Assert.AreEqual(KnotCardImageRenderer.ImageWidth, size.x);
            Assert.AreEqual(area.x / area.y, (float)size.x / size.y, 0.02f);
        }

        [Test]
        public void CatalogSync_AddsNewKnots_AsGameImages()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            var sprite = NewSprite();
            try
            {
                var entries = new List<KnotCardEntry>();
                KnotCardCatalogSync.Sync(entries, new[] { new KnotCardCatalogSync.Generated("bowline", knot, sprite, "Булинь") });

                Assert.AreEqual(1, entries.Count);
                Assert.AreEqual("bowline", entries[0].knotId);
                Assert.AreSame(knot, entries[0].knot);
                Assert.AreSame(sprite, entries[0].image);
                Assert.AreEqual(KnotCardImageSource.Game, entries[0].imageSource);
                Assert.AreEqual("Булинь", entries[0].title);
                Assert.IsTrue(entries[0].enabled);
            }
            finally
            {
                Object.DestroyImmediate(knot);
                DestroySprite(sprite);
            }
        }

        [Test]
        public void CatalogSync_Rerun_KeepsManualEdits()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            var webKnot = ScriptableObject.CreateInstance<KnotDefinition>();
            var oldSprite = NewSprite();
            var newSprite = NewSprite();
            var webSprite = NewSprite();
            var otherSprite = NewSprite();
            try
            {
                var entries = new List<KnotCardEntry>
                {
                    // Правки руками: своё название и выключен.
                    new KnotCardEntry
                    {
                        knotId = "bowline", knot = knot, title = "Беседочный", enabled = false,
                        image = oldSprite, imageSource = KnotCardImageSource.Game
                    },
                    // Картинка из интернета.
                    new KnotCardEntry
                    {
                        knotId = "sheet-bend", knot = webKnot, image = webSprite, imageSource = KnotCardImageSource.Web,
                        author = "Автор", license = "CC BY-SA 4.0", sourceUrl = "https://commons.wikimedia.org/x"
                    },
                    // Запись, добавленная руками, узла которой в игре нет.
                    new KnotCardEntry { knotId = "manual", title = "Свой узел", image = otherSprite, imageSource = KnotCardImageSource.Web }
                };

                KnotCardCatalogSync.Sync(entries, new[]
                {
                    new KnotCardCatalogSync.Generated("bowline", knot, newSprite, "Булинь"),
                    new KnotCardCatalogSync.Generated("sheet-bend", webKnot, newSprite, "Шкотовый")
                });

                Assert.AreEqual(3, entries.Count, "записи не дублируются и не удаляются");

                var bowline = entries.Single(e => e.knotId == "bowline");
                Assert.AreEqual("Беседочный", bowline.title);
                Assert.IsFalse(bowline.enabled);
                Assert.AreSame(newSprite, bowline.image, "игровая картинка обновляется");

                var sheetBend = entries.Single(e => e.knotId == "sheet-bend");
                Assert.AreSame(webSprite, sheetBend.image, "картинка из другого источника не затирается");
                Assert.AreEqual(KnotCardImageSource.Web, sheetBend.imageSource);
                Assert.AreEqual("Автор", sheetBend.author);
                Assert.AreEqual("CC BY-SA 4.0", sheetBend.license);
                Assert.AreEqual("https://commons.wikimedia.org/x", sheetBend.sourceUrl);
                Assert.IsNull(sheetBend.title, "название по умолчанию не навязывается существующей записи");

                var manual = entries.Single(e => e.knotId == "manual");
                Assert.AreEqual("Свой узел", manual.title);
                Assert.AreSame(otherSprite, manual.image);
            }
            finally
            {
                Object.DestroyImmediate(knot);
                Object.DestroyImmediate(webKnot);
                DestroySprite(oldSprite);
                DestroySprite(newSprite);
                DestroySprite(webSprite);
                DestroySprite(otherSprite);
            }
        }

        [Test]
        public void CatalogSync_PlaceholderEntry_GetsGameImage()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            var sprite = NewSprite();
            try
            {
                var entries = new List<KnotCardEntry>
                {
                    new KnotCardEntry { knotId = "bowline", imageSource = KnotCardImageSource.Placeholder, enabled = false }
                };
                KnotCardCatalogSync.Sync(entries, new[] { new KnotCardCatalogSync.Generated("bowline", knot, sprite, "Булинь") });

                Assert.AreSame(sprite, entries[0].image);
                Assert.AreSame(knot, entries[0].knot);
                Assert.AreEqual(KnotCardImageSource.Game, entries[0].imageSource);
                Assert.IsFalse(entries[0].enabled, "флаг «включён» остаётся как был");
            }
            finally
            {
                Object.DestroyImmediate(knot);
                DestroySprite(sprite);
            }
        }

        [Test]
        public void KnotId_FromAssetName_IsStableKebabCase()
        {
            Assert.AreEqual("figure-eight", KnotCardImageRenderer.KnotIdOf("FigureEight"));
            Assert.AreEqual("bowline", KnotCardImageRenderer.KnotIdOf("Bowline"));
            // Вариант «Обучения» и вариант «Проверь себя» — один узел.
            Assert.AreEqual("figure-eight-follow-through", KnotCardImageRenderer.KnotIdOf("FigureEightFollowThroughTrace"));
        }

        [Test]
        public void TrainingKnots_HaveUniqueKnotIds()
        {
            var ids = Catalog.AvailableKnots.Select(k => KnotCardImageRenderer.KnotIdOf(k.name)).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
        }

        private static void AssertInside(Rect frame, Vector2 p, string what)
        {
            const float eps = 1e-4f;
            Assert.IsTrue(p.x >= frame.xMin - eps && p.x <= frame.xMax + eps && p.y >= frame.yMin - eps && p.y <= frame.yMax + eps,
                $"{what}: точка {p} вне кадра {frame}");
        }

        private static Sprite NewSprite()
        {
            var texture = new Texture2D(2, 2);
            return Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
        }

        private static void DestroySprite(Sprite sprite)
        {
            Object.DestroyImmediate(sprite.texture);
            Object.DestroyImmediate(sprite);
        }
    }
}
