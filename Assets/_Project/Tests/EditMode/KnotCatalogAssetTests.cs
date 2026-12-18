using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace CaveGame.Tests
{
    /// <summary>Каталог в проекте: что лежит во вкладках меню.</summary>
    public class KnotCatalogAssetTests
    {
        private const string CatalogPath = "Assets/_Project/Data/KnotCatalog.asset";

        private static KnotCatalog Catalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, "каталог не найден: пересоберите его через Tools/Cave Game/Create Knot Catalog");
            return catalog;
        }

        [Test]
        public void Training_IsTiedAlongDashedPath_WithoutWraps()
        {
            var knots = Catalog().Available(KnotMode.Training);
            CollectionAssert.AreEqual(
                new[] { "Восьмёрка (концом)", "Штык", "Булинь", "Встречная восьмёрка", "Прямой", "Шкотовый", "Брамшкотовый", "Грейпвайн",
                    "Стремя одним концом", "Восьмёрка одним концом", "Восьмёрка-проводник", "Девятка", "Рифовый", "Заячьи уши (перепроверить)",
                    "Австрийский проводник" },
                knots.Select(k => k.displayName).ToArray());
            foreach (var knot in knots)
            {
                Assert.IsTrue(knot.steps.All(s => s is TraceStep || s is FollowStep), knot.displayName);
            }
        }

        [Test]
        public void AllTrainingKnots_HaveSeparateFreeMode()
        {
            var catalog = Catalog();
            var training = catalog.Available(KnotMode.Training);
            var check = catalog.Available(KnotMode.SelfCheck);
            CollectionAssert.AreEqual(training, check);
            foreach (var knot in check)
            {
                Assert.IsTrue(catalog.IsFree(KnotMode.SelfCheck, knot));
                Assert.IsFalse(catalog.IsFree(KnotMode.Training, knot));
            }
        }

        [Test]
        public void SelfCheck_EndsAfterLastFreeKnot()
        {
            var knots = Catalog().Available(KnotMode.SelfCheck);
            var navigator = new KnotNavigator(knots, knots.Count - 1);
            Assert.AreEqual("AlpineButterfly", navigator.Current.name);
            Assert.IsFalse(navigator.HasNext);
            Assert.IsFalse(navigator.MoveNext());
        }
    }
}
