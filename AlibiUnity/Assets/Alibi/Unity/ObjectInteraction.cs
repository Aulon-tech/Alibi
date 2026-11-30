using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    // Karta 5 — objektet fizike në dhoma (thikë, gotë, pusullë, telefon, orë...).
    //  · Kur lojtari afrohet, objekti merr një shkëlqim të artë.
    //  · Klikimi hap pamjen nga afër: emri, përshkrimi dhe çfarë i tregon detektivit.
    //  · Objektet e vërteta shtohen si fakte në deduksion; të tjerat janë gjurmë të rreme.
    // Ekzaminimi është falas: nuk kushton nga buxheti.
    public sealed class ObjectInteraction : MonoBehaviour
    {
        const float GlowRange = 3.5f;

        GameManager gm;
        VillaView villa;
        readonly List<ObjectProp> props = new List<ObjectProp>();
        RectTransform closeUpHost;

        // Objektet ndërtohen para HouseDressing, që banorët të mos qëndrojnë mbi to.
        public static void BuildProps(VillaView view)
        {
            var c = view.Case;
            if (c == null || c.Objects.Count == 0) return;
            foreach (var o in c.Objects)
            {
                var rv = ForensicSystem.RoomOf(view, o.Room);
                if (rv == null) continue;
                var go = new GameObject("ForensicObject_" + o.Id);
                go.transform.SetParent(rv.transform, false);
                go.transform.localPosition = ForensicSystem.Local(rv.Layout, o.U, o.Y, o.V);
                go.transform.localRotation = Quaternion.Euler(0f, o.Yaw, 0f);
                var prop = go.AddComponent<ObjectProp>();
                prop.Id = o.Id;
                float glowSize = BuildMesh(go.transform, o.Look);
                prop.Glow = Glow(go.transform, glowSize);
                var col = go.AddComponent<BoxCollider>();
                col.isTrigger = true; // klikohet, por nuk pengon ecjen
                float s = Mathf.Max(0.45f, glowSize);
                // ora është në mur: e hollë, që të mos e ndalojë ecjen përgjatë murit
                col.size = o.Look == "clock" ? new Vector3(s, s, 0.12f) : new Vector3(s, Mathf.Min(s, 0.3f), s);
                col.center = new Vector3(0f, o.Look == "clock" ? 0f : 0.08f, 0f);
            }
        }

        public void Init(GameManager manager, VillaView view, Transform canvas)
        {
            gm = manager;
            villa = view;
            props.Clear();
            props.AddRange(view.GetComponentsInChildren<ObjectProp>(true));
            foreach (var p in props)
            {
                int id = p.Id;
                var relay = p.gameObject.GetComponent<ClickRelay>();
                if (relay == null) relay = p.gameObject.AddComponent<ClickRelay>(); // jo «??»: Unity ka «null» të vetin
                relay.OnClick = () => { if (gm != null) gm.ExamineObject(id); };
            }
            closeUpHost = UI.Rect(canvas, "ObjectCloseUp");
            UI.Stretch(closeUpHost, 0, 0, 0, 0);
            closeUpHost.gameObject.SetActive(false);
        }

        void Update()
        {
            if (gm == null || gm.Rig == null) return;
            var eye = gm.Rig.FpPosition;
            float feet = eye.y - gm.Rig.EyeHeight;
            float pulse = 0.22f + 0.16f * Mathf.Sin(Time.unscaledTime * 3.2f);
            foreach (var p in props)
            {
                if (p == null || p.Glow == null) continue;
                var pos = p.transform.position;
                bool sameFloor = Mathf.Abs(pos.y - feet) < 2.6f;
                bool near = sameFloor && (new Vector2(pos.x - eye.x, pos.z - eye.z)).sqrMagnitude < GlowRange * GlowRange;
                bool done = gm.Session != null && gm.Session.IsExamined(p.Id);
                bool show = near && !done && (gm.Session == null || !gm.Session.IsOver);
                if (p.Glow.activeSelf != show) p.Glow.SetActive(show);
                if (show) p.GlowRenderer.material.color = new Color(1f, 0.82f, 0.4f, pulse);
            }
        }

        // ------------------------------------------------------------ pamja nga afër
        public void ShowCloseUp(ForensicObject o, AskOutcome outcome)
        {
            if (closeUpHost == null) return;
            UI.Clear(closeUpHost);
            closeUpHost.SetAsLastSibling();
            closeUpHost.gameObject.SetActive(true);
            var shade = Panels.Overlay(closeUpHost, "Shade");
            var card = Panels.ParchmentCard(shade, "CloseUp");
            var root = card.transform;
            float w = 640, pad = 30, iw = w - pad * 2, y = 26;
            var c = gm.Session.Case;

            UI.LabelAt(root, "PROVË FIZIKE · " + c.Rooms[o.Room].Name.ToUpperInvariant(), Theme.Mono, 13, Theme.ParchMuted, pad, y, iw, 18);
            y += 24;
            var badge = UI.Panel(root, "Icon", Theme.WithAlpha(Theme.ParchInk, 0.08f), 40, false);
            UI.Place(badge.rectTransform, pad, y, 72, 72);
            UI.Border(badge.transform, Theme.WithAlpha(Theme.ParchInk, 0.3f), 40);
            var icon = UI.Label(badge.transform, Glyph(o.Look), Theme.Serif, 34, Theme.ParchInk, TextAnchor.MiddleCenter);
            UI.Stretch(icon.rectTransform, 0, 0, 0, 0);
            UI.LabelAt(root, o.Name, Theme.Serif, 32, Theme.ParchInk, pad + 88, y + 2, iw - 88, 40);
            float dh = Panels.Paragraph(root, o.Description, Theme.SerifItalic, 18, Theme.ParchMuted, pad + 88, y + 44, iw - 88);
            y += Mathf.Max(80, 44 + dh) + 12;

            UI.LabelAt(root, "ÇFARË TË TREGON", Theme.Mono, 12, Theme.ParchMuted, pad, y, iw, 16);
            y += 20;
            y += Panels.Paragraph(root, o.Finding, Theme.Sans, 17, Theme.ParchInk, pad, y, iw) + 12;

            bool isFact = outcome != null && outcome.Statement != null && outcome.Statement.IsFact;
            string tag = isFact ? "Provë e vërtetë · u shtua në deduksion" : outcome != null && outcome.Duplicate ? "E ekzaminuar më parë" : "Nuk e ngushton dyshimin";
            Color tagCol = isFact ? Theme.Hex("#1F4E79") : Theme.ParchMuted;
            float tw = UI.TextWidth(tag, Theme.SansSemi, 13) + 24;
            var chip = UI.Card(root, "Tag", new Color(0.16f, 0.13f, 0.09f, 0.06f), Theme.WithAlpha(tagCol, 0.6f), 12);
            UI.Place(chip.rectTransform, pad, y, tw, 28);
            var ct = UI.Label(chip.transform, tag, Theme.SansSemi, 13, tagCol, TextAnchor.MiddleCenter);
            UI.Stretch(ct.rectTransform, 0, 0, 0, 0);
            ct.horizontalOverflow = HorizontalWrapMode.Overflow;
            y += 36;
            if (isFact && outcome.NewlyCleared.Count > 0)
            {
                var names = new List<string>();
                foreach (var k in outcome.NewlyCleared) names.Add(c.Suspects[k].Def);
                y += Panels.Paragraph(root, QuestionEngine.JoinNames(names) + (names.Count > 1 ? " dolën" : " doli") + " jashtë dyshimit.", Theme.SansSemi, 15, Theme.Hex("#1F4E79"), pad, y, iw) + 8;
            }
            if (outcome != null && outcome.Conflict != null)
            {
                y += Panels.Paragraph(root, gm.Session.ConflictText(outcome.Conflict), Theme.Sans, 14, Theme.Hex("#8E2C24"), pad, y, iw) + 8;
            }
            y += 6;
            var close = UI.Button(root, "Mbyll", BtnStyle.Parchment, Close, 16, 10);
            UI.Place(close.Rect, pad, y, 150, 46);
            var dossier = UI.Button(root, "Hap dosjen", BtnStyle.ParchmentGhost, () => { Close(); gm.OpenEvidence(); }, 15, 10);
            UI.Place(dossier.Rect, pad + 162, y, 170, 46);
            y += 46 + 26;
            Panels.Center(card.rectTransform, w, y);
        }

        public bool IsOpen { get { return closeUpHost != null && closeUpHost.gameObject.activeSelf; } }

        public void Close()
        {
            if (closeUpHost == null) return;
            UI.Clear(closeUpHost);
            closeUpHost.gameObject.SetActive(false);
        }

        static string Glyph(string look)
        {
            switch (look)
            {
                case "knife": return "†";
                case "clock": return "◷";
                case "phone": return "☎";
                case "glass": return "◇";
                case "note": return "✉";
                default: return "?";
            }
        }

        // ------------------------------------------------------------ format 3D
        // Kthen madhësinë e përafërt të objektit (për shkëlqimin dhe collider-in).
        static float BuildMesh(Transform root, string look)
        {
            switch (look)
            {
                case "phone":
                    P(root, PrimitiveType.Cube, "Phone", new Vector3(0, 0.006f, 0), new Vector3(0.075f, 0.012f, 0.15f), Theme.Lit(Theme.Hex("#1A1D24"), 0.7f));
                    P(root, PrimitiveType.Cube, "Screen", new Vector3(0, 0.0125f, 0.004f), new Vector3(0.062f, 0.002f, 0.12f), Glow("#7FB3FF"));
                    return 0.4f;
                case "knife":
                    P(root, PrimitiveType.Cube, "Blade", new Vector3(0, 0.006f, 0.08f), new Vector3(0.03f, 0.004f, 0.2f), Theme.Lit(Theme.Hex("#B9C0C8"), 0.9f));
                    P(root, PrimitiveType.Cube, "Handle", new Vector3(0, 0.012f, -0.08f), new Vector3(0.028f, 0.022f, 0.11f), Theme.Lit(Theme.Hex("#3A2414"), 0.3f));
                    P(root, PrimitiveType.Cube, "Stain", new Vector3(0.02f, 0.001f, 0.12f), new Vector3(0.12f, 0.002f, 0.09f), Theme.Lit(Theme.Hex("#4A0E0E"), 0.2f));
                    return 0.55f;
                case "clock":
                    var face = new GameObject("ClockFace");
                    face.transform.SetParent(root, false);
                    face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    P(face.transform, PrimitiveType.Cylinder, "Rim", Vector3.zero, new Vector3(0.5f, 0.03f, 0.5f), Theme.Lit(Theme.Hex("#4A3320"), 0.4f));
                    P(face.transform, PrimitiveType.Cylinder, "Dial", new Vector3(0, 0.032f, 0), new Vector3(0.44f, 0.004f, 0.44f), Glow("#F0E6C8"));
                    P(root, PrimitiveType.Cube, "HourHand", new Vector3(0.04f, 0.05f, 0.04f), new Vector3(0.02f, 0.12f, 0.01f), Theme.Lit(Theme.Hex("#17130B"), 0.3f));
                    P(root, PrimitiveType.Cube, "MinuteHand", new Vector3(-0.03f, 0.07f, 0.04f), new Vector3(0.012f, 0.18f, 0.01f), Theme.Lit(Theme.Hex("#17130B"), 0.3f));
                    return 0.7f;
                case "glass":
                    P(root, PrimitiveType.Cylinder, "Base", new Vector3(0, 0.003f, 0), new Vector3(0.07f, 0.003f, 0.07f), Theme.Lit(Theme.Hex("#C8D6E0"), 0.9f));
                    P(root, PrimitiveType.Cylinder, "Stem", new Vector3(0, 0.045f, 0), new Vector3(0.012f, 0.045f, 0.012f), Theme.Lit(Theme.Hex("#C8D6E0"), 0.9f));
                    P(root, PrimitiveType.Sphere, "Bowl", new Vector3(0, 0.12f, 0), new Vector3(0.085f, 0.08f, 0.085f), Theme.Ghost(new Color(0.8f, 0.88f, 0.95f, 0.45f)));
                    P(root, PrimitiveType.Sphere, "Wine", new Vector3(0, 0.108f, 0), new Vector3(0.07f, 0.035f, 0.07f), Theme.Lit(Theme.Hex("#5A1420"), 0.6f));
                    P(root, PrimitiveType.Cube, "Lipstick", new Vector3(0, 0.15f, 0.04f), new Vector3(0.02f, 0.006f, 0.004f), Theme.Lit(Theme.Hex("#B0242E"), 0.4f));
                    return 0.4f;
                case "note":
                    P(root, PrimitiveType.Cube, "Paper", new Vector3(0, 0.002f, 0), new Vector3(0.16f, 0.003f, 0.21f), Theme.Lit(Theme.Hex("#E9DFC4"), 0.05f));
                    for (int i = 0; i < 4; i++)
                        P(root, PrimitiveType.Cube, "Line" + i, new Vector3(-0.01f, 0.004f, 0.06f - i * 0.035f), new Vector3(0.11f - i * 0.015f, 0.001f, 0.006f), Theme.Lit(Theme.Hex("#2A2218"), 0.1f));
                    return 0.45f;
                default:
                    P(root, PrimitiveType.Cube, "Thing", new Vector3(0, 0.05f, 0), Vector3.one * 0.1f, Theme.Lit(Theme.Gold, 0.4f));
                    return 0.4f;
            }
        }

        static Material Glow(string hex)
        {
            var c = Theme.Hex(hex);
            var m = Theme.Lit(c, 0.3f);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.4f);
            return m;
        }

        static GameObject Glow(Transform root, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Glow";
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            go.transform.localScale = new Vector3(size, size * 0.6f, size);
            var r = go.GetComponent<Renderer>();
            r.material = Theme.Ghost(new Color(1f, 0.82f, 0.4f, 0.25f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go.GetComponent<Collider>());
            go.SetActive(false);
            return go;
        }

        static void P(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            HouseDressing.Part(parent, type, name, pos, scale, mat);
        }
    }

    public sealed class ObjectProp : MonoBehaviour
    {
        public int Id;
        public GameObject Glow;
        Renderer glowRenderer;
        public Renderer GlowRenderer { get { return glowRenderer != null ? glowRenderer : (glowRenderer = Glow != null ? Glow.GetComponent<Renderer>() : null); } }
    }
}
