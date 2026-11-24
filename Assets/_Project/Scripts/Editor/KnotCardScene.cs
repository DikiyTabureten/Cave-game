using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Итоговый узел для картинки карточки, нарисованный теми же видами, что в игре: опоры, верёвка всех прядей
    /// с перехлёстами, повтор пути. Узел показан завязанным. Пунктира пути, хвата, концов прядей, подсказок,
    /// интерфейса и теней перехлёстов нет.
    /// </summary>
    public static class KnotCardScene
    {
        public static void Build(Transform parent, KnotDefinition knot, Material material, KnotVisualSettings settings)
        {
            var layout = new KnotLayout(knot);
            if (knot.HasAnchors) new KnotAnchorView(parent, knot.anchors, material, settings);
            var ropeView = new KnotRopeView(parent, knot, layout, material, settings);

            for (int i = 0; i < knot.steps.Count; i++)
            {
                switch (knot.steps[i])
                {
                    case FollowStep _:
                        new FollowStrandView(parent, knot, i, layout, ropeView, material, settings).Render(float.MaxValue);
                        break;
                    case WrapStep _:
                        // След обмотки — это след игрока: без прохождения его нет. Такие узлы есть только в «Проверь себя».
                        throw new System.NotSupportedException(
                            $"«{knot.displayName}»: шаг {i + 1} — обмотка, итоговую картинку без прохождения не построить.");
                }
            }

            // Слабина середины верёвки в завязанном узле не рисуется (SlackView прячет её после завершения).
            ropeView.Render(new KnotProgress(knot.steps.Count, 0f, completed: true));
            HideShadows(parent);
        }

        /// <summary>
        /// Тень перехлёста: линия «CrossingN_Shadow» («…_Shadow2» у второго уха) или ветвь двойной тени внутри такого объекта.
        /// </summary>
        public static bool IsShadow(LineRenderer line)
        {
            if (line.name.Contains("_Shadow")) return true;
            var parent = line.transform.parent;
            return parent != null && parent.name.Contains("_Shadow");
        }

        /// <summary>
        /// Тени перехлёстов на картинке не нужны: в игре они сливаются с тёмным фоном, а на светлой карточке
        /// выглядят тёмными штрихами поперёк нижней верёвки.
        /// </summary>
        private static void HideShadows(Transform parent)
        {
            foreach (var line in parent.GetComponentsInChildren<LineRenderer>())
            {
                if (IsShadow(line)) line.enabled = false;
            }
        }
    }
}
