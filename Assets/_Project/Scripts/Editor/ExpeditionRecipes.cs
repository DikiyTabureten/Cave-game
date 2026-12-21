using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    // Плоские учебные развёртки. Для замкнутого шнура начинаем и заканчиваем
    // у нижней петли, чтобы можно было проследить обе ветви одним движением.
    public static class ExpeditionRecipes
    {
        private static Vector2 P(float x, float y) => new Vector2(x, y);

        private sealed class Route
        {
            private readonly Vector2[] _start;
            private readonly List<Vector2[]> _steps = new List<Vector2[]>();
            private readonly List<bool[]> _layers = new List<bool[]>();
            private readonly List<string> _hints = new List<string>();
            private readonly List<AnchorDefinition> _anchors = new List<AnchorDefinition>();

            public Route(Vector2 a, Vector2 b, AnchorDefinition support = null)
            {
                _start = new[] { a, (a + b) / 2, b };
                if (support != null) _anchors.Add(support);
            }

            // + проход сверху, - снизу, в порядке движения по шагу.
            public void Step(string hint, string layers, params Vector2[] points)
            {
                _steps.Add(points);
                _hints.Add(hint);
                _layers.Add(System.Array.ConvertAll(layers.ToCharArray(), c => c == '+'));
            }

            public KnotDefinition Build(string id, string title, string description)
            {
                var layout = KnotBuilder.Build(_start, _steps, .05f, _layers, _anchors);
                var knot = ScriptableObject.CreateInstance<KnotDefinition>();
                knot.name = id;
                knot.displayName = title;
                knot.description = description;
                knot.anchors = _anchors;
                knot.useTraceHints = true;
                KnotAssetUtility.FillSingleStrand(knot, layout, _hints, .3f);
                return knot;
            }
        }

        public static KnotDefinition CloveLoops()
        {
            // Два одинаково направленных колышка, правая петля за левой.
            var r = new Route(P(-6, -.9f), P(-2.6f, -.9f));
            r.Step("Сделай левую петлю и вернись к нижней ветви.", "+",
                P(-1.4f,-.9f), P(-.3f,-.7f), P(.48f,.65f), P(-.3f,1.9f),
                P(-1.72f,1.55f), P(-1.85f,.25f), P(-1.32f,-1.45f));
            r.Step("Уведи перемычку вниз и начни вторую петлю.", "",
                P(-.7f,-2.14f), P(.62f,-2.14f), P(1.48f,-1.35f), P(1.92f,.3f));
            r.Step("Заверни в ту же сторону. Совмести просветы петель.", "--",
                P(1.65f,1.6f), P(.32f,1.92f), P(-.54f,.65f), P(.22f,-.69f));
            r.Step("Пересеки правую ветвь у основания петли.", "+", P(1,-.9f), P(2.15f,-.9f));
            r.Step("Выведи конец вправо.", "", P(3.1f,-.9f), P(5,-.9f));
            return r.Build("CloveLoops","Стремя","Две петли складываются в стремя. Общий просвет предназначен для опоры. Тот же узел можно завязать одним концом.");
        }

        public static KnotDefinition Prusik() => Symmetric(true);
        public static KnotDefinition CowHitch() => Symmetric(false);

        private static KnotDefinition Symmetric(bool prusik)
        {
            int turns = prusik ? 3 : 1;
            var support = AnchorDefinition.Segment("support", prusik ? AnchorKind.Rope : AnchorKind.Post,
                P(-5,0), P(5,0), prusik ? .28f : .45f);
            var r = new Route(P(-.52f,-3.65f), P(-.52f,-1.7f), support);
            // Наружная перемычка огибает две внутренние ветви.
            for (int i = 0; i < turns; i++)
            {
                float x = -.52f - i * 1.18f;
                r.Step($"Обведи опору слева. Виток {i + 1} из {turns}.", "-+",
                    P(x,-.34f), P(x,.56f), P(x-.31f,.88f), P(x-.62f,.56f), P(x-.62f,-.35f));
                if (i + 1 < turns)
                    r.Step("Сместись влево к следующему витку.", "",
                        P(x-.9f,-.7f), P(x-1.18f,-.35f));
            }
            float edge = 1.14f + (turns - 1) * 1.18f;
            r.Step("Проведи перемычку вправо через левую ветвь.", "+",
                P(-edge,-.92f), P(-edge*.7f,-1.32f), P(.1f,-1.45f), P(edge*.7f,-1.32f), P(edge,-.92f));
            for (int i = 0; i < turns; i++)
            {
                float x = edge - i*1.18f;
                r.Step($"Обведи опору справа к центру. Виток {i+1} из {turns}.", "+-",
                    P(x,.52f), P(x-.31f,.88f), P(x-.62f,.56f), P(x-.62f,-.35f));
                if (i + 1 < turns)
                    r.Step("Сместись к центру для следующего витка.", "",
                        P(x-.9f,-.7f), P(x-1.18f,-.35f));
            }
            r.Step("Проведи правую ветвь через перемычку.", "-", P(.52f,-1), P(.52f,-1.94f));
            r.Step("Потяни петлю вниз и вернись к началу шнура.", "",
                P(.52f,-3.55f), P(.2f,-4), P(-.28f,-3.96f), P(-.47f,-3.76f));
            return prusik
                ? r.Build("Prusik","Прусик","Схватывающий узел Прусика. На схеме три симметричных витка с каждой стороны центральной пары ветвей.")
                : r.Build("CowHitch","Коровий узел","Петля охватывает опору. Две ветви выходят рядом из-под поперечной перемычки.");
        }

        public static KnotDefinition TautLine()
        {
            var r = new Route(P(-7,0), P(-1,0), TwoHalfHitchesRecipe.CreateBar());
            r.Step("Обогни колышек и вернись ниже оттяжки.", "-+",
                P(.52f,0), P(1.12f,-.48f), P(.52f,-1), P(-1,-1));
            r.Step("Первый виток внутри большой петли, к колышку.", "+-",
                P(-2.4f,-.87f), P(-2.9f,-.45f), P(-2.86f,.55f), P(-2.48f,.77f),
                P(-2.15f,.46f), P(-2.13f,-.32f), P(-1.79f,-.55f));
            r.Step("Повтори оборот ближе к колышку.", "+-",
                P(-1.3f,-.32f), P(-1.28f,.48f), P(-.94f,.7f),
                P(-.63f,.44f), P(-.67f,-.54f));
            r.Step("Переведи конец наружу и сделай последний полуштык.", "++-+",
                P(-.69f,-1.34f), P(-1.27f,-1.96f), P(-3.3f,-1.82f), P(-4.84f,-1.15f),
                P(-5.3f,-.35f), P(-5.2f,.64f), P(-4.68f,.9f), P(-4.25f,.54f),
                P(-4.23f,-.61f), P(-4.28f,-1.99f));
            r.Step("Вытяни хвост вниз.", "", P(-4.5f,-2.62f), P(-5.1f,-3.34f));
            return r.Build("TautLine","Палаточный","Регулируемая оттяжка тента. Два оборота внутри большой петли и один полуштык снаружи.");
        }

        public static KnotDefinition Klemheist()
        {
            var r = new Route(P(2.34f,-5.7f), P(2.34f,-3.92f),
                AnchorDefinition.Segment("rope", AnchorKind.Rope, P(0,-5), P(0,5), .32f));
            // Обе ветви петли идут по соседним дорожкам одной спирали.
            // Чередуем узкую и широкую дуги на противоположных краях.
            for (int i = 0; i < 5; i++)
            {
                float y = -2f + i*1.2f;
                var arc = new List<Vector2>();
                if (i == 0) arc.AddRange(new[] { P(2.31f,-2.46f), P(1.86f,-2.04f) });
                arc.AddRange(new[] { P(.31f,y), P(-.36f,y), P(-.65f,y+.15f),
                    P(-.36f,y+.33f), P(.4f,y+.33f) });
                if (i < 4) arc.AddRange(new[] { P(1.06f,y+.46f), P(1.22f,y+.8f), P(.99f,y+1.12f) });
                r.Step($"Обведи верёвку снизу вверх. Виток {i+1} из 5.", "+-", arc.ToArray());
            }
            r.Step("Обведи нижнюю ветвь и вернись вверх по правому краю.", "+-",
                P(1.43f,3.04f), P(1.68f,2.4f), P(1.65f,.4f), P(1.63f,-1.7f),
                P(1.64f,-3.18f), P(2.2f,-3.53f), P(3.13f,-3.28f), P(3.34f,-2.6f),
                P(3.3f,.6f), P(3.25f,2.89f), P(2.77f,3.5f), P(1.72f,3.61f));
            for (int i = 4; i >= 0; i--)
            {
                float y = -2f + i*1.2f;
                var arc = new List<Vector2> { P(.32f,y+.60f), P(-.71f,y+.6f), P(-1.16f,y+.38f),
                    P(-1.15f,y-.14f), P(-.74f,y-.29f), P(.24f,y-.3f) };
                if (i > 0) arc.Add(P(.61f,y-.45f));
                r.Step($"Вернись по соседней дорожке. Виток {5-i} из 5.", "-+", arc.ToArray());
            }
            r.Step("Проведи вторую ветвь в нижнюю петлю.", "-+",
                P(1.05f,-2.38f), P(1.88f,-2.67f), P(1.99f,-3.21f), P(1.96f,-3.91f));
            r.Step("Выведи петлю вниз к началу шнура.", "",
                P(1.94f,-5.34f), P(2.04f,-5.74f), P(2.26f,-5.8f));
            return r.Build("Klemheist","Австрийский схватывающий",
                "Витки двойного шнура идут в одну сторону. Длинная петля охватывает выходящие ветви. Это не австрийский проводник.");
        }

        public static IEnumerable<KnotDefinition> Assets(bool rebuild = false)
        {
            foreach (var create in new System.Func<KnotDefinition>[]
                     { CloveLoops, Prusik, Klemheist, TautLine, CowHitch })
            {
                string path = $"Assets/_Project/Data/Knots/{create.Method.Name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<KnotDefinition>(path);
                yield return !rebuild && existing != null ? existing : KnotAssetUtility.SaveOrUpdate(create(), path);
            }
        }

        [MenuItem("Tools/Cave Game/Update Expedition Knots")]
        public static void UpdateAssets() => KnotCatalogBuilder.Build(true);
    }
}
