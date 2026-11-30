using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using SHIC.Core;
using static SHIC.UI.SeekUI;

namespace SHIC.UI
{
    /// <summary>Persistent booth screens built on the safe area.</summary>
    public class BoothSessionUI : MonoBehaviour
    {
        private BoothSessionFlow flow;
        private RelayConnectionTest connection;
        private NetworkManager manager;
        private GameObject home, lobby, game, help, loading, backdrop, statusBanner;
        private RectTransform homeLayout, brand, connectionCard, lobbyLayout, loadingCard;
        private SeekSettingsView settings;
        private Text status, room, count, lobbyNotice;
        private readonly Text[] playerNames = new Text[4], playerRoles = new Text[4], playerStates = new Text[4];
        private readonly Image[] roleBadges = new Image[4];
        private InputField code, nickname;
        private Button host, join, ready, start;
        private bool CanHost => Application.platform != RuntimePlatform.WebGLPlayer && !SeekPreferences.Mobile;

        private void Start()
        {
            flow = GetComponent<BoothSessionFlow>();
            connection = GetComponent<RelayConnectionTest>();
            manager = GetComponent<NetworkManager>();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            var canvas = new GameObject("SEEK.exe UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            backdrop = Stretch(canvas.transform, "MenuBackdrop").gameObject;
            CityBackdrop(backdrop.transform);
            var safe = Stretch(canvas.transform, "SafeArea");
            safe.gameObject.AddComponent<SeekUISafeArea>();
            home = Stretch(safe, "Home").gameObject;
            lobby = Stretch(safe, "Lobby").gameObject;
            game = Stretch(safe, "GameHUD").gameObject;
            BuildHome();
            BuildLobby();
            game.AddComponent<NetworkHuntHUD>();
            help = Stretch(safe, "HowToPlay").gameObject;
            Paint((RectTransform)help.transform, Shade, true);
            SeekSettingsView.BuildGuide(help.transform, () => help.SetActive(false));
            settings = new SeekSettingsView(safe, () => SeekPreferences.Mobile, () => { }, false);
            loading = Stretch(safe, "Loading").gameObject;
            Paint((RectTransform)loading.transform, new Color32(9, 35, 40, 88), true);
            loadingCard = Card(loading.transform, "LoadingCard", Vector2.zero, new Vector2(376, 118));
            Title(loadingCard, "맵 불러오는 중", new Vector2(0, 20), new Vector2(334, 46), 30, TextAnchor.MiddleCenter);
            Copy(loadingCard, "참가자들의 연결을 기다리고 있어요.", new Vector2(0, -24), new Vector2(340, 34), 17, TextAnchor.MiddleCenter);
            SeekPreferences.ApplyAudio();
            help.SetActive(false);
            loading.SetActive(false);
            home.SetActive(false);
            lobby.SetActive(false);
            game.SetActive(false);
        }

        private void BuildHome()
        {
            homeLayout = Rect(home.transform, "HomeLayout", Center, Vector2.zero, Vector2.zero);
            brand = Rect(homeLayout, "Brand", Center, new Vector2(-324, 0), new Vector2(520, 280));
            var brandShade = Panel(Stretch(brand, "BrandShade"), new Color32(11, 37, 37, 82));
            brandShade.rectTransform.offsetMin = new Vector2(-16, 4);
            brandShade.rectTransform.offsetMax = new Vector2(8, -4);
            var kicker = Label(brand, "사물 숨바꼭질", Center, new Vector2(0, 98), new Vector2(484, 28), 22);
            kicker.fontStyle = FontStyle.Bold;
            var logo = Label(brand, "SEEK<color=#D5F1A3>.exe</color>", Center, new Vector2(0, 40), new Vector2(484, 105), 84);
            logo.supportRichText = true;
            logo.fontStyle = FontStyle.Bold;
            var intro = Label(brand, "사물로 변신해 숨으세요.\n술래의 배터리가 다 닳을 때까지.", Center,
                new Vector2(0, -51), new Vector2(484, 66), 26);
            intro.fontStyle = FontStyle.Bold;
            var capacity = Rect(brand, "Capacity", new Vector2(0, .5f), new Vector2(144, -105), new Vector2(252, 35));
            Panel(capacity, Soft);
            Copy(capacity, "술래 1명 · 도망자 최대 3명", Vector2.zero, new Vector2(238, 32), 17, TextAnchor.MiddleCenter);

            connectionCard = Card(homeLayout, "ConnectionCard", new Vector2(292, 0), new Vector2(468, 488));
            Title(connectionCard, "게임 참가", new Vector2(0, 194), new Vector2(400, 48), 34);
            statusBanner = Rect(connectionCard, "ConnectionNotice", Center, new Vector2(0, 146), new Vector2(400, 36)).gameObject;
            Panel((RectTransform)statusBanner.transform, Warning);
            status = Copy(statusBanner.transform, "", Vector2.zero, new Vector2(380, 34), 15);
            nickname = Input(connectionCard, "닉네임", new Vector2(0, 62), "플레이어", 16);
            code = Input(connectionCard, "참가 코드", new Vector2(0, -26), "", 12);
            code.characterValidation = InputField.CharacterValidation.Alphanumeric;
            join = Button(connectionCard, "→ 참가하기", Center, new Vector2(0, -97), new Vector2(400, 54), () =>
            {
                flow.Nickname = nickname.text;
                connection.Join(code.text.Trim().ToUpperInvariant());
            }, true);
            host = Button(connectionCard, "+ 방 만들기", Center, new Vector2(0, -163), new Vector2(400, 48), () =>
            {
                flow.Nickname = nickname.text;
                connection.Host();
            });
            host.gameObject.SetActive(CanHost);
            Copy(connectionCard, CanHost ? "방을 만든 뒤 참가 코드를 공유하세요." : "방 만들기는 PC 앱에서 할 수 있어요.",
                new Vector2(0, CanHost ? -210 : -161), new Vector2(400, 28), 16, TextAnchor.MiddleCenter);
            Button(home.transform, "게임 방법", Vector2.one, new Vector2(-182, -34), new Vector2(128, 44), () => help.SetActive(true));
            Button(home.transform, "설정", Vector2.one, new Vector2(-65, -34), new Vector2(94, 44), () => settings.Open());
        }

        private void BuildLobby()
        {
            var logo = Label(lobby.transform, "SEEK<color=#D5F1A3>.exe</color>", new Vector2(0, 1),
                new Vector2(124, -38), new Vector2(202, 48), 30);
            logo.supportRichText = true;
            logo.fontStyle = FontStyle.Bold;
            Button(lobby.transform, "방 나가기", Vector2.one, new Vector2(-86, -36), new Vector2(132, 44), () => flow.Leave());
            lobbyLayout = Card(lobby.transform, "LobbyCard", Vector2.zero, new Vector2(900, 482));
            Title(lobbyLayout, "대기실", new Vector2(0, 188), new Vector2(832, 52), 38);
            Copy(lobbyLayout, "친구에게 참가 코드를 공유하세요.", new Vector2(0, 149), new Vector2(832, 28), 18);
            var codeBox = Rect(lobbyLayout, "RoomCode", Center, new Vector2(248, 175), new Vector2(335, 60));
            Panel(codeBox, Soft);
            room = Title(codeBox, "", new Vector2(-44, 0), new Vector2(230, 44), 18);
            Button(codeBox, "복사", Center, new Vector2(117, 0), new Vector2(78, 42), () =>
            {
                if (string.IsNullOrEmpty(connection.JoinCode)) return;
                GUIUtility.systemCopyBuffer = connection.JoinCode;
                lobbyNotice.text = "참가 코드를 복사했어요.";
                copyNoticeUntil = Time.unscaledTime + 2;
            });
            Title(lobbyLayout, "참가자", new Vector2(-292, 105), new Vector2(248, 32), 18);
            count = Title(lobbyLayout, "", new Vector2(303, 105), new Vector2(224, 32), 18, TextAnchor.MiddleRight);
            for (int i = 0; i < playerNames.Length; i++)
            {
                var row = Rect(lobbyLayout, "Player" + (i + 1), Center, new Vector2(0, 65 - i * 60), new Vector2(832, 56));
                Panel(row, new Color32(236, 246, 237, 46));
                var icon = Rect(row, "Slot", Center, new Vector2(-386, 0), new Vector2(32, 32));
                Panel(icon, i == 0 ? Blue : Soft, circular: true);
                Title(icon, (i + 1).ToString("00"), Vector2.zero, new Vector2(32, 28), 15, TextAnchor.MiddleCenter);
                playerNames[i] = Copy(row, "", new Vector2(-155, 0), new Vector2(392, 48), 20);
                var badge = Rect(row, "Role", Center, new Vector2(172, 0), new Vector2(104, 32));
                roleBadges[i] = Panel(badge, i == 0 ? Blue : Lime);
                playerRoles[i] = Title(badge, "", Vector2.zero, new Vector2(98, 30), 16, TextAnchor.MiddleCenter);
                playerStates[i] = Copy(row, "", new Vector2(320, 0), new Vector2(156, 44), 18, TextAnchor.MiddleRight);
            }
            lobbyNotice = Copy(lobbyLayout, "", new Vector2(-218, -184), new Vector2(396, 62), 17);
            ready = Button(lobbyLayout, "준비하기", Center, new Vector2(124, -184), new Vector2(144, 46), () => Local()?.ToggleReady(), true);
            start = Button(lobbyLayout, "게임 시작", Center, new Vector2(308, -184), new Vector2(200, 46), () => flow.StartGame());
        }

        private float copyNoticeUntil;
        private void Update()
        {
            if (home == null) return;
            bool inGame = flow.IsInGame;
            bool connected = manager.IsConnectedClient;
            bool showHome = !connected && !inGame && !flow.Loading;
            home.SetActive(showHome);
            if (!showHome)
            {
                help.SetActive(false);
                settings.Close();
            }
            lobby.SetActive(connected && !inGame && !flow.Loading);
            backdrop.SetActive(!inGame || flow.Loading);
            game.SetActive(inGame && connected && !flow.Loading);
            loading.SetActive(flow.Loading);
            if (loading.activeSelf) Fit(loadingCard, new Vector2(410, 150));
            if (showHome)
            {
                ResizeHome();
                if (help.activeSelf)
                    Fit((RectTransform)help.transform.GetChild(0), new Vector2(990, 480), SeekPreferences.Mobile ? 1.12f : 1);
                settings.Resize();
                bool available = !connection.Busy && !manager.IsListening;
                host.interactable = available && CanHost;
                join.interactable = available && !string.IsNullOrWhiteSpace(code.text);
                nickname.interactable = code.interactable = available;
                string notice = connection.Busy || manager.IsListening ? "연결 중…" :
                    connection.Message.StartsWith("연결 실패") ? connection.Message : flow.Notice;
                statusBanner.SetActive(!string.IsNullOrWhiteSpace(notice));
                status.text = notice;
            }
            if (!lobby.activeSelf) return;
            Fit(lobbyLayout, new Vector2(952, 572), SeekPreferences.Mobile ? 1.18f : 1);
            var players = FindObjectsByType<NetworkHuntPlayer>(FindObjectsSortMode.None).Where(p => p.IsSpawned).OrderBy(p => p.OwnerClientId).ToArray();
            var local = Local();
            bool isReady = local != null && local.Ready.Value;
            ready.interactable = local != null;
            Caption(ready, isReady ? "준비 취소" : "✓ 준비하기");
            Emphasize(ready, !isReady);
            start.gameObject.SetActive(manager.IsServer);
            ((RectTransform)ready.transform).anchoredPosition = new Vector2(manager.IsServer ? 124 : 341, -184);
            start.interactable = manager.IsServer && players.Length >= 2 && players.All(p => p.Ready.Value);
            Emphasize(start, start.interactable);
            if (Time.unscaledTime >= copyNoticeUntil)
                lobbyNotice.text = !string.IsNullOrEmpty(flow.Notice) ? flow.Notice :
                    start.interactable ? "모두 준비했어요." :
                    isReady ? "준비 완료 · 게임 시작을 기다려 주세요." : "모두 준비하면 게임을 시작할 수 있어요.";
            room.text = "참가 코드  " + connection.JoinCode;
            count.text = players.Length + " / 4명";
            for (int i = 0; i < playerNames.Length; i++)
            {
                var player = i < players.Length ? players[i] : null;
                playerNames[i].text = player == null ? "참가자를 기다리는 중…" :
                    player.Nickname.Value.ToString() + (player.Seeker.Value ? " (방장)" : "") + (player == local ? " (나)" : "");
                roleBadges[i].gameObject.SetActive(player != null);
                playerRoles[i].text = player == null ? "" : player.Seeker.Value ? "술래" : "도망자";
                playerStates[i].text = player == null ? "" : player.Ready.Value ? "✓ 준비 완료" : "준비 중";
            }
        }

        private void ResizeHome()
        {
            var area = ((RectTransform)home.transform).rect;
            bool narrow = area.width < area.height * 1.2f;
            brand.anchoredPosition = narrow ? new Vector2(0, 268) : new Vector2(-324, 0);
            connectionCard.anchoredPosition = narrow ? new Vector2(0, -144) : new Vector2(292, 0);
            Fit(homeLayout, narrow ? new Vector2(556, 936) : new Vector2(1210, 570), SeekPreferences.Mobile ? 1.13f : 1);
        }

        private NetworkHuntPlayer Local() => manager.IsConnectedClient && manager.LocalClient?.PlayerObject != null
            ? manager.LocalClient.PlayerObject.GetComponent<NetworkHuntPlayer>() : null;
    }
}
