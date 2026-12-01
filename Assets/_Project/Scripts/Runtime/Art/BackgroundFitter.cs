using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Растягивает спрайт фона так, чтобы он закрывал весь кадр ортографической камеры
    /// при любом соотношении сторон (16:9 на ПК, 19.5:9 на телефоне и т. д.).
    /// Масштаб берётся по большей стороне — фон обрезается по краям, но без полос.
    /// Края фона тёмные (свет фонаря), поэтому обрезка не заметна.
    /// Камера сцены вязки двигается и меняет размер под каждый узел — фон следует за ней.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BackgroundFitter : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;

        private SpriteRenderer _renderer;

        /// <summary>
        /// Масштаб «cover»: спрайт размера <paramref name="spriteSize"/> закрывает кадр
        /// <paramref name="viewSize"/> целиком — по одной оси ровно, по другой с запасом.
        /// </summary>
        public static float CoverScale(Vector2 viewSize, Vector2 spriteSize)
        {
            if (spriteSize.x <= 0f || spriteSize.y <= 0f) return 1f;
            return Mathf.Max(viewSize.x / spriteSize.x, viewSize.y / spriteSize.y);
        }

        private void OnEnable()
        {
            _renderer = GetComponent<SpriteRenderer>();
            Fit();
        }

        // Каждый кадр: камера сцены вязки сдвигается в Update контроллера, фон должен оставаться под ней.
        private void LateUpdate() => Fit();

        private void Fit()
        {
            var cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null || _renderer == null || _renderer.sprite == null) return;

            float viewH = cam.orthographicSize * 2f;
            var view = new Vector2(viewH * cam.aspect, viewH);
            float scale = CoverScale(view, _renderer.sprite.bounds.size);
            transform.localScale = new Vector3(scale, scale, 1f);

            var camPos = cam.transform.position;
            transform.position = new Vector3(camPos.x, camPos.y, transform.position.z);
        }
    }
}
