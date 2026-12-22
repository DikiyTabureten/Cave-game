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
                    "Стремя одним концом", "Восьмёрка одним концом", "Восьмёрка-проводник", "Девятка", "Рифовый", "Заячьи уши",
                    "Австрийский проводник", "Стремя", "Прусик", "Австрийский схватывающий", "Палаточный" },
                knots.Select(k => k.displayName).ToArray());
            foreach (var knot in knots)
            {
                Assert.IsTrue(knot.steps.All(s => s is TraceStep || s is FollowStep), knot.displayName);
            }
        }

        [Test]
        public void SelfCheck_ShowsKnotTypesInCatalogOrder()
        {
            var knots = Catalog().Available(KnotMode.SelfCheck);
            CollectionAssert.AreEqual(new[]
            {
                "Стопорный узел", "Крепление к опоре", "Незатягивающаяся петля",
                "Соединение верёвок", "Обвязка предметов", "Соединение верёвок",
                "Соединение верёвок", "Соединение верёвок", "Крепление к опоре",
                "Незатягивающаяся петля", "Незатягивающаяся петля", "Незатягивающаяся петля",
                "Быстроразвязываемая обвязка", "Двойная петля", "Петля в середине верёвки",
                "Крепление к опоре", "Схватывающий узел", "Схватывающий узел", "Регулируемая петля"
            }, knots.Select(k => MainMenuController.KnotType(k.name)).ToArray());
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
            Assert.AreEqual("TautLine", navigator.Current.name);
            Assert.IsFalse(navigator.HasNext);
            Assert.IsFalse(navigator.MoveNext());
        }

        [TestCase("CloveLoops", 0)]
        [TestCase("Prusik", 12)]
        [TestCase("Klemheist", 20)]
        [TestCase("TautLine", 2)]
        public void Expedition_TraceCompletesWithExpectedSupportPasses(string id, int passes)
        {
            var knot = Catalog().Available(KnotMode.Training).Single(k => k.name == id);
            CollectionAssert.IsEmpty(knot.Validate());
            if (id == "CloveLoops")
                CollectionAssert.AreEqual(new[] { true, false, false, true }, knot.crossings.Select(c => c.isOver));
            Assert.AreEqual(passes, knot.crossings.Count(c => c.IsAnchor));
            var session = new KnotSession(knot);
            Assert.IsTrue(session.PointerDown(knot.Trace(0).points[0]));
            foreach (var step in knot.TraceSteps)
            {
                Assert.IsNotEmpty(step.hint);
                foreach (var p in step.points) session.PointerMove(p);
            }
            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }
    }
}
