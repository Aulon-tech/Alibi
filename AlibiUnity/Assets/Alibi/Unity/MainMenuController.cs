// MainMenuController.cs — Alibi kryefaqja (redizajnuar v3)
// Procedural UI: titull + butona (majtas), siluet detektivi me rim-light (djathtas)
// Lupe SDF, rreze drite, grimca ari — pa prefab, pa asset
using System.Collections;
using Alibi.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alibi.Unity
{
    public class MainMenuController : MonoBehaviour
    {
        // ── Cache per animacion ──
        Canvas     _canvas;
        RawImage   _lensGlow;
        float      _glowT;

        // ── Grimca (particles) ──
        const int  PCount = 22;
        RectTransform[] _pRTs;
        float[]  _pSpeeds;
        float[]  _pDrifts;

        // ── Sprite rrethi (generohet 1 here, riperdoret) ──
        static Sprite _circleSpr;

        // ── Level-select overlay ref ──
        GameObject _levelOverlay;

        // ==============================================================
        //  LIFECYCLE
        // ==============================================================

        void Start()
        {
            HideSceneObjects();
            Build();
            TryFirstRunFlow();
        }

        // Hera e pare qe hapet loja: intro → si luhet → Karta 1, pa e prekur menyne.
        // Perdoren flamujt qe ekzistojne (alibi_intro_seen + FTUEController.TutorialDone),
        // keshtu qe lojtari i vjeter e sheh menyne si gjithmone.
        void TryFirstRunFlow()
        {
            if (!IntroVideo.ShouldShow()) return;          // introja eshte pare njehere
            if (FTUEController.TutorialDone) return;       // tutoriali eshte bere
            if (AlibiFlow.NextCard() != 1) return;         // ka progres — jo lojtar i ri

            var go = new GameObject("_FirstRunIntro");
            go.transform.SetParent(_canvas.transform, false);
            var intro = go.AddComponent<IntroVideo>();
            intro.Play(_canvas.transform, LevelCards.Card(1), () =>
            {
                // Shenohet si e pare qe GameManager.ShowBrief te mos e perserise.
                IntroVideo.MarkSeen();
                // StartCard(1) luan rrefimin e Kartes 1 dhe pastaj e nis loje;
                // FTUEController.ShouldRun kthen true sepse TutorialDone eshte false,
                // keshtu qe tutoriali «si luhet» nis vete brenda Kartes 1.
                StartCard(1);
            });
        }

        void Update()
        {
            // Pulsi i drites ne lentet e lupes
            if (_lensGlow != null)
            {
                _glowT += Time.deltaTime;
                float a = 0.22f + 0.16f * Mathf.Sin(_glowT * 1.2f);
                _lensGlow.color = Theme.WithAlpha(Theme.Gold, a);
            }

            // Grimcat qe notojne lart
            if (_pRTs != null)
            {
                for (int i = 0; i < _pRTs.Length; i++)
                {
                    if (_pRTs[i] == null) continue;
                    var pos = _pRTs[i].anchoredPosition;
                    pos.y += _pSpeeds[i] * Time.deltaTime;
                    pos.x += _pDrifts[i] * Time.deltaTime;
                    if (pos.y > 1200f)
                    {
                        pos.y = Random.Range(-80f, -20f);
                        pos.x = Random.Range(60f, 1860f);
                    }
                    _pRTs[i].anchoredPosition = pos;
                }
            }
        }

        // ==============================================================
        //  FSHEH OBJEKTET 3D TE SKENES
        // ==============================================================

        void HideSceneObjects()
        {
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                cam.gameObject.SetActive(false);

            var camGo = new GameObject("_MenuCam");
            var c     = camGo.AddComponent<Camera>();
            c.clearFlags      = CameraClearFlags.SolidColor;
            // Midnight blue — me i pasur se zi i thjeshtë
            c.backgroundColor = new Color(0.035f, 0.040f, 0.065f);
            c.cullingMask     = 0;
        }

        // ==============================================================
        //  NDERTO MENU-NE
        // ==============================================================

        void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode        = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight  = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            var root = _canvas.GetComponent<RectTransform>();

            // Background midnight blue
            var bg = SolidRect(root, "bg", new Color(0.040f, 0.045f, 0.070f));
            Stretch(bg);

            // Vinjete
            BuildVignette(bg);

            // Rreze drite (prapa te gjithash)
            BuildLightRays(bg);

            // Silueta e detektivit (djathtas)
            BuildDetective(bg);

            // Paneli majtas: titulli + butonat
            BuildLeft(bg);

            // Grimca ari (mbi te gjitha)
            BuildParticles(bg);
        }

        // ==============================================================
        //  VIGNETTE
        // ==============================================================

        void BuildVignette(RectTransform parent)
        {
            int s = 8;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            float r = s * 0.5f;
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - r + 0.5f) / r;
                    float dy = (y - r + 0.5f) / r;
                    float d  = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a   = (byte)(Mathf.Clamp01(d - 0.15f) * 140);
                    px[y * s + x] = new Color32(0, 0, 8, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.filterMode = FilterMode.Bilinear;

            var go = new GameObject("vignette");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            Stretch(rt);
            var ri = go.AddComponent<RawImage>();
            ri.texture = tex;
            ri.raycastTarget = false;
        }

        // ==============================================================
        //  RREZE DRITE (light rays — atmosfer noir)
        // ==============================================================

        void BuildLightRays(RectTransform parent)
        {
            var rayTex = RayGradientTex(64, 4);

            // Te lehta — imazhi i detektivit i ka rrezet e veta; keto jane vetem
            // atmosfere ne pjesen tjeter te ekranit.
            float[] angles = { -55f, -38f, -22f, -5f, 12f, 28f };
            float[] alphas = { 0.025f, 0.040f, 0.055f, 0.045f, 0.030f, 0.020f };
            float[] widths = { 110f, 85f, 100f, 90f, 70f, 80f };

            for (int i = 0; i < angles.Length; i++)
            {
                var go = new GameObject("ray_" + i);
                go.transform.SetParent(parent, false);
                var rt = go.AddComponent<RectTransform>();

                // Qendra: prapa supeve te detektivit (box 0.42-1.0 → ekran 0.693)
                rt.anchorMin = rt.anchorMax = new Vector2(0.693f, 0.760f);
                rt.sizeDelta = new Vector2(widths[i], 2400f);
                rt.localEulerAngles = new Vector3(0, 0, angles[i]);

                var ri = go.AddComponent<RawImage>();
                ri.texture = rayTex;
                ri.color   = Theme.WithAlpha(Theme.Gold, alphas[i]);
                ri.raycastTarget = false;
            }
        }

        // ==============================================================
        //  SILUETA E DETEKTIVIT (hije e kthyer nga drita)
        // ==============================================================

        void BuildDetective(RectTransform parent)
        {
            // Kontejneri djathtas (58% e ekranit)
            var box = SolidRect(parent, "detective_area", Color.clear);
            box.anchorMin = new Vector2(0.42f, 0f);
            box.anchorMax = Vector2.one;
            box.offsetMin = box.offsetMax = Vector2.zero;

            // ── Figura e detektivit ──
            // Imazhi vjen nga Assets/Alibi/Resources/detektivi.png dhe ngarkohet me
            // emer (Resources.Load), jo me referencë në skenë — keshtu nuk ka nevoje
            // per .meta me GUID te perbashket dhe nuk prishet kur nderrohet makina.
            // Nese skedari mungon, kthehemi te silueta e gjeneruar ne kod, qe menyja
            // te mos mbetet bosh.
            var art = Resources.Load<Texture2D>("detektivi");

            var detGo = new GameObject("detective");
            detGo.transform.SetParent(box, false);
            var detR = detGo.AddComponent<RectTransform>();
            var detRI = detGo.AddComponent<RawImage>();
            detRI.raycastTarget = false;

            if (art != null)
            {
                detRI.texture = art;
                // Ruhet raporti i imazhit (810x1080) — pa shtrirje.
                // Raporti i vertete i burimit (864x1152 = 0.75). NUK e marrim nga
                // art.width/art.height: Unity e rimodelon jo-fuqi-dyshe ne 1024x1024
                // (katror) kur e importon, e kjo e bente figuren te trashe. Rrethi
                // 0.75 i fiksuar e shtrin teksturen katrore mbrapsht ne formen e drejte.
                const float srcAspect = 3f / 4f;
                float hRef = 1080f;
                float wRef = hRef * srcAspect;
                detR.anchorMin = detR.anchorMax = new Vector2(0.47f, 0.5f);
                detR.sizeDelta = new Vector2(wRef, hRef);
            }
            else
            {
                detRI.texture = DetectiveSilhouetteTex(512);
                detR.anchorMin = new Vector2(0.02f, 0f);
                detR.anchorMax = new Vector2(0.92f, 1f);
                detR.offsetMin = detR.offsetMax = Vector2.zero;
            }

            // ── Shkelqimi qe pulson, prapa supeve ──
            // (_lensGlow animohet ne Update; emri i mbetur nga lupa e vjeter.)
            var glowGo = new GameObject("rim_spark");
            glowGo.transform.SetParent(box, false);
            var glowR = glowGo.AddComponent<RectTransform>();
            glowR.anchorMin = glowR.anchorMax = new Vector2(0.470f, 0.790f);
            glowR.sizeDelta = new Vector2(300, 300);
            _lensGlow           = glowGo.AddComponent<RawImage>();
            _lensGlow.texture   = GlowTex(128);
            _lensGlow.color     = Theme.WithAlpha(Theme.Gold, 0.10f);
            _lensGlow.raycastTarget = false;
            glowGo.transform.SetAsFirstSibling();   // prapa figures
        }

        // ==============================================================
        //  PANELI MAJTAS — TITULLI + BUTONAT
        // ==============================================================

        // ==============================================================
        //  PALETA — marre nga drita qe bie mbi detektivin ne imazh
        // ==============================================================
        // Keto shtate ngjyra jane mesataret e pikselave te ndricuar te
        // detektivi.png, te ndara sipas ndricimit. Gjithe menyja del prej tyre,
        // qe teksti dhe butonat te jene nje gje e vetme me skenen.

        static readonly Color LightPeak   = Theme.Hex("#FEF5E2");   // shkelqim max
        static readonly Color LightBright = Theme.Hex("#F4DFB6");   // shkelqim
        static readonly Color LightMid    = Theme.Hex("#E4BD87");   // mes-lart
        static readonly Color LightWarm   = Theme.Hex("#CBA16D");   // mes
        static readonly Color LightDim    = Theme.Hex("#886D4E");   // mes-poshte
        static readonly Color ShadeWarm   = Theme.Hex("#5A4A39");   // hije e ngrohte
        static readonly Color ShadeDeep   = Theme.Hex("#362B1E");   // hije e thelle

        void BuildLeft(RectTransform parent)
        {
            var left = SolidRect(parent, "left", Color.clear);
            left.anchorMin = new Vector2(0f, 0f);
            left.anchorMax = new Vector2(0.42f, 1f);
            left.offsetMin = left.offsetMax = Vector2.zero;

            // ── Hije titulli (per thellesi) ──
            var shadowGo = new GameObject("title_shadow");
            shadowGo.transform.SetParent(left, false);
            var shadowR = shadowGo.AddComponent<RectTransform>();
            shadowR.anchorMin = new Vector2(0.12f, 0.68f);
            shadowR.anchorMax = new Vector2(0.98f, 0.98f);
            shadowR.offsetMin = new Vector2(5, -5);
            shadowR.offsetMax = new Vector2(5, -5);
            var shadowTxt        = shadowGo.AddComponent<Text>();
            shadowTxt.text       = "A L I B I";
            shadowTxt.font       = Theme.Serif;
            shadowTxt.fontSize   = 148;
            shadowTxt.color      = new Color(0, 0, 0, 0.50f);
            shadowTxt.alignment  = TextAnchor.LowerLeft;
            shadowTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            shadowTxt.verticalOverflow   = VerticalWrapMode.Overflow;
            shadowTxt.raycastTarget = false;

            // ── Shkelqim i bute ari prapa titullit ──
            var tGlowGo = new GameObject("title_glow");
            tGlowGo.transform.SetParent(left, false);
            var tGlowR = tGlowGo.AddComponent<RectTransform>();
            tGlowR.anchorMin = tGlowR.anchorMax = new Vector2(0.44f, 0.80f);
            // Me i gjere dhe me i zbehte se me pare: keshtu del si shkelqim, jo njolle.
            tGlowR.sizeDelta = new Vector2(1020, 540);
            var tGlowRI = tGlowGo.AddComponent<RawImage>();
            tGlowRI.texture = GlowTex(128);
            tGlowRI.color   = Theme.WithAlpha(LightMid, 0.085f);
            tGlowRI.raycastTarget = false;

            // ── ALIBI — titulli kryesor, me gradient ari ──
            var titleGo = new GameObject("title");
            titleGo.transform.SetParent(left, false);
            var titleR = titleGo.AddComponent<RectTransform>();
            titleR.anchorMin = new Vector2(0.12f, 0.68f);
            titleR.anchorMax = new Vector2(0.98f, 0.98f);
            titleR.offsetMin = titleR.offsetMax = Vector2.zero;

            var titleTxt        = titleGo.AddComponent<Text>();
            titleTxt.text       = "A L I B I";
            titleTxt.font       = Theme.Serif;
            titleTxt.fontSize   = 148;
            titleTxt.fontStyle  = FontStyle.Bold;
            // E bardhe: ngjyrat i jep UiGradient, e Text.color shumezohet mbi to.
            titleTxt.color      = Color.white;
            titleTxt.alignment  = TextAnchor.LowerLeft;
            titleTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            titleTxt.verticalOverflow   = VerticalWrapMode.Overflow;

            // Gradient nga tonet me te ndritshme te drites.
            var grad = titleGo.AddComponent<UiGradient>();
            grad.Stops = new Color32[] {
                LightPeak, LightBright, LightMid, LightBright
            };
            grad.Offsets = new float[] { 0f, 0.40f, 0.80f, 1f };

            // Vije nen titull, me diamante ne skaje
            var goldLine = LightMid;

            var line = SolidRect(left, "gold_line", goldLine);
            line.anchorMin = new Vector2(0.135f, 0.6605f);
            line.anchorMax = new Vector2(0.545f, 0.6645f);
            line.offsetMin = line.offsetMax = Vector2.zero;

            var dL = SolidRect(left, "dL", goldLine);
            dL.anchorMin = dL.anchorMax = new Vector2(0.135f, 0.6625f);
            dL.sizeDelta = new Vector2(9, 9);
            dL.localEulerAngles = new Vector3(0, 0, 45);

            var dR = SolidRect(left, "dR", goldLine);
            dR.anchorMin = dR.anchorMax = new Vector2(0.545f, 0.6625f);
            dR.sizeDelta = new Vector2(9, 9);
            dR.localEulerAngles = new Vector3(0, 0, 45);

            // ── BUTONAT (me te mdhaja, font me bold) ──
            string[] labels = {
                "Vazhdo",
                "Kartat e niveleve",
                "Rast i ri",
                "Si luhet",
                "Profili",
                "Dil"
            };

            float top = 0.63f;
            float h   = 0.078f;    // pak me e vogel per 6 butona
            float gap = 0.014f;

            for (int i = 0; i < labels.Length; i++)
            {
                float y = top - i * (h + gap);
                BuildButton(left, labels[i], y, h, i);
            }
            // Tutoriali i Kartes 1, hapi 1: lojtari i ri shtyp «Vazhdo».
            if (!FTUEController.TutorialDone && AlibiFlow.NextCard() == 1) FTUEController.StartMenu();
        }

        // ── Nje buton i vetem: sfond me gradient, kornize ari, qoshe te zbukuruara ──
        void BuildButton(RectTransform parent, string label, float yTop, float h, int idx)
        {
            EnsureButtonSprites();

            var go = new GameObject("btn_" + idx);
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.12f, yTop - h);
            rt.anchorMax = new Vector2(0.92f, yTop);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            // Nje teksture e vetme per gjendje — kornizen, sfondin dhe qoshet
            // i ka brenda, keshtu nuk duhen me dy Image te mbivendosura.
            var bg    = go.AddComponent<Image>();
            bg.sprite = _btnNormal;
            bg.type   = Image.Type.Simple;

            var labGo = new GameObject("lbl");
            labGo.transform.SetParent(rt, false);
            var labR = labGo.AddComponent<RectTransform>();
            labR.anchorMin = new Vector2(0.045f, 0f);
            labR.anchorMax = new Vector2(1f, 1f);
            labR.offsetMin = labR.offsetMax = Vector2.zero;

            var txt       = labGo.AddComponent<Text>();
            txt.text      = label;
            txt.font      = Theme.Serif;
            txt.fontSize  = 26;
            // Kontrast i larte mbi sfondin e ri: ~8:1 kundrejt mesit te gradientit.
            txt.color     = LightBright;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.raycastTarget = false;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition    = Selectable.Transition.SpriteSwap;
            var st = new SpriteState();
            st.highlightedSprite = _btnHover;
            st.pressedSprite     = _btnPressed;
            st.selectedSprite    = _btnNormal;
            st.disabledSprite    = _btnNormal;
            btn.spriteState = st;

            int i = idx;
            btn.onClick.AddListener(() => OnClick(i));
            if (idx == 0) FTUEController.Register("menu_continue", rt);
        }

        // ==============================================================
        //  TEKSTURAT E BUTONAVE
        // ==============================================================

        static Sprite _btnNormal, _btnHover, _btnPressed;

        // Butonat e menyse jane te njejte ne madhesi, prandaj tri tekstura mjaftojne
        // per te gjithe. Madhesia eshte ajo reale ne rezolucionin 1920x1080:
        // paneli majtas 0.42*1920, butoni 0.12-0.92 i tij, lartesia 0.078*1080.
        static void EnsureButtonSprites()
        {
            if (_btnNormal != null) return;

            const int W = 645, H = 84, R = 14;

            // Sfondi: hija e ngrohte → hija e thelle e drites.
            // Korniza: tonet e mesme. Hover-i ngjitet nje shkalle lart ne te dyja.
            _btnNormal = ButtonSprite(W, H, R,
                ShadeWarm, Theme.Hex("#231C14"),
                LightWarm, LightDim);

            _btnHover = ButtonSprite(W, H, R,
                Theme.Hex("#6E5A44"), Theme.Hex("#30261B"),
                LightBright, LightWarm);

            _btnPressed = ButtonSprite(W, H, R,
                Theme.Hex("#3F3327"), Theme.Hex("#18120D"),
                LightDim, ShadeWarm);
        }

        /// <summary>
        /// Drejtkendesh me qoshe te rrumbullakta: sfond me gradient vertikal,
        /// kornize ari me gradient diagonal dhe kater trekendesha ne qoshe.
        /// </summary>
        static Sprite ButtonSprite(int w, int h, int r,
                                   Color32 bgTop, Color32 bgBot,
                                   Color32 goldA, Color32 goldB)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px  = new Color32[w * h];

            float hw = w * 0.5f, hh = h * 0.5f;
            const float Border = 2.2f;
            const int   Orn    = 13;      // gjatesia e trekendeshit ne qoshe
            Color32 ornCol = LightWarm;

            for (int y = 0; y < h; y++)
            {
                float fy = y + 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f;

                    // distanca e drejtkendeshit me qoshe (negative = brenda)
                    float qx = Mathf.Abs(fx - hw) - (hw - r);
                    float qy = Mathf.Abs(fy - hh) - (hh - r);
                    float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                    float d  = Mathf.Sqrt(ox * ox + oy * oy)
                             + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;

                    float a = Mathf.Clamp01(0.5f - d);     // buze te buta
                    if (a <= 0.004f) continue;

                    Color32 c;
                    if (d > -Border)
                    {
                        float t = ((fx / w) + (1f - fy / h)) * 0.5f;   // 45 grade
                        c = Color32.Lerp(goldA, goldB, t);
                    }
                    else
                    {
                        c = Color32.Lerp(bgBot, bgTop, fy / h);
                    }

                    if (InOrnament(fx, fy, w, h, Orn))
                        c = Color32.Lerp(c, ornCol, 0.47f);

                    c.a = (byte)(a * 255f);
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode   = TextureWrapMode.Clamp;

            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f),
                                 100f, 0, SpriteMeshType.FullRect);
        }

        // Trekendeshat e vegjel ne te kater qoshet.
        static bool InOrnament(float x, float y, int w, int h, int s)
        {
            const float M = 3f;
            float l = x - M, rr = (w - M) - x;
            float b = y - M, t  = (h - M) - y;
            if (l >= 0 && b >= 0 && l + b < s) return true;
            if (rr >= 0 && b >= 0 && rr + b < s) return true;
            if (l >= 0 && t >= 0 && l + t < s) return true;
            if (rr >= 0 && t >= 0 && rr + t < s) return true;
            return false;
        }

        // ==============================================================
        //  GRIMCA ARI (floating golden particles)
        // ==============================================================

        void BuildParticles(RectTransform parent)
        {
            _pRTs    = new RectTransform[PCount];
            _pSpeeds = new float[PCount];
            _pDrifts = new float[PCount];

            var spr = CircleSprite();

            for (int i = 0; i < PCount; i++)
            {
                var go = new GameObject("p" + i);
                go.transform.SetParent(parent, false);
                var rt = go.AddComponent<RectTransform>();

                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.anchoredPosition = new Vector2(
                    Random.Range(60f, 1860f),
                    Random.Range(-50f, 1130f)
                );

                float sz = Random.Range(1.5f, 5f);
                rt.sizeDelta = new Vector2(sz, sz);

                var img = go.AddComponent<Image>();
                img.sprite = spr;
                img.color  = Theme.WithAlpha(Theme.Gold, Random.Range(0.08f, 0.35f));
                img.raycastTarget = false;

                _pRTs[i]    = rt;
                _pSpeeds[i] = Random.Range(5f, 22f);
                _pDrifts[i] = Random.Range(-2.5f, 2.5f);
            }
        }

        // ==============================================================
        //  LEVEL SELECT OVERLAY
        // ==============================================================

        void ShowLevelSelect()
        {
            if (_levelOverlay != null) return;

            _levelOverlay = new GameObject("LevelOverlay");
            _levelOverlay.transform.SetParent(_canvas.transform, false);

            var bgR = _levelOverlay.AddComponent<RectTransform>();
            Stretch(bgR);
            var bgImg     = _levelOverlay.AddComponent<Image>();
            bgImg.color   = new Color(0, 0, 0, 0.90f);

            var closeBg = _levelOverlay.AddComponent<Button>();
            closeBg.onClick.AddListener(CloseLevelSelect);

            // Titull
            var hdrGo = new GameObject("hdr");
            hdrGo.transform.SetParent(bgR, false);
            var hdrR = hdrGo.AddComponent<RectTransform>();
            hdrR.anchorMin = new Vector2(0.2f, 0.72f);
            hdrR.anchorMax = new Vector2(0.8f, 0.82f);
            hdrR.offsetMin = hdrR.offsetMax = Vector2.zero;
            var hdrTxt       = hdrGo.AddComponent<Text>();
            hdrTxt.text      = "Zgjidh Nivelin";
            hdrTxt.font      = Theme.Serif;
            hdrTxt.fontSize  = 46;
            hdrTxt.color     = Theme.Gold;
            hdrTxt.alignment = TextAnchor.MiddleCenter;

            // 5 karta ne rresht — pak me te vogla per te nxane te pesta
            float cardW   = 0.15f;
            float cardH   = 0.42f;
            float gap     = 0.025f;
            float totalW  = cardW * 5 + gap * 4;
            float startX  = 0.5f - totalW * 0.5f + cardW * 0.5f;

            string[] names = { "Karta 1", "Karta 2", "Karta 3", "Karta 4", "Karta 5" };

            for (int i = 0; i < 5; i++)
            {
                float cx = startX + i * (cardW + gap);
                BuildLevelCard(bgR, cx, 0.44f, cardW, cardH, names[i], i + 1);
            }

            // Buton mbyll (X)
            var xGo = new GameObject("close_btn");
            xGo.transform.SetParent(bgR, false);
            var xR = xGo.AddComponent<RectTransform>();
            xR.anchorMin = new Vector2(0.88f, 0.86f);
            xR.anchorMax = new Vector2(0.93f, 0.92f);
            xR.offsetMin = xR.offsetMax = Vector2.zero;

            var xBg      = xGo.AddComponent<Image>();
            xBg.sprite   = Theme.Rounded(8);
            xBg.type     = Image.Type.Sliced;
            xBg.color    = new Color(0.12f, 0.12f, 0.14f, 0.92f);

            var xTxt       = new GameObject("xtxt").AddComponent<Text>();
            xTxt.transform.SetParent(xR, false);
            var xTxtR = xTxt.GetComponent<RectTransform>();
            Stretch(xTxtR);
            xTxt.text      = "✕";
            xTxt.font      = Theme.Sans;
            xTxt.fontSize  = 30;
            xTxt.color     = Theme.Parchment;
            xTxt.alignment = TextAnchor.MiddleCenter;

            var xBtn = xGo.AddComponent<Button>();
            xBtn.onClick.AddListener(CloseLevelSelect);
        }

        void BuildLevelCard(RectTransform parent, float cx, float cy,
                            float w, float h, string title, int card)
        {
            // Kycja perdor logjiken qe eshte tashme ne AlibiFlow — mos shkruaj te re.
            bool unlocked = AlibiFlow.CardUnlocked(card);

            var go = new GameObject("card_" + card);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(cx - w * 0.5f, cy - h * 0.5f);
            rt.anchorMax = new Vector2(cx + w * 0.5f, cy + h * 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            // ── Korniza e arte (outline) ──
            var border       = go.AddComponent<Image>();
            border.sprite    = Theme.Rounded(20);
            border.type      = Image.Type.Sliced;
            border.color     = Theme.WithAlpha(Theme.Gold, unlocked ? 0.6f : 0.16f);

            // ── Sfond i erret brenda ──
            var inner = new GameObject("inner");
            inner.transform.SetParent(rt, false);
            var innerR = inner.AddComponent<RectTransform>();
            innerR.anchorMin = Vector2.zero;
            innerR.anchorMax = Vector2.one;
            innerR.offsetMin = new Vector2(2, 2);
            innerR.offsetMax = new Vector2(-2, -2);
            var innerBg       = inner.AddComponent<Image>();
            innerBg.sprite    = Theme.Rounded(20);
            innerBg.type      = Image.Type.Sliced;
            innerBg.color     = new Color(0.055f, 0.055f, 0.075f, 0.97f);
            innerBg.raycastTarget = false;

            // ── Ikone lupe (e vogel, dekorative) ──
            var iconGo = new GameObject("icon");
            iconGo.transform.SetParent(rt, false);
            var iconR = iconGo.AddComponent<RectTransform>();
            iconR.anchorMin = iconR.anchorMax = new Vector2(0.5f, 0.68f);
            iconR.sizeDelta = new Vector2(64, 64);
            var iconRI = iconGo.AddComponent<RawImage>();
            iconRI.texture = MagnifyingGlassTex(128);
            iconRI.color   = Theme.WithAlpha(Theme.Gold, unlocked ? 0.35f : 0.10f);
            iconRI.raycastTarget = false;

            // ── Numri i kartes (i madh, qendror) ──
            var numGo = new GameObject("num");
            numGo.transform.SetParent(rt, false);
            var numR = numGo.AddComponent<RectTransform>();
            numR.anchorMin = new Vector2(0.05f, 0.30f);
            numR.anchorMax = new Vector2(0.95f, 0.60f);
            numR.offsetMin = numR.offsetMax = Vector2.zero;
            var numTxt       = numGo.AddComponent<Text>();
            numTxt.text      = card.ToString();
            numTxt.font      = Theme.Serif;
            numTxt.fontSize  = 72;
            numTxt.color     = Theme.WithAlpha(Theme.Gold, unlocked ? 0.12f : 0.05f);
            numTxt.alignment = TextAnchor.MiddleCenter;
            numTxt.raycastTarget = false;

            // ── Titulli (i madh, font Serif) ──
            var tGo = new GameObject("title");
            tGo.transform.SetParent(rt, false);
            var tR = tGo.AddComponent<RectTransform>();
            tR.anchorMin = new Vector2(0.05f, 0.12f);
            tR.anchorMax = new Vector2(0.95f, 0.45f);
            tR.offsetMin = tR.offsetMax = Vector2.zero;
            var tTxt       = tGo.AddComponent<Text>();
            tTxt.text      = title;
            tTxt.font      = Theme.Serif;
            tTxt.fontSize  = 34;
            tTxt.color     = unlocked ? Theme.Parchment : Theme.Dim;
            tTxt.alignment = TextAnchor.MiddleCenter;

            if (unlocked)
            {
                // ── Vije dekorative poshte ──
                var cardLine = SolidRect(rt, "cline", Theme.WithAlpha(Theme.Gold, 0.3f));
                cardLine.anchorMin = new Vector2(0.2f, 0.08f);
                cardLine.anchorMax = new Vector2(0.8f, 0.09f);
                cardLine.offsetMin = cardLine.offsetMax = Vector2.zero;
            }
            else
            {
                // ── Shenja e kycjes + kushti per ta hapur ──
                var lkGo = new GameObject("locked");
                lkGo.transform.SetParent(rt, false);
                var lkR = lkGo.AddComponent<RectTransform>();
                lkR.anchorMin = new Vector2(0.05f, 0.02f);
                lkR.anchorMax = new Vector2(0.95f, 0.11f);
                lkR.offsetMin = lkR.offsetMax = Vector2.zero;
                var lkTxt       = lkGo.AddComponent<Text>();
                lkTxt.text      = "Mbaro Kartën " + (card - 1);
                lkTxt.font      = Theme.Mono;
                lkTxt.fontSize  = 13;
                lkTxt.color     = Theme.Dim;
                lkTxt.alignment = TextAnchor.MiddleCenter;
                lkTxt.raycastTarget = false;

                var kyGo = new GameObject("lockmark");
                kyGo.transform.SetParent(rt, false);
                var kyR = kyGo.AddComponent<RectTransform>();
                kyR.anchorMin = new Vector2(0.05f, 0.80f);
                kyR.anchorMax = new Vector2(0.95f, 0.92f);
                kyR.offsetMin = kyR.offsetMax = Vector2.zero;
                var kyTxt       = kyGo.AddComponent<Text>();
                kyTxt.text      = "E KYÇUR";
                kyTxt.font      = Theme.Mono;
                kyTxt.fontSize  = 14;
                kyTxt.color     = Theme.WithAlpha(Theme.Gold, 0.45f);
                kyTxt.alignment = TextAnchor.MiddleCenter;
                kyTxt.raycastTarget = false;
            }

            var btn  = go.AddComponent<Button>();
            var cols = btn.colors;
            cols.normalColor      = Color.white;
            cols.highlightedColor = new Color(0.85f, 0.78f, 0.55f, 0.18f);
            cols.pressedColor     = new Color(0.85f, 0.78f, 0.55f, 0.35f);
            cols.disabledColor    = Color.white;
            cols.fadeDuration     = 0.12f;
            btn.colors = cols;

            if (unlocked)
            {
                int c = card;
                btn.onClick.AddListener(() => StartCard(c));
            }
            else
            {
                // Klikimi nuk ben asgje — karta hapet vetem kur mbaron e meparshmja.
                btn.interactable = false;
            }

            // FTUE: regjistro karten e pare per spotlight
            if (card == 1) FTUEController.Register("menu_card1", rt);
        }

        // «Rast i ri»: rast i gjeneruar ne nivelin ku ka arritur lojtari. Nese gjeneruesi
        // nuk gjen dot rast te vlefshem, kthehemi te karta e radhes.
        void StartNewCase()
        {
            PlayerPrefs.SetInt("alibi_newcase", 1);
            int level = Mathf.Clamp(AlibiFlow.NextCard(), 1, 5);
            var spec = LevelCards.Spec(level);
            var type = spec.Types != null && spec.Types.Length > 0 ? spec.Types[0] : CaseType.Vrasja;
            var result = CaseGenerator.Generate(level, type, Random.Range(1, 999999));
            AlibiFlow.StartCase(result.Case ?? LevelCards.Card(level));
        }

        void CloseLevelSelect()
        {
            if (_levelOverlay != null)
            {
                Destroy(_levelOverlay);
                _levelOverlay = null;
            }
        }

        // Karta qe zgjodhi lojtari i kalohet GameManager-it permes AlibiFlow.PendingCase.
        // Me pare ruhej vetem ne PlayerPrefs ("alibi_card"), te cilin nuk e lexonte askush,
        // prandaj çdo kartë hapte Karten 1.
        void StartCard(int card)
        {
            FTUEController.NotifyAction("card1_clicked");
            PlayerPrefs.SetInt("alibi_card", card);
            PlayerPrefs.DeleteKey("alibi_newcase");

            // Sekuenca e historise para kesaj kartes luhet CDO HERE (jo vetem heren e pare).
            // Lojtari mund ta kaloje me butonin «Kalo ›» lart djathtas.
            var storyBeat = StoryData.BeatBefore(card);
            if (storyBeat != null)
            {
                AlibiFlow.PlayStory(storyBeat);
                return;
            }

            // Trego tutorialin per cdo karte >= 2 (cdo here, deri ne versionin final)
            // TODO: ri-aktivizo check-in "nuk eshte pare ende" kur versioni final
            if (card >= 2)
            {
                var tutGo = new GameObject("_CardTutorial");
                tutGo.transform.SetParent(_canvas.transform, false);
                var tut = tutGo.AddComponent<TutorialSystem>();
                tut.Show(_canvas.transform, card, () =>
                {
                    AlibiFlow.StartCase(LevelCards.Card(card));
                });
                return;
            }

            AlibiFlow.StartCase(LevelCards.Card(card));
        }

        // ==============================================================
        //  NAVIGIMI
        // ==============================================================

        void OnClick(int idx)
        {
            switch (idx)
            {
                case 0: FTUEController.NotifyAction("menu_continue"); StartCard(AlibiFlow.NextCard()); break;   // «Vazhdo»: karta e radhes
                case 1: ShowLevelSelect(); break;
                case 2: StartNewCase(); break;
                case 3: StartTutorial(); break;   // «Si luhet»: tutoriali interaktiv i Kartes 1
                case 4: ShowProfile(); break;
                case 5:
                    Application.Quit();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    break;
            }
        }

        // «Si luhet»: Karta 1 nga e para (buxhet i plote, pa pergjigje) ne modalitet tutoriali.
        void StartTutorial()
        {
            FTUEController.ReplayRequested = true;
            AlibiFlow.StartCase(LevelCards.Card(1));
        }

        void ShowIntro()
        {
            // "Si luhet" — hap tutorialin interaktiv (tutorial i plote, card=0)
            var tutGo = new GameObject("_Tutorial");
            tutGo.transform.SetParent(_canvas.transform, false);
            var tut = tutGo.AddComponent<TutorialSystem>();
            tut.Show(_canvas.transform, 0, () => { });
        }

        void ShowProfile()
        {
            var go = new GameObject("_ProgressPanel");
            go.transform.SetParent(_canvas.transform, false);
            var panel = go.AddComponent<ProgressPanel>();
            panel.Show(_canvas.transform, () => { });
        }

        // ==============================================================
        //  HELPERS — ndertim formash
        // ==============================================================

        RectTransform SolidRect(RectTransform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var r   = go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return r;
        }

        void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        // ==============================================================
        //  TEXTURE: SILUETA E DETEKTIVIT me rim-light 3D
        // ==============================================================

        /// <summary>
        /// Profili i detektivit si poligon (koordinata 0-1, y=0 poshte).
        /// Figura pa fytyre, e pare nga shpina, e kthyer nga drita: fedora,
        /// pallto e gjate, kembet ne ecje. Mbushet krejt e zeze — drita vjen
        /// nga prapa (shih ambient_glow + BuildLightRays), keshtu qe duket
        /// vetem hija. Kontur i gjurmuar, 106 pika.
        /// </summary>
        static Vector2[] DetectiveProfile()
        {
            return new Vector2[] {
                new Vector2(0.5397f, 0.9450f), new Vector2(0.5291f, 0.9450f), new Vector2(0.5000f, 0.9384f), new Vector2(0.4709f, 0.9371f),
                new Vector2(0.4642f, 0.9304f), new Vector2(0.4656f, 0.8814f), new Vector2(0.4338f, 0.8814f), new Vector2(0.4285f, 0.8788f),
                new Vector2(0.4285f, 0.8735f), new Vector2(0.4338f, 0.8682f), new Vector2(0.4642f, 0.8602f), new Vector2(0.4735f, 0.8390f),
                new Vector2(0.4735f, 0.8285f), new Vector2(0.4669f, 0.8192f), new Vector2(0.4497f, 0.8046f), new Vector2(0.3888f, 0.7794f),
                new Vector2(0.3782f, 0.7728f), new Vector2(0.3742f, 0.7636f), new Vector2(0.3742f, 0.7490f), new Vector2(0.3676f, 0.7357f),
                new Vector2(0.3689f, 0.7265f), new Vector2(0.3424f, 0.6377f), new Vector2(0.3397f, 0.6073f), new Vector2(0.3437f, 0.5967f),
                new Vector2(0.3702f, 0.5490f), new Vector2(0.3821f, 0.5331f), new Vector2(0.4007f, 0.5159f), new Vector2(0.4007f, 0.5040f),
                new Vector2(0.3954f, 0.4629f), new Vector2(0.3596f, 0.3371f), new Vector2(0.3411f, 0.2444f), new Vector2(0.4046f, 0.2431f),
                new Vector2(0.4205f, 0.2391f), new Vector2(0.4325f, 0.2391f), new Vector2(0.4404f, 0.2033f), new Vector2(0.4391f, 0.1835f),
                new Vector2(0.4444f, 0.1689f), new Vector2(0.4431f, 0.1490f), new Vector2(0.4378f, 0.1292f), new Vector2(0.4404f, 0.1159f),
                new Vector2(0.4391f, 0.1053f), new Vector2(0.4457f, 0.0974f), new Vector2(0.4457f, 0.0868f), new Vector2(0.4391f, 0.0841f),
                new Vector2(0.4364f, 0.0775f), new Vector2(0.4311f, 0.0762f), new Vector2(0.4020f, 0.0775f), new Vector2(0.3940f, 0.0749f),
                new Vector2(0.3927f, 0.0696f), new Vector2(0.3861f, 0.0643f), new Vector2(0.3861f, 0.0550f), new Vector2(0.5318f, 0.0550f),
                new Vector2(0.5318f, 0.0696f), new Vector2(0.5358f, 0.0881f), new Vector2(0.5569f, 0.1490f), new Vector2(0.5609f, 0.1954f),
                new Vector2(0.5649f, 0.2192f), new Vector2(0.5715f, 0.2404f), new Vector2(0.5808f, 0.2417f), new Vector2(0.5901f, 0.2391f),
                new Vector2(0.6086f, 0.2391f), new Vector2(0.6192f, 0.2431f), new Vector2(0.6205f, 0.2960f), new Vector2(0.6139f, 0.4311f),
                new Vector2(0.6139f, 0.4854f), new Vector2(0.6165f, 0.4947f), new Vector2(0.6232f, 0.5013f), new Vector2(0.6377f, 0.4987f),
                new Vector2(0.6444f, 0.5040f), new Vector2(0.6497f, 0.5146f), new Vector2(0.6550f, 0.5344f), new Vector2(0.6536f, 0.5583f),
                new Vector2(0.6603f, 0.6046f), new Vector2(0.6603f, 0.6245f), new Vector2(0.6497f, 0.6881f), new Vector2(0.6483f, 0.7172f),
                new Vector2(0.6417f, 0.7424f), new Vector2(0.6417f, 0.7569f), new Vector2(0.6364f, 0.7794f), new Vector2(0.6165f, 0.7900f),
                new Vector2(0.5940f, 0.7980f), new Vector2(0.5914f, 0.7927f), new Vector2(0.5834f, 0.7914f), new Vector2(0.5768f, 0.7861f),
                new Vector2(0.5715f, 0.7861f), new Vector2(0.5675f, 0.7900f), new Vector2(0.5569f, 0.7900f), new Vector2(0.5530f, 0.7967f),
                new Vector2(0.5464f, 0.7980f), new Vector2(0.5450f, 0.8086f), new Vector2(0.5411f, 0.8099f), new Vector2(0.5411f, 0.8165f),
                new Vector2(0.5384f, 0.8179f), new Vector2(0.5384f, 0.8443f), new Vector2(0.5490f, 0.8536f), new Vector2(0.5490f, 0.8602f),
                new Vector2(0.5530f, 0.8616f), new Vector2(0.5530f, 0.8695f), new Vector2(0.5795f, 0.8854f), new Vector2(0.5914f, 0.9000f),
                new Vector2(0.5914f, 0.9039f), new Vector2(0.5808f, 0.9039f), new Vector2(0.5596f, 0.8920f), new Vector2(0.5543f, 0.8920f),
                new Vector2(0.5517f, 0.8973f), new Vector2(0.5464f, 0.9344f),
            };
        }

        /// <summary>
        /// Gjeneron teksturen e siluetes: mbushje krejt e zeze, pa rim-light.
        /// Drita vjen nga prapa figures, prandaj duhet vetem hija.
        ///
        /// Mbushja behet me scanline (kryqezime per rresht), jo me nje test
        /// point-in-polygon per cdo piksel: me 106 brinje kjo e dyta do te ishte
        /// mbi 28 milione teste ne nisje. Keshtu jane ~217 mije.
        /// Cdo rresht merr 4 nen-rreshta per buze te buta.
        /// </summary>
        static Texture2D DetectiveSilhouetteTex(int size)
        {
            var tex  = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var poly = DetectiveProfile();
            int n    = poly.Length;
            var px   = new Color32[size * size];   // zero = transparente

            const int Sub = 4;                      // nen-rreshta per anti-alias
            float subW = 1f / Sub;
            var cov = new float[size];              // mbulimi i rreshtit aktual
            var xs  = new float[64];                // kryqezimet e nje nen-rreshti

            for (int row = 0; row < size; row++)
            {
                System.Array.Clear(cov, 0, size);

                for (int sub = 0; sub < Sub; sub++)
                {
                    float y = (row + (sub + 0.5f) * subW) / size;

                    int cnt = 0;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        float yi = poly[i].y, yj = poly[j].y;
                        if ((yi > y) == (yj > y)) continue;      // brinja nuk e pret
                        float t = (y - yi) / (yj - yi);
                        if (cnt < xs.Length) xs[cnt++] = poly[i].x + t * (poly[j].x - poly[i].x);
                    }
                    if (cnt < 2) continue;

                    System.Array.Sort(xs, 0, cnt);
                    for (int k = 0; k + 1 < cnt; k += 2)
                        AddSpan(cov, size, xs[k], xs[k + 1], subW);
                }

                int baseIdx = row * size;
                for (int x = 0; x < size; x++)
                {
                    float a = cov[x];
                    if (a <= 0.004f) continue;
                    if (a > 1f) a = 1f;
                    // Hije: praktikisht e zeze, me nje gjurme blu qe te mos duket vrime.
                    px[baseIdx + x] = new Color32(2, 2, 6, (byte)(a * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        /// <summary>Shton mbulimin e nje segmenti [x0,x1] (0-1) ne rreshtin cov.</summary>
        static void AddSpan(float[] cov, int size, float x0, float x1, float w)
        {
            if (x1 <= x0) return;
            float fx0 = x0 * size, fx1 = x1 * size;
            if (fx1 <= 0f || fx0 >= size) return;
            if (fx0 < 0f) fx0 = 0f;
            if (fx1 > size) fx1 = size;

            int i0 = (int)fx0, i1 = (int)fx1;
            if (i0 >= size) i0 = size - 1;
            if (i1 >= size) i1 = size - 1;

            if (i0 == i1) { cov[i0] += (fx1 - fx0) * w; return; }
            cov[i0] += (i0 + 1 - fx0) * w;
            for (int i = i0 + 1; i < i1; i++) cov[i] += w;
            cov[i1] += (fx1 - i1) * w;
        }

        // ==============================================================
        //  TEXTURE: LUPA SDF
        // ==============================================================

        static Texture2D MagnifyingGlassTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float s = size;

            float cx = s * 0.52f, cy = s * 0.58f;
            float outerR   = s * 0.30f;
            float ringW    = s * 0.030f;
            float innerR   = outerR - ringW;

            float hAngle = -2.35f;
            float cosA = Mathf.Cos(hAngle), sinA = Mathf.Sin(hAngle);
            float hx1 = cx + cosA * outerR;
            float hy1 = cy + sinA * outerR;
            float hLen = s * 0.30f;
            float hx2 = hx1 + cosA * hLen;
            float hy2 = hy1 + sinA * hLen;
            float hHalfW = s * 0.025f;

            float gripR = s * 0.036f;

            float goldR = 0.824f, goldG = 0.678f, goldB = 0.384f;

            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = px + 0.5f, y = py + 0.5f;
                    float dx = x - cx, dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    float alpha = 0f;
                    float bright = 1f;

                    // Unaza
                    float ringMid = outerR - ringW * 0.5f;
                    float ringDist = Mathf.Abs(dist - ringMid) - ringW * 0.5f;
                    float ringA = Mathf.Clamp01(1.5f - ringDist);

                    if (ringA > 0.01f)
                    {
                        float ang = Mathf.Atan2(dy, dx);
                        float hl  = Mathf.Clamp01(Mathf.Cos(ang - 0.5f));
                        bright = 1f + hl * 0.35f;
                    }

                    // Lente
                    float lensBorder = innerR - dist;
                    float lensA = Mathf.Clamp01(lensBorder * 0.8f);
                    float lensGrad = 1f - Mathf.Clamp01(dist / innerR);
                    lensA *= lensGrad * 0.12f;

                    // Dora
                    float handleA = 0f;
                    {
                        float ldx = hx2 - hx1, ldy = hy2 - hy1;
                        float len2 = ldx * ldx + ldy * ldy;
                        float t = 0f;
                        if (len2 > 0.001f)
                            t = Mathf.Clamp01(((x - hx1) * ldx + (y - hy1) * ldy) / len2);
                        float projX = hx1 + t * ldx;
                        float projY = hy1 + t * ldy;
                        float hDist = Mathf.Sqrt(
                            (x - projX) * (x - projX) + (y - projY) * (y - projY));
                        float w = Mathf.Lerp(hHalfW * 0.75f, hHalfW * 1.1f, t);
                        handleA = Mathf.Clamp01(w - hDist + 1f);
                    }

                    // Grip
                    float gDist = Mathf.Sqrt(
                        (x - hx2) * (x - hx2) + (y - hy2) * (y - hy2));
                    float gripA = Mathf.Clamp01(gripR - gDist + 1f);

                    float solidA = Mathf.Max(ringA, Mathf.Max(handleA, gripA));
                    alpha = Mathf.Max(solidA, lensA);

                    float cr = Mathf.Min(1f, goldR * bright);
                    float cg = Mathf.Min(1f, goldG * bright);
                    float cb = Mathf.Min(1f, goldB * bright);

                    pixels[py * size + px] = new Color(cr, cg, cb, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        // ==============================================================
        //  TEXTURE: GLOW, RAYS, CIRCLE
        // ==============================================================

        static Texture2D LensGlowTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px  = new Color32[size * size];
            float s = size;

            float cx = s * 0.52f, cy = s * 0.58f;
            float innerR = s * 0.30f - s * 0.030f;

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float d  = Mathf.Sqrt(dx * dx + dy * dy);
                    float n  = d / innerR;
                    float a = Mathf.Clamp01(1f - n);
                    a = a * a * a;
                    byte ab = (byte)(a * 255);
                    px[y * size + x] = new Color32(255, 255, 255, ab);
                }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        static Texture2D RayGradientTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = (float)x / (w - 1);
                    float a  = 1f - Mathf.Abs(fx * 2f - 1f);
                    a = a * a * a;
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply(false, true);
            tex.wrapMode   = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        static Sprite CircleSprite()
        {
            if (_circleSpr != null) return _circleSpr;

            int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            float r = s * 0.5f;
            var px  = new Color32[s * s];

            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x - r + 0.5f;
                    float dy = y - r + 0.5f;
                    float d  = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a   = (byte)(Mathf.Clamp01(r - d) * 255);
                    px[y * s + x] = new Color32(255, 255, 255, a);
                }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            _circleSpr = Sprite.Create(tex,
                new Rect(0, 0, s, s), Vector2.one * 0.5f);
            return _circleSpr;
        }

        /// <summary>Gradient radial per ambient glow.</summary>
        static Texture2D GlowTex(int s)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            float r = s * 0.5f;
            var px  = new Color32[s * s];

            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - r + 0.5f) / r;
                    float dy = (y - r + 0.5f) / r;
                    float d  = Mathf.Sqrt(dx * dx + dy * dy);
                    float a  = Mathf.Clamp01(1f - d * d);
                    byte ab  = (byte)(a * 255);
                    px[y * s + x] = new Color32(255, 255, 255, ab);
                }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }
    }
}
