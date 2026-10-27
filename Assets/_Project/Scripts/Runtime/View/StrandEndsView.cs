using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Концы неактивных прядей: приглушённые кружки, чтобы было видно, где второй конец.
    /// Если игрок схватил не тот конец, кружок на нём краснеет.
    /// </summary>
    public sealed class StrandEndsView
    {
        private readonly KnotVisualSettings _settings;
        private readonly List<Strand> _strands = new List<Strand>();
        private readonly List<SpriteRenderer> _ends = new List<SpriteRenderer>();

        public StrandEndsView(Transform parent, IReadOnlyList<Strand> strands, Material material, KnotVisualSettings settings,
            float diameter)
        {
            _settings = settings;
            if (strands.Count < 2) return;

            var root = new GameObject("StrandEnds").transform;
            root.SetParent(parent, false);
            foreach (var strand in strands)
            {
                if (strand.fixedOnly) continue;
                _strands.Add(strand);
                _ends.Add(KnotGuideView.CreateCircle(root, $"End{strand.id}", material, diameter, KnotRopeView.OverlayOrder + 1));
            }
        }

        public void Render(KnotSession session)
        {
            bool completed = session.State == KnotSessionState.Completed;
            for (int i = 0; i < _strands.Count; i++)
            {
                string id = _strands[i].id;
                var end = _ends[i];
                // Конец активной пряди рисует хват.
                end.enabled = !completed && id != session.CurrentStrandId;
                if (!end.enabled) continue;

                end.transform.localPosition = session.StrandEnd(id);
                Color color = id == session.WrongStrandId ? _settings.errorColor : _settings.gripColor;
                if (id != session.WrongStrandId) color.a *= _settings.inactiveEndAlpha;
                end.color = color;
            }
        }

        public void Hide()
        {
            foreach (var end in _ends) end.enabled = false;
        }
    }
}
