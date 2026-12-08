using System;
using System.Collections.Generic;

namespace Alibi.Core
{
    // Kontrolluesi i alibisë — formula e lëvizjes (rregulli R02).
    //
    // Formula: një person që thuhet se ishte në dhomën A në orën tA dhe në dhomën B në orën tB
    // ka nevojë për d(A, B) kalime, ku d = rruga më e shkurtër në grafin e dhomave (CaseDefinition.Distance,
    // BFS). Në një orë bëhet të shumtën një kalim. Prandaj:
    //
    //     e pamundur  ⇔  d(A, B) = ∞  ose  d(A, B) > |tB − tA|
    //
    // Invariantet (të testuara te CoreTests):
    //   I1  Simetria: Check(A,tA,B,tB) = Check(B,tB,A,tA).
    //   I2  E njëjta dhomë është gjithmonë e mundur: d(A, A) = 0.
    //   I3  Në të njëjtën orë dy dhoma të ndryshme janë të pamundura (një person, një dhomë për orë — R01).
    //   I4  Monotonia: nëse çifti është i mundur me |Δt| orë, mbetet i mundur me më shumë orë.
    //   I5  Rruga e vërtetë e çdo personi nuk shënohet kurrë e pamundur (me hartën e plotë të botës).
    //
    // Kufiri i logjikës: kalimi i kontrollit do të thotë vetëm «e mundur, nuk përjashtohet».
    // Fajtori mund të gënjejë me një alibi që i bindet hartës. Prandaj AlibiStatus nuk ka vlerë «e vërtetë»
    // dhe kontrolluesi nuk e ndryshon kurrë sesionin dhe nuk nxjerr askënd jashtë dyshimit.
    // Edhe «e pamundur» do të thotë vetëm se të paktën një deklaratë është e pasaktë:
    // mund të jetë gënjeshtër e fajtorit ose gabim i një dëshmitari të ndershëm (R05).

    public enum AlibiStatus
    {
        NoClaims,             // ende asnjë deklaratë për vendndodhjen e këtij personi
        PossibleNotRuledOut,  // i bindet hartës; NUK do të thotë se është e vërtetë
        Impossible            // të paktën dy pozicione nuk mund të jenë të dyja të vërteta
    }

    public struct AlibiClaim
    {
        public int StatementId;
        public int Room;
        public int Time;
        public bool IsFact;   // provë fizike (Karta 5), jo fjalë e të dyshuarit
    }

    public sealed class AlibiConflict
    {
        public AlibiClaim First;
        public AlibiClaim Second;
        public int MovesNeeded;     // −1 = dhoma nuk arrihet fare
        public int HoursAvailable;
    }

    public sealed class AlibiReport
    {
        public int Suspect;
        public AlibiStatus Status;
        public readonly List<AlibiClaim> Claims = new List<AlibiClaim>();
        public readonly List<AlibiConflict> Conflicts = new List<AlibiConflict>();
    }

    public static class AlibiChecker
    {
        // Sa kalime duhen nga a te b me hartën që njihet tani (−1 = e paarritshme).
        public static int MovesNeeded(CaseDefinition c, int roomA, int roomB)
        {
            return c.Distance(roomA, roomB);
        }

        // Formula: true = e mundur / nuk përjashtohet; false = e pamundur.
        public static bool PairPossible(CaseDefinition c, int roomA, int timeA, int roomB, int timeB)
        {
            Validate(c, roomA, timeA);
            Validate(c, roomB, timeB);
            int moves = MovesNeeded(c, roomA, roomB);
            if (moves < 0) return false;
            return moves <= Math.Abs(timeB - timeA);
        }

        // Kontrollon deklaratat që një i dyshuar ka dhënë për veten (dhe provat fizike për të).
        // Dëshmitë e të tjerëve nuk hyjnë: mund të vijnë nga fajtori që gënjen.
        public static AlibiReport Check(CaseDefinition c, IList<Statement> statements, int suspect)
        {
            if (suspect < 0 || suspect >= c.N) throw new ArgumentOutOfRangeException(nameof(suspect));
            var report = new AlibiReport { Suspect = suspect };
            foreach (var st in statements)
            {
                if (st == null || st.Constraints == null) continue;
                bool own = st.Suspect == suspect;
                if (!own && !st.IsFact) continue;
                foreach (var k in st.Constraints)
                {
                    if (k.Kind != ConsKind.In || k.S != suspect) continue;
                    if (k.R < 0 || k.R >= c.RoomCount || k.T < 0 || k.T >= c.T) continue;
                    report.Claims.Add(new AlibiClaim { StatementId = st.Id, Room = k.R, Time = k.T, IsFact = st.IsFact });
                }
            }
            for (int i = 0; i < report.Claims.Count; i++)
            {
                for (int j = i + 1; j < report.Claims.Count; j++)
                {
                    var a = report.Claims[i];
                    var b = report.Claims[j];
                    if (PairPossible(c, a.Room, a.Time, b.Room, b.Time)) continue;
                    report.Conflicts.Add(new AlibiConflict
                    {
                        First = a.Time <= b.Time ? a : b,
                        Second = a.Time <= b.Time ? b : a,
                        MovesNeeded = MovesNeeded(c, a.Room, b.Room),
                        HoursAvailable = Math.Abs(b.Time - a.Time)
                    });
                }
            }
            report.Status = report.Claims.Count == 0 ? AlibiStatus.NoClaims
                : report.Conflicts.Count > 0 ? AlibiStatus.Impossible
                : AlibiStatus.PossibleNotRuledOut;
            return report;
        }

        // Deklarata është pjesë e një konflikti lëvizjeje?
        public static bool InConflict(AlibiReport report, int statementId)
        {
            foreach (var k in report.Conflicts)
                if (k.First.StatementId == statementId || k.Second.StatementId == statementId) return true;
            return false;
        }

        // Shpjegimi për lojtarin, me fjalë të thjeshta.
        public static string Explain(CaseDefinition c, AlibiReport report)
        {
            string who = c.Suspects[report.Suspect].Def;
            switch (report.Status)
            {
                case AlibiStatus.NoClaims:
                    return who + " ende nuk ka thënë ku ishte.";
                case AlibiStatus.PossibleNotRuledOut:
                    return "Alibia e mundur: ajo që " + who + " ka thënë i bindet hartës. Kjo nuk e provon të vërtetë dhe nuk e nxjerr jashtë dyshimit.";
                default:
                    var k = report.Conflicts[0];
                    string need = k.MovesNeeded < 0 ? "nuk ka rrugë fare" : "duhen " + k.MovesNeeded + " kalime";
                    string have = k.HoursAvailable == 0 ? "në të njëjtën orë" : "por kanë kaluar vetëm " + k.HoursAvailable + " orë";
                    return "E pamundur: " + who + " nuk mund të ishte në " + c.Rooms[k.First.Room].Loc + " në " + c.Hours[k.First.Time]
                        + " dhe në " + c.Rooms[k.Second.Room].Loc + " në " + c.Hours[k.Second.Time] + " (" + need + ", " + have + ")."
                        + " Të paktën njëra deklaratë është e pasaktë: gënjeshtër ose gabim i ndershëm (R05).";
            }
        }

        static void Validate(CaseDefinition c, int room, int time)
        {
            if (room < 0 || room >= c.RoomCount) throw new ArgumentOutOfRangeException(nameof(room));
            if (time < 0 || time >= c.T) throw new ArgumentOutOfRangeException(nameof(time));
        }
    }
}
