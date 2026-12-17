using System;
using Alibi.Core;
using UnityEngine;

namespace Alibi.Unity
{
    // Zërat e lojës, të gjithë të krijuar me kod (AudioClip.Create) — pa skedarë audio.
    //
    //   Ambienti i vilës: ora e murit (tik-tak) + era jashtë, në cikël të qetë.
    //   Pyetja:           dy nota të buta kur bëhet një pyetje.
    //   Kontradikta:      tingull i ulët, disonant, me dridhje — «diçka nuk shkon».
    //   E vërtetuar:      tri nota që ngjiten (zile) — dikush doli jashtë dyshimit.
    //   Akuza:            fitore = arpexh madhor që ngjitet; humbje = nota që zbresin, minor, me goditje të ulët.
    public sealed class GameAudio : MonoBehaviour
    {
        const int Rate = 22050;
        const float OutcomeDelay = 0.3f; // rezultati dëgjohet pas zërit të pyetjes, jo mbi të

        AudioSource wind, clock, cue, outcome;
        AudioClip question, contradiction, verified, win, lose;

        public static GameAudio Create(Transform parent, Camera listenerCamera)
        {
            // Pa AudioListener aktiv nuk dëgjohet asgjë (njësoj si te LabController).
            var listener = FindAnyObjectByType<AudioListener>();
            if ((listener == null || !listener.isActiveAndEnabled) && listenerCamera != null)
                listenerCamera.gameObject.AddComponent<AudioListener>();

            var go = new GameObject("GameAudio");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<GameAudio>();
            try
            {
                a.Build();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Alibi: zërat procedurale nuk u krijuan: " + e.Message);
            }
            return a;
        }

        AudioSource Source(bool loop, float volume)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.volume = volume;
            s.spatialBlend = 0f;
            return s;
        }

        void Build()
        {
            wind = Source(true, 0.16f);
            clock = Source(true, 0.12f);
            cue = Source(false, 0.5f);
            outcome = Source(false, 0.6f);

            wind.clip = Wind();
            clock.clip = ClockTicking();
            question = QuestionClip();
            contradiction = Contradiction();
            verified = Verified();
            win = Win();
            lose = Lose();

            wind.Play();
            clock.Play();
        }

        // ───────────── API për GameManager ─────────────

        public void SetAmbient(bool on)
        {
            if (wind == null || clock == null) return;
            if (on) { if (!wind.isPlaying) wind.Play(); if (!clock.isPlaying) clock.Play(); }
            else { wind.Stop(); clock.Stop(); }
        }

        // Pyetja e pranuar: zëri i pyetjes, pastaj rezultati (kontradiktë / i vërtetuar).
        public void Question(AskOutcome o)
        {
            if (cue != null && question != null) cue.PlayOneShot(question);
            Outcome(o, OutcomeDelay);
        }

        // Rezultati pa zërin e pyetjes (p.sh. laboratori i Kartës 5).
        public void Outcome(AskOutcome o, float delay = 0f)
        {
            if (o == null || outcome == null) return;
            AudioClip clip = null;
            if (o.Conflict != null) clip = contradiction;            // kontradikta ka përparësi
            else if (o.NewlyCleared.Count > 0) clip = verified;
            if (clip == null) return;
            outcome.Stop();
            outcome.clip = clip;
            if (delay > 0f) outcome.PlayDelayed(delay);
            else outcome.Play();
        }

        public void Accusation(bool won)
        {
            if (outcome == null) return;
            outcome.Stop();
            outcome.clip = won ? win : lose;
            outcome.volume = 0.75f;
            outcome.Play();
            // Ambienti ulet pak pas akuzës, që tingulli i fundit të dëgjohet qartë.
            if (wind != null) wind.volume = 0.08f;
            if (clock != null) clock.volume = 0.06f;
        }

        // Rasti rifillon: volumet kthehen si në fillim.
        public void ResetRound()
        {
            if (wind != null) wind.volume = 0.16f;
            if (clock != null) clock.volume = 0.12f;
            if (outcome != null) { outcome.Stop(); outcome.volume = 0.6f; }
        }

        // ───────────── krijimi i tingujve ─────────────

        static AudioClip Make(string name, float[] d)
        {
            float peak = 0.0001f;
            for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            float k = 0.85f / peak;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
            var clip = AudioClip.Create(name, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        static float Sin(float hz, float t) { return Mathf.Sin(2f * Mathf.PI * hz * t); }

        // Notë zileje: themelorja + harmonikë të lehta, me sulm të shpejtë dhe shuarje eksponenciale.
        static void Bell(float[] d, float start, float hz, float length, float gain)
        {
            int s0 = (int)(start * Rate), n = (int)(length * Rate);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 4.5f / length);
                d[s0 + i] += gain * env * (Sin(hz, t) + 0.35f * Sin(hz * 2f, t) + 0.12f * Sin(hz * 3f, t));
            }
        }

        // Era: zhurmë e filtruar me shtytje të ngadalta; fundi bashkohet me fillimin që cikli të mos kërcasë.
        static AudioClip Wind()
        {
            var rng = new System.Random(11);
            var d = new float[Rate * 12];
            float lp1 = 0, lp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp1 += (n - lp1) * 0.06f;
                lp2 += (lp1 - lp2) * 0.06f;
                float gust = 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 6f) + 0.15f * Mathf.Sin(2f * Mathf.PI * t / 2.4f + 1.3f);
                d[i] = lp2 * gust;
            }
            int x = Rate;
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                d[d.Length - x + i] = d[d.Length - x + i] * (1 - k) + d[i] * k;
            }
            return Make("Wind", d);
        }

        // Ora e murit: «tik» në 0 s, «tak» më i ulët në 1 s; cikli 2 s.
        static AudioClip ClockTicking()
        {
            var rng = new System.Random(5);
            var d = new float[Rate * 2];
            Tick(d, 0f, 2400f, rng);
            Tick(d, 1f, 1700f, rng);
            return Make("ClockTick", d);
        }

        static void Tick(float[] d, float start, float hz, System.Random rng)
        {
            int s0 = (int)(start * Rate), n = (int)(0.04f * Rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 160f);
                float noise = (float)(rng.NextDouble() * 2 - 1);
                d[s0 + i] += env * (0.6f * Sin(hz, t) + 0.4f * noise);
            }
        }

        // Pyetja: dy nota të buta (La4 → Mi5).
        static AudioClip QuestionClip()
        {
            var d = new float[(int)(Rate * 0.5f)];
            Bell(d, 0f, 440f, 0.3f, 0.6f);
            Bell(d, 0.11f, 659.3f, 0.35f, 0.6f);
            return Make("Question", d);
        }

        // Kontradikta: dy tone të ulëta gjysmë toni larg (disonancë) me dridhje dhe goditje.
        static AudioClip Contradiction()
        {
            var d = new float[(int)(Rate * 0.7f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 3.2f);
                float trem = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 11f * t);
                // valë «katrore» e butë: harmonikët tek 1, 3, 5
                float a = Sin(185f, t) + Sin(555f, t) / 3f + Sin(925f, t) / 5f;
                float b = Sin(196f, t) + Sin(588f, t) / 3f + Sin(980f, t) / 5f;
                float thump = Mathf.Exp(-t * 25f) * Sin(70f, t) * 1.2f;
                d[i] = env * trem * 0.5f * (a + b) + thump;
            }
            return Make("Contradiction", d);
        }

        // E vërtetuar: Do5 → Mi5 → Sol5 që ngjiten, të ndritshme.
        static AudioClip Verified()
        {
            var d = new float[(int)(Rate * 0.9f)];
            Bell(d, 0f, 523.3f, 0.5f, 0.55f);
            Bell(d, 0.09f, 659.3f, 0.5f, 0.55f);
            Bell(d, 0.18f, 784f, 0.6f, 0.6f);
            return Make("Verified", d);
        }

        // Fitore: arpexh Do madhor (Do5 Mi5 Sol5 Do6), pastaj akordi i plotë.
        static AudioClip Win()
        {
            var d = new float[(int)(Rate * 2.2f)];
            float[] notes = { 523.3f, 659.3f, 784f, 1046.5f };
            for (int i = 0; i < notes.Length; i++) Bell(d, i * 0.12f, notes[i], 0.5f, 0.5f);
            foreach (var hz in new[] { 523.3f, 659.3f, 784f, 1046.5f }) Bell(d, 0.55f, hz, 1.6f, 0.32f);
            return Make("Win", d);
        }

        // Humbje: Sol4 → Fa4 → Mi♭4 → Do4 që zbresin, me goditje të ulët në fund.
        static AudioClip Lose()
        {
            var d = new float[(int)(Rate * 2.2f)];
            float[] notes = { 392f, 349.2f, 311.1f, 261.6f };
            for (int i = 0; i < notes.Length; i++) Bell(d, i * 0.26f, notes[i], i == notes.Length - 1 ? 1.3f : 0.45f, 0.5f);
            int s0 = (int)(0.78f * Rate);
            for (int i = 0; s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[s0 + i] += 0.9f * Mathf.Exp(-t * 6f) * Sin(65f, t);
            }
            return Make("Lose", d);
        }
    }
}
