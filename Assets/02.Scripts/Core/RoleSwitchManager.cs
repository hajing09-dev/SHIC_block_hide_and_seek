using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using SHIC.Hider;
using SHIC.Seeker;
using SHIC.UI;

namespace SHIC.Core
{
    /// <summary>
    /// 한 PC에서 도망자와 술래의 조작권, 카메라, HUD를 전환한다.
    /// </summary>
    public class RoleSwitchManager : MonoBehaviour
    {
        public enum LocalPlayerRole
        {
            Hider,
            Seeker
        }

        [Header("플레이어 컨트롤러")]
        [SerializeField] private HiderController hiderController;
        [SerializeField] private SeekerController seekerController;

        [Header("역할별 카메라")]
        [SerializeField] private Camera hiderCamera;
        [SerializeField] private Camera seekerCamera;

        [Header("역할별 HUD")]
        [SerializeField] private HiderHUD hiderHUD;
        [SerializeField] private SeekerHUD seekerHUD;

        [Header("초기 역할")]
        [SerializeField] private LocalPlayerRole initialRole = LocalPlayerRole.Hider;

        public LocalPlayerRole CurrentRole { get; private set; }

        public event Action<LocalPlayerRole> OnRoleChanged;

        private void Awake()
        {
            ResolveReferences();
            ApplyInitialRoleViewState();
        }

        private IEnumerator Start()
        {
            // 각 컨트롤러와 HUD의 Start 등록이 끝난 뒤 최종 활성화 상태 확정
            yield return null;
            SwitchRole(initialRole);
        }

        private void ApplyInitialRoleViewState()
        {
            // 시작 프레임에 여러 AudioListener가 활성화되어 경고가 뜨는 것을 방지
            bool useHider = initialRole == LocalPlayerRole.Hider;
            SetViewEnabled(hiderCamera, useHider);
            SetViewEnabled(seekerCamera, !useHider);

            // 씬에 남아있는 불필요한 기본 Main Camera의 AudioListener가 있다면 비활성화
            AudioListener[] allListeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var listener in allListeners)
            {
                if (useHider && hiderCamera != null && listener.gameObject != hiderCamera.gameObject)
                {
                    listener.enabled = false;
                }
                else if (!useHider && seekerCamera != null && listener.gameObject != seekerCamera.gameObject)
                {
                    listener.enabled = false;
                }
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.f1Key.wasPressedThisFrame)
            {
                SwitchRole(LocalPlayerRole.Hider);
            }
            else if (keyboard.f2Key.wasPressedThisFrame)
            {
                SwitchRole(LocalPlayerRole.Seeker);
            }
        }

        public void SwitchToHider()
        {
            SwitchRole(LocalPlayerRole.Hider);
        }

        public void SwitchToSeeker()
        {
            SwitchRole(LocalPlayerRole.Seeker);
        }

        public void SwitchRole(LocalPlayerRole role)
        {
            ResolveReferences();

            bool useHider = role == LocalPlayerRole.Hider;
            SetControllerEnabled(hiderController, useHider);
            SetControllerEnabled(seekerController, !useHider);
            SetViewEnabled(hiderCamera, useHider);
            SetViewEnabled(seekerCamera, !useHider);
            SetHudEnabled(hiderHUD, useHider);
            SetHudEnabled(seekerHUD, !useHider);

            CurrentRole = role;
            OnRoleChanged?.Invoke(role);
            Debug.Log($"[RoleSwitchManager] 조작 역할 전환: {role}");
        }

        private void ResolveReferences()
        {
            if (hiderController == null)
            {
                HiderController[] hiders = FindObjectsByType<HiderController>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

                foreach (HiderController candidate in hiders)
                {
                    if (candidate.GetComponent<HiderDummy>() == null)
                    {
                        hiderController = candidate;
                        break;
                    }
                }
            }

            if (seekerController == null)
            {
                seekerController = FindFirstObjectByType<SeekerController>(FindObjectsInactive.Include);
            }

            if (hiderCamera == null && hiderController != null)
            {
                hiderCamera = hiderController.GetComponentInChildren<Camera>(true);
            }

            if (seekerCamera == null && seekerController != null)
            {
                seekerCamera = seekerController.GetComponentInChildren<Camera>(true);
            }

            if (hiderHUD == null)
            {
                hiderHUD = FindFirstObjectByType<HiderHUD>(FindObjectsInactive.Include);
            }

            if (seekerHUD == null)
            {
                seekerHUD = FindFirstObjectByType<SeekerHUD>(FindObjectsInactive.Include);
            }
        }

        private static void SetControllerEnabled(Behaviour controller, bool enabled)
        {
            if (controller != null)
            {
                controller.enabled = enabled;
            }
        }

        private static void SetViewEnabled(Camera roleCamera, bool enabled)
        {
            if (roleCamera == null) return;

            roleCamera.enabled = enabled;
            AudioListener listener = roleCamera.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = enabled;
            }
        }

        private static void SetHudEnabled(MonoBehaviour hud, bool enabled)
        {
            if (hud != null)
            {
                hud.gameObject.SetActive(enabled);
            }
        }
    }
}
