using System.Collections;
using UnityEngine;

namespace SHIC.Hider
{
    /// <summary>
    /// 위장한 탈주 로봇에게 미세한 시각적 단서(미세 발광 LED 점 + 간헐적 기계 떨림/Twitch)를 부여하는 모듈.
    /// 술래가 우클릭 줌(Zoom View)으로 의심 사물을 관찰할 때 포착할 수 있다.
    /// </summary>
    public class RobotClueModule : MonoBehaviour
    {
        [Header("미세 LED 단서 설정")]
        [SerializeField] private bool enableLedClue = true;
        [SerializeField] private Color ledColor = new Color(0.15f, 0.9f, 1f, 1f); // 은은한 사이언/블루
        [SerializeField] private float ledSize = 0.045f; // 매우 작은 점 크기
        [SerializeField] private float ledPulseSpeed = 2.5f;

        [Header("미세 기계 떨림(Twitch) 단서 설정")]
        [SerializeField] private bool enableTwitchClue = true;
        [SerializeField] private float minTwitchInterval = 6f;
        [SerializeField] private float maxTwitchInterval = 10f;
        [SerializeField] private float twitchDuration = 0.15f;
        [SerializeField] private float twitchAngle = 1.8f; // 미세한 각도 흔들림

        [Header("컴포넌트 참조")]
        [SerializeField] private PropMorpher propMorpher;
        [SerializeField] private HiderController hiderController;
        [SerializeField] private Transform visualRoot;

        private GameObject ledObject;
        private MeshRenderer ledRenderer;
        private Material ledMaterial;
        private Coroutine twitchCoroutine;
        private Coroutine ledPulseCoroutine;
        private bool isClueActive = false;

        private void Awake()
        {
            if (propMorpher == null) propMorpher = GetComponent<PropMorpher>();
            if (hiderController == null) hiderController = GetComponent<HiderController>();
            if (visualRoot == null)
            {
                if (propMorpher != null && propMorpher.VisualRoot != null)
                    visualRoot = propMorpher.VisualRoot.transform;
                else
                    visualRoot = transform.Find("VisualModel");
            }
        }

        private void Start()
        {
            if (propMorpher != null)
            {
                propMorpher.OnMorphed += HandleMorphed;
                propMorpher.OnReverted += HandleReverted;
            }

            if (hiderController != null)
            {
                hiderController.OnCapturedEvent += HandleCaptured;
            }

            CreateLedIndicator();
        }

        private void OnDestroy()
        {
            if (propMorpher != null)
            {
                propMorpher.OnMorphed -= HandleMorphed;
                propMorpher.OnReverted -= HandleReverted;
            }
            if (hiderController != null)
            {
                hiderController.OnCapturedEvent -= HandleCaptured;
            }
            if (ledMaterial != null)
            {
                Destroy(ledMaterial);
            }
        }

        private void CreateLedIndicator()
        {
            if (ledObject != null) return;

            ledObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ledObject.name = "Robot_Clue_LED";
            ledObject.transform.SetParent(transform);
            ledObject.transform.localScale = Vector3.one * ledSize;

            Collider col = ledObject.GetComponent<Collider>();
            if (col != null) Destroy(col);

            ledRenderer = ledObject.GetComponent<MeshRenderer>();
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (unlitShader != null)
            {
                ledMaterial = new Material(unlitShader);
                ledMaterial.color = ledColor;
                if (ledMaterial.HasProperty("_BaseColor"))
                {
                    ledMaterial.SetColor("_BaseColor", ledColor);
                }
                ledRenderer.material = ledMaterial;
            }

            ledObject.SetActive(false);
        }

        private void HandleMorphed(string propName)
        {
            if (hiderController != null && hiderController.IsCaptured) return;

            if (visualRoot == null)
            {
                if (propMorpher != null && propMorpher.VisualRoot != null)
                    visualRoot = propMorpher.VisualRoot.transform;
                else
                    visualRoot = transform.Find("VisualModel");
            }

            isClueActive = true;
            PositionLedOnProp();

            if (enableLedClue && ledObject != null)
            {
                ledObject.SetActive(true);
                if (ledPulseCoroutine != null) StopCoroutine(ledPulseCoroutine);
                ledPulseCoroutine = StartCoroutine(LedPulseRoutine());
            }

            if (enableTwitchClue)
            {
                if (twitchCoroutine != null) StopCoroutine(twitchCoroutine);
                twitchCoroutine = StartCoroutine(PeriodicTwitchRoutine());
            }
        }

        private void HandleReverted()
        {
            DisableClues();
        }

        private void HandleCaptured()
        {
            DisableClues();
        }

        private void DisableClues()
        {
            isClueActive = false;
            if (ledObject != null) ledObject.SetActive(false);
            if (ledPulseCoroutine != null) StopCoroutine(ledPulseCoroutine);
            if (twitchCoroutine != null) StopCoroutine(twitchCoroutine);
        }

        /// <summary>
        /// 변신한 사물의 외곽 표면에 LED 점을 자연스럽게 배치
        /// </summary>
        private void PositionLedOnProp()
        {
            if (ledObject == null) return;

            BoxCollider boxCol = GetComponent<BoxCollider>();
            if (boxCol != null)
            {
                // 콜라이더 전면 상단 모서리 쪽에 미세하게 배치
                Vector3 center = boxCol.center;
                Vector3 size = boxCol.size;
                Vector3 localPos = center + new Vector3(size.x * 0.45f, size.y * 0.4f, size.z * 0.48f);
                ledObject.transform.localPosition = localPos;
            }
            else
            {
                ledObject.transform.localPosition = new Vector3(0.2f, 0.8f, 0.2f);
            }
        }

        private IEnumerator LedPulseRoutine()
        {
            while (isClueActive)
            {
                float t = (Mathf.Sin(Time.time * ledPulseSpeed) + 1f) * 0.5f; // 0.0 ~ 1.0
                float alpha = Mathf.Lerp(0.25f, 1f, t);

                if (ledMaterial != null)
                {
                    Color c = ledColor;
                    c.a = alpha;
                    if (ledMaterial.HasProperty("_BaseColor"))
                    {
                        ledMaterial.SetColor("_BaseColor", c);
                    }
                    else
                    {
                        ledMaterial.color = c;
                    }
                }
                yield return null;
            }
        }

        private IEnumerator PeriodicTwitchRoutine()
        {
            while (isClueActive)
            {
                float waitTime = Random.Range(minTwitchInterval, maxTwitchInterval);
                yield return new WaitForSeconds(waitTime);

                if (!isClueActive) break;

                // visualRoot 캐싱 보강
                if (visualRoot == null)
                {
                    if (propMorpher != null && propMorpher.VisualRoot != null)
                        visualRoot = propMorpher.VisualRoot.transform;
                    else
                        visualRoot = transform.Find("VisualModel");
                }

                // visualRoot가 없을 경우 절대 transform(루트/카메라)을 흔들지 않고 스킵
                if (visualRoot == null) continue;

                // 미세 떨림: 오직 visualRoot 로컬 회전만 변경하여 카메라 화면 흔들림 완전 차단
                Transform targetTransform = visualRoot;
                Quaternion originalRot = targetTransform.localRotation;
                float elapsed = 0f;

                while (elapsed < twitchDuration)
                {
                    elapsed += Time.deltaTime;
                    float wobble = Mathf.Sin(elapsed / twitchDuration * Mathf.PI * 4f) * twitchAngle;
                    targetTransform.localRotation = originalRot * Quaternion.Euler(wobble, 0f, -wobble * 0.5f);
                    yield return null;
                }

                targetTransform.localRotation = originalRot;
            }
        }
    }
}
