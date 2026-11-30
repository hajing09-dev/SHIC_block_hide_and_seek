using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using SHIC.Core;
using static SHIC.UI.SeekUI;

namespace SHIC.UI
{
    public class NetworkHuntHUD : MonoBehaviour
    {
        [SerializeField] private bool forceShowOnPC;
        private Text role, timeLabel, timer, battery, alive, detail, hints, phase, resultTitle, resultCopy;
        private Text networkStatus, copyTarget, blindCountdown;
        private RectTransform aimOverlay, top, actionAnchor, moveStick, keyboardStrip;
        private RectTransform menuCard, developerCard, resultCard, capturedCard, blindCard;
        private NetworkHuntDebugOverlay debugOverlay;
        private SeekSettingsView settings;
        private Button debugButton, morphDebugButton, touchDebugButton, random, copy, locked, fire, lobbyButton;
        private Image batteryFill, batteryCard, roleBadge, lowBattery, detailCard, hintCard, clockCard, aliveCard;
        private Image menuGlass, noticeGlass, keyboardGlass, stickGlass, knobGlass, lockIcon;
        private Text randomBadge, copyBadge, fireBadge;
        private readonly List<Image> secondaryActions = new List<Image>();
        private readonly List<Image> primaryActions = new List<Image>();
        private float nextNetworkSample, sampleDuration, nextRosterSample;
        private int sampleFrames;
        private GameObject touch, hiderActions, seekerActions, menu, result, legacyLobby, seekerBlind, capturedPanel;
        private NetworkHuntPlayer previous;
        private Camera overview;
        private UniversalAdditionalCameraData lensCamera;
        private CameraOverrideOption previousColorOption;
        private bool? touchOverride;
        private NetworkHuntPlayer Local => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient &&
            NetworkManager.Singleton.LocalClient?.PlayerObject != null
            ? NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkHuntPlayer>() : null;
        private bool TouchMode => SeekPreferences.Mobile || (touchOverride ?? forceShowOnPC);

        private void Start()
        {
            debugOverlay = gameObject.AddComponent<NetworkHuntDebugOverlay>();
            SeekPreferences.ApplyAudio();
            BuildTouch();
            BuildStatus();
            BuildPreparation();
            BuildCaptured();
            BuildMenu();
            BuildResult();

            legacyLobby = Overlay("StandaloneTestLobby");
            var card = Card(legacyLobby.transform, "TestLobbyCard", Vector2.zero, new Vector2(720, 258), worldLens: true);
            Title(card, "네트워크 테스트", new Vector2(0, 78), new Vector2(630, 56), 32);
            Button(card, "준비 / 취소", Center, new Vector2(-152, 0), new Vector2(284, 50), () => Local?.ToggleReady(), true);
            Button(card, "시작 (방장)", Center, new Vector2(152, 0), new Vector2(284, 50), () => NetworkHuntRound.Instance?.StartRound());
            Button(card, "방 나가기", Center, new Vector2(0, -74), new Vector2(224, 44), Leave);
            legacyLobby.SetActive(false);
        }

        private void BuildTouch()
        {
            touch = Stretch(transform, "TouchControls").gameObject;
            var look = Stretch(touch.transform, "LookDrag");
            look.anchorMin = new Vector2(.39f, 0);
            Paint(look, Color.clear, true);
            var drag = look.gameObject.AddComponent<SeekTouchSurface>();
            drag.Kind = SeekTouchSurface.SurfaceKind.Look;
            drag.Changed = delta => Local?.AddTouchLook(delta * .2f);

            moveStick = Rect(touch.transform, "MoveStick", Vector2.zero, new Vector2(113, 111), Vector2.one * 166);
            stickGlass = GlassPanel(moveStick, Color.clear, true, true);
            GlassPanel(Rect(moveStick, "InnerRing", Center, Vector2.zero, Vector2.one * 122), Color.clear, circular: true);
            var knob = Rect(moveStick, "Knob", Center, Vector2.zero, Vector2.one * 70);
            knobGlass = GlassPanel(knob, Glass, circular: true);
            HighlightInk(SeekTouchIcons.Add(knob, SeekTouchIcon.Move, Vector2.zero, 40));
            var joystick = moveStick.gameObject.AddComponent<SeekTouchSurface>();
            joystick.Kind = SeekTouchSurface.SurfaceKind.Stick;
            joystick.Knob = knob;
            joystick.Changed = value => Local?.SetTouchMove(value);

            actionAnchor = Rect(touch.transform, "Actions", new Vector2(1, 0), new Vector2(-28, 30), Vector2.zero);
            hiderActions = Rect(actionAnchor, "HiderActions", Center, Vector2.zero, Vector2.zero).gameObject;
            random = Action(hiderActions.transform, "무작위 변신", SeekTouchIcon.Shuffle, new Vector2(-59, 44), () => Local?.RequestRandomMorph(), true);
            randomBadge = ActionBadge(random.transform);
            copy = Action(hiderActions.transform, "정밀 복제", SeekTouchIcon.Copy, new Vector2(-187, 44), () => Local?.RequestPrecisionMorph());
            copyBadge = ActionBadge(copy.transform);
            locked = Action(hiderActions.transform, "고정", SeekTouchIcon.Lock, new Vector2(-187, 136), () => Local?.RequestLock());
            lockIcon = locked.transform.Find("Icon").GetComponent<Image>();
            Action(hiderActions.transform, "점프", SeekTouchIcon.Jump, new Vector2(-59, 136), () => Local?.RequestJump());

            seekerActions = Rect(actionAnchor, "SeekerActions", Center, Vector2.zero, Vector2.zero).gameObject;
            fire = Action(seekerActions.transform, "전기충격", SeekTouchIcon.Shock, new Vector2(-59, 44), () => Local?.RequestFire(), true);
            fireBadge = ActionBadge(fire.transform);
            var zoom = Rect(seekerActions.transform, "ZoomHold", Center, new Vector2(-187, 44), new Vector2(118, 82));
            secondaryActions.Add(WorldGlass(zoom, Soft, true));
            HighlightInk(SeekTouchIcons.Add(zoom, SeekTouchIcon.Zoom, new Vector2(0, 17), 35));
            HighlightInk(Title(zoom, "확대", new Vector2(0, -10), new Vector2(110, 22), 17, TextAnchor.MiddleCenter));
            HighlightInk(Title(zoom, "길게 누르기", new Vector2(0, -29), new Vector2(110, 16), 13, TextAnchor.MiddleCenter));
            var hold = zoom.gameObject.AddComponent<SeekTouchSurface>();
            hold.Kind = SeekTouchSurface.SurfaceKind.Hold;
            hold.Held = value => Local?.SetTouchZoom(value);
            Action(seekerActions.transform, "점프", SeekTouchIcon.Jump, new Vector2(-59, 136), () => Local?.RequestJump());
        }

        private void BuildStatus()
        {
            top = Stretch(transform, "TopStatus");
            var roleRect = Rect(top, "Role", new Vector2(0, 1), new Vector2(86, -43), new Vector2(126, 46));
            roleBadge = WorldGlass(roleRect, Blue);
            role = Title(roleRect, "", Vector2.zero, new Vector2(120, 40), 22, TextAnchor.MiddleCenter);
            HighlightInk(role);

            var timeRect = Rect(top, "Timers", new Vector2(.5f, 1), new Vector2(0, -56), new Vector2(336, 76));
            var clock = Rect(timeRect, "Time", Center, new Vector2(-84, 0), new Vector2(162, 70));
            clockCard = WorldGlass(clock, Blue);
            timeLabel = Title(clock, "남은 시간", new Vector2(0, 18), new Vector2(136, 24), 17, TextAnchor.MiddleCenter);
            HighlightInk(timeLabel);
            timer = Title(clock, "", new Vector2(0, -12), new Vector2(144, 38), 34, TextAnchor.MiddleCenter);
            HighlightInk(timer);
            var batteryRect = Rect(timeRect, "Battery", Center, new Vector2(84, 0), new Vector2(162, 70));
            batteryCard = WorldGlass(batteryRect, Glass);
            HighlightInk(Title(batteryRect, "술래 배터리", new Vector2(0, 18), new Vector2(136, 24), 17, TextAnchor.MiddleCenter));
            battery = Title(batteryRect, "", new Vector2(0, -7), new Vector2(144, 36), 32, TextAnchor.MiddleCenter);
            HighlightInk(battery);
            var gauge = Rect(batteryRect, "BatteryTrack", Center, new Vector2(0, -25), new Vector2(116, 4));
            Paint(gauge, new Color32(67, 102, 94, 94));
            batteryFill = Paint(Stretch(gauge, "BatteryFill"), new Color32(47, 122, 79, 255));
            var warningRect = Rect(timeRect, "LowBattery", Center, new Vector2(0, -61), new Vector2(170, 34));
            lowBattery = WorldGlass(warningRect, Warning);
            HighlightInk(Title(warningRect, "배터리 부족", Vector2.zero, new Vector2(160, 30), 16, TextAnchor.MiddleCenter));

            var roster = Rect(top, "Alive", Vector2.one, new Vector2(-175, -43), new Vector2(180, 48));
            aliveCard = WorldGlass(roster, Blue);
            alive = Title(roster, "", Vector2.zero, new Vector2(172, 43), 18, TextAnchor.MiddleCenter);
            HighlightInk(alive);
            var menuButton = Button(top, "메뉴", Vector2.one, new Vector2(-48, -43), new Vector2(62, 48), ToggleMenu);
            menuGlass = menuButton.GetComponent<Image>();
            SeekGlassLens.Attach(menuGlass, true);
            var menuIcon = SeekTouchIcons.Add(menuButton.transform, SeekTouchIcon.Menu, Vector2.zero, 30);
            menuButton.GetComponentInChildren<Text>().enabled = !menuIcon.enabled;
            HighlightInk(menuIcon);

            var detailRect = Rect(top, "Details", new Vector2(0, 1), new Vector2(152, -109), new Vector2(256, 68));
            detailCard = WorldGlass(detailRect, Glass);
            detail = Title(detailRect, "", Vector2.zero, new Vector2(226, 60), 18);
            HighlightInk(detail);
            networkStatus = Label(top, "", new Vector2(0, 1), new Vector2(162, -158), new Vector2(278, 25), 14);
            var outline = networkStatus.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, .12f, .14f, .9f);
            outline.effectDistance = new Vector2(1, -1);

            var phaseRect = Rect(top, "RoundNotice", new Vector2(.5f, 1), new Vector2(0, -126), new Vector2(286, 42));
            noticeGlass = WorldGlass(phaseRect, Lime);
            phase = Title(phaseRect, "", Vector2.zero, new Vector2(270, 40), 17, TextAnchor.MiddleCenter);
            HighlightInk(phase);

            aimOverlay = Rect(transform, "AimOverlay", Center, Vector2.zero, Vector2.zero);
            Paint(Rect(aimOverlay, "AimHorizontal", Center, Vector2.zero, new Vector2(14, 2)), Color.white);
            Paint(Rect(aimOverlay, "AimVertical", Center, Vector2.zero, new Vector2(2, 14)), Color.white);
            var hintRect = Rect(aimOverlay, "Target", Center, new Vector2(0, -47), new Vector2(286, 35));
            hintCard = WorldGlass(hintRect, Glass);
            copyTarget = Title(hintRect, "", Vector2.zero, new Vector2(274, 33), 15, TextAnchor.MiddleCenter);
            HighlightInk(copyTarget);

            keyboardStrip = Rect(transform, "KeyboardGuide", new Vector2(.5f, 0), new Vector2(0, 34), new Vector2(952, 44));
            keyboardGlass = WorldGlass(keyboardStrip, Glass);
            hints = Title(keyboardStrip, "", Vector2.zero, new Vector2(934, 40), 17, TextAnchor.MiddleCenter);
            HighlightInk(hints);
        }

        private void BuildPreparation()
        {
            seekerBlind = Overlay("SeekerPreparationBlind", new Color32(14, 32, 34, 255));
            blindCard = Rect(seekerBlind.transform, "CountdownCard", Center, Vector2.zero, new Vector2(584, 338));
            var badge = Rect(blindCard, "Seeker", Center, new Vector2(0, 105), new Vector2(104, 48));
            Panel(badge, Blue);
            Title(badge, "술래", Vector2.zero, new Vector2(100, 46), 22, TextAnchor.MiddleCenter);
            Label(blindCard, "도망자들이 숨고 있어요", Center, new Vector2(0, 46), new Vector2(572, 54), 34, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            blindCountdown = Label(blindCard, "", Center, new Vector2(0, -39), new Vector2(568, 120), 92, TextAnchor.MiddleCenter);
            blindCountdown.color = Lime;
            blindCountdown.fontStyle = FontStyle.Bold;
            Label(blindCard, "시간이 지나면 탐색이 시작돼요.", Center, new Vector2(0, -120), new Vector2(480, 46), 22, TextAnchor.MiddleCenter);
            seekerBlind.SetActive(false);
        }

        private void BuildCaptured()
        {
            capturedPanel = Overlay("CapturedFeedback");
            capturedCard = Card(capturedPanel.transform, "CapturedCard", Vector2.zero, new Vector2(470, 260), worldLens: true);
            Badge(capturedCard, "회수", Warning, 84);
            Title(capturedCard, "회수되었어요", new Vector2(0, 28), new Vector2(398, 54), 35);
            Copy(capturedCard, "다른 도망자가 끝까지 살아남으면 팀이 승리해요.\n결과 화면까지 기다려 주세요.",
                new Vector2(0, -26), new Vector2(398, 60), 18);
            Button(capturedCard, "게임 메뉴", Center, new Vector2(0, -86), new Vector2(398, 48), ToggleMenu);
            capturedPanel.SetActive(false);
        }

        private void BuildMenu()
        {
            menu = Overlay("PauseMenu");
            menuCard = Card(menu.transform, "MenuCard", Vector2.zero, new Vector2(456, 332), worldLens: true);
            Badge(menuCard, "메뉴", Lime, 117);
            Button(menuCard, "×", Center, new Vector2(169, 117), new Vector2(46, 46), ToggleMenu);
            Title(menuCard, "게임 메뉴", new Vector2(0, 63), new Vector2(390, 50), 34);
            Copy(menuCard, "메뉴를 열어도 라운드는 계속 진행돼요.", new Vector2(0, 28), new Vector2(390, 30), 18);
            Button(menuCard, "▷ 게임 계속하기", Center, new Vector2(0, -21), new Vector2(390, 48), ToggleMenu, true);
            Button(menuCard, "설정", Center, new Vector2(0, -76), new Vector2(390, 46), () =>
            {
                menuCard.gameObject.SetActive(false);
                settings.Open();
            });
            Button(menuCard, "방 나가기", Center, new Vector2(0, -130), new Vector2(390, 42), Leave);

            settings = new SeekSettingsView(menu.transform, () => TouchMode, ShowMenuCard, true, () => developerCard.gameObject.SetActive(true));
            developerCard = Card(menu.transform, "DeveloperTools", Vector2.zero, new Vector2(560, 330), worldLens: true);
            Badge(developerCard, "도구", Blue, 116);
            Title(developerCard, "개발 도구", new Vector2(0, 67), new Vector2(494, 50), 34);
            Copy(developerCard, "테스트 설정", new Vector2(0, 35), new Vector2(494, 24), 16);
            touchDebugButton = Button(developerCard, "", Center, new Vector2(0, -1), new Vector2(494, 42), () =>
            {
                if (!SeekPreferences.Mobile) touchOverride = !TouchMode;
            });
            debugButton = Button(developerCard, "", Center, new Vector2(0, -49), new Vector2(494, 42), () => debugOverlay.Toggle());
            morphDebugButton = Button(developerCard, "", Center, new Vector2(0, -97), new Vector2(494, 42),
                () => NetworkHuntRound.Instance?.ToggleDebugMorphLimits());
            Button(developerCard, "← 설정으로", Center, new Vector2(156, -140), new Vector2(182, 40), () =>
            {
                developerCard.gameObject.SetActive(false);
                settings.Open();
            }, true);
            developerCard.gameObject.SetActive(false);
            menu.SetActive(false);
        }

        private void BuildResult()
        {
            result = Overlay("Result");
            resultCard = Card(result.transform, "ResultCard", Vector2.zero, new Vector2(490, 286), worldLens: true);
            Badge(resultCard, "결과", Lime, 93);
            resultTitle = Title(resultCard, "", new Vector2(0, 36), new Vector2(420, 54), 36);
            resultCopy = Copy(resultCard, "", new Vector2(0, -7), new Vector2(420, 40), 19);
            lobbyButton = Button(resultCard, "대기실로 돌아가기", Center, new Vector2(0, -61), new Vector2(420, 48), () =>
            {
                if (BoothSessionFlow.Instance != null) BoothSessionFlow.Instance.BackToLobby();
                else NetworkHuntRound.Instance?.ReturnToLobby();
            }, true);
            Button(resultCard, "방 나가기", Center, new Vector2(0, -113), new Vector2(420, 42), Leave);
            result.SetActive(false);
        }

        private static void Badge(RectTransform card, string label, Color tint, float y)
        {
            var rect = Rect(card, "Badge", Center, new Vector2(-card.sizeDelta.x / 2 + 61, y), new Vector2(55, 38));
            Panel(rect, tint);
            Title(rect, label, Vector2.zero, new Vector2(52, 36), 16, TextAnchor.MiddleCenter);
        }

        private Button Action(Transform parent, string label, SeekTouchIcon icon, Vector2 position, UnityAction action, bool primary = false)
        {
            var button = Button(parent, label, Center, position, new Vector2(118, 82), action, primary);
            var fill = button.GetComponent<Image>();
            SeekGlassLens.Attach(fill, true);
            (primary ? primaryActions : secondaryActions).Add(fill);
            var caption = button.GetComponentInChildren<Text>();
            caption.fontSize = 18;
            caption.rectTransform.sizeDelta = new Vector2(112, 24);
            caption.rectTransform.anchoredPosition = new Vector2(0, -23);
            HighlightInk(caption);
            HighlightInk(SeekTouchIcons.Add(button.transform, icon, new Vector2(0, 12), 40));
            return button;
        }

        private static Text ActionBadge(Transform button)
        {
            var badge = Rect(button, "ActionState", Center, new Vector2(36, 27), new Vector2(37, 21));
            Panel(badge, new Color32(25, 54, 48, 213));
            var label = Label(badge, "", Center, Vector2.zero, new Vector2(36, 21), 13, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            return label;
        }

        private static void SetBadge(Text label, string value)
        {
            label.text = value;
            label.transform.parent.gameObject.SetActive(value.Length > 0);
        }

        private GameObject Overlay(string name, Color? color = null)
        {
            var rect = Stretch(transform, name);
            Paint(rect, color ?? Shade, true);
            return rect.gameObject;
        }

        private static Image WorldGlass(RectTransform rect, Color color, bool raycast = false)
        {
            var panel = GlassPanel(rect, color, raycast);
            SeekGlassLens.Attach(panel, true);
            return panel;
        }

        private void UpdateLensCamera(Camera camera)
        {
            // Low graphics uses plain translucency and leaves the camera on its baseline settings.
            var next = camera != null && camera.isActiveAndEnabled && SeekPreferences.Quality > 0 && SeekGlassLens.Supported
                ? camera.GetUniversalAdditionalCameraData() : null;
            if (ReferenceEquals(next, lensCamera)) return;
            if (lensCamera != null) lensCamera.requiresColorOption = previousColorOption;
            lensCamera = next;
            if (lensCamera != null)
            {
                previousColorOption = lensCamera.requiresColorOption;
                lensCamera.requiresColorOption = CameraOverrideOption.On;
            }
            SeekGlassLens.SetWorldAvailable(lensCamera != null);
        }

        private void ShowMenuCard()
        {
            settings.Close();
            developerCard.gameObject.SetActive(false);
            menuCard.gameObject.SetActive(true);
        }

        private void ToggleMenu()
        {
            ShowMenuCard();
            menu.SetActive(!menu.activeSelf);
            Local?.SetUIBlocked(menu.activeSelf);
        }

        private void Leave()
        {
            if (BoothSessionFlow.Instance != null) BoothSessionFlow.Instance.Leave();
            else FindFirstObjectByType<RelayConnectionTest>()?.StopConnection();
        }

        private void Update()
        {
            if (top == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                new Vector2(Screen.width * .5f, Screen.height * .5f), null, out var aimPoint))
                aimOverlay.anchoredPosition = aimPoint;
            var player = Local;
            var round = NetworkHuntRound.Instance;
            if (previous != player)
            {
                previous?.ResetTouchInput();
                previous = player;
            }
            bool valid = player != null && round != null && round.IsSpawned;
            UpdateNetworkStatus();
            if (overview == null) overview = Camera.main;
            if (overview != null && overview.GetComponentInParent<NetworkHuntPlayer>() == null)
                overview.enabled = !valid;
            if (!valid)
            {
                UpdateLensCamera(null);
                top.gameObject.SetActive(false);
                aimOverlay.gameObject.SetActive(false);
                keyboardStrip.gameObject.SetActive(false);
                touch.SetActive(false);
                seekerBlind.SetActive(false);
                menu.SetActive(false);
                result.SetActive(false);
                legacyLobby.SetActive(false);
                capturedPanel.SetActive(false);
                return;
            }

            var stage = round.Phase.Value;
            bool seeker = player.Seeker.Value;
            bool blind = seeker && stage == HuntPhase.Ready;
            UpdateLensCamera(blind ? null : player.ViewCamera);
            bool ended = stage == HuntPhase.SeekerWin || stage == HuntPhase.HidersWin;
            bool captured = !seeker && player.Captured.Value && !ended;
            bool playing = stage == HuntPhase.Hunting || (stage == HuntPhase.Ready && !seeker);
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true && (!ended && (playing || captured) || menu.activeSelf))
                ToggleMenu();
            if (ended && !result.activeSelf) menu.SetActive(false);

            seekerBlind.SetActive(blind);
            blindCountdown.text = Clock(round.TimeLeft.Value);
            capturedPanel.SetActive(captured);
            result.SetActive(ended);
            legacyLobby.SetActive(stage == HuntPhase.Lobby && BoothSessionFlow.Instance == null);
            player.SetUIBlocked(menu.activeSelf || ended || captured || blind || legacyLobby.activeSelf);
            bool canAct = playing && !captured && !menu.activeSelf;
            bool showHud = playing && !captured && !menu.activeSelf;
            top.gameObject.SetActive(showHud);
            aimOverlay.gameObject.SetActive(showHud);
            touch.SetActive(TouchMode && canAct);
            hiderActions.SetActive(!seeker);
            seekerActions.SetActive(seeker);
            keyboardStrip.gameObject.SetActive(!TouchMode && showHud);
            hintCard.gameObject.SetActive(!seeker && !string.IsNullOrEmpty(player.CopyHint));
            copyTarget.text = player.CopyHint;
            ResizeHud();

            role.text = seeker ? "술래" : "도망자";
            timeLabel.text = stage == HuntPhase.Ready ? "준비 시간" : "남은 시간";
            timer.text = Clock(round.TimeLeft.Value);
            battery.text = Clock(round.Battery.Value);
            float cap = round.Balance != null ? round.Balance.MaxBatteryCap : 210;
            batteryFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(round.Battery.Value / Mathf.Max(1, cap)), 1);
            bool batteryLow = stage == HuntPhase.Hunting && round.Battery.Value < 30;
            lowBattery.gameObject.SetActive(batteryLow);
            batteryFill.color = batteryLow ? new Color32(183, 91, 41, 255) : new Color32(47, 122, 79, 255);
            TintHud(seeker, batteryLow);
            SampleRoster(round);

            int id = player.PropId.Value;
            string disguise = id >= 0 && id < round.Props.Length && round.Props[id] != null ? round.Props[id].name : "기본 로봇";
            detail.text = seeker ? $"전기충격  ·  {(player.ShotCooldown.Value > 0 ? player.ShotCooldown.Value.ToString("F1") + "초" : "준비 완료")}" :
                $"위장  ·  {disguise}\n{(player.IsLockPending ? "고정 확인 중" : player.IsLocked ? "고정 중" : "이동 가능")}  ·  복제권 {player.Tokens.Value}/2";
            phase.text = player.UnlimitedMorph ? "테스트  ·  무제한 변신" : stage == HuntPhase.Ready ? "사물로 변신해 숨으세요" : "";
            phase.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(phase.text) && !batteryLow);
            hints.text = seeker ? "WASD 이동    우클릭·드래그 시점    SPACE 점프    Z 확대    좌클릭 전기충격" :
                $"WASD 이동    우클릭·드래그 시점    SPACE 점프    Q 고정    E 복제    R 변신{(player.MorphCooldown.Value > 0 && !player.UnlimitedMorph ? $" ({player.MorphCooldown.Value:F0}초)" : "")}";
            UpdateActionButtons(player, canAct);
            if (menu.activeSelf) UpdateMenu(round);
            if (ended) UpdateResult(stage, seeker, player.Captured.Value);
        }

        private void ResizeHud()
        {
            var area = ((RectTransform)transform).rect;
            float hudScale = Mathf.Min(SeekPreferences.Size(SeekPreferences.Hud), area.width / 880f);
            // Scale each anchored widget around its own center so it stays pinned to its edge.
            for (int i = 0; i < top.childCount; i++)
                top.GetChild(i).localScale = Vector3.one * hudScale;
            // On narrow displays move the timers below the corner controls.
            float topWidth = area.width;
            var timers = (RectTransform)clockCard.transform.parent;
            bool stacked = topWidth < 2 * (185 + 258 * hudScale);
            timers.anchoredPosition = new Vector2(0, stacked ? -189 : -56);
            ((RectTransform)phase.transform.parent).anchoredPosition = new Vector2(0, stacked ? -251 : -126);
            Fit(keyboardStrip, new Vector2(990, 66), SeekPreferences.Size(SeekPreferences.Hud));
            float buttonScale = Mathf.Min(SeekPreferences.Size(SeekPreferences.Buttons), area.width / 540f);
            actionAnchor.localScale = moveStick.localScale = Vector3.one * buttonScale;
            float mobileScale = TouchMode ? 1.20f : 1;
            if (menu.activeSelf)
            {
                Fit(menuCard, new Vector2(500, 376), mobileScale);
                Fit(developerCard, new Vector2(596, 376), mobileScale);
                settings.Resize();
            }
            if (capturedPanel.activeSelf) Fit(capturedCard, new Vector2(506, 300), mobileScale);
            if (result.activeSelf) Fit(resultCard, new Vector2(528, 326), mobileScale);
            if (seekerBlind.activeSelf) Fit(blindCard, new Vector2(620, 380), mobileScale);
        }

        private void TintHud(bool seeker, bool batteryLow)
        {
            float alpha = Mathf.Lerp(.36f, .86f, SeekPreferences.Opacity);
            clockCard.color = aliveCard.color = menuGlass.color = WithAlpha(Blue, alpha);
            roleBadge.color = WithAlpha(seeker ? Blue : Lime, alpha + .04f);
            batteryCard.color = WithAlpha(batteryLow ? Warning : Glass, alpha);
            lowBattery.color = WithAlpha(Warning, alpha + .12f);
            noticeGlass.color = WithAlpha(Lime, alpha + .10f);
            detailCard.color = hintCard.color = keyboardGlass.color = WithAlpha(Glass, alpha - .03f);
            stickGlass.color = WithAlpha(Glass, alpha * .47f);
            knobGlass.color = WithAlpha(Glass, alpha + .06f);
            foreach (var panel in secondaryActions) panel.color = WithAlpha(Soft, alpha - .05f);
            foreach (var panel in primaryActions) panel.color = WithAlpha(Lime, alpha + .08f);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private void SampleRoster(NetworkHuntRound round)
        {
            if (Time.unscaledTime < nextRosterSample) return;
            nextRosterSample = Time.unscaledTime + .25f;
            var players = round.Players;
            foreach (var participant in players)
                if (participant.GetComponent<SHIC.Audio.SeekPlayerFeedback>() == null)
                    participant.gameObject.AddComponent<SHIC.Audio.SeekPlayerFeedback>();
            alive.text = $"도망자 {players.Count(p => !p.Seeker.Value && !p.Captured.Value)}/{players.Count(p => !p.Seeker.Value)} 생존";
        }

        private void UpdateActionButtons(NetworkHuntPlayer player, bool canAct)
        {
            bool cooling = !player.UnlimitedMorph && player.MorphCooldown.Value > 0;
            random.interactable = canAct && !cooling;
            copy.interactable = canAct && !cooling && (player.UnlimitedMorph || player.Tokens.Value > 0);
            locked.interactable = canAct;
            fire.interactable = canAct && player.ShotCooldown.Value <= 0;
            SetBadge(randomBadge, cooling ? $"{Mathf.CeilToInt(player.MorphCooldown.Value)}초" : "");
            SetBadge(copyBadge, player.UnlimitedMorph ? "∞" : $"{player.Tokens.Value}회");
            Caption(locked, player.IsLocked ? "고정 해제" : "고정");
            SeekTouchIcons.Set(lockIcon, player.IsLocked ? SeekTouchIcon.Unlock : SeekTouchIcon.Lock);
            SetBadge(fireBadge, player.ShotCooldown.Value > 0 ? $"{player.ShotCooldown.Value:F1}초" : "");
        }

        private void UpdateMenu(NetworkHuntRound round)
        {
            touchDebugButton.interactable = !SeekPreferences.Mobile;
            Caption(touchDebugButton, TouchMode ? "터치 조작 표시  ·  켜짐" : "터치 조작 표시  ·  꺼짐");
            Caption(debugButton, debugOverlay.Visible ? "디버그 표시 / F4  ·  켜짐" : "디버그 표시 / F4  ·  꺼짐");
            morphDebugButton.interactable = NetworkManager.Singleton.IsServer;
            Caption(morphDebugButton, round.DebugUnlimitedMorph.Value ? "무제한 변신 (방장)  ·  켜짐" : "무제한 변신 (방장)  ·  꺼짐");
        }

        private void UpdateResult(HuntPhase stage, bool seeker, bool captured)
        {
            bool seekerWon = stage == HuntPhase.SeekerWin;
            bool won = seekerWon == seeker;
            resultTitle.text = seeker ? (won ? "술래 승리" : "술래 패배") :
                seekerWon ? "회수되었어요" : captured ? "도망자 팀 승리" : "도망자 승리";
            resultTitle.color = won ? new Color32(39, 91, 54, 255) : Ink;
            resultCopy.text = seekerWon ? (seeker ? "모든 로봇을 회수했어요." : "술래가 모든 도망자를 회수했어요.") :
                seeker ? "도망자들이 끝까지 살아남았어요." : captured ? "동료들이 끝까지 살아남았어요." : "술래의 배터리가 다 닳을 때까지 살아남았어요.";
            lobbyButton.interactable = NetworkManager.Singleton.IsServer;
            Caption(lobbyButton, lobbyButton.interactable ? "대기실로 돌아가기" : "방장이 대기실로 돌아가기를 기다리는 중");
        }

        private static string Clock(float seconds)
        {
            int total = Mathf.CeilToInt(Mathf.Max(0, seconds));
            return $"{total / 60:00}:{total % 60:00}";
        }

        private void UpdateNetworkStatus()
        {
            sampleFrames++;
            sampleDuration += Time.unscaledDeltaTime;
            if (Time.unscaledTime < nextNetworkSample) return;
            nextNetworkSample = Time.unscaledTime + 1;
            int fps = Mathf.RoundToInt(sampleFrames / Mathf.Max(.001f, sampleDuration));
            sampleFrames = 0;
            sampleDuration = 0;
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsConnectedClient)
            {
                networkStatus.text = $"NET / OFFLINE   |   {fps} FPS";
                return;
            }
            var transport = manager.NetworkConfig.NetworkTransport;
            ulong rtt = manager.IsServer ? manager.ConnectedClientsIds.Where(id => id != manager.LocalClientId)
                .Select(id => transport.GetCurrentRtt(id)).DefaultIfEmpty(0UL).Max() : transport.GetCurrentRtt(NetworkManager.ServerClientId);
            networkStatus.text = $"{(manager.IsServer ? "HOST / MAX RTT" : "RTT")}  {(rtt > 0 ? rtt + "ms" : "--")}   |   {fps} FPS";
        }

        private void OnDisable()
        {
            UpdateLensCamera(null);
            if (menu != null)
            {
                ShowMenuCard();
                menu.SetActive(false);
            }
            if (touch != null) touch.SetActive(false);
            previous?.SetUIBlocked(false);
            previous?.ResetTouchInput();
            previous = null;
        }
    }
}
