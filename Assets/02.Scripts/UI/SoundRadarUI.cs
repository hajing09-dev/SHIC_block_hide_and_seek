using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SHIC.Audio;
using SHIC.Seeker;

namespace SHIC.UI
{
    /// <summary>
    /// 도망자의 고장음 위치를 술래 화면 가장자리의 방향 핑으로 표시한다.
    /// </summary>
    public class SoundRadarUI : MonoBehaviour
    {
        [Header("술래 참조")]
        [SerializeField] private SeekerController seekerController;
        [SerializeField] private Camera seekerCamera;

        [Header("UI 참조")]
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform indicatorRoot;
        [SerializeField] private Image directionIndicator;
        [SerializeField] private CanvasGroup indicatorCanvasGroup;
        [SerializeField] private TextMeshProUGUI distanceText;

        [Header("표시 설정")]
        [SerializeField] private float visibleDuration = 4f;
        [SerializeField] private float fadeDuration = 1.25f;
        [SerializeField] private float edgePadding = 70f;
        [SerializeField] private float normalScale = 1f;
        [SerializeField] private float focusedScale = 1.3f;
        [SerializeField] private float normalAlpha = 0.65f;
        [SerializeField] private Color normalColor = new Color(0.3f, 0.85f, 1f, 1f);
        [SerializeField] private Color focusedColor = new Color(1f, 0.9f, 0.15f, 1f);

        private Vector3 lastSoundPosition;
        private float remainingVisibleTime;
        private bool hasActivePing;

        private void Awake()
        {
            ResolveReferences();
            HideImmediately();
        }

        private void OnEnable()
        {
            ResolveReferences();
            SoundHintModule.OnSoundEmittedGlobal += HandleSoundEmitted;
        }

        private void OnDisable()
        {
            SoundHintModule.OnSoundEmittedGlobal -= HandleSoundEmitted;
        }

        private void Update()
        {
            if (!hasActivePing || seekerCamera == null || indicatorRoot == null) return;

            remainingVisibleTime -= Time.deltaTime;
            if (remainingVisibleTime <= 0f)
            {
                HideImmediately();
                return;
            }

            UpdateIndicatorPosition();
            UpdateIndicatorVisuals();
        }

        private void HandleSoundEmitted(Vector3 worldPosition, Transform emitter)
        {
            lastSoundPosition = worldPosition;
            remainingVisibleTime = visibleDuration;
            hasActivePing = true;

            if (indicatorRoot != null)
            {
                indicatorRoot.gameObject.SetActive(true);
            }

            UpdateIndicatorPosition();
            UpdateIndicatorVisuals();
        }

        private void UpdateIndicatorPosition()
        {
            RectTransform boundsRect = canvasRect != null
                ? canvasRect
                : transform as RectTransform;
            if (boundsRect == null) return;

            Vector3 viewportPoint = seekerCamera.WorldToViewportPoint(lastSoundPosition);
            Vector2 fromCenter = new Vector2(viewportPoint.x - 0.5f, viewportPoint.y - 0.5f);

            if (viewportPoint.z < 0f)
            {
                fromCenter = -fromCenter;
            }

            if (fromCenter.sqrMagnitude < 0.0001f)
            {
                fromCenter = Vector2.up;
            }

            Vector2 direction = fromCenter.normalized;
            float halfWidth = Mathf.Max(1f, boundsRect.rect.width * 0.5f - edgePadding);
            float halfHeight = Mathf.Max(1f, boundsRect.rect.height * 0.5f - edgePadding);
            float xDistance = Mathf.Abs(direction.x) > 0.0001f
                ? halfWidth / Mathf.Abs(direction.x)
                : float.PositiveInfinity;
            float yDistance = Mathf.Abs(direction.y) > 0.0001f
                ? halfHeight / Mathf.Abs(direction.y)
                : float.PositiveInfinity;

            indicatorRoot.anchoredPosition = direction * Mathf.Min(xDistance, yDistance);
            indicatorRoot.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);

            if (distanceText != null)
            {
                float distance = Vector3.Distance(seekerCamera.transform.position, lastSoundPosition);
                distanceText.text = $"{distance:F0}m";
                distanceText.rectTransform.localRotation = Quaternion.Inverse(indicatorRoot.localRotation);
            }
        }

        private void UpdateIndicatorVisuals()
        {
            bool isFocused = seekerController != null && seekerController.IsFocusingHearing;
            float fade = fadeDuration > 0f
                ? Mathf.Clamp01(remainingVisibleTime / fadeDuration)
                : 1f;
            float alpha = (isFocused ? 1f : normalAlpha) * fade;

            if (indicatorCanvasGroup != null)
            {
                indicatorCanvasGroup.alpha = alpha;
            }

            indicatorRoot.localScale = Vector3.one * (isFocused ? focusedScale : normalScale);
            if (directionIndicator != null)
            {
                directionIndicator.color = isFocused ? focusedColor : normalColor;
            }

            if (distanceText != null)
            {
                Color textColor = isFocused ? focusedColor : normalColor;
                textColor.a = alpha;
                distanceText.color = textColor;
            }
        }

        private void ResolveReferences()
        {
            if (seekerController == null)
            {
                seekerController = FindFirstObjectByType<SeekerController>(FindObjectsInactive.Include);
            }

            if (seekerCamera == null && seekerController != null)
            {
                seekerCamera = seekerController.GetComponentInChildren<Camera>(true);
            }

            if (canvasRect == null)
            {
                Canvas parentCanvas = GetComponentInParent<Canvas>();
                if (parentCanvas != null)
                {
                    canvasRect = parentCanvas.transform as RectTransform;
                }
            }

            if (indicatorRoot == null && directionIndicator != null)
            {
                indicatorRoot = directionIndicator.rectTransform;
            }

            if (indicatorCanvasGroup == null && indicatorRoot != null)
            {
                indicatorCanvasGroup = indicatorRoot.GetComponent<CanvasGroup>();
            }
        }

        private void HideImmediately()
        {
            hasActivePing = false;
            remainingVisibleTime = 0f;

            if (indicatorCanvasGroup != null)
            {
                indicatorCanvasGroup.alpha = 0f;
            }

            if (indicatorRoot != null)
            {
                indicatorRoot.gameObject.SetActive(false);
            }
        }
    }
}
