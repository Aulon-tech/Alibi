using System.Collections.Generic;

namespace Alibi.Core
{
    // Karta 5 — mjetet forensike: objekte fizike në dhoma dhe gjurmë gishtash.
    // Ndryshe nga deklaratat, provat fizike janë FAKTE: zgjidhësi nuk i hedh kurrë poshtë,
    // as si gënjeshtër e fajtorit, as si gabim i dëshmitarit të ndershëm.
    // Pozicionet (U, V, Y) janë në metra nga qoshja (X0, Z0) e dhomës dhe mbi dyshemenë e saj.

    public enum PrintStatus { Hidden, Collected, InLab, Analyzed }

    public sealed class ForensicObject
    {
        public int Id;
        public int Room;
        public string Name;
        public string Look;          // forma 3D: knife, glass, note, bottle, phone, clock
        public float U, V, Y, Yaw;
        public string Description;   // si duket
        public string Finding;       // çfarë i tregon detektivit
        public bool IsClue;          // false = gjurmë e rreme (red herring)
        public Constraint[] Facts = new Constraint[0];
        public string Formal;
    }

    public sealed class Fingerprint
    {
        public int Id;
        public int Room;
        public string Surface;       // p.sh. "doreza e dollapit"
        public string Prop;          // sendi ku qëndron gjurma: glass, plate, post, switch, sill, bottle, cupboard, table
        public int Suspect = -1;     // -1 = «I panjohur»
        public float U, V, Y, Yaw;   // Yaw: drejtimi nga i cili shihet gjurma në mur
        public bool Flat;            // gjurmë mbi sipërfaqe horizontale (tavolinë)
        public bool Unknown { get { return Suspect < 0; } }
    }

    public static class Forensics
    {
        public const int FactIdBase = 1000;

        public static string PrintLabel(CaseDefinition c, Fingerprint p)
        {
            return "Gjurmë #" + p.Id + " — nga " + c.Rooms[p.Room].Name + " (" + p.Surface + ")";
        }

        public static string MatchName(CaseDefinition c, Fingerprint p)
        {
            return p.Unknown ? "I panjohur" : c.Suspects[p.Suspect].Name;
        }

        // Gjinorja nga kallëzorja: Artën → Artës, Blerimin → Blerimit.
        public static string Genitive(SuspectInfo s)
        {
            string acc = s.Acc ?? s.Name;
            if (acc.EndsWith("ën")) return acc.Substring(0, acc.Length - 1) + "s";
            if (acc.EndsWith("n")) return acc.Substring(0, acc.Length - 1) + "t";
            return s.Name;
        }

        public static ForensicObject Object(CaseDefinition c, int id)
        {
            foreach (var o in c.Objects) if (o.Id == id) return o;
            return null;
        }

        public static Fingerprint Print(CaseDefinition c, int id)
        {
            foreach (var p in c.Prints) if (p.Id == id) return p;
            return null;
        }

        // Fakti që sjell një gjurmë e analizuar: personi ka qenë në atë dhomë të paktën një herë.
        public static Statement PrintFact(CaseDefinition c, Fingerprint p, int id)
        {
            if (p.Unknown) return null;
            var s = c.Suspects[p.Suspect];
            var room = c.Rooms[p.Room];
            return new Statement
            {
                Id = id,
                Suspect = -1,
                IsFact = true,
                Text = "Laboratori: gjurma #" + p.Id + " (" + p.Surface + ") është e " + Genitive(s) + ". " + s.Def + " ka qenë në " + room.Loc + ".",
                Formal = "∃t: " + s.Name + "(t) = " + room.Name,
                Constraints = new[] { Constraint.Ever(p.Suspect, p.Room, true) },
                QuestionText = PrintLabel(c, p)
            };
        }

        public static Statement ObjectFact(CaseDefinition c, ForensicObject o, int id)
        {
            if (!o.IsClue || o.Facts.Length == 0) return null;
            return new Statement
            {
                Id = id,
                Suspect = -1,
                IsFact = true,
                Text = o.Name + ": " + o.Finding,
                Formal = o.Formal,
                Constraints = o.Facts,
                QuestionText = o.Name + " · " + c.Rooms[o.Room].Name
            };
        }

        public static List<Statement> AllFacts(CaseDefinition c)
        {
            var list = new List<Statement>();
            int id = FactIdBase;
            foreach (var o in c.Objects)
            {
                var st = ObjectFact(c, o, ++id);
                if (st != null) list.Add(st);
            }
            foreach (var p in c.Prints)
            {
                var st = PrintFact(c, p, ++id);
                if (st != null) list.Add(st);
            }
            return list;
        }
    }
}
