using System.Linq;
using Unity.Netcode;
using UnityEngine;
using SHIC.Props;

namespace SHIC.Core
{
    public enum HuntPhase { Lobby, Ready, Hunting, SeekerWin, HidersWin }

    /// <summary>네트워크 실험 전용 라운드. 모든 시간·회수·승패는 서버가 결정한다.</summary>
    public class NetworkHuntRound : NetworkBehaviour
    {
        public static NetworkHuntRound Instance { get; private set; }
        [SerializeField] private BalanceConfig balance;
        [SerializeField] private PropObject[] props;
        [Header("Map spawn points (optional for legacy test arenas)")]
        [SerializeField] private Transform seekerSpawn;
        [SerializeField] private Transform[] hiderSpawns;
        [SerializeField] private bool enforcePlayArea;
        [SerializeField] private Bounds playArea = new Bounds(Vector3.zero, new Vector3(40, 40, 40));
        public readonly NetworkVariable<HuntPhase> Phase = new NetworkVariable<HuntPhase>();
        public readonly NetworkVariable<float> Battery = new NetworkVariable<float>();
        public readonly NetworkVariable<float> TimeLeft = new NetworkVariable<float>();
        public readonly NetworkVariable<bool> DebugTelemetryRequested = new NetworkVariable<bool>();
        public readonly NetworkVariable<bool> DebugUnlimitedMorph = new NetworkVariable<bool>();
        public void ToggleDebugMorphLimits()
        {
            if (!IsServer) return;
            DebugUnlimitedMorph.Value = !DebugUnlimitedMorph.Value;
            if (DebugUnlimitedMorph.Value) foreach (var player in Players)
                { player.MorphCooldown.Value = 0; player.Tokens.Value = 2; }
        }
        private readonly System.Collections.Generic.HashSet<ulong> debugViewers = new System.Collections.Generic.HashSet<ulong>();
        public void RequestDebugTelemetry(bool enabled)
        {
            if (IsSpawned && NetworkManager != null && NetworkManager.IsConnectedClient)
                SetDebugTelemetryRpc(enabled);
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SetDebugTelemetryRpc(bool enabled, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!NetworkManager.ConnectedClients.ContainsKey(sender)) return;
            if (enabled) debugViewers.Add(sender); else debugViewers.Remove(sender);
            DebugTelemetryRequested.Value = debugViewers.Count > 0;
        }
        private double phaseEnds;
        private double nextTick;
        private double lastTick;
        public BalanceConfig Balance => balance;
        public PropObject[] Props => props;
        public bool ContainsPlayer(Vector3 position) => !enforcePlayArea || playArea.Contains(position);
        public Pose GetSpawn(ulong ownerId, bool seeker)
        {
            if (seeker && seekerSpawn != null) return new Pose(seekerSpawn.position, seekerSpawn.rotation);
            if (!seeker && hiderSpawns != null && hiderSpawns.Length > 0)
            {
                // Use the current roster, not clientId modulo: reconnecting IDs need not be consecutive.
                var hiders = Players.Where(p => !p.Seeker.Value).ToArray();
                int index = System.Array.FindIndex(hiders, p => p.OwnerClientId == ownerId);
                var spawn = hiderSpawns[Mathf.Max(0, index) % hiderSpawns.Length];
                if (spawn != null) return new Pose(spawn.position, spawn.rotation);
            }
            return new Pose(new Vector3((ownerId % 4) * 3 - 4.5f, .1f, seeker ? -7 : 3), Quaternion.identity);
        }
        public NetworkHuntPlayer[] Players => FindObjectsByType<NetworkHuntPlayer>(FindObjectsSortMode.None)
            .Where(p => p.IsSpawned).OrderBy(p => p.OwnerClientId).ToArray();

        private void Awake() { Instance = this; }
        private void OnDrawGizmosSelected()
        {
            if (enforcePlayArea) { Gizmos.color = Color.cyan; Gizmos.DrawWireCube(playArea.center, playArea.size); }
            Gizmos.color = Color.red;
            if (seekerSpawn != null) Gizmos.DrawWireSphere(seekerSpawn.position, .5f);
            Gizmos.color = Color.green;
            if (hiderSpawns != null) foreach (var spawn in hiderSpawns)
                if (spawn != null) Gizmos.DrawWireSphere(spawn.position, .5f);
        }
        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (enforcePlayArea && GetComponent<MobileCityQuality>() == null)
                gameObject.AddComponent<MobileCityQuality>().Configure(playArea);
            if (IsServer)
            {
                Phase.Value = HuntPhase.Lobby;
                NetworkManager.OnClientDisconnectCallback += Disconnected;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= Disconnected;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || NetworkManager.ServerTime.Time < nextTick) return;
            double now = NetworkManager.ServerTime.Time;
            float elapsed = lastTick > 0 ? (float)(now - lastTick) : 0;
            lastTick = now;
            nextTick = now + 0.1;
            if (Phase.Value == HuntPhase.Ready || Phase.Value == HuntPhase.Hunting)
                TimeLeft.Value = Mathf.Max(0, (float)(phaseEnds - now));
            if (Phase.Value == HuntPhase.Ready && TimeLeft.Value <= 0)
            {
                Phase.Value = HuntPhase.Hunting;
                elapsed = 0;
                phaseEnds = now + (balance != null ? balance.RoundHardCap : 300f);
                nextTick = now;
            }
            else if (Phase.Value == HuntPhase.Hunting)
            {
                Battery.Value = Mathf.Max(0, Battery.Value - elapsed);
                if (Battery.Value <= 0 || TimeLeft.Value <= 0) Phase.Value = HuntPhase.HidersWin;
                else CheckSeekerWin();
            }
        }

        public void StartRound()
        {
            if (!IsServer || Phase.Value != HuntPhase.Lobby) return;
            var players = Players;
            if (players.Length < 2 || players.Any(p => !p.Ready.Value)) return;
            foreach (var player in players) player.ResetRound();
            Battery.Value = balance != null ? balance.InitialBattery : 180;
            Phase.Value = HuntPhase.Ready;
            phaseEnds = NetworkManager.ServerTime.Time + (balance != null ? balance.ReadyDuration : 30);
            nextTick = 0;
        }

        public void ReturnToLobby()
        {
            if (!IsServer || (Phase.Value != HuntPhase.SeekerWin && Phase.Value != HuntPhase.HidersWin)) return;
            Phase.Value = HuntPhase.Lobby;
            foreach (var player in Players) { player.ResetRound(); player.Ready.Value = false; }
        }

        public void RewardCapture()
        {
            if (!IsServer || Phase.Value != HuntPhase.Hunting) return;
            Battery.Value = Mathf.Min(balance != null ? balance.MaxBatteryCap : 210,
                Battery.Value + (balance != null ? balance.BatteryRewardOnCapture : 25));
            CheckSeekerWin();
        }

        public void PenalizeProp()
        {
            if (!IsServer || Phase.Value != HuntPhase.Hunting) return;
            Battery.Value = Mathf.Max(0, Battery.Value - (balance != null ? balance.BatteryPenaltyOnMiss : 7));
            if (Battery.Value <= 0) Phase.Value = HuntPhase.HidersWin;
        }

        private void CheckSeekerWin()
        {
            if (Players.Where(p => !p.Seeker.Value).All(p => p.Captured.Value))
                Phase.Value = HuntPhase.SeekerWin;
        }

        private void Disconnected(ulong id)
        {
            debugViewers.Remove(id);
            DebugTelemetryRequested.Value = debugViewers.Count > 0;
            // NGO callback ordering may still expose the leaving player; exclude it explicitly.
            if (Phase.Value != HuntPhase.Ready && Phase.Value != HuntPhase.Hunting) return;
            if (Players.Where(p => p.OwnerClientId != id && !p.Seeker.Value).All(p => p.Captured.Value))
                Phase.Value = HuntPhase.SeekerWin;
        }
    }
}
