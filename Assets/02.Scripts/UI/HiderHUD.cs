using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SHIC.Hider;

namespace SHIC.UI
{
    /// <summary>
    /// 도망자의 변신 쿨타임, 정밀 복제권 잔여 수량, 고정 모드 상태, 위험 게이지를 표시하는 HUD
    /// </summary>
    public class HiderHUD : MonoBehaviour
    {
        [Header("도망자 컨트롤러 참조")]
        [SerializeField] private HiderController hiderController;
        [SerializeField] private PropMorpher propMorpher;

        [Header("변신 UI")]
        [SerializeField] private Image morphCooldownImage;
        [SerializeField] private TextMeshProUGUI currentPropText;
        [SerializeField] private TextMeshProUGUI precisionTokensText;

        [Header("고정 모드 UI")]
        [SerializeField] private GameObject lockModeIndicator;
        [SerializeField] private Slider lockRiskSlider;
        [SerializeField] private Image lockRiskFill;

        [Header("피격/회수 상태 UI")]
        [SerializeField] private GameObject capturedOverlay;

        private void Start()
        {
            if (hiderController == null) hiderController = GetComponentInParent<HiderController>();
            if (propMorpher == null && hiderController != null) propMorpher = hiderController.GetComponent<PropMorpher>();

            if (hiderController != null)
            {
                hiderController.OnLockModeChanged += UpdateLockModeUI;
                hiderController.OnCapturedEvent += HandleCapturedUI;
                hiderController.OnDebugModeChanged += HandleDebugModeUI;
            }

            if (propMorpher != null)
            {
                propMorpher.OnMorphed += (name) => UpdatePropText(name);
                propMorpher.OnReverted += () => UpdatePropText("Default Robot");
                propMorpher.OnPrecisionTokensChanged += UpdateTokensUI;
                UpdateTokensUI(propMorpher.CurrentPrecisionTokens, propMorpher.MaxPrecisionTokens);
            }

            if (capturedOverlay != null) capturedOverlay.SetActive(false);
            UpdateLockModeUI(false);
            UpdatePropText("Default Robot");
        }

        private void OnDestroy()
        {
            if (hiderController != null)
            {
                hiderController.OnLockModeChanged -= UpdateLockModeUI;
                hiderController.OnCapturedEvent -= HandleCapturedUI;
                hiderController.OnDebugModeChanged -= HandleDebugModeUI;
            }
            if (propMorpher != null)
            {
                propMorpher.OnPrecisionTokensChanged -= UpdateTokensUI;
            }
        }

        private void Update()
        {
            if (hiderController == null) return;

            // 변신 쿨타임 게이지 갱신
            if (morphCooldownImage != null)
            {
                morphCooldownImage.fillAmount = hiderController.MorphCooldownNormalized;
            }

            // 고정 지속 위험 게이지 갱신
            if (lockRiskSlider != null && hiderController.IsLocked)
            {
                lockRiskSlider.value = hiderController.LockRiskNormalized;
            }
        }

        private void UpdatePropText(string propName)
        {
            if (currentPropText != null)
            {
                string tag = (hiderController != null && hiderController.DebugMode) ? " [DEBUG: NO CD]" : "";
                currentPropText.text = $"DISGUISE: {propName.ToUpper()}{tag}";
            }
        }

        private void UpdateTokensUI(int current, int max)
        {
            if (precisionTokensText != null)
            {
                if (hiderController != null && hiderController.DebugMode)
                {
                    precisionTokensText.text = $"[E] PRECISION: [DEBUG: INF] [F4 HITBOX ON]";
                }
                else
                {
                    string icons = "";
                    for (int i = 0; i < max; i++)
                    {
                        icons += (i < current) ? "[*] " : "[-] ";
                    }
                    precisionTokensText.text = $"[E] PRECISION MORPH: {icons}({current}/{max})";
                }
            }
        }

        private void HandleDebugModeUI(bool isDebug)
        {
            if (propMorpher != null)
            {
                UpdateTokensUI(propMorpher.CurrentPrecisionTokens, propMorpher.MaxPrecisionTokens);
                UpdatePropText(propMorpher.CurrentPropName);
            }
        }

        private void UpdateLockModeUI(bool isLocked)
        {
            if (lockModeIndicator != null)
            {
                lockModeIndicator.SetActive(isLocked);
            }
            if (lockRiskSlider != null)
            {
                lockRiskSlider.gameObject.SetActive(isLocked);
                lockRiskSlider.value = 0f;
            }
        }

        private void HandleCapturedUI()
        {
            if (capturedOverlay != null)
            {
                capturedOverlay.SetActive(true);
            }
        }
    }
}
