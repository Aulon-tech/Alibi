using UnityEngine;
using UnityEngine.UI;
using Alibi.Core;

namespace Alibi.Unity
{
    /// <summary>
    /// Ora e rastit: tregon sa kohe ka kaluar qe kur nisi karta, ne formatin mm:ss.
    ///
    /// Eshte komponent i vetevetesishem me qellim: ndertohet mbi nje kanvas te vetin,
    /// keshtu qe BuildTopBar / BuildHud e GameManager-it nuk e prekin kurre dhe nuk
    /// krijohet konflikt ne GameManager.cs. Nis vete kur sheh nje GameSession te ri
    /// dhe ndalet kur sesioni mbaron.
    ///
    /// Si te shtohet (NJE rresht i vetem ne GameManager, pas krijimit te kanvasit):
    ///     gameObject.AddComponent&lt;CaseTimer&gt;();
    /// ose, pa e prekur fare GameManager-in, mund te vihet ne skene nga AlibiSceneEntry.
    ///
    /// Koha mbahet ketu, jo ne Alibi.Core — GameSession mbetet pa Unity.
    /// </summary>
    public sealed class CaseTimer : MonoBehaviour
    {
        const float BarH = 52f;      // njesoj si GameManager.BarH
        const float LeftX = 470f;    // zona bosh e shiritit, djathtas titullit te rastit

        GameManager gm;
        GameSession tracked;         // sesioni qe po matet tani
        float startedAt;             // Time.unscaledTime kur nisi karta
        float frozenAt = -1f;        // koha e ngrire kur mbaroi rasti
        Text label;

        void Start()
        {
            gm = GetComponent<GameManager>();
            if (gm == null) gm = Finder.First<GameManager>();

            var canvas = AlibiFlow.CreateCanvas(transform, "TimerCanvas", 11);
            label = UI.LabelAt(canvas.transform, "", Theme.Mono, 15, Theme.Text2,
                               LeftX, 0, 90, BarH, TextAnchor.MiddleLeft);
            label.raycastTarget = false;
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot     = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(LeftX, 0f);
            rt.sizeDelta = new Vector2(90f, BarH);
        }

        void Update()
        {
            if (gm == null || label == null) return;

            var s = gm.Session;
            if (s == null) { label.text = ""; return; }

            // Sesion i ri (nisje ose Restart) — rifillo oren.
            if (!ReferenceEquals(s, tracked))
            {
                tracked   = s;
                startedAt = Time.unscaledTime;
                frozenAt  = -1f;
            }

            // Rasti mbaroi — ngrije oren ne vleren e fundit.
            if (s.IsOver)
            {
                if (frozenAt < 0f) frozenAt = Time.unscaledTime - startedAt;
                label.text = Format(frozenAt);
                label.color = Theme.Muted;
                return;
            }

            label.color = Theme.Text2;
            label.text = Format(Time.unscaledTime - startedAt);
        }

        static string Format(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int total = Mathf.FloorToInt(seconds);
            int m = total / 60;
            int sec = total % 60;
            return (m < 10 ? "0" : "") + m + ":" + (sec < 10 ? "0" : "") + sec;
        }
    }
}
