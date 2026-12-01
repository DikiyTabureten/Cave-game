using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Концы неактивных прядей: приглушённые маркеры цвета пряди, чтобы было видно, где второй конец.
    /// Если игрок схватил не тот конец, маркер на нём краснеет. Конец неподвижной пряди не отмечен —
    /// он появляется, только когда его схватили по ошибке. Так же появляется хвост ведомой петли.
    /// </summary>
    public sealed class StrandEndsView
    {
        private readonly KnotVisualSettings _settings;
        private readonly GuideStyle _style;
        private readonly float _markerScale;
        private readonly KnotDefinition _knot;
        private readonly List<Strand> _strands = new List<Strand>();
        private readonly List<bool> _fixed = new List<bool>();
        private readonly List<EndMarkerView> _ends = new List<EndMarkerView>();

        /// <param name="markerScale">Во сколько раз крупнее маркер: на телефоне его закрывает палец.</param>
        public StrandEndsView(Transform parent, KnotDefinition knot, Material material, KnotVisualSettings settings,
            GuideStyle style, float markerScale)
        {
            _settings = settings;
            _style = style ?? new GuideStyle();
            _markerScale = markerScale;
            _knot = knot;
            var strands = knot.strands;
            // У одной пряди отмечать нечего, кроме ошибочно схваченного хвоста петли.
            bool hasMovingBight = false;
            foreach (var strand in strands) hasMovingBight |= strand.IsMovingBight;
            if (strands.Count < 2 && !hasMovingBight) return;

            var root = new GameObject("StrandEnds").transform;
            root.SetParent(parent, false);
            foreach (var strand in strands)
            {
                _strands.Add(strand);
                // Середина верёвки — не конец: её точку и изгиб на середине не отмечаем.
                _fixed.Add(strand.fixedOnly || strand.HasSlack || strand.IsMiddleBight);
                _ends.Add(new EndMarkerView(root, $"End{strand.id}", _style, material, KnotGuideView.EndMarkerOrder - 2));
            }
        }

        public void Render(KnotSession session, float pixelsPerUnit)
        {
            bool completed = session.State == KnotSessionState.Completed;
            float diameter = GuideLayout.PixelsToUnits(_style.endDiameter, pixelsPerUnit) * _markerScale;
            for (int i = 0; i < _strands.Count; i++)
            {
                string id = _strands[i].id;
                var end = _ends[i];
                // Конец активной пряди рисует KnotGuideView.
                bool wrong = id == session.WrongStrandId;
                if (completed || !(wrong || (id != session.CurrentStrandId && !_fixed[i])))
                {
                    end.Hide();
                    continue;
                }

                if (wrong) end.Render(session.WrongGrabPosition, diameter, _settings.errorColor, 1f);
                else end.Render(session.StrandEnd(id), diameter, EndColor(id, session.CurrentStepIndex),
                    _settings.inactiveEndAlpha);
            }
        }

        /// <summary>Цвет пряди у её конца: последний пройденный её шаг или коренная часть.</summary>
        private Color EndColor(string strandId, int currentStep)
        {
            for (int i = Mathf.Min(currentStep, _knot.steps.Count) - 1; i >= 0; i--)
            {
                if (_knot.steps[i].strandId == strandId) return _settings.SegmentColor(i);
            }
            bool primary = _knot.PrimaryStrand != null && _knot.PrimaryStrand.id == strandId;
            return KnotRopeView.PartColor(_settings, primary, KnotCrossing.StandingPart);
        }

        public void Hide()
        {
            foreach (var end in _ends) end.Hide();
        }
    }
}
