// TutorialBeacon.cs — udhëzuesi 3D i tutorialit: unaze e arte ne dysheme (0.6 m, pulson),
// rreze drite e lehte 2.5 m, shigjete mbi koke qe lekundet, pika te arta çdo 1 m deri te dera,
// dhe dhoma ne harten e vogel qe pulson. Kur lojtari arrin, feneri tkurret per 0.3 s.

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

        Transform target, pathTarget, areaTarget;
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
            dotMat = Theme.Ghost(Theme.WithAlpha(gold, 0.85f));
            Show(null, null, null, null);
        }

        public void Show(Transform world, Transform path, Transform area, string miniRoomId)
        {
            target = world;
            pathTarget = path;
            areaTarget = area;
            arriving = false;
            shrink = 1f;
            SetMini(miniRoomId);
            bool on = target != null;
            ring.gameObject.SetActive(on);
            beam.gameObject.SetActive(on);
            chevron.gameObject.SetActive(on);
            areaRing.gameObject.SetActive(area != null);
            if (pathTarget == null) foreach (var d in dots) d.gameObject.SetActive(false);
        }

        // Lojtari arriti: feneri tkurret ne objektiv.
        public void Arrive()
        {
            if (target != null) arriving = true;
            foreach (var d in dots) d.gameObject.SetActive(false);
            pathTarget = null;
        }

        void Update()
        {
            float t = Time.unscaledTime;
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

        // Pika çdo 1 m nga lojtari te dera; zhduken kur lojtari kalon pranë tyre.
        void UpdateDots()
        {
            if (pathTarget == null) return;
            if (rig == null) rig = FindAnyObjectByType<CameraRig>();
            if (rig == null) return;
            var feet = rig.FpPosition - Vector3.up * rig.EyeHeight;
            var end = pathTarget.position;
            var flat = new Vector3(end.x - feet.x, 0, end.z - feet.z);
            float len = flat.magnitude;
            int n = Mathf.Clamp(Mathf.FloorToInt(len), 0, 40);
            while (dots.Count < n) dots.Add(Disc("Dot", 0.16f, dotMat, true));
            var dir = len > 0.01f ? flat / len : Vector3.zero;
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < n;
                var d = dots[i];
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
                if (!on) continue;
                float along = i + 1f;
                var pos = feet + dir * along;
                pos.y = feet.y + 0.03f;
                d.position = pos;
                // zbehen afer lojtarit: pika e pare eshte gjysme e dukshme
                float s = Mathf.Clamp01((along - 0.6f) / 0.8f);
                d.localScale = new Vector3(0.16f * s, 0.16f * s, 1f);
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

        Material dotDisc;
        Material DotMaterial()
        {
            if (dotDisc != null) return dotDisc;
            dotDisc = Theme.Ghost(Theme.WithAlpha(Theme.Gold, 0.85f));
            dotDisc.mainTexture = CircleTexture();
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
