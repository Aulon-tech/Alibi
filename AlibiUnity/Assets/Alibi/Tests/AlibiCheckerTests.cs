using System.Collections.Generic;
using Alibi.Core;
using NUnit.Framework;

namespace Alibi.Tests
{
    // Formula: e pamundur ⇔ d(A,B) = ∞ ose d(A,B) > |tB − tA|. Invariantet I1–I5 janë te AlibiChecker.cs.
    public class AlibiCheckerTests
    {
        static IEnumerable<CaseDefinition> Cards()
        {
            for (int k = 1; k <= 5; k++)
            {
                var c = LevelCards.Card(k);
                if (c.CardNumber != k) continue; // karta nuk ekziston në këtë build
                if (c.PathRooms == null) c.Prepare();
                yield return c;
            }
        }

        static Statement Claim(int id, int suspect, int time, int room, bool fact = false)
        {
            return new Statement
            {
                Id = id,
                Suspect = fact ? -1 : suspect,
                IsFact = fact,
                Text = "test",
                Constraints = new[] { Constraint.In(suspect, time, room) }
            };
        }

        // Dy dhoma me largësi ≥ 2 në grafin e Kartës 2.
        static void FarPair(CaseDefinition c, out int a, out int b)
        {
            for (a = 0; a < c.RoomCount; a++)
                for (b = 0; b < c.RoomCount; b++)
                    if (c.Distance(a, b) >= 2) return;
            Assert.Fail("Karta 2 nuk ka dy dhoma me largësi ≥ 2");
            a = b = -1;
        }

        [Test]
        public void Formula_DhomaLarg_NeOrenPasardhese_EshtePamundur()
        {
            var c = LevelCards.Card2();
            if (c.PathRooms == null) c.Prepare();
            int a, b;
            FarPair(c, out a, out b);
            int d = c.Distance(a, b);
            Assert.IsFalse(AlibiChecker.PairPossible(c, a, 0, b, d - 1), "d kalime në d−1 orë duhet të jetë e pamundur");
            Assert.IsTrue(AlibiChecker.PairPossible(c, a, 0, b, d), "d kalime në d orë duhet të jetë e mundur");
        }

        [Test]
        public void I1_Simetria_I2_I3_I4_NeTeGjithaKartat()
        {
            foreach (var c in Cards())
            {
                for (int a = 0; a < c.RoomCount; a++)
                {
                    for (int b = 0; b < c.RoomCount; b++)
                    {
                        for (int ta = 0; ta < c.T; ta++)
                        {
                            for (int tb = 0; tb < c.T; tb++)
                            {
                                bool ab = AlibiChecker.PairPossible(c, a, ta, b, tb);
                                Assert.AreEqual(ab, AlibiChecker.PairPossible(c, b, tb, a, ta), "I1 simetria, karta " + c.CardNumber);
                                if (a == b) Assert.IsTrue(ab, "I2 e njëjta dhomë");
                                if (ta == tb && a != b) Assert.IsFalse(ab, "I3 një dhomë për orë");
                                if (ab && tb + 1 < c.T) Assert.IsTrue(AlibiChecker.PairPossible(c, a, ta, b, tb + 1) || tb < ta, "I4 monotonia, karta " + c.CardNumber);
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void I5_RrugaEVerteteNukShenohetKurrePamundur()
        {
            foreach (var card in Cards())
            {
                // Harta e plotë e botës: kalimi i fshehtë llogaritet si i hapur (rruga e vërtetë mund ta përdorë).
                var c = LevelCards.Card(card.CardNumber);
                if (c.PathRooms == null) c.Prepare();
                if (c.SecretEdgeExists) c.ActivateSecretEdge();
                for (int s = 0; s < c.N; s++)
                {
                    var truth = new List<Statement>();
                    for (int t = 0; t < c.T; t++) truth.Add(Claim(t + 1, s, t, c.Truth[s][t]));
                    var report = AlibiChecker.Check(c, truth, s);
                    Assert.AreEqual(AlibiStatus.PossibleNotRuledOut, report.Status,
                        "Karta " + c.CardNumber + ", " + c.Suspects[s].Name + ": rruga e vërtetë u shënua e pamundur");
                }
            }
        }

        [Test]
        public void Kontrolli_GjenKonfliktin_DheShpjegonPse()
        {
            var c = LevelCards.Card2();
            if (c.PathRooms == null) c.Prepare();
            int a, b;
            FarPair(c, out a, out b);
            var statements = new List<Statement> { Claim(1, 0, 0, a), Claim(2, 0, 1, b), Claim(3, 1, 1, b) };
            var report = AlibiChecker.Check(c, statements, 0);
            Assert.AreEqual(AlibiStatus.Impossible, report.Status);
            Assert.AreEqual(2, report.Claims.Count, "dëshmia e personit tjetër (#3) nuk hyn në alibinë e tij");
            Assert.AreEqual(1, report.Conflicts.Count);
            Assert.IsTrue(AlibiChecker.InConflict(report, 1) && AlibiChecker.InConflict(report, 2));
            Assert.IsFalse(AlibiChecker.InConflict(report, 3));
            StringAssert.StartsWith("E pamundur:", AlibiChecker.Explain(c, report));
            StringAssert.Contains("R05", AlibiChecker.Explain(c, report), "e pamundur ≠ fajtor: mund të jetë gabim i ndershëm");
        }

        [Test]
        public void ProvaFizike_KontrollohetKundrejtDeklarates()
        {
            var c = LevelCards.Card2();
            if (c.PathRooms == null) c.Prepare();
            int a, b;
            FarPair(c, out a, out b);
            var statements = new List<Statement> { Claim(1, 2, 0, a), Claim(2, 2, 1, b, fact: true) };
            var report = AlibiChecker.Check(c, statements, 2);
            Assert.AreEqual(AlibiStatus.Impossible, report.Status);
            Assert.IsTrue(report.Claims[1].IsFact);
        }

        [Test]
        public void Kufiri_AlibiEMundurNukEshteEVertete_EdheGenjeshtraEFajtoritKalon()
        {
            var g = new GameSession(LevelCards.Card1());
            var c = g.Case;
            var before = (bool[])g.Eval.Candidate.Clone();
            var o = g.Ask(Question.Make(c.Culprit, QType.Q1, c.CrimeTime));
            Assert.IsTrue(o.Accepted, o.Message);
            var lie = o.Statement.Constraints[0];
            Assert.AreNotEqual(c.CrimeRoom, lie.R, "fajtori duhet të gënjejë për orën e krimit");

            var candidatesAfterAsk = (bool[])g.Eval.Candidate.Clone();
            var report = AlibiChecker.Check(c, g.Statements, c.Culprit);

            Assert.AreEqual(AlibiStatus.PossibleNotRuledOut, report.Status, "gënjeshtra i bindet hartës, ndaj del vetëm «e mundur»");
            Assert.IsTrue(g.Eval.Candidate[c.Culprit], "alibia e mundur nuk e nxjerr fajtorin jashtë dyshimit");
            CollectionAssert.AreEqual(candidatesAfterAsk, g.Eval.Candidate, "kontrolluesi nuk e ndryshon sesionin");
            StringAssert.Contains("nuk e provon të vërtetë", AlibiChecker.Explain(c, report));
            Assert.AreEqual(before.Length, g.Eval.Candidate.Length);
        }

        [Test]
        public void PaDeklarata_PaStatus()
        {
            var c = LevelCards.Card1();
            Assert.AreEqual(AlibiStatus.NoClaims, AlibiChecker.Check(c, new List<Statement>(), 0).Status);
        }
    }
}
