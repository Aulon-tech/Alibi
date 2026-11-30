using System;
using Alibi.Core;

class Program
{
    static void Assert(bool ok, string msg)
    {
        if (!ok) { Console.WriteLine("FAIL: " + msg); Environment.Exit(1); }
        Console.WriteLine("OK  " + msg);
    }

    // "B,2,-1,SH" = Blerimi, Q2, ora -1, dhoma SH; "B,1,3" = Blerimi, Q1, ora 3
    static AskOutcome AskStep(GameSession g, string step)
    {
        var c = g.Case;
        var p = step.Split(',');
        int t = int.Parse(p[2]);
        int room = p.Length > 3 ? c.RoomIndex(p[3]) : -1;
        return g.Ask(Question.Make(c.SuspectIndex(p[0]), (QType)int.Parse(p[1]), t, room));
    }

    // Karta 5: provat forensike janë fakte; rruga e provuar fitohet brenda par-it.
    static void CheckCard5()
    {
            // ---------------- Karta 5 · Forensika ----------------
            var c5 = LevelCards.Card5();
            Assert(c5.HasForensics && c5.Objects.Count >= 5 && c5.Prints.Count >= 6, "Card5 has objects and fingerprints");
            foreach (var f in Forensics.AllFacts(c5))
                foreach (var k in f.Constraints)
                {
                    var path = c5.Truth[k.S];
                    bool holds = k.Kind == ConsKind.In ? path[k.T] == k.R
                        : k.Kind == ConsKind.NotIn ? path[k.T] != k.R
                        : k.Kind == ConsKind.Ever ? (Array.IndexOf(path, k.R) >= 0) == k.V : true;
                    Assert(holds, "fact holds in truth: " + f.Formal);
                }
            int sol5;
            Assert(CaseGenerator.IsUniqueAllowingSecret(c5, out sol5), "Card5 unique sol=" + sol5);

            // Same three questions to Blerimi: without forensics the honest-mistake rule keeps the case open.
            string[] blerimi = { "B,2,-1,SH", "B,1,3", "B,1,0" };
            var plain = new GameSession(LevelCards.Card5());
            foreach (var step in blerimi) AskStep(plain, step);
            Assert(plain.Eval.ViableCount > 1, "Card5 without forensics: still " + plain.Eval.ViableCount + " viable after 3 questions");

            var g5 = new GameSession(LevelCards.Card5());
            var k5 = g5.Case;
            foreach (var o in k5.Objects) Assert(g5.ExamineObject(o.Id).Accepted, "examine " + o.Name);
            Assert(g5.Spent == 0, "objects are free");
            Assert(!g5.Eval.Candidate[k5.SuspectIndex("G")] && !g5.Eval.Candidate[k5.SuspectIndex("E")], "phone clears Genta, door register clears Elmazi");
            foreach (var p in k5.Prints) Assert(g5.CollectPrint(p.Id), "collect print #" + p.Id);
            var sent = g5.SendToLab();
            Assert(sent.Count == k5.Prints.Count && g5.CountPrints(PrintStatus.InLab) == sent.Count, "all prints in lab");
            var lab = g5.CompleteLab(sent);
            Console.WriteLine("  " + lab.Message);
            Assert(g5.CountPrints(PrintStatus.Analyzed) == k5.Prints.Count && g5.Spent == 0, "lab analyzed, still free");
            Assert(!g5.Eval.Candidate[k5.SuspectIndex("F")], "Fatmiri cleared by dining-room print + movement graph");
            foreach (var step in blerimi) Console.WriteLine("  " + step + " -> " + AskStep(g5, step).Statement.Text);
            Assert(g5.Eval.ViableCount == 1 && g5.Eval.ViableK[0] == k5.Culprit, "only Blerimi remains");
            g5.Accuse(k5.Culprit, k5.CrimeRoom, k5.CrimeTime);
            Console.WriteLine("  phase=" + g5.Phase + " spent=" + g5.Spent + " stars=" + g5.Stars + " (budget " + k5.Budget + ", par " + k5.Par + ")");
            Assert(g5.Phase == Phase.Won && g5.Spent <= k5.Par, "Card5 won within par using forensics");
            bool factInChain = false;
            foreach (var ch in g5.Verdict.Chain) foreach (var st in ch.Reason) if (st.IsFact) factInChain = true;
            Assert(factInChain, "exclusion chain cites physical evidence");
    }

    static void Main()
    {
        for (int k = 1; k <= 3; k++)
        {
            int solutions;
            Assert(CaseGenerator.IsUnique(LevelCards.Card(k), new CspSolver(LevelCards.Card(k)), out solutions), "Karta " + k);
        }

        CheckCard5();

        var c4 = LevelCards.Card4();
        Assert(c4.HasItem && !c4.CrimeTimeKnown, "Card4 is a real theft (item + unknown time)");
        for (int s = 0; s < c4.N; s++) Assert(c4.PathValid(c4.Truth[s]), "truth " + c4.Suspects[s].Id);
        Assert(c4.PathValid(c4.Cover), "cover");
        Assert(!c4.PathValidKnown(c4.Truth[c4.Culprit]), "known graph blocks culprit");
        int sol;
        Assert(CaseGenerator.IsUniqueAllowingSecret(c4, out sol), "unique with secret sol=" + sol);
        Assert(!c4.SecretEdgeActive && c4.PathRooms != null, "restored hidden secret after check");
        var route = new System.Collections.Generic.List<Question>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int computedPar = ParPolicy.Compute(LevelCards.Card4(), new CspSolver(LevelCards.Card4()), 40, route);
        sw.Stop();
        Assert(computedPar <= c4.Par, "ParPolicy with search + Q6 = " + computedPar + " <= par " + c4.Par);
        Assert(sw.ElapsedMilliseconds < 4000, "ParPolicy Card4 under 4s (got " + sw.ElapsedMilliseconds + "ms)");

        var g = new GameSession(LevelCards.Card4());
        var c = g.Case;
        Assert(g.SearchRoom(c.RoomIndex("BI")).Accepted && c.SecretEdgeActive, "R06 search");
        string[] steps = { "A,1,2", "F,4,2", "B,3,2,F", "A,3,2,F", "D,1,2", "D,3,2,G", "E,1,1", "E,3,1,F", "G,6,1", "A,3,2,B", "E,1,4", "E,6,4" };
        foreach (var step in steps)
        {
            var p = step.Split(',');
            var q = Question.Make(c.SuspectIndex(p[0]), (QType)int.Parse(p[1]), int.Parse(p[2]), -1, p.Length > 3 ? c.SuspectIndex(p[3]) : -1);
            var o = g.Ask(q);
            Console.WriteLine("  " + step + " -> " + o.Statement.Text);
        }
        Assert(g.Eval.ViableCount == 1 && g.Eval.ViableK[0] == c.Culprit && g.Eval.ViableTau[0] == 2, "only Fatmiri at 22:00 remains");
        var acc = g.Accuse(c.Culprit, c.CrimeRoom, 2);
        Console.WriteLine("  phase=" + g.Phase + " spent=" + g.Spent + " stars=" + g.Stars);
        Assert(g.Phase == Phase.Won, "Card4 won");

        var g1 = new GameSession(LevelCards.Card1());
        g1.Ask(Question.Make(0, QType.Q4, 1));
        g1.Ask(Question.Make(0, QType.Q2, -1, g1.Case.RoomIndex("BI")));
        g1.Ask(Question.Make(1, QType.Q3, 1, -1, 0));
        g1.Ask(Question.Make(1, QType.Q2, -1, g1.Case.RoomIndex("BI")));
        Assert(g1.Accuse(2, g1.Case.RoomIndex("BI"), 1).Accepted && g1.Phase == Phase.Won, "Card1 intact");

        Console.WriteLine("ALL CHECKS PASSED");
    }
}
