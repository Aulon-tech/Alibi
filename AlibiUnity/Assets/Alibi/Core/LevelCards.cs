using System;
using System.Collections.Generic;

namespace Alibi.Core
{
    public sealed class LevelSpec
    {
        public int Level;
        public string Name;
        public string[] SuspectIds;
        public string[] RoomIds;
        public string[] Hours;
        public int Budget;
        public bool UseGraph;
        public CaseType[] Types;
        public string Unlocks;
        public bool Playable;
    }

    public static class Villa
    {
        public static readonly RoomInfo[] AllRooms =
        {
            new RoomInfo("HO", "Holli", "Holl"),
            new RoomInfo("SA", "Salloni", "Sallon"),
            new RoomInfo("BI", "Biblioteka", "Bibliotekë"),
            new RoomInfo("KU", "Kuzhina", "Kuzhinë"),
            new RoomInfo("DN", "Dhoma e ngrënies", "Dhomën e ngrënies"),
            new RoomInfo("SH", "Shkallët", "Shkallë"),
            new RoomInfo("KO", "Korridori", "Korridor"),
            new RoomInfo("ZY", "Zyra", "Zyrë"),
            new RoomInfo("BO", "Bodrumi", "Bodrum")
        };

        public static readonly string[,] Edges =
        {
            { "HO", "SA" }, { "HO", "KU" }, { "HO", "SH" }, { "SA", "BI" }, { "SA", "DN" }, { "KU", "DN" }, { "SH", "KO" },
            { "KO", "ZY" }, { "SH", "BO" }
        };

        public static readonly SuspectInfo[] AllSuspects =
        {
            new SuspectInfo("A", "Arta", "Arta", "Artën", "kuzhiniere", "#3FA79A"),
            new SuspectInfo("B", "Blerimi", "Blerimi", "Blerimin", "shofer", "#D08B3A"),
            new SuspectInfo("D", "Drita", "Drita", "Dritën", "sekretare", "#A785E0"),
            new SuspectInfo("E", "Elmazi", "Elmazi", "Elmazin", "kopshtar", "#5B9BD5"),
            new SuspectInfo("F", "Fatmiri", "Fatmiri", "Fatmirin", "nipi i pronarit", "#D9667A"),
            new SuspectInfo("G", "Genta", "Genta", "Gentën", "ekonomiste", "#C4A35A")
        };

        public static RoomInfo Room(string id)
        {
            foreach (var r in AllRooms) if (r.Id == id) return r;
            throw new ArgumentException("Dhome e panjohur: " + id);
        }

        public static SuspectInfo Suspect(string id)
        {
            foreach (var s in AllSuspects) if (s.Id == id) return s;
            throw new ArgumentException("I dyshuar i panjohur: " + id);
        }

        public static void ApplyRooms(CaseDefinition c, string[] roomIds, bool useGraph)
        {
            c.Rooms = new RoomInfo[roomIds.Length];
            for (int i = 0; i < roomIds.Length; i++) c.Rooms[i] = Room(roomIds[i]);
            c.UseGraph = useGraph;
            c.Adj = new bool[roomIds.Length, roomIds.Length];
            for (int e = 0; e < Edges.GetLength(0); e++)
            {
                int a = c.RoomIndex(Edges[e, 0]);
                int b = c.RoomIndex(Edges[e, 1]);
                if (a < 0 || b < 0) continue;
                c.Adj[a, b] = true;
                c.Adj[b, a] = true;
            }
        }

        public static void ApplySuspects(CaseDefinition c, string[] ids)
        {
            c.Suspects = new SuspectInfo[ids.Length];
            for (int i = 0; i < ids.Length; i++) c.Suspects[i] = Suspect(ids[i]);
        }

        public static int[] Path(CaseDefinition c, params string[] rooms)
        {
            var p = new int[rooms.Length];
            for (int i = 0; i < rooms.Length; i++)
            {
                p[i] = c.RoomIndex(rooms[i]);
                if (p[i] < 0) throw new ArgumentException("Dhoma " + rooms[i] + " nuk eshte ne kete rast");
            }
            return p;
        }

        public static string EdgeList(CaseDefinition c)
        {
            var parts = new List<string>();
            for (int a = 0; a < c.RoomCount; a++)
            {
                for (int b = a + 1; b < c.RoomCount; b++)
                {
                    if (c.Adj[a, b]) parts.Add(c.Rooms[a].Name + "–" + c.Rooms[b].Name);
                }
            }
            if (c.SecretEdgeExists && c.SecretEdgeActive)
            {
                parts.Add(c.Rooms[c.SecretA].Name + "–" + c.Rooms[c.SecretB].Name + " (i zbuluar)");
            }
            return string.Join(", ", parts.ToArray());
        }

        public static void SetSecretEdge(CaseDefinition c, string a, string b)
        {
            c.SecretA = c.RoomIndex(a);
            c.SecretB = c.RoomIndex(b);
            if (c.SecretA < 0 || c.SecretB < 0) throw new ArgumentException("Kalimi i fshehtë kërkon dhoma të pranishme: " + a + ", " + b);
            c.SecretEdgeExists = true;
            c.SecretEdgeActive = false;
        }
    }

    public static class LevelCards
    {
        public static readonly string[] HoursL1 = { "20:00", "21:00", "22:00" };
        public static readonly string[] HoursL2 = { "20:00", "21:00", "22:00", "23:00" };
        public static readonly string[] HoursL3 = { "20:00", "21:00", "22:00", "23:00", "00:00" };
        public static readonly string[] HoursL4 = { "20:00", "21:00", "22:00", "23:00", "00:00" };
        public static readonly string[] RoomsL1 = { "HO", "SA", "KU", "DN", "BI" };
        public static readonly string[] RoomsL2 = { "HO", "SA", "BI", "KU", "DN", "SH", "KO" };
        public static readonly string[] RoomsL4 = { "HO", "SA", "BI", "KU", "DN", "SH", "KO", "ZY", "BO" };

        public static readonly LevelSpec[] Levels =
        {
            new LevelSpec { Level = 1, Name = "Mësimi", SuspectIds = new[] { "A", "B", "D", "E" }, RoomIds = RoomsL1, Hours = HoursL1, Budget = 12, UseGraph = false, Types = new[] { CaseType.Vrasja }, Unlocks = "Vetëm Vrasja. Mësohet tabela dhe menyja e pyetjeve.", Playable = true },
            new LevelSpec { Level = 2, Name = "Lëvizja", SuspectIds = new[] { "A", "B", "D", "E", "F" }, RoomIds = RoomsL2, Hours = HoursL2, Budget = 12, UseGraph = true, Types = new[] { CaseType.Vrasja }, Unlocks = "Grafi i lëvizjes: askush nuk zhvendoset pa kaluar nëpër dhomat ndërmjetëse.", Playable = true },
            new LevelSpec { Level = 3, Name = "Sabotimi", SuspectIds = new[] { "A", "B", "D", "E", "F" }, RoomIds = RoomsL2, Hours = HoursL3, Budget = 11, UseGraph = true, Types = new[] { CaseType.Sabotimi }, Unlocks = "Dëshmitari me gabim (Karta 3) dhe Sabotimi: ora e krimit nuk dihet.", Playable = true },
            new LevelSpec { Level = 4, Name = "Kalimi", SuspectIds = new[] { "A", "B", "D", "E", "F", "G" }, RoomIds = RoomsL4, Hours = HoursL4, Budget = 12, UseGraph = true, Types = new[] { CaseType.Vjedhja }, Unlocks = "Vjedhja: dosja lëviz me hajnin, pyetja për dosjen, «Kërko dhomën» dhe kalimi i fshehtë Biblioteka–Zyra.", Playable = true },
            new LevelSpec { Level = 5, Name = "Fajtori", SuspectIds = new[] { "A", "B", "D", "E", "F", "G" }, RoomIds = RoomsL4, Hours = HoursL4, Budget = 9, UseGraph = true, Types = new[] { CaseType.Vrasja, CaseType.Sabotimi, CaseType.Vjedhja }, Unlocks = "Të tria llojet e krimit së bashku: 6 të dyshuar, 9 dhoma, dëshmitar gabimi dhe kalim i fshehtë me buxhet të ngushtë.", Playable = true },
            new LevelSpec { Level = 6, Name = "I pafund", Unlocks = "Lloj dhe hartë të rastësishme.", Playable = false }
        };

        public static readonly LevelSpec Sabotage = new LevelSpec
        {
            Level = 3,
            Name = "Sabotimi (variant eksperimental)",
            SuspectIds = new[] { "A", "B", "D", "E" },
            RoomIds = RoomsL2,
            Hours = new[] { "21:00", "22:00", "23:00" },
            Budget = 12,
            UseGraph = true,
            Types = new[] { CaseType.Sabotimi },
            Unlocks = "Ora e krimit nuk dihet: akuza duhet të provojë personin dhe orën.",
            Playable = true
        };

        public static LevelSpec Spec(int level)
        {
            foreach (var l in Levels) if (l.Level == level) return l;
            return Levels[0];
        }

        public static LevelSpec SpecFor(int level, CaseType type)
        {
            return type == CaseType.Sabotimi ? Sabotage : Spec(level);
        }

        public static CaseDefinition Card(int number)
        {
            switch (number)
            {
                case 2: return Card2();
                case 3: return Card3();
                case 4: return Card4();
                case 5: return Card5();
                default: return Card1();
            }
        }

        static void BaseRules(CaseDefinition c)
        {
            c.Rules.Add("Çdo person është në një dhomë në çdo orë.");
            c.Rules.Add("Të pafajshmit thonë gjithmonë të vërtetën. Fajtori gënjen të paktën një herë.");
            c.Rules.Add("Ajo që dikush thotë për veten nuk e pastron. Beso atë që thonë të tjerët për të.");
            c.Rules.Add("Fajtori ishte në " + c.Rooms[c.CrimeRoom].Loc + (c.CrimeTimeKnown ? " në " + c.Hours[c.CrimeTime] : ", por ora nuk dihet") + ".");
        }

        public static CaseDefinition Card1()
        {
            var c = new CaseDefinition
            {
                Id = "karta1",
                CardNumber = 1,
                Level = 1,
                Seed = 101,
                Title = "Karta 1 — Njohja me lojën",
                Kicker = "FAZA 1 · NIVELI 1",
                Objective = "Gjej fajtorin dhe akuzo me provë — person, dhomë dhe orë — brenda buxhetit prej 12 pyetjesh.",
                Premise = "Pronari i vilës u gjet i vdekur në Bibliotekë, në 21:00. Askush nuk e pa çfarë ndodhi.",
                Hours = HoursL1,
                Budget = 12,
                Par = 5,
                Type = CaseType.Vrasja
            };
            Villa.ApplyRooms(c, RoomsL1, false);
            Villa.ApplySuspects(c, new[] { "A", "B", "D", "E" });
            c.CrimeRoom = c.RoomIndex("BI");
            c.CrimeTime = 1;
            c.Culprit = c.SuspectIndex("D");
            c.Truth = new[]
            {
                Villa.Path(c, "KU", "SA", "DN"),
                Villa.Path(c, "HO", "SA", "SA"),
                Villa.Path(c, "DN", "BI", "HO"),
                Villa.Path(c, "SA", "SA", "KU")
            };
            c.Cover = Villa.Path(c, "DN", "SA", "HO");
            BaseRules(c);
            c.Rules.Add("Në këtë nivel, çdokush mund të shkojë në çdo dhomë.");
            int A = 0, B = 1;
            int bi = c.RoomIndex("BI");
            c.Tutorial.Add(new TutorialStep { Title = "Mirë se vjen, detektiv", Text = "Krimi ndodhi në Bibliotekë në 21:00. Ec me WASD dhe afrohu dikujt për ta pyetur. Mos e hamendëso fajtorin: provoje me atë që thonë të tjerët." });
            c.Tutorial.Add(new TutorialStep { Title = "Deklarata për vetveten nuk mjafton", Text = "Nëse dikush thotë «isha në Sallon», kjo nuk e pastron: mund të jetë fajtori që gënjen. Beso atë që thonë të tjerët për të." });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 1", Text = "Shko te Arta në Kuzhinë. Shtyp «Plotëso pyetjen», pastaj Enter: «Kush ishte me ty në 21:00?» (kosto 2).", Fill = Question.Make(A, QType.Q4, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 2", Text = "Arta ishte me Blerimin dhe Elmazin. Tani pyete Artën: «A ke qenë ndonjëherë në Bibliotekë?»", Fill = Question.Make(A, QType.Q2, -1, bi) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 3", Text = "Arta nuk ka qenë kurrë në Bibliotekë, pra Blerimi dhe Elmazi që ishin me të në 21:00 dolën jashtë dyshimit. Shko te Blerimi në Dhomën e ngrënies dhe pyete: «A e ke parë Artën në 21:00?»", Fill = Question.Make(B, QType.Q3, 1, -1, A) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 4", Text = "Blerimi e konfirmon. Pyete edhe: «A ke qenë ndonjëherë në Bibliotekë?»", Fill = Question.Make(B, QType.Q2, -1, bi) });
            c.Tutorial.Add(new TutorialStep { Title = "Mbeti një kandidate", Text = "Arta ishte me Blerimin, që nuk ka qenë kurrë në Bibliotekë: edhe ajo doli jashtë dyshimit. Mbetet vetëm Drita. Shtyp Akuzo.", Accuse = true });
            c.Prepare();
            return c;
        }

        public static CaseDefinition Card2()
        {
            var c = new CaseDefinition
            {
                Id = "karta2",
                CardNumber = 2,
                Level = 2,
                Seed = 202,
                Title = "Karta 2 — Sfida bazë",
                Kicker = "FAZA 2 · NIVELI 2",
                Objective = "Provo kush e kreu krimin në Korridor në 22:00 duke përdorur grafin e lëvizjes: askush nuk teleportohet.",
                Premise = "Mysafiri u gjet i vdekur në Korridorin e katit të parë, në 22:00. Shkallët janë rruga e vetme lart.",
                Hours = HoursL2,
                Budget = 12,
                Par = 6,
                Type = CaseType.Vrasja
            };
            Villa.ApplyRooms(c, RoomsL2, true);
            Villa.ApplySuspects(c, new[] { "A", "B", "D", "E", "F" });
            c.CrimeRoom = c.RoomIndex("KO");
            c.CrimeTime = 2;
            c.Culprit = c.SuspectIndex("E");
            c.Truth = new[]
            {
                Villa.Path(c, "KU", "KU", "DN", "DN"),
                Villa.Path(c, "KU", "HO", "SA", "SA"),
                Villa.Path(c, "SA", "SA", "HO", "HO"),
                Villa.Path(c, "HO", "SH", "KO", "KO"),
                Villa.Path(c, "KU", "HO", "HO", "SA")
            };
            c.Cover = Villa.Path(c, "HO", "HO", "SA", "SA");
            BaseRules(c);
            c.Rules.Add("Në çdo orë, secili mund të shkojë vetëm në një dhomë fqinje, ose të qëndrojë aty ku është.");
            c.Rules.Add("Dhomat fqinje: " + Villa.EdgeList(c) + ".");
            c.Prepare();
            return c;
        }

        public static CaseDefinition Card3()
        {
            var c = new CaseDefinition
            {
                Id = "karta3",
                CardNumber = 3,
                Level = 3,
                Seed = 303,
                Title = "Karta 3 — Sfida e avancuar",
                Kicker = "FAZA 3 · NIVELI 3",
                Objective = "Akuzo me provë pa u mashtruar nga gabimi i pavullnetshëm i një dëshmitari të ndershëm.",
                Premise = "Një dorëshkrim i vjetër u zhduk nga Biblioteka dhe kujdestari u gjet i vdekur aty, në 22:00.",
                Hours = HoursL3,
                Budget = 11,
                Par = 9,
                Type = CaseType.Vrasja,
                ErrorsAllowed = 1
            };
            Villa.ApplyRooms(c, RoomsL2, true);
            Villa.ApplySuspects(c, new[] { "A", "B", "D", "E", "F" });
            c.CrimeRoom = c.RoomIndex("BI");
            c.CrimeTime = 2;
            c.Culprit = c.SuspectIndex("E");
            c.Truth = new[]
            {
                Villa.Path(c, "HO", "SH", "KO", "KO", "SH"),
                Villa.Path(c, "HO", "SH", "SH", "HO", "HO"),
                Villa.Path(c, "SH", "SH", "HO", "KU", "KU"),
                Villa.Path(c, "SA", "SA", "BI", "BI", "SA"),
                Villa.Path(c, "KO", "SH", "KO", "KO", "KO")
            };
            c.Cover = Villa.Path(c, "SA", "SA", "SA", "SA", "SA");
            c.Mistakes.Add(new MistakeSpec { Suspect = c.SuspectIndex("D"), Type = QType.Q1, Time = 1, WrongRoom = c.RoomIndex("KU") });
            BaseRules(c);
            c.Rules.Add("Në çdo orë, secili mund të shkojë vetëm në një dhomë fqinje. Dhomat fqinje: " + Villa.EdgeList(c) + ".");
            c.Rules.Add("Kujdes: një dëshmitar i ndershëm gabon një herë pa dashje. Një kontradiktë e vetme nuk mjafton, duhen dy.");
            Card3Tutorial(c);
            c.Prepare();
            return c;
        }

        // Udhezuesi i Kartes 3 — hapat e provuar qe e nxjerrin fajtorin brenda par-it.
        static void Card3Tutorial(CaseDefinition c)
        {
            int A = 0, B = 1, D = 2;
            c.Tutorial.Add(new TutorialStep { Title = "Dorëshkrimi dhe kujdestari", Text = "Krimi ndodhi në Bibliotekë në 22:00. Vila tani ka edhe shkallët dhe korridorin e katit të parë: askush nuk teleportohet. Një dëshmitar i ndershëm gabon një herë — mos e merr një kontradiktë të vetme si provë fajësie." });
            c.Tutorial.Add(new TutorialStep { Title = "R05 · dy prova", Text = "Nëse dy deklarata përplasen, njëra mund të jetë gabimi i pafajshëm. Fajtori del vetëm kur dy kufizime të pavarura e përjashtojnë të njëjtin person, ose kur mbetet vetëm një kandidat." });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 1", Text = "Pyet Artën: «Kush ishte me ty në 21:00?» (kosto 2). Kjo lidh disa njerëz në të njëjtën dhomë.", Fill = Question.Make(A, QType.Q4, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 2", Text = "Tani pyet Artën: «Ku ishe në 21:00?» — kështu e di dhomën, jo vetëm shoqërinë.", Fill = Question.Make(A, QType.Q1, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 3", Text = "Pyet Blerimin të njëjtën pyetje: «Kush ishte me ty në 21:00?»", Fill = Question.Make(B, QType.Q4, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 4", Text = "Pyet Blerimin: «Ku ishe në 21:00?» Tabela duhet të ketë ngushtuar kandidatët, por jo të gjithë.", Fill = Question.Make(B, QType.Q1, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 5 · gabimi", Text = "Pyet Dritën: «Ku ishe në 21:00?» Ajo mund të të japë një dhomë që bie ndesh me të tjerët. Kjo është gabimi i ndershëm — mos e akuzo vetëm për këtë.", Fill = Question.Make(D, QType.Q1, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 6", Text = "Pyet Dritën: «Kush ishte me ty në 21:00?» Kjo është prova e dytë e pavarur. Mbetet Elmazi.", Fill = Question.Make(D, QType.Q4, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Akuza", Text = "Akuzo Elmazin në Bibliotekë, në 22:00. Në vilën 3D shih katin e parë: Elmazi arrin te Biblioteka; Drita nuk është fajtorja.", Accuse = true });
        }

        public static CaseDefinition Card4()
        {
            var c = new CaseDefinition
            {
                Id = "karta4",
                CardNumber = 4,
                Level = 4,
                Seed = 404,
                Title = "Karta 4 — Kalimi i fshehtë",
                Kicker = "FAZA 4 · NIVELI 4",
                Objective = "Provo kush e mori dosjen nga Zyra dhe në cilën orë. Dosja lëviz vetëm bashkë me atë që e mori.",
                Premise = "Dosja e kontratave u zhduk nga Zyra e katit të parë gjatë mbrëmjes. Ora nuk dihet. Në Bibliotekë, rafti i vjetër duket i lëvizur.",
                Hours = HoursL4,
                Budget = 16,
                Par = 14,
                Type = CaseType.Vjedhja,
                ItemName = "dosja",
                ItemAcc = "dosjen"
            };
            Villa.ApplyRooms(c, RoomsL4, true);
            Villa.ApplySuspects(c, new[] { "A", "B", "D", "E", "F", "G" });
            Villa.SetSecretEdge(c, "BI", "ZY");
            c.CrimeRoom = c.RoomIndex("ZY");
            c.CrimeTime = 2;
            c.Culprit = c.SuspectIndex("F");
            c.Truth = new[]
            {
                Villa.Path(c, "KU", "HO", "SA", "SA", "HO"),
                Villa.Path(c, "DN", "SA", "SA", "SA", "DN"),
                Villa.Path(c, "HO", "SH", "KO", "KO", "SH"),
                Villa.Path(c, "SA", "BI", "SA", "HO", "SH"),
                Villa.Path(c, "SA", "BI", "ZY", "KO", "SH"),
                Villa.Path(c, "ZY", "ZY", "KO", "SH", "HO")
            };
            c.Cover = Villa.Path(c, "SA", "SA", "SA", "SA", "SA");
            c.PhysicalClues.Add(new PhysicalClue
            {
                Room = c.RoomIndex("BI"),
                Title = "Rafti i rrëshqitshëm",
                Text = "Pas librit të rëndë hapet një kalim i ngushtë drejt Zyrës. Lidhja Biblioteka–Zyra ekziston.",
                RevealsSecret = true
            });
            BaseRules(c);
            c.Rules.Add("Në çdo orë, secili mund të shkojë vetëm në një dhomë fqinje. Dhomat fqinje: " + Villa.EdgeList(c) + ".");
            c.Rules.Add("Dosja u vodh nga Zyra. Gjej kush e mori dhe në cilën orë.");
            c.Rules.Add("Para vjedhjes dosja është në Zyrë. Pas vjedhjes, ajo është gjithmonë me hajnin.");
            c.Rules.Add("Pyetja «A e ke parë dosjen?» kushton 1 pikë: tregon nëse dikush ishte në të njëjtën dhomë me dosjen.");
            c.Rules.Add("Butoni «Kërko» (1 pikë) kontrollon një dhomë. Mund të gjesh një kalim të fshehtë Biblioteka–Zyra.");
            Card4Tutorial(c);
            c.Prepare();
            return c;
        }

        // Udhezuesi i Kartes 4 — kerkimi i dhomes, dosja qe levin dhe kalimi i fshehte.
        static void Card4Tutorial(CaseDefinition c)
        {
            int A = 0, D = 2, E = 3, F = 4, G = 5;
            int bi = c.RoomIndex("BI");
            c.Tutorial.Add(new TutorialStep { Title = "Dosja u zhduk", Text = "Dosja e kontratave u mor nga Zyra; ora nuk dihet. Vila tani ka nëntë dhoma: përdhesën, katin e parë (Korridori, Zyra) dhe Bodrumin. Në Bibliotekë rafti duket i lëvizur." });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 1 · Kërko", Text = "Zgjidh Bibliotekën në vilën 3D dhe shtyp «Kërko dhomën · −1». Pa kalimin Biblioteka–Zyra, askush nuk arrin te Zyra nga Biblioteka në një orë.", SearchRoom = bi });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 2 · Q1", Text = "Pyet Elmazin: «Ku ishe në 21:00?» — përgjigjet Biblioteka.", Fill = Question.Make(E, QType.Q1, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 3 · Q3", Text = "Pyet Elmazin: «A e ke parë Fatmirin në 21:00?»", Fill = Question.Make(E, QType.Q3, 1, -1, F) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 4 · cover", Text = "Fatmiri pretendoi Sallonin; Elmazi e vendos në Bibliotekë. Deklarata për vetveten nuk e përjashton (R04) — por tani ke një dëshmitar të ndershëm kundër tij." });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 5 · Q6 dosja", Text = "Pyet Gentën: «A e ke parë dosjen në 21:00?» Para vjedhjes dosja është në Zyrë; pas saj udhëton me hajnin. Në 3D dosja e artë shfaqet në dhomat e mundshme.", Fill = Question.Make(G, QType.Q6, 1) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 6 · 22:00", Text = "Pyet Artën: «Ku ishe në 22:00?» Pastaj Fatmirin: «Kush ishte me ty në 22:00?» Cover-i i tij liston njerëz që ishin në Sallon — kontrolloji me Q3.", Fill = Question.Make(A, QType.Q1, 2) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 7", Text = "Pyet Fatmirin: «Kush ishte me ty në 22:00?»", Fill = Question.Make(F, QType.Q4, 2) });
            c.Tutorial.Add(new TutorialStep { Title = "Hapi 8", Text = "Pyet Dritën: «Ku ishe në 22:00?» Ajo ishte në Korridor, pranë Zyrës.", Fill = Question.Make(D, QType.Q1, 2) });
            c.Tutorial.Add(new TutorialStep { Title = "Akuza", Text = "Ngushto orën dhe personin. Akuzo: Fatmiri, Zyra, 22:00. Shkalla e artë Biblioteka–Zyra e bën këtë lëvizje të mundur.", Accuse = true });
        }

        // ── Karta 5 — Fajtori ──────────────────────────────────────────────
        // Te tria mekanizmat se bashku: grafi i levizjes, deshmitar gabimi,
        // kalimi i fshehte BI–ZY, indice fizike, 6 te dyshuar, 9 dhoma,
        // buxhet i ngushte (9 pike). Rasti me i veshtire i fiksuar.
        //
        // Krimi: Vrasja ne Bodrum ne 23:00
        // Fajtori: Blerimi (B) — shoferi
        // Gabimi: Fatmiri thote gabim per oren 21:00
        //
        // Tabela e vertetes (dhoma per ore):
        //   20:00  21:00  22:00  23:00  00:00
        // A: KU     HO     SA     DN     KU      (kuzhine–holli–sallon–ngrenie–kuzhine)
        // B: SA     HO     SH     BO     SH      (salon–holli–shkallet–bodrum–shkallet) ← FAJTORI
        // D: ZY     KO     SH     HO     HO      (zyra–korridor–shkallet–holli–holli)
        // E: BI     SA     SA     HO     SA      (biblioteka–sallon–sallon–holli–sallon)
        // F: DN     DN     KU     KU     DN      (ngrenie–ngrenie–kuzhine–kuzhine–ngrenie) — GABON ne 21:00
        // G: KO     ZY     ZY     KO     KO      (korridor–zyra–zyra–korridor–korridor)
        //
        // Mbulesa e Blerimit: SA → SA → SA → SA → SA
        public static CaseDefinition Card5()
        {
            var c = new CaseDefinition
            {
                Id = "karta5",
                CardNumber = 5,
                Level = 5,
                Seed = 505,
                Title = "Karta 5 — Fajtori",
                Kicker = "SFIDA FINALE · NIVELI 5",
                Objective = "Gjej fajtorin me buxhetin më të ngushtë deri tani. Çdo pyetje duhet të numërojë — gabime nuk lejohen.",
                Premise = "Gardiani i natës u gjet i vdekur në Bodrum, në 23:00. Vila ishte e mbyllur nga brenda — askush nuk hyri, askush nuk doli. Fajtori është mes gjashtë personave që ishin brenda.",
                Hours = HoursL4,
                Budget = 9,
                Par = 5, // rruga me provat forensike (tools/AlibiVerify); pa to, të njëjtat pyetje nuk mjaftojnë
                Type = CaseType.Vrasja,
                ErrorsAllowed = 1
            };

            // 9 dhoma, 6 te dyshuar, grafi i levizjes
            Villa.ApplyRooms(c, RoomsL4, true);
            Villa.ApplySuspects(c, new[] { "A", "B", "D", "E", "F", "G" });

            // Kalimi i fshehte Biblioteka–Zyra (si ne Karten 4)
            Villa.SetSecretEdge(c, "BI", "ZY");

            // Vrasja ne Bodrum (BO) ne 23:00 (indeksi 3)
            c.CrimeRoom = c.RoomIndex("BO");
            c.CrimeTime = 3;
            c.Culprit = c.SuspectIndex("B");

            // Tabela e vertetes — cdo levizje respekton grafin e fqinjeve
            // Fqinjet: HO–SA, HO–KU, HO–SH, SA–BI, SA–DN, KU–DN, SH–KO, KO–ZY, SH–BO
            c.Truth = new[]
            {
                //         20:00   21:00   22:00   23:00   00:00
                Villa.Path(c, "KU", "HO", "SA", "DN", "KU"),     // A — Arta: KU→HO→SA→DN→KU
                Villa.Path(c, "SA", "HO", "SH", "BO", "SH"),     // B — Blerimi (fajtori): SA→HO→SH→BO→SH
                Villa.Path(c, "ZY", "KO", "SH", "HO", "HO"),     // D — Drita: ZY→KO→SH→HO→HO
                Villa.Path(c, "BI", "SA", "SA", "HO", "SA"),      // E — Elmazi: BI→SA→SA→HO→SA
                Villa.Path(c, "DN", "DN", "KU", "KU", "DN"),      // F — Fatmiri: DN→DN→KU→KU→DN (gabon 21:00)
                Villa.Path(c, "KO", "ZY", "ZY", "KO", "KO")      // G — Genta: KO→ZY→ZY→KO→KO
            };

            // Mbulesa e fajtorit — Blerimi pretendon se ishte ne Sallon gjate gjithe mbrëmjes
            c.Cover = Villa.Path(c, "SA", "SA", "SA", "SA", "SA");

            // Deshmitari me gabim — Fatmiri (F) gabon per Q1 ne 21:00:
            // Thote se ishte ne Sallon (SA), ne fakt ishte ne Dhomën e ngrënies (DN)
            c.Mistakes.Add(new MistakeSpec
            {
                Suspect = c.SuspectIndex("F"),
                Type = QType.Q1,
                Time = 1,
                WrongRoom = c.RoomIndex("SA")
            });

            // Indice fizike ne Biblioteke — zbulimi i kalimit te fshehte
            c.PhysicalClues.Add(new PhysicalClue
            {
                Room = c.RoomIndex("BI"),
                Title = "Rafti i lëvizur",
                Text = "Librat në raftin e fundme janë rrëzuar. Pas tyre duket i njëjti kalim i ngushtë: Biblioteka lidhet me Zyrën e katit të parë.",
                RevealsSecret = true
            });

            // Indice fizike ne Bodrum — gjurme ne vend te krimit
            c.PhysicalClues.Add(new PhysicalClue
            {
                Room = c.RoomIndex("BO"),
                Title = "Gjurme balte",
                Text = "Në dyshemenë e Bodrumit ka gjurmë këpucësh me baltë. Gardiani kishte këpucë të pastra — dikush tjetër ka zbritur këtu.",
                RevealsSecret = false
            });

            // Indice fizike ne Shkallet — detyron lojtarin te vizitoje
            c.PhysicalClues.Add(new PhysicalClue
            {
                Room = c.RoomIndex("SH"),
                Title = "Çelësi i hedhur",
                Text = "Në shkallë, pranë murit, gjendet çelësi i Bodrumit. Dikush e ka lënë me nxitim duke u larguar.",
                RevealsSecret = false
            });

            Card5Forensics(c);

            BaseRules(c);
            c.Rules.Add("Në çdo orë, secili mund të shkojë vetëm në një dhomë fqinje. Dhomat fqinje: " + Villa.EdgeList(c) + ".");
            c.Rules.Add("Kujdes: një dëshmitar i ndershëm gabon një herë pa dashje. Një kontradiktë e vetme nuk mjafton për ta fajësuar.");
            c.Rules.Add("Butoni «Kërko» (1 pikë) kontrollon një dhomë për indice fizike.");
            c.Rules.Add("Objektet në dhoma dhe Vizioni Forensik janë falas. Gjurmët e mbledhura dërgohen në laborator: rezultati vjen pas 3 minutash.");
            c.Rules.Add("Provat fizike janë fakte: ndryshe nga deklaratat, nuk gënjejnë dhe nuk gabojnë. Por jo çdo objekt ka lidhje me krimin.");
            c.Prepare();
            return c;
        }

        // ---------------------------------------------------------------- Karta 5 · Forensika
        // Objektet dhe gjurmët përputhen me tabelën e së vërtetës së Kartës 5 (shih sipër).
        // Pozicionet janë në metra nga qoshja e dhomës, mbi mobiljet e HouseDressing.
        static void Card5Forensics(CaseDefinition c)
        {
            int A = c.SuspectIndex("A"), B = c.SuspectIndex("B"), D = c.SuspectIndex("D");
            int E = c.SuspectIndex("E"), F = c.SuspectIndex("F"), G = c.SuspectIndex("G");
            int ho = c.RoomIndex("HO"), sa = c.RoomIndex("SA"), bi = c.RoomIndex("BI"), dn = c.RoomIndex("DN");
            int ku = c.RoomIndex("KU"), sh = c.RoomIndex("SH"), ko = c.RoomIndex("KO"), zy = c.RoomIndex("ZY"), bo = c.RoomIndex("BO");

            // ---- Objekte (falas, menjëherë) ----
            c.Objects.Add(new ForensicObject
            {
                Id = 1, Room = ko, Name = "Telefoni i Gentës", Look = "phone", U = 6.6f, V = 0.9f, Y = 0.93f,
                Description = "Një telefon i harruar mbi konsolën e Korridorit, ende i ndezur.",
                Finding = "Thirrja e fundit u bë në 23:02, me sinjal nga Korridori. Genta ishte në Korridor në 23:00.",
                IsClue = true,
                Facts = new[] { Constraint.In(G, 3, ko) },
                Formal = "Genta(23:00) = Korridori"
            });
            c.Objects.Add(new ForensicObject
            {
                Id = 2, Room = bo, Name = "Thika e kuzhinës", Look = "knife", U = 3.0f, V = 3.5f, Y = 0.02f, Yaw = 30f,
                Description = "Arma e krimit, në dyshemenë e Bodrumit.",
                Finding = "Doreza është fshirë me kujdes: asnjë gjurmë. Thika vjen nga Kuzhina, por kushdo mund ta merrte gjatë mbrëmjes.",
                IsClue = false
            });
            c.Objects.Add(new ForensicObject
            {
                Id = 3, Room = ho, Name = "Ora e murit", Look = "clock", U = 3.0f, V = 11.85f, Y = 2.0f, Yaw = 180f,
                Description = "Ora e madhe e Hollit.",
                Finding = "Akrepat tregojnë 22:50. Ora mbetet prapa çdo natë: nuk thotë asgjë për krimin.",
                IsClue = false
            });
            c.Objects.Add(new ForensicObject
            {
                Id = 4, Room = sa, Name = "Kupa e verës", Look = "glass", U = 4.9f, V = 6.25f, Y = 0.66f,
                Description = "Një kupë vere gjysmë e pirë, me gjurmë buzëkuqi.",
                Finding = "Dikush pushoi këtu gjatë mbrëmjes. Salloni ishte plot gjithë natën: kjo nuk e ngushton dyshimin.",
                IsClue = false
            });
            c.Objects.Add(new ForensicObject
            {
                Id = 5, Room = dn, Name = "Pusulla e grisur", Look = "note", U = 6.9f, V = 6.3f, Y = 0.73f, Yaw = 15f,
                Description = "Një copë letre e grisur mbi tavolinën e ngrënies.",
                Finding = "«Takohemi pas darkës — E.» Duket si takim i fshehtë, por darka mbaroi në 20:30 dhe Bodrumi nuk përmendet. Nuk provon asgjë.",
                IsClue = false
            });
            c.Objects.Add(new ForensicObject
            {
                Id = 6, Room = bo, Name = "Fletorja e gardianit", Look = "note", U = 6.0f, V = 0.62f, Y = 1.13f,
                Description = "Blloku i shënimeve të gardianit, mbi raftin e Bodrumit.",
                Finding = "Shënimi i fundit, 22:40: «Gjithçka e qetë. Dera e Bodrumit e kyçur.» Pas kësaj gardiani nuk shkroi më asgjë. Nuk tregon kush zbriti.",
                IsClue = false
            });
            c.Objects.Add(new ForensicObject
            {
                Id = 7, Room = ho, Name = "Regjistri i derës", Look = "note", U = 2.4f, V = 11.1f, Y = 0.62f, Yaw = -10f,
                Description = "Libri ku shënohet kush i hap derën e vilës, mbi stolin e Hollit.",
                Finding = "Rreshti i fundit, me dorën e Elmazit: «23:00 — hapa derën për korrierin.» Korrieri e konfirmoi me firmë. Elmazi ishte në Holl në 23:00.",
                IsClue = true,
                Facts = new[] { Constraint.In(E, 3, ho) },
                Formal = "Elmazi(23:00) = Holli"
            });

            // ---- Gjurmë gishtash (shihen vetëm me Vizionin Forensik) ----
            c.Prints.Add(new Fingerprint { Id = 1, Room = ku, Surface = "doreza e dollapit", Suspect = A, U = 2.2f, V = 10.8f, Y = 0.9f, Yaw = 180f });
            c.Prints.Add(new Fingerprint { Id = 2, Room = bi, Surface = "gota", Prop = "glass", Suspect = -1, U = 7.0f, V = 6.5f, Y = 0.71f });
            c.Prints.Add(new Fingerprint { Id = 3, Room = sh, Surface = "parmaku i shkallëve", Prop = "post", Suspect = B, U = 2.1f, V = 1.0f, Y = 0.95f, Yaw = 90f });
            c.Prints.Add(new Fingerprint { Id = 4, Room = bo, Surface = "shishja e verës", Prop = "bottle", Suspect = -1, U = 3.7f, V = 2.8f, Y = 0.06f });
            c.Prints.Add(new Fingerprint { Id = 5, Room = zy, Surface = "korniza e dritares", Suspect = G, U = 4.32f, V = 11.8f, Y = 1.05f, Yaw = 180f });
            c.Prints.Add(new Fingerprint { Id = 6, Room = dn, Surface = "pjata", Prop = "plate", Suspect = F, U = 8.6f, V = 5.6f, Y = 0.73f, Flat = true });
            c.Prints.Add(new Fingerprint { Id = 7, Room = ho, Surface = "çelësi i dritës", Prop = "switch", Suspect = D, U = 0.12f, V = 3.3f, Y = 1.3f, Yaw = 90f });
            c.Prints.Add(new Fingerprint { Id = 8, Room = sa, Surface = "tavolina e kafesë", Suspect = E, U = 3.9f, V = 5.8f, Y = 0.67f, Flat = true });
        }
    }
}
