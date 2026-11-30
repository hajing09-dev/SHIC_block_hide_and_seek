#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;
using SHIC.Core;
using SHIC.Hider;
using SHIC.Seeker;
using SHIC.UI;

namespace SHIC.EditorTools
{
    /// <summary>
    /// 프로토타입 플레이에 필요한 공통 UI와 역할별 HUD를 현재 씬에 자동 생성한다.
    /// </summary>
    public static class PrototypeUIBuilder
    {
        private const string CanvasName = "[SHIC_Ingame_UI]";
        private static readonly Color PanelColor = SeekUI.Surface;
        private static readonly Color Cyan = SeekUI.Accent;
        private static readonly Color Red = new Color(1f, 0.12f, 0.12f, 1f);
        private static readonly Color Amber = new Color(1f, 0.72f, 0.08f, 1f);
        private static TMP_FontAsset cachedFontAsset;

        [MenuItem("Tools/SHIC Block Hunt/Build Ingame UI Canvas")]
        public static void BuildIngameUICanvas()
        {
            // Booth UI is owned by its persistent session; adding a scene Canvas duplicates it.
            if (Object.FindFirstObjectByType<BoothBootstrap>(FindObjectsInactive.Include) != null ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == BoothSessionFlow.GameScene)
            {
                Debug.Log("[PrototypeUIBuilder] Booth UI is generated automatically by BoothSessionUI. Play MainMenu; no Canvas rebuild is needed.");
                return;
            }
            bool networkScene = Object.FindFirstObjectByType<NetworkHuntRound>(FindObjectsInactive.Include) != null;
            if (networkScene)
            {
                Debug.Log("[PrototypeUIBuilder] Network game scenes use the shared SEEK HUD at runtime. No additional Canvas is needed; start booth maps from MainMenu.");
                return;
            }
            Canvas existingCanvas = FindNamedCanvas();
            if (existingCanvas != null)
            {
                bool rebuild = EditorUtility.DisplayDialog(
                    "SHIC Ingame UI",
                    $"'{CanvasName}' Canvas가 이미 존재합니다. 기존 Canvas를 제거하고 다시 생성할까요?",
                    "재생성",
                    "취소");
                if (!rebuild) return;
            }

            if (!ConfirmTextMeshProResources()) return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Build SHIC Ingame UI");
            int undoGroup = Undo.GetCurrentGroup();

            if (existingCanvas != null)
            {
                Undo.DestroyObjectImmediate(existingCanvas.gameObject);
            }

            Canvas canvas = CreateCanvas();
            EnsureEventSystem();
            CreateCrosshair(canvas.transform);

            SeekerController seeker = Object.FindFirstObjectByType<SeekerController>(FindObjectsInactive.Include);
            HiderController hider = FindPlayableHider();

            SeekerHUD seekerHUD = CreateSeekerHUD(canvas, seeker);
            HiderHUD hiderHUD = CreateHiderHUD(canvas, hider);
            ConnectRoleSwitchManager(hiderHUD, seekerHUD, hider, seeker);
            CreateMobileTouchControls(canvas);

            Selection.activeGameObject = canvas.gameObject;
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Undo.CollapseUndoOperations(undoGroup);

            Debug.Log("[PrototypeUIBuilder] 인게임 Canvas, EventSystem, SeekerHUD, HiderHUD 생성 및 참조 연결 완료.");
        }

        private static Canvas CreateCanvas()
        {
            GameObject canvasObject = CreateUIObject(
                CanvasName,
                null,
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        private static void EnsureEventSystem()
        {
            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (eventSystem != null) return;

            GameObject eventObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(eventObject, "Create EventSystem");
        }

        private static void CreateCrosshair(Transform canvasTransform)
        {
            GameObject root = CreateUIObject("Crosshair", canvasTransform);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            SetRect(rootRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));

            Image horizontal = CreateImage("Horizontal", root.transform, Color.white);
            SetRect(horizontal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 2f));

            Image vertical = CreateImage("Vertical", root.transform, Color.white);
            SetRect(vertical.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 30f));

            Image center = CreateImage("CenterDot", root.transform, Cyan);
            SetRect(center.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 5f));
        }

        private static SeekerHUD CreateSeekerHUD(Canvas canvas, SeekerController seeker)
        {
            GameObject panel = CreateUIObject("SeekerHUD", canvas.transform, typeof(SeekerHUD));
            Stretch(panel.GetComponent<RectTransform>());
            SeekerHUD hud = panel.GetComponent<SeekerHUD>();

            Image topBar = CreateImage("TopStatusBar", panel.transform, PanelColor);
            SetRect(topBar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(780f, 86f));

            Slider batterySlider = CreateSlider("BatteryGauge", topBar.transform, out Image batteryFill, Cyan);
            SetRect(batterySlider.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-70f, 13f), new Vector2(470f, 22f));

            TextMeshProUGUI batteryTime = CreateText("BatteryTime", topBar.transform, "03:00", 27f, TextAlignmentOptions.Center, Color.white);
            SetRect(batteryTime.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(230f, 13f), new Vector2(120f, 38f));

            TextMeshProUGUI hiderCount = CreateText("HiderCount", topBar.transform, "TARGET ROBOTS: 0 / 0", 22f, TextAlignmentOptions.Center, Cyan);
            SetRect(hiderCount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -23f), new Vector2(520f, 34f));

            TextMeshProUGUI overheat = CreateText("OverheatWarning", panel.transform, "OVERHEATED!", 52f, TextAlignmentOptions.Center, Red);
            overheat.fontStyle = FontStyles.Bold;
            SetRect(overheat.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(520f, 80f));
            overheat.gameObject.SetActive(false);

            Image lowBatteryOverlay = CreateImage("LowBatteryGlitchOverlay", panel.transform, new Color(0.8f, 0f, 0.08f, 0.16f));
            Stretch(lowBatteryOverlay.rectTransform);
            lowBatteryOverlay.gameObject.SetActive(false);

            SoundRadarUI radar = CreateSoundRadar(panel.transform, canvas, seeker);

            SerializedObject hudSO = new SerializedObject(hud);
            SetObjectReference(hudSO, "batterySlider", batterySlider);
            SetObjectReference(hudSO, "batteryFillImage", batteryFill);
            SetObjectReference(hudSO, "batteryTimerText", batteryTime);
            SetObjectReference(hudSO, "overheatWarningUI", overheat.gameObject);
            SetObjectReference(hudSO, "hiderCountText", hiderCount);
            SetObjectReference(hudSO, "lowBatteryGlitchOverlay", lowBatteryOverlay.gameObject);
            SetObjectReference(hudSO, "seekerController", seeker);
            hudSO.ApplyModifiedProperties();

            return hud;
        }

        private static SoundRadarUI CreateSoundRadar(Transform parent, Canvas canvas, SeekerController seeker)
        {
            GameObject radarObject = CreateUIObject("SoundRadar", parent, typeof(SoundRadarUI));
            Stretch(radarObject.GetComponent<RectTransform>());
            SoundRadarUI radar = radarObject.GetComponent<SoundRadarUI>();

            GameObject indicatorRoot = CreateUIObject("SoundDirectionPing", radarObject.transform, typeof(CanvasGroup));
            RectTransform indicatorRect = indicatorRoot.GetComponent<RectTransform>();
            SetRect(indicatorRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 90f));

            Image stem = CreateImage("ArrowStem", indicatorRoot.transform, Cyan);
            SetRect(stem.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -7f), new Vector2(9f, 38f));

            Image arrow = CreateImage("ArrowHead", indicatorRoot.transform, Cyan);
            SetRect(arrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(34f, 34f));
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            TextMeshProUGUI distance = CreateText("Distance", indicatorRoot.transform, "--m", 20f, TextAlignmentOptions.Center, Cyan);
            SetRect(distance.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -42f), new Vector2(100f, 28f));

            Camera seekerCamera = seeker != null ? seeker.GetComponentInChildren<Camera>(true) : null;
            SerializedObject radarSO = new SerializedObject(radar);
            SetObjectReference(radarSO, "seekerController", seeker);
            SetObjectReference(radarSO, "seekerCamera", seekerCamera);
            SetObjectReference(radarSO, "canvasRect", canvas.transform as RectTransform);
            SetObjectReference(radarSO, "indicatorRoot", indicatorRect);
            SetObjectReference(radarSO, "directionIndicator", arrow);
            SetObjectReference(radarSO, "indicatorCanvasGroup", indicatorRoot.GetComponent<CanvasGroup>());
            SetObjectReference(radarSO, "distanceText", distance);
            radarSO.ApplyModifiedProperties();

            return radar;
        }

        private static HiderHUD CreateHiderHUD(Canvas canvas, HiderController hider)
        {
            GameObject panel = CreateUIObject("HiderHUD", canvas.transform, typeof(HiderHUD));
            Stretch(panel.GetComponent<RectTransform>());
            HiderHUD hud = panel.GetComponent<HiderHUD>();

            Image statusPanel = CreateImage("MorphStatusPanel", panel.transform, PanelColor);
            SetRect(statusPanel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-190f, 125f), new Vector2(340f, 210f));

            Image morphBackground = CreateImage("MorphCooldownBackground", statusPanel.transform, new Color(0.08f, 0.15f, 0.2f, 1f));
            SetRect(morphBackground.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(70f, 15f), new Vector2(104f, 104f));

            Image morphFill = CreateImage("MorphCooldownFill", morphBackground.transform, Cyan);
            Stretch(morphFill.rectTransform, 7f);
            morphFill.type = Image.Type.Filled;
            morphFill.fillMethod = Image.FillMethod.Radial360;
            morphFill.fillOrigin = (int)Image.Origin360.Top;
            morphFill.fillClockwise = false;
            morphFill.fillAmount = 0f;

            TextMeshProUGUI morphLabel = CreateText("MorphLabel", morphBackground.transform, "MORPH", 15f, TextAlignmentOptions.Center, Color.white);
            Stretch(morphLabel.rectTransform);

            TextMeshProUGUI propName = CreateText("CurrentPropName", statusPanel.transform, "DISGUISE: DEFAULT ROBOT", 21f, TextAlignmentOptions.Left, Color.white);
            SetRect(propName.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(145f, 54f), new Vector2(230f, 32f));

            TextMeshProUGUI precisionTokens = CreateText("PrecisionTokens", statusPanel.transform, "[E] PRECISION MORPH: ◆ ◆ (2/2)", 18f, TextAlignmentOptions.Left, Cyan);
            SetRect(precisionTokens.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(145f, 22f), new Vector2(230f, 28f));

            TextMeshProUGUI lockIcon = CreateText("LockModeIndicator", statusPanel.transform, "LOCKED", 23f, TextAlignmentOptions.Center, Amber);
            lockIcon.fontStyle = FontStyles.Bold;
            SetRect(lockIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(205f, -10f), new Vector2(150f, 32f));

            Slider lockRisk = CreateSlider("LockRiskGauge", statusPanel.transform, out Image lockFill, Red);
            SetRect(lockRisk.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(205f, -44f), new Vector2(200f, 18f));
            lockIcon.gameObject.SetActive(false);
            lockRisk.gameObject.SetActive(false);

            Image capturedOverlay = CreateImage("CapturedOverlay", panel.transform, new Color(0.02f, 0.25f, 0.38f, 0.78f));
            Stretch(capturedOverlay.rectTransform);
            TextMeshProUGUI capturedText = CreateText("CapturedText", capturedOverlay.transform, "ROBOT CAPTURED\nSYSTEM STUNNED", 56f, TextAlignmentOptions.Center, Color.white);
            Stretch(capturedText.rectTransform);
            capturedText.fontStyle = FontStyles.Bold;
            capturedOverlay.gameObject.SetActive(false);

            PropMorpher morpher = hider != null ? hider.GetComponent<PropMorpher>() : null;
            SerializedObject hudSO = new SerializedObject(hud);
            SetObjectReference(hudSO, "hiderController", hider);
            SetObjectReference(hudSO, "propMorpher", morpher);
            SetObjectReference(hudSO, "morphCooldownImage", morphFill);
            SetObjectReference(hudSO, "currentPropText", propName);
            SetObjectReference(hudSO, "precisionTokensText", precisionTokens);
            SetObjectReference(hudSO, "lockModeIndicator", lockIcon.gameObject);
            SetObjectReference(hudSO, "lockRiskSlider", lockRisk);
            SetObjectReference(hudSO, "lockRiskFill", lockFill);
            SetObjectReference(hudSO, "capturedOverlay", capturedOverlay.gameObject);
            hudSO.ApplyModifiedProperties();

            return hud;
        }

        private static MobileTouchControls CreateMobileTouchControls(Canvas canvas)
        {
            GameObject controlsObject = CreateUIObject("MobileTouchControls", canvas.transform, typeof(MobileTouchControls));
            Stretch(controlsObject.GetComponent<RectTransform>());
            MobileTouchControls controls = controlsObject.GetComponent<MobileTouchControls>();

            GameObject visualRoot = CreateUIObject("ControlsVisualRoot", controlsObject.transform);
            Stretch(visualRoot.GetComponent<RectTransform>());

            Image lookArea = CreateImage("LookDragArea", visualRoot.transform, new Color(0f, 0f, 0f, 0.002f));
            SetRect(lookArea.rectTransform, new Vector2(0.45f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            lookArea.raycastTarget = true;

            Image movementArea = CreateImage("MovementJoystick", visualRoot.transform, new Color(0.04f, 0.12f, 0.16f, 0.55f));
            SetRect(movementArea.rectTransform, Vector2.zero, Vector2.zero, new Vector2(170f, 170f), new Vector2(230f, 230f));
            movementArea.raycastTarget = true;

            Image joystickKnob = CreateImage("JoystickKnob", movementArea.transform, new Color(0.2f, 0.85f, 1f, 0.8f));
            SetRect(joystickKnob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));

            GameObject hiderPanel = CreateUIObject("HiderMobileActions", visualRoot.transform);
            Stretch(hiderPanel.GetComponent<RectTransform>());
            RectTransform randomButton = CreateTouchButton("RandomMorphButton", hiderPanel.transform, "R\nRANDOM", Cyan, new Vector2(-245f, 225f), new Vector2(130f, 105f));
            RectTransform precisionButton = CreateTouchButton("PrecisionMorphButton", hiderPanel.transform, "E\nTARGET", Amber, new Vector2(-105f, 245f), new Vector2(130f, 105f));
            RectTransform lockButton = CreateTouchButton("LockButton", hiderPanel.transform, "Q\nLOCK", new Color(0.55f, 0.65f, 1f, 1f), new Vector2(-245f, 105f), new Vector2(120f, 90f));
            RectTransform hiderJumpButton = CreateTouchButton("HiderJumpButton", hiderPanel.transform, "JUMP", Color.white, new Vector2(-105f, 115f), new Vector2(130f, 90f));

            GameObject seekerPanel = CreateUIObject("SeekerMobileActions", visualRoot.transform);
            Stretch(seekerPanel.GetComponent<RectTransform>());
            RectTransform shockButton = CreateTouchButton("ShockButton", seekerPanel.transform, "SHOCK\nFIRE", Red, new Vector2(-115f, 125f), new Vector2(175f, 150f));
            RectTransform zoomButton = CreateTouchButton("ZoomButton", seekerPanel.transform, "ZOOM", Cyan, new Vector2(-285f, 115f), new Vector2(130f, 90f));
            RectTransform focusButton = CreateTouchButton("FocusButton", seekerPanel.transform, "FOCUS\nHEARING", Amber, new Vector2(-285f, 220f), new Vector2(140f, 90f));
            RectTransform seekerJumpButton = CreateTouchButton("SeekerJumpButton", seekerPanel.transform, "JUMP", Color.white, new Vector2(-115f, 295f), new Vector2(130f, 82f));
            seekerPanel.SetActive(false);

            RoleSwitchManager roleManager = Object.FindFirstObjectByType<RoleSwitchManager>(FindObjectsInactive.Include);
            SerializedObject controlsSO = new SerializedObject(controls);
            SetObjectReference(controlsSO, "controlsVisualRoot", visualRoot);
            SetObjectReference(controlsSO, "movementArea", movementArea.rectTransform);
            SetObjectReference(controlsSO, "joystickKnob", joystickKnob.rectTransform);
            SetObjectReference(controlsSO, "lookArea", lookArea.rectTransform);
            SetObjectReference(controlsSO, "hiderActionsPanel", hiderPanel);
            SetObjectReference(controlsSO, "seekerActionsPanel", seekerPanel);
            SetObjectReference(controlsSO, "roleSwitchManager", roleManager);
            SetObjectReference(controlsSO, "randomMorphButton", randomButton);
            SetObjectReference(controlsSO, "precisionMorphButton", precisionButton);
            SetObjectReference(controlsSO, "lockButton", lockButton);
            SetObjectReference(controlsSO, "hiderJumpButton", hiderJumpButton);
            SetObjectReference(controlsSO, "shockButton", shockButton);
            SetObjectReference(controlsSO, "zoomButton", zoomButton);
            SetObjectReference(controlsSO, "focusButton", focusButton);
            SetObjectReference(controlsSO, "seekerJumpButton", seekerJumpButton);
            controlsSO.ApplyModifiedProperties();

            return controls;
        }

        private static RectTransform CreateTouchButton(
            string name,
            Transform parent,
            string label,
            Color color,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            Image button = CreateImage(name, parent, new Color(color.r, color.g, color.b, 0.78f));
            SetRect(button.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), anchoredPosition, size);
            button.raycastTarget = true;

            TextMeshProUGUI text = CreateText("Label", button.transform, label, 19f, TextAlignmentOptions.Center, Color.white);
            Stretch(text.rectTransform, 5f);
            text.fontStyle = FontStyles.Bold;
            return button.rectTransform;
        }

        private static void ConnectRoleSwitchManager(
            HiderHUD hiderHUD,
            SeekerHUD seekerHUD,
            HiderController hider,
            SeekerController seeker)
        {
            RoleSwitchManager roleManager = Object.FindFirstObjectByType<RoleSwitchManager>(FindObjectsInactive.Include);
            if (roleManager == null)
            {
                Debug.LogWarning("[PrototypeUIBuilder] 씬에 RoleSwitchManager가 없어 HUD 참조 자동 연결을 건너뜁니다.");
                return;
            }

            SerializedObject roleSO = new SerializedObject(roleManager);
            SetObjectReference(roleSO, "hiderController", hider);
            SetObjectReference(roleSO, "seekerController", seeker);
            SetObjectReference(roleSO, "hiderCamera", hider != null ? hider.GetComponentInChildren<Camera>(true) : null);
            SetObjectReference(roleSO, "seekerCamera", seeker != null ? seeker.GetComponentInChildren<Camera>(true) : null);
            SetObjectReference(roleSO, "hiderHUD", hiderHUD);
            SetObjectReference(roleSO, "seekerHUD", seekerHUD);
            roleSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(roleManager);
        }

        private static HiderController FindPlayableHider()
        {
            HiderController[] hiders = Object.FindObjectsByType<HiderController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (HiderController hider in hiders)
            {
                if (hider.GetComponent<HiderDummy>() == null)
                {
                    return hider;
                }
            }
            return null;
        }

        private static Canvas FindNamedCanvas()
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas canvas in canvases)
            {
                if (canvas.gameObject.name == CanvasName)
                {
                    return canvas;
                }
            }
            return null;
        }

        private static Slider CreateSlider(string name, Transform parent, out Image fillImage, Color fillColor)
        {
            GameObject sliderObject = CreateUIObject(name, parent, typeof(Slider));
            Slider slider = sliderObject.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;

            Image background = CreateImage("Background", sliderObject.transform, new Color(0.05f, 0.1f, 0.13f, 0.95f));
            Stretch(background.rectTransform);

            GameObject fillArea = CreateUIObject("Fill Area", sliderObject.transform);
            Stretch(fillArea.GetComponent<RectTransform>(), 4f);
            fillImage = CreateImage("Fill", fillArea.transform, fillColor);
            Stretch(fillImage.rectTransform);

            slider.fillRect = fillImage.rectTransform;
            return slider;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string value,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color)
        {
            GameObject textObject = CreateUIObject(name, parent, typeof(TextMeshProUGUI));
            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_FontAsset fontAsset = GetDefaultFontAsset();
            if (fontAsset != null)
            {
                text.font = fontAsset;
            }
            return text;
        }

        private static bool ConfirmTextMeshProResources()
        {
            if (GetDefaultFontAsset() != null) return true;

            bool continueWithoutFont = EditorUtility.DisplayDialog(
                "TMP 기본 설정 필요",
                "TMP Essential Resources가 없습니다.\n\n" +
                "Unity 메뉴에서 'Window > TextMeshPro > Import TMP Essential Resources'를 먼저 실행하는 것을 권장합니다.\n\n" +
                "폰트 없이 Canvas 생성을 계속할까요?",
                "그래도 생성",
                "취소");

            if (continueWithoutFont)
            {
                Debug.LogWarning("[PrototypeUIBuilder] TMP 기본 폰트 없이 UI를 생성합니다. TMP Essential Resources 설정 후 폰트를 연결해 주세요.");
            }

            return continueWithoutFont;
        }

        private static TMP_FontAsset GetDefaultFontAsset()
        {
            if (cachedFontAsset != null) return cachedFontAsset;

            if (TMP_Settings.instance != null)
            {
                cachedFontAsset = TMP_Settings.defaultFontAsset;
            }

            if (cachedFontAsset == null)
            {
                cachedFontAsset = FindAnyTMPFontAsset();
            }

            return cachedFontAsset;
        }

        private static TMP_FontAsset FindAnyTMPFontAsset()
        {
            string[] fontGuids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            foreach (string guid in fontGuids)
            {
                TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (fontAsset != null)
                {
                    return fontAsset;
                }
            }
            return null;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            GameObject imageObject = CreateUIObject(name, parent, typeof(Image));
            Image image = imageObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static GameObject CreateUIObject(string name, Transform parent, params System.Type[] extraComponents)
        {
            System.Type[] components = new System.Type[extraComponents.Length + 1];
            components[0] = typeof(RectTransform);
            for (int i = 0; i < extraComponents.Length; i++)
            {
                components[i + 1] = extraComponents[i];
            }

            GameObject gameObject = new GameObject(name, components);
            Undo.RegisterCreatedObjectUndo(gameObject, $"Create {name}");
            if (parent != null)
            {
                gameObject.transform.SetParent(parent, false);
                gameObject.layer = parent.gameObject.layer;
            }
            else
            {
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) gameObject.layer = uiLayer;
            }
            return gameObject;
        }

        private static void SetRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = (anchorMin + anchorMax) * 0.5f;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static void SetObjectReference(SerializedObject serializedObject, string propertyName, Object value)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property != null)
            {
                property.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"[PrototypeUIBuilder] 직렬화 필드 '{propertyName}'을(를) 찾지 못했습니다.");
            }
        }
    }
}
#endif
