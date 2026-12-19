using System;
using Alibi.Core;
using UnityEngine;

namespace Alibi.Unity
{
    // «Shiko rastin»: dosja që lojtari mund ta hapë në çdo moment të hetimit, që të mos harrojë
    // kush vdiq, ku, kur, dhe çfarë tha familja që e thirri detektivin (fjalët vijnë nga StoryData).
    public static class CaseFile
    {
        public static void Build(Transform overlay, CaseDefinition c, Action close)
        {
            var card = Panels.ParchmentCard(overlay, "CaseFile");
            var root = card.transform;
            float w = 900, pad = 40, iw = w - pad * 2, iy = 32;

            UI.LabelAt(root, "DOSJA E RASTIT" + (string.IsNullOrEmpty(c.Kicker) ? "" : "  ·  " + c.Kicker), Theme.Mono, 13, Theme.ParchMuted, pad, iy, iw - 170, 18);
            string stamp = c.Type == CaseType.Vrasja ? "VRASJE" : c.Type == CaseType.Vjedhja ? "VJEDHJE" : "SABOTIM";
            Panels.Stamp(root, stamp, Theme.Hex("#A3352C"), w - pad - 150, iy);
            iy += 24;
            UI.LabelAt(root, c.Title, Theme.Serif, 38, Theme.ParchInk, pad, iy, iw - 170, 46);
            iy += 56;

            // Çfarë ndodhi: kush, ku, kur
            UI.LabelAt(root, "ÇFARË NDODHI", Theme.Mono, 12, Theme.ParchMuted, pad, iy, iw, 16);
            iy += 20;
            iy += Panels.Paragraph(root, c.Premise, Theme.SerifItalic, 22, Theme.ParchInk, pad, iy, iw) + 12;

            string[][] facts =
            {
                new[] { "VENDI I KRIMIT", c.Rooms[c.CrimeRoom].Name },
                new[] { "ORA E KRIMIT", c.CrimeTimeKnown ? c.Hours[c.CrimeTime] : "E panjohur" },
                new[] { "KËRKOHET", c.CrimeTimeKnown ? "Personi, i provuar" : "Personi dhe ora" }
            };
            float fw = (iw - 2 * 10) / 3f;
            for (int i = 0; i < facts.Length; i++)
            {
                var box = UI.Panel(root, "Fact", new Color(1, 1, 1, 0.35f), 8, false);
                UI.Border(box.transform, new Color(0.16f, 0.13f, 0.09f, 0.2f), 8);
                UI.Place(box.rectTransform, pad + i * (fw + 10), iy, fw, 58);
                UI.LabelAt(box.transform, facts[i][0], Theme.Mono, 10, Theme.ParchMuted, 12, 9, fw - 20, 16);
                UI.LabelAt(box.transform, facts[i][1], Theme.SansSemi, 17, Theme.ParchInk, 12, 27, fw - 20, 26);
            }
            iy += 58 + 20;

            // Fjalët e atyre që e thirrën detektivin, dhe dosja e rastit brenda historisë
            var beat = c.CardNumber > 0 ? StoryData.BeatBefore(c.CardNumber) : null;
            if (beat != null)
            {
                bool header = false;
                foreach (var scene in beat.Scenes)
                {
                    foreach (var line in scene.Lines)
                    {
                        if (line.Speaker != StoryData.Client && !line.IsPhone) continue;
                        if (!header)
                        {
                            UI.LabelAt(root, "ÇFARË NA THA FAMILJA DUSHKU", Theme.Mono, 12, Theme.ParchMuted, pad, iy, iw, 16);
                            iy += 22;
                            header = true;
                        }
                        var quote = UI.Panel(root, "Quote", new Color(1f, 1f, 1f, 0.38f), 10, false);
                        var bar = UI.Panel(quote.transform, "Bar", Theme.Hex(StoryData.ClientColor), 3, false);
                        UI.Place(bar.rectTransform, 12, 12, 4, 10);
                        string who = line.IsPhone ? line.Speaker : StoryData.Client;
                        UI.LabelAt(quote.transform, who.ToUpperInvariant(), Theme.Mono, 11, Theme.Hex(StoryData.ClientColor), 26, 10, iw - 40, 16);
                        float qh = Panels.Paragraph(quote.transform, "«" + line.Text + "»", Theme.SerifItalic, 20, Theme.ParchInk, 26, 30, iw - 40);
                        float boxH = 30 + qh + 12;
                        UI.Place(quote.rectTransform, pad, iy, iw, boxH);
                        UI.Place(bar.rectTransform, 12, 12, 4, boxH - 24);
                        iy += boxH + 8;
                    }
                    if (scene.Kind == StorySceneKind.CaseCard && !string.IsNullOrEmpty(scene.CardStory))
                    {
                        iy += 8;
                        UI.LabelAt(root, "SHËNIMET E DETEKTIVIT", Theme.Mono, 12, Theme.ParchMuted, pad, iy, iw, 16);
                        iy += 20;
                        iy += Panels.Paragraph(root, scene.CardStory, Theme.Sans, 17, Theme.ParchInk, pad, iy, iw) + 10;
                    }
                }
            }

            iy += 12;
            var back = UI.Button(root, "Kthehu te hetimi", BtnStyle.Parchment, () => close(), 17, 10);
            UI.Place(back.Rect, pad, iy, 220, 50);
            iy += 50 + 30;
            Panels.Center(card.rectTransform, w, iy);
            const float maxH = 1000;
            if (iy > maxH)
            {
                float s = maxH / iy;
                card.rectTransform.localScale = new Vector3(s, s, 1);
            }
        }
    }

    // Pulson lehtë për disa sekonda, që lojtari ta vërejë butonin kur hyn në rast.
    public sealed class AttentionPulse : MonoBehaviour
    {
        public float Seconds = 8f;
        float t;

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (t >= Seconds)
            {
                transform.localScale = Vector3.one;
                Destroy(this);
                return;
            }
            float s = 1f + 0.06f * Mathf.Abs(Mathf.Sin(t * 3.2f));
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
