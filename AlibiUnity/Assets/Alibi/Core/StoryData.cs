using System.Collections.Generic;

namespace Alibi.Core
{
    // Pjesa 1 — Harku i historisë. Të gjitha tekstet e skenave dhe kalimet mes kartave janë këtu,
    // në një vend të vetëm, pa UnityEngine: CinematicController vetëm i luan.

    public enum StorySceneKind
    {
        CarNight,      // brenda makinës natën: shiu, fshirëset, telefoni
        Office,        // zyra e detektivit me një anëtar të familjes përballë
        OfficeKnock,   // detektivi rishikon shënimet; trokitje, hyn familja
        OfficeNight,   // vetëm në zyrë natën, dosjet mbi tavolinë
        PhoneCall,     // ekran i errët, vetëm telefoni
        VillaArrival,  // makina arrin te vila, detektivi ecën te dera
        VillaShelf,    // te hyrja e vilës; kamera shkon te rafti i lëvizur në Bibliotekë
        CaseCard       // dosja e rastit të radhës (titulli + premisa)
    }

    public sealed class StoryLine
    {
        public readonly string Speaker;  // null = tekst rrëfimi (pa emër)
        public readonly string Text;
        public readonly bool IsPhone;

        public StoryLine(string speaker, string text, bool isPhone = false)
        {
            Speaker = speaker;
            Text = text;
            IsPhone = isPhone;
        }
    }

    public sealed class StoryScene
    {
        public StorySceneKind Kind;
        public string Caption;          // p.sh. "RRUGA PËR NË VILË · 23:40"
        public float MinSeconds = 5f;   // skena zgjat të paktën kaq, edhe nëse dialogu mbaron më herët
        public int Card;                // për CaseCard: numri i kartës që hapet
        public string CardStory;        // për CaseCard: premisa e rrëfyer brenda historisë
        public readonly List<StoryLine> Lines = new List<StoryLine>();

        public StoryScene Say(string speaker, string text)
        {
            Lines.Add(new StoryLine(speaker, text));
            return this;
        }

        public StoryScene Phone(string text)
        {
            Lines.Add(new StoryLine(StoryData.PhoneVoice, text, true));
            return this;
        }

        public StoryScene Narrate(string text)
        {
            Lines.Add(new StoryLine(null, text));
            return this;
        }
    }

    public sealed class StoryBeat
    {
        public string Id;
        public int NextCard;            // karta që fillon pas kësaj sekuence
        public readonly List<StoryScene> Scenes = new List<StoryScene>();

        public StoryScene Add(StorySceneKind kind, string caption, float minSeconds)
        {
            var s = new StoryScene { Kind = kind, Caption = caption, MinSeconds = minSeconds };
            Scenes.Add(s);
            return s;
        }

        public StoryScene AddCaseCard(int card, string story)
        {
            var s = new StoryScene { Kind = StorySceneKind.CaseCard, Card = card, CardStory = story, MinSeconds = 0f };
            Scenes.Add(s);
            return s;
        }
    }

    public static class StoryData
    {
        public const string Family = "Familja Dushku";
        public const string Villa = "Vila Dushku";
        public const string Detective = "Detektivi";
        public const string Client = "Mira Dushku";
        public const string ClientColor = "#8E6FB5";
        public const string DetectiveColor = "#4A5568";
        public const string PhoneVoice = "Zë në telefon";

        public const string IntroId = "intro";
        public const int LastStoryCard = 5;

        // Teksti që shfaqet në menu kur historia ka mbaruar por Karta 5 ende nuk është në lojë.
        public const string FinaleComingNote = "Familja Dushku pret rastin e fundit. Karta 5 — finalja me laborator dhe gjurmë gishtash — vjen në versionin tjetër.";

        // Sekuenca që luhet para kartës `card`. Karta 1 ka intron; kartat 2–5 kanë kalimin pas kartës së mëparshme.
        public static StoryBeat BeatBefore(int card)
        {
            if (card <= 1) return Intro();
            return AfterCard(card - 1);
        }

        public static StoryBeat Beat(string id)
        {
            if (id == IntroId) return Intro();
            if (id != null && id.StartsWith("after"))
            {
                int n;
                if (int.TryParse(id.Substring(5), out n)) return AfterCard(n);
            }
            return null;
        }

        public static StoryBeat Intro()
        {
            var b = new StoryBeat { Id = IntroId, NextCard = 1 };

            b.Add(StorySceneKind.CarNight, "RRUGA E VJETËR · E PREMTE · 23:40", 7f)
                .Narrate("Shi i dendur. Rruga është bosh. Telefoni bie.")
                .Phone("Zoti detektiv, kemi nevojë për ju. Familja Dushku, Vila Dushku.")
                .Say(Detective, "Jam në rrugë. Mos prekni asgjë.");

            b.Add(StorySceneKind.Office, "ZYRA E DETEKTIVIT · TË NESËRMEN · 09:10", 12f)
                .Say(Client, "Në vilën tonë ka ndodhur diçka e tmerrshme. Pronari u gjet i vdekur në Bibliotekë.")
                .Say(Client, "Na ndihmoni, ju lutemi. Nuk mundemi të jetojmë aty.")
                .Say(Detective, "Do ta zgjidh. Çdo rast, një nga një.");

            b.Add(StorySceneKind.VillaArrival, Villa.ToUpperInvariant() + " · 21:30", 10f)
                .Narrate("Vila Dushku. Dritat janë ndezur, por askush nuk fle.")
                .Say(Detective, "Katër të dyshuar. Një gënjeshtar. Le të fillojmë.");

            b.AddCaseCard(1, "Rasti i parë i familjes Dushku. Pronari i vilës, Agron Dushku, u gjet i vdekur në Bibliotekë. Katër njerëz ishin në shtëpi atë mbrëmje — dhe njëri prej tyre gënjen.");
            return b;
        }

        public static StoryBeat AfterCard(int solved)
        {
            var b = new StoryBeat { Id = "after" + solved, NextCard = solved + 1 };
            switch (solved)
            {
                case 1:
                    b.Add(StorySceneKind.PhoneCall, "TRI DITË MË VONË · 22:15", 6f)
                        .Phone("Punë e mirë, detektiv. Por ka ndodhur diçka tjetër...")
                        .Say(Detective, "Po vij menjëherë.");
                    b.AddCaseCard(2, "Familja Dushku kishte një mysafir për darkë. Në 22:00 ai u gjet i vdekur në Korridorin e katit të parë. Shkallët janë rruga e vetme lart — dhe askush nuk teleportohet.");
                    return b;
                case 2:
                    b.Add(StorySceneKind.OfficeKnock, "ZYRA E DETEKTIVIT · E HËNË · 18:05", 10f)
                        .Narrate("Dy raste të mbyllura. Shënimet ende mbi tavolinë.")
                        .Narrate("Dikush troket në derë.")
                        .Say(Client, "Ka ndodhur përsëri.")
                        .Say(Client, "Kujdestari i Bibliotekës... dhe dorëshkrimi i gjyshit tim është zhdukur.")
                        .Say(Detective, "Kësaj radhe dikush do të gabojë pa dashje. Do t'i dëgjoj me kujdes.");
                    b.AddCaseCard(3, "Dorëshkrimi i vjetër i familjes Dushku u zhduk nga Biblioteka dhe kujdestari u gjet i vdekur aty, në 22:00. Një dëshmitar i ndershëm do të gabojë një herë — një kontradiktë e vetme nuk mjafton.");
                    return b;
                case 3:
                    b.Add(StorySceneKind.VillaShelf, Villa.ToUpperInvariant() + " · HYRJA · 20:40", 9f)
                        .Say(Detective, "Diçka nuk shkon me këtë Bibliotekë.")
                        .Say(Detective, "Ai raft... nuk ishte kështu herën e kaluar. Dikush e ka lëvizur.")
                        .Narrate("Pas raftit, një rrymë e ftohtë ajri.");
                    b.AddCaseCard(4, "Dosja e kontratave të familjes Dushku u zhduk nga Zyra e katit të parë. Ora nuk dihet. Rafti i lëvizur në Bibliotekë mund të fshehë një kalim — kërko dhomën për ta gjetur.");
                    return b;
                case 4:
                    b.Add(StorySceneKind.OfficeNight, "ZYRA E DETEKTIVIT · NATË · 01:20", 10f)
                        .Narrate("Katër dosje mbi tavolinë. Vrasje, sabotim, vjedhje — e njëjta shtëpi, e njëjta familje.")
                        .Phone("Kjo është e fundit. Nëse e zgjidh këtë, familja mund të kthehet.")
                        .Say(Detective, "Atëherë le ta mbyllim. Një herë e përgjithmonë.");
                    b.AddCaseCard(5, "Dosja më e vështirë. Të tria llojet e krimit — vrasje, sabotim, vjedhje — janë bërë nga i njëjti person. Këtë herë ke mjete të reja: vizionin forensik dhe laboratorin.");
                    return b;
            }
            return null;
        }
    }
}
