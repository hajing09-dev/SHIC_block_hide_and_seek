using System;
using System.Collections.Generic;
using UnityEngine;
using SHIC.Hider;

namespace SHIC.Core
{
    /// <summary>
    /// 게임 전반의 상태(준비/탐색/결과)와 승패 판정을 제어하는 게임 매니저
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("밸런스 설정")]
        [SerializeField] private BalanceConfig balanceConfig;

        [Header("Fallback 밸런스 (BalanceConfig 미지정 시)")]
        [Tooltip("도망자 위장 및 선점 준비 시간(초)")]
        [SerializeField] private float readyDuration = 30f;
        [Tooltip("술래 기본 배터리 시간(초)")]
        [SerializeField] private float initialBatteryTime = 180f;
        [Tooltip("탐색 단계 최대 제한시간(초)")]
        [SerializeField] private float roundHardCap = 300f;

        [Header("실시간 상태")]
        [SerializeField] private GameState currentState = GameState.Waiting;
        [SerializeField] private float stateTimer = 0f;

        [Header("도망자 추적")]
        [SerializeField] private List<HiderController> registeredHiders = new List<HiderController>();

        public GameState CurrentState => currentState;
        public float StateTimer => stateTimer;
        public BalanceConfig BalanceConfig => balanceConfig != null
            ? balanceConfig
            : BatteryManager.Instance != null ? BatteryManager.Instance.BalanceConfig : null;
        public int ActiveHiderCount => registeredHiders.FindAll(h => !h.IsCaptured).Count;
        public int TotalHiderCount => registeredHiders.Count;

        public event Action<GameState> OnGameStateChanged;
        public event Action<HiderController> OnHiderRegistered;
        public event Action<HiderController> OnHiderCapturedEvent;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            // 배터리 매니저 이벤트 구독
            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.OnBatteryDischarged += HandleBatteryDischarged;
            }

            // 자동 시작 (프로토타입 편의)
            StartReadyPhase();
        }

        private void OnDestroy()
        {
            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.OnBatteryDischarged -= HandleBatteryDischarged;
            }
        }

        private void Update()
        {
            switch (currentState)
            {
                case GameState.Ready:
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        StartHuntingPhase();
                    }
                    break;

                case GameState.Hunting:
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        stateTimer = 0f;
                        EndGame(GameState.HidersWin);
                    }
                    break;
            }
        }

        /// <summary>
        /// 1. 도망자 위장 준비 단계 시작
        /// </summary>
        public void StartReadyPhase()
        {
            SetState(GameState.Ready);
            BalanceConfig activeConfig = BalanceConfig;
            float activeReadyDuration = activeConfig != null ? activeConfig.ReadyDuration : readyDuration;
            float activeInitialBattery = activeConfig != null ? activeConfig.InitialBattery : initialBatteryTime;
            stateTimer = activeReadyDuration;

            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.ApplyBalanceConfig(activeConfig);
                BatteryManager.Instance.ResetBattery(activeInitialBattery);
                BatteryManager.Instance.SetDraining(false);
            }

            Debug.Log($"[GameManager] 준비 단계 시작! 도망자는 {activeReadyDuration}초 동안 사물로 위장하세요.");
        }

        /// <summary>
        /// 2. 술래 탐색 단계 시작 (배터리 소모 시작)
        /// </summary>
        public void StartHuntingPhase()
        {
            SetState(GameState.Hunting);
            BalanceConfig activeConfig = BalanceConfig;
            stateTimer = activeConfig != null ? activeConfig.RoundHardCap : roundHardCap;

            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.SetDraining(true);
            }

            Debug.Log("[GameManager] 탐색 단계 시작! 술래가 탈주 로봇 회수를 시작합니다.");
        }

        /// <summary>
        /// 도망자 등록
        /// </summary>
        public void RegisterHider(HiderController hider)
        {
            if (!registeredHiders.Contains(hider))
            {
                registeredHiders.Add(hider);
                OnHiderRegistered?.Invoke(hider);
            }
        }

        /// <summary>
        /// 도망자 등록 해제
        /// </summary>
        public void UnregisterHider(HiderController hider)
        {
            registeredHiders.Remove(hider);
        }

        /// <summary>
        /// 도망자 피격 및 회수 이벤트 처리
        /// </summary>
        public void OnHiderCaptured(HiderController hider)
        {
            OnHiderCapturedEvent?.Invoke(hider);

            // 생존 도망자 수 확인
            if (ActiveHiderCount <= 0 && TotalHiderCount > 0)
            {
                EndGame(GameState.SeekerWin);
            }
        }

        /// <summary>
        /// 배터리 방전 시 도망자 승리 처리
        /// </summary>
        private void HandleBatteryDischarged()
        {
            if (currentState == GameState.Hunting)
            {
                EndGame(GameState.HidersWin);
            }
        }

        /// <summary>
        /// 3. 게임 종료 처리
        /// </summary>
        public void EndGame(GameState result)
        {
            SetState(result);

            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.SetDraining(false);
            }

            if (result == GameState.SeekerWin)
            {
                Debug.Log("🎉 [GameManager] [술래 승리!] 모든 탈주 로봇을 성공적으로 회수했습니다.");
            }
            else if (result == GameState.HidersWin)
            {
                Debug.Log("🏆 [GameManager] [도망자 승리!] 술래의 배터리가 방전되어 탈주에 성공했습니다.");
            }
        }

        private void SetState(GameState newState)
        {
            currentState = newState;
            OnGameStateChanged?.Invoke(currentState);
        }
    }
}
