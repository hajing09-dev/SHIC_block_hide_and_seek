using System;
using UnityEngine;
using UnityEngine.InputSystem;
using SHIC.Core;

namespace SHIC.Seeker
{
    /// <summary>
    /// 술래(회수 요원 로봇)의 1인칭 이동, 시점 제어, 사격 및 확대 관찰을 담당하는 컨트롤러
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SeekerController : MonoBehaviour
    {
        [Header("이동 설정")]
        [SerializeField] private float moveSpeed = 6.0f;
        [SerializeField] private float sprintSpeed = 9.0f;
        [SerializeField] private float focusMoveSpeed = 3.0f; // 청각 집중 시 감속
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -18f;

        [Header("카메라 & 조준 설정")]
        [SerializeField] private Camera seekerCamera;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("확대 관찰 (Zoom View)")]
        [SerializeField] private float normalFov = 60f;
        [SerializeField] private float zoomFov = 30f;
        [SerializeField] private float zoomSpeed = 10f;

        [Header("장비 참조")]
        [SerializeField] private ShockBlaster blaster;

        private CharacterController characterController;
        private Vector3 velocity;
        private bool isGrounded;
        private float yaw;
        private float pitch;

        private bool isZooming = false;
        private bool isFocusing = false;

        public bool IsFocusingHearing => isFocusing;
        public ShockBlaster Blaster => blaster;

        public event Action<bool> OnZoomChanged;
        public event Action<bool> OnFocusHearingChanged;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (seekerCamera == null) seekerCamera = GetComponentInChildren<Camera>();
            if (blaster == null) blaster = GetComponentInChildren<ShockBlaster>();
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (seekerCamera != null)
            {
                seekerCamera.fieldOfView = normalFov;
            }
        }

        private void Update()
        {
            HandleInput();
            HandleCameraLook();
            HandleMovement();
            HandleZoom();
        }

        private void HandleInput()
        {
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            // 1. 전기충격 발사 (마우스 좌클릭)
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                if (blaster != null && seekerCamera != null)
                {
                    blaster.TryFire(seekerCamera);
                }
            }

            // 2. 확대 관찰 (마우스 우클릭 유지)
            if (mouse != null)
            {
                bool prevZoom = isZooming;
                isZooming = mouse.rightButton.isPressed;
                if (prevZoom != isZooming)
                {
                    OnZoomChanged?.Invoke(isZooming);
                }
            }

            // 3. 청각 집중 모드 (F키 유지)
            if (kb != null)
            {
                bool prevFocus = isFocusing;
                isFocusing = kb.fKey.isPressed;
                if (prevFocus != isFocusing)
                {
                    OnFocusHearingChanged?.Invoke(isFocusing);
                }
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

            float targetSpeed = moveSpeed;
            if (isFocusing)
            {
                targetSpeed = focusMoveSpeed;
            }
            else if (kb != null && kb.leftShiftKey.isPressed)
            {
                targetSpeed = sprintSpeed;
            }

            Vector3 moveDirection = (transform.forward * input.y + transform.right * input.x).normalized;
            characterController.Move(moveDirection * targetSpeed * Time.deltaTime);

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

            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (seekerCamera != null)
            {
                seekerCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
        }

        private void HandleZoom()
        {
            if (seekerCamera == null) return;

            float targetFov = isZooming ? zoomFov : normalFov;
            seekerCamera.fieldOfView = Mathf.Lerp(seekerCamera.fieldOfView, targetFov, Time.deltaTime * zoomSpeed);
        }
    }
}
