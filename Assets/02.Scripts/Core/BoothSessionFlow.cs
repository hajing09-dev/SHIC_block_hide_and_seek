using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SHIC.Core
{
    /// <summary>접속을 유지하면서 홈/로비와 게임을 전환하는 호스트 주도 흐름.</summary>
    public class BoothSessionFlow : MonoBehaviour
    {
        public const string MenuScene = "MainMenu";
        public const string GameScene = "BoothGame";
        [SerializeField] private string gameSceneName = GameScene;
        public string GameSceneName => string.IsNullOrWhiteSpace(gameSceneName) ? GameScene : gameSceneName;
        public bool IsInGame => SceneManager.GetActiveScene().name == GameSceneName;
        public static BoothSessionFlow Instance { get; private set; }
        public bool Loading { get; private set; }
        public string Notice { get; private set; } = "";
        public string Nickname { get; set; } = "플레이어";
        public bool CanJoin => !Loading && SceneManager.GetActiveScene().name == MenuScene;
        private NetworkManager manager;
        private NetworkSceneManager subscribed;
        private bool wasListening;
        private bool leaving;
        private NetworkHuntPlayer namedPlayer;

        private void Awake()
        {
            Instance = this;
            manager = GetComponent<NetworkManager>();
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (subscribed != manager.SceneManager)
            {
                if (subscribed != null)
                {
                    subscribed.OnLoadEventCompleted -= Loaded;
                    subscribed.OnSceneEvent -= SceneEvent;
                }
                subscribed = manager.SceneManager;
                if (subscribed != null)
                {
                    subscribed.OnLoadEventCompleted += Loaded;
                    subscribed.OnSceneEvent += SceneEvent;
                }
            }
            if (manager.IsConnectedClient && manager.LocalClient?.PlayerObject != null)
            {
                var player = manager.LocalClient.PlayerObject.GetComponent<NetworkHuntPlayer>();
                if (player != null && namedPlayer != player)
                { namedPlayer = player; player.SetNickname(Nickname); }
            }
            if (wasListening && !manager.IsListening && !leaving)
                Leave("방장과의 연결이 종료되었습니다.");
            wasListening = manager.IsListening;
        }

        public void StartGame()
        {
            if (!manager.IsServer || !CanJoin) return;
            var players = FindObjectsByType<NetworkHuntPlayer>(FindObjectsSortMode.None).Where(p => p.IsSpawned).ToArray();
            if (players.Length < 2 || players.Any(p => !p.Ready.Value))
            { Notice = "최소 2명이 준비를 완료해야 합니다."; return; }
            LoadNetworkScene(GameSceneName);
        }

        public void BackToLobby()
        {
            if (!manager.IsServer || Loading) return;
            var round = NetworkHuntRound.Instance;
            if (round == null || (round.Phase.Value != HuntPhase.SeekerWin && round.Phase.Value != HuntPhase.HidersWin)) return;
            foreach (var player in round.Players) { player.ResetRound(); player.Ready.Value = false; }
            LoadNetworkScene(MenuScene);
        }

        private void LoadNetworkScene(string name)
        {
            if (!Application.CanStreamedLevelBeLoaded(name)) { Notice = "빌드 씬 목록에 MainMenu와 " + GameSceneName + "을 추가하세요."; return; }
            Loading = true;
            Notice = "불러오는 중: " + name + "...";
            var result = manager.SceneManager.LoadScene(name, LoadSceneMode.Single);
            if (result != SceneEventProgressStatus.Started)
            { Loading = false; Notice = "맵 로딩 실패: " + result; }
        }

        private void Loaded(string name, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            Loading = false;
            Notice = timedOut.Count == 0 ? "" : "참가자의 맵 로딩이 실패하여 대기실로 돌아갑니다.";
            if (!manager.IsServer || name != GameSceneName) return;
            StartCoroutine(StartAfterSceneEvent(timedOut.ToArray()));
        }

        private void SceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneEventType != SceneEventType.Load) return;
            Loading = true;
            GetComponent<RelayConnectionTest>().SetTouchMove(Vector2.zero);
        }

        private IEnumerator StartAfterSceneEvent(ulong[] timedOut)
        {
            // Scene event callbacks must finish before another network scene event.
            yield return null;
            if (!manager.IsServer) yield break;
            foreach (ulong id in timedOut) if (id != manager.LocalClientId) manager.DisconnectClient(id);
            var round = NetworkHuntRound.Instance;
            if (timedOut.Length > 0 || round == null || round.Players.Length < 2)
            { LoadNetworkScene(MenuScene); yield break; }
            round.StartRound();
        }

        public void Leave(string reason = "방에서 나왔습니다.")
        {
            if (leaving) return;
            leaving = true;
            Loading = true;
            Notice = reason;
            GetComponent<RelayConnectionTest>().StopConnection();
            StartCoroutine(ReturnHome());
        }

        private IEnumerator ReturnHome()
        {
            while (manager.ShutdownInProgress || manager.IsListening) yield return null;
            namedPlayer = null;
            if (SceneManager.GetActiveScene().name != MenuScene)
            {
                var operation = SceneManager.LoadSceneAsync(MenuScene);
                if (operation != null) yield return operation;
            }
            Loading = false;
            leaving = false;
            wasListening = false;
        }

        private void OnDestroy()
        {
            if (subscribed != null)
            {
                subscribed.OnLoadEventCompleted -= Loaded;
                subscribed.OnSceneEvent -= SceneEvent;
            }
            if (Instance == this) Instance = null;
        }
    }
}
