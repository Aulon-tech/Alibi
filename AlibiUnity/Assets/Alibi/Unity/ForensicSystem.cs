using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    // Karta 5 — Vizioni Forensik dhe gjurmët e gishtave.
    //  · Sendet ku janë gjurmët (gotë, pjatë, parmak, shishe, çelës drite) duken gjithmonë.
    //  · Vetë gjurmët shihen vetëm me Vizionin Forensik (F): shenja ultravjollcë që shkëlqejnë.
    //  · Klikimi mbi një gjurmë e mbledh; ajo shkon te «Gjurmë gishtash» në dosje, «Pa analizuar».
    // Vizioni është falas: nuk kushton nga buxheti.
    public sealed class ForensicSystem : MonoBehaviour
    {
        GameManager gm;
        VillaView villa;
        readonly Dictionary<int, GameObject> marks = new Dictionary<int, GameObject>();
        readonly List<Renderer> halos = new List<Renderer>();
        Image tint;
        RectTransform banner;
        static Texture2D printTex;
        static Material markMat, haloMat;

        public bool VisionOn { get; private set; }

        // ------------------------------------------------------------ ndërtimi
        // Sendet ndërtohen para HouseDressing, që banorët të mos qëndrojnë mbi to.
        public static void BuildProps(VillaView view)
        {
            var c = view.Case;
            if (c == null || c.Prints.Count == 0) return;
            foreach (var p in c.Prints)
            {
                var rv = RoomOf(view, p.Room);
                if (rv == null || string.IsNullOrEmpty(p.Prop)) continue;
                var go = new GameObject("PrintProp_" + p.Id + "_" + p.Prop);
                go.transform.SetParent(rv.transform, false);
                go.transform.localPosition = Local(rv.Layout, p.U, p.Y, p.V);
                go.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
                BuildProp(go.transform, p.Prop);
            }
        }

        public void Init(GameManager manager, VillaView view, Transform canvas)
        {
            gm = manager;
            villa = view;
            BuildMarks();
            BuildOverlay(canvas);
            SetVision(false);
        }

        public static RoomView RoomOf(VillaView view, int roomIndex)
        {
            RoomView rv;
            return view.Rooms.TryGetValue(roomIndex, out rv) ? rv : null;
        }

        public static Vector3 Local(RoomLayout l, float u, float y, float v)
        {
            return new Vector3(l.X0 + u, l.Y + y, l.Z0 + v);
        }

        void BuildMarks()
        {
            var c = villa.Case;
            foreach (var p in c.Prints)
            {
                var rv = RoomOf(villa, p.Room);
                if (rv == null) continue;
                var root = new GameObject("Fingerprint_" + p.Id);
                root.transform.SetParent(rv.transform, false);
                var pos = Local(rv.Layout, p.U, p.Y, p.V);
                var offset = MarkOffset(p);
                root.transform.localPosition = pos + offset;

                var face = new GameObject("Mark");
                face.transform.SetParent(root.transform, false);
                if (p.Flat) face.transform.localRotation = Quaternion.Euler(90f, p.Yaw, 0f);
                else if (string.IsNullOrEmpty(p.Prop) || p.Prop == "switch") face.transform.localRotation = Quaternion.Euler(0f, p.Yaw + 180f, 0f);
                else face.AddComponent<Billboard>();

                var mark = Quad(face.transform, "Print", 0.2f, MarkMaterial());
                var halo = Quad(face.transform, "Halo", 0.55f, HaloMaterial());
                halo.transform.localPosition = new Vector3(0f, 0f, 0.002f);
                halos.Add(halo.GetComponent<Renderer>());

                // collider-i për klikim: trigger, që të mos pengojë ecjen as ndjekjen e dyshemesë
                var col = root.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.22f;
                int id = p.Id;
                root.AddComponent<ClickRelay>().OnClick = () => { if (VisionOn && gm != null) gm.CollectPrint(id); };
                marks[p.Id] = root;
            }
        }

        static Vector3 MarkOffset(Fingerprint p)
        {
            if (p.Flat) return new Vector3(0f, 0.012f, 0f);
            switch (p.Prop)
            {
                case "glass": return new Vector3(0f, 0.08f, 0f);
                case "bottle": return new Vector3(0f, 0.05f, 0f);
                case "post": return Vector3.zero;
                case "switch": return Quaternion.Euler(0f, p.Yaw, 0f) * new Vector3(0f, 0f, 0.02f);
            }
            // gjurmë në mur/mobilje: pak përpara sipërfaqes, në drejtimin nga shihet
            return Quaternion.Euler(0f, p.Yaw, 0f) * new Vector3(0f, 0f, 0.015f);
        }

        void BuildOverlay(Transform canvas)
        {
            var host = UI.Rect(canvas, "ForensicVision");
            UI.Stretch(host, 0, 0, 0, 0);
            host.SetAsFirstSibling(); // nën panelet, mbi skenën 3D
            tint = host.gameObject.AddComponent<Image>();
            tint.color = new Color(0.32f, 0.22f, 0.95f, 0.15f);
            tint.raycastTarget = false;

            banner = UI.Rect(host, "Banner");
            banner.anchorMin = banner.anchorMax = new Vector2(0.5f, 0f);
            banner.pivot = new Vector2(0.5f, 0f);
            banner.anchoredPosition = new Vector2(0, 150);
            banner.sizeDelta = new Vector2(520, 40);
            var bg = UI.Card(banner, "Bg", new Color(0.12f, 0.08f, 0.3f, 0.85f), new Color(0.62f, 0.52f, 1f, 0.9f), 12);
            UI.Stretch(bg.rectTransform, 0, 0, 0, 0);
            bg.raycastTarget = false;
            var t = UI.Label(banner, "VIZIONI FORENSIK · kliko një gjurmë që shkëlqen për ta mbledhur", Theme.SansSemi, 14, new Color(0.88f, 0.84f, 1f), TextAnchor.MiddleCenter);
            UI.Stretch(t.rectTransform, 10, 0, 10, 0);
            t.raycastTarget = false;
        }

        // ------------------------------------------------------------ gjendja
        public void SetVision(bool on)
        {
            VisionOn = on;
            if (tint != null) tint.gameObject.SetActive(on);
            Refresh();
        }

        // Gjurmët e mbledhura nuk shfaqen më; të tjerat duken vetëm me vizion.
        public void Refresh()
        {
            var s = gm != null ? gm.Session : null;
            foreach (var kv in marks)
            {
                bool hidden = s == null || s.PrintStatusOf(kv.Key) == PrintStatus.Hidden;
                kv.Value.SetActive(VisionOn && hidden && (s == null || !s.IsOver));
            }
        }

        void Update()
        {
            if (!VisionOn) return;
            float a = 0.18f + 0.14f * Mathf.Sin(Time.unscaledTime * 4f);
            var col = new Color(0.55f, 0.45f, 1f, a);
            foreach (var h in halos) if (h != null && h.gameObject.activeInHierarchy) h.material.color = col;
        }

        // ------------------------------------------------------------ pamja
        static GameObject Quad(Transform parent, string name, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size, size, 1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        static Material MarkMaterial()
        {
            if (markMat != null) return markMat;
            markMat = Theme.Ghost(new Color(0.72f, 0.62f, 1f, 1f));
            markMat.mainTexture = PrintTexture;
            markMat.renderQueue = 3100;
            return markMat;
        }

        static Material HaloMaterial()
        {
            if (haloMat != null) return new Material(haloMat);
            haloMat = Theme.Ghost(new Color(0.55f, 0.45f, 1f, 0.25f));
            haloMat.mainTexture = Theme.Ring.texture;
            return new Material(haloMat);
        }

        // Gjurmë gishti procedurale: vija koncentrike eliptike me pak zhurmë dhe një «delta».
        public static Texture2D PrintTexture
        {
            get
            {
                if (printTex != null) return printTex;
                const int size = 96;
                printTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                printTex.wrapMode = TextureWrapMode.Clamp;
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f;
                        float v = (y + 0.5f) / size * 2f - 1f;
                        float ex = u / 0.72f, ey = (v + 0.08f) / 0.95f;
                        float r = Mathf.Sqrt(ex * ex + ey * ey);
                        if (r > 1f) { px[y * size + x] = new Color32(255, 255, 255, 0); continue; }
                        float warp = Mathf.PerlinNoise(u * 3f + 7f, v * 3f + 3f) * 0.35f + 0.08f * Mathf.Sin(Mathf.Atan2(ey, ex) * 3f);
                        float ridge = Mathf.Abs(Mathf.Sin((r + warp) * 38f));
                        float a = Mathf.Clamp01((0.55f - ridge) * 4f) * Mathf.Clamp01((1f - r) * 6f);
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                }
                printTex.SetPixels32(px);
                printTex.Apply();
                return printTex;
            }
        }

        // Sendet e vogla ku qëndrojnë gjurmët.
        static void BuildProp(Transform root, string kind)
        {
            switch (kind)
            {
                case "glass":
                    Part(root, PrimitiveType.Cylinder, "Stem", new Vector3(0, 0.04f, 0), new Vector3(0.012f, 0.04f, 0.012f), Theme.Lit(Theme.Hex("#C8D6E0"), 0.9f));
                    Part(root, PrimitiveType.Cylinder, "Base", new Vector3(0, 0.003f, 0), new Vector3(0.06f, 0.003f, 0.06f), Theme.Lit(Theme.Hex("#C8D6E0"), 0.9f));
                    Part(root, PrimitiveType.Sphere, "Bowl", new Vector3(0, 0.11f, 0), new Vector3(0.075f, 0.07f, 0.075f), Theme.Ghost(new Color(0.8f, 0.88f, 0.95f, 0.45f)));
                    Part(root, PrimitiveType.Sphere, "Wine", new Vector3(0, 0.1f, 0), new Vector3(0.06f, 0.035f, 0.06f), Theme.Lit(Theme.Hex("#5A1420"), 0.6f));
                    break;
                case "plate":
                    Part(root, PrimitiveType.Cylinder, "Plate", new Vector3(0, 0.006f, 0), new Vector3(0.26f, 0.006f, 0.26f), Theme.Lit(Theme.Hex("#EDE6D3"), 0.5f));
                    Part(root, PrimitiveType.Cylinder, "PlateRim", new Vector3(0, 0.009f, 0), new Vector3(0.2f, 0.004f, 0.2f), Theme.Lit(Theme.Hex("#D8CBB0"), 0.5f));
                    break;
                case "post":
                    Part(root, PrimitiveType.Cube, "Newel", new Vector3(0, -0.4f, 0), new Vector3(0.12f, 1.1f, 0.12f), Theme.Lit(Theme.Hex("#5B3F2A"), 0.35f));
                    Part(root, PrimitiveType.Sphere, "NewelCap", new Vector3(0, 0.2f, 0), new Vector3(0.16f, 0.16f, 0.16f), Theme.Lit(Theme.Hex("#B8923F"), 0.6f));
                    break;
                case "bottle":
                    var b = new GameObject("Bottle");
                    b.transform.SetParent(root, false);
                    b.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Part(b.transform, PrimitiveType.Cylinder, "Body", new Vector3(0, 0, 0), new Vector3(0.08f, 0.12f, 0.08f), Theme.Lit(Theme.Hex("#1F4A2C"), 0.8f));
                    Part(b.transform, PrimitiveType.Cylinder, "Neck", new Vector3(0, 0.16f, 0), new Vector3(0.03f, 0.05f, 0.03f), Theme.Lit(Theme.Hex("#1F4A2C"), 0.8f));
                    break;
                case "switch":
                    Part(root, PrimitiveType.Cube, "SwitchPlate", new Vector3(0, 0, 0.006f), new Vector3(0.08f, 0.12f, 0.012f), Theme.Lit(Theme.Hex("#E8E2D2"), 0.4f));
                    Part(root, PrimitiveType.Cube, "SwitchKey", new Vector3(0, 0, 0.014f), new Vector3(0.025f, 0.045f, 0.01f), Theme.Lit(Theme.Hex("#CFC7B4"), 0.4f));
                    break;
            }
        }

        static void Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            HouseDressing.Part(parent, type, name, pos, scale, mat);
        }
    }

    // Kthen një send gjithmonë nga kamera (gjurmët mbi sende të rrumbullakëta).
    public sealed class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var dir = transform.position - cam.transform.position;
            if (dir.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            transform.position = transform.parent.position - dir.normalized * 0.06f;
        }
    }
}
