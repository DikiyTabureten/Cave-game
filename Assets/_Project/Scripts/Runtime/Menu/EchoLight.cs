using UnityEngine;
using UnityEngine.UI;

namespace CaveGame
{
    // Координаты фонаря и рюкзака на иллюстрации BaseCamp в рамке 1600 × 900.
    public sealed class EchoLight : MaskableGraphic
    {
        public bool Backpack;
        private float _age;

        private void Update()
        {
            if (_age >= 1) return;
            _age += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float strength = Mathf.SmoothStep(0, 1, _age * 2);
            var lamp = new Vector2(1252, -372);
            if (Backpack)
            {
                var beam = new Color(1, .9f, .55f, .48f * strength);
                mesh.AddVert(lamp, beam, Vector2.zero);
                beam.a = 0;
                mesh.AddVert(new Vector2(1200, -780), beam, Vector2.zero);
                mesh.AddVert(new Vector2(1520, -740), beam, Vector2.zero);
                mesh.AddTriangle(0, 1, 2);
                Glow(mesh, new Vector2(1347, -696), 165, .44f * strength);
            }
            Glow(mesh, lamp, 105, .6f * strength);
            Glow(mesh, lamp, 16, strength);
        }

        private static void Glow(VertexHelper mesh, Vector2 center, float radius, float opacity)
        {
            int start = mesh.currentVertCount;
            Color tint = new Color(1, .87f, .45f, opacity);
            mesh.AddVert(center, tint, Vector2.zero);
            tint.a = 0;
            for (int i = 0; i < 40; i++)
            {
                float angle = i * Mathf.PI / 20;
                mesh.AddVert(center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 40);
            }
        }
    }
}
