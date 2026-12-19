using System;
using System.Collections;
using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Alibi.Unity
{
    // Pjesa 1 — skenat kinematike në motor (pa video): makina natën, zyra, mbërritja në vilë dhe
    // kalimet mes kartave. Gjithçka ndërtohet me gjeometri procedurale si dhomat e vilës.
    // Teksti vjen nga StoryData; kjo klasë vetëm e luan sekuencën dhe në fund hap kartën e radhës.
    public sealed class CinematicController : MonoBehaviour
    {
        struct Shot
        {
            public Vector3 Pos, Look;
            public float Fov;

            public Shot(Vector3 pos, Vector3 look, float fov)
            {
                Pos = pos;
                Look = look;
                Fov = fov;
            }
        }

        const float FigureScale = 4.2f; // SuspectFigure ~0.42 njësi → ~1.76 m (zyra dhe vila, që tani janë në metra)
        const float CarScale = 4f;      // modeli i makinës ~1.1 njësi → ~4.4 m
        const float Ground = -0.5f;     // lartësia e barit jashtë vilës (MapBuilder: ExtGround te −0.52 ± 0.02)

        StoryBeat beat;
        Camera cam;
        Canvas canvas;
        RectTransform root, rainLayer, phoneCard, caseLayer;
        Image fade, barTop, barBottom;
        Text caption, phoneTitle;
        DialogueSystem dialogue;
        Transform world;
        AudioSource loopSrc, sfxSrc;
        AudioClip rainClip, ringClip, knockClip;

        Func<float, Shot> camPath;
        Shot target;
        bool snapCamera = true;
        float sceneStart;
        bool finished;
        Action<int, StoryLine> onLine;
        readonly List<Action<float>> tickers = new List<Action<float>>();
        readonly List<RectTransform> drops = new List<RectTransform>();
        readonly List<float> dropSpeed = new List<float>();

        // Skenat e zyrës
        SuspectFigure detective, client;
        Shot shotWide, shotOnClient, shotOnDetective;
        Transform officeDoor;

        void Start()
        {
            beat = AlibiFlow.PendingStory ?? StoryData.Intro();
            AlibiFlow.PendingStory = null;
            BuildCamera();
            BuildAudio();
            BuildUI();
            AlibiFlow.DisableForeignCamerasAndLights(transform);
            foreach (var l in Finder.All<AudioListener>()) if (!l.transform.IsChildOf(transform)) l.enabled = false;
            StartCoroutine(Run());
        }

        // ───────────────────────── rrjedha ─────────────────────────

        IEnumerator Run()
        {
            fade.color = Color.black;
            for (int i = 0; i < beat.Scenes.Count; i++) yield return PlayScene(beat.Scenes[i]);
            Finish();
        }

        IEnumerator PlayScene(StoryScene scene)
        {
            ResetWorld();
            BuildScene(scene);
            caption.text = scene.Caption ?? "";
            sceneStart = Time.time;
            snapCamera = true;
            if (scene.Kind == StorySceneKind.CaseCard)
            {
                bool go = false;
                BuildCaseCard(scene, () => go = true); // ndërtohet para zbardhjes, që të mos dalë ekran bosh
                yield return Fade(0f, 0.9f);
                while (!go) yield return null;
                yield return Fade(1f, 0.6f);
                yield break;
            }
            yield return Fade(0f, 0.9f);
            yield return new WaitForSeconds(0.7f);
            for (int i = 0; i < scene.Lines.Count; i++)
            {
                var line = scene.Lines[i];
                if (onLine != null) onLine(i, line);
                if (line.IsPhone && !phoneCard.gameObject.activeSelf) yield return Ring(1.6f);
                bool done = false;
                dialogue.Show(line, () => done = true);
                SetTalking(line.Speaker, true);
                while (!done) yield return null;
                SetTalking(line.Speaker, false);
                if (line.IsPhone) phoneCard.gameObject.SetActive(false);
            }
            dialogue.Hide();
            while (Time.time - sceneStart < scene.MinSeconds) yield return null;
            yield return Fade(1f, 0.8f);
        }

        IEnumerator Ring(float seconds)
        {
            phoneCard.gameObject.SetActive(true);
            if (ringClip != null) sfxSrc.PlayOneShot(ringClip, 0.5f);
            yield return new WaitForSeconds(seconds);
        }

        IEnumerator Fade(float to, float seconds)
        {
            float from = fade.color.a;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            fade.color = new Color(0, 0, 0, to);
        }

        void Skip()
        {
            if (finished) return;
            StopAllCoroutines();
            dialogue.Hide();
            StartCoroutine(SkipOut());
        }

        IEnumerator SkipOut()
        {
            yield return Fade(1f, 0.35f);
            Finish();
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            AlibiFlow.MarkStorySeen(beat.Id);
            RenderSettings.fog = false;

            // Pas kinematikes hyhet drejt ne karte. Pa slides teksti ne mes:
            // «si luhet» e jep FTUEController brenda Kartes 1, hap pas hapi.
            if (beat.NextCard >= 1 && beat.NextCard <= AlibiFlow.LastCard) AlibiFlow.StartCase(LevelCards.Card(beat.NextCard));
            else AlibiFlow.ToMenu(StoryData.FinaleComingNote);
        }

        void SetTalking(string speaker, bool on)
        {
            if (speaker == StoryData.Detective && detective != null) detective.SetTalking(on);
            if (speaker == StoryData.Client && client != null) client.SetTalking(on);
        }

        // ───────────────────────── kamera, audio, UI ─────────────────────────

        void BuildCamera()
        {
            var go = new GameObject("CinematicCamera");
            go.transform.SetParent(transform, false);
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 250f;
            cam.fieldOfView = 50f;
            cam.depth = 10;
            go.AddComponent<AudioListener>();
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (camPath != null) target = camPath(Time.time - sceneStart);
            float k = snapCamera ? 1f : Mathf.Clamp01(Time.deltaTime * 2.4f);
            var pos = Vector3.Lerp(cam.transform.position, target.Pos, k);
            var look = target.Look - target.Pos;
            var rot = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look, Vector3.up) : cam.transform.rotation;
            cam.transform.SetPositionAndRotation(pos, Quaternion.Slerp(cam.transform.rotation, rot, k));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, target.Fov, k);
            snapCamera = false;
        }

        void Update()
        {
            float t = Time.time - sceneStart;
            for (int i = 0; i < tickers.Count; i++) tickers[i](t);
            if (rainLayer != null && rainLayer.gameObject.activeSelf)
            {
                for (int i = 0; i < drops.Count; i++)
                {
                    var d = drops[i];
                    var p = d.anchoredPosition + new Vector2(0.22f, -1f) * dropSpeed[i] * Time.deltaTime;
                    if (p.y < -600) p = new Vector2(UnityEngine.Random.Range(-1100f, 900f), 600 + UnityEngine.Random.Range(0f, 200f));
                    d.anchoredPosition = p;
                }
            }
            if (phoneCard != null && phoneCard.gameObject.activeSelf)
                phoneCard.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.time * 18f));
        }

        void BuildAudio()
        {
            loopSrc = gameObject.AddComponent<AudioSource>();
            loopSrc.loop = true;
            loopSrc.playOnAwake = false;
            sfxSrc = gameObject.AddComponent<AudioSource>();
            sfxSrc.playOnAwake = false;
            try
            {
                rainClip = ProceduralAudio.Rain();
                ringClip = ProceduralAudio.Ring();
                knockClip = ProceduralAudio.Knock();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Alibi: audio procedural nuk u krijua: " + e.Message);
            }
        }

        void PlayLoop(AudioClip clip, float volume)
        {
            if (clip == null) return;
            loopSrc.clip = clip;
            loopSrc.volume = volume;
            loopSrc.Play();
        }

        void BuildUI()
        {
            canvas = AlibiFlow.CreateCanvas(transform, "CinematicCanvas", 20);
            root = (RectTransform)canvas.transform;

            rainLayer = UI.Rect(root, "Rain");
            rainLayer.anchorMin = rainLayer.anchorMax = new Vector2(0.5f, 0.5f);
            rainLayer.sizeDelta = Vector2.zero;
            for (int i = 0; i < 90; i++)
            {
                var img = UI.Panel(rainLayer, "Drop", new Color(0.78f, 0.86f, 1f, UnityEngine.Random.Range(0.08f, 0.22f)), 0, false);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(2f, UnityEngine.Random.Range(34f, 80f));
                rt.localRotation = Quaternion.Euler(0, 0, 12f);
                rt.anchoredPosition = new Vector2(UnityEngine.Random.Range(-1100f, 1000f), UnityEngine.Random.Range(-600f, 700f));
                drops.Add(rt);
                dropSpeed.Add(UnityEngine.Random.Range(1300f, 2000f));
            }
            rainLayer.gameObject.SetActive(false);

            barTop = UI.Panel(root, "BarTop", Color.black, 0, false);
            UI.StretchTop(barTop.rectTransform, 0, 0, 0, 92);
            barBottom = UI.Panel(root, "BarBottom", Color.black, 0, false);
            UI.StretchBottom(barBottom.rectTransform, 0, 0, 0, 92);
            caption = UI.LabelAt(barTop.rectTransform, "", Theme.Mono, 15, Theme.Gold, 64, 36, 1200, 22);

            phoneCard = UI.Card(root, "PhoneCard", new Color(0.05f, 0.07f, 0.1f, 0.94f), Theme.BlueLine, 16).rectTransform;
            phoneCard.anchorMin = phoneCard.anchorMax = new Vector2(1, 1);
            phoneCard.pivot = new Vector2(1, 1);
            phoneCard.anchoredPosition = new Vector2(-64, -120);
            phoneCard.sizeDelta = new Vector2(340, 104);
            var ring = UI.Rect(phoneCard, "Ring").gameObject.AddComponent<Image>();
            ring.sprite = Theme.Ring;
            ring.color = Theme.Blue;
            ring.raycastTarget = false;
            UI.Place(ring.rectTransform, 22, 30, 44, 44);
            UI.LabelAt(phoneCard, "TELEFONI PO BIE", Theme.Mono, 13, Theme.Blue, 86, 26, 240, 18);
            phoneTitle = UI.LabelAt(phoneCard, "Numër i panjohur", Theme.SansSemi, 20, Theme.Text, 86, 48, 240, 28);
            phoneCard.gameObject.SetActive(false);

            caseLayer = UI.Rect(root, "CaseCard");
            UI.Stretch(caseLayer, 0, 0, 0, 0);

            var dGo = new GameObject("DialogueSystem", typeof(RectTransform));
            dGo.transform.SetParent(root, false);
            UI.Stretch((RectTransform)dGo.transform, 0, 0, 0, 0);
            dialogue = dGo.AddComponent<DialogueSystem>();
            dialogue.Build((RectTransform)dGo.transform);

            fade = UI.Panel(root, "Fade", Color.black, 0, false);
            UI.Stretch(fade.rectTransform, 0, 0, 0, 0);

            var skip = UI.Button(root, "Kalo ›", BtnStyle.Ghost, Skip, 15, 10);
            skip.Rect.anchorMin = skip.Rect.anchorMax = new Vector2(1, 1);
            skip.Rect.pivot = new Vector2(1, 1);
            skip.Rect.anchoredPosition = new Vector2(-48, -24);
            skip.Rect.sizeDelta = new Vector2(120, 44);
        }

        void BuildCaseCard(StoryScene scene, Action go)
        {
            UI.Clear(caseLayer);
            barTop.gameObject.SetActive(false);
            barBottom.gameObject.SetActive(false);
            var bg = UI.Panel(caseLayer, "Bg", new Color(0.03f, 0.035f, 0.05f, 1f), 0, true);
            UI.Stretch(bg.rectTransform, 0, 0, 0, 0);
            bool playable = scene.Card <= AlibiFlow.LastCard;
            var c = playable ? LevelCards.Card(scene.Card) : null;
            var card = Panels.ParchmentCard(bg.transform, "Dossier");
            float w = 980, pad = 48, y = 40;
            var r = card.transform;
            UI.LabelAt(r, "DOSJA " + scene.Card + " · " + StoryData.Villa.ToUpperInvariant(), Theme.Mono, 15, Theme.ParchMuted, pad, y, w - pad * 2, 20);
            y += 30;
            string title = c != null ? c.Title : "Karta " + scene.Card + " — Finalja";
            UI.LabelAt(r, title, Theme.Serif, 48, Theme.ParchInk, pad, y, w - pad * 2, 60);
            y += 74;
            y += Panels.Paragraph(r, scene.CardStory, Theme.Sans, 20, Theme.ParchInk, pad, y, w - pad * 2) + 18;
            if (c != null)
            {
                string config = c.N + " të dyshuar · " + c.RoomCount + " dhoma · " + c.T + " orë · buxhet " + c.Budget + " pyetje";
                y += Panels.Paragraph(r, config, Theme.Mono, 14, Theme.ParchMuted, pad, y, w - pad * 2) + 24;
            }
            else
            {
                y += Panels.Paragraph(r, "Kjo dosje po përgatitet — mjetet forensike vijnë në versionin tjetër.", Theme.SansSemi, 16, Theme.ParchMuted, pad, y, w - pad * 2) + 24;
            }
            Panels.Stamp(r, scene.Card == StoryData.LastStoryCard ? "FINALJA" : "E HAPUR", Theme.Red, w - pad - 150, 40);
            var b = UI.Button(r, playable ? "Hyr në vilë ›" : "Kthehu te menyja", BtnStyle.Parchment, () => go(), 18, 10);
            UI.Place(b.Rect, pad, y, 260, 52);
            y += 52 + 40;
            Panels.Center(card.rectTransform, w, y);
        }

        // ───────────────────────── bota ─────────────────────────

        void ResetWorld()
        {
            if (world != null) Destroy(world.gameObject);
            world = new GameObject("CinematicWorld").transform;
            world.SetParent(transform, false);
            tickers.Clear();
            onLine = null;
            camPath = null;
            detective = client = null;
            officeDoor = null;
            UI.Clear(caseLayer);
            barTop.gameObject.SetActive(true);
            barBottom.gameObject.SetActive(true);
            phoneCard.gameObject.SetActive(false);
            rainLayer.gameObject.SetActive(false);
            loopSrc.Stop();
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.16f);
            cam.backgroundColor = Color.black;
            target = new Shot(new Vector3(0, 1, -5), Vector3.zero, 50f);
        }

        void BuildScene(StoryScene scene)
        {
            switch (scene.Kind)
            {
                case StorySceneKind.CarNight: BuildCar(); break;
                case StorySceneKind.Office: BuildOffice(false, true, false); break;
                case StorySceneKind.OfficeKnock: BuildOffice(false, false, true); break;
                case StorySceneKind.OfficeNight: BuildOffice(true, false, false); break;
                case StorySceneKind.PhoneCall: BuildPhoneCall(); break;
                case StorySceneKind.VillaArrival: BuildVillaArrival(); break;
                case StorySceneKind.VillaShelf: BuildVillaShelf(); break;
            }
        }

        static GameObject Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default(Vector3))
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material m, Vector3 euler = default(Vector3))
        {
            return Prim(p, PrimitiveType.Cube, n, pos, size, m, euler);
        }

        static Light AddLight(Transform parent, LightType type, Vector3 pos, Color color, float range, float intensity, Vector3 euler = default(Vector3), float spot = 50f)
        {
            var go = new GameObject(type + "Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            if (type == LightType.Spot) l.spotAngle = spot;
            return l;
        }

        static Material Mat(string hex, float smooth = 0.2f)
        {
            return Theme.Lit(Theme.Hex(hex), smooth);
        }

        static Material Glow(Color c)
        {
            return Theme.Ghost(c);
        }

        SuspectFigure Figure(Transform parent, string id, string name, string colorHex, Vector3 pos, float scale)
        {
            var f = SuspectFigure.Build(parent, new SuspectInfo(id, name, name, name, "", colorHex));
            f.transform.localPosition = pos;
            f.transform.localScale = Vector3.one * scale;
            return f;
        }

        static void Face(SuspectFigure f, Vector3 at)
        {
            var d = at - f.transform.position;
            d.y = 0;
            if (d.sqrMagnitude > 0.0001f) f.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            f.LookAt(at);
        }

        // Skena 1 — makina natën, në vetën e parë.
        void BuildCar()
        {
            var fogColor = new Color(0.025f, 0.03f, 0.045f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = 0.05f;
            RenderSettings.ambientLight = new Color(0.05f, 0.06f, 0.09f);
            cam.backgroundColor = fogColor;
            rainLayer.gameObject.SetActive(true);
            PlayLoop(rainClip, 0.32f);

            var w = world;
            var asphalt = Mat("#16181C", 0.85f);
            Box(w, "Road", new Vector3(0, -0.05f, 100), new Vector3(9, 0.1f, 220), asphalt);
            Box(w, "VergeL", new Vector3(-12, -0.06f, 100), new Vector3(15, 0.1f, 220), Mat("#0E1510", 0.1f));
            Box(w, "VergeR", new Vector3(12, -0.06f, 100), new Vector3(15, 0.1f, 220), Mat("#0E1510", 0.1f));
            Box(w, "EdgeLine", new Vector3(2.3f, 0.005f, 100), new Vector3(0.12f, 0.01f, 220), Mat("#BDB7A6", 0.4f));

            var scroll = new List<Transform>();
            var scrollWrap = new List<float>();
            var dashMat = Mat("#D8D1BE", 0.5f);
            for (int i = 0; i < 24; i++)
            {
                scroll.Add(Box(w, "Dash", new Vector3(-1.9f, 0.006f, i * 7f), new Vector3(0.14f, 0.01f, 2.4f), dashMat).transform);
                scrollWrap.Add(24 * 7f);
            }
            var postMat = Mat("#D9D6CF", 0.3f);
            var reflector = Glow(new Color(1f, 0.25f, 0.2f, 1f));
            var trunk = Mat("#1E1812", 0.1f);
            var leaves = Mat("#0F1D14", 0.1f);
            for (int i = 0; i < 12; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                var post = new GameObject("Post").transform;
                post.SetParent(w, false);
                post.localPosition = new Vector3(4.4f * side, 0, i * 16f + 4);
                Prim(post, PrimitiveType.Cylinder, "Pole", new Vector3(0, 0.45f, 0), new Vector3(0.09f, 0.45f, 0.09f), postMat);
                Box(post, "Reflector", new Vector3(0, 0.78f, -0.05f), new Vector3(0.06f, 0.12f, 0.02f), reflector);
                scroll.Add(post);
                scrollWrap.Add(12 * 16f);
                var tree = new GameObject("Tree").transform;
                tree.SetParent(w, false);
                tree.localPosition = new Vector3((7.5f + (i * 37 % 5)) * side, 0, i * 16f + 11);
                Prim(tree, PrimitiveType.Cylinder, "Trunk", new Vector3(0, 1.4f, 0), new Vector3(0.35f, 1.4f, 0.35f), trunk);
                Prim(tree, PrimitiveType.Sphere, "Crown", new Vector3(0, 3.6f, 0), new Vector3(3.2f, 3.6f, 3.2f), leaves);
                scroll.Add(tree);
                scrollWrap.Add(12 * 16f);
            }
            tickers.Add(t =>
            {
                float speed = 15f;
                for (int i = 0; i < scroll.Count; i++)
                {
                    var p = scroll[i].localPosition;
                    p.z -= speed * Time.deltaTime;
                    if (p.z < -4f) p.z += scrollWrap[i];
                    scroll[i].localPosition = p;
                }
            });

            // Makina që vjen nga përballë: dy drita që kalojnë në korsinë tjetër.
            var oncoming = new GameObject("Oncoming").transform;
            oncoming.SetParent(w, false);
            var headGlow = Glow(new Color(1f, 0.95f, 0.8f, 1f));
            Prim(oncoming, PrimitiveType.Sphere, "L", new Vector3(-0.55f, 0.7f, 0), Vector3.one * 0.22f, headGlow);
            Prim(oncoming, PrimitiveType.Sphere, "R", new Vector3(0.55f, 0.7f, 0), Vector3.one * 0.22f, headGlow);
            AddLight(oncoming, LightType.Point, new Vector3(0, 0.8f, -1.5f), new Color(1f, 0.92f, 0.8f), 14f, 2.5f);
            tickers.Add(t =>
            {
                float cycle = (t + 2.5f) % 9f;
                oncoming.localPosition = new Vector3(-4.0f, 0, 140f - cycle * 30f);
            });

            // Kabina
            var dash = Mat("#0D0F12", 0.25f);
            Box(w, "Dashboard", new Vector3(0, 0.78f, 0.88f), new Vector3(1.9f, 0.32f, 0.55f), dash);
            Box(w, "DashLip", new Vector3(0, 0.95f, 0.76f), new Vector3(1.9f, 0.05f, 0.34f), dash);
            Box(w, "Hood", new Vector3(0, 0.86f, 2.05f), new Vector3(1.75f, 0.06f, 1.9f), Mat("#1A1D24", 0.92f));
            var pillar = Mat("#08090B", 0.2f);
            Box(w, "PillarL", new Vector3(-0.88f, 1.27f, 0.68f), new Vector3(0.1f, 0.88f, 0.1f), pillar, new Vector3(-48.7f, 0, 0));
            Box(w, "PillarR", new Vector3(0.88f, 1.27f, 0.68f), new Vector3(0.1f, 0.88f, 0.1f), pillar, new Vector3(-48.7f, 0, 0));
            Box(w, "Roof", new Vector3(0, 1.6f, 0.1f), new Vector3(1.9f, 0.08f, 1.0f), pillar);
            Box(w, "Mirror", new Vector3(0, 1.43f, 0.44f), new Vector3(0.26f, 0.07f, 0.03f), pillar);
            var gauge = Glow(new Color(0.35f, 0.7f, 1f, 1f));
            Prim(w, PrimitiveType.Cylinder, "GaugeL", new Vector3(-0.47f, 0.92f, 0.61f), new Vector3(0.11f, 0.004f, 0.11f), gauge, new Vector3(-70, 0, 0));
            Prim(w, PrimitiveType.Cylinder, "GaugeR", new Vector3(-0.29f, 0.92f, 0.61f), new Vector3(0.11f, 0.004f, 0.11f), gauge, new Vector3(-70, 0, 0));
            var wheel = new GameObject("SteeringWheel").transform;
            wheel.SetParent(w, false);
            wheel.localPosition = new Vector3(-0.38f, 0.9f, 0.48f);
            wheel.localRotation = Quaternion.Euler(-62f, 0, 0);
            var rim = Mat("#121316", 0.4f);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                Box(wheel, "Rim", new Vector3(Mathf.Cos(a) * 0.19f, 0, Mathf.Sin(a) * 0.19f), new Vector3(0.08f, 0.03f, 0.03f), rim, new Vector3(0, -a * Mathf.Rad2Deg + 90f, 0));
            }
            Box(wheel, "Hub", Vector3.zero, new Vector3(0.09f, 0.04f, 0.09f), rim);
            Box(wheel, "Spoke", new Vector3(0, 0, -0.08f), new Vector3(0.03f, 0.03f, 0.16f), rim);
            tickers.Add(t => wheel.localRotation = Quaternion.Euler(-62f, 0, 0) * Quaternion.Euler(0, Mathf.Sin(t * 0.7f) * 4f, 0));

            // Fshirëset: lëvizin në rrafshin e xhamit.
            var wiperMat = Mat("#050506", 0.2f);
            var wipers = new Transform[2];
            float[] wx = { -0.62f, 0.12f };
            for (int i = 0; i < 2; i++)
            {
                var pivot = new GameObject("WiperPivot").transform;
                pivot.SetParent(w, false);
                pivot.localPosition = new Vector3(wx[i], 1.0f, 1.0f);
                pivot.localRotation = Quaternion.Euler(-48.7f, 0, 0);
                var arm = new GameObject("Arm").transform;
                arm.SetParent(pivot, false);
                Box(arm, "Blade", new Vector3(0.33f, 0, -0.01f), new Vector3(0.66f, 0.016f, 0.016f), wiperMat);
                wipers[i] = arm;
            }
            tickers.Add(t =>
            {
                float a = 6f + 112f * (0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / 1.5f));
                for (int i = 0; i < 2; i++) wipers[i].localRotation = Quaternion.Euler(0, 0, a);
            });

            AddLight(w, LightType.Spot, new Vector3(-0.65f, 0.75f, 3.0f), new Color(1f, 0.95f, 0.85f), 45f, 6f, new Vector3(5f, -2f, 0), 52f);
            AddLight(w, LightType.Spot, new Vector3(0.65f, 0.75f, 3.0f), new Color(1f, 0.95f, 0.85f), 45f, 6f, new Vector3(5f, 2f, 0), 52f);
            AddLight(w, LightType.Point, new Vector3(-0.35f, 0.98f, 0.62f), new Color(0.3f, 0.6f, 1f), 0.9f, 0.7f);

            camPath = t => new Shot(new Vector3(-0.38f, 1.2f + Mathf.Sin(t * 7.3f) * 0.006f, 0.05f), new Vector3(-0.3f + Mathf.Sin(t * 0.5f) * 0.25f, 0.95f, 20f), 62f);
            phoneTitle.text = "Numër i panjohur";
        }

        // Skena 2 — zyra e detektivit (metra; figurat zmadhohen me FigureScale).
        void BuildOffice(bool night, bool clientSeated, bool clientEnters)
        {
            var w = world;
            RenderSettings.ambientLight = night ? new Color(0.045f, 0.05f, 0.08f) : new Color(0.17f, 0.16f, 0.15f);
            cam.backgroundColor = Theme.Night;
            if (night) PlayLoop(rainClip, 0.18f);

            Box(w, "Floor", new Vector3(0, -0.05f, 0.5f), new Vector3(6, 0.1f, 5), Theme.Floor("oak", 6, 5));
            var wall = Mat(night ? "#20231F" : "#2D312C", 0.05f);
            var panel = Mat("#3A2A1E", 0.3f);
            Box(w, "BackWall", new Vector3(0, 1.4f, 3.0f), new Vector3(6, 2.8f, 0.1f), wall);
            Box(w, "Wainscot", new Vector3(0, 0.45f, 2.94f), new Vector3(6, 0.9f, 0.04f), panel);
            Box(w, "LeftWall", new Vector3(-3f, 1.4f, 0.5f), new Vector3(0.1f, 2.8f, 5), wall);
            Box(w, "RightWall", new Vector3(3f, 1.4f, 0.5f), new Vector3(0.1f, 2.8f, 5), wall);

            // Dritarja
            var sky = night ? new Color(0.05f, 0.08f, 0.16f, 1f) : new Color(0.55f, 0.62f, 0.7f, 1f);
            Box(w, "Window", new Vector3(1.45f, 1.65f, 2.93f), new Vector3(1.3f, 1.1f, 0.02f), Glow(sky));
            var frame = Mat("#1A1410", 0.3f);
            Box(w, "WinV", new Vector3(1.45f, 1.65f, 2.91f), new Vector3(0.05f, 1.1f, 0.03f), frame);
            Box(w, "WinH", new Vector3(1.45f, 1.65f, 2.91f), new Vector3(1.3f, 0.05f, 0.03f), frame);
            Box(w, "WinSill", new Vector3(1.45f, 1.08f, 2.88f), new Vector3(1.45f, 0.05f, 0.12f), frame);
            // Harta e vilës në mur
            Box(w, "MapFrame", new Vector3(-1.2f, 1.75f, 2.93f), new Vector3(0.95f, 0.65f, 0.03f), frame);
            Box(w, "Map", new Vector3(-1.2f, 1.75f, 2.91f), new Vector3(0.85f, 0.55f, 0.02f), Mat("#D9C9A3", 0.1f));
            var pin = Glow(new Color(0.8f, 0.2f, 0.18f, 1f));
            Box(w, "MapPin1", new Vector3(-1.42f, 1.86f, 2.895f), new Vector3(0.03f, 0.03f, 0.01f), pin);
            Box(w, "MapPin2", new Vector3(-1.05f, 1.66f, 2.895f), new Vector3(0.03f, 0.03f, 0.01f), pin);

            // Tavolina
            var wood = Mat("#5A3A22", 0.45f);
            Box(w, "DeskTop", new Vector3(0, 0.75f, 1.3f), new Vector3(1.7f, 0.05f, 0.85f), wood);
            Box(w, "PedestalL", new Vector3(-0.62f, 0.36f, 1.3f), new Vector3(0.42f, 0.72f, 0.8f), wood);
            Box(w, "PedestalR", new Vector3(0.62f, 0.36f, 1.3f), new Vector3(0.42f, 0.72f, 0.8f), wood);
            Box(w, "Modesty", new Vector3(0, 0.45f, 0.92f), new Vector3(0.82f, 0.5f, 0.03f), wood);
            var paper = Mat("#E9E3D3", 0.05f);
            Box(w, "Paper1", new Vector3(-0.15f, 0.78f, 1.25f), new Vector3(0.21f, 0.004f, 0.3f), paper, new Vector3(0, 12, 0));
            Box(w, "Paper2", new Vector3(0.12f, 0.779f, 1.18f), new Vector3(0.21f, 0.004f, 0.3f), paper, new Vector3(0, -8, 0));
            var phone = Box(w, "DeskPhone", new Vector3(-0.58f, 0.8f, 1.45f), new Vector3(0.2f, 0.07f, 0.24f), Mat("#0E0E10", 0.6f));
            var phoneGlow = Box(w, "PhoneLight", new Vector3(-0.58f, 0.84f, 1.36f), new Vector3(0.05f, 0.01f, 0.03f), Glow(new Color(0.4f, 0.75f, 1f, 1f)));
            phoneGlow.SetActive(false);
            if (night)
            {
                string[] tabs = { "#B8473E", "#3F7F9E", "#C49A45", "#5C8A4F" };
                for (int i = 0; i < 4; i++)
                {
                    var pos = new Vector3(-0.45f + i * 0.3f, 0.785f + i * 0.004f, 1.2f + (i % 2) * 0.12f);
                    Box(w, "Folder" + (i + 1), pos, new Vector3(0.26f, 0.012f, 0.34f), Mat("#C9B07A", 0.1f), new Vector3(0, -14 + i * 9, 0));
                    Box(w, "Tab" + (i + 1), pos + new Vector3(0.06f, 0.008f, 0.17f), new Vector3(0.09f, 0.006f, 0.04f), Mat(tabs[i], 0.2f), new Vector3(0, -14 + i * 9, 0));
                }
            }

            // Llamba e tavolinës
            var brass = Mat("#B08A45", 0.7f);
            Prim(w, PrimitiveType.Cylinder, "LampBase", new Vector3(0.58f, 0.785f, 1.55f), new Vector3(0.15f, 0.012f, 0.15f), brass);
            Box(w, "LampStem", new Vector3(0.58f, 0.98f, 1.55f), new Vector3(0.02f, 0.4f, 0.02f), brass);
            Prim(w, PrimitiveType.Cylinder, "LampShade", new Vector3(0.58f, 1.19f, 1.5f), new Vector3(0.3f, 0.05f, 0.18f), Mat("#2F5E3B", 0.6f));
            Prim(w, PrimitiveType.Sphere, "Bulb", new Vector3(0.58f, 1.15f, 1.5f), Vector3.one * 0.06f, Glow(new Color(1f, 0.85f, 0.55f, 1f)));
            AddLight(w, LightType.Point, new Vector3(0.58f, 1.05f, 1.45f), new Color(1f, 0.78f, 0.5f), night ? 4.5f : 3.5f, night ? 2.6f : 1.8f);
            if (!night)
            {
                var sun = AddLight(w, LightType.Directional, Vector3.zero, new Color(0.75f, 0.82f, 0.95f), 0, 0.55f, new Vector3(38f, 200f, 0));
                sun.shadows = LightShadows.Soft;
            }
            else
            {
                AddLight(w, LightType.Point, new Vector3(1.45f, 1.6f, 2.5f), new Color(0.35f, 0.45f, 0.8f), 3f, 0.6f);
            }

            // Kabineti i dosjeve
            var metal = Mat("#59605A", 0.5f);
            Box(w, "Cabinet", new Vector3(2.4f, 0.65f, 2.4f), new Vector3(0.55f, 1.3f, 0.6f), metal);
            for (int i = 0; i < 3; i++)
            {
                Box(w, "Seam" + i, new Vector3(2.4f, 0.43f + i * 0.42f, 2.095f), new Vector3(0.5f, 0.012f, 0.01f), Mat("#2E322F", 0.3f));
                Box(w, "Handle" + i, new Vector3(2.4f, 0.62f + i * 0.42f, 2.09f), new Vector3(0.12f, 0.025f, 0.02f), brass);
            }

            // Karriget
            var leather = Mat("#2A1B14", 0.35f);
            Box(w, "ChairSeatD", new Vector3(0, 0.45f, 1.95f), new Vector3(0.55f, 0.08f, 0.5f), leather);
            Box(w, "ChairBackD", new Vector3(0, 0.88f, 2.22f), new Vector3(0.55f, 0.8f, 0.08f), leather);
            Box(w, "ChairLegD", new Vector3(0, 0.2f, 1.95f), new Vector3(0.06f, 0.42f, 0.06f), metal);
            Box(w, "ChairSeatC", new Vector3(-0.15f, 0.45f, 0.35f), new Vector3(0.5f, 0.06f, 0.48f), leather);
            Box(w, "ChairBackC", new Vector3(-0.15f, 0.75f, 0.1f), new Vector3(0.5f, 0.55f, 0.06f), leather);
            for (int i = 0; i < 4; i++)
                Box(w, "ChairLegC", new Vector3(-0.15f + ((i & 1) == 0 ? -0.2f : 0.2f), 0.21f, 0.35f + ((i & 2) == 0 ? -0.19f : 0.19f)), new Vector3(0.04f, 0.42f, 0.04f), wood);

            // Dera (majtas) — për trokitjen
            var doorPivot = new GameObject("DoorPivot").transform;
            doorPivot.SetParent(w, false);
            doorPivot.localPosition = new Vector3(-2.94f, 0, -1.25f);
            Box(doorPivot, "Door", new Vector3(0, 1.05f, 0.45f), new Vector3(0.05f, 2.1f, 0.9f), Mat("#4A2F1C", 0.35f));
            Box(doorPivot, "Knob", new Vector3(0.05f, 1.0f, 0.8f), new Vector3(0.04f, 0.04f, 0.04f), brass);
            officeDoor = doorPivot;

            // Personazhet
            float seat = -0.08f;
            detective = Figure(w, "DET", StoryData.Detective, StoryData.DetectiveColor, new Vector3(0, seat, 1.9f), FigureScale);
            Vector3 clientSeat = new Vector3(-0.15f, seat, 0.38f);
            if (clientSeated || clientEnters)
            {
                client = Figure(w, "MIRA", StoryData.Client, StoryData.ClientColor, clientSeated ? clientSeat : new Vector3(-2.6f, 0, -0.8f), FigureScale);
                if (clientSeated) Face(client, detective.transform.position);
                else client.gameObject.SetActive(false);
            }
            Face(detective, clientSeated ? clientSeat : new Vector3(0, 0, 1.2f));

            shotWide = new Shot(new Vector3(-2.3f, 1.85f, -2.1f), new Vector3(0.1f, 0.95f, 1.25f), 44f);
            shotOnClient = new Shot(new Vector3(0.95f, 1.5f, 2.75f), new Vector3(-0.2f, 1.1f, 0.4f), 38f);
            shotOnDetective = new Shot(new Vector3(-1.15f, 1.45f, -1.25f), new Vector3(0.05f, 1.15f, 1.85f), 36f);
            target = night ? new Shot(new Vector3(-1.9f, 2.0f, -1.6f), new Vector3(0, 0.8f, 1.3f), 46f) : shotWide;
            if (night)
            {
                // Shtytje e ngadaltë drejt dosjeve mbi tavolinë.
                camPath = t =>
                {
                    float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 10f));
                    var a = new Shot(new Vector3(-1.9f, 2.0f, -1.6f), new Vector3(0, 0.8f, 1.3f), 46f);
                    return new Shot(Vector3.Lerp(a.Pos, new Vector3(-0.7f, 1.55f, 0.15f), k), Vector3.Lerp(a.Look, new Vector3(0, 0.78f, 1.25f), k), Mathf.Lerp(46f, 40f, k));
                };
            }

            phoneTitle.text = night ? "Mira Dushku" : "Numër i panjohur";
            var detRef = detective;
            var cliRef = client;
            onLine = (i, line) =>
            {
                if (line.IsPhone)
                {
                    phoneGlow.SetActive(true);
                    tickers.Add(t => phoneGlow.SetActive(phoneCard.gameObject.activeSelf && Mathf.Repeat(t * 4f, 1f) < 0.6f));
                }
                if (night) return;
                if (clientEnters && line.Speaker == null && line.Text.Contains("troket"))
                {
                    if (knockClip != null) sfxSrc.PlayOneShot(knockClip, 0.8f);
                    Face(detRef, new Vector3(-2.6f, 0, -0.8f));
                }
                if (clientEnters && line.Speaker == StoryData.Client && !cliRef.gameObject.activeSelf) StartCoroutine(ClientWalksIn(cliRef, clientSeat));
                if (line.Speaker == StoryData.Client) target = shotOnClient;
                else if (line.Speaker == StoryData.Detective) target = shotOnDetective;
                else target = shotWide;
            };
        }

        IEnumerator ClientWalksIn(SuspectFigure c, Vector3 seat)
        {
            float t = 0;
            while (t < 0.8f)
            {
                if (c == null || officeDoor == null) yield break;
                t += Time.deltaTime;
                officeDoor.localRotation = Quaternion.Euler(0, -95f * Mathf.SmoothStep(0, 1, t / 0.8f), 0);
                yield return null;
            }
            c.gameObject.SetActive(true);
            var from = new Vector3(-2.6f, 0, -0.8f);
            var mid = new Vector3(-0.15f, 0, -0.35f);
            Face(c, mid);
            Face(detective, c.transform.position);
            for (t = 0; t < 1.8f; t += Time.deltaTime)
            {
                if (c == null) yield break;
                float k = Mathf.SmoothStep(0, 1, t / 1.8f);
                var p = Vector3.Lerp(from, mid, k);
                p.y = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.025f;
                c.transform.localPosition = p;
                Face(detective, c.transform.position);
                yield return null;
            }
            Face(c, detective.transform.position);
            for (t = 0; t < 0.5f; t += Time.deltaTime)
            {
                if (c == null) yield break;
                c.transform.localPosition = Vector3.Lerp(mid, seat, t / 0.5f);
                yield return null;
            }
            if (c == null) yield break;
            c.transform.localPosition = seat;
            Face(detective, c.transform.position);
        }

        void BuildPhoneCall()
        {
            phoneTitle.text = StoryData.Client;
            cam.backgroundColor = new Color(0.02f, 0.025f, 0.035f);
            target = new Shot(new Vector3(0, 1, -5), Vector3.zero, 50f);
        }

        // ───────────────────────── vila ─────────────────────────

        VillaView BuildNightVilla(CaseDefinition c)
        {
            if (c.PathRooms == null) c.Prepare();
            var villa = MapBuilder.Build(world, c);
            HouseDressing.Build(villa);
            HouseDressing.SetResidentsMode(villa, ResidentsMode.Never);
            if (villa.Markers != null)
                for (int s = 0; s < c.N; s++)
                    for (int r = 0; r < c.RoomCount; r++)
                        if (villa.Markers[s, r] != null) villa.Markers[s, r].SetState(MarkerState.Hidden, false);
            // MapBuilder ndërton vetë kopshtin, gardhin, shtegun, dritën e hënës dhe derën e hyrjes (në metra).
            RenderSettings.ambientLight = new Color(0.1f, 0.11f, 0.16f);
            cam.backgroundColor = Theme.Hex("#070A10");
            return villa;
        }

        // Dera e vërtetë e vilës (MapBuilder.BuildFrontDoor): e hapim vetë, pa kontrollorin e afërsisë.
        Transform VillaFrontDoor(VillaView villa, out Light spill)
        {
            var pivot = villa.transform.Find("FrontDoorPivot");
            if (pivot != null)
            {
                var ctrl = pivot.GetComponent<FrontDoorController>();
                if (ctrl != null) ctrl.enabled = false;
            }
            var hall = MapBuilder.Layout("HO");
            spill = AddLight(world, LightType.Point, new Vector3(hall.Center.x, 1.4f, hall.Z0 + 1.6f), new Color(1f, 0.75f, 0.45f), 7f, 0f);
            return pivot;
        }

        // Vija e jashtme e gardhit në jug, si në MapBuilder.BuildExterior (kufijtë e vilës − 8 m).
        static float GateZ(VillaView villa)
        {
            return villa.Bounds.min.z - 8f;
        }

        Transform BuildCarModel(Transform parent)
        {
            var car = new GameObject("DetectiveCar").transform;
            car.SetParent(parent, false);
            var paint = Mat("#5B1E1E", 0.85f);
            var glass = Mat("#0B0F16", 0.95f);
            var tyre = Mat("#0A0A0A", 0.2f);
            Box(car, "Body", new Vector3(0, 0.13f, 0), new Vector3(1.1f, 0.16f, 0.48f), paint);
            Box(car, "Cabin", new Vector3(-0.06f, 0.27f, 0), new Vector3(0.58f, 0.14f, 0.44f), glass);
            Box(car, "RoofTop", new Vector3(-0.08f, 0.345f, 0), new Vector3(0.5f, 0.02f, 0.44f), paint);
            for (int i = 0; i < 4; i++)
                Prim(car, PrimitiveType.Cylinder, "Wheel", new Vector3((i & 1) == 0 ? -0.34f : 0.34f, 0.08f, (i & 2) == 0 ? -0.24f : 0.24f), new Vector3(0.16f, 0.03f, 0.16f), tyre, new Vector3(90, 0, 0));
            var head = Glow(new Color(1f, 0.95f, 0.8f, 1f));
            Box(car, "HeadL", new Vector3(0.555f, 0.15f, -0.15f), new Vector3(0.02f, 0.05f, 0.08f), head);
            Box(car, "HeadR", new Vector3(0.555f, 0.15f, 0.15f), new Vector3(0.02f, 0.05f, 0.08f), head);
            var tail = Glow(new Color(0.9f, 0.1f, 0.08f, 1f));
            Box(car, "TailL", new Vector3(-0.555f, 0.16f, -0.17f), new Vector3(0.02f, 0.04f, 0.07f), tail);
            Box(car, "TailR", new Vector3(-0.555f, 0.16f, 0.17f), new Vector3(0.02f, 0.04f, 0.07f), tail);
            AddLight(car, LightType.Spot, new Vector3(0.6f, 0.18f, 0), new Color(1f, 0.95f, 0.85f), 24f, 4f, new Vector3(8f, 90f, 0), 60f);
            return car;
        }

        // Skena 3 — makina arrin në rrugë para portës; kamera kalon nga makina te dera;
        // detektivi kalon portën, ecën në shteg dhe hyn nga dera e vërtetë e vilës.
        void BuildVillaArrival()
        {
            var villa = BuildNightVilla(LevelCards.Card1());
            villa.SetCrimeActive(true);
            rainLayer.gameObject.SetActive(true);
            PlayLoop(rainClip, 0.22f);
            Light spill;
            var door = VillaFrontDoor(villa, out spill);
            var hall = MapBuilder.Layout("HO");
            float doorX = hall.Center.x, doorZ = hall.Z0;
            float gateZ = GateZ(villa);
            float roadZ = gateZ - 4.2f;

            // Rruga jashtë gardhit, mbi barin (bari i MapBuilder është në y ≈ −0.5).
            Box(world, "Road", new Vector3(doorX, Ground + 0.01f, roadZ), new Vector3(110f, 0.02f, 7f), Mat("#1A1C20", 0.85f));
            Box(world, "RoadLine", new Vector3(doorX, Ground + 0.025f, roadZ), new Vector3(110f, 0.01f, 0.15f), Mat("#BDB7A6", 0.4f));

            var car = BuildCarModel(world);
            car.localScale = Vector3.one * CarScale;
            var carStart = new Vector3(doorX - 48f, Ground, roadZ + 1.6f);
            var carStop = new Vector3(doorX - 2.6f, Ground, roadZ + 1.6f);

            var walkStart = new Vector3(doorX - 2.2f, Ground, roadZ + 3.3f);
            var gate = new Vector3(doorX, Ground, gateZ - 0.6f);
            var porch = new Vector3(doorX, -0.1f, doorZ - 1.1f);
            var inside = new Vector3(doorX, 0f, doorZ + 2.0f);
            var walker = Figure(world, "DET", StoryData.Detective, StoryData.DetectiveColor, walkStart, FigureScale);
            walker.gameObject.SetActive(false);

            tickers.Add(t =>
            {
                float k = Mathf.Clamp01(t / 3.4f);
                k = 1f - (1f - k) * (1f - k) * (1f - k);
                car.localPosition = Vector3.Lerp(carStart, carStop, k);
                if (t > 3.6f && !walker.gameObject.activeSelf)
                {
                    walker.gameObject.SetActive(true);
                    Face(walker, gate);
                }
                if (t > 3.6f)
                {
                    Vector3 p;
                    if (t < 5.0f) p = Vector3.Lerp(walkStart, gate, Mathf.SmoothStep(0, 1, (t - 3.6f) / 1.4f));
                    else if (t < 7.6f) p = Vector3.Lerp(gate, porch, Mathf.SmoothStep(0, 1, (t - 5.0f) / 2.6f));
                    else if (t < 8.4f) p = porch;
                    else p = Vector3.Lerp(porch, inside, Mathf.Clamp01((t - 8.4f) / 1.2f));
                    bool moving = t < 7.6f || t > 8.4f;
                    if (moving) p.y += Mathf.Abs(Mathf.Sin(t * 9f)) * 0.04f;
                    walker.transform.localPosition = p;
                    if (t > 5.0f) Face(walker, new Vector3(doorX, 0, doorZ + 5f));
                }
                float dk = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 7.4f) / 1.0f));
                if (door != null) door.localRotation = Quaternion.Euler(0, -90f * dk, 0);
                spill.intensity = 2.6f * dk;
            });
            camPath = t =>
            {
                var cp = car.position;
                var follow = new Shot(cp + new Vector3(-9f, 3.4f, -7f), cp + new Vector3(2f, 0.8f, 2f), 44f);
                var final = new Shot(new Vector3(doorX + 1.2f, 2.8f, roadZ - 2.5f), new Vector3(doorX, 1.3f, doorZ), 36f);
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 3.0f) / 3.6f));
                return new Shot(Vector3.Lerp(follow.Pos, final.Pos, k), Vector3.Lerp(follow.Look, final.Look, k), Mathf.Lerp(follow.Fov, final.Fov, k));
            };
        }

        // Kalimi pas Kartës 3 — brenda vilës: kamera kalon nga Holli te Salloni dhe te rafti i
        // lëvizur në murin perëndimor të Bibliotekës (paralajmërim për kalimin e Kartës 4).
        void BuildVillaShelf()
        {
            var villa = BuildNightVilla(LevelCards.Card4());
            villa.SetSecretPassageVisible(false);
            Light spill;
            var door = VillaFrontDoor(villa, out spill);
            if (door != null) door.localRotation = Quaternion.Euler(0, -90f, 0);
            spill.intensity = 1.6f;

            var hall = MapBuilder.Layout("HO");
            var lib = MapBuilder.Layout("BI");
            // HouseDressing: ShelfW2 te (u 0.22, v 2.3) me P(u,v) = (X0 + u·Scale, Z0 + v·Scale).
            var shelf = new Vector3(lib.X0 + 0.22f * MapBuilder.Scale, 1.1f, lib.Z0 + 2.3f * MapBuilder.Scale);
            var walker = Figure(world, "DET", StoryData.Detective, StoryData.DetectiveColor, new Vector3(hall.Center.x + 1.6f, 0f, hall.Z0 + 5f), FigureScale);
            Face(walker, new Vector3(hall.Center.x, 0, hall.Z1 + 4f));

            var draft = AddLight(world, LightType.Point, shelf + new Vector3(1.2f, 0.6f, 0), new Color(0.55f, 0.72f, 1f), 4f, 0f);
            Light secret = villa.SecretPassage != null ? villa.SecretPassage.GetComponentInChildren<Light>(true) : null;
            tickers.Add(t =>
            {
                float k = Mathf.Clamp01((t - 4f) / 2f);
                float pulse = 0.6f + 0.4f * Mathf.Sin(t * 3.1f);
                draft.intensity = 2.2f * k * pulse;
                if (secret != null) secret.intensity = Mathf.Lerp(0.22f, 0.9f, k * pulse);
            });

            // Holli → dera HO–SA (z = hall.Z1) → Salloni → dera SA–BI (x = lib.X1) → para raftit.
            float eye = 1.7f;
            var pos = new[]
            {
                new Vector3(hall.Center.x, eye + 0.2f, hall.Z0 + 1.6f),
                new Vector3(hall.Center.x, eye, hall.Z1 + 3.0f),
                new Vector3(lib.X1 + 1.5f, eye, lib.Center.z + 0.5f),
                new Vector3(lib.X0 + 5.5f, eye - 0.2f, shelf.z - 2.2f)
            };
            var look = new[]
            {
                new Vector3(hall.Center.x, 1.5f, hall.Z1 + 2f),
                new Vector3(lib.X1, 1.5f, lib.Center.z),
                shelf + new Vector3(2f, 0.2f, 0f),
                shelf
            };
            camPath = t => AlongPath(pos, look, Mathf.Clamp01((t - 0.8f) / 6.5f), 46f, 38f);
        }

        // Kamera nëpër pika: secila pjesë me lëvizje të butë në fillim dhe në fund.
        static Shot AlongPath(Vector3[] pos, Vector3[] look, float u, float fovFrom, float fovTo)
        {
            int n = pos.Length - 1;
            float f = Mathf.Clamp01(u) * n;
            int i = Mathf.Min((int)f, n - 1);
            float k = Mathf.SmoothStep(0, 1, f - i);
            return new Shot(Vector3.Lerp(pos[i], pos[i + 1], k), Vector3.Lerp(look[i], look[i + 1], k), Mathf.Lerp(fovFrom, fovTo, u));
        }
    }

    // Tinguj të thjeshtë të krijuar me kod (pa skedarë audio): shiu, motori, zilja e telefonit, trokitja.
    static class ProceduralAudio
    {
        const int Rate = 22050;

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip Rain()
        {
            var rng = new System.Random(7);
            var d = new float[Rate * 3];
            float lp = 0, lp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.35f;
                lp2 += (lp - lp2) * 0.5f;
                float drop = rng.NextDouble() < 0.0015 ? (float)(rng.NextDouble() * 0.6) : 0f;
                d[i] = lp2 * 0.55f + drop;
            }
            // Bashkim i butë i fundit me fillimin që cikli të mos kërcasë.
            int x = Rate / 10;
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                d[d.Length - x + i] = d[d.Length - x + i] * (1 - k) + d[i] * k;
            }
            return Make("Rain", d);
        }

        public static AudioClip Ring()
        {
            var d = new float[(int)(Rate * 1.6f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                bool on = t < 0.4f || (t > 0.6f && t < 1.0f);
                if (!on) continue;
                float env = Mathf.Min(1f, Mathf.Min(t % 0.6f, 0.4f - (t % 0.6f)) * 60f);
                d[i] = env * 0.35f * (Mathf.Sin(2 * Mathf.PI * 440f * t) + Mathf.Sin(2 * Mathf.PI * 480f * t)) * (Mathf.Sin(2 * Mathf.PI * 20f * t) > 0 ? 1f : 0.6f);
            }
            return Make("Ring", d);
        }

        public static AudioClip Knock()
        {
            var rng = new System.Random(3);
            var d = new float[(int)(Rate * 0.9f)];
            float[] at = { 0f, 0.22f, 0.44f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float v = 0;
                foreach (var a in at)
                {
                    float u = t - a;
                    if (u < 0 || u > 0.15f) continue;
                    float env = Mathf.Exp(-u * 38f);
                    v += env * (0.7f * Mathf.Sin(2 * Mathf.PI * 95f * u) + 0.3f * (float)(rng.NextDouble() * 2 - 1));
                }
                d[i] = Mathf.Clamp(v, -1f, 1f);
            }
            return Make("Knock", d);
        }
    }
}
