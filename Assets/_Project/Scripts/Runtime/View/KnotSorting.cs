using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Порядок отрисовки (sortingOrder) верёвки и опор. Снизу вверх:
    /// обводка верёвки → верёвка (в том числе участки ПОД опорами) → опоры →
    /// в каждом перехлёсте тень и верхний участок (в том числе участки НАД опорами) → направляющая и хват.
    /// </summary>
    public static class KnotSorting
    {
        public const int OutlineOrder = 0;
        public const int RopeOrder = 1;

        // Опора лежит между верёвкой и перехлёстами; её сдвиг слоя не выводит её из этого промежутка.
        private const int AnchorBaseOrder = 5;
        private const int AnchorMinOrder = RopeOrder + 2;
        private const int CrossingBaseOrder = 10;
        private const int AnchorMaxOrder = CrossingBaseOrder - 1;

        /// <summary>Выше всех перехлёстов: направляющая, хват и концы прядей.</summary>
        public const int OverlayOrder = 1000;

        /// <summary>
        /// Слой тени i-го перехлёста; верхний участок — на 2 выше. Промежуточные слои (+1, +3) — для пряди,
        /// идущей рядом: её тень и верхний участок ложатся между тенями и верхними участками главной.
        /// </summary>
        public static int CrossingShadowOrder(int index) => CrossingBaseOrder + index * 4;

        /// <summary>Слой верхнего участка i-го перехлёста.</summary>
        public static int CrossingTopOrder(int index) => CrossingShadowOrder(index) + 2;

        public static int AnchorOrder(AnchorDefinition anchor)
        {
            return Mathf.Clamp(AnchorBaseOrder + anchor.layer, AnchorMinOrder, AnchorMaxOrder);
        }

        /// <summary>Обводка опоры — сразу под ней.</summary>
        public static int AnchorOutlineOrder(AnchorDefinition anchor) => AnchorOrder(anchor) - 1;

        /// <summary>
        /// Слой участка верёвки там, где она проходит через опору. Под опорой — обычный слой верёвки,
        /// над ней — слой верхнего участка перехлёста с номером <paramref name="drawIndex"/>.
        /// </summary>
        public static int AnchorPassOrder(bool isOver, int drawIndex) => isOver ? CrossingTopOrder(drawIndex) : RopeOrder;
    }
}
