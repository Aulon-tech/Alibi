using System.Collections.Generic;
using Alibi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Alibi.Unity
{
    public sealed class GameManager : MonoBehaviour
    {
        const float BarH = 52f;
        const float ProximityRange = 5f;
        const float ProximityInterval = 0.15f;

        public GameSession Session { get; private set; }
        public Question Draft = new Question();
        public AskOutcome LastOutcome;
        public int AccPerson = -1, AccRoom = -1, AccTime = -1;
        public int TutorialIndex;

        CaseDefinition caseDef;
        CameraRig rig;
        VillaView villa;
        GameAudio sound;
        // ScreenLabels labels;  // REMOVED — floating neon letters disabled
        PropagationAnimator animator;
        Canvas canvas;

        // --- immersive UI ---
        RectTransform overlayRoot, villaFrame, roomCardHost, hudHost, barHost, cameraControlsHost;
        RectTransform deductionPanel;       // toggled with Tab
        RectTransform rightOverlayRoot;     // suspect interaction panel (right side)
        RectTransform rightContent, tabsRow;
        ScrollRect rightScroll;
        RectTransform promptHost;           // bottom-center "Press E" prompt

        DeductionBoardView board;
        TimelineController timeline;
        InterrogationPanel interrogation;
        GamePanels panels;
        ProgressiveRules progressiveRules;

        int currentTime;
        int selectedRoom = -1;
        int tab;
        bool tutorialVisible;
        bool runTutorial;          // tutoriali interaktiv i Kartes 1 (FTUEController)
        int overlayKind;           // 1 = permbledhja, 2 = akuza, 3 = rregullat, 4 = fundi, 5 = dosja e rastit
        int lastRemaining = -1;    // per ndezjen e kuqe te vijave te buxhetit
        string lastRoomId;

        // --- immersive state ---
        bool showDeduction;
        bool showRight;
        int nearSuspect = -1;
        float proximityTimer;
        Transform playerBody;
        ResidentFigure[] residentCache; // mbushet nje here per vile, jo cdo frame

        // --- minimap ---
        RectTransform minimapHost;
        RectTransform minimapDot;

        // --- ceiling hiding for top-down view ---
        List<GameObject> ceilingObjects;

        public Transform CanvasTransform { get { return canvas != null ? canvas.transform : null; } }

        // --- Karta 5: forensika ---
        ForensicSystem forensics;
        ObjectInteraction objectsUi;
        LabController lab;
        public CameraRig Rig { get { return rig; } }
        public LabController Lab { get { return lab; } }
        public bool VisionOn { get { return forensics != null && forensics.VisionOn; } }

        void Start()
        {
            caseDef = AlibiFlow.PendingCase ?? LevelCards.Card(AlibiFlow.NextCard());
            AlibiFlow.PendingCase = null;
            if (caseDef.PathRooms == null) caseDef.Prepare();
            runTutorial = FTUEController.ShouldRunCard1(caseDef);
            tutorialVisible = !runTutorial && caseDef.Tutorial.Count > 0 && AlibiFlow.TutorialEnabled;
            BuildWorld();
            BuildUI();
            StartSession(false);
            ShowBrief();
        }

        void Update()
        {
            if (progressiveRules != null) progressiveRules.Update();
            HandleInput();
            proximityTimer -= Time.deltaTime;
            if (proximityTimer <= 0f)
            {
                proximityTimer = ProximityInterval;
                UpdateProximity();
            }
            UpdateMinimap();
        }

        // ==================== WORLD ====================
        void BuildWorld()
        {
            villa = MapBuilder.Build(transform, caseDef);
            residentCache = null;
            if (caseDef.HasForensics)
            {
                ObjectInteraction.BuildProps(villa);
                ForensicSystem.BuildProps(villa);
            }
            HouseDressing.Build(villa);
            RegisterTutorialWorld();
            HouseDressing.SetResidentsMode(villa, ResidentsMode.Always);

            // Fully deactivate SuspectMarker GameObjects (capsule body, sphere head, neon dashed ring)
            // Only the ResidentFigure 3D meshes from HouseDressing remain visible
            if (villa.Markers != null)
            {
                int sn = villa.Case.N, rc = villa.Case.RoomCount;
                for (int s = 0; s < sn; s++)
                    for (int r = 0; r < rc; r++)
                    {
                        var m = villa.Markers[s, r];
                        if (m == null) continue;
                        m.gameObject.SetActive(false);
                    }
            }

            SceneSetup.Lights(transform, villa.Bounds);
            rig = CameraRig.Create(transform, Theme.Night);
            // Ambienti i vilës (ora + era) dhe zërat e reagimit — të gjithë me kod, pa skedarë.
            sound = GameAudio.Create(transform, rig.Cam);
            rig.Target = villa.Bounds;
            villa.Rig = rig;
            villa.RoomClicked = OnRoomClicked;
            villa.BackgroundClicked = () => OnRoomClicked(-1);
            villa.SuspectClicked = s =>
            {
                tab = 0;
                InteractWithSuspect(s);
            };
            AlibiFlow.DisableForeignCamerasAndLights(transform);
            animator = gameObject.AddComponent<PropagationAnimator>();

            // --- start in first person inside the hall ---
            RoomLayout hallLayout = default;
            bool foundHall = false;
            foreach (var kv in villa.Rooms)
            {
                if (kv.Value.Info.Id == "HO") { hallLayout = kv.Value.Layout; foundHall = true; break; }
            }
            if (foundHall)
            {
                rig.EnterFirstPerson(hallLayout.Center);
            }
            else
            {
                rig.SetMode(CameraMode.FirstPerson);
            }

            BuildPlayerBody();
        }

        void BuildPlayerBody()
        {
            var go = new GameObject("PlayerBody");
            go.transform.SetParent(transform, false);
            playerBody = go.transform;

            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);

            var coatMat = Theme.Lit(Theme.Hex("#3A4256"), 0.35f);
            var skinMat = Theme.Lit(Theme.Hex("#F5D4B0"), 0.55f);
            var hairMat = Theme.Lit(Theme.Hex("#2A1E16"), 0.2f);
            var shoeMat = Theme.Lit(Theme.Hex("#1E1A18"), 0.4f);
            HouseDressing.BuildHumanoidBody(model, coatMat, skinMat, hairMat, shoeMat);

            var hatMat = Theme.Lit(Theme.Hex("#2B2622"), 0.25f);
            var bandMat = Theme.Lit(Theme.Hex("#8C6A3A"), 0.3f);
            HouseDressing.Part(model, PrimitiveType.Cylinder, "HatBrim", new Vector3(0, 1.76f, 0), new Vector3(0.40f, 0.008f, 0.40f), hatMat);
            HouseDressing.Part(model, PrimitiveType.Cylinder, "HatCrown", new Vector3(0, 1.83f, 0), new Vector3(0.29f, 0.07f, 0.29f), hatMat);
            HouseDressing.Part(model, PrimitiveType.Cylinder, "HatBand", new Vector3(0, 1.785f, 0), new Vector3(0.295f, 0.018f, 0.295f), bandMat);

            go.AddComponent<PlayerWalkAnimator>().Setup(model);

            var lightGo = new GameObject("PlayerLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0, 2.2f, 0.5f);
            var pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1f, 0.95f, 0.85f);
            pl.intensity = 2.2f;
            pl.range = 4.5f;
            pl.shadows = LightShadows.None;

            rig.PlayerBody = playerBody;

            // first-person: hide the body
            go.SetActive(rig.Mode != CameraMode.FirstPerson);
        }

        void CacheCeilings()
        {
            if (ceilingObjects != null) return;
            ceilingObjects = new List<GameObject>();
            if (villa == null) return;
            foreach (var t in villa.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Ceiling") ceilingObjects.Add(t.gameObject);
            }
        }

        void SetCeilingsVisible(bool visible)
        {
            CacheCeilings();
            foreach (var c in ceilingObjects)
                if (c != null) c.SetActive(visible);
        }

        // ==================== UI ====================
        void BuildUI()
        {
            canvas = AlibiFlow.CreateCanvas(transform, "GameCanvas", 10);
            // Ora e rastit (mm:ss). Komponent i vetevetesishem me kanvasin e vet:
            // nuk e prek BuildTopBar/BuildHud dhe e gjen vete sesionin.
            if (GetComponent<CaseTimer>() == null) gameObject.AddComponent<CaseTimer>();
            var root = (RectTransform)canvas.transform;

            // === VILLA FRAME = FULL SCREEN ===
            villaFrame = UI.Rect(root, "VillaFrame");
            UI.Stretch(villaFrame, 0, 0, 0, 0);
            hudHost = UI.Rect(villaFrame, "Hud");
            UI.Stretch(hudHost, 0, 0, 0, 0);
            roomCardHost = UI.Rect(villaFrame, "RoomCard");
            UI.PlaceRight(roomCardHost, 14, 14, 300, 200);
            BuildCameraControls();
            rig.Frame = villaFrame;

            // ScreenLabels REMOVED — floating neon letter labels disabled
            // Name labels above suspects are shown via proximity (see UpdateProximity)

            // === FLOATING TOP BAR ===
            barHost = UI.Rect(root, "TopBar");
            UI.StretchTop(barHost, 0, 0, 0, BarH);

            // === DEDUCTION PANEL (toggled with Tab, left side overlay) ===
            deductionPanel = UI.Rect(root, "DeductionPanel");
            deductionPanel.anchorMin = Vector2.zero;
            deductionPanel.anchorMax = new Vector2(1f, 1f); // mbulon te gjithe harten
            deductionPanel.offsetMin = new Vector2(16, 16);
            deductionPanel.offsetMax = new Vector2(-16, -(BarH + 12));
            deductionPanel.gameObject.SetActive(false);
            // Sfond i erret per te mbuluar harten kur hapet deduksioni
            var dedBg = deductionPanel.gameObject.AddComponent<Image>();
            dedBg.color = new Color(0.04f, 0.05f, 0.07f, 0.95f);

            float boardH = DeductionBoardView.PreferredHeight(caseDef);
            var boardRt = UI.Rect(deductionPanel, "Board");
            UI.StretchBottom(boardRt, 0, 0, 0, boardH);
            board = gameObject.AddComponent<DeductionBoardView>();
            board.Animator = animator;
            board.OnHourClicked = t => { SetTime(t); FTUEController.NotifyAction("time_changed"); };
            board.OnSuspectClicked = s =>
            {
                tab = 0;
                InteractWithSuspect(s);
            };

            var tlRt = UI.Rect(deductionPanel, "Timeline");
            UI.StretchBottom(tlRt, 0, boardH + 12, 0, 56);
            timeline = gameObject.AddComponent<TimelineController>();
            timeline.Build(tlRt, caseDef);
            timeline.OnTimeChanged = t => { SetTime(t); FTUEController.NotifyAction("time_changed"); };

            board.Build(boardRt, new GameSession(caseDef), villa);

            // === RIGHT OVERLAY (suspect interaction) ===
            rightOverlayRoot = UI.Rect(root, "RightOverlay");
            rightOverlayRoot.anchorMin = new Vector2(0.6f, 0);
            rightOverlayRoot.anchorMax = new Vector2(1, 1);
            rightOverlayRoot.offsetMin = new Vector2(0, 16);
            rightOverlayRoot.offsetMax = new Vector2(-16, -(BarH + 12));
            rightOverlayRoot.gameObject.SetActive(false);

            tabsRow = UI.Rect(rightOverlayRoot, "Tabs");
            UI.StretchTop(tabsRow, 0, 0, 0, 44);
            rightScroll = UI.Scroll(rightOverlayRoot, "RightScroll", out rightContent);
            UI.Stretch((RectTransform)rightScroll.transform, 0, 54, 0, 0);

            // === PROMPT HOST (bottom center) ===
            promptHost = UI.Rect(root, "PromptHost");
            promptHost.anchorMin = new Vector2(0.3f, 0);
            promptHost.anchorMax = new Vector2(0.7f, 0);
            promptHost.pivot = new Vector2(0.5f, 0);
            promptHost.anchoredPosition = new Vector2(0, 80);
            promptHost.sizeDelta = new Vector2(0, 50);

            // === MINIMAP (bottom-right) ===
            BuildMinimap(root);

            // === OVERLAYS (modals) ===
            overlayRoot = UI.Rect(root, "Overlays");
            UI.Stretch(overlayRoot, 0, 0, 0, 0);

            interrogation = new InterrogationPanel(this);
            panels = new GamePanels(this);
            progressiveRules = new ProgressiveRules(this);

            if (caseDef.HasForensics)
            {
                forensics = gameObject.AddComponent<ForensicSystem>();
                forensics.Init(this, villa, root);
                objectsUi = gameObject.AddComponent<ObjectInteraction>();
                objectsUi.Init(this, villa, root);
                lab = gameObject.AddComponent<LabController>();
                lab.Init(this, root, BarH);
            }
        }

        void BuildCameraControls()
        {
            if (cameraControlsHost != null) Object.Destroy(cameraControlsHost.gameObject);
            var host = UI.Rect(villaFrame, "CameraControls");
            cameraControlsHost = host;
            host.anchorMin = host.anchorMax = new Vector2(0, 0);
            host.pivot = new Vector2(0, 0);
            host.anchoredPosition = new Vector2(14, 14);
            host.sizeDelta = new Vector2(400, 40);
            FTUEController.Register("cam_controls", host);

            bool isFP = rig != null && rig.Mode == CameraMode.FirstPerson;
            bool isTP = rig != null && rig.Mode == CameraMode.ThirdPerson;
            bool isOV = rig != null && rig.Mode == CameraMode.Overview;
            bool isTopDown = rig != null && rig.Mode == CameraMode.TopDown;

            float x = 0;

            // Person view toggle: FirstPerson <-> ThirdPerson
            string personLabel = isFP ? "Pamje e tretë" : "Pamje e parë";
            var togglePerson = UI.Button(host, personLabel, isFP ? BtnStyle.ChipOn : (isTP ? BtnStyle.ChipOn : BtnStyle.Ghost), () =>
            {
                bool wasTopDown = rig.Mode == CameraMode.TopDown;
                if (rig.Mode == CameraMode.FirstPerson || rig.Mode == CameraMode.ThirdPerson)
                {
                    rig.TogglePersonView();
                }
                else
                {
                    rig.SetMode(CameraMode.FirstPerson);
                }
                if (wasTopDown) SetCeilingsVisible(true);
                // Show/hide player body
                if (playerBody != null) playerBody.gameObject.SetActive(rig.Mode != CameraMode.FirstPerson);
                FTUEController.NotifyAction("camera_switched");
                BuildCameraControls();
            }, 14, 8);
            togglePerson.Background.color = new Color(0.05f, 0.06f, 0.08f, 0.8f);
            UI.Place(togglePerson.Rect, x, 0, 140, 40);
            x += 146;

            // Top-down player-tracking overhead view
            var overviewBtn = UI.Button(host, "Pamje nga lart", isTopDown ? BtnStyle.ChipOn : BtnStyle.Ghost, () =>
            {
                if (rig.Mode == CameraMode.TopDown)
                {
                    rig.SetMode(CameraMode.FirstPerson);
                    if (playerBody != null) playerBody.gameObject.SetActive(false);
                    SetCeilingsVisible(true);
                }
                else
                {
                    rig.SetMode(CameraMode.TopDown);
                    if (playerBody != null) playerBody.gameObject.SetActive(true);
                    SetCeilingsVisible(true);
                    FTUEController.NotifyAction("camera_topdown");
                }
                FTUEController.NotifyAction("camera_switched");
                BuildCameraControls();
            }, 14, 8);
            overviewBtn.Background.color = new Color(0.05f, 0.06f, 0.08f, 0.8f);
            UI.Place(overviewBtn.Rect, x, 0, 140, 40);
            x += 146;

            // Hint text
            string hint1;
            if (isFP || isTP || isTopDown)
                hint1 = "W/S ec · A/D kthehu · Tab deduksion · E pyet";
            else
                hint1 = "Kliko një dhomë ose një figurë";
            var hint = UI.LabelAt(host, hint1, Theme.Sans, 11, Theme.Muted, x + 6, 0, 350, 40, TextAnchor.MiddleLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // ==================== INPUT ====================
        void HandleInput()
        {
            // FTUE: disabled bashke me FTUE-ne
            // if (FTUEController.BlockWorldInput) return;

            bool tabDown = false;
            bool eDown = false;
            bool escDown = false;
            bool fDown = false;

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                tabDown = kb.tabKey.wasPressedThisFrame;
                eDown = kb.eKey.wasPressedThisFrame;
                escDown = kb.escapeKey.wasPressedThisFrame;
                fDown = kb.fKey.wasPressedThisFrame;
            }
#else
            tabDown = Input.GetKeyDown(KeyCode.Tab);
            eDown = Input.GetKeyDown(KeyCode.E);
            escDown = Input.GetKeyDown(KeyCode.Escape);
            fDown = Input.GetKeyDown(KeyCode.F);
#endif
            if (fDown && forensics != null && !Session.IsOver) ToggleVision();
            if (escDown)
            {
                if (objectsUi != null && objectsUi.IsOpen) { objectsUi.Close(); return; }
                if (showRight) { ToggleRight(false); return; }
                if (showDeduction) { ToggleDeduction(); return; }
            }
            if (tabDown)
            {
                ToggleDeduction();
            }
            if (eDown && nearSuspect >= 0 && !Session.IsOver)
            {
                InteractWithSuspect(nearSuspect);
            }
        }

        // ==================== MINIMAP ====================
        void BuildMinimap(RectTransform root)
        {
            const float mapW = 150f, mapH = 120f;
            minimapHost = UI.Rect(root, "Minimap");
            // anchor bottom-left, above camera controls
            minimapHost.anchorMin = new Vector2(0, 0);
            minimapHost.anchorMax = new Vector2(0, 0);
            minimapHost.pivot = new Vector2(0, 0);
            minimapHost.anchoredPosition = new Vector2(14, 94);
            minimapHost.sizeDelta = new Vector2(mapW, mapH);
            FTUEController.Register("hud_minimap", minimapHost);

            // Black background with grey border
            var bg = minimapHost.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.02f, 0.02f, 0.04f, 0.85f);
            var outline = minimapHost.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.35f, 0.35f, 0.38f, 0.9f);
            outline.effectDistance = new Vector2(1, 1);

            // Calculate world bounds for all rooms
            float wMin = float.MaxValue, wMax = float.MinValue;
            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var l in MapBuilder.Layouts)
            {
                if (l.X0 < wMin) wMin = l.X0;
                if (l.X1 > wMax) wMax = l.X1;
                if (l.Z0 < zMin) zMin = l.Z0;
                if (l.Z1 > zMax) zMax = l.Z1;
            }
            float worldW = wMax - wMin;
            float worldD = zMax - zMin;
            float pad = 4f;
            float drawW = mapW - pad * 2;
            float drawH = mapH - pad * 2;
            float scale = Mathf.Min(drawW / worldW, drawH / worldD);

            // Draw each room as an outlined rectangle
            foreach (var l in MapBuilder.Layouts)
            {
                float rx = pad + (l.X0 - wMin) * scale;
                float ry = pad + (l.Z0 - zMin) * scale;
                float rw = (l.X1 - l.X0) * scale;
                float rh = (l.Z1 - l.Z0) * scale;

                var room = UI.Rect(minimapHost, "MR_" + l.Id);
                room.anchorMin = Vector2.zero;
                room.anchorMax = Vector2.zero;
                room.pivot = Vector2.zero;
                room.anchoredPosition = new Vector2(rx, ry);
                room.sizeDelta = new Vector2(rw, rh);
                var roomImg = room.gameObject.AddComponent<UnityEngine.UI.Image>();
                roomImg.color = new Color(0.08f, 0.08f, 0.1f, 1f);
                FTUEController.Register("minimap_" + l.Id, room);
                int mapRoom = caseDef.RoomIndex(l.Id);
                if (mapRoom >= 0) room.gameObject.AddComponent<ClickRelay>().OnClick = () => OnRoomClicked(mapRoom);
                var roomOutline = room.gameObject.AddComponent<UnityEngine.UI.Outline>();

                // Grey outlines — slightly different tint per floor
                if (l.Y > 1f)
                {
                    roomOutline.effectColor = new Color(0.45f, 0.45f, 0.5f, 0.7f); // upper floor — lighter grey
                }
                else if (l.Y < -1f)
                {
                    roomOutline.effectColor = new Color(0.3f, 0.3f, 0.33f, 0.5f); // basement — dim grey
                }
                else
                {
                    roomOutline.effectColor = new Color(0.4f, 0.4f, 0.42f, 0.9f); // ground floor — standard grey
                }
                roomOutline.effectDistance = new Vector2(1, 1);

                // Room label
                var lbl = UI.Label(room, l.Id, Theme.Mono, 8,
                    new Color(0.55f, 0.55f, 0.5f, 0.7f), TextAnchor.MiddleCenter);
                UI.Stretch(lbl.rectTransform, 0, 0, 0, 0);
            }

            // Draw door connections as thin lines between rooms
            foreach (var d in MapBuilder.Doors)
            {
                RoomLayout a = default, b = default;
                bool fa = false, fb = false;
                foreach (var l in MapBuilder.Layouts)
                {
                    if (l.Id == d.A) { a = l; fa = true; }
                    if (l.Id == d.B) { b = l; fb = true; }
                }
                if (!fa || !fb) continue;

                // Calculate center of each room on minimap
                float ax = pad + ((a.X0 + a.X1) * 0.5f - wMin) * scale;
                float ay = pad + ((a.Z0 + a.Z1) * 0.5f - zMin) * scale;
                float bx = pad + ((b.X0 + b.X1) * 0.5f - wMin) * scale;
                float by = pad + ((b.Z0 + b.Z1) * 0.5f - zMin) * scale;

                // Find the edge midpoint between the two rooms (not full center-to-center)
                // Use the door position to draw a short connector at the shared wall
                float cx = (ax + bx) * 0.5f;
                float cy = (ay + by) * 0.5f;
                float dx = bx - ax;
                float dy = by - ay;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

                // Short connecting line (8px long, 2px wide)
                float lineLen = Mathf.Min(len * 0.4f, 8f);
                var line = UI.Rect(minimapHost, "Door_" + d.A + d.B);
                line.anchorMin = Vector2.zero;
                line.anchorMax = Vector2.zero;
                line.pivot = new Vector2(0.5f, 0.5f);
                line.anchoredPosition = new Vector2(cx, cy);
                line.sizeDelta = new Vector2(lineLen, 2f);
                line.localRotation = Quaternion.Euler(0, 0, angle);
                var lineImg = line.gameObject.AddComponent<UnityEngine.UI.Image>();
                // Stairs connections (different floors) in dotted/dimmer style
                bool sameFloor = Mathf.Abs(a.Y - b.Y) < 0.5f;
                lineImg.color = sameFloor
                    ? new Color(0.5f, 0.5f, 0.45f, 0.6f)
                    : new Color(0.4f, 0.4f, 0.5f, 0.4f);
            }

            // Player dot (gold)
            minimapDot = UI.Rect(minimapHost, "PlayerDot");
            minimapDot.anchorMin = Vector2.zero;
            minimapDot.anchorMax = Vector2.zero;
            minimapDot.pivot = new Vector2(0.5f, 0.5f);
            minimapDot.sizeDelta = new Vector2(6, 6);
            var dotImg = minimapDot.gameObject.AddComponent<UnityEngine.UI.Image>();
            dotImg.color = Theme.Gold;
        }

        void UpdateMinimap()
        {
            if (minimapDot == null || rig == null || minimapHost == null) return;
            if (rig.Mode != CameraMode.FirstPerson && rig.Mode != CameraMode.ThirdPerson && rig.Mode != CameraMode.TopDown)
            {
                minimapHost.gameObject.SetActive(false);
                return;
            }
            minimapHost.gameObject.SetActive(true);

            // Map world coords to minimap
            float wMin = float.MaxValue, wMax = float.MinValue;
            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var l in MapBuilder.Layouts)
            {
                if (l.X0 < wMin) wMin = l.X0;
                if (l.X1 > wMax) wMax = l.X1;
                if (l.Z0 < zMin) zMin = l.Z0;
                if (l.Z1 > zMax) zMax = l.Z1;
            }
            float worldW = wMax - wMin;
            float worldD = zMax - zMin;
            float mapW = minimapHost.sizeDelta.x;
            float mapH = minimapHost.sizeDelta.y;
            float pad = 4f;
            float drawW = mapW - pad * 2;
            float drawH = mapH - pad * 2;
            float scale = Mathf.Min(drawW / worldW, drawH / worldD);

            Vector3 p = rig.FpPosition;
            float dx = pad + (p.x - wMin) * scale;
            float dy = pad + (p.z - zMin) * scale;
            dx = Mathf.Clamp(dx, 2, mapW - 2);
            dy = Mathf.Clamp(dy, 2, mapH - 2);
            minimapDot.anchoredPosition = new Vector2(dx, dy);
        }

        // ==================== PROXIMITY ====================
        void UpdateProximity()
        {
            if (rig == null || villa == null) return;
            if (rig.Mode != CameraMode.FirstPerson && rig.Mode != CameraMode.ThirdPerson && rig.Mode != CameraMode.TopDown) { SetNearSuspect(-1); return; }

            Vector3 playerPos = rig.FpPosition;
            string roomNow = TutorialRoom;
            if (roomNow != null && roomNow != lastRoomId)
            {
                lastRoomId = roomNow;
                FTUEController.NotifyAction("entered_room:" + roomNow);
            }
            float bestDist = ProximityRange;
            int best = -1;
            const float NameLabelRange = 6f; // show name labels within 6 units
            const float SameFloor = 2.6f;    // njesoj si te ObjectInteraction dhe ResidentFigure
            float feetY = playerPos.y - rig.EyeHeight;

            // Lista e banoreve nuk ndryshon brenda nje vile: mblidhet nje here, jo cdo frame.
            if (residentCache == null && villa != null)
                residentCache = villa.GetComponentsInChildren<ResidentFigure>(true);

            if (residentCache != null)
            {
                foreach (var res in residentCache)
                {
                    if (res == null || !res.gameObject.activeInHierarchy) continue;
                    if (res.Visual != null && !res.Visual.activeSelf) continue;
                    var pos = res.transform.position;

                    // Dikush nje kat me lart nuk eshte "afer", sado i afert te jete ne harte.
                    if (Mathf.Abs(pos.y - feetY) > SameFloor)
                    {
                        if (res.NameLabel != null && res.NameLabel.activeSelf) res.NameLabel.SetActive(false);
                        continue;
                    }

                    float dist = Vector3.Distance(playerPos, pos);

                    // Show/hide name label based on proximity
                    if (res.NameLabel != null)
                    {
                        bool showName = dist < NameLabelRange;
                        if (res.NameLabel.activeSelf != showName)
                            res.NameLabel.SetActive(showName);
                    }

                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = res.Suspect;
                    }
                }
            }

            // Also check SuspectMarker objects
            if (villa.Markers != null)
            {
                for (int s = 0; s < caseDef.N; s++)
                {
                    for (int r = 0; r < caseDef.RoomCount; r++)
                    {
                        var m = villa.Markers[s, r];
                        if (m == null || !m.IsVisible) continue;
                        float dist = Vector3.Distance(playerPos, m.transform.position);
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            best = s;
                        }
                    }
                }
            }

            SetNearSuspect(best);
        }

        void SetNearSuspect(int s)
        {
            if (s == nearSuspect) return;
            // Auto-close interrogation panel when player walks away
            if (s < 0 && showRight) ToggleRight(false);
            nearSuspect = s;
            UpdatePrompt();
            if (s >= 0) FTUEController.NotifyAction("near_suspect:" + caseDef.Suspects[s].Id);
        }

        void UpdatePrompt()
        {
            UI.Clear(promptHost);
            // Prompt removed — player uses E to interact without floating text
        }

        // Figura 3D e nje te dyshuari, ose null nese nuk eshte ne skene.
        SuspectFigure FigureOf(int suspect)
        {
            if (residentCache == null && villa != null)
                residentCache = villa.GetComponentsInChildren<ResidentFigure>(true);
            if (residentCache == null) return null;
            foreach (var res in residentCache)
                if (res != null && res.Suspect == suspect) return res.Figure;
            return null;
        }

        void InteractWithSuspect(int s)
        {
            if (Session.IsOver) return;
            if (!FTUEController.AllowSuspect(caseDef.Suspects[s].Id)) return;
            Draft.Suspect = s;
            if (Draft.Other == s) Draft.Other = -1;
            tab = 0;
            ToggleRight(true);
            // Pershendetja: i dyshuari kthehet nga lojtari dhe flet pak kur hapet biseda.
            var fig = FigureOf(s);
            if (fig != null)
            {
                if (rig != null && rig.Mode != CameraMode.Overview) fig.LookAtPlayer(rig.FpPosition);
                fig.Talk(1.2f);
            }
            FTUEController.NotifyAction("interrogation_opened:" + caseDef.Suspects[s].Id);
        }

        void ToggleDeduction()
        {
            showDeduction = !showDeduction;
            deductionPanel.gameObject.SetActive(showDeduction);
            if (showDeduction)
            {
                // Paneli i djathte e mbulon tabelen, prandaj mbyllet kur hapet tabela.
                if (showRight) ToggleRight(false);
                board.Refresh(currentTime, Truth);
            }
            FTUEController.NotifyAction(showDeduction ? "deduction_opened" : "deduction_closed");
        }

        void ToggleRight(bool show)
        {
            showRight = show;
            rightOverlayRoot.gameObject.SetActive(showRight);
            if (showRight)
            {
                BuildTabs();
                RebuildRight(false);
            }
        }

        // ==================== SESSION ====================
        void StartSession(bool announce)
        {
            Session = new GameSession(caseDef);
            board.Rebind(Session);
            Draft = new Question();
            LastOutcome = null;
            AccPerson = AccRoom = AccTime = -1;
            TutorialIndex = 0;
            tab = 0;
            selectedRoom = -1;
            villa.SelectRoom(-1);
            currentTime = caseDef.CrimeTimeKnown ? caseDef.CrimeTime : 0;
            timeline.Select(currentTime, false);
            showDeduction = false;
            showRight = false;
            nearSuspect = -1;
            deductionPanel.gameObject.SetActive(false);
            rightOverlayRoot.gameObject.SetActive(false);
            if (lab != null) lab.ResetAll();
            if (objectsUi != null) objectsUi.Close();
            if (forensics != null) forensics.SetVision(false);
            CloseOverlay();
            RefreshAll();
            if (announce) Panels.Toast(canvas.transform, "Rasti u rihap me të njëjtin seed (T11). Buxheti u kthye në " + caseDef.Budget + ".", Theme.Gold, 3.5f);
        }

        bool Truth { get { return Session.IsOver; } }

        public void RefreshAll()
        {
            if (forensics != null) forensics.Refresh();
            BuildTopBar();
            BuildHud();
            board.Refresh(currentTime, Truth);
            if (showRight)
            {
                BuildTabs();
                RebuildRight(false);
            }
            BuildRoomCard();
        }

        // ==================== TOP BAR (floating, semi-transparent) ====================
        void BuildTopBar()
        {
            UI.Clear(barHost);
            var bg = UI.Panel(barHost, "Bar", new Color(0.04f, 0.05f, 0.07f, 0.75f), 0, true);
            UI.Stretch(bg.rectTransform, 0, 0, 0, 0);
            var line = UI.Panel(barHost, "Line", Theme.Line, 0, false);
            UI.StretchBottom(line.rectTransform, 0, 0, 0, 1);

            // Left: ALIBI + case title
            UI.LabelAt(barHost, "ALIBI", Theme.Serif, 26, Theme.Gold, 20, 10, 100, 32);
            string title = caseDef.Title;
            string typeName = caseDef.Type == CaseType.Vrasja ? "Vrasja" : caseDef.Type == CaseType.Vjedhja ? "Vjedhja" : "Sabotimi";
            string sub = typeName + " · Niveli " + caseDef.Level;
            var t1 = UI.LabelAt(barHost, title, Theme.SansSemi, 14, Theme.Text, 118, 8, 320, 20);
            t1.horizontalOverflow = HorizontalWrapMode.Overflow;
            var t2 = UI.LabelAt(barHost, sub, Theme.Mono, 11, Theme.Muted, 118, 28, 320, 16);
            t2.horizontalOverflow = HorizontalWrapMode.Overflow;

            // «Shiko rastin»: gjithmonë i dukshëm, në ngjyrë ari pranë emrit të rastit. Hap dosjen
            // (kush vdiq, ku, kur, çfarë tha familja). Pulson derisa lojtari bën pyetjen e parë.
            float titleW = Mathf.Min(320f, Mathf.Max(UI.TextWidth(title, Theme.SansSemi, 14), UI.TextWidth(sub, Theme.Mono, 11)));
            const string caseLabel = "Shiko rastin";
            float caseW = UI.TextWidth(caseLabel, Theme.SansSemi, 15) + 40;
            var caseBtn = UI.Button(barHost, caseLabel, BtnStyle.Primary, ShowCaseFile, 15, 8);
            UI.Place(caseBtn.Rect, 118 + titleW + 18, 6, caseW, 40);
            FTUEController.Register("topbar_case", caseBtn.Rect);
            if (!Session.IsOver && Session.Statements.Count == 0 && caseBtn.Rect.GetComponent<AttentionPulse>() == null)
                caseBtn.Rect.gameObject.AddComponent<AttentionPulse>();

            // Right side: buttons + budget
            float r = 16;
            var exit = UI.Button(barHost, Session.IsOver ? "Menyja" : "Dil", BtnStyle.Ghost, ExitToMenu, 13, 8);
            UI.PlaceRight(exit.Rect, r, 6, 80, 40);
            r += 86;
            var accuse = UI.Button(barHost, "Akuzo", Session.IsOver ? BtnStyle.Disabled : BtnStyle.Danger, OpenAccusation, 14, 8);
            UI.PlaceRight(accuse.Rect, r, 6, 90, 40);
            accuse.SetInteractable(!Session.IsOver);
            FTUEController.Register("topbar_accuse", accuse.Rect);
            r += 96;
            var howto = UI.Button(barHost, "?", BtnStyle.Ghost, ShowHowTo, 14, 8);
            UI.PlaceRight(howto.Rect, r, 6, 36, 40);
            FTUEController.Register("topbar_help", howto.Rect);
            r += 42;
            if (caseDef.Tutorial.Count > 0 && !FTUEController.IsRunning)
            {
                var tut = UI.Button(barHost, tutorialVisible ? "Udh: ON" : "Udh: OFF", tutorialVisible ? BtnStyle.ChipOn : BtnStyle.Ghost, ToggleTutorial, 12, 8);
                UI.PlaceRight(tut.Rect, r, 6, 90, 40);
                FTUEController.Register("topbar_guide_toggle", tut.Rect);
                r += 96;
            }

            // Budget pips
            int remaining = Mathf.Max(0, Session.Remaining);
            var count = UI.LabelAt(barHost, remaining + "/" + caseDef.Budget, Theme.Mono, 14, Theme.Text, 0, 0, 50, BarH, TextAnchor.MiddleRight);
            UI.PlaceRight(count.rectTransform, r, 0, 50, BarH);
            FTUEController.Register("topbar_budget", count.rectTransform);
            r += 54;
            float pipW = 7, pipGap = 2;
            var pips = UI.Rect(barHost, "Pips");
            UI.PlaceRight(pips, r, (BarH - 18) * 0.5f, caseDef.Budget * (pipW + pipGap) - pipGap, 18);
            FTUEController.Register("topbar_pips", pips);
            for (int i = 0; i < caseDef.Budget; i++)
            {
                bool full = i < remaining;
                var pip = UI.Panel(barHost, "Pip", full ? Theme.Gold : Theme.Line, 3, false);
                UI.PlaceRight(pip.rectTransform, r + (caseDef.Budget - 1 - i) * (pipW + pipGap), (BarH - 18) * 0.5f, pipW, 18);
                // vijat e sapo-shpenzuara ndizen kuq 0.4 s, pastaj behen gri
                if (lastRemaining >= 0 && i >= remaining && i < lastRemaining) pip.gameObject.AddComponent<PipFlash>();
            }
            lastRemaining = remaining;
        }

        // ==================== HUD ====================
        void BuildHud()
        {
            UI.Clear(hudHost);
            var chip = UI.Card(hudHost, "HudTitle", new Color(0.05f, 0.06f, 0.08f, 0.85f), Theme.Line, 10);
            string title = Truth ? "E VËRTETA E ZBULUAR" : (caseDef.Level >= 2 ? "VILA · PËRDHESA DHE KATI I PARË" : "VILA · PËRDHESA");
            string sub = Truth ? "Pozicionet reale në " + caseDef.Hours[currentTime] : "Çfarë dihet për " + caseDef.Hours[currentTime];
            float w = Mathf.Max(UI.TextWidth(title, Theme.Mono, 13), UI.TextWidth(sub, Theme.Sans, 14)) + 30;
            UI.Place(chip.rectTransform, 14, BarH + 14, w, 58);
            UI.LabelAt(chip.transform, title, Theme.Mono, 13, Theme.Gold, 14, 10, w, 18).horizontalOverflow = HorizontalWrapMode.Overflow;
            UI.LabelAt(chip.transform, sub, Theme.Sans, 14, Theme.Text2, 14, 31, w, 20).horizontalOverflow = HorizontalWrapMode.Overflow;
            FTUEController.Register("hud_title_chip", chip.rectTransform);

            // Crime room pill
            string crime = caseDef.Rooms[caseDef.CrimeRoom].Name + " · " + (caseDef.CrimeTimeKnown ? caseDef.Hours[caseDef.CrimeTime] : "ora ?");
            float pw = UI.TextWidth(crime, Theme.SansSemi, 13) + 28;
            var pill = UI.Card(hudHost, "CrimePill", Theme.WithAlpha(Theme.Red, 0.12f), Theme.WithAlpha(Theme.Red, 0.7f), 14);
            UI.Place(pill.rectTransform, 14, BarH + 76, pw, 30);
            var pt = UI.Label(pill.transform, crime, Theme.SansSemi, 13, Theme.RedText, TextAnchor.MiddleCenter);
            UI.Stretch(pt.rectTransform, 0, 0, 0, 0);
            pt.horizontalOverflow = HorizontalWrapMode.Overflow;
            FTUEController.Register("hud_crime_pill", pill.rectTransform);

            // Butoni per deduksion (zevendeson Tab hint tekstin)
            string tabLabel = showDeduction ? "Fshih deduksionin" : "Hap deduksionin";
            var tabBtn = UI.Button(hudHost, tabLabel, BtnStyle.Dark, () => { ToggleDeduction(); BuildHud(); }, 14, 8);
            tabBtn.Rect.anchorMin = tabBtn.Rect.anchorMax = new Vector2(0, 0);
            tabBtn.Rect.pivot = new Vector2(0, 0);
            tabBtn.Rect.anchoredPosition = new Vector2(14, 60);
            tabBtn.Rect.sizeDelta = new Vector2(180, 34);
            FTUEController.Register("hud_tab_hint", tabBtn.Rect);

            if (forensics != null)
            {
                // Karta 5: Vizioni Forensik (falas) dhe gjurmët e mbledhura
                var vision = UI.Button(hudHost, VisionOn ? "Vizioni Forensik · ON" : "Vizioni Forensik · F", VisionOn ? BtnStyle.ChipOn : BtnStyle.Dark, () => { ToggleVision(); }, 14, 8);
                vision.Rect.anchorMin = vision.Rect.anchorMax = new Vector2(0, 0);
                vision.Rect.pivot = new Vector2(0, 0);
                vision.Rect.anchoredPosition = new Vector2(200, 60);
                vision.Rect.sizeDelta = new Vector2(210, 34);
                if (!VisionOn) vision.Background.color = new Color(0.12f, 0.08f, 0.3f, 0.85f);
                int collected = Session.CountPrints(PrintStatus.Collected);
                int total = caseDef.Prints.Count - Session.CountPrints(PrintStatus.Hidden);
                string pl = "Gjurmët (" + total + ")" + (collected > 0 ? "  <color=#B9A8FF>●</color>" : "");
                var prints = UI.Button(hudHost, pl, BtnStyle.Dark, OpenEvidence, 14, 8);
                prints.Rect.anchorMin = prints.Rect.anchorMax = new Vector2(0, 0);
                prints.Rect.pivot = new Vector2(0, 0);
                prints.Rect.anchoredPosition = new Vector2(416, 60);
                prints.Rect.sizeDelta = new Vector2(150, 34);
            }
        }

        void BuildRoomCard()
        {
            UI.Clear(roomCardHost);
            var card = UI.Card(roomCardHost, "Card", new Color(0.05f, 0.06f, 0.08f, 0.9f), Theme.Line2, 10);
            var root = card.transform;
            float iy = 12;
            if (selectedRoom < 0)
            {
                // (Hequr — pa tekst hint kur nuk eshte zgjedhur dhome)
            }
            else
            {
                UI.LabelAt(root, caseDef.Rooms[selectedRoom].Name + " · " + caseDef.Hours[currentTime], Theme.SansBold, 15, Theme.Text, 14, iy, 272, 22);
                iy += 28;
                var dm = Session.Domains;
                for (int s = 0; s < caseDef.N; s++)
                {
                    string mark;
                    Color col;
                    if (Truth)
                    {
                        bool here = caseDef.Truth[s][currentTime] == selectedRoom;
                        mark = here ? "ishte këtu" : "nuk ishte këtu";
                        col = here ? Theme.GoldText : Theme.Muted;
                    }
                    else if (dm.Possible[s, currentTime, selectedRoom] && dm.Count[s, currentTime] == 1)
                    {
                        mark = "ishte këtu (e konfirmuar)";
                        col = Theme.GoldText;
                    }
                    else if (dm.Possible[s, currentTime, selectedRoom])
                    {
                        mark = "mund të ketë qenë këtu";
                        col = Theme.Text;
                    }
                    else
                    {
                        mark = "nuk ishte këtu";
                        col = Theme.Muted;
                    }
                    UI.LabelAt(root, caseDef.Suspects[s].Name, Theme.SansSemi, 13, col, 14, iy, 80, 20);
                    UI.LabelAt(root, mark, Theme.Sans, 13, col, 96, iy, 190, 20);
                    iy += 21;
                }
                if (caseDef.UseGraph)
                {
                    var links = new List<string>();
                    for (int r = 0; r < caseDef.RoomCount; r++)
                    {
                        if (r == selectedRoom) continue;
                        if (caseDef.CanMove(selectedRoom, r) && selectedRoom != r) links.Add(caseDef.Rooms[r].Name);
                    }
                    var lt = UI.LabelAt(root, "Lidhet me: " + (links.Count == 0 ? "—" : string.Join(", ", links.ToArray())), Theme.Sans, 12, Theme.Muted, 14, iy + 4, 272, 20);
                    iy += UI.FitHeight(lt, 272) + 6;
                }
                if (caseDef.HasItem && Session.Eval.ItemPossible != null)
                {
                    bool here = Session.Eval.ItemPossible[currentTime, selectedRoom];
                    var it = UI.LabelAt(root, here ? "Dosja mund të jetë këtu në " + caseDef.Hours[currentTime] + "." : "Dosja nuk është këtu në " + caseDef.Hours[currentTime] + ".", Theme.Sans, 12, here ? Theme.Gold : Theme.Muted, 14, iy + 4, 272, 20);
                    iy += UI.FitHeight(it, 272) + 6;
                }
                if (!Truth && caseDef.PhysicalClues.Count > 0 && Session.Remaining > 0)
                {
                    bool already = false;
                    foreach (var pc in Session.FoundClues) if (pc.Room == selectedRoom) already = true;
                    foreach (var pc in caseDef.PhysicalClues) if (pc.Room == selectedRoom && pc.Found) already = true;
                    var search = UI.Button(root, already ? "E kërkuar" : "Kërko dhomën · −1", already || Session.IsOver ? BtnStyle.Disabled : BtnStyle.Chip, () => SearchSelectedRoom(), 14, 8);
                    UI.Place(search.Rect, 14, iy + 4, 272, 40);
                    search.SetInteractable(!already && !Session.IsOver && Session.Remaining > 0);
                    iy += 50;
                }
                iy += 8;
            }
            UI.Stretch(card.rectTransform, 0, 0, 0, 0);
            roomCardHost.sizeDelta = new Vector2(300, iy);
            FTUEController.Register("room_card", roomCardHost);
        }

        public void SearchSelectedRoom()
        {
            if (selectedRoom < 0) return;
            var outcome = Session.SearchRoom(selectedRoom);
            if (!outcome.Accepted)
            {
                Panels.Toast(canvas.transform, outcome.Message, Theme.Red, 3f);
                if (outcome.BudgetExhausted) OpenAccusation();
                RefreshAll();
                return;
            }
            LastOutcome = outcome;
            if (caseDef.SecretEdgeActive && villa != null) villa.SetSecretPassageVisible(true);
            board.Refresh(currentTime, Truth);
            RefreshAll();
            Panels.Toast(canvas.transform, outcome.Message, caseDef.SecretEdgeActive ? Theme.Gold : Theme.Text, 4f);
            if (outcome.BudgetExhausted)
            {
                Panels.Toast(canvas.transform, "Buxheti mbaroi. Duhet të akuzosh.", Theme.Gold, 3.5f);
                OpenAccusation();
            }
        }

        void BuildTabs()
        {
            UI.Clear(tabsRow);
            // Dy tabet marrin gjerësinë sipas tekstit, me hapësirë të dukshme mes tyre; shiriti
            // pergamene pas tyre mbaron pas tab-it të dytë, jo në fund të panelit.
            const int TabFont = 16;
            const float TabPad = 40f, TabGap = 14f, RowPad = 6f;
            string first = Session.IsOver ? "Rezultati" : "Marrja në pyetje";
            int flagged = Session.Flagged.Count;
            bool mark = flagged > 0 && !Session.IsOver;
            string secondPlain = "Dosja e dëshmive (" + Session.Statements.Count + ")";
            string second = secondPlain + (mark ? "  <color=#F09A8F>!</color>" : "");
            // UI.Button përdor Theme.SansSemi kur nuk jepet font; etiketa e kuqe matet pa tag-et.
            float wa = UI.TextWidth(first, Theme.SansSemi, TabFont) + TabPad;
            float wb = UI.TextWidth(secondPlain + (mark ? "  !" : ""), Theme.SansSemi, TabFont) + TabPad;

            var tabsBg = Panels.ParchmentCard(tabsRow, "TabsBg");
            UI.Place(tabsBg.rectTransform, 0, 0, RowPad + wa + TabGap + wb + RowPad, 44);
            var a = UI.Button(tabsRow, first, tab == 0 ? BtnStyle.TabOn : BtnStyle.Tab, () => SetTab(0), TabFont, 10);
            UI.Place(a.Rect, RowPad, 0, wa, 44);
            var b = UI.Button(tabsRow, second, tab == 1 ? BtnStyle.TabOn : BtnStyle.Tab, () => SetTab(1), TabFont, 10);
            UI.Place(b.Rect, RowPad + wa + TabGap, 0, wb, 44);
            FTUEController.Register("panel_evidence_tab", b.Rect);
        }

        void SetTab(int t)
        {
            tab = t;
            if (t == 1) FTUEController.NotifyAction("evidence_tab");
            BuildTabs();
            RebuildRight(false);
            rightScroll.verticalNormalizedPosition = 1f;
        }

        void RebuildRight(bool scrollToEnd)
        {
            UI.Clear(rightContent);
            float y = 0, w = rightOverlayRoot.rect.width - 16, gap = 12;
            if (w < 200) w = 500;
            if (tab == 0)
            {
                if (Session.IsOver)
                {
                    y += panels.Result(rightContent, y, w) + gap;
                }
                else
                {
                    float h = panels.Coach(rightContent, y, w);
                    if (h > 0) y += h + gap;
                    y += interrogation.Build(rightContent, y, w) + gap;
                    h = panels.LastAnswer(rightContent, y, w);
                    if (h > 0) y += h + gap;
                }
            }
            else
            {
                y += panels.Dossier(rightContent, y, w) + gap;
            }
            rightContent.sizeDelta = new Vector2(0, y + 8);
            if (scrollToEnd) rightScroll.verticalNormalizedPosition = 0f;
        }

        // ==================== TUTORIALI INTERAKTIV (FTUEController) ====================
        // Vetem lexim i gjendjes dhe disa veprime te vogla; logjika e lojes nuk ndryshon.
        public CameraRig TutorialRig { get { return rig; } }
        public bool TutorialDeductionOpen { get { return showDeduction; } }
        public bool TutorialEvidenceOpen { get { return showRight && tab == 1; } }
        public bool TutorialAccusationOpen { get { return overlayKind == 2; } }
        public bool TutorialTopDown { get { return rig != null && rig.Mode == CameraMode.TopDown; } }
        public string TutorialNearSuspect { get { return nearSuspect >= 0 ? caseDef.Suspects[nearSuspect].Id : null; } }
        public string TutorialSelectedRoom { get { return selectedRoom >= 0 ? caseDef.Rooms[selectedRoom].Id : null; } }
        public string TutorialDraftRoom { get { return Draft.Room >= 0 ? caseDef.Rooms[Draft.Room].Id : null; } }
        public string TutorialDraftOther { get { return Draft.Other >= 0 ? caseDef.Suspects[Draft.Other].Id : null; } }
        public string TutorialAccPerson { get { return AccPerson >= 0 ? caseDef.Suspects[AccPerson].Id : null; } }
        public string TutorialAccRoom { get { return AccRoom >= 0 ? caseDef.Rooms[AccRoom].Id : null; } }

        // Paneli i pyetjeve eshte hapur me kete person (dhe, nese duhet, ne tab-in e pyetjeve).
        public bool TutorialPanelWith(string suspectId, bool asking)
        {
            if (!showRight || Draft.Suspect < 0) return false;
            if (asking && tab != 0) return false;
            return caseDef.Suspects[Draft.Suspect].Id == suspectId;
        }

        // Dhoma ku eshte lojtari tani.
        public string TutorialRoom
        {
            get
            {
                if (rig == null || villa == null) return null;
                var p = rig.FpPosition;
                float feet = p.y - rig.EyeHeight;
                foreach (var kv in villa.Rooms)
                {
                    var l = kv.Value.Layout;
                    if (p.x >= l.X0 && p.x <= l.X1 && p.z >= l.Z0 && p.z <= l.Z1 && feet > l.Y - 1.5f && feet < l.Y + MapBuilder.WallHeight)
                        return kv.Value.Info.Id;
                }
                return null;
            }
        }

        // Pyetje e re me te njejtin person: pastrohen lloji dhe parametrat.
        public void TutorialNewQuestion()
        {
            int s = Draft.Suspect;
            Draft = new Question { Suspect = s };
            if (showRight) RebuildRight(false);
        }

        public void TutorialClearRoom()
        {
            selectedRoom = -1;
            villa.SelectRoom(-1);
            BuildRoomCard();
        }

        public void TutorialSetHourLater(int t, float delay)
        {
            StartCoroutine(SetHourAfter(t, delay));
        }

        System.Collections.IEnumerator SetHourAfter(int t, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            SetTime(t);
        }

        public string TutorialAskKey(Question q)
        {
            q = q.Normalized(); // vetem fushat qe i duhen ketij lloji pyetjeje
            return "asked:" + caseDef.Suspects[q.Suspect].Id + "|Q" + (int)q.Type + "|" + (q.Time >= 0 ? q.Time.ToString() : "-")
                + "|" + (q.Room >= 0 ? caseDef.Rooms[q.Room].Id : "-") + "|" + (q.Other >= 0 ? caseDef.Suspects[q.Other].Id : "-");
        }

        // Objektivat 3D: te dyshuarit, dyert mes dhomave dhe qendrat e dhomave.
        void RegisterTutorialWorld()
        {
            foreach (var res in villa.GetComponentsInChildren<ResidentFigure>(true))
                if (res.Suspect >= 0 && res.Suspect < caseDef.N) FTUEController.RegisterWorld("suspect_" + caseDef.Suspects[res.Suspect].Id, res.transform);
            foreach (var d in MapBuilder.Doors)
            {
                if (caseDef.RoomIndex(d.A) < 0 || caseDef.RoomIndex(d.B) < 0) continue;
                float y = Mathf.Max(MapBuilder.Layout(d.A).Y, MapBuilder.Layout(d.B).Y);
                float mid = (d.From + d.To) * 0.5f;
                var anchor = new GameObject("TutorialDoor_" + d.A + "_" + d.B).transform;
                anchor.SetParent(villa.transform, false);
                anchor.localPosition = d.Vertical ? new Vector3(d.At, y, mid) : new Vector3(mid, y, d.At);
                FTUEController.RegisterWorld("door_" + d.A + "_" + d.B, anchor);
            }
            foreach (var kv in villa.Rooms)
            {
                var l = kv.Value.Layout;
                var anchor = new GameObject("TutorialRoom_" + l.Id).transform;
                anchor.SetParent(villa.transform, false);
                anchor.localPosition = new Vector3(l.Center.x, l.Y, l.Center.z);
                anchor.gameObject.AddComponent<TutorialArea>().Size = new Vector2(l.X1 - l.X0, l.Z1 - l.Z0);
                FTUEController.RegisterWorld("room_" + l.Id, anchor);
            }
        }

        // ==================== TUTORIAL ====================
        public Question TutorialHint
        {
            get
            {
                var step = CurrentTutorialStep;
                return step != null ? step.Fill : null;
            }
        }

        public TutorialStep CurrentTutorialStep
        {
            get
            {
                if (!tutorialVisible || Session.IsOver || TutorialIndex >= caseDef.Tutorial.Count) return null;
                return caseDef.Tutorial[TutorialIndex];
            }
        }

        public void FillTutorial()
        {
            var step = CurrentTutorialStep;
            if (step == null || step.Fill == null) return;
            Draft = step.Fill.Clone();
            if (step.Fill.Time >= 0) SetTime(step.Fill.Time);
            RebuildRight(false);
        }

        public void NextTutorial()
        {
            TutorialIndex++;
            RebuildRight(false);
        }

        public void ToggleTutorial()
        {
            tutorialVisible = !tutorialVisible;
            AlibiFlow.TutorialEnabled = tutorialVisible;
            BuildTopBar();
            RebuildRight(false);
        }

        // ==================== GAME LOGIC (unchanged) ====================
        public void SelectSuspect(int s)
        {
            if (Session.IsOver) return;
            Draft.Suspect = s;
            if (Draft.Other == s) Draft.Other = -1;
            BuildTabs();
            RebuildRight(false);
        }

        public void SelectType(QType t)
        {
            Draft.HasType = true;
            Draft.Type = t;
            RebuildRight(false);
            FTUEController.NotifyAction("qtype:Q" + (int)t);
        }

        public void SelectOther(int y)
        {
            Draft.Other = y;
            RebuildRight(false);
            if (y >= 0) FTUEController.NotifyAction("other:" + caseDef.Suspects[y].Id);
        }

        public void SelectTime(int t)
        {
            Draft.Time = t;
            SetTime(t);
            RebuildRight(false);
            FTUEController.NotifyAction("time:" + t);
        }

        public void SelectRoomParam(int r)
        {
            Draft.Room = r;
            RebuildRight(false);
            if (r >= 0) FTUEController.NotifyAction("room:" + caseDef.Rooms[r].Id);
        }

        public string ComposeText()
        {
            if (Draft.Suspect < 0) return "Zgjidh të dyshuarin dhe pyetjen.";
            var sus = caseDef.Suspects[Draft.Suspect];
            if (!Draft.HasType) return "«" + sus.Def + ", …»";
            string phrase = QuestionEngine.Phrase(caseDef, Draft);
            return "«" + sus.Def + ", " + char.ToLowerInvariant(phrase[0]) + phrase.Substring(1) + "»";
        }

        public bool CanAsk(out string message)
        {
            if (Session.IsOver)
            {
                message = "Rasti u mbyll.";
                return false;
            }
            if (Session.Remaining <= 0 || (Session.Phase == Phase.Accusing && Session.ForcedAccusation))
            {
                message = "Buxheti mbaroi. Duhet të akuzosh.";
                return false;
            }
            var missing = QuestionEngine.Missing(Draft);
            if (missing.Count > 0)
            {
                message = "Mungon: " + string.Join(", ", missing.ToArray()) + ". Dërgimi është i bllokuar dhe buxheti nuk preket (D10).";
                return false;
            }
            var invalid = QuestionEngine.InvalidReason(caseDef, Draft);
            if (invalid != null)
            {
                message = invalid;
                return false;
            }
            var budget = Session.BudgetMessage(Draft.Type);
            if (budget != null)
            {
                message = budget;
                return false;
            }
            int dup = Session.DuplicateOf(Draft);
            int cost = QuestionEngine.Cost(Draft.Type);
            message = dup >= 0
                ? "Kjo pyetje u bë te #" + dup + " dhe nuk sjell informacion të ri. Kostoja " + cost + "."
                : "Gati · kostoja " + cost + " · mbeten " + Session.Remaining;
            return true;
        }

        public void Ask()
        {
            string message;
            if (!CanAsk(out message))
            {
                Panels.Toast(canvas.transform, message, Theme.Red, 3f);
                return;
            }
            var asked = Draft.Clone();
            var outcome = Session.Ask(asked);
            if (!outcome.Accepted)
            {
                Panels.Toast(canvas.transform, outcome.Message, Theme.Red, 3f);
                if (outcome.BudgetExhausted) OpenAccusation();
                RefreshAll();
                return;
            }
            LastOutcome = outcome;
            if (sound != null) sound.Question(outcome); // zëri i pyetjes + kontradiktë / i vërtetuar
            // I dyshuari që u pyet përgjigjet: flet sa e gjatë është përgjigjja, tund kokën për Po / Jo
            // dhe kthehet nga detektivi (ose nga kamera në pamjen nga lart).
            string answer = outcome.Statement != null ? outcome.Statement.Text : null;
            Vector3? face = null;
            if (rig != null && rig.Mode != CameraMode.Overview) face = rig.FpPosition;
            else if (Camera.main != null) face = Camera.main.transform.position;
            foreach (var res in villa.GetComponentsInChildren<ResidentFigure>())
                if (res.Suspect == asked.Suspect && res.Figure != null) res.Figure.Answer(answer, face);
            var step = CurrentTutorialStep;
            if (step != null && step.Fill != null && step.Fill.Key == asked.Key) TutorialIndex++;
            if (asked.Time >= 0) currentTime = asked.Time;
            timeline.Select(currentTime, false);
            BuildTopBar();
            BuildHud();
            board.Refresh(currentTime, Truth);
            if (showRight)
            {
                BuildTabs();
                RebuildRight(true);
            }
            BuildRoomCard();
            progressiveRules.OnQuestionAsked(outcome);
            FTUEController.NotifyAction(TutorialAskKey(asked));
            if (outcome.Conflict != null) Panels.Toast(canvas.transform, "Kontraditë: disa deklarata nuk mund të jenë të gjitha të vërteta.", Theme.Red, 3f);
            if (outcome.BudgetExhausted)
            {
                Panels.Toast(canvas.transform, "Buxheti mbaroi. Duhet të akuzosh.", Theme.Gold, 3.5f);
                OpenAccusation();
            }
        }

        public void SetTime(int t)
        {
            currentTime = Mathf.Clamp(t, 0, caseDef.T - 1);
            timeline.Select(currentTime, false);
            board.Refresh(currentTime, Truth);
            BuildHud();
            BuildRoomCard();
        }

        void OnRoomClicked(int r)
        {
            selectedRoom = selectedRoom == r ? -1 : r;
            villa.SelectRoom(selectedRoom);
            BuildRoomCard();
            if (r >= 0) FTUEController.NotifyAction("room_clicked");
            if (r >= 0 && selectedRoom == r) FTUEController.NotifyAction("room_clicked:" + caseDef.Rooms[r].Id);
        }

        // ==================== FORENSIKA (Karta 5) ====================
        public void ToggleVision()
        {
            if (forensics == null) return;
            forensics.SetVision(!forensics.VisionOn);
            BuildHud();
        }

        public void ExamineObject(int id)
        {
            if (Session == null || objectsUi == null) return;
            var o = Forensics.Object(caseDef, id);
            if (o == null) return;
            var outcome = Session.ExamineObject(id);
            if (!outcome.Accepted)
            {
                Panels.Toast(canvas.transform, outcome.Message, Theme.Red, 3f);
                return;
            }
            objectsUi.ShowCloseUp(o, outcome);
            AfterForensicChange(outcome);
        }

        public void CollectPrint(int id)
        {
            if (Session == null || !Session.CollectPrint(id)) return;
            var p = Forensics.Print(caseDef, id);
            Panels.Toast(canvas.transform, Forensics.PrintLabel(caseDef, p) + " u mblodh · Pa analizuar", new Color(0.62f, 0.52f, 1f), 2.5f);
            RefreshAll();
        }

        public void SendToLab()
        {
            if (lab == null) return;
            int n = lab.Send();
            if (n == 0)
            {
                Panels.Toast(canvas.transform, "Nuk ka gjurmë të reja për laboratorin. Mblidhi me Vizionin Forensik.", Theme.Text, 3f);
                return;
            }
            Panels.Toast(canvas.transform, n + (n == 1 ? " gjurmë u dërgua" : " gjurmë u dërguan") + " në laborator. Rezultati vjen pas " + LabController.Format(caseDef.LabSeconds) + ".", new Color(0.62f, 0.52f, 1f), 3.5f);
            progressiveRules.OnForensic("lab_sent");
            RefreshAll();
        }

        public void OnLabResult(AskOutcome outcome)
        {
            if (outcome == null) return;
            string extra = "";
            if (outcome.NewlyCleared.Count > 0)
            {
                var names = new List<string>();
                foreach (var k in outcome.NewlyCleared) names.Add(caseDef.Suspects[k].Def);
                extra = " " + QuestionEngine.JoinNames(names) + (names.Count > 1 ? " dolën" : " doli") + " jashtë dyshimit.";
            }
            Panels.Toast(canvas.transform, outcome.Message + extra, new Color(0.72f, 0.62f, 1f), 5f);
            if (sound != null) sound.Outcome(outcome, 1.2f); // pas zilës së laboratorit
            AfterForensicChange(outcome);
        }

        void AfterForensicChange(AskOutcome outcome)
        {
            if (outcome != null && outcome.Conflict != null) progressiveRules.OnForensic("fact_conflict");
            if (outcome != null && outcome.Changes.Count > 0) board.Refresh(currentTime, Truth);
            RefreshAll();
        }

        public void OpenEvidence()
        {
            tab = 1;
            ToggleRight(true);
            if (rightScroll != null) rightScroll.verticalNormalizedPosition = 1f;
        }

        void ShowOverlay(int kind)
        {
            UI.Clear(overlayRoot);
            overlayKind = kind;
            var shade = Panels.Overlay(overlayRoot, "Shade");
            if (kind == 1) panels.Brief(shade);
            else if (kind == 2) panels.Accusation(shade);
            else if (kind == 3) Panels.HowTo(shade, CloseOverlay);
            else if (kind == 4) panels.EndScreen(shade);
            else if (kind == 5) CaseFile.Build(shade, caseDef, CloseOverlay);
        }

        // Butoni «Shiko rastin» në shiritin e sipërm.
        public void ShowCaseFile()
        {
            ShowOverlay(5);
        }

        public void CloseOverlay()
        {
            overlayKind = 0;
            UI.Clear(overlayRoot);
        }

        void ShowBrief()
        {
            if (runTutorial)
            {
                ShowOverlay(1);
                FTUEController.StartCard1(this);
                return;
            }
            if (IntroVideo.ShouldShow() && caseDef.CardNumber <= 1)
            {
                var iv = gameObject.AddComponent<IntroVideo>();
                iv.Play(canvas.transform, caseDef, () =>
                {
                    if (iv != null) Destroy(iv);
                    ShowOverlay(1);
                });
            }
            else
            {
                ShowOverlay(1);
            }
        }

        void ShowHowTo()
        {
            ShowOverlay(3);
        }

        public void EnterCase()
        {
            Session.Begin();
            CloseOverlay();
            RefreshAll();
            if (caseDef.HasForensics) progressiveRules.OnForensic("forensics_start");
            FTUEController.NotifyAction("brief_enter");
        }

        public void OpenAccusation()
        {
            if (Session.IsOver) return;
            Session.StartAccusation();
            if (AccTime < 0 && caseDef.CrimeTimeKnown) AccTime = -1;
            ShowOverlay(2);
            FTUEController.NotifyAction("accusation_opened");
        }

        public void CancelAccusation()
        {
            Session.CancelAccusation();
            CloseOverlay();
        }

        public void SetAccusation(int person, int room, int time)
        {
            bool newPerson = person != AccPerson, newRoom = room != AccRoom, newTime = time != AccTime;
            AccPerson = person;
            AccRoom = room;
            AccTime = time;
            ShowOverlay(2);
            if (newPerson && person >= 0) FTUEController.NotifyAction("acc_person:" + caseDef.Suspects[person].Id);
            if (newRoom && room >= 0) FTUEController.NotifyAction("acc_room:" + caseDef.Rooms[room].Id);
            if (newTime && time >= 0) FTUEController.NotifyAction("acc_time:" + time);
        }

        public void SubmitAccusation()
        {
            var o = Session.Accuse(AccPerson, AccRoom, AccTime);
            if (!o.Accepted)
            {
                Panels.Toast(canvas.transform, o.Message, Theme.Gold, 3f);
                ShowOverlay(2);
                return;
            }
            CloseOverlay();
            if (sound != null) sound.Accusation(o.Verdict.Won); // fitore / humbje
            if (o.Verdict.Won && caseDef.CardNumber > 0) AlibiFlow.RecordWin(caseDef.CardNumber, Session.Stars);
            currentTime = caseDef.CrimeTime;
            tab = 0;
            selectedRoom = o.Verdict.Won ? caseDef.CrimeRoom : caseDef.Truth[AccPerson][caseDef.CrimeTime];
            villa.SelectRoom(selectedRoom);
            timeline.Select(currentTime, false);
            showDeduction = true;
            deductionPanel.gameObject.SetActive(true);
            showRight = true;
            rightOverlayRoot.gameObject.SetActive(true);
            RefreshAll();
            rightScroll.verticalNormalizedPosition = 1f;
            FTUEController.NotifyAction("accused");
            // Ekrani i fundit: fitore ose humbje, me butonat e vazhdimit. Raporti i plotë
            // është tashmë në panelin e djathtë dhe duket kur mbyllet ky ekran.
            // Gjatë tutorialit nuk hapet, që hapat e fundit të mos bllokohen.
            if (!FTUEController.IsRunning) ShowOverlay(4);
            else Panels.Toast(canvas.transform, o.Verdict.Won ? "Rasti u zgjidh." : "LOST: akuza ra. Shiko kufizimin që e përjashtonte.", o.Verdict.Won ? Theme.Gold : Theme.Red, 3.5f);
        }

        public void Restart()
        {
            CloseOverlay(); // nese ishte hapur ekrani i fundit
            if (sound != null) sound.ResetRound();
            StartSession(true);
            Session.Begin();
            RefreshAll();
        }

        public void AfterResult()
        {
            if (Session.Phase == Phase.Won && caseDef.CardNumber > 0)
            {
                // Pas fitores luhet kalimi i historise, jo menyja
                var beat = StoryData.AfterCard(caseDef.CardNumber);
                if (beat != null)
                {
                    AlibiFlow.PlayStory(beat);
                    return;
                }
                if (caseDef.CardNumber < AlibiFlow.LastCard)
                {
                    AlibiFlow.StartCase(LevelCards.Card(caseDef.CardNumber + 1));
                    return;
                }
            }
            string note = Session.Phase == Phase.Won ? caseDef.Title + " u zgjidh me " + Session.Stars + (Session.Stars == 1 ? " yll." : " yje.") : null;
            AlibiFlow.ToMenu(note);
        }

        public void ExitToMenu()
        {
            string note = null;
            if (!Session.IsOver && Session.Statements.Count > 0)
            {
                Session.Abandon();
                note = "Rasti u braktis pa akuzë (ABANDONED): pa yje. Mund ta rifillosh me të njëjtin seed (" + caseDef.Seed + ").";
            }
            else if (Session.IsOver && Session.Phase == Phase.Won)
            {
                note = caseDef.Title + " u zgjidh me " + Session.Stars + (Session.Stars == 1 ? " yll." : " yje.");
            }
            AlibiFlow.ToMenu(note);
        }
    }

    public sealed class PlayerWalkAnimator : MonoBehaviour
    {
        Transform model, legL, legR, armL, armR;
        Vector3 lastPos;
        float phase;
        float moveAmount;

        public void Setup(Transform modelRoot)
        {
            model = modelRoot;
            legL = Group("LegL", new Vector3(-0.11f, 0.80f, 0f), "ThighL", "KneeL", "ShinL", "CalfL", "AnkleL", "FootL", "SoleL");
            legR = Group("LegR", new Vector3(0.11f, 0.80f, 0f), "ThighR", "KneeR", "ShinR", "CalfR", "AnkleR", "FootR", "SoleR");
            armL = Group("ArmL", new Vector3(-0.28f, 1.32f, 0f), "UpperArmL", "ElbowL", "ForearmL", "WristL", "HandL", "ThumbL");
            armR = Group("ArmR", new Vector3(0.28f, 1.32f, 0f), "UpperArmR", "ElbowR", "ForearmR", "WristR", "HandR", "ThumbR");
            lastPos = transform.position;
        }

        Transform Group(string name, Vector3 pivot, params string[] parts)
        {
            var p = new GameObject(name).transform;
            p.SetParent(model, false);
            p.localPosition = pivot;
            foreach (var n in parts)
            {
                var t = model.Find(n);
                if (t != null) t.SetParent(p, true);
            }
            return p;
        }

        void OnEnable()
        {
            lastPos = transform.position;
        }

        void Update()
        {
            if (model == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            var delta = transform.position - lastPos;
            delta.y = 0f;
            lastPos = transform.position;
            float speed = delta.magnitude / dt;
            if (speed > 30f) speed = 0f;

            moveAmount = Mathf.MoveTowards(moveAmount, Mathf.Clamp01(speed / 3f), dt * 6f);
            if (moveAmount > 0.01f) phase += dt * (5f + speed * 0.9f);

            float s = Mathf.Sin(phase) * moveAmount;
            legL.localRotation = Quaternion.Euler(s * 32f, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-s * 32f, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-s * 26f, 0f, 0f);
            armR.localRotation = Quaternion.Euler(s * 26f, 0f, 0f);
            model.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(phase)) * 0.05f * moveAmount, 0f);
        }
    }
}
