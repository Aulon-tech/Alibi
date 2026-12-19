// TutorialKarta1.cs — skripti i 56 hapave te tutorialit interaktiv te Kartes 1.
// Tekstet ne ekran jane sakte si ne dokumentin «Alibi — Tutoriali interaktiv (Karta 1)».
// Rasti: Drita (fajtorja) ne Bibliotekë ne 21:00; 5 pyetje, 6 nga 12, 3 yje.
// Pyetjet: Drita Q1 21:00 · Arta Q4 21:00 · Arta Q2 BI · Blerimi Q3 Arta 21:00 · Blerimi Q2 BI.

using Alibi.Core;

namespace Alibi.Unity
{
    public partial class FTUEController
    {
        // Celesi i veprimit «asked» (i njejte me GameManager.TutorialAskKey).
        static string Asked(string suspect, QType t, int time, string room, string other)
        {
            return "asked:" + suspect + "|Q" + (int)t + "|" + (time >= 0 ? time.ToString() : "-") + "|" + (room ?? "-") + "|" + (other ?? "-");
        }

        static Step[] DefineSteps()
        {
            return new[]
            {
                // ───────────── A. Menyja ─────────────
                /* 1 */ new Step
                {
                    Title = "Mirë se vjen, detektiv",
                    Body = "Ky është rasti yt i parë. Shtyp Vazhdo për ta hapur.",
                    Targets = new[] { "menu_continue" },
                    Action = "menu_continue"
                },

                // ───────────── B. Permbledhja e rastit ─────────────
                /* 2 */ new Step
                {
                    Title = "Çfarë ndodhi",
                    Body = "Pronari u gjet i vdekur në Bibliotekë, në 21:00. Këto janë të sigurta. Ti duhet të gjesh kush ishte atje.",
                    Targets = new[] { "brief_facts" },
                    Gate = Gate.Info
                },
                /* 3 */ new Step
                {
                    Title = "Buxheti",
                    Body = "Ke 12 pyetje. Secila kushton 1 ose 2. Sa më pak përdor, aq më shumë yje merr.",
                    Targets = new[] { "brief_budget" },
                    Gate = Gate.Info
                },
                /* 4 */ new Step
                {
                    Title = "Të dyshuarit",
                    Body = "Katër persona ishin në vilë. Fajtori gënjen. Të tjerët thonë gjithmonë të vërtetën.",
                    Targets = new[] { "brief_suspects" },
                    Gate = Gate.Info
                },
                /* 5 */ new Step
                {
                    Title = "Hyr brenda",
                    Body = "Shtyp Hyr në vilë për të filluar.",
                    Targets = new[] { "brief_enter" },
                    Action = "brief_enter",
                    Done = "Je në Holl.", Hold = 1.0f
                },

                // ───────────── C. Levizja dhe ekrani ─────────────
                /* 6 */ new Step
                {
                    Title = "Gjithmonë para syve",
                    Body = "Këtu shkruan ku dhe kur ndodhi krimi. Nuk zhduket gjatë lojës.",
                    Targets = new[] { "hud_crime_pill", "hud_title_chip" },
                    // Shtegu te Drita ndizet qe ne hapin e pare brenda viles. NoDim: korniza e arte
                    // mbetet mbi objektivin, por ekrani nuk erresohet, qe pikat te duken qarte.
                    Path = "suspect_D", NoDim = true,
                    Gate = Gate.Info
                },
                /* 7 */ new Step
                {
                    Title = "Pyetjet që të mbeten",
                    Body = "Çdo vijë e artë është një pyetje. Kur mbarojnë, duhet të akuzosh.",
                    Targets = new[] { "topbar_budget", "topbar_pips" },
                    Path = "suspect_D", NoDim = true,
                    Gate = Gate.Info
                },
                /* 8 */ new Step
                {
                    Title = "Ec nëpër vilë",
                    Body = "W ec përpara, S prapa. A dhe D të kthejnë. Provo tani.",
                    Keys = new[] { "W", "A", "S", "D" },
                    Path = "suspect_D", NoDim = true,
                    Gate = Gate.Move,
                    Done = "Bukur.", Hold = 0.6f
                },
                /* 9 */ new Step
                {
                    Title = "Harta e vogël",
                    Body = "Pika e artë je ti. HO është Holli, SA Salloni, KU Kuzhina, DN Dhoma e ngrënies, BI Biblioteka.",
                    Targets = new[] { "hud_minimap" },
                    Path = "suspect_D", MiniRoom = "HO", NoDim = true,
                    Gate = Gate.Info
                },
                /* 10 */ new Step
                {
                    Title = "Pamjet",
                    Body = "Pamje e tretë të shfaq nga pas. Pamje nga lart e tregon vilën si hartë. Provo njërën.",
                    Targets = new[] { "cam_controls" },
                    Path = "suspect_D", NoDim = true,
                    Action = "camera_switched",
                    Done = "Mund ta ndërrosh kurdo. Ecja punon në çdo pamje.", Hold = 1.5f
                },

                // ───────────── D. Pyetja e pare: Drita, ne Holl ─────────────
                /* 11 */ new Step
                {
                    Title = "Dikush është këtu",
                    Body = "Kjo është Drita, sekretarja. Ndiq pikat e arta në dysheme deri tek ajo.",
                    // Path jep pikat ne dysheme nga lojtari deri te Drita; pa te, lojtari
                    // nuk e dinte nga t'ia mbante. Pikat fshihen vetvetiu kur arrin (Arrive).
                    World = "suspect_D", Path = "suspect_D", MiniRoom = "HO", NoDim = true,
                    Action = "near_suspect:D", Suspect = "D",
                    Already = g => g.TutorialNearSuspect == "D",
                    Done = "Je afër saj.", Hold = 0.6f
                },
                /* 12 */ new Step
                {
                    Title = "Fol me të",
                    Body = "Shtyp E për ta marrë në pyetje.",
                    Keys = new[] { "E" },
                    World = "suspect_D", NoDim = true,
                    Action = "interrogation_opened:D", Suspect = "D",
                    Already = g => g.TutorialPanelWith("D", true),
                    Done = "Drita është zgjedhur.", Hold = 1.0f
                },
                /* 13 */ new Step
                {
                    Title = "Zgjidh pyetjen",
                    Body = "Kostoja shkruhet në qoshe të butonit. Zgjidh Ku ishe në orën X? Kushton 1.",
                    Targets = new[] { "ask_q1" },
                    Action = "qtype:Q1", Suspect = "D",
                    NeedPanel = "D", NeedAsking = true, ReturnTo = 11,
                    OnEnter = g => g.TutorialNewQuestion(),
                    Already = g => g.Draft.HasType && g.Draft.Type == QType.Q1, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 14 */ new Step
                {
                    Title = "Zgjidh orën",
                    Body = "Krimi ndodhi në 21:00. Zgjidh 21:00.",
                    Targets = new[] { "ask_time_1" },
                    Action = "time:1", Suspect = "D",
                    NeedPanel = "D", NeedAsking = true, ReturnTo = 11,
                    Already = g => g.Draft.Time == 1, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 15 */ new Step
                {
                    Title = "Bëje pyetjen",
                    Body = "Pyetja është gati në flluskë. Shtyp Pyet.",
                    Targets = new[] { "ask_button" },
                    Action = Asked("D", QType.Q1, 1, null, null), Suspect = "D",
                    NeedPanel = "D", NeedAsking = true, ReturnTo = 11,
                    Done = "−1 pyetje. Mbeten 11.", Hold = 1.2f
                },
                /* 16 */ new Step
                {
                    Title = "Kujdes me këtë përgjigje",
                    Body = "Drita thotë se ishte në Sallon. Por kjo është fjala e saj për veten. Nëse ajo është fajtorja, mund të gënjejë.",
                    Targets = new[] { "last_answer" },
                    Gate = Gate.Info, Suspect = "D",
                    NeedPanel = "D", NeedAsking = true, ReturnTo = 11
                },

                // ───────────── E. Tabela e deduksionit ─────────────
                /* 17 */ new Step
                {
                    Title = "Tabela e deduksionit",
                    Body = "Çdo përgjigje shkon vetë në tabelë. Shtyp Tab ose Hap deduksionin.",
                    Targets = new[] { "hud_tab_hint" },
                    Keys = new[] { "Tab" },
                    Action = "deduction_opened",
                    Already = g => g.TutorialDeductionOpen,
                    Hold = 0.5f
                },
                /* 18 */ new Step
                {
                    Title = "Si lexohet",
                    Body = "Rreshtat janë personat, kolonat janë orët. Te Drita në 21:00 kanë mbetur dy dhoma: Salloni dhe Biblioteka. Fjala e saj nuk mjaftoi.",
                    Targets = new[] { "board_row_D", "board_cell_D_1" },
                    Gate = Gate.Info,
                    NeedBoard = true, ReturnTo = 17
                },
                /* 19 */ new Step
                {
                    Title = "Orët e tjera",
                    Body = "Rrëshqit kohën ose kliko një orë për të parë 20:00 dhe 22:00.",
                    Targets = new[] { "timeline" },
                    Action = "time_changed",
                    NeedBoard = true, ReturnTo = 17,
                    Done = "Tabela ndjek orën që zgjedh.", Hold = 1.0f,
                    AfterDone = g => g.TutorialSetHourLater(1, 1.0f)
                },
                /* 20 */ new Step
                {
                    Title = "Mbylle tabelën",
                    Body = "Shtyp Tab përsëri për t'u kthyer në vilë.",
                    Keys = new[] { "Tab" },
                    Action = "deduction_closed",
                    Already = g => !g.TutorialDeductionOpen,
                    Hold = 0.5f
                },

                // ───────────── F. Arta, ne Kuzhine ─────────────
                /* 21 */ new Step
                {
                    Title = "Shko në Kuzhinë",
                    Body = "Arta, kuzhinierja, është në Kuzhinë. Ndiq shigjetën e artë.",
                    World = "door_HO_KU", Path = "door_HO_KU", MiniRoom = "KU", NoDim = true,
                    Action = "entered_room:KU",
                    Already = g => g.TutorialRoom == "KU",
                    Done = "Je në Kuzhinë.", Hold = 0.8f
                },
                /* 22 */ new Step
                {
                    Title = "Fol me Artën",
                    Body = "Afrohu dhe shtyp E.",
                    Keys = new[] { "E" },
                    World = "suspect_A", Path = "suspect_A", MiniRoom = "KU", NoDim = true,
                    Action = "interrogation_opened:A", Suspect = "A",
                    Already = g => g.TutorialPanelWith("A", true),
                    Hold = 0.6f
                },
                /* 23 */ new Step
                {
                    Title = "Pyetja më e fortë",
                    Body = "Kushton 2, por tregon për të gjithë njëherësh: kush ishte me të dhe kush jo.",
                    Targets = new[] { "ask_q4" },
                    Action = "qtype:Q4", Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22,
                    OnEnter = g => g.TutorialNewQuestion(),
                    Already = g => g.Draft.HasType && g.Draft.Type == QType.Q4, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 24 */ new Step
                {
                    Title = "Përsëri 21:00",
                    Body = "Zgjidh 21:00.",
                    Targets = new[] { "ask_time_1" },
                    Action = "time:1", Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22,
                    Already = g => g.Draft.Time == 1, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 25 */ new Step
                {
                    Title = "Pyet",
                    Body = "Shtyp Pyet.",
                    Targets = new[] { "ask_button" },
                    Action = Asked("A", QType.Q4, 1, null, null), Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22,
                    Done = "−2. Mbeten 9.", Hold = 1.2f
                },
                /* 26 */ new Step
                {
                    Title = "Çfarë mësove",
                    Body = "Në 21:00 Arta ishte me Blerimin dhe Elmazin. Drita nuk ishte me ta. Por ku ishin? Kjo ende nuk dihet.",
                    Targets = new[] { "last_answer" },
                    Gate = Gate.Info, Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22
                },
                /* 27 */ new Step
                {
                    Title = "Pyetja e dytë për Artën",
                    Body = "Pyete nëse ka qenë ndonjëherë në Bibliotekë.",
                    Targets = new[] { "ask_q2" },
                    Action = "qtype:Q2", Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22,
                    OnEnter = g => g.TutorialNewQuestion(),
                    Already = g => g.Draft.HasType && g.Draft.Type == QType.Q2, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 28 */ new Step
                {
                    Title = "Zgjidh dhomën",
                    Body = "Zgjidh Biblioteka.",
                    Targets = new[] { "ask_room_BI" },
                    Action = "room:BI", Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22,
                    Already = g => g.TutorialDraftRoom == "BI", AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 29 */ new Step
                {
                    Title = "Pyet",
                    Body = "Shtyp Pyet.",
                    Targets = new[] { "ask_button" },
                    Action = Asked("A", QType.Q2, -1, "BI", null), Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22,
                    Done = "−1. Mbeten 8.", Hold = 1.5f
                },
                /* 30 */ new Step
                {
                    Title = "Dy të pafajshëm",
                    Body = "Blerimi dhe Elmazi ishin me Artën, e ajo s'ka qenë kurrë në Bibliotekë. Edhe nëse Arta gënjen, atëherë fajtorja është ajo, jo ata. Pra ata janë të pastër.",
                    Targets = new[] { "last_answer_cleared" },
                    Gate = Gate.Info, Suspect = "A",
                    NeedPanel = "A", NeedAsking = true, ReturnTo = 22
                },
                /* 31 */ new Step
                {
                    Title = "Shiko tabelën",
                    Body = "Hape tabelën për të parë çfarë ndryshoi.",
                    Targets = new[] { "hud_tab_hint" },
                    Keys = new[] { "Tab" },
                    Action = "deduction_opened",
                    Already = g => g.TutorialDeductionOpen,
                    Hold = 0.5f
                },
                /* 32 */ new Step
                {
                    Title = "Mbeten dy",
                    Body = "Blerimi dhe Elmazi janë shënuar jashtë dyshimit. Mbeten dy: Arta dhe Drita. Mbylle tabelën me Tab.",
                    Targets = new[] { "board_row_B", "board_cell_B_2", "board_row_E", "board_cell_E_2" },
                    Keys = new[] { "Tab" },
                    Action = "deduction_closed",
                    Hold = 0.5f
                },

                // ───────────── G. Blerimi, ne Dhomen e ngrenies ─────────────
                /* 33 */ new Step
                {
                    Title = "Shko në Dhomën e ngrënies",
                    Body = "Blerimi, shoferi, është në dhomën ngjitur. Ai tani është i pastër, pra çdo gjë që thotë është e vërtetë.",
                    World = "door_KU_DN", Path = "door_KU_DN", MiniRoom = "DN", NoDim = true,
                    Action = "entered_room:DN",
                    Already = g => g.TutorialRoom == "DN",
                    Hold = 0.8f
                },
                /* 34 */ new Step
                {
                    Title = "Fol me Blerimin",
                    Body = "Afrohu dhe shtyp E.",
                    Keys = new[] { "E" },
                    World = "suspect_B", Path = "suspect_B", MiniRoom = "DN", NoDim = true,
                    Action = "interrogation_opened:B", Suspect = "B",
                    Already = g => g.TutorialPanelWith("B", true),
                    Hold = 0.6f
                },
                /* 35 */ new Step
                {
                    Title = "Verifiko Artën",
                    Body = "Arta ende mund të jetë fajtorja. Pyete Blerimin nëse e pa atë në 21:00.",
                    Targets = new[] { "ask_q3" },
                    Action = "qtype:Q3", Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    OnEnter = g => g.TutorialNewQuestion(),
                    Already = g => g.Draft.HasType && g.Draft.Type == QType.Q3, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 36 */ new Step
                {
                    Title = "Kë e pa?",
                    Body = "Zgjidh Arta.",
                    Targets = new[] { "ask_other_A" },
                    Action = "other:A", Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    Already = g => g.TutorialDraftOther == "A", AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 37 */ new Step
                {
                    Title = "Kur?",
                    Body = "Zgjidh 21:00.",
                    Targets = new[] { "ask_time_1" },
                    Action = "time:1", Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    Already = g => g.Draft.Time == 1, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 38 */ new Step
                {
                    Title = "Pyet",
                    Body = "Shtyp Pyet.",
                    Targets = new[] { "ask_button" },
                    Action = Asked("B", QType.Q3, 1, null, "A"), Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    Done = "Një dëshmitar i pastër e konfirmon.", Hold = 1.2f
                },
                /* 39 */ new Step
                {
                    Title = "Pyetja e fundit",
                    Body = "Tani pyete nëse ka qenë ndonjëherë në Bibliotekë.",
                    Targets = new[] { "ask_q2" },
                    Action = "qtype:Q2", Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    OnEnter = g => g.TutorialNewQuestion(),
                    Already = g => g.Draft.HasType && g.Draft.Type == QType.Q2, AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 40 */ new Step
                {
                    Title = "Zgjidh dhomën",
                    Body = "Zgjidh Biblioteka.",
                    Targets = new[] { "ask_room_BI" },
                    Action = "room:BI", Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    Already = g => g.TutorialDraftRoom == "BI", AlreadyOnlyResume = true,
                    Hold = 0.5f
                },
                /* 41 */ new Step
                {
                    Title = "Pyet",
                    Body = "Shtyp Pyet.",
                    Targets = new[] { "ask_button" },
                    Action = Asked("B", QType.Q2, -1, "BI", null), Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34,
                    Done = "−1. Mbeten 6.", Hold = 1.5f
                },
                /* 42 */ new Step
                {
                    Title = "Arta është e pastër",
                    Body = "Blerimi ishte me Artën në 21:00 dhe nuk ka qenë kurrë në Bibliotekë. Pra as Arta nuk ishte atje. Mbeti vetëm një person.",
                    Targets = new[] { "last_answer_cleared" },
                    Gate = Gate.Info, Suspect = "B",
                    NeedPanel = "B", NeedAsking = true, ReturnTo = 34
                },

                // ───────────── H. Dosja e deshmive dhe dhoma e krimit ─────────────
                /* 43 */ new Step
                {
                    Title = "Dosja e dëshmive",
                    Body = "Çdo përgjigje ruhet këtu. Hape për t'i parë të gjitha bashkë.",
                    Targets = new[] { "panel_evidence_tab" },
                    Action = "evidence_tab", Suspect = "B",
                    NeedPanel = "B", ReturnTo = 34,
                    Already = g => g.TutorialEvidenceOpen,
                    Hold = 0.6f
                },
                /* 44 */ new Step
                {
                    Title = "Kush nuk u vërtetua",
                    Body = "Të gjitha deklaratat janë të vërtetuara, përveç kësaj. Drita tha Sallon, por askush nuk e pa atje.",
                    Targets = new[] { "evidence_statement_1" },
                    Gate = Gate.Info, Suspect = "B",
                    NeedEvidence = true, ReturnTo = 43
                },
                /* 45 */ new Step
                {
                    Title = "Shiko vilën nga lart",
                    Body = "Kalo në Pamje nga lart për ta parë vilën si hartë.",
                    Targets = new[] { "cam_controls" },
                    Action = "camera_topdown",
                    SkipIf = g => g.TutorialTopDown,
                    Hold = 0.6f
                },
                /* 46 */ new Step
                {
                    Title = "Dhoma e krimit",
                    Body = "Kliko Bibliotekën.",
                    Targets = new[] { "minimap_BI" },
                    RoomRing = "room_BI", MiniRoom = "BI",
                    Action = "room_clicked:BI",
                    OnEnter = g => { g.SetTime(1); g.TutorialClearRoom(); },
                    Hold = 0.6f
                },
                /* 47 */ new Step
                {
                    Title = "Kush ishte atje",
                    Body = "Në 21:00, vetëm Drita mund të ketë qenë në Bibliotekë. Kjo është prova.",
                    Targets = new[] { "room_card" },
                    Gate = Gate.Info,
                    NeedRoom = "BI", ReturnTo = 46
                },

                // ───────────── I. Akuza ─────────────
                /* 48 */ new Step
                {
                    Title = "Ke provën",
                    Body = "Vetëm Drita mund të ishte në Bibliotekë në 21:00. Shtyp Akuzo.",
                    Targets = new[] { "topbar_accuse" },
                    Action = "accusation_opened",
                    Already = g => g.TutorialAccusationOpen,
                    Hold = 0.5f
                },
                /* 49 */ new Step
                {
                    Title = "Kush?",
                    Body = "Zgjidh Dritën. Ajo është e vetmja që shkruan kandidat.",
                    Targets = new[] { "acc_person_D" },
                    Action = "acc_person:D",
                    NeedAccusation = true, ReturnTo = 48,
                    Already = g => g.TutorialAccPerson == "D", AlreadyOnlyResume = true,
                    Hold = 0.4f
                },
                /* 50 */ new Step
                {
                    Title = "Ku?",
                    Body = "Zgjidh Biblioteka.",
                    Targets = new[] { "acc_room_BI" },
                    Action = "acc_room:BI",
                    NeedAccusation = true, ReturnTo = 48,
                    Already = g => g.TutorialAccRoom == "BI", AlreadyOnlyResume = true,
                    Hold = 0.4f
                },
                /* 51 */ new Step
                {
                    Title = "Kur?",
                    Body = "Zgjidh 21:00. Nëse njëra nga të trija është gabim, akuza bie e tëra.",
                    Targets = new[] { "acc_time_1" },
                    Action = "acc_time:1",
                    NeedAccusation = true, ReturnTo = 48,
                    Already = g => g.AccTime == 1, AlreadyOnlyResume = true,
                    Hold = 0.4f
                },
                /* 52 */ new Step
                {
                    Title = "Dërgo",
                    Body = "Gjithçka është gati. Shtyp Dërgo akuzën.",
                    Targets = new[] { "acc_submit" },
                    Action = "accused",
                    NeedAccusation = true, ReturnTo = 48,
                    Hold = 1.5f
                },

                // ───────────── J. Rezultati ─────────────
                /* 53 */ new Step
                {
                    Title = "Yjet",
                    Body = "Par është numri më i vogël i pyetjeve për këtë rast: 5. Ti përdore 6. Deri në par + 1 merr 3 yje.",
                    Targets = new[] { "result_stars" },
                    Gate = Gate.Info
                },
                /* 54 */ new Step
                {
                    Title = "Pse fitove",
                    Body = "Këtu shihet zinxhiri i provës: kush e pastroi kë dhe me cilën deklaratë.",
                    Targets = new[] { "result_chain" },
                    Gate = Gate.Info
                },
                /* 55 */ new Step
                {
                    Title = "Gënjeshtra",
                    Body = "Drita tha Isha në Sallon, por ishte në Bibliotekë. Fajtori gënjen gjithmonë të paktën një herë.",
                    Targets = new[] { "result_truth" },
                    Gate = Gate.Info
                },
                /* 56 */ new Step
                {
                    Title = "Tani e di si luhet",
                    Body = "Karta 2 sjell një rregull të ri: askush nuk kalon në një dhomë tjetër pa kaluar nëpër derë. Këtë tutorial mund ta luash përsëri nga Si luhet.",
                    Targets = new[] { "result_next" },
                    Gate = Gate.Info,
                    Finish = "Përfundo"
                }
            };
        }
    }
}
