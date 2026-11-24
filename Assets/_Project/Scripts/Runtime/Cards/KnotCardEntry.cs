using System;
using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>Откуда взята картинка карточки.</summary>
    public enum KnotCardImageSource
    {
        /// <summary>Снимок итогового узла из самой игры.</summary>
        Game,
        /// <summary>Картинка из интернета (нужны автор, лицензия, ссылка).</summary>
        Web,
        /// <summary>Заглушка: картинки пока нет.</summary>
        Placeholder,
    }

    /// <summary>
    /// Запись каталога карточек: один узел. Узел опознаётся по стабильному <see cref="knotId"/>,
    /// а не по имени ассета или индексу — на него опирается статистика.
    /// </summary>
    [Serializable]
    public class KnotCardEntry
    {
        [Tooltip("Стабильный идентификатор узла: на него опирается статистика. Не менять после выпуска.")]
        public string knotId;

        [Tooltip("Ассет узла (необязательно): из него берётся название, если своё не задано.")]
        public KnotDefinition knot;

        [Tooltip("Название на карточке. Пусто — название узла.")]
        public string title;

        public Sprite image;
        public KnotCardImageSource imageSource = KnotCardImageSource.Game;

        [Header("Для картинок из интернета")]
        public string author;
        public string license;
        public string sourceUrl;

        [Tooltip("Включён в режим «Карточки».")]
        public bool enabled = true;

        /// <summary>Название на карточке: своё, иначе название узла, иначе идентификатор.</summary>
        public string Title
        {
            get
            {
                if (!string.IsNullOrEmpty(title)) return title;
                if (knot != null && !string.IsNullOrEmpty(knot.displayName)) return knot.displayName;
                return knotId;
            }
        }

        /// <summary>Узел может попасть в раунд «Узнай узел»: включён, с идентификатором и картинкой.</summary>
        public bool IsPlayable => enabled && !string.IsNullOrEmpty(knotId) && image != null;
    }
}
