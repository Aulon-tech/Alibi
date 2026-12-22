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

        // Teksti qe shfaqet ne menu kur historia ka mbaruar.
        public const string FinaleComingNote = "Të pesë rastet e familjes Dushku janë mbyllur. Vila është e qetë.";

        // Sekuenca qe luhet para kartes `card`. Karta 1 ka intron; kartat 2–5 kane kalimin pas kartes se meparshme.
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

            b.Add(StorySceneKind.CarNight, "RRUGA PËR NË QYTET · E PREMTE · 23:40", 8f)
                .Narrate("Shi i dendur. Fshirëset nuk po dalin dot me të.")
                .Phone("Zoti detektiv? Më falni për orën. Jam Mira Dushku.")
                .Phone("A mund të vijmë te ju nesër? Kemi një rast, dhe policia e mbylli për tri ditë.")
                .Say(Detective, "Ejani në nëntë. Sillni gjithçka që keni, edhe atë që ju duket pa vlerë.");

            b.Add(StorySceneKind.Office, "ZYRA E DETEKTIVIT · TË SHTUNËN · 09:10", 13f)
                .Narrate("Vjen e vetme. Pallton nuk e heq.")
                .Say(Client, "Vëllai im, Agroni, u gjet i vdekur në Bibliotekë. Të premten, rreth nëntë.")
                .Say(Client, "Dera ishte e hapur. Në shtëpi ishim katër veta, pa të.")
                .Say(Detective, "Çfarë tha policia?")
                .Say(Client, "Thanë se ra. Rafti, qilimi, mosha. Unë e di se nuk ra.")
                .Say(Detective, "Atëherë njëri nga ata të katërt e di si ndodhi. Do të flas me secilin.");

            b.Add(StorySceneKind.VillaArrival, Villa.ToUpperInvariant() + " · 21:30", 10f)
                .Narrate("Vila mbi kodër. Dritat ndezur në çdo dritare, por asnjë hije që lëviz.")
                .Say(Detective, "E njëjta orë si atë mbrëmje. Dua ta shoh shtëpinë ashtu siç e pa ai.")
                .Narrate("Katër njerëz e presin brenda. Secili me një mbrëmje për të treguar.");

            b.AddCaseCard(1, "Agron Dushku, pronari i vilës, u gjet i vdekur në Bibliotekë të premten në 21:00. Në shtëpi ishin katër veta dhe asnjëri nuk pranon se pa gjë. Pyet secilin ku ishte, orë pas ore, dhe shiko cila mbrëmje nuk rri në këmbë.");
            return b;
        }

        public static StoryBeat AfterCard(int solved)
        {
            var b = new StoryBeat { Id = "after" + solved, NextCard = solved + 1 };
            switch (solved)
            {
                case 1:
                    b.Add(StorySceneKind.PhoneCall, "TRI DITË MË VONË · 22:15", 7f)
                        .Phone("Detektiv, ndodhi diçka tjetër.")
                        .Phone("Luani, ortaku i Agronit. Erdhi për darkë. E gjetëm në korridor.")
                        .Say(Detective, "Mos lëvizni asgjë dhe mos dilni nga salloni. Jam në rrugë.");
                    b.AddCaseCard(2, "Luan Krasniqi, ortaku i Agronit, erdhi për darkë dhe nuk doli. U gjet në Korridorin e katit të parë në 22:00. Shkallët janë e vetmja rrugë lart, prandaj kush ishte poshtë nuk arrinte dot atje brenda një ore. Ndërto lëvizjet e secilit, orë pas ore.");
                    return b;
                case 2:
                    b.Add(StorySceneKind.OfficeKnock, "ZYRA E DETEKTIVIT · E HËNË · 18:05", 11f)
                        .Narrate("Dy dosje të mbyllura mbi tavolinë. Shiu ka pushuar.")
                        .Narrate("Trokitje. Nuk pret të ftohet.")
                        .Say(Client, "Rexhepi. Kujdestari i Bibliotekës. Dyzet vjet në atë shtëpi.")
                        .Say(Client, "Dhe dorëshkrimi i gjyshit nuk është më në raft.")
                        .Say(Detective, "Pra nuk është hakmarrje. Dikush po kërkon diçka.");
                    b.AddCaseCard(3, "Rexhep Nika, kujdestari i Bibliotekës, u gjet i vdekur aty në 22:00, dhe dorëshkrimi i vjetër i familjes u zhduk të njëjtën mbrëmje. Pesë dëshmi, dhe jo të gjitha përputhen me njëra-tjetrën. Mos u mbështet te një kontradiktë e vetme — kërko atë që nuk shpjegohet kurrsesi.");
                    return b;
                case 3:
                    b.Add(StorySceneKind.VillaShelf, Villa.ToUpperInvariant() + " · HYRJA · 20:40", 10f)
                        .Say(Detective, "Tri herë kam hyrë këtu dhe tri herë më ka zënë syri këtë raft.")
                        .Narrate("E mat me dorë distancën nga muri. Dy gishta më shumë se herën e parë.")
                        .Say(Detective, "Është lëvizur. Dhe pas tij vjen ajër i ftohtë.")
                        .Narrate("Nga Zyra, në fund të korridorit, dëgjohet një sirtar që mbyllet.");
                    b.AddCaseCard(4, "Dosja e kontratave u zhduk nga Zyra. Ora nuk dihet — këtë herë duhet ta gjesh edhe atë. Dosja lëviz vetëm bashkë me atë që e mori, dhe rafti i lëvizur në Bibliotekë mund të jetë rruga e dytë për në Zyrë. Kërko dhomën për ta vërtetuar.");
                    return b;
                case 4:
                    b.Add(StorySceneKind.OfficeNight, "ZYRA E DETEKTIVIT · NATË · 01:20", 11f)
                        .Narrate("Katër dosje, e njëjta shtëpi. Agroni. Luani. Rexhepi. Kontratat.")
                        .Narrate("Telefoni bie në një orë që nuk sjell lajm të mirë.")
                        .Phone("Sokoli, detektiv. Rojtari që morëm pas Rexhepit.")
                        .Phone("Në Bodrum. Dhe vila ishte e mbyllur nga brenda — nga brenda, detektiv.")
                        .Say(Detective, "Atëherë s'ka hyrë askush. Është njëri prej tyre, dhe ka qenë që nga nata e parë.");
                    b.AddCaseCard(5, "Sokol Gashi, rojtari i natës, u gjet i vdekur në Bodrum në 23:00. Vila ishte e mbyllur nga brenda: askush nuk hyri, askush nuk doli. Gjashtë njerëz, nëntë dhoma, nëntë pyetje. Kjo është e fundit.");
                    return b;
                case 5:
                    return Finale();
            }
            return null;
        }

        public static StoryBeat Finale()
        {
            var b = new StoryBeat { Id = "after5", NextCard = 0 };

            b.Add(StorySceneKind.Office, "ZYRA E DETEKTIVIT · JAVËN TJETËR · 17:00", 13f)
                .Say(Client, "Blerimi na çonte në shkollë. Njëzet vjet në atë shtëpi.")
                .Say(Client, "Si nuk e pashë?")
                .Say(Detective, "Sepse e shihnit si njeri. Kjo nuk është gabim.")
                .Say(Client, "Vila mbetet aty. Nuk di çfarë të bëj me të.")
                .Say(Detective, "Hapni dritaret. Shtëpitë e mbyllura janë ato që mbajnë gjëra.");

            b.Add(StorySceneKind.CarNight, "RRUGA E VJETËR · NATË · 23:40", 11f)
                .Narrate("Shi përsëri. Të njëjtat fshirëse, e njëjta rrugë.")
                .Narrate("Pesë dosje në sedilje, të gjitha të mbyllura.")
                .Narrate("Telefoni nuk bie.")
                .Say(Detective, "Mirë.");

            return b;
        }
    }
}
