using System;
using UnityEngine;

namespace SHIC.Core
{
    /// <summary>
    /// 술래의 배터리(제한시간) 및 충전/차감 로직을 관리하는 매니저
    /// </summary>
    public class BatteryManager : MonoBehaviour
    {
        public static BatteryManager Instance { get; private set; }

        [Header("밸런스 설정")]
        [SerializeField] private BalanceConfig balanceConfig;

        [Header("Fallback 배터리 설정 (BalanceConfig 미지정 시)")]
        [Tooltip("시작 배터리 시간(초)")]
        [SerializeField] private float initialBattery = 180f;
        [Tooltip("최대 배터리 시간(초)")]
        [SerializeField] private float maxBattery = 210f;
        [Tooltip("초당 배터리 소모량")]
        [SerializeField] private float drainRate = 1f;
        [Tooltip("저전력 경고 임계 비율 (0.0 ~ 1.0)")]
        [SerializeField] private float criticalThresholdRatio = 0.2f;

        [Header("실시간 상태")]
        [SerializeField] private float currentBattery;
        [SerializeField] private bool isDraining = false;

        public float CurrentBattery => currentBattery;
        public float MaxBattery => maxBattery;
        public BalanceConfig BalanceConfig => balanceConfig;
        public float BatteryNormalized => Mathf.Clamp01(currentBattery / maxBattery);
        public bool IsCritical => BatteryNormalized <= criticalThresholdRatio;

        public event Action<float, float, float> OnBatteryChanged; // current, max, normalized
        public event Action OnBatteryDischarged;
        public event Action<bool> OnCriticalStateChanged;

        private bool lastCriticalState = false;
        private bool hasBeenReset = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                if (balanceConfig != null)
                {
                    maxBattery = balanceConfig.MaxBatteryCap;
                }
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            if (!hasBeenReset)
            {
                ResetBattery();
            }
        }

        private void Update()
        {
            if (!isDraining || currentBattery <= 0f) return;

            currentBattery -= drainRate * Time.deltaTime;
            if (currentBattery <= 0f)
            {
                currentBattery = 0f;
                isDraining = false;
                OnBatteryChanged?.Invoke(currentBattery, maxBattery, 0f);
                OnBatteryDischarged?.Invoke();
                return;
            }

            OnBatteryChanged?.Invoke(currentBattery, maxBattery, BatteryNormalized);

            bool currentCritical = IsCritical;
            if (currentCritical != lastCriticalState)
            {
                lastCriticalState = currentCritical;
                OnCriticalStateChanged?.Invoke(currentCritical);
            }
        }

        /// <summary>
        /// 배터리 타이머를 최대치로 리셋
        /// </summary>
        public void ResetBattery(float initialAmount = -1f)
        {
            float configuredInitial = balanceConfig != null ? balanceConfig.InitialBattery : initialBattery;
            float targetInitial = initialAmount >= 0f ? initialAmount : configuredInitial;
            currentBattery = Mathf.Min(targetInitial, maxBattery);
            lastCriticalState = false;
            hasBeenReset = true;
            OnBatteryChanged?.Invoke(currentBattery, maxBattery, BatteryNormalized);
        }

        /// <summary>
        /// 런타임에 공통 밸런스 에셋을 적용한다. null이면 Inspector fallback 값을 유지한다.
        /// </summary>
        public void ApplyBalanceConfig(BalanceConfig config)
        {
            if (config == null) return;

            balanceConfig = config;
            maxBattery = config.MaxBatteryCap;
            currentBattery = Mathf.Min(currentBattery, maxBattery);
        }

        /// <summary>
        /// 배터리 소모 시작/정지 제어
        /// </summary>
        public void SetDraining(bool enable)
        {
            isDraining = enable;
        }

        /// <summary>
        /// 도망자 회수 성공 시 배터리 충전 (보너스 시간)
        /// </summary>
        public void AddBattery(float amount)
        {
            if (amount <= 0f) return;
            currentBattery = Mathf.Min(currentBattery + amount, maxBattery);
            OnBatteryChanged?.Invoke(currentBattery, maxBattery, BatteryNormalized);
            Debug.Log($"[BatteryManager] 배터리 충전: +{amount}s (현재: {currentBattery:F1}s)");
        }

        /// <summary>
        /// 일반 사물 오사 시 배터리 즉시 차감 (페널티)
        /// </summary>
        public void ReduceBattery(float amount)
        {
            if (amount <= 0f) return;
            currentBattery = Mathf.Max(currentBattery - amount, 0f);
            OnBatteryChanged?.Invoke(currentBattery, maxBattery, BatteryNormalized);
            Debug.Log($"[BatteryManager] 배터리 차감 페널티: -{amount}s (현재: {currentBattery:F1}s)");

            if (currentBattery <= 0f)
            {
                isDraining = false;
                OnBatteryDischarged?.Invoke();
            }
        }
    }
}
