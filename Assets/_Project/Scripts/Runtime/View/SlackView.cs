using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Слабина при вязке серединой верёвки (<see cref="Strand.slackToStrandId"/>): прямая от точки середины, которую
    /// тянет игрок, до второй коренной. Лежит под уложенной верёвкой, цвет — как у коренной части.
    /// </summary>
    public sealed class SlackView
    {
        private readonly List<(Strand strand, LineRenderer outline, LineRenderer line)> _slacks =
            new List<(Strand, LineRenderer, LineRenderer)>();
        private Vector3[] _positions = new Vector3[4];

        public SlackView(Transform parent, KnotDefinition knot, Material material, KnotVisualSettings settings)
        {
            Transform root = null;
            foreach (var strand in knot.strands)
            {
                if (!strand.HasSlack) continue;
                if (root == null)
                {
                    root = new GameObject("Slack").transform;
                    root.SetParent(parent, false);
                }

                bool primary = knot.PrimaryStrand == strand;
                var outline = LineFactory.Create(root, $"Slack{strand.id}_Outline", material,
                    settings.ropeWidth * settings.outlineScale, settings.outlineColor, KnotSorting.OutlineOrder);
                var line = LineFactory.Create(root, $"Slack{strand.id}", material, settings.ropeWidth,
                    KnotRopeView.PartColor(settings, primary, KnotCrossing.StandingPart), KnotSorting.OutlineOrder);
                _slacks.Add((strand, outline, line));
            }
        }

        public void Render(KnotSession session)
        {
            foreach (var (strand, outline, line) in _slacks)
            {
                var slack = session.State == KnotSessionState.Completed
                    ? null
                    : MiddleOfRope.Slack(session.Strands, strand, session.StrandEnd(strand.id), session.Rope);
                bool visible = slack != null && Vector2.Distance(slack[0], slack[1]) > 0.01f;
                outline.enabled = line.enabled = visible;
                if (!visible) continue;

                LineFactory.SetPoints(outline, slack, ref _positions);
                LineFactory.SetPoints(line, slack, ref _positions);
            }
        }
    }
}
