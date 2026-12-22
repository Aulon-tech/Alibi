// FTUEController.UI.cs — pamja e tutorialit: errësimi me prerje, korniza e arte, shigjeta,
// shenimi me tastet, rreshti ✓, dridhja dhe konfirmimi «Kalo tutorialin».
// Ngjyrat merren nga Theme (gjithmone me «#»; pa te Theme.Hex kthen magenta).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    public partial class FTUEController
    {
        static readonly Color Good = new Color(0.50f, 0.86f, 0.55f);
        static readonly Color Bad = new Color(0.94f, 0.55f, 0.50f);

        Canvas overlayCanvas;
        RectTransform canvasRect;
        readonly Image[] dimPanels = new Image[4];
        RectTransform frameRect;
        Image frameOuter, frameInner;
        RectTransform arrowRect;
        TutorialBeacon beacon;

        RectTransform noteRect;
        CanvasGroup noteGroup;
        Text lblCounter, lblHeader, lblBody, lblDone;
        RectTransform keysRow, buttonRow, confirmRow;
        UIButton btnNext;
        UIButton btnSkip;
        LayoutElement noteWidth;

        Rect shownRect;
        bool hasShown;
        float flash;
        float pulseT;
        float shakeT;
        float doneHideAt;
        float noteFade = 1f, noteFadeTarget = 1f;
        float noteSlide;
        readonly List<RectTransform> lastTargets = new List<RectTransform>();

        // ═══════════════════════════════════════════════════════════
        //  NDERTIMI
        // ═══════════════════════════════════════════════════════════

        void BuildUI()
        {
            var cgo = new GameObject("FTUE_Overlay");
            overlayCanvas = cgo.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 200;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRect = cgo.GetComponent<RectTransform>();

            // 4 panele te erreta rreth prerjes: bllokojne klikimet jashte objektivit
            for (int i = 0; i < 4; i++)
            {
                var rt = UI.Rect(canvasRect, "Dim" + i);
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
                var img = rt.gameObject.AddComponent<Image>();
                img.color = new Color(0, 0, 0, 0.70f);
                img.raycastTarget = true;
                dimPanels[i] = img;
            }

            // Korniza e arte, 3 px (dy vija te rrumbullakosura)
            frameRect = UI.Rect(canvasRect, "Frame");
            frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = Vector2.zero;
            frameOuter = FrameLine(frameRect, "Outer", 0);
            frameInner = FrameLine(frameRect, "Inner", 1.5f);

            arrowRect = BuildArrow(canvasRect);
            BuildNote(canvasRect);

            beacon = new GameObject("TutorialBeacon").AddComponent<TutorialBeacon>();
        }

        static Image FrameLine(RectTransform parent, string name, float inset)
        {
            var rt = UI.Rect(parent, name);
            UI.Stretch(rt, inset, inset, inset, inset);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Theme.OutlineSprite(8);
            img.type = Image.Type.Sliced;
            img.color = Theme.Gold;
            img.raycastTarget = false;
            return img;
        }

        // Shigjete (chevron) prej dy vijash, qe tregon poshte drejt objektivit.
        static RectTransform BuildArrow(RectTransform parent)
        {
            var root = UI.Rect(parent, "Arrow");
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(40, 28);
            for (int i = 0; i < 2; i++)
            {
                var bar = UI.Rect(root, i == 0 ? "BarL" : "BarR");
                bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f);
                bar.pivot = new Vector2(0.5f, 0.5f);
                bar.sizeDelta = new Vector2(26, 7);
                bar.anchoredPosition = new Vector2(i == 0 ? -8 : 8, 0);
                bar.localRotation = Quaternion.Euler(0, 0, i == 0 ? -40f : 40f);
                var img = bar.gameObject.AddComponent<Image>();
                img.sprite = Theme.Rounded(8);
                img.type = Image.Type.Sliced;
                img.color = Theme.Gold;
                img.raycastTarget = false;
            }
            return root;
        }

        void BuildNote(RectTransform parent)
        {
            noteRect = UI.Rect(parent, "Note");
            noteRect.anchorMin = noteRect.anchorMax = new Vector2(0.5f, 0.5f);
            noteRect.pivot = new Vector2(0.5f, 0.5f);
            noteGroup = noteRect.gameObject.AddComponent<CanvasGroup>();

            var bg = noteRect.gameObject.AddComponent<Image>();
            bg.sprite = Theme.Rounded(8);
            bg.type = Image.Type.Sliced;
            bg.color = Theme.Panel;
            bg.raycastTarget = true;
            var border = UI.Border(noteRect, Theme.Gold, 8);
            border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var vl = noteRect.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(20, 20, 14, 16);
            vl.spacing = 8;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            var fit = noteRect.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            noteWidth = noteRect.gameObject.AddComponent<LayoutElement>();

            // Rreshti i siperm: vetem numri i hapit. Kalimi i tutorialit eshte
            // buton i vertete poshte, prane «Vazhdo», qe lojtari ta shohe.
            var top = Row(noteRect, "TopRow", 8);
            lblCounter = Lbl(top, Theme.Mono, 12, Theme.Muted, TextAnchor.MiddleLeft);
            lblCounter.GetComponent<LayoutElement>().flexibleWidth = 1;

            lblHeader = Lbl(noteRect, Theme.SansBold, 20, Theme.GoldText, TextAnchor.UpperLeft);
            lblBody = Lbl(noteRect, Theme.Sans, 16, Theme.Text, TextAnchor.UpperLeft);
            keysRow = Row(noteRect, "Keys", 6);
            lblDone = Lbl(noteRect, Theme.SansSemi, 15, Good, TextAnchor.UpperLeft);

            buttonRow = Row(noteRect, "Buttons", 8);
            btnNext = UI.Button(buttonRow, "Vazhdo ›", BtnStyle.Primary, OnNextClicked, 15, 8);
            var le = btnNext.Rect.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 38;
            le.preferredWidth = 150;

            // Kalimi i tutorialit: buton i dukshem, jo tekst i vogel ne qoshe.
            // Hap te njejtin konfirmim («Po, kalo» / «Jo») si me pare.
            btnSkip = UI.Button(buttonRow, "Kalo të gjitha hapat", BtnStyle.Ghost, AskSkip, 14, 8);
            var lesk = btnSkip.Rect.gameObject.AddComponent<LayoutElement>();
            lesk.preferredHeight = 38;
            lesk.preferredWidth = 190;

            var spacer = UI.Rect(buttonRow, "Spacer");
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            // Konfirmimi per kalimin e tutorialit
            confirmRow = UI.Rect(noteRect, "Confirm");
            var cvl = confirmRow.gameObject.AddComponent<VerticalLayoutGroup>();
            cvl.spacing = 8;
            cvl.childForceExpandWidth = true;
            cvl.childForceExpandHeight = false;
            cvl.childControlWidth = true;
            cvl.childControlHeight = true;
            var q = Lbl(confirmRow, Theme.SansSemi, 15, Theme.Text, TextAnchor.UpperLeft);
            q.text = "Kalon të gjitha hapat dhe luan vetë Kartën 1. Mund ta rinisësh nga Si luhet.";
            var crow = Row(confirmRow, "ConfirmButtons", 8);
            var yes = UI.Button(crow, "Po, kalo", BtnStyle.Danger, Skip, 14, 8);
            var yle = yes.Rect.gameObject.AddComponent<LayoutElement>();
            yle.preferredHeight = 36; yle.preferredWidth = 120;
            var no = UI.Button(crow, "Jo", BtnStyle.Ghost, () => confirmRow.gameObject.SetActive(false), 14, 8);
            var nle = no.Rect.gameObject.AddComponent<LayoutElement>();
            nle.preferredHeight = 36; nle.preferredWidth = 80;
            confirmRow.gameObject.SetActive(false);
        }

        static RectTransform Row(RectTransform parent, string name, float spacing)
        {
            var rt = UI.Rect(parent, name);
            var hl = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childAlignment = TextAnchor.MiddleLeft;
            return rt;
        }

        static Text Lbl(RectTransform parent, Font font, int size, Color color, TextAnchor anchor)
        {
            var t = UI.Label(parent, "", font, size, color, anchor);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            return t;
        }

        void Keycaps(string[] keys)
        {
            UI.Clear(keysRow);
            keysRow.gameObject.SetActive(keys != null && keys.Length > 0);
            if (keys == null) return;
            foreach (var k in keys)
            {
                var cap = UI.Rect(keysRow, "Key_" + k);
                var img = cap.gameObject.AddComponent<Image>();
                img.sprite = Theme.Rounded(8);
                img.type = Image.Type.Sliced;
                img.color = Theme.Panel3;
                var b = UI.Border(cap, Theme.WithAlpha(Theme.Gold, 0.8f), 8);
                b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var t = UI.Label(cap, k, Theme.Mono, 15, Theme.GoldText, TextAnchor.MiddleCenter);
                UI.Stretch(t.rectTransform, 0, 0, 0, 0);
                t.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var le = cap.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = Mathf.Max(34, UI.TextWidth(k, Theme.Mono, 15) + 20);
                le.preferredHeight = 32;
            }
        }

        // ═══════════════════════════════════════════════════════════
        //  SHENIMI
        // ═══════════════════════════════════════════════════════════

        void ShowNote(Step s)
        {
            noteWidth.preferredWidth = s.NoDim ? 360 : 420;
            lblCounter.text = (idx + 1) + " / " + steps.Length;
            lblHeader.text = s.Title;
            lblBody.text = s.Body;
            Keycaps(s.Keys);
            lblDone.gameObject.SetActive(false);
            confirmRow.gameObject.SetActive(false);
            bool info = s.Gate == Gate.Info;
            buttonRow.gameObject.SetActive(info);
            if (info)
            {
                btnNext.Label.text = s.Finish ?? "Vazhdo ›";
                btnNext.SetInteractable(false);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(noteRect);
            FadeNote(true);
        }

        void ShowDone(string text, Color color)
        {
            lblDone.text = (color == Good ? "✓ " : "") + text;
            lblDone.color = color;
            lblDone.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(noteRect);
        }

        void Shake(string message)
        {
            shakeT = 0.35f;
            if (state != State.Waiting) return;
            ShowDone(message, Bad);
            doneHideAt = Time.unscaledTime + 2.2f;
        }

        void AskSkip()
        {
            confirmRow.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(noteRect);
        }

        void FadeNote(bool show)
        {
            noteFadeTarget = show ? 1f : 0f;
            if (show)
            {
                noteFade = 0f;
                noteSlide = 12f;
            }
        }

        void UpdateNoteMotion(float dt)
        {
            noteFade = Mathf.MoveTowards(noteFade, noteFadeTarget, dt / 0.25f);
            noteSlide = Mathf.MoveTowards(noteSlide, 0f, dt * 12f / 0.25f);
            noteGroup.alpha = noteFade;
            if (doneHideAt > 0 && Time.unscaledTime > doneHideAt && state == State.Waiting)
            {
                doneHideAt = 0;
                lblDone.gameObject.SetActive(false);
            }
        }

        // ═══════════════════════════════════════════════════════════
        //  PRERJA, KORNIZA, SHIGJETA
        // ═══════════════════════════════════════════════════════════

        void UpdateHighlight(Step s, float dt)
        {
            Rect desired;
            bool has = TargetRect(s, out desired);
            bool dim = !s.NoDim;

            if (has)
            {
                if (!hasShown) { shownRect = desired; hasShown = true; }
                // rreshqitje e bute nga objektivi i vjeter te i riu (~0.3 s)
                float k = 1f - Mathf.Exp(-dt * 11f);
                shownRect = new Rect(
                    Mathf.Lerp(shownRect.x, desired.x, k), Mathf.Lerp(shownRect.y, desired.y, k),
                    Mathf.Lerp(shownRect.width, desired.width, k), Mathf.Lerp(shownRect.height, desired.height, k));
            }

            for (int i = 0; i < 4; i++) dimPanels[i].gameObject.SetActive(dim);
            if (dim)
            {
                if (has) ApplyCutout(shownRect, 14f);
                else ApplyFullDim();
            }
            frameRect.gameObject.SetActive(has);
            arrowRect.gameObject.SetActive(has);

            // pulsim 0.6–1.0 çdo 1.2 s; pas suksesit nje ndezje e forte
            pulseT += dt;
            flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);
            float a = 0.8f + 0.2f * Mathf.Sin(pulseT * Mathf.PI * 2f / 1.2f);
            var c = Color.Lerp(Theme.Gold, Theme.GoldText, flash);
            c.a = Mathf.Clamp01(a + flash);
            frameOuter.color = c;
            frameInner.color = c;

            if (has) PlaceArrow(shownRect);
            PlaceNote(has ? shownRect : default(Rect), has, s.NoDim);
        }

        // Bashkimi i objektivave ne koordinata ekrani, i prere nga dritarja e lëvizjes (scroll).
        bool TargetRect(Step s, out Rect r)
        {
            r = default(Rect);
            if (s.Targets == null) return false;
            bool any = false;
            int i = 0;
            foreach (var key in s.Targets)
            {
                var rt = Target(key);
                if (rt == null) continue;
                if (i >= lastTargets.Count || lastTargets[i] != rt)
                {
                    // objektiv i ri (ose paneli u rindertua): sigurohu qe duket
                    EnsureVisible(rt);
                    if (i >= lastTargets.Count) lastTargets.Add(rt); else lastTargets[i] = rt;
                }
                i++;
                var sr = Clip(rt, ScreenRect(rt));
                if (sr.width < 1 || sr.height < 1) continue;
                r = any ? Union(r, sr) : sr;
                any = true;
            }
            return any;
        }

        static Rect Clip(RectTransform rt, Rect r)
        {
            var scroll = rt.GetComponentInParent<ScrollRect>();
            if (scroll == null) return r;
            var vp = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            var v = ScreenRect(vp);
            float x0 = Mathf.Max(r.xMin, v.xMin), y0 = Mathf.Max(r.yMin, v.yMin);
            float x1 = Mathf.Min(r.xMax, v.xMax), y1 = Mathf.Min(r.yMax, v.yMax);
            return new Rect(x0, y0, Mathf.Max(0, x1 - x0), Mathf.Max(0, y1 - y0));
        }

        // Lëviz panelin (scroll) qe objektivi te jete i dukshem.
        static void EnsureVisible(RectTransform rt)
        {
            var scroll = rt.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null) return;
            Canvas.ForceUpdateCanvases();
            var vp = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            var v = ScreenRect(vp);
            var t = ScreenRect(rt);
            float scale = Mathf.Max(0.0001f, vp.lossyScale.y);
            float move = 0;
            if (t.height > v.height || t.yMax > v.yMax) move = -(t.yMax - v.yMax + 24f) / scale;
            else if (t.yMin < v.yMin) move = (v.yMin - t.yMin + 24f) / scale;
            if (Mathf.Abs(move) < 0.5f) return;
            var p = scroll.content.anchoredPosition;
            float maxY = Mathf.Max(0, scroll.content.rect.height - vp.rect.height);
            p.y = Mathf.Clamp(p.y + move, 0, maxY);
            scroll.content.anchoredPosition = p;
            scroll.StopMovement();
        }

        void ApplyCutout(Rect screenRect, float pad)
        {
            float cw = canvasRect.rect.width, ch = canvasRect.rect.height;
            Vector2 lo, hi;
            ToLocal(canvasRect, screenRect.xMin - pad, screenRect.yMin - pad, out lo);
            ToLocal(canvasRect, screenRect.xMax + pad, screenRect.yMax + pad, out hi);
            float ox = cw * 0.5f, oy = ch * 0.5f;
            float L = Mathf.Max(0, lo.x + ox), R = Mathf.Min(cw, hi.x + ox);
            float B = Mathf.Max(0, lo.y + oy), T = Mathf.Min(ch, hi.y + oy);
            SetDim(0, 0, T, cw, ch - T);
            SetDim(1, 0, 0, cw, B);
            SetDim(2, 0, B, L, T - B);
            SetDim(3, R, B, cw - R, T - B);
        }

        void ApplyFullDim()
        {
            SetDim(0, 0, 0, canvasRect.rect.width, canvasRect.rect.height);
            SetDim(1, 0, 0, 0, 0);
            SetDim(2, 0, 0, 0, 0);
            SetDim(3, 0, 0, 0, 0);
        }

        void SetDim(int i, float x, float y, float w, float h)
        {
            var rt = dimPanels[i].rectTransform;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(Mathf.Max(0, w), Mathf.Max(0, h));
        }

        void PlaceArrow(Rect screen)
        {
            float cw = canvasRect.rect.width, ch = canvasRect.rect.height;
            Vector2 lo, hi;
            ToLocal(canvasRect, screen.xMin - 14, screen.yMin - 14, out lo);
            ToLocal(canvasRect, screen.xMax + 14, screen.yMax + 14, out hi);
            float ox = cw * 0.5f, oy = ch * 0.5f;
            float L = lo.x + ox, R = hi.x + ox, B = lo.y + oy, T = hi.y + oy;
            frameRect.anchoredPosition = new Vector2(L, B);
            frameRect.sizeDelta = new Vector2(R - L, T - B);

            float bob = 8f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 0.8f));
            bool above = T + 50 < ch;
            arrowRect.anchoredPosition = above ? new Vector2((L + R) * 0.5f, T + 26 + bob) : new Vector2((L + R) * 0.5f, B - 26 - bob);
            arrowRect.localRotation = Quaternion.Euler(0, 0, above ? 0f : 180f);
        }

        void PlaceNote(Rect target, bool has, bool bottom)
        {
            float cw = canvasRect.rect.width, ch = canvasRect.rect.height;
            float tw = noteRect.rect.width, th = noteRect.rect.height;
            float halfW = cw * 0.5f, halfH = ch * 0.5f;
            Vector2 pos;
            float shake = shakeT > 0 ? Mathf.Sin(shakeT * 60f) * 8f * (shakeT / 0.35f) : 0f;
            shakeT = Mathf.Max(0, shakeT - Time.unscaledDeltaTime);

            if (bottom || !has)
            {
                // hap 3D ose pa objektiv: poshte ne mes (3D) ose ne qender
                noteRect.pivot = new Vector2(0.5f, bottom ? 0f : 0.5f);
                pos = bottom ? new Vector2(0, -halfH + 150) : Vector2.zero;
                noteRect.anchoredPosition = pos + new Vector2(shake, -noteSlide);
                return;
            }

            Vector2 tMin, tMax;
            ToLocal(canvasRect, target.xMin - 14, target.yMin - 14, out tMin);
            ToLocal(canvasRect, target.xMax + 14, target.yMax + 14, out tMax);
            float gap = 24;
            float cy = (tMin.y + tMax.y) * 0.5f, cx = (tMin.x + tMax.x) * 0.5f;
            if (halfW - tMax.x >= tw + gap) { noteRect.pivot = new Vector2(0, 0.5f); pos = new Vector2(tMax.x + gap, cy); }
            else if (tMin.x + halfW >= tw + gap) { noteRect.pivot = new Vector2(1, 0.5f); pos = new Vector2(tMin.x - gap, cy); }
            else if (tMin.y + halfH >= th + gap) { noteRect.pivot = new Vector2(0.5f, 1); pos = new Vector2(cx, tMin.y - gap); }
            else { noteRect.pivot = new Vector2(0.5f, 0); pos = new Vector2(cx, tMax.y + gap); }
            float px = noteRect.pivot.x, py = noteRect.pivot.y;
            pos.x = Mathf.Clamp(pos.x, -halfW + tw * px + 10, halfW - tw * (1 - px) - 10);
            pos.y = Mathf.Clamp(pos.y, -halfH + th * py + 10, halfH - th * (1 - py) - 10);
            noteRect.anchoredPosition = pos + new Vector2(shake, -noteSlide);
        }

        // ═══════════════════════════════════════════════════════════
        //  NDIHMES
        // ═══════════════════════════════════════════════════════════

        static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float xMin = Mathf.Min(c[0].x, c[1].x, c[2].x, c[3].x);
            float xMax = Mathf.Max(c[0].x, c[1].x, c[2].x, c[3].x);
            float yMin = Mathf.Min(c[0].y, c[1].y, c[2].y, c[3].y);
            float yMax = Mathf.Max(c[0].y, c[1].y, c[2].y, c[3].y);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        static Rect Union(Rect a, Rect b)
        {
            float x0 = Mathf.Min(a.xMin, b.xMin), y0 = Mathf.Min(a.yMin, b.yMin);
            float x1 = Mathf.Max(a.xMax, b.xMax), y1 = Mathf.Max(a.yMax, b.yMax);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        static void ToLocal(RectTransform canvas, float sx, float sy, out Vector2 local)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, new Vector2(sx, sy), null, out local);
        }
    }
}
