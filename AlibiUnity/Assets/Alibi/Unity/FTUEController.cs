// FTUEController.cs — tutoriali interaktiv i Kartes 1 (spotlight + shenim + pritje e veprimit)
// Cdo hap: 1) ndriçohet nje gje  2) shenim i shkurter  3) pritet veprimi i sakte
//          4) loja reagon, shenimi tregon nje rresht ✓  5) pauze e shkurter, pastaj hapi tjeter.
// UI ndertohet ne kod (pa prefab). Skripti i hapave eshte ne TutorialKarta1.cs.
// GameManager/MainMenuController/Panels regjistrojne objektivat me Register() dhe RegisterWorld(),
// dhe lajmerojne veprimet me NotifyAction().

using System;
using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Alibi.Unity
{
    public partial class FTUEController : MonoBehaviour
    {
        // ═══════════════════════════════════════════════════════════
        //  REGJISTRIMI
        // ═══════════════════════════════════════════════════════════

        static readonly Dictionary<string, RectTransform> targets = new Dictionary<string, RectTransform>();
        static readonly Dictionary<string, Transform> worldTargets = new Dictionary<string, Transform>();

        public static void Register(string key, RectTransform rt)
        {
            if (rt) targets[key] = rt;
        }

        public static void RegisterWorld(string key, Transform t)
        {
            if (t) worldTargets[key] = t;
        }

        public static void Unregister(string key) { targets.Remove(key); }
        public static void ClearTargets() { targets.Clear(); worldTargets.Clear(); }

        internal static RectTransform Target(string key)
        {
            RectTransform rt;
            return targets.TryGetValue(key, out rt) && rt != null && rt.gameObject.activeInHierarchy ? rt : null;
        }

        internal static Transform WorldTarget(string key)
        {
            Transform t;
            return key != null && worldTargets.TryGetValue(key, out t) && t != null ? t : null;
        }

        // ═══════════════════════════════════════════════════════════
        //  VEPRIMET
        // ═══════════════════════════════════════════════════════════

        static FTUEController active;

        public static void NotifyAction(string action)
        {
            if (active != null && active.running) active.OnAction(action);
        }

        public static bool IsRunning { get { return active != null && active.running; } }

        // True ne hapat Info (per kompatibilitet me kodin e vjeter).
        public static bool BlockWorldInput
        {
            get { return IsRunning && active.state == State.Waiting && active.Current.Gate == Gate.Info; }
        }

        // A lejohet marrja ne pyetje e ketij personi tani? Nese jo, shenimi dridhet.
        public static bool AllowSuspect(string suspectId)
        {
            if (!IsRunning) return true;
            var s = active.Current;
            if (s != null && s.Suspect == suspectId) return true;
            active.Shake("Tani jo. Ndiq shigjetën e artë.");
            return false;
        }

        // ═══════════════════════════════════════════════════════════
        //  RUAJTJA
        // ═══════════════════════════════════════════════════════════

        public const string PrefDone = "alibi_tutorial_k1_done";
        const string PrefMenuOld = "alibi_ftue_menu";
        const string PrefCard1Old = "alibi_ftue_card1";

        public static bool TutorialDone { get { return PlayerPrefs.GetInt(PrefDone, 0) == 1; } }

        // «Si luhet» e ndez kete: Karta 1 hapet ne modalitet tutoriali edhe nese eshte bere me pare.
        public static bool ReplayRequested;
        // Hapi 1 u krye ne meny: karta vazhdon nga hapi 2.
        static bool cameFromMenu;

        public static void ResetFTUE()
        {
            PlayerPrefs.DeleteKey(PrefMenuOld);
            PlayerPrefs.DeleteKey(PrefCard1Old);
            PlayerPrefs.DeleteKey(PrefDone);
            PlayerPrefs.Save();
        }

        static void SaveDone()
        {
            PlayerPrefs.SetInt(PrefDone, 1);
            PlayerPrefs.Save();
        }

        public static bool ShouldRunCard1(CaseDefinition c)
        {
            return c != null && c.CardNumber == 1 && (ReplayRequested || !TutorialDone);
        }

        // ═══════════════════════════════════════════════════════════
        //  HAPAT
        // ═══════════════════════════════════════════════════════════

        enum Gate { Info, Move, Notify }

        sealed class Step
        {
            public string Title, Body, Done;
            public string[] Targets;        // objektivat UI (bashkimi i tyre ndriçohet)
            public string World;            // objektiv 3D (fener ne dysheme)
            public string Path;             // pikat ne dysheme deri te ky objektiv (dera)
            public string MiniRoom;         // dhoma qe pulson ne harten e vogel
            public string RoomRing;         // unaze rreth dyshemese se dhomes
            public Gate Gate = Gate.Notify;
            public string Action;           // per Gate.Notify
            public float Hold = 0.8f;       // pauza pas suksesit
            public string[] Keys;           // tastet qe vizatohen ne shenim
            public bool NoDim;              // hap 3D: pa errësim, shenimi poshte ne mes
            public string Suspect;          // kush mund te merret ne pyetje gjate ketij hapi
            public string NeedPanel;        // duhet paneli i pyetjeve hapur me kete person
            public bool NeedAsking;         // ...dhe ne tab-in e pyetjeve
            public bool NeedBoard;          // duhet tabela e deduksionit hapur
            public bool NeedEvidence;       // duhet tab-i i dosjes hapur
            public bool NeedAccusation;     // duhet paneli i akuzes hapur
            public string NeedRoom;         // duhet kjo dhome e zgjedhur (karta e dhomes)
            public int ReturnTo = -1;       // numri i hapit ku kthehemi nese kushti bie
            public string Finish;           // etiketa e butonit (p.sh. «Përfundo»)
            public Func<GameManager, bool> Already;      // kushti eshte plotesuar tashme
            public bool AlreadyOnlyResume;               // Already vlen vetem kur rikthehemi
            public Func<GameManager, bool> SkipIf;
            public Action<GameManager> OnEnter;          // nuk thirret kur rikthehemi
            public Action<GameManager> AfterDone;
        }

        enum State { Waiting, Success, Leaving }

        Step[] steps;
        int idx;
        bool running;
        bool menuOnly;
        State state;
        float stateTime;
        float stepStart;
        Vector3 moveStart;
        bool moveArmed;
        int resumeUntil = -1;          // gjate rikthimit: deri ne cilin hap anashkalojme ato te kryera
        GameManager gm;
        Action onDone;

        Step Current { get { return steps != null && idx >= 0 && idx < steps.Length ? steps[idx] : null; } }

        // ═══════════════════════════════════════════════════════════
        //  API
        // ═══════════════════════════════════════════════════════════

        // Hapi 1 ne meny («Vazhdo»). Nuk niset nese tutoriali eshte bere.
        public static FTUEController StartMenu(Action done = null)
        {
            if (TutorialDone) { if (done != null) done(); return null; }
            var c = Create(done);
            c.menuOnly = true;
            c.Begin(0);
            return c;
        }

        // Hapat 2–56 brenda Kartes 1. Thirret kur shfaqet permbledhja e rastit.
        public static FTUEController StartCard1(GameManager manager, Action done = null)
        {
            var c = Create(done);
            c.gm = manager;
            ReplayRequested = false;
            cameFromMenu = false;
            c.Begin(1);
            return c;
        }

        static FTUEController Create(Action done)
        {
            if (active != null) active.Teardown();
            var go = new GameObject("FTUEController");
            var ctrl = go.AddComponent<FTUEController>();
            ctrl.onDone = done;
            ctrl.steps = DefineSteps();
            ctrl.BuildUI();
            active = ctrl;
            return ctrl;
        }

        void Begin(int start)
        {
            running = true;
            idx = start - 1;
            NextStep(false);
        }

        public void Skip()
        {
            SaveDone();
            running = false;
            Teardown();
            if (onDone != null) onDone();
        }

        public void Stop()
        {
            running = false;
            Teardown();
        }

        // ═══════════════════════════════════════════════════════════
        //  RRJEDHA E HAPAVE
        // ═══════════════════════════════════════════════════════════

        void NextStep(bool resuming)
        {
            idx++;
            if (menuOnly && idx >= 1)
            {
                // Karta 1 hapet; pjesa tjeter vazhdon atje nga hapi 2.
                cameFromMenu = true;
                running = false;
                Teardown();
                if (onDone != null) onDone();
                return;
            }
            if (idx >= steps.Length) { Finish(); return; }
            var s = Current;
            if (s.SkipIf != null && gm != null && s.SkipIf(gm)) { NextStep(resuming); return; }
            if (!resuming && s.OnEnter != null && gm != null) s.OnEnter(gm);
            EnterStep();
        }

        void EnterStep()
        {
            var s = Current;
            state = State.Waiting;
            stateTime = 0;
            stepStart = Time.unscaledTime;
            moveArmed = false;
            ShowNote(s);
            if (beacon != null) beacon.Show(WorldTarget(s.World), WorldTarget(s.Path), WorldTarget(s.RoomRing), s.MiniRoom);
            lastTargets.Clear();
        }

        // Kthehu te nje hap me pare (paneli u mbyll, tabela u mbyll...), duke ruajtur zgjedhjet.
        void GoBack(int stepNumber)
        {
            if (stepNumber < 1) return;
            resumeUntil = Mathf.Max(resumeUntil, idx);
            idx = stepNumber - 2;
            NextStep(true);
        }

        void OnAction(string action)
        {
            if (state != State.Waiting) return;
            var s = Current;
            if (s == null || s.Gate != Gate.Notify) return;
            if (s.Action == action) Succeed();
        }

        void Succeed()
        {
            var s = Current;
            state = State.Success;
            stateTime = 0;
            flash = 1f;
            if (!string.IsNullOrEmpty(s.Done)) ShowDone(s.Done, Good);
            if (beacon != null) beacon.Arrive();
            if (s.AfterDone != null && gm != null) s.AfterDone(gm);
        }

        void Finish()
        {
            SaveDone();
            running = false;
            Teardown();
            if (onDone != null) onDone();
        }

        void Teardown()
        {
            if (active == this) active = null;
            if (beacon != null) Destroy(beacon.gameObject);
            if (overlayCanvas) Destroy(overlayCanvas.gameObject);
            Destroy(gameObject);
        }

        // ═══════════════════════════════════════════════════════════
        //  UPDATE
        // ═══════════════════════════════════════════════════════════

        void Update()
        {
            if (!running || Current == null) return;
            if (gm == null && !menuOnly) gm = FindAnyObjectByType<GameManager>();
            var s = Current;
            float dt = Time.unscaledDeltaTime;
            stateTime += dt;

            UpdateHighlight(s, dt);
            UpdateNoteMotion(dt);

            switch (state)
            {
                case State.Waiting:
                    if (CheckRecovery(s)) return;
                    if (s.Already != null && gm != null && (!s.AlreadyOnlyResume || idx <= resumeUntil) && s.Already(gm)) { Succeed(); return; }
                    if (s.Gate == Gate.Move) CheckMove();
                    if (s.Gate == Gate.Info)
                    {
                        bool ready = stateTime >= 0.6f;
                        if (btnNext != null) btnNext.SetInteractable(ready);
                        if (ready && ConfirmPressed()) Succeed();
                    }
                    break;
                case State.Success:
                    if (stateTime >= (s.Gate == Gate.Info ? 0.05f : s.Hold))
                    {
                        state = State.Leaving;
                        stateTime = 0;
                        FadeNote(false);
                    }
                    break;
                case State.Leaving:
                    if (stateTime >= 0.18f)
                    {
                        if (idx >= resumeUntil) resumeUntil = -1;
                        NextStep(idx < resumeUntil);
                    }
                    break;
            }
        }

        // Nese kushti i hapit bie (paneli u mbyll, tabela u mbyll), kthehemi te hapi i duhur.
        bool CheckRecovery(Step s)
        {
            if (gm == null || s.ReturnTo < 0) return false;
            bool lost = false;
            if (s.NeedPanel != null && !gm.TutorialPanelWith(s.NeedPanel, s.NeedAsking)) lost = true;
            if (s.NeedBoard && !gm.TutorialDeductionOpen) lost = true;
            if (s.NeedEvidence && !gm.TutorialEvidenceOpen) lost = true;
            if (s.NeedAccusation && !gm.TutorialAccusationOpen) lost = true;
            if (s.NeedRoom != null && gm.TutorialSelectedRoom != s.NeedRoom) lost = true;
            if (!lost) return false;
            GoBack(s.ReturnTo);
            return true;
        }

        void CheckMove()
        {
            if (gm == null || gm.TutorialRig == null) return;
            var p = gm.TutorialRig.FpPosition;
            if (!moveArmed) { moveStart = p; moveArmed = true; return; }
            float d = new Vector2(p.x - moveStart.x, p.z - moveStart.z).magnitude;
            if (d >= 1.5f) Succeed();
        }

        static bool ConfirmPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
#endif
        }

        void OnNextClicked()
        {
            if (state == State.Waiting && Current != null && Current.Gate == Gate.Info && stateTime >= 0.6f) Succeed();
        }
    }
}
