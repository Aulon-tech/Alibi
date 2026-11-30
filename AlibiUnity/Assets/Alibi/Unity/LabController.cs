using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    // Laboratori i Kartës 5: gjurmët e mbledhura dërgohen, rezultati vjen pas 3 minutash reale.
    //  · Lojtari vazhdon hetimin ndërkohë (pyet, ecën, mbledh gjurmë të tjera).
    //  · Çdo dërgesë ka orën e vet prej 3 minutash; në shirit shfaqet ajo që mbaron e para.
    //  · Kur vjen rezultati: njoftim me zë, gjurmët me emër bëhen fakte në deduksion.
    public sealed class LabController : MonoBehaviour
    {
        sealed class Batch
        {
            public List<int> Ids;
            public float Due;
        }

        readonly List<Batch> batches = new List<Batch>();
        GameManager gm;
        RectTransform host;
        Text label;
        AudioSource audioSource;
        AudioClip chime;
        int lastShownSecond = -1;

        public bool Busy { get { return batches.Count > 0; } }

        public float Remaining
        {
            get
            {
                float best = float.MaxValue;
                foreach (var b in batches) best = Mathf.Min(best, b.Due - Time.unscaledTime);
                return batches.Count == 0 ? 0f : Mathf.Max(0f, best);
            }
        }

        public void Init(GameManager manager, Transform canvas, float barHeight)
        {
            gm = manager;
            host = UI.Rect(canvas, "LabTimer");
            host.anchorMin = host.anchorMax = new Vector2(0.5f, 1f);
            host.pivot = new Vector2(0.5f, 1f);
            host.anchoredPosition = new Vector2(0, -(barHeight - 40f) * 0.5f);
            host.sizeDelta = new Vector2(250, 40);
            var bg = UI.Card(host, "Bg", new Color(0.12f, 0.08f, 0.3f, 0.92f), new Color(0.62f, 0.52f, 1f, 0.9f), 12);
            UI.Stretch(bg.rectTransform, 0, 0, 0, 0);
            bg.raycastTarget = false;
            label = UI.Label(host, "", Theme.Mono, 16, new Color(0.9f, 0.86f, 1f), TextAnchor.MiddleCenter);
            UI.Stretch(label.rectTransform, 8, 0, 8, 0);
            label.raycastTarget = false;
            host.gameObject.SetActive(false);

            // pa AudioListener aktiv, zëri i njoftimit nuk dëgjohet
            var listener = FindAnyObjectByType<AudioListener>();
            if ((listener == null || !listener.isActiveAndEnabled) && gm.Rig != null && gm.Rig.Cam != null)
                gm.Rig.Cam.gameObject.AddComponent<AudioListener>();

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            chime = BuildChime();
        }

        // Dërgon të gjitha gjurmët e mbledhura që s'janë analizuar ende. Kthen sa u dërguan.
        public int Send()
        {
            if (gm == null || gm.Session == null) return 0;
            var ids = gm.Session.SendToLab();
            if (ids.Count == 0) return 0;
            float seconds = gm.Session.Case.LabSeconds > 0 ? gm.Session.Case.LabSeconds : 180f;
            batches.Add(new Batch { Ids = ids, Due = Time.unscaledTime + seconds });
            lastShownSecond = -1;
            UpdateLabel();
            return ids.Count;
        }

        public void ResetAll()
        {
            batches.Clear();
            lastShownSecond = -1;
            if (host != null) host.gameObject.SetActive(false);
        }

        public static string Format(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        void Update()
        {
            if (gm == null) return;
            if (batches.Count > 0 && gm.Session != null && gm.Session.IsOver) ResetAll();
            for (int i = batches.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < batches[i].Due) continue;
                var b = batches[i];
                batches.RemoveAt(i);
                var outcome = gm.Session.CompleteLab(b.Ids);
                if (audioSource != null && chime != null) audioSource.PlayOneShot(chime, 0.8f);
                gm.OnLabResult(outcome);
            }
            UpdateLabel();
        }

        void UpdateLabel()
        {
            if (host == null) return;
            bool show = batches.Count > 0;
            if (host.gameObject.activeSelf != show) host.gameObject.SetActive(show);
            if (!show) return;
            int sec = Mathf.CeilToInt(Remaining);
            if (sec == lastShownSecond) return;
            lastShownSecond = sec;
            label.text = "Laboratori: " + Format(Remaining) + (batches.Count > 1 ? "  (+" + (batches.Count - 1) + ")" : "");
        }

        // Tingull i shkurtër me dy nota (pa skedarë audio).
        static AudioClip BuildChime()
        {
            const int rate = 44100;
            float dur = 0.9f;
            int n = (int)(rate * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = t < 0.28f ? 880f : 1318.5f;
                float local = t < 0.28f ? t : t - 0.28f;
                float env = Mathf.Exp(-local * 6f) * Mathf.Clamp01(local * 200f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.45f;
            }
            var clip = AudioClip.Create("LabChime", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
