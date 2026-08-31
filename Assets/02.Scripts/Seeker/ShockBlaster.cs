using System;
using UnityEngine;
using UnityEngine.InputSystem;
using SHIC.Core;
using SHIC.Hider;
using SHIC.Props;

namespace SHIC.Seeker
{
    public enum ShotResult
    {
        Miss,           // 허공/벽 피격 (일반 쿨타임)
        HitProp,        // 일반 사물 오사 (배터리 감소 + 과열)
        HitHider        // 도망자 적중 및 회수 (+배터리 충전)
    }

    /// <summary>
    /// 술래의 전기 충격 발사기 및 판정 모듈
    /// </summary>
    public class ShockBlaster : MonoBehaviour
    {
        [Header("밸런스 설정")]
        [SerializeField] private BalanceConfig balanceConfig;

        [Header("Fallback 사격 설정 (BalanceConfig 미지정 시)")]
        [SerializeField] private float fireRange = 10f;
        [SerializeField] private float normalCooldown = 2.5f;
        [SerializeField] private float overheatDuration = 2.5f;
        [SerializeField] private LayerMask hitLayers = ~0;

        [Header("배터리 보상 및 페널티")]
        [SerializeField] private float batteryRewardOnHit = 25f;
        [SerializeField] private float batteryPenaltyOnMiss = 7f;

        [Header("시각 효과 참조")]
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private LineRenderer electricLinePrefab;

        [Header("실시간 상태")]
        [SerializeField] private bool isOverheated = false;
        [SerializeField] private float currentCooldownTimer = 0f;

        public bool IsOverheated => isOverheated;
        public float CooldownRemaining => currentCooldownTimer;
        public bool CanShoot => currentCooldownTimer <= 0f && (GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Hunting);

        public event Action<ShotResult, RaycastHit?> OnShotExecuted;
        public event Action<bool> OnOverheatStateChanged;

        private BalanceConfig ActiveBalanceConfig => balanceConfig != null
            ? balanceConfig
            : GameManager.Instance != null ? GameManager.Instance.BalanceConfig : null;

        private float ActiveFireRange => ActiveBalanceConfig != null ? ActiveBalanceConfig.ShockRange : fireRange;
        private float ActiveCooldown => ActiveBalanceConfig != null ? ActiveBalanceConfig.ShockCooldown : normalCooldown;
        private float ActiveReward => ActiveBalanceConfig != null ? ActiveBalanceConfig.BatteryRewardOnCapture : batteryRewardOnHit;
        private float ActivePenalty => ActiveBalanceConfig != null ? ActiveBalanceConfig.BatteryPenaltyOnMiss : batteryPenaltyOnMiss;

        private void Update()
        {
            if (currentCooldownTimer > 0f)
            {
                currentCooldownTimer -= Time.deltaTime;
                if (currentCooldownTimer <= 0f && isOverheated)
                {
                    isOverheated = false;
                    OnOverheatStateChanged?.Invoke(false);
                    Debug.Log("[ShockBlaster] 과열 해제! 사격 준비 완료.");
                }
            }
        }

        /// <summary>
        /// 화면 중앙을 향해 전기충격 발사
        /// </summary>
        public bool TryFire(Camera seekerCamera)
        {
            if (!CanShoot || seekerCamera == null) return false;

            Ray ray = seekerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            RaycastHit hit;
            float activeRange = ActiveFireRange;
            bool hasHit = Physics.Raycast(ray, out hit, activeRange, hitLayers);

            Vector3 hitPoint = hasHit ? hit.point : ray.origin + ray.direction * activeRange;
            PlayElectricEffect(hitPoint);

            if (!hasHit)
            {
                // 허공 사격
                currentCooldownTimer = ActiveCooldown;
                OnShotExecuted?.Invoke(ShotResult.Miss, null);
                Debug.Log("[ShockBlaster] 사격: 빗나감 (허공)");
                return true;
            }

            // 1. 도망자(탈주 로봇) 적중 검사
            HiderController hider = hit.collider.GetComponentInParent<HiderController>();
            if (hider != null && !hider.IsCaptured)
            {
                hider.Capture();
                if (BatteryManager.Instance != null)
                {
                    BatteryManager.Instance.AddBattery(ActiveReward);
                }

                currentCooldownTimer = ActiveCooldown;
                OnShotExecuted?.Invoke(ShotResult.HitHider, hit);
                Debug.Log($"🎉 [ShockBlaster] 적중 성공! 도망자 '{hider.name}' 회수 완료 (+{ActiveReward}s)");
                return true;
            }

            // 2. 일반 사물(Prop) 오사 검사
            PropObject prop = hit.collider.GetComponentInParent<PropObject>();
            if (prop != null)
            {
                prop.PlayHitFeedback();
                if (BatteryManager.Instance != null)
                {
                    BatteryManager.Instance.ReduceBattery(ActivePenalty);
                }

                // 과열 페널티 적용
                isOverheated = true;
                currentCooldownTimer = overheatDuration;
                OnOverheatStateChanged?.Invoke(true);
                OnShotExecuted?.Invoke(ShotResult.HitProp, hit);
                Debug.LogWarning($"⚠️ [ShockBlaster] 오인 사격! 사물 '{prop.PropName}' 피격 (배터리 -{ActivePenalty}s, 과열 {overheatDuration}s)");
                return true;
            }

            // 3. 벽이나 바닥 등 일반 지형 피격
            currentCooldownTimer = ActiveCooldown;
            OnShotExecuted?.Invoke(ShotResult.Miss, hit);
            Debug.Log("[ShockBlaster] 사격: 벽/바닥 피격");
            return true;
        }

        private void PlayElectricEffect(Vector3 endPos)
        {
            Vector3 startPos = muzzlePoint != null ? muzzlePoint.position : transform.position;
            Debug.DrawLine(startPos, endPos, Color.cyan, 0.4f);
        }
    }
}
