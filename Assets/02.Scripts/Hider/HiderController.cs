using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using SHIC.Props;
using SHIC.Core;

namespace SHIC.Hider
{
    /// <summary>
    /// 도망자(탈주 로봇)의 이동, 시점 제어, 2-Track 변신(E 정밀 / R 무작위), 고정 모드 및 피격 처리를 담당하는 컨트롤러
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HiderController : MonoBehaviour
    {
        [Header("이동 설정")]
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private float sprintSpeed = 8.0f;
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -18f;

        [Header("카메라 & 시점 설정")]
        [SerializeField] private Transform cameraTarget;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float minPitch = -60f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField] private float cameraDistance = 3.5f;

        [Header("사물 변신 설정")]
        [SerializeField] private PropMorpher morpher;
        [SerializeField] private float morphCooldown = 25f;
        [SerializeField] private float morphDetectDistance = 5f;
        [SerializeField] private float postMorphMovementLockDuration = 0.6f;
        [SerializeField] private LayerMask propLayer = ~0;

        [Header("고정 모드 (Lock Mode)")]
        [SerializeField] private float maxSafeLockTime = 20f;
        [SerializeField] private bool isLocked = false;
        [SerializeField] private float currentLockTimer = 0f;

        [Header("도망자 상태")]
        [SerializeField] private bool isCaptured = false;
        [SerializeField] private float currentMorphCooldownTimer = 0f;
        [SerializeField] private float postMorphLockTimer = 0f;

        private CharacterController characterController;
        private Vector3 velocity;
        private bool isGrounded;
        private float yaw;
        private float pitch;

        public bool IsLocked => isLocked;
        public bool IsCaptured => isCaptured;
        public PropMorpher Morpher => morpher;
        public float MorphCooldownNormalized => morphCooldown > 0 ? Mathf.Clamp01(currentMorphCooldownTimer / morphCooldown) : 0f;
        public float MorphCooldownRemaining => currentMorphCooldownTimer;
        public float LockRiskNormalized => maxSafeLockTime > 0 ? Mathf.Clamp01(currentLockTimer / maxSafeLockTime) : 0f;

        public event Action<bool> OnLockModeChanged;
        public event Action OnOverheatWarning;
        public event Action OnCapturedEvent;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (morpher == null) morpher = GetComponent<PropMorpher>();

            // 시각 단서 모듈 자동 부착 확인
            if (GetComponent<RobotClueModule>() == null)
            {
                gameObject.AddComponent<RobotClueModule>();
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterHider(this);
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.UnregisterHider(this);
            }
        }

        private void Update()
        {
            if (isCaptured) return;

            HandleCooldowns();
            HandleInput();
            HandleCameraLook();

            if (!isLocked && postMorphLockTimer <= 0f)
            {
                HandleMovement();
            }
            else
            {
                if (isLocked)
                {
                    HandleLockRisk();
                }
            }
        }

        private void HandleCooldowns()
        {
            if (currentMorphCooldownTimer > 0f)
            {
                currentMorphCooldownTimer -= Time.deltaTime;
            }
            if (postMorphLockTimer > 0f)
            {
                postMorphLockTimer -= Time.deltaTime;
            }
        }

        private void HandleInput()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb == null) return;

            // 1. 고정 모드 토글 (Q 또는 L)
            if (kb.qKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame)
            {
                ToggleLockMode();
            }

            // 2. [Track 1] 일반 무작위 변신 (R키) - 쿨타임 소모, 무제한 사용
            if (kb.rKey.wasPressedThisFrame)
            {
                TryRandomMorph();
            }

            // 3. [Track 2] 정밀 타겟 복제 (E키 또는 마우스 우클릭) - 한정 복제권 스택 소모
            if (kb.eKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                TryPrecisionMorphToTargetProp();
            }
        }

        private void HandleMovement()
        {
            isGrounded = characterController.isGrounded;
            if (isGrounded && velocity.y < 0)
            {
                velocity.y = -2f;
            }

            Keyboard kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed) input.y -= 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
            }

            float currentSpeed = (kb != null && kb.leftShiftKey.isPressed) ? sprintSpeed : moveSpeed;
            Vector3 moveDirection = (transform.forward * input.y + transform.right * input.x).normalized;

            characterController.Move(moveDirection * currentSpeed * Time.deltaTime);

            if (kb != null && kb.spaceKey.wasPressedThisFrame && isGrounded)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            velocity.y += gravity * Time.deltaTime;
            characterController.Move(velocity * Time.deltaTime);
        }

        private void HandleCameraLook()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 mouseDelta = mouse.delta.ReadValue() * mouseSensitivity * 0.1f;
            yaw += mouseDelta.x;
            pitch = Mathf.Clamp(pitch - mouseDelta.y, minPitch, maxPitch);

            if (!isLocked)
            {
                // 일반 상태에서는 플레이어 본체도 Yaw 회전 동기화
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                if (cameraTarget != null)
                {
                    cameraTarget.localRotation = Quaternion.Euler(pitch, 0, 0);
                }
            }
            else
            {
                // 고정 모드에서는 본체는 멈추고 카메라 타겟만 자유 회전 (Free-look)
                if (cameraTarget != null)
                {
                    cameraTarget.rotation = Quaternion.Euler(pitch, yaw, 0);
                }
            }
        }

        /// <summary>
        /// 고정 모드 토글 (이동 완전 정지 & 카메라 자유 회전)
        /// </summary>
        public void ToggleLockMode()
        {
            isLocked = !isLocked;
            if (!isLocked)
            {
                currentLockTimer = 0f;
            }
            OnLockModeChanged?.Invoke(isLocked);
            Debug.Log($"[HiderController] 고정 모드: {(isLocked ? "활성화 (Locked)" : "해제 (Unlocked)")}");
        }

        private void HandleLockRisk()
        {
            currentLockTimer += Time.deltaTime;
            if (currentLockTimer >= maxSafeLockTime)
            {
                // 지속 고정 페널티: 전자음 경고 방출
                OnOverheatWarning?.Invoke();
                Debug.LogWarning("[HiderController] 과도한 고정 지속으로 과열 경고 비프음 방출!");
                currentLockTimer = 0f; // 경고 후 타이머 리셋
            }
        }

        /// <summary>
        /// [Track 2] 전방의 특정 사물을 조준하고 정밀 복제 (라운드 2회 한정 스택 소비)
        /// </summary>
        public bool TryPrecisionMorphToTargetProp()
        {
            if (currentMorphCooldownTimer > 0f)
            {
                Debug.Log($"[HiderController] 변신 쿨타임 중: {currentMorphCooldownTimer:F1}s 남음");
                return false;
            }

            if (morpher != null && morpher.CurrentPrecisionTokens <= 0)
            {
                Debug.LogWarning("[HiderController] 정밀 복제권이 부족합니다! (R키를 눌러 무작위 변신을 사용하세요)");
                return false;
            }

            Transform camTransform = cameraTarget != null ? cameraTarget : Camera.main?.transform;
            if (camTransform == null) return false;

            Ray ray = new Ray(camTransform.position, camTransform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, morphDetectDistance, propLayer))
            {
                IProp prop = hit.collider.GetComponentInParent<IProp>();
                if (prop != null && morpher != null)
                {
                    if (morpher.MorphTo(prop, isPrecision: true))
                    {
                        ApplyPostMorphDelay();
                        return true;
                    }
                }
            }

            // 주변 범위에서 가장 가까운 사물 탐색 (Fallback)
            Collider[] colliders = Physics.OverlapSphere(transform.position, morphDetectDistance, propLayer);
            foreach (var col in colliders)
            {
                IProp prop = col.GetComponentInParent<IProp>();
                if (prop != null && morpher != null)
                {
                    if (morpher.MorphTo(prop, isPrecision: true))
                    {
                        ApplyPostMorphDelay();
                        return true;
                    }
                }
            }

            Debug.Log("[HiderController] 조준한 사물이 없습니다.");
            return false;
        }

        /// <summary>
        /// [Track 1] 씬 내 사물 중 무작위 사물로 변신 (쿨타임 기반 무제한)
        /// </summary>
        public bool TryRandomMorph()
        {
            if (currentMorphCooldownTimer > 0f)
            {
                Debug.Log($"[HiderController] 변신 쿨타임 중: {currentMorphCooldownTimer:F1}s 남음");
                return false;
            }

            if (morpher != null && morpher.MorphToRandom())
            {
                ApplyPostMorphDelay();
                return true;
            }

            return false;
        }

        private void ApplyPostMorphDelay()
        {
            currentMorphCooldownTimer = morphCooldown;
            postMorphLockTimer = postMorphMovementLockDuration;
        }

        /// <summary>
        /// 술래의 전기 충격에 피격되어 회수(기절) 처리됨
        /// </summary>
        public void Capture()
        {
            if (isCaptured) return;

            isCaptured = true;
            isLocked = true;
            if (characterController != null) characterController.enabled = false;

            OnCapturedEvent?.Invoke();
            Debug.Log($"[HiderController] 도망자 '{gameObject.name}' 회수(기절) 완료!");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnHiderCaptured(this);
            }
        }
    }
}
