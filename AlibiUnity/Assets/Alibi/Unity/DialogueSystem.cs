using System;
using Alibi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    // Kutia e dialogut për skenat kinematike: emri i personazhit, teksti me efekt shkrimi dhe butoni «Vazhdo».
    // Klikimi i parë mbaron shkrimin, i dyti kalon te rreshti tjetër. Nëse AutoAdvance është ndezur,
    // rreshti kalon vetë pasi lexohet.
    public sealed class DialogueSystem : MonoBehaviour
    {
        const float CharsPerSecond = 46f;

        public bool AutoAdvance = true;
        public bool IsShowing { get { return box != null && box.gameObject.activeSelf; } }

        RectTransform box;
        Image accentBar;
        Text nameLabel, bodyLabel, hintLabel;
        Image phoneIcon;
        string fullText = "";
        float shownChars;
        float doneAt = -1f;
        Action onDone;

        public void Build(RectTransform parent)
        {
            var card = UI.Card(parent, "Dialogue", new Color(0.05f, 0.06f, 0.08f, 0.93f), Theme.Line2, 14);
            box = card.rectTransform;
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0, 118);
            box.sizeDelta = new Vector2(1240, 172);
            card.gameObject.AddComponent<ClickRelay>().OnClick = Advance;

            accentBar = UI.Panel(box, "Accent", Theme.Gold, 3, false);
            UI.Place(accentBar.rectTransform, 22, 24, 5, 124);

            phoneIcon = UI.Rect(box, "Phone").gameObject.AddComponent<Image>();
            phoneIcon.sprite = Theme.Ring;
            phoneIcon.raycastTarget = false;
            UI.Place(phoneIcon.rectTransform, 44, 24, 22, 22);

            nameLabel = UI.LabelAt(box, "", Theme.Mono, 15, Theme.Gold, 44, 24, 900, 22);
            bodyLabel = UI.LabelAt(box, "", Theme.Serif, 33, Theme.Parchment, 44, 52, 1150, 96);
            bodyLabel.raycastTarget = false;
            hintLabel = UI.LabelAt(box, "Vazhdo ›", Theme.SansSemi, 15, Theme.Muted, 0, 0, 160, 30, TextAnchor.MiddleRight);
            var hr = hintLabel.rectTransform;
            hr.anchorMin = hr.anchorMax = new Vector2(1, 0);
            hr.pivot = new Vector2(1, 0);
            hr.anchoredPosition = new Vector2(-24, 14);
            box.gameObject.SetActive(false);
        }

        public void Show(StoryLine line, Action done)
        {
            onDone = done;
            box.gameObject.SetActive(true);
            bool narration = string.IsNullOrEmpty(line.Speaker);
            Color accent = line.IsPhone ? Theme.Blue : narration ? Theme.Dim : line.Speaker == StoryData.Detective ? Theme.Gold : Theme.Hex(StoryData.ClientColor);
            accentBar.color = accent;
            phoneIcon.gameObject.SetActive(line.IsPhone);
            phoneIcon.color = accent;
            nameLabel.color = accent;
            nameLabel.text = narration ? "" : line.Speaker.ToUpperInvariant();
            UI.Place(nameLabel.rectTransform, line.IsPhone ? 74 : 44, 24, 900, 22);
            bodyLabel.font = narration ? Theme.SerifItalic : Theme.Serif;
            bodyLabel.color = narration ? Theme.Text2 : Theme.Parchment;
            UI.Place(bodyLabel.rectTransform, 44, narration ? 38 : 52, 1150, 96);
            fullText = line.IsPhone ? "«" + line.Text + "»" : line.Text;
            shownChars = 0;
            doneAt = -1f;
            bodyLabel.text = "";
        }

        public void Hide()
        {
            if (box != null) box.gameObject.SetActive(false);
            onDone = null;
        }

        public void Advance()
        {
            if (!IsShowing) return;
            if (shownChars < fullText.Length)
            {
                shownChars = fullText.Length;
                bodyLabel.text = fullText;
                doneAt = Time.unscaledTime;
                return;
            }
            var cb = onDone;
            onDone = null;
            if (cb != null) cb();
        }

        void Update()
        {
            if (!IsShowing) return;
            if (shownChars < fullText.Length)
            {
                shownChars = Mathf.Min(fullText.Length, shownChars + CharsPerSecond * Time.unscaledDeltaTime);
                bodyLabel.text = fullText.Substring(0, (int)shownChars);
                if (shownChars >= fullText.Length) doneAt = Time.unscaledTime;
            }
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            hintLabel.color = Theme.WithAlpha(Theme.Muted, shownChars >= fullText.Length ? pulse : 0.25f);
            if (phoneIcon.gameObject.activeSelf) phoneIcon.rectTransform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 9f));
            if (AutoAdvance && doneAt > 0 && Time.unscaledTime - doneAt > ReadSeconds(fullText)) Advance();
        }

        static float ReadSeconds(string text)
        {
            return Mathf.Clamp(1.3f + text.Length * 0.035f, 1.6f, 4.2f);
        }
    }
}
