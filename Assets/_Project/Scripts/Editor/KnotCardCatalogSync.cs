using System.Collections.Generic;
using CaveGame.Cards;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Обновляет записи каталога карточек по свежим картинкам из игры. Ручные правки не затираются:
    /// название, флаг «включён», картинка из другого источника (Web) и её авторство остаются как есть;
    /// записи, которых нет среди сгенерированных, не удаляются.
    /// </summary>
    public static class KnotCardCatalogSync
    {
        /// <summary>Картинка узла, только что снятая из игры.</summary>
        public readonly struct Generated
        {
            public readonly string KnotId;
            public readonly KnotDefinition Knot;
            public readonly Sprite Image;
            /// <summary>Название для новой записи; null — название узла.</summary>
            public readonly string DefaultTitle;

            public Generated(string knotId, KnotDefinition knot, Sprite image, string defaultTitle = null)
            {
                KnotId = knotId;
                Knot = knot;
                Image = image;
                DefaultTitle = defaultTitle;
            }
        }

        public static void Sync(List<KnotCardEntry> entries, IEnumerable<Generated> generated)
        {
            foreach (var item in generated)
            {
                var entry = Find(entries, item);
                if (entry == null)
                {
                    entries.Add(new KnotCardEntry
                    {
                        knotId = item.KnotId,
                        knot = item.Knot,
                        title = item.DefaultTitle,
                        image = item.Image,
                        imageSource = KnotCardImageSource.Game,
                        enabled = true
                    });
                    continue;
                }

                if (string.IsNullOrEmpty(entry.knotId)) entry.knotId = item.KnotId;
                if (entry.knot == null) entry.knot = item.Knot;

                switch (entry.imageSource)
                {
                    case KnotCardImageSource.Game:
                        entry.image = item.Image;
                        break;
                    case KnotCardImageSource.Placeholder:
                        // Заглушка ждала картинку — теперь она есть.
                        entry.image = item.Image;
                        entry.imageSource = KnotCardImageSource.Game;
                        break;
                    // Web — картинку выбрали руками, не трогаем.
                }
            }
        }

        private static KnotCardEntry Find(List<KnotCardEntry> entries, Generated item)
        {
            foreach (var entry in entries)
            {
                if (entry.knotId == item.KnotId) return entry;
            }
            foreach (var entry in entries)
            {
                if (item.Knot != null && entry.knot == item.Knot) return entry;
            }
            return null;
        }
    }
}
