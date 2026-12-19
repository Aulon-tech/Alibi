using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alibi.Unity
{
    // Figura 3D e një të dyshuari, vetëm nga primitive-t e Unity, me animacion live me kod.
    //
    // API (e përdorur nga HouseDressing, CinematicController dhe skena e testit — emrat nuk ndryshojnë):
    //   SuspectFigure.Build(Transform parent, SuspectInfo info) -> SuspectFigure
    //   SetTalking(bool on), Talk(float seconds), LookAt(Vector3 target), ClearLook(), Transform HeadTop
    //
    // Përmasat: trupi ndërtohet në metra (njeri ~1.8 m) brenda fëmijës «Rig» me shkallë RigScale,
    // kështu që figura del ~0.45 e lartë si në specifikim. Në vilë figura zmadhohet me GameScale (≈1.8 m).
    // Ngjyra kryesore (xhaketa dhe mëngët) = info.ColorHex. Çdo i dyshuar ka flokët, lëkurën,
    // pantallonat dhe aksesorët e vet (Look), që të gjashtë të dallohen edhe pa emër.
    public class SuspectFigure : MonoBehaviour
    {
        public const float RigScale = 0.25f;   // 1.8 m × 0.25 = 0.45
        public const float GameScale = 4f;     // 0.45 × 4 = 1.8 m në vilë

        public Transform HeadTop { get { return headTop; } }

        Transform headTop;
        Transform headPivot;
        Transform bodyTransform;
        Transform leftArmPivot;
        Transform rightArmPivot;

        Vector3 baseBodyScale;
        Vector3 baseHeadPivotPos;
        Vector3 baseLeftArmPivotPos;
        Vector3 baseRightArmPivotPos;

        float phaseOffset;
        bool isTalking;
        float talkingWeight;

        bool hasTargetRotation;
        Quaternion targetRotation;
        Quaternion restRotation;
        bool restSet;
        float talkUntil = -1f;

        bool lookActive;
        bool lookGateBody;
        Vector3 lookPoint;
        float lookHeld;
        float headYaw;
        float headPitch;

        // Përgjigjja ndaj një pyetjeje: gjesti i kokës (Po / Jo) dhe kthimi nga detektivi.
        public enum Gesture { None, Nod, Shake }
        Gesture gesture;
        float gestureStart = -1f;
        float faceUntil = -1f;

        static Shader s_cachedShader;
        static readonly Dictionary<string, Material> s_mats = new Dictionary<string, Material>();

        const float TurnSpeed = 3.5f;
        const float TalkBlendSpeed = 4.5f;
        const float GestureTime = 1.1f;

        // Koka kthehet e para dhe shume me shpejt se trupi; trupi vjen pas.
        const float MaxHeadYaw = 68f;
        const float MaxHeadPitch = 14f;
        const float HeadTurnSpeed = 260f;  // grade ne sekonde
        const float BodyTurnDelay = 0.35f; // sa pret trupi para se te kthehet
        const float BodyTurnAngle = 55f;   // mbi kete kend trupi kthehet menjehere

        // ───────────── pamja e secilit ─────────────

        public enum HairStyle { Short, Bun, Long, Receding, SidePart }
        public enum Accessory { None, ChefToque, Apron, DriverCap, Glasses, Folder, StrawHat, Mustache, Scarf, Ledger, Pendant, Fedora, Coat }

        public sealed class Look
        {
            public HairStyle Hair;
            public string HairHex;
            public string SkinHex;
            public string PantsHex;
            public string ApronHex;
            public Accessory[] Extras;
        }

        // Rolet nga LevelCards.AllSuspects: A kuzhiniere, B shofer, D sekretare, E kopshtar, F nipi, G ekonomiste.
        public static Look LookFor(string id)
        {
            switch (id)
            {
                case "A": return new Look { Hair = HairStyle.Bun, HairHex = "#2A1A12", SkinHex = "#E9C3A0", PantsHex = "#3A3A40", ApronHex = "#EDE6D3", Extras = new[] { Accessory.ChefToque, Accessory.Apron } };
                case "B": return new Look { Hair = HairStyle.Short, HairHex = "#141010", SkinHex = "#D9A982", PantsHex = "#1F2A44", Extras = new[] { Accessory.DriverCap } };
                case "D": return new Look { Hair = HairStyle.Bun, HairHex = "#5A3A26", SkinHex = "#F2D2B6", PantsHex = "#2B2730", Extras = new[] { Accessory.Glasses, Accessory.Folder } };
                case "E": return new Look { Hair = HairStyle.Receding, HairHex = "#8A8A88", SkinHex = "#C9946C", PantsHex = "#4A4232", ApronHex = "#3F6B3A", Extras = new[] { Accessory.StrawHat, Accessory.Mustache, Accessory.Apron } };
                case "F": return new Look { Hair = HairStyle.SidePart, HairHex = "#6B4A2E", SkinHex = "#EFC9A8", PantsHex = "#2E2A26", Extras = new[] { Accessory.Scarf } };
                case "G": return new Look { Hair = HairStyle.Long, HairHex = "#7A3B1E", SkinHex = "#F0CDB0", PantsHex = "#22262E", Extras = new[] { Accessory.Ledger, Accessory.Pendant } };
                case "DET": return new Look { Hair = HairStyle.Short, HairHex = "#2A1E16", SkinHex = "#E8C29E", PantsHex = "#24272E", Extras = new[] { Accessory.Fedora, Accessory.Coat } };
                case "MIRA": return new Look { Hair = HairStyle.Long, HairHex = "#3B2418", SkinHex = "#F3D3B7", PantsHex = "#2A2530", Extras = new Accessory[0] };
                default: return new Look { Hair = HairStyle.Short, HairHex = "#2A1E16", SkinHex = "#E9C6A6", PantsHex = "#2B2E36", Extras = new Accessory[0] };
            }
        }

        void Awake()
        {
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
        }

        void Start()
        {
            if (!restSet)
            {
                restRotation = transform.rotation;
                restSet = true;
            }
        }

        // ───────────── ndërtimi ─────────────

        public static SuspectFigure Build(Transform parent, SuspectInfo info)
        {
            string name = info != null && !string.IsNullOrEmpty(info.Name) ? "SuspectFigure_" + info.Name : "SuspectFigure";
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var figure = go.AddComponent<SuspectFigure>();

            var look = LookFor(info != null ? info.Id : null);
            var main = Mat(info != null && !string.IsNullOrEmpty(info.ColorHex) ? info.ColorHex : "#4785D1", 0.25f);
            var skin = Mat(look.SkinHex, 0.15f);
            var hair = Mat(look.HairHex, 0.2f);
            var pants = Mat(look.PantsHex, 0.15f);
            var shoes = Mat("#1E1A18", 0.4f);
            var eye = Mat("#141418", 0.6f);
            var white = Mat("#F2EFE8", 0.3f);

            // Gjithçka nën «Rig» është në metra; Rig zvogëlohet në ~0.45.
            var rig = new GameObject("Rig").transform;
            rig.SetParent(go.transform, false);
            rig.localScale = Vector3.one * RigScale;

            // Këmbët dhe këpucët (0 – 0.92 m)
            Part(PrimitiveType.Cylinder, "LegL", rig, new Vector3(-0.09f, 0.47f, 0f), new Vector3(0.13f, 0.43f, 0.13f), pants);
            Part(PrimitiveType.Cylinder, "LegR", rig, new Vector3(0.09f, 0.47f, 0f), new Vector3(0.13f, 0.43f, 0.13f), pants);
            Part(PrimitiveType.Cube, "ShoeL", rig, new Vector3(-0.09f, 0.04f, 0.04f), new Vector3(0.12f, 0.08f, 0.25f), shoes);
            Part(PrimitiveType.Cube, "ShoeR", rig, new Vector3(0.09f, 0.04f, 0.04f), new Vector3(0.12f, 0.08f, 0.25f), shoes);
            Part(PrimitiveType.Cube, "Hips", rig, new Vector3(0f, 0.93f, 0f), new Vector3(0.32f, 0.14f, 0.2f), pants);

            // Trupi (0.92 – 1.52 m): kapsulë me ngjyrën kryesore; ky merr frymë.
            var body = Part(PrimitiveType.Capsule, "Body", rig, new Vector3(0f, 1.22f, 0f), new Vector3(0.38f, 0.3f, 0.24f), main);
            figure.bodyTransform = body.transform;
            figure.baseBodyScale = body.transform.localScale;
            Part(PrimitiveType.Cube, "Collar", rig, new Vector3(0f, 1.47f, 0.07f), new Vector3(0.16f, 0.05f, 0.1f), white);
            Part(PrimitiveType.Cylinder, "Neck", rig, new Vector3(0f, 1.53f, 0f), new Vector3(0.09f, 0.04f, 0.09f), skin);

            // Koka (1.55 – 1.80 m), fytyra nga +Z (ana nga e cila kthehet LookAt)
            var head = new GameObject("HeadPivot").transform;
            head.SetParent(rig, false);
            head.localPosition = new Vector3(0f, 1.55f, 0f);
            figure.headPivot = head;
            figure.baseHeadPivotPos = head.localPosition;
            Part(PrimitiveType.Sphere, "Head", head, new Vector3(0f, 0.12f, 0f), new Vector3(0.21f, 0.25f, 0.22f), skin);
            Part(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.045f, 0.14f, 0.1f), new Vector3(0.03f, 0.03f, 0.02f), eye);
            Part(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.045f, 0.14f, 0.1f), new Vector3(0.03f, 0.03f, 0.02f), eye);
            Part(PrimitiveType.Cube, "Nose", head, new Vector3(0f, 0.11f, 0.11f), new Vector3(0.03f, 0.05f, 0.03f), skin);
            Part(PrimitiveType.Cube, "Mouth", head, new Vector3(0f, 0.06f, 0.103f), new Vector3(0.05f, 0.01f, 0.01f), Mat("#9A5A50", 0.3f));
            Part(PrimitiveType.Sphere, "EarL", head, new Vector3(-0.105f, 0.12f, 0f), new Vector3(0.03f, 0.06f, 0.04f), skin);
            Part(PrimitiveType.Sphere, "EarR", head, new Vector3(0.105f, 0.12f, 0f), new Vector3(0.03f, 0.06f, 0.04f), skin);
            float top = 0.245f; // maja e kokës në hapësirën e HeadPivot
            top = Mathf.Max(top, BuildHair(head, look.Hair, hair));

            // Krahët: pivot te supi, krahu varet poshtë (mëngët me ngjyrën kryesore, dora lëkurë)
            figure.leftArmPivot = ArmPivot(rig, "LeftArmPivot", -0.23f);
            figure.rightArmPivot = ArmPivot(rig, "RightArmPivot", 0.23f);
            figure.baseLeftArmPivotPos = figure.leftArmPivot.localPosition;
            figure.baseRightArmPivotPos = figure.rightArmPivot.localPosition;
            foreach (var arm in new[] { figure.leftArmPivot, figure.rightArmPivot })
            {
                Part(PrimitiveType.Capsule, "Sleeve", arm, new Vector3(0f, -0.28f, 0f), new Vector3(0.09f, 0.28f, 0.09f), main);
                Part(PrimitiveType.Sphere, "Hand", arm, new Vector3(0f, -0.6f, 0f), new Vector3(0.085f, 0.1f, 0.085f), skin);
            }

            foreach (var a in look.Extras)
                top = Mathf.Max(top, BuildAccessory(a, look, rig, head, figure.leftArmPivot, figure.rightArmPivot));

            // HeadTop: pak mbi pjesën më të lartë të kokës (përfshirë kapelën), për emrin.
            var headTopGo = new GameObject("HeadTop");
            headTopGo.transform.SetParent(head, false);
            headTopGo.transform.localPosition = new Vector3(0f, top + 0.1f, 0f);
            figure.headTop = headTopGo.transform;
            return figure;
        }

        static Transform ArmPivot(Transform rig, string name, float x)
        {
            var p = new GameObject(name).transform;
            p.SetParent(rig, false);
            p.localPosition = new Vector3(x, 1.46f, 0f);
            return p;
        }

        // Kthen lartësinë më të madhe (në hapësirën e HeadPivot) që zënë flokët.
        static float BuildHair(Transform head, HairStyle style, Material hair)
        {
            switch (style)
            {
                case HairStyle.Short:
                    Part(PrimitiveType.Sphere, "HairCap", head, new Vector3(0f, 0.17f, -0.01f), new Vector3(0.225f, 0.17f, 0.235f), hair);
                    return 0.255f;
                case HairStyle.Bun:
                    Part(PrimitiveType.Sphere, "HairCap", head, new Vector3(0f, 0.17f, -0.01f), new Vector3(0.225f, 0.17f, 0.235f), hair);
                    Part(PrimitiveType.Sphere, "HairBun", head, new Vector3(0f, 0.22f, -0.11f), new Vector3(0.1f, 0.1f, 0.1f), hair);
                    return 0.27f;
                case HairStyle.Long:
                    Part(PrimitiveType.Sphere, "HairCap", head, new Vector3(0f, 0.17f, -0.01f), new Vector3(0.23f, 0.17f, 0.24f), hair);
                    Part(PrimitiveType.Cube, "HairBack", head, new Vector3(0f, 0.01f, -0.08f), new Vector3(0.22f, 0.3f, 0.08f), hair);
                    Part(PrimitiveType.Cube, "HairSideL", head, new Vector3(-0.1f, 0.05f, -0.02f), new Vector3(0.04f, 0.22f, 0.12f), hair);
                    Part(PrimitiveType.Cube, "HairSideR", head, new Vector3(0.1f, 0.05f, -0.02f), new Vector3(0.04f, 0.22f, 0.12f), hair);
                    return 0.255f;
                case HairStyle.Receding:
                    Part(PrimitiveType.Sphere, "HairBack", head, new Vector3(0f, 0.12f, -0.06f), new Vector3(0.22f, 0.13f, 0.14f), hair);
                    Part(PrimitiveType.Sphere, "HairSideL", head, new Vector3(-0.1f, 0.12f, -0.01f), new Vector3(0.04f, 0.08f, 0.1f), hair);
                    Part(PrimitiveType.Sphere, "HairSideR", head, new Vector3(0.1f, 0.12f, -0.01f), new Vector3(0.04f, 0.08f, 0.1f), hair);
                    return 0.245f;
                default: // SidePart: flokë të krehur anash, me një tufë më të lartë majtas
                    Part(PrimitiveType.Sphere, "HairCap", head, new Vector3(0f, 0.17f, -0.01f), new Vector3(0.225f, 0.17f, 0.235f), hair);
                    Part(PrimitiveType.Sphere, "HairSweep", head, new Vector3(-0.05f, 0.235f, 0.05f), new Vector3(0.16f, 0.06f, 0.14f), hair);
                    return 0.265f;
            }
        }

        // Kthen lartësinë që zë aksesori mbi kokë (hapësira e HeadPivot); 0 kur nuk është mbi kokë.
        static float BuildAccessory(Accessory a, Look look, Transform rig, Transform head, Transform armL, Transform armR)
        {
            switch (a)
            {
                case Accessory.ChefToque:
                    Part(PrimitiveType.Cylinder, "ToqueBand", head, new Vector3(0f, 0.24f, 0f), new Vector3(0.23f, 0.04f, 0.23f), Mat("#F4F1E8", 0.1f));
                    Part(PrimitiveType.Sphere, "ToquePuff", head, new Vector3(0f, 0.34f, 0f), new Vector3(0.28f, 0.17f, 0.28f), Mat("#F4F1E8", 0.1f));
                    return 0.425f;
                case Accessory.Apron:
                    Part(PrimitiveType.Cube, "Apron", rig, new Vector3(0f, 1.02f, 0.125f), new Vector3(0.3f, 0.5f, 0.02f), Mat(look.ApronHex ?? "#EDE6D3", 0.1f));
                    Part(PrimitiveType.Cube, "ApronStrap", rig, new Vector3(0f, 1.36f, 0.12f), new Vector3(0.16f, 0.18f, 0.015f), Mat(look.ApronHex ?? "#EDE6D3", 0.1f));
                    return 0f;
                case Accessory.DriverCap:
                    Part(PrimitiveType.Sphere, "CapDome", head, new Vector3(0f, 0.22f, 0f), new Vector3(0.235f, 0.12f, 0.245f), Mat("#1F2A44", 0.2f));
                    Part(PrimitiveType.Cylinder, "CapBand", head, new Vector3(0f, 0.2f, 0f), new Vector3(0.24f, 0.015f, 0.24f), Mat("#C9A44C", 0.5f));
                    Part(PrimitiveType.Cube, "CapVisor", head, new Vector3(0f, 0.19f, 0.13f), new Vector3(0.18f, 0.015f, 0.09f), Mat("#141A2C", 0.4f));
                    return 0.28f;
                case Accessory.Glasses:
                    var frame = Mat("#1A1A1A", 0.5f);
                    Part(PrimitiveType.Cylinder, "LensL", head, new Vector3(-0.045f, 0.14f, 0.112f), new Vector3(0.055f, 0.004f, 0.055f), frame, new Vector3(90f, 0f, 0f));
                    Part(PrimitiveType.Cylinder, "LensR", head, new Vector3(0.045f, 0.14f, 0.112f), new Vector3(0.055f, 0.004f, 0.055f), frame, new Vector3(90f, 0f, 0f));
                    Part(PrimitiveType.Cube, "Bridge", head, new Vector3(0f, 0.145f, 0.113f), new Vector3(0.035f, 0.006f, 0.006f), frame);
                    return 0f;
                case Accessory.Folder:
                    Part(PrimitiveType.Cube, "Folder", armR, new Vector3(0.03f, -0.52f, 0.07f), new Vector3(0.03f, 0.28f, 0.22f), Mat("#D8B365", 0.1f));
                    return 0f;
                case Accessory.StrawHat:
                    Part(PrimitiveType.Cylinder, "StrawBrim", head, new Vector3(0f, 0.2f, 0f), new Vector3(0.44f, 0.01f, 0.44f), Mat("#D9C27A", 0.1f));
                    Part(PrimitiveType.Cylinder, "StrawCrown", head, new Vector3(0f, 0.25f, 0f), new Vector3(0.23f, 0.05f, 0.23f), Mat("#D9C27A", 0.1f));
                    Part(PrimitiveType.Cylinder, "StrawBand", head, new Vector3(0f, 0.215f, 0f), new Vector3(0.235f, 0.012f, 0.235f), Mat("#6B3F22", 0.2f));
                    return 0.3f;
                case Accessory.Mustache:
                    Part(PrimitiveType.Cube, "Mustache", head, new Vector3(0f, 0.08f, 0.108f), new Vector3(0.075f, 0.018f, 0.02f), Mat(look.HairHex, 0.2f));
                    return 0f;
                case Accessory.Scarf:
                    var scarf = Mat("#7A2433", 0.2f);
                    Part(PrimitiveType.Cylinder, "Scarf", rig, new Vector3(0f, 1.5f, 0f), new Vector3(0.22f, 0.04f, 0.22f), scarf);
                    Part(PrimitiveType.Cube, "ScarfTail", rig, new Vector3(0.07f, 1.32f, 0.125f), new Vector3(0.07f, 0.28f, 0.02f), scarf);
                    return 0f;
                case Accessory.Ledger:
                    Part(PrimitiveType.Cube, "Ledger", armL, new Vector3(-0.03f, -0.52f, 0.07f), new Vector3(0.05f, 0.26f, 0.2f), Mat("#1F3D2E", 0.1f));
                    Part(PrimitiveType.Cube, "LedgerSpine", armL, new Vector3(-0.056f, -0.52f, 0.07f), new Vector3(0.006f, 0.26f, 0.2f), Mat("#C9A44C", 0.5f));
                    return 0f;
                case Accessory.Pendant:
                    Part(PrimitiveType.Sphere, "Pendant", rig, new Vector3(0f, 1.36f, 0.122f), new Vector3(0.04f, 0.05f, 0.02f), Mat("#C9A44C", 0.7f));
                    return 0f;
                case Accessory.Fedora:
                    var hat = Mat("#2B2622", 0.25f);
                    Part(PrimitiveType.Cylinder, "HatBrim", head, new Vector3(0f, 0.21f, 0f), new Vector3(0.36f, 0.008f, 0.36f), hat);
                    Part(PrimitiveType.Cylinder, "HatCrown", head, new Vector3(0f, 0.27f, 0f), new Vector3(0.24f, 0.06f, 0.24f), hat);
                    Part(PrimitiveType.Cylinder, "HatBand", head, new Vector3(0f, 0.225f, 0f), new Vector3(0.245f, 0.015f, 0.245f), Mat("#8C6A3A", 0.3f));
                    return 0.33f;
                case Accessory.Coat:
                    Part(PrimitiveType.Cube, "CoatSkirt", rig, new Vector3(0f, 0.8f, 0f), new Vector3(0.36f, 0.32f, 0.24f), Mat("#3A3226", 0.2f));
                    return 0f;
                default:
                    return 0f;
            }
        }

        // ───────────── API ─────────────

        public void SetTalking(bool on)
        {
            isTalking = on;
            talkUntil = -1f;
        }

        // Flet për disa sekonda, pastaj kthehet në qetësi.
        public void Talk(float seconds)
        {
            isTalking = true;
            talkUntil = Time.time + seconds;
        }

        // Përgjigjet ndaj një pyetjeje: flet aq gjatë sa e kërkon përgjigjja, tund kokën
        // për «Po» / «Jo» dhe, nëse jepet face, kthehet nga detektivi derisa mbaron.
        public void Answer(string text, Vector3? face = null)
        {
            float seconds = TalkSeconds(text);
            Talk(seconds);
            gesture = GestureFor(text);
            gestureStart = gesture != Gesture.None ? Time.time : -1f;
            if (face.HasValue)
            {
                LookAt(face.Value);
                faceUntil = talkUntil + 0.6f;
            }
        }

        // Sa sekonda flet figura për një përgjigje: rreth 0.3 s për fjalë, brenda 1.6–5 s.
        public static float TalkSeconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return 2.5f;
            int words = text.Split(new[] { ' ', '\t', '\n' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
            return Mathf.Clamp(1.2f + words * 0.3f, 1.6f, 5f);
        }

        // «Po, …» → pohim me kokë; «Jo, …» → mohim me kokë; çdo gjë tjetër → pa gjest.
        public static Gesture GestureFor(string text)
        {
            if (string.IsNullOrEmpty(text)) return Gesture.None;
            int i = 0;
            while (i < text.Length && !char.IsLetter(text[i])) i++;
            int start = i;
            while (i < text.Length && char.IsLetter(text[i])) i++;
            string first = text.Substring(start, i - start);
            if (string.Equals(first, "Po", System.StringComparison.OrdinalIgnoreCase)) return Gesture.Nod;
            if (string.Equals(first, "Jo", System.StringComparison.OrdinalIgnoreCase)) return Gesture.Shake;
            return Gesture.None;
        }

        // Kthehet nga drejtimi që kishte kur u vendos.
        public void ClearLook()
        {
            lookActive = false;
            lookGateBody = false;
            lookHeld = 0f;
            if (!restSet) return;
            targetRotation = restRotation;
            hasTargetRotation = true;
        }

        // Kthim i drejtperdrejte: trupi niset menjehere. E perdorin kinematikat.
        public void LookAt(Vector3 target)
        {
            SetLook(target, false);
        }

        // Kthim kur lojtari afrohet: koka e para, trupi pas BodyTurnDelay.
        public void LookAtPlayer(Vector3 target)
        {
            SetLook(target, true);
        }

        void SetLook(Vector3 target, bool gateBody)
        {
            if (!restSet)
            {
                restRotation = transform.rotation;
                restSet = true;
            }
            if (!lookActive) lookHeld = 0f;
            lookActive = true;
            lookGateBody = gateBody;
            lookPoint = target;
        }

        void Update()
        {
            // 1. Frymëmarrja: trupi zgjerohet lehtë, koka dhe krahët ngrihen pak.
            float breath = Mathf.Sin(Time.time * 2.2f + phaseOffset);
            if (bodyTransform != null)
            {
                float scaleY = baseBodyScale.y * (1f + breath * 0.03f);
                float scaleX = baseBodyScale.x * (1f + breath * 0.015f);
                bodyTransform.localScale = new Vector3(scaleX, scaleY, baseBodyScale.z);
            }
            float breathY = breath * 0.008f; // metra brenda Rig
            if (headPivot != null) headPivot.localPosition = baseHeadPivotPos + new Vector3(0f, breathY, 0f);
            if (leftArmPivot != null) leftArmPivot.localPosition = baseLeftArmPivotPos + new Vector3(0f, breathY, 0f);
            if (rightArmPivot != null) rightArmPivot.localPosition = baseRightArmPivotPos + new Vector3(0f, breathY, 0f);

            if (talkUntil > 0f && Time.time > talkUntil)
            {
                isTalking = false;
                talkUntil = -1f;
            }

            // 2. Qetësi kundrejt të folurit
            talkingWeight = Mathf.MoveTowards(talkingWeight, isTalking ? 1f : 0f, Time.deltaTime * TalkBlendSpeed);

            // 2b. Shikimi: lojtari leviz, prandaj drejtimi rillogaritet cdo frame.
            float wantHeadYaw = 0f, wantHeadPitch = 0f;
            if (lookActive)
            {
                Vector3 d = lookPoint - transform.position;
                Vector3 flat = new Vector3(d.x, 0f, d.z);
                float flatLen = flat.magnitude;
                if (flatLen > 0.01f)
                {
                    targetRotation = Quaternion.LookRotation(flat / flatLen, Vector3.up);
                    hasTargetRotation = true;
                    wantHeadYaw = Mathf.Clamp(
                        Mathf.DeltaAngle(transform.eulerAngles.y, targetRotation.eulerAngles.y),
                        -MaxHeadYaw, MaxHeadYaw);
                    float headY = headPivot != null ? headPivot.position.y : transform.position.y;
                    wantHeadPitch = Mathf.Clamp(
                        -Mathf.Atan2(lookPoint.y - headY, flatLen) * Mathf.Rad2Deg,
                        -MaxHeadPitch, MaxHeadPitch);
                }
                lookHeld += Time.deltaTime;
            }
            headYaw = Mathf.MoveTowards(headYaw, wantHeadYaw, HeadTurnSpeed * Time.deltaTime);
            headPitch = Mathf.MoveTowards(headPitch, wantHeadPitch, HeadTurnSpeed * Time.deltaTime);

            Quaternion idleHead = Quaternion.Euler(
                Mathf.Sin(Time.time * 1.4f + phaseOffset) * 2f,
                Mathf.Cos(Time.time * 0.9f + phaseOffset) * 4f,
                Mathf.Sin(Time.time * 1.1f + phaseOffset) * 2f);
            Quaternion talkHead = Quaternion.Euler(
                Mathf.Sin(Time.time * 8.5f + phaseOffset) * 8f,
                Mathf.Sin(Time.time * 4f + phaseOffset * 1.3f) * 4f,
                0f);
            Quaternion head = Quaternion.Slerp(idleHead, talkHead, talkingWeight);

            // Gjesti Po / Jo: dy-tri lëvizje të qarta që shuhen gradualisht brenda GestureTime.
            // Gjesti behet mbi drejtimin ku e ka kthyer koka shikimi, prandaj aplikohet i fundit.
            Quaternion gestureMove = Quaternion.identity;
            if (gestureStart >= 0f)
            {
                float g = Time.time - gestureStart;
                if (g >= GestureTime)
                {
                    gesture = Gesture.None;
                    gestureStart = -1f;
                }
                else
                {
                    float fade = 1f - g / GestureTime;
                    gestureMove = gesture == Gesture.Nod
                        ? Quaternion.Euler(Mathf.Sin(g * Mathf.PI * 2f * 2.2f) * 14f * fade, 0f, 0f)
                        : Quaternion.Euler(0f, Mathf.Sin(g * Mathf.PI * 2f * 2.6f) * 18f * fade, 0f);
                    head = Quaternion.Slerp(head, Quaternion.identity, fade * 0.7f);
                }
            }
            if (headPivot != null)
                headPivot.localRotation = head * Quaternion.Euler(headPitch, headYaw, 0f) * gestureMove;

            Quaternion idleL = Quaternion.Euler(Mathf.Sin(Time.time * 1.2f + phaseOffset) * 2f, 0f, -4f);
            Quaternion idleR = Quaternion.Euler(Mathf.Sin(Time.time * 1.2f + phaseOffset) * 2f, 0f, 4f);
            Quaternion talkL = Quaternion.Euler(-(20f + Mathf.Sin(Time.time * 6.5f + phaseOffset) * 22f), 0f, -8f);
            Quaternion talkR = Quaternion.Euler(-(20f + Mathf.Cos(Time.time * 6.5f + phaseOffset) * 22f), 0f, 8f);
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Slerp(idleL, talkL, talkingWeight);
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Slerp(idleR, talkR, talkingWeight);

            // 3. Pas përgjigjes kthehet nga drejtimi i vet (ResidentFigure e rikthen nga lojtari kur është afër).
            if (faceUntil > 0f && Time.time > faceUntil)
            {
                faceUntil = -1f;
                ClearLook();
            }

            // 4. Kthimi i ngadaltë rreth boshtit Y. Kur lojtari afrohet, trupi pret
            // sa koka te kthehet; kthehet menjehere vetem nese kendi eshte i madh.
            if (hasTargetRotation)
            {
                bool turnBody = !lookActive || !lookGateBody
                             || lookHeld > BodyTurnDelay
                             || Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, targetRotation.eulerAngles.y)) > BodyTurnAngle;
                if (turnBody)
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * TurnSpeed);
            }
        }

        // ───────────── ndihmës ─────────────

        static GameObject Part(PrimitiveType type, string partName, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 euler = default(Vector3))
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = localScale;
            var col = part.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var rend = part.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = mat;
            return part;
        }

        static Shader FindOpaqueShader()
        {
            if (s_cachedShader != null) return s_cachedShader;
            if (GraphicsSettings.currentRenderPipeline != null) s_cachedShader = Shader.Find("Universal Render Pipeline/Lit");
            if (s_cachedShader == null) s_cachedShader = Shader.Find("Standard");
            if (s_cachedShader == null) s_cachedShader = Shader.Find("Legacy Shaders/Diffuse");
            return s_cachedShader;
        }

        // Materiale të përbashkëta sipas ngjyrës: gjashtë figura nuk krijojnë qindra materiale.
        static Material Mat(string hex, float smoothness)
        {
            string key = hex + "|" + smoothness;
            Material m;
            if (s_mats.TryGetValue(key, out m) && m != null) return m;
            Color color;
            if (!ColorUtility.TryParseHtmlString(hex, out color)) color = new Color(0.28f, 0.52f, 0.82f);
            m = new Material(FindOpaqueShader());
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.renderQueue = (int)RenderQueue.Geometry;
            s_mats[key] = m;
            return m;
        }
    }
}
