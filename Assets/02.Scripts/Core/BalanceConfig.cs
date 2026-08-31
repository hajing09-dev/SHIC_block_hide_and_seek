using UnityEngine;

namespace SHIC.Core
{
    /// <summary>
    /// 기획 기준 밸런스 수치를 코드 수정 없이 조정하기 위한 설정 에셋.
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceConfig", menuName = "SHIC/Balance Config")]
    public class BalanceConfig : ScriptableObject
    {
        [Header("라운드")]
        [Min(0f)] [SerializeField] private float readyDuration = 30f;
        [Min(0f)] [SerializeField] private float roundHardCap = 300f;

        [Header("배터리")]
        [Min(0f)] [SerializeField] private float initialBattery = 180f;
        [Min(0f)] [SerializeField] private float maxBatteryCap = 210f;
        [Min(0f)] [SerializeField] private float batteryRewardOnCapture = 25f;
        [Min(0f)] [SerializeField] private float batteryPenaltyOnMiss = 7f;

        [Header("전기충격")]
        [Min(0f)] [SerializeField] private float shockRange = 10f;
        [Min(0f)] [SerializeField] private float shockCooldown = 2.5f;

        public float ReadyDuration => readyDuration;
        public float InitialBattery => initialBattery;
        public float MaxBatteryCap => maxBatteryCap;
        public float BatteryRewardOnCapture => batteryRewardOnCapture;
        public float BatteryPenaltyOnMiss => batteryPenaltyOnMiss;
        public float ShockRange => shockRange;
        public float ShockCooldown => shockCooldown;
        public float RoundHardCap => roundHardCap;

        private void OnValidate()
        {
            readyDuration = Mathf.Max(0f, readyDuration);
            roundHardCap = Mathf.Max(0f, roundHardCap);
            initialBattery = Mathf.Max(0f, initialBattery);
            maxBatteryCap = Mathf.Max(initialBattery, maxBatteryCap);
            batteryRewardOnCapture = Mathf.Max(0f, batteryRewardOnCapture);
            batteryPenaltyOnMiss = Mathf.Max(0f, batteryPenaltyOnMiss);
            shockRange = Mathf.Max(0f, shockRange);
            shockCooldown = Mathf.Max(0f, shockCooldown);
        }
    }
}
