using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using SHIC.Core;

namespace SHIC.UI
{
    /// <summary>
    /// 터치 UI를 기존 키보드/마우스 입력으로 변환해 PC와 모바일이 동일한 게임플레이 경로를 사용하게 한다.
    /// </summary>
    public class MobileTouchControls : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        [Header("표시 설정")]
        [SerializeField] private bool forceShowOnPC = false;
        [SerializeField] private GameObject controlsVisualRoot;

        [Header("이동 / 시점")]
        [SerializeField] private RectTransform movementArea;
        [SerializeField] private RectTransform joystickKnob;
        [SerializeField] private RectTransform lookArea;
        [SerializeField] private float lookSensitivity = 0.35f;

        [Header("역할별 패널")]
        [SerializeField] private GameObject hiderActionsPanel;
        [SerializeField] private GameObject seekerActionsPanel;
        [SerializeField] private RoleSwitchManager roleSwitchManager;

        [Header("도망자 버튼")]
        [SerializeField] private RectTransform randomMorphButton;
        [SerializeField] private RectTransform precisionMorphButton;
        [SerializeField] private RectTransform lockButton;
        [SerializeField] private RectTransform hiderJumpButton;

        [Header("술래 버튼")]
        [SerializeField] private RectTransform shockButton;
        [SerializeField] private RectTransform zoomButton;
        [SerializeField] private RectTransform focusButton;
        [SerializeField] private RectTransform seekerJumpButton;

        public bool ForceShowOnPC => forceShowOnPC;
        public Vector2 MoveInput { get; private set; }
        public Vector2 LookInput { get; private set; }
        public bool ZoomHeld { get; private set; }
        public bool FocusHeld { get; private set; }

        public event Action<Vector2> OnMoveChanged;
        public event Action<Vector2> OnLookDragged;
        public event Action OnRandomMorphRequested;
        public event Action OnPrecisionMorphRequested;
        public event Action OnLockRequested;
        public event Action OnJumpRequested;
        public event Action OnShockRequested;
        public event Action<bool> OnZoomChanged;
        public event Action<bool> OnFocusChanged;

        private Keyboard virtualKeyboard;
        private Mouse virtualMouse;
        private int movementPointerId = int.MinValue;
        private int lookPointerId = int.MinValue;
        private int zoomPointerId = int.MinValue;
        private int focusPointerId = int.MinValue;
        private bool controlsActive;
        private bool randomMorphPressed;
        private bool precisionMorphPressed;
        private bool lockPressed;
        private bool jumpPressed;
        private bool shockPressed;

        private bool ShouldShow => Application.isMobilePlatform || forceShowOnPC;

        private void Awake()
        {
            if (controlsVisualRoot == null)
            {
                controlsVisualRoot = gameObject;
            }

            if (roleSwitchManager == null)
            {
                roleSwitchManager = FindFirstObjectByType<RoleSwitchManager>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            if (roleSwitchManager != null)
            {
                roleSwitchManager.OnRoleChanged += HandleRoleChanged;
                HandleRoleChanged(roleSwitchManager.CurrentRole);
            }

            SetControlsActive(ShouldShow);
        }

        private void OnDisable()
        {
            if (roleSwitchManager != null)
            {
                roleSwitchManager.OnRoleChanged -= HandleRoleChanged;
            }

            SetControlsActive(false);
        }

        private void Update()
        {
            if (controlsActive != ShouldShow)
            {
                SetControlsActive(ShouldShow);
            }

            if (!controlsActive) return;

            QueueVirtualInputState();
            LookInput = Vector2.zero;
            randomMorphPressed = false;
            precisionMorphPressed = false;
            lockPressed = false;
            jumpPressed = false;
            shockPressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!controlsActive) return;

            Transform target = GetPointerTarget(eventData);
            if (IsTargetInside(target, randomMorphButton))
            {
                randomMorphPressed = true;
                OnRandomMorphRequested?.Invoke();
            }
            else if (IsTargetInside(target, precisionMorphButton))
            {
                precisionMorphPressed = true;
                OnPrecisionMorphRequested?.Invoke();
            }
            else if (IsTargetInside(target, lockButton))
            {
                lockPressed = true;
                OnLockRequested?.Invoke();
            }
            else if (IsTargetInside(target, hiderJumpButton) || IsTargetInside(target, seekerJumpButton))
            {
                jumpPressed = true;
                OnJumpRequested?.Invoke();
            }
            else if (IsTargetInside(target, shockButton))
            {
                shockPressed = true;
                OnShockRequested?.Invoke();
            }
            else if (IsTargetInside(target, zoomButton))
            {
                zoomPointerId = eventData.pointerId;
                SetZoomHeld(true);
            }
            else if (IsTargetInside(target, focusButton))
            {
                focusPointerId = eventData.pointerId;
                SetFocusHeld(true);
            }
            else if (IsTargetInside(target, movementArea) && movementPointerId == int.MinValue)
            {
                movementPointerId = eventData.pointerId;
                UpdateJoystick(eventData);
            }
            else if (IsTargetInside(target, lookArea) && lookPointerId == int.MinValue)
            {
                lookPointerId = eventData.pointerId;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!controlsActive) return;

            if (eventData.pointerId == movementPointerId)
            {
                UpdateJoystick(eventData);
            }
            else if (eventData.pointerId == lookPointerId)
            {
                Vector2 delta = eventData.delta * lookSensitivity;
                LookInput += delta;
                OnLookDragged?.Invoke(delta);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == movementPointerId)
            {
                movementPointerId = int.MinValue;
                SetMoveInput(Vector2.zero);
                if (joystickKnob != null) joystickKnob.anchoredPosition = Vector2.zero;
            }

            if (eventData.pointerId == lookPointerId)
            {
                lookPointerId = int.MinValue;
            }

            if (eventData.pointerId == zoomPointerId)
            {
                zoomPointerId = int.MinValue;
                SetZoomHeld(false);
            }

            if (eventData.pointerId == focusPointerId)
            {
                focusPointerId = int.MinValue;
                SetFocusHeld(false);
            }
        }

        private void UpdateJoystick(PointerEventData eventData)
        {
            if (movementArea == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    movementArea,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localPoint))
            {
                return;
            }

            float radius = Mathf.Max(1f, Mathf.Min(movementArea.rect.width, movementArea.rect.height) * 0.5f);
            Vector2 normalized = Vector2.ClampMagnitude(localPoint / radius, 1f);
            SetMoveInput(normalized);

            if (joystickKnob != null)
            {
                joystickKnob.anchoredPosition = normalized * radius * 0.55f;
            }
        }

        private void SetMoveInput(Vector2 input)
        {
            if (MoveInput == input) return;
            MoveInput = input;
            OnMoveChanged?.Invoke(input);
        }

        private void SetZoomHeld(bool held)
        {
            if (ZoomHeld == held) return;
            ZoomHeld = held;
            OnZoomChanged?.Invoke(held);
        }

        private void SetFocusHeld(bool held)
        {
            if (FocusHeld == held) return;
            FocusHeld = held;
            OnFocusChanged?.Invoke(held);
        }

        private void QueueVirtualInputState()
        {
            if (virtualKeyboard == null || virtualMouse == null) return;

            List<Key> pressedKeys = new List<Key>(9);
            if (MoveInput.y > 0.15f) pressedKeys.Add(Key.W);
            if (MoveInput.y < -0.15f) pressedKeys.Add(Key.S);
            if (MoveInput.x < -0.15f) pressedKeys.Add(Key.A);
            if (MoveInput.x > 0.15f) pressedKeys.Add(Key.D);
            if (randomMorphPressed) pressedKeys.Add(Key.R);
            if (precisionMorphPressed) pressedKeys.Add(Key.E);
            if (lockPressed) pressedKeys.Add(Key.Q);
            if (jumpPressed) pressedKeys.Add(Key.Space);
            if (FocusHeld) pressedKeys.Add(Key.F);

            InputSystem.QueueStateEvent(virtualKeyboard, new KeyboardState(pressedKeys.ToArray()));

            MouseState mouseState = new MouseState { delta = LookInput };
            mouseState = mouseState.WithButton(MouseButton.Left, shockPressed);
            mouseState = mouseState.WithButton(MouseButton.Right, ZoomHeld);
            InputSystem.QueueStateEvent(virtualMouse, mouseState);
        }

        private void SetControlsActive(bool active)
        {
            controlsActive = active;

            if (controlsVisualRoot != null && controlsVisualRoot != gameObject)
            {
                controlsVisualRoot.SetActive(active);
            }

            if (active)
            {
                if (virtualKeyboard == null) virtualKeyboard = InputSystem.AddDevice<Keyboard>();
                if (virtualMouse == null) virtualMouse = InputSystem.AddDevice<Mouse>();
            }
            else
            {
                ResetTouchState();
                RemoveVirtualDevices();
            }
        }

        private void ResetTouchState()
        {
            movementPointerId = int.MinValue;
            lookPointerId = int.MinValue;
            zoomPointerId = int.MinValue;
            focusPointerId = int.MinValue;
            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            ZoomHeld = false;
            FocusHeld = false;
            if (joystickKnob != null) joystickKnob.anchoredPosition = Vector2.zero;
        }

        private void RemoveVirtualDevices()
        {
            if (virtualKeyboard != null && virtualKeyboard.added)
            {
                InputSystem.RemoveDevice(virtualKeyboard);
            }
            if (virtualMouse != null && virtualMouse.added)
            {
                InputSystem.RemoveDevice(virtualMouse);
            }
            virtualKeyboard = null;
            virtualMouse = null;
        }

        private void HandleRoleChanged(RoleSwitchManager.LocalPlayerRole role)
        {
            bool isHider = role == RoleSwitchManager.LocalPlayerRole.Hider;
            if (hiderActionsPanel != null) hiderActionsPanel.SetActive(isHider);
            if (seekerActionsPanel != null) seekerActionsPanel.SetActive(!isHider);
        }

        private static Transform GetPointerTarget(PointerEventData eventData)
        {
            GameObject target = eventData.pointerPressRaycast.gameObject != null
                ? eventData.pointerPressRaycast.gameObject
                : eventData.pointerCurrentRaycast.gameObject;
            return target != null ? target.transform : null;
        }

        private static bool IsTargetInside(Transform target, RectTransform area)
        {
            return target != null && area != null && (target == area || target.IsChildOf(area));
        }
    }
}
