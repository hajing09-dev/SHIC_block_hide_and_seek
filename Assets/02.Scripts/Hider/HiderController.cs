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

        [Header("디버그 모드 (F4 키로 런타임 토글)")]
        [SerializeField] private bool debugMode = false;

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
        private Vector3 defaultCameraTargetLocalPos = new Vector3(0, 1.6f, 0);
        private float currentSpeedMultiplier = 1.0f;
        private float currentJumpMultiplier = 1.0f;

        public bool DebugMode { get => debugMode; set => SetDebugMode(value); }
        public bool IsLocked => isLocked;
        public bool IsCaptured => isCaptured;
        public PropMorpher Morpher => morpher;
        public float MorphCooldownNormalized => (morphCooldown > 0 && !debugMode) ? Mathf.Clamp01(currentMorphCooldownTimer / morphCooldown) : 0f;
        public float MorphCooldownRemaining => debugMode ? 0f : currentMorphCooldownTimer;
        public float LockRiskNormalized => maxSafeLockTime > 0 ? Mathf.Clamp01(currentLockTimer / maxSafeLockTime) : 0f;

        public event Action<bool> OnLockModeChanged;
        public event Action<bool> OnDebugModeChanged;
        public event Action OnOverheatWarning;
        public event Action OnCapturedEvent;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (morpher == null) morpher = GetComponent<PropMorpher>();

            if (cameraTarget != null)
            {
                defaultCameraTargetLocalPos = cameraTarget.localPosition;
            }

            // 시각 단서 모듈 자동 부착 확인
            if (GetComponent<RobotClueModule>() == null)
            {
                gameObject.AddComponent<RobotClueModule>();
            }

            // 디버그 히트박스 시각화 모듈 자동 부착 확인
            if (GetComponent<HitboxVisualizer>() == null)
            {
                gameObject.AddComponent<HitboxVisualizer>();
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (morpher != null)
            {
                morpher.DebugMode = debugMode;
                morpher.OnMorphDimensionsChanged += HandleMorphDimensionsChanged;
                morpher.OnReverted += HandleReverted;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterHider(this);
            }
        }

        private void OnDestroy()
        {
            if (morpher != null)
            {
                morpher.OnMorphDimensionsChanged -= HandleMorphDimensionsChanged;
                morpher.OnReverted -= HandleReverted;
            }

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
            if (debugMode)
            {
                currentMorphCooldownTimer = 0f;
                postMorphLockTimer = 0f;
                return;
            }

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

            // 4. [디버그 모드] F4 키로 쿨타임 및 복제권 무제한 토글
            if (kb.f4Key.wasPressedThisFrame)
            {
                ToggleDebugMode();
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

            float baseSpeed = (kb != null && kb.leftShiftKey.isPressed) ? sprintSpeed : moveSpeed;
            float currentSpeed = baseSpeed * currentSpeedMultiplier;
            Vector3 moveDirection = (transform.forward * input.y + transform.right * input.x).normalized;

            characterController.Move(moveDirection * currentSpeed * Time.deltaTime);

            if (kb != null && kb.spaceKey.wasPressedThisFrame && isGrounded)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * currentJumpMultiplier * -2f * gravity);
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

        /// <summary>
        /// [디버그 모드] F4 키로 쿨타임 및 복제권 무제한 토글
        /// </summary>
        public void ToggleDebugMode()
        {
            SetDebugMode(!debugMode);
        }

        public void SetDebugMode(bool active)
        {
            debugMode = active;
            if (morpher != null)
            {
                morpher.DebugMode = debugMode;
            }
            if (debugMode)
            {
                currentMorphCooldownTimer = 0f;
                postMorphLockTimer = 0f;
            }
            OnDebugModeChanged?.Invoke(debugMode);
            Debug.Log($"[HiderController] 디버그 모드: {(debugMode ? "🟢 활성화 (쿨타임 0 / 무제한 복제권 / 딜레이 0)" : "🔴 비활성화")}");
        }

        private void HandleReverted()
        {
            currentSpeedMultiplier = 1.0f;
            currentJumpMultiplier = 1.0f;

            if (cameraTarget != null)
            {
                cameraTarget.localPosition = defaultCameraTargetLocalPos;
                Transform camChild = cameraTarget.childCount > 0 ? cameraTarget.GetChild(0) : null;
                if (camChild != null)
                {
                    camChild.localPosition = new Vector3(0, 0.5f, -3.0f);
                }
            }
        }

        /// <summary>
        /// 변신한 사물의 크기에 맞춰 3인칭 카메라 높이/거리 및 이동 물리(속도, 점프) 동적 조절
        /// </summary>
        private void HandleMorphDimensionsChanged(Vector3 size)
        {
            // 1. 사물 부피에 따른 이동 물리(속도 및 점프 높이) 차등 적용
            float volume = size.x * size.y * size.z;
            if (volume < 0.15f)
            {
                // 소형 소품 (캔, 유리병, 컵 등): 가볍고 민첩하게, 점프는 귀엽게
                currentSpeedMultiplier = 1.15f;
                currentJumpMultiplier = 0.65f;
            }
            else if (volume > 1.2f)
            {
                // 대형 소품 (ATM, 핫도그 카트 등): 묵직하고 신중하게
                currentSpeedMultiplier = 0.82f;
                currentJumpMultiplier = 0.60f;
            }
            else
            {
                // 중형 소품 (박스, 쓰레기통, 실외기 등)
                currentSpeedMultiplier = 1.0f;
                currentJumpMultiplier = 1.0f;
            }

            // 2. 사물 크기별 맞춤 카메라 자동 피팅 (작은 캔도 바로 한눈에 들어오게!)
            if (cameraTarget != null)
            {
                // 작은 캔(0.22m)일 때 targetY는 0.15m~0.2m로 낮아져야 사물이 시야 중앙에 옴
                float targetY = Mathf.Clamp(size.y * 0.65f, 0.15f, 2.2f);
                cameraTarget.localPosition = new Vector3(0, targetY, 0);

                // 자식 카메라(PlayerCamera) 거리 동적 피팅
                Transform camChild = cameraTarget.childCount > 0 ? cameraTarget.GetChild(0) : null;
                if (camChild != null)
                {
                    float propExtent = Mathf.Max(size.x, size.z, size.y * 0.6f);
                    // 작은 사물은 0.85m까지 줌인되어 사물이 크게 보이고, 큰 사물은 최대 4.0m까지 줌아웃
                    float targetDist = Mathf.Clamp(propExtent * 2.2f, 0.85f, 4.0f);
                    camChild.localPosition = new Vector3(0, Mathf.Min(0.35f, targetY * 0.35f), -targetDist);
                }
            }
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
            if (!debugMode && currentMorphCooldownTimer > 0f)
            {
                Debug.Log($"[HiderController] 변신 쿨타임 중: {currentMorphCooldownTimer:F1}s 남음");
                return false;
            }

            if (!debugMode && morpher != null && morpher.CurrentPrecisionTokens <= 0)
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
            if (!debugMode && currentMorphCooldownTimer > 0f)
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
            if (debugMode)
            {
                currentMorphCooldownTimer = 0f;
                postMorphLockTimer = 0f;
            }
            else
            {
                currentMorphCooldownTimer = morphCooldown;
                postMorphLockTimer = postMorphMovementLockDuration;
            }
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
