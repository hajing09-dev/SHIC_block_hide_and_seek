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

        [Header("네트워크 이동 / 정밀 복제")]
        [Min(.1f)] [SerializeField] private float jumpHeight = 1.6f;
        [Min(1f)] [SerializeField] private float movementGravity = 18f;
        [Min(.1f)] [SerializeField] private float precisionMorphRange = 5f;

        public float ReadyDuration => readyDuration;
        public float InitialBattery => initialBattery;
        public float MaxBatteryCap => maxBatteryCap;
        public float BatteryRewardOnCapture => batteryRewardOnCapture;
        public float BatteryPenaltyOnMiss => batteryPenaltyOnMiss;
        public float ShockRange => shockRange;
        public float ShockCooldown => shockCooldown;
        public float RoundHardCap => roundHardCap;
        public float JumpHeight => Mathf.Max(.1f, jumpHeight > 0 ? jumpHeight : 1.6f);
        public float MovementGravity => Mathf.Max(1, movementGravity > 0 ? movementGravity : 18);
        public float PrecisionMorphRange => Mathf.Max(.1f, precisionMorphRange > 0 ? precisionMorphRange : 5);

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
            jumpHeight = JumpHeight;
            movementGravity = MovementGravity;
            precisionMorphRange = PrecisionMorphRange;
        }
    }
}
