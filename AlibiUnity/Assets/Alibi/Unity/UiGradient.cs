using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    /// <summary>
    /// Gradient vertikal mbi tekstin e UI-se, i bere me ngjyrat e vertex-eve.
    /// Perdoret per titullin ALIBI: krem lart, ari ne mes, ari i erret poshte.
    /// Pa asset dhe pa shader — vetem mesh-i qe nxjerr vete komponenti Text.
    ///
    /// Kujdes: Text.color shumezohet mbi kete gradient, prandaj teksti duhet
    /// lene i bardhe qe ngjyrat te dalin si jane.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UiGradient : BaseMeshEffect
    {
        // Pikat e gradientit, nga lart poshte.
        public Color32[] Stops =
        {
            new Color32(0xFC, 0xE8, 0xB3, 0xFF),
            new Color32(0xD4, 0xAF, 0x37, 0xFF),
            new Color32(0xA8, 0x79, 0x1F, 0xFF),
            new Color32(0xE8, 0xC8, 0x7A, 0xFF),
        };

        public float[] Offsets = { 0f, 0.40f, 0.80f, 1f };

        static readonly List<UIVertex> Buf = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null || vh.currentVertCount == 0) return;

            Buf.Clear();
            vh.GetUIVertexStream(Buf);
            if (Buf.Count == 0) return;

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < Buf.Count; i++)
            {
                float y = Buf[i].position.y;
                if (y < min) min = y;
                if (y > max) max = y;
            }

            float span = max - min;
            if (span < 0.0001f) span = 0.0001f;

            for (int i = 0; i < Buf.Count; i++)
            {
                var v = Buf[i];
                float t = 1f - (v.position.y - min) / span;   // 0 = lart
                v.color = Sample(t);
                Buf[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(Buf);
        }

        Color32 Sample(float t)
        {
            if (Stops == null || Stops.Length == 0) return new Color32(255, 255, 255, 255);
            if (Offsets == null || Offsets.Length != Stops.Length) return Stops[0];

            if (t <= Offsets[0]) return Stops[0];

            for (int i = 1; i < Stops.Length; i++)
            {
                if (t > Offsets[i]) continue;
                float a = Offsets[i - 1], b = Offsets[i];
                float k = (b - a) > 0.0001f ? (t - a) / (b - a) : 0f;
                return Color32.Lerp(Stops[i - 1], Stops[i], k);
            }

            return Stops[Stops.Length - 1];
        }
    }
}
