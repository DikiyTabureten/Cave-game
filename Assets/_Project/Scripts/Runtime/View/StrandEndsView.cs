using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Концы неактивных прядей: приглушённые кружки, чтобы было видно, где второй конец.
    /// Если игрок схватил не тот конец, кружок на нём краснеет. Конец неподвижной пряди кружком не отмечен —
    /// он появляется, только когда его схватили по ошибке. Так же появляется хвост ведомой петли.
    /// </summary>
    public sealed class StrandEndsView
    {
        private readonly KnotVisualSettings _settings;
        private readonly List<Strand> _strands = new List<Strand>();
        private readonly List<bool> _fixed = new List<bool>();
        private readonly List<SpriteRenderer> _ends = new List<SpriteRenderer>();

        public StrandEndsView(Transform parent, IReadOnlyList<Strand> strands, Material material, KnotVisualSettings settings,
            float diameter)
        {
            _settings = settings;
            // У одной пряди отмечать нечего, кроме ошибочно схваченного хвоста петли.
            bool hasMovingBight = false;
            foreach (var strand in strands) hasMovingBight |= strand.IsMovingBight;
            if (strands.Count < 2 && !hasMovingBight) return;

            var root = new GameObject("StrandEnds").transform;
            root.SetParent(parent, false);
            foreach (var strand in strands)
            {
                _strands.Add(strand);
                // Середина верёвки — не конец: её точку и изгиб на середине кружком не отмечаем.
                _fixed.Add(strand.fixedOnly || strand.HasSlack || strand.IsMiddleBight);
                _ends.Add(KnotGuideView.CreateCircle(root, $"End{strand.id}", material, diameter, KnotSorting.OverlayOrder + 1));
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
                bool wrong = id == session.WrongStrandId;
                end.enabled = !completed && (wrong || (id != session.CurrentStrandId && !_fixed[i]));
                if (!end.enabled) continue;

                end.transform.localPosition = wrong ? session.WrongGrabPosition : session.StrandEnd(id);
                Color color = wrong ? _settings.errorColor : _settings.gripColor;
                if (!wrong) color.a *= _settings.inactiveEndAlpha;
                end.color = color;
            }
        }

        public void Hide()
        {
            foreach (var end in _ends) end.enabled = false;
        }
    }
}
