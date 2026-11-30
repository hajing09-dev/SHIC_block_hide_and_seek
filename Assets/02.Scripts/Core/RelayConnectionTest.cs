using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SHIC.Core
{
    /// <summary>PC 호스트 / Web 참가 실험용 접속 UI. Relay 통신은 양쪽 모두 WSS.</summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public class RelayConnectionTest : MonoBehaviour
    {
        [SerializeField] private bool huntGameplay = false;
        public Vector2 TouchMove { get; private set; }
        public string Message => message;
        public string JoinCode { get; private set; } = "";
        public bool Busy => busy;
        public void Host() => Connect(true);
        public void Join(string code) { requestedCode = code; Connect(false); }
        public void StopConnection() => Leave();
        public void SetTouchMove(Vector2 value) { TouchMove = value; }
        private string requestedCode;
        private NetworkManager manager;
        private UnityTransport transport;
        private InputField codeInput;
        private Text status;
        private Text codeLabel;
        private Button hostButton, joinButton;
        private bool busy;
        private int generation;
        private string message = "PC에서 방을 만들고, 휴대폰에 참가 코드를 입력하세요.";

        private void Start()
        {
            // A booth host must continue processing while another desktop window is active.
            Application.runInBackground = true;
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.ConnectionApprovalCallback += Approve;
            manager.NetworkConfig.ConnectionApproval = true;
            if (GetComponent<BoothSessionFlow>() == null) CreateUI();
        }

        private void OnDestroy()
        {
            generation++;
            if (manager == null) return;
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
            manager.ConnectionApprovalCallback -= Approve;
        }

        private void Update()
        {
            if (status == null) return;
            string count = manager.IsServer ? $" | Players: {manager.ConnectedClientsIds.Count}/4" : "";
            status.text = message + count;
            hostButton.interactable = !busy && !manager.IsListening && Application.platform != RuntimePlatform.WebGLPlayer;
            joinButton.interactable = !busy && !manager.IsListening;
        }

        private async Task Initialize()
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
                throw new InvalidOperationException("Link a Unity Cloud project first (Project Settings > Services).");
            var options = new InitializationOptions();
#if UNITY_EDITOR
            // MPPM instances are separate processes on the same PC. Give each
            // process its own cached anonymous identity; keep device/Web profiles unchanged.
            string editorProfile;
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                editorProfile = "seek_editor_" + process.Id;
            options.SetProfile(editorProfile);
#endif
            await UnityServices.InitializeAsync(options);
#if UNITY_EDITOR
            if (!AuthenticationService.Instance.IsSignedIn && AuthenticationService.Instance.Profile != editorProfile)
                AuthenticationService.Instance.SwitchProfile(editorProfile);
#endif
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private async void Connect(bool host)
        {
            if (busy || manager.IsListening) return;
            string code = (requestedCode ?? (codeInput != null ? codeInput.text : "")).Trim().ToUpperInvariant();
            requestedCode = null;
            if (!host && string.IsNullOrEmpty(code)) { message = "참가 코드를 입력하세요."; return; }
            busy = true;
            int attempt = ++generation;
            try
            {
                message = "온라인 서비스에 연결 중…";
                await Initialize();
                if (this == null || attempt != generation) return;
                transport.UseWebSockets = true;
                if (host)
                {
                    var allocation = await RelayService.Instance.CreateAllocationAsync(3);
                    string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                    if (this == null || attempt != generation) return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "wss"));
                    if (!manager.StartHost()) throw new InvalidOperationException("Host could not start.");
                    JoinCode = joinCode;
                    if (codeLabel != null) codeLabel.text = "JOIN CODE: " + joinCode;
                    message = "방이 생성됐습니다. 참가 코드를 공유하세요.";
                }
                else
                {
                    var allocation = await RelayService.Instance.JoinAllocationAsync(code);
                    if (this == null || attempt != generation) return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "wss"));
                    if (!manager.StartClient()) throw new InvalidOperationException("Client could not start.");
                    JoinCode = code;
                    message = "방장에게 연결 중…";
                }
            }
            catch (Exception error)
            {
                if (this == null || attempt != generation) return;
                message = "연결 실패: " + error.Message;
                Debug.LogException(error, this);
                if (manager.IsListening) manager.Shutdown();
            }
            finally { if (this != null && attempt == generation) busy = false; }
        }

        private void Connected(ulong id)
        {
            if (!manager.IsServer && id == manager.LocalClientId)
                message = "연결되었습니다. 준비를 눌러 주세요.";
        }

        private void Disconnected(ulong id)
        {
            if (!manager.IsServer || id == manager.LocalClientId)
            {
                message = "연결 종료: " + manager.DisconnectReason;
                TouchMove = Vector2.zero;
            }
        }

        private void Leave()
        {
            generation++;
            busy = false;
            TouchMove = Vector2.zero;
            manager.Shutdown();
            JoinCode = "";
            if (codeLabel != null) codeLabel.text = "JOIN CODE: -";
            message = "방에서 나왔습니다. 새 방을 만들거나 참가할 수 있습니다.";
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) TouchMove = Vector2.zero;
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = manager.ConnectedClientsIds.Count < 4;
            var flow = GetComponent<BoothSessionFlow>();
            if (flow != null && !flow.CanJoin)
            {
                response.Approved = false;
                response.Reason = "Game is loading or in progress. Wait for the lobby.";
            }
            if (huntGameplay && NetworkHuntRound.Instance != null && NetworkHuntRound.Instance.IsSpawned &&
                NetworkHuntRound.Instance.Phase.Value != HuntPhase.Lobby)
            {
                response.Approved = false;
                response.Reason = "Round in progress. Join after the host returns to lobby.";
            }
            response.CreatePlayerObject = response.Approved;
            response.Pending = false;
            if (!response.Approved && string.IsNullOrEmpty(response.Reason)) response.Reason = "Room is full (4 players).";
        }

        private void CreateUI()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvas = new GameObject("RelayTestUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            if (huntGameplay) canvas.AddComponent<SHIC.UI.NetworkHuntHUD>();
            status = Label(canvas.transform, "Status", new Vector2(0, 290), new Vector2(1150, 85), 22);
            codeLabel = Label(canvas.transform, "JOIN CODE: -", new Vector2(0, 210), new Vector2(700, 55), 32);
            hostButton = Button(canvas.transform, "CREATE HOST (PC)", new Vector2(-320, 135), () => Connect(true));
            joinButton = Button(canvas.transform, "JOIN", new Vector2(160, 135), () => Connect(false));
            Button(canvas.transform, "LEAVE / STOP", new Vector2(420, 135), Leave);
            var input = Box(canvas.transform, "JoinCodeInput", new Vector2(-80, 135), new Vector2(220, 60));
            codeInput = input.AddComponent<InputField>();
            codeInput.textComponent = Label(input.transform, "", Vector2.zero, new Vector2(210, 55), 28);
            codeInput.targetGraphic = input.GetComponent<Image>();
            codeInput.characterLimit = 12;
            codeInput.contentType = InputField.ContentType.Alphanumeric;
            codeInput.placeholder = Label(input.transform, "CODE", Vector2.zero, new Vector2(210, 55), 24);
            Button(canvas.transform, "LEFT", new Vector2(-210, -260), () => TouchMove = Vector2.left);
            Button(canvas.transform, "UP", new Vector2(0, -185), () => TouchMove = Vector2.up);
            Button(canvas.transform, "DOWN", new Vector2(0, -335), () => TouchMove = Vector2.down);
            Button(canvas.transform, "RIGHT", new Vector2(210, -260), () => TouchMove = Vector2.right);
            Button(canvas.transform, "STOP", new Vector2(0, -260), () => TouchMove = Vector2.zero);
            Label(canvas.transform, "Movement buttons latch until STOP.", new Vector2(0, -110), new Vector2(1000, 40), 20);
        }

        private static GameObject Box(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0.08f, 0.18f, 0.25f, 0.95f);
            return go;
        }

        public static Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        public static Button Button(Transform parent, string caption, Vector2 pos, UnityEngine.Events.UnityAction action)
        {
            var go = Box(parent, caption, pos, new Vector2(200, 60));
            var button = go.AddComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            button.onClick.AddListener(action);
            Label(go.transform, caption, Vector2.zero, new Vector2(195, 55), 20);
            return button;
        }
    }
}
