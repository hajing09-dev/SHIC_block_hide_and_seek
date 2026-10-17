using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SHIC.Hider
{
    /// <summary>
    /// 디버그 모드(F4) 활성화 시, 도망자의 피격 판정(BoxCollider) 및 이동 충돌체(CharacterController) 히트박스를
    /// 네온 와이어프레임 및 반투명 볼륨으로 실시간 시각화하여 둘러주는 컴포넌트.
    /// </summary>
    public class HitboxVisualizer : MonoBehaviour
    {
        [Header("시각화 색상 설정")]
        [SerializeField] private Color boxHitboxColor = new Color(0f, 0.95f, 1f, 0.95f);       // 네온 시안 (피격 판정 박스)
        [SerializeField] private Color boxFillColor = new Color(0f, 0.85f, 1f, 0.12f);         // 반투명 시안 볼륨
        [SerializeField] private Color ccHitboxColor = new Color(0.2f, 1f, 0.25f, 0.9f);       // 네온 라임 그린 (이동 충돌체)
        [SerializeField] private float lineWidth = 0.02f;

        [Header("컴포넌트 참조")]
        [SerializeField] private HiderController hiderController;
        [SerializeField] private PropMorpher propMorpher;
        [SerializeField] private BoxCollider boxCollider;
        [SerializeField] private CharacterController characterController;

        private GameObject visualContainer;
        private LineRenderer boxWireframeRenderer;
        private GameObject boxFillObject;
        private LineRenderer ccWireframeRenderer;
        private Material boxWireMat;
        private Material boxFillMat;
        private Material ccWireMat;

        private bool isInitialized = false;

        private void Awake()
        {
            if (hiderController == null) hiderController = GetComponent<HiderController>();
            if (propMorpher == null) propMorpher = GetComponent<PropMorpher>();
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider>();
            if (characterController == null) characterController = GetComponent<CharacterController>();
        }

        private void Start()
        {
            InitializeVisualElements();

            if (hiderController != null)
            {
                hiderController.OnDebugModeChanged += HandleDebugModeChanged;
                SetVisibility(hiderController.DebugMode);
            }
            else
            {
                SetVisibility(false);
            }

            if (propMorpher != null)
            {
                propMorpher.OnMorphDimensionsChanged += HandleDimensionsChanged;
                propMorpher.OnReverted += HandleReverted;
            }
        }

        private void OnDestroy()
        {
            if (hiderController != null)
            {
                hiderController.OnDebugModeChanged -= HandleDebugModeChanged;
            }
            if (propMorpher != null)
            {
                propMorpher.OnMorphDimensionsChanged -= HandleDimensionsChanged;
                propMorpher.OnReverted -= HandleReverted;
            }

            if (visualContainer != null)
            {
                Destroy(visualContainer);
            }
            if (boxWireMat != null) Destroy(boxWireMat);
            if (boxFillMat != null) Destroy(boxFillMat);
            if (ccWireMat != null) Destroy(ccWireMat);
        }

        private void LateUpdate()
        {
            if (visualContainer == null || !visualContainer.activeSelf) return;

            UpdateHitboxShapes();
        }

        private void InitializeVisualElements()
        {
            if (isInitialized) return;

            visualContainer = new GameObject("Hitbox_Debug_Visualizer");
            visualContainer.transform.SetParent(transform, false);

            boxWireMat = CreateUnlitMaterial(boxHitboxColor, false);
            boxFillMat = CreateUnlitMaterial(boxFillColor, true);
            ccWireMat = CreateUnlitMaterial(ccHitboxColor, false);

            // 1. BoxCollider 와이어프레임 LineRenderer 생성
            GameObject boxWireObj = new GameObject("BoxCollider_Wireframe");
            boxWireObj.transform.SetParent(visualContainer.transform, false);
            boxWireframeRenderer = boxWireObj.AddComponent<LineRenderer>();
            SetupLineRenderer(boxWireframeRenderer, boxWireMat, lineWidth);

            // 2. BoxCollider 반투명 채우기 큐브 생성
            boxFillObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boxFillObject.name = "BoxCollider_Fill";
            boxFillObject.transform.SetParent(visualContainer.transform, false);
            Collider fillCol = boxFillObject.GetComponent<Collider>();
            if (fillCol != null) Destroy(fillCol);
            MeshRenderer fillRenderer = boxFillObject.GetComponent<MeshRenderer>();
            if (fillRenderer != null)
            {
                fillRenderer.material = boxFillMat;
                fillRenderer.shadowCastingMode = ShadowCastingMode.Off;
                fillRenderer.receiveShadows = false;
            }

            // 3. CharacterController 와이어프레임 LineRenderer 생성
            GameObject ccWireObj = new GameObject("CharacterController_Wireframe");
            ccWireObj.transform.SetParent(visualContainer.transform, false);
            ccWireframeRenderer = ccWireObj.AddComponent<LineRenderer>();
            SetupLineRenderer(ccWireframeRenderer, ccWireMat, lineWidth * 0.85f);

            isInitialized = true;
            UpdateHitboxShapes();
        }

        private void SetupLineRenderer(LineRenderer lr, Material mat, float width)
        {
            lr.material = mat;
            lr.useWorldSpace = false;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.loop = false;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
        }

        private Material CreateUnlitMaterial(Color color, bool isTransparent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");

            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (isTransparent)
            {
                mat.SetFloat("_Surface", 1); // Transparent
                mat.SetFloat("_Blend", 0);   // Alpha
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.SetFloat("_Cull", (int)CullMode.Off); // 양면 렌더링
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = (int)RenderQueue.Transparent + 10;
            }
            else
            {
                mat.renderQueue = (int)RenderQueue.Transparent + 20;
            }

            return mat;
        }

        public void SetVisibility(bool visible)
        {
            if (visualContainer != null)
            {
                visualContainer.SetActive(visible);
                if (visible)
                {
                    UpdateHitboxShapes();
                }
            }
        }

        private void HandleDebugModeChanged(bool isDebug)
        {
            SetVisibility(isDebug);
        }

        private void HandleDimensionsChanged(Vector3 newSize)
        {
            if (visualContainer != null && visualContainer.activeSelf)
            {
                UpdateHitboxShapes();
            }
        }

        private void HandleReverted()
        {
            if (visualContainer != null && visualContainer.activeSelf)
            {
                UpdateHitboxShapes();
            }
        }

        private void UpdateHitboxShapes()
        {
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider>();
            if (characterController == null) characterController = GetComponent<CharacterController>();

            // 1. BoxCollider 시각화 갱신
            if (boxCollider != null && boxCollider.enabled)
            {
                Vector3 center = boxCollider.center;
                Vector3 size = boxCollider.size;

                if (boxFillObject != null)
                {
                    boxFillObject.transform.localPosition = center;
                    boxFillObject.transform.localScale = size;
                }

                if (boxWireframeRenderer != null)
                {
                    Vector3 h = size * 0.5f;
                    Vector3 p0 = center + new Vector3(-h.x, -h.y, -h.z);
                    Vector3 p1 = center + new Vector3( h.x, -h.y, -h.z);
                    Vector3 p2 = center + new Vector3( h.x, -h.y,  h.z);
                    Vector3 p3 = center + new Vector3(-h.x, -h.y,  h.z);
                    Vector3 p4 = center + new Vector3(-h.x,  h.y, -h.z);
                    Vector3 p5 = center + new Vector3( h.x,  h.y, -h.z);
                    Vector3 p6 = center + new Vector3( h.x,  h.y,  h.z);
                    Vector3 p7 = center + new Vector3(-h.x,  h.y,  h.z);

                    Vector3[] boxPoints = new Vector3[]
                    {
                        p0, p1, p2, p3, p0,
                        p4, p5, p6, p7, p4,
                        p5, p1,
                        p2, p6,
                        p7, p3
                    };

                    boxWireframeRenderer.positionCount = boxPoints.Length;
                    boxWireframeRenderer.SetPositions(boxPoints);
                }
            }

            // 2. CharacterController 시각화 갱신
            if (characterController != null && characterController.enabled && ccWireframeRenderer != null)
            {
                Vector3 center = characterController.center;
                float radius = characterController.radius;
                float height = characterController.height;
                float halfH = height * 0.5f;

                int segments = 12;
                List<Vector3> ccPoints = new List<Vector3>();

                float bottomY = center.y - halfH;
                float topY = center.y + halfH;

                // 바닥 원 루프
                for (int i = 0; i <= segments; i++)
                {
                    float rad = i * Mathf.PI * 2f / segments;
                    ccPoints.Add(new Vector3(Mathf.Cos(rad) * radius, bottomY, Mathf.Sin(rad) * radius));
                }

                // 기둥 1 (0도에서 위로)
                ccPoints.Add(new Vector3(radius, topY, 0f));

                // 상단 원 루프
                for (int i = 0; i <= segments; i++)
                {
                    float rad = i * Mathf.PI * 2f / segments;
                    ccPoints.Add(new Vector3(Mathf.Cos(rad) * radius, topY, Mathf.Sin(rad) * radius));
                }

                // 기둥 2, 3, 4
                ccPoints.Add(new Vector3(0f, topY, radius));
                ccPoints.Add(new Vector3(0f, bottomY, radius));
                ccPoints.Add(new Vector3(0f, bottomY, -radius));
                ccPoints.Add(new Vector3(0f, topY, -radius));
                ccPoints.Add(new Vector3(-radius, topY, 0f));
                ccPoints.Add(new Vector3(-radius, bottomY, 0f));

                ccWireframeRenderer.positionCount = ccPoints.Count;
                ccWireframeRenderer.SetPositions(ccPoints.ToArray());
            }
        }

        private void OnDrawGizmos()
        {
            if (hiderController != null && !hiderController.DebugMode) return;

            // Scene View용 보조 기즈모 출력
            if (boxCollider != null)
            {
                Gizmos.color = boxHitboxColor;
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawWireCube(boxCollider.center, boxCollider.size);
            }

            if (characterController != null)
            {
                Gizmos.color = ccHitboxColor;
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawWireSphere(characterController.center + Vector3.up * (characterController.height * 0.5f - characterController.radius), characterController.radius);
                Gizmos.DrawWireSphere(characterController.center - Vector3.up * (characterController.height * 0.5f - characterController.radius), characterController.radius);
            }
        }
    }
}
