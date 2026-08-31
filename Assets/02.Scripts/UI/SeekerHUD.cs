using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SHIC.Core;
using SHIC.Seeker;

namespace SHIC.UI
{
    /// <summary>
    /// 술래의 배터리 잔량, 사격 과열, 생존 도망자 현황을 표시하는 HUD
    /// </summary>
    public class SeekerHUD : MonoBehaviour
    {
        [Header("배터리 UI")]
        [SerializeField] private Slider batterySlider;
        [SerializeField] private Image batteryFillImage;
        [SerializeField] private TextMeshProUGUI batteryTimerText;
        [SerializeField] private Color normalBatteryColor = new Color(0.2f, 0.8f, 1f);
        [SerializeField] private Color criticalBatteryColor = new Color(1f, 0.2f, 0.2f);

        [Header("상태 알림 UI")]
        [SerializeField] private GameObject overheatWarningUI;
        [SerializeField] private TextMeshProUGUI hiderCountText;
        [SerializeField] private GameObject lowBatteryGlitchOverlay;

        [Header("참조")]
        [SerializeField] private SeekerController seekerController;

        private void Start()
        {
            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.OnBatteryChanged += UpdateBatteryUI;
                BatteryManager.Instance.OnCriticalStateChanged += UpdateCriticalGlitchUI;
            }

            if (seekerController != null && seekerController.Blaster != null)
            {
                seekerController.Blaster.OnOverheatStateChanged += UpdateOverheatUI;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnHiderCapturedEvent += (hider) => UpdateHiderCountUI();
                GameManager.Instance.OnHiderRegistered += (hider) => UpdateHiderCountUI();
            }

            if (overheatWarningUI != null) overheatWarningUI.SetActive(false);
            if (lowBatteryGlitchOverlay != null) lowBatteryGlitchOverlay.SetActive(false);

            UpdateHiderCountUI();
        }

        private void OnDestroy()
        {
            if (BatteryManager.Instance != null)
            {
                BatteryManager.Instance.OnBatteryChanged -= UpdateBatteryUI;
                BatteryManager.Instance.OnCriticalStateChanged -= UpdateCriticalGlitchUI;
            }
            if (seekerController != null && seekerController.Blaster != null)
            {
                seekerController.Blaster.OnOverheatStateChanged -= UpdateOverheatUI;
            }
        }

        private void UpdateBatteryUI(float current, float max, float normalized)
        {
            if (batterySlider != null)
            {
                batterySlider.value = normalized;
            }

            if (batteryFillImage != null)
            {
                batteryFillImage.color = (normalized <= 0.2f) ? criticalBatteryColor : normalBatteryColor;
            }

            if (batteryTimerText != null)
            {
                int minutes = Mathf.FloorToInt(current / 60f);
                int seconds = Mathf.FloorToInt(current % 60f);
                batteryTimerText.text = $"{minutes:00}:{seconds:00}";
            }
        }

        private void UpdateOverheatUI(bool isOverheated)
        {
            if (overheatWarningUI != null)
            {
                overheatWarningUI.SetActive(isOverheated);
            }
        }

        private void UpdateCriticalGlitchUI(bool isCritical)
        {
            if (lowBatteryGlitchOverlay != null)
            {
                lowBatteryGlitchOverlay.SetActive(isCritical);
            }
        }

        private void UpdateHiderCountUI()
        {
            if (hiderCountText != null && GameManager.Instance != null)
            {
                hiderCountText.text = $"TARGET ROBOTS: {GameManager.Instance.ActiveHiderCount} / {GameManager.Instance.TotalHiderCount}";
            }
        }
    }
}
