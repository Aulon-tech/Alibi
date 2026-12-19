// TutorialBeacon.cs — udhëzuesi 3D i tutorialit: unaze e arte ne dysheme (0.6 m, pulson),
// rreze drite e lehte 2.5 m, shigjete mbi koke qe lekundet, pika te arta prej 0.42 m çdo 1.4 m
// deri te objektivi, dhe dhoma ne harten e vogel qe pulson. Pikat ndizen sapo hapi jep Path
// (pa kusht largesie) dhe fiken kur lojtari arrin; feneri tkurret per 0.3 s.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    // Madhesia e dhomes per unazen rreth dyshemese (p.sh. Biblioteka ne hapin 46).
    public sealed class TutorialArea : MonoBehaviour
    {
        public Vector2 Size;
    }

    public sealed class TutorialBeacon : MonoBehaviour
    {
        const float RingRadius = 0.6f;
        const float BeamHeight = 2.5f;
        // Pikat e dyshemese: 0.16 m ishin thuajse te padukshme ne dhoma 12 m te gjera.
        const float DotSize = 0.42f;   // diametri ne metra
        const float DotStep = 1.4f;    // sa larg njera-tjetres
        const float DotLift = 0.08f;   // mbi dysheme, mbi qilima dhe pragje

        Transform target, pathTarget, areaTarget;
        string worldKey, pathKey, areaKey;
        bool arrived;
        string miniRoom;
        Transform ring, beam, chevron, areaRing;
        readonly List<Transform> dots = new List<Transform>();
        Material dotMat;
        float shrink = 1f;
        bool arriving;
        Outline miniOutline;
        Color miniOriginal;
        CameraRig rig;

        void Awake()
        {
            var gold = Theme.Gold;
            ring = Disc("Ring", RingRadius * 2f, Theme.Ghost(Theme.WithAlpha(gold, 0.95f)), true);
            beam = Beam();
            chevron = Chevron();
            areaRing = Disc("AreaRing", 1f, Theme.Ghost(Theme.WithAlpha(gold, 0.9f)), true);
            dotMat = DotMaterial();
            Show(null, null, null, null);
        }

        // Objektivat jepen me çelës, jo me Transform: figura e nje te dyshuari mund te
        // rindertohet gjate lojes, prandaj rizgjidhen çdo frame (Resolve). Keshtu pikat
        // nuk mbeten te fikura sepse objektivi ende nuk ishte regjistruar kur nisi hapi.
        public void Show(string worldKey, string pathKey, string areaKey, string miniRoomId)
        {
            this.worldKey = worldKey;
            this.pathKey = pathKey;
            this.areaKey = areaKey;
            target = Resolve(worldKey);
            pathTarget = Resolve(pathKey);
            areaTarget = Resolve(areaKey);
            arriving = false;
            arrived = false;
            shrink = 1f;
            SetMini(miniRoomId);
            bool on = target != null;
            ring.gameObject.SetActive(on);
            beam.gameObject.SetActive(on);
            chevron.gameObject.SetActive(on);
            areaRing.gameObject.SetActive(areaTarget != null);
            if (pathTarget == null) foreach (var d in dots) d.gameObject.SetActive(false);
        }

        static Transform Resolve(string key)
        {
            return key != null ? FTUEController.WorldTarget(key) : null;
        }

        // Lojtari arriti: feneri tkurret ne objektiv dhe pikat fiken.
        // Ne hapat qe vetem udhezojne (Path pa World) shtegu mbetet, qe pikat te mos
        // pulsojne e te zhduken mes hapave derisa lojtari ende nuk ka arritur.
        public void Arrive()
        {
            if (target == null) return;
            arriving = true;
            arrived = true;
            foreach (var d in dots) d.gameObject.SetActive(false);
            pathTarget = null;
            pathKey = null;
        }

        void Update()
        {
            float t = Time.unscaledTime;

            // Rizgjidh objektivat: figurat e te dyshuarve mund te rindertohen, dhe nje hap
            // mund te kete nisur para se ato te regjistroheshin.
            if (target == null && !arrived && worldKey != null)
            {
                target = Resolve(worldKey);
                if (target != null)
                {
                    ring.gameObject.SetActive(true);
                    beam.gameObject.SetActive(true);
                    chevron.gameObject.SetActive(true);
                }
            }
            if (pathTarget == null && pathKey != null) pathTarget = Resolve(pathKey);
            if (areaTarget == null && areaKey != null)
            {
                areaTarget = Resolve(areaKey);
                if (areaTarget != null) areaRing.gameObject.SetActive(true);
            }
            if (arriving)
            {
                shrink = Mathf.MoveTowards(shrink, 0f, Time.unscaledDeltaTime / 0.3f);
                if (shrink <= 0f)
                {
                    arriving = false;
                    target = null;
                    ring.gameObject.SetActive(false);
                    beam.gameObject.SetActive(false);
                    chevron.gameObject.SetActive(false);
                }
            }

            if (target != null)
            {
                var p = target.position;
                float pulse = 1f + 0.12f * Mathf.Sin(t * 4f);
                ring.position = new Vector3(p.x, p.y + 0.03f, p.z);
                ring.localScale = new Vector3(RingRadius * 2f * pulse * shrink, RingRadius * 2f * pulse * shrink, 1f);
                beam.position = new Vector3(p.x, p.y + BeamHeight * 0.5f, p.z);
                beam.localScale = new Vector3(0.22f * shrink, BeamHeight * 0.5f * shrink, 0.22f * shrink);
                float bob = 0.12f * Mathf.Sin(t * Mathf.PI * 2f / 0.8f);
                chevron.position = new Vector3(p.x, p.y + 2.35f + bob, p.z);
                chevron.localScale = Vector3.one * shrink;
                var cam = Camera.main;
                if (cam != null)
                {
                    var fwd = chevron.position - cam.transform.position;
                    fwd.y = 0;
                    if (fwd.sqrMagnitude > 0.001f) chevron.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                }
            }

            if (areaTarget != null)
            {
                var a = areaTarget.GetComponent<TutorialArea>();
                float size = a != null ? Mathf.Min(a.Size.x, a.Size.y) * 0.9f : 6f;
                float pulse = 1f + 0.03f * Mathf.Sin(t * 3f);
                var p = areaTarget.position;
                areaRing.position = new Vector3(p.x, p.y + 0.04f, p.z);
                areaRing.localScale = new Vector3(size * pulse, size * pulse, 1f);
            }

            UpdateDots();
            UpdateMini(t);
        }

        // Pika ne dysheme nga lojtari te objektivi, çdo DotStep metra. Jane te medha dhe
        // plotesisht te dukshme qe ne frame-in e pare: pa kusht largesie dhe pa pritur asnje
        // veprim. Zhduken vetem kur lojtari arrin vertet te objektivi (Arrive).
        void UpdateDots()
        {
            if (pathTarget == null) return;
            if (rig == null) rig = FindAnyObjectByType<CameraRig>();
            if (rig == null) return;
            var feet = rig.FpPosition - Vector3.up * rig.EyeHeight;
            var end = pathTarget.position;
            var flat = new Vector3(end.x - feet.x, 0, end.z - feet.z);
            float len = flat.magnitude;
            // Te pakten nje pike sa kohe qe objektivi nuk eshte nen kembe: me FloorToInt(len)
            // nuk dilte asnje pike kur Drita ishte me afer se nje meter.
            int n = len > 0.5f ? Mathf.Clamp(Mathf.RoundToInt(len / DotStep), 1, 40) : 0;
            while (dots.Count < n) dots.Add(Disc("Dot", DotSize, dotMat, true));
            var dir = len > 0.01f ? flat / len : Vector3.zero;
            float t = Time.unscaledTime;
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < n;
                var d = dots[i];
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
                if (!on) continue;
                // Pikat ndahen njetrajtesisht nga kembet deri te objektivi.
                float along = len * (i + 1) / (n + 1f);
                var pos = feet + dir * along;
                pos.y = feet.y + DotLift;
                d.position = pos;
                // Vale qe ecen drejt objektivit: syri e kap shtegun menjehere.
                float wave = 1f + 0.18f * Mathf.Sin(t * 4.5f - i * 0.9f);
                float s = DotSize * wave;
                d.localScale = new Vector3(s, s, 1f);
            }
        }

        void SetMini(string id)
        {
            if (miniOutline != null) miniOutline.effectColor = miniOriginal;
            miniOutline = null;
            miniRoom = id;
            if (id == null) return;
            var rt = FTUEController.Target("minimap_" + id);
            if (rt == null) return;
            miniOutline = rt.GetComponent<Outline>();
            if (miniOutline != null) miniOriginal = miniOutline.effectColor;
        }

        void UpdateMini(float t)
        {
            if (miniRoom != null && miniOutline == null) SetMini(miniRoom);
            if (miniOutline == null) return;
            var c = Theme.Gold;
            c.a = 0.55f + 0.45f * Mathf.Sin(t * 5f);
            miniOutline.effectColor = c;
            miniOutline.effectDistance = new Vector2(2, 2);
        }

        void OnDestroy()
        {
            if (miniOutline != null)
            {
                miniOutline.effectColor = miniOriginal;
                miniOutline.effectDistance = new Vector2(1, 1);
            }
        }

        // ------------------------------------------------------------ format
        Transform Disc(string name, float size, Material mat, bool ringTex)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(size, size, 1f);
            var r = go.GetComponent<Renderer>();
            if (ringTex && name != "Dot") mat.mainTexture = Theme.Ring.texture;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go.GetComponent<Collider>());
            if (name == "Dot") r.sharedMaterial = DotMaterial();
            return go.transform;
        }

        // Materiali i pikave: ar i plote (pa tejdukshmeri) dhe ne radhe mbi dritat e tjera
        // te tutorialit, qe dyshemeja ose rrezja e dritës te mos i zbehin.
        Material dotDisc;
        Material DotMaterial()
        {
            if (dotDisc != null) return dotDisc;
            dotDisc = Theme.Ghost(Theme.GoldText);
            dotDisc.mainTexture = CircleTexture();
            dotDisc.renderQueue = 3100;
            return dotDisc;
        }

        static Texture2D circle;
        static Texture2D CircleTexture()
        {
            if (circle != null) return circle;
            const int n = 32;
            circle = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                    float a = Mathf.Clamp01(n / 2f - Mathf.Sqrt(dx * dx + dy * dy) - 1f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            circle.SetPixels32(px);
            circle.Apply();
            return circle;
        }

        Transform Beam()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Beam";
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Theme.Ghost(Theme.WithAlpha(Theme.Gold, 0.13f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go.GetComponent<Collider>());
            return go.transform;
        }

        // Shigjete «V» mbi koke, prej dy shufrave te arta.
        Transform Chevron()
        {
            var root = new GameObject("Chevron").transform;
            root.SetParent(transform, false);
            var mat = Theme.Ghost(Theme.WithAlpha(Theme.Gold, 0.95f));
            for (int i = 0; i < 2; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = i == 0 ? "BarL" : "BarR";
                bar.transform.SetParent(root, false);
                bar.transform.localPosition = new Vector3(i == 0 ? -0.09f : 0.09f, 0.08f, 0f);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 40f : -40f);
                bar.transform.localScale = new Vector3(0.06f, 0.26f, 0.04f);
                var r = bar.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Destroy(bar.GetComponent<Collider>());
            }
            return root;
        }
    }
}

namespace Alibi.Unity
{
    // Vija e buxhetit qe sapo u shpenzua: e kuqe 0.4 s, pastaj gri.
    public sealed class PipFlash : MonoBehaviour
    {
        float t;
        UnityEngine.UI.Image img;

        void Awake()
        {
            img = GetComponent<UnityEngine.UI.Image>();
            if (img != null) img.color = Theme.Red;
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (img != null) img.color = Color.Lerp(Theme.Red, Theme.Line, Mathf.Clamp01((t - 0.3f) / 0.1f));
            if (t > 0.45f) Destroy(this);
        }
    }
}
