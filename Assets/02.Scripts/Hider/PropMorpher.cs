using System;
using System.Collections.Generic;
using UnityEngine;
using SHIC.Props;

namespace SHIC.Hider
{
    /// <summary>
    /// 도망자가 사물의 형태(Mesh, Material, Collider)를 복제하여 변신하는 모듈.
    /// [2-Track 하이브리드 변신]:
    /// 1. 일반 무작위 변신 (무제한, 쿨타임 기반)
    /// 2. 정밀 타겟 복제 (라운드당 한정된 토큰/스택 소비)
    /// </summary>
    public class PropMorpher : MonoBehaviour
    {
        [Header("시각적 렌더러 참조")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private MeshFilter targetMeshFilter;
        [SerializeField] private MeshRenderer targetMeshRenderer;

        [Header("콜라이더 참조")]
        [SerializeField] private BoxCollider playerBoxCollider;
        [SerializeField] private CharacterController characterController;

        [Header("디버그 모드 (F4 키로 런타임 토글)")]
        [SerializeField] private bool debugMode = false;

        [Header("정밀 타겟 복제 토큰 설정")]
        [SerializeField] private int maxPrecisionTokens = 2;
        [SerializeField] private int currentPrecisionTokens = 2;

        [Header("변신 상태")]
        [SerializeField] private bool isMorphed = false;
        [SerializeField] private string currentPropName = "Default Robot";

        // 기본 로봇 원형 저장
        private Mesh defaultMesh;
        private Material[] defaultMaterials;
        private Vector3 defaultVisualScale;
        private Vector3 defaultVisualLocalPos;
        private Vector3 defaultColliderCenter;
        private Vector3 defaultColliderSize;
        private float defaultControllerHeight = 1.8f;
        private float defaultControllerRadius = 0.4f;
        private Vector3 defaultControllerCenter = new Vector3(0, 0.9f, 0);
        private float defaultControllerStepOffset = 0.3f;
        private float defaultSkinWidth = .08f;
        private float defaultMinMoveDistance;

        public GameObject VisualRoot => visualRoot;
        public bool IsMorphed => isMorphed;
        public string CurrentPropName => currentPropName;
        public int CurrentPrecisionTokens => currentPrecisionTokens;
        public int MaxPrecisionTokens => maxPrecisionTokens;
        public bool DebugMode
        {
            get => debugMode;
            set
            {
                debugMode = value;
                OnPrecisionTokensChanged?.Invoke(currentPrecisionTokens, maxPrecisionTokens);
            }
        }

        public event Action<string> OnMorphed;
        public event Action<string, bool> OnMorphedWithMode; // propName, isPrecision
        public event Action OnReverted;
        public event Action<int, int> OnPrecisionTokensChanged; // current, max
        public event Action<Vector3> OnMorphDimensionsChanged; // localSize

        private void Awake()
        {
            if (visualRoot == null && targetMeshFilter != null)
            {
                visualRoot = targetMeshFilter.gameObject;
            }
            if (visualRoot == null)
            {
                Transform vm = transform.Find("VisualModel");
                if (vm != null) visualRoot = vm.gameObject;
            }

            if (targetMeshFilter != null)
            {
                defaultMesh = targetMeshFilter.sharedMesh;
            }
            if (targetMeshRenderer != null)
            {
                defaultMaterials = targetMeshRenderer.sharedMaterials;
            }
            if (visualRoot != null)
            {
                defaultVisualScale = visualRoot.transform.localScale != Vector3.zero 
                    ? visualRoot.transform.localScale 
                    : new Vector3(0.8f, 0.9f, 0.8f);
                defaultVisualLocalPos = visualRoot.transform.localPosition;
            }
            else
            {
                defaultVisualScale = new Vector3(0.8f, 0.9f, 0.8f);
                defaultVisualLocalPos = new Vector3(0, 0.9f, 0);
            }

            if (playerBoxCollider != null)
            {
                playerBoxCollider.isTrigger = true;
                defaultColliderCenter = playerBoxCollider.center;
                defaultColliderSize = playerBoxCollider.size;
            }

            if (characterController != null)
            {
                defaultControllerHeight = characterController.height;
                defaultControllerRadius = characterController.radius;
                defaultSkinWidth = characterController.skinWidth;
                defaultMinMoveDistance = characterController.minMoveDistance;
                defaultControllerCenter = characterController.center;
                defaultControllerStepOffset = characterController.stepOffset;
            }

            currentPrecisionTokens = maxPrecisionTokens;
        }

        private void Start()
        {
            OnPrecisionTokensChanged?.Invoke(currentPrecisionTokens, maxPrecisionTokens);
        }

        /// <summary>
        /// 새로운 라운드 시작 시 정밀 복제권 충전
        /// </summary>
        public void ResetTokens()
        {
            currentPrecisionTokens = maxPrecisionTokens;
            OnPrecisionTokensChanged?.Invoke(currentPrecisionTokens, maxPrecisionTokens);
        }

        /// <summary>
        /// 대상 사물의 Mesh, Material, Collider 크기를 복제하여 변신
        /// </summary>
        public bool MorphTo(IProp prop, bool isPrecision = true)
        {
            if (prop == null) return false;
            if (prop is PropObject candidate && !candidate.IsMorphAllowed) return false;

            // 정밀 타겟 복제일 경우 토큰 잔여량 확인 및 차감 (디버그 모드일 때는 무제한 복제 허용)
            if (isPrecision && !debugMode)
            {
                if (currentPrecisionTokens <= 0)
                {
                    Debug.LogWarning("[PropMorpher] 정밀 복제권을 모두 소진했습니다! (일반 무작위 변신 R키를 사용하세요)");
                    return false;
                }
                currentPrecisionTokens--;
                OnPrecisionTokensChanged?.Invoke(currentPrecisionTokens, maxPrecisionTokens);
            }

            Mesh sourceMesh = prop.GetMesh();
            Material[] sourceMaterials = prop is PropObject configured ? configured.GetMorphMaterials() : prop.GetMaterials();

            if (sourceMesh == null)
            {
                Debug.LogWarning("[PropMorpher] 복제할 Mesh가 존재하지 않습니다.");
                return false;
            }

            // 1. 메시 & 머티리얼 적용 및 렌더러 활성화
            if (targetMeshFilter != null)
            {
                targetMeshFilter.sharedMesh = sourceMesh;
            }
            if (targetMeshRenderer != null)
            {
                targetMeshRenderer.sharedMaterials = sourceMaterials;
                targetMeshRenderer.enabled = true;
            }

            // 2. 사물 실제 스케일 및 바닥(Y=0) 피벗 정렬
            Vector3 propScale = prop.GetScale();
            if (propScale == Vector3.zero) propScale = Vector3.one;
            // Preserve authored pitch/roll (e.g. a mesh imported on its side); player controls yaw.
            var sourceTransform = (prop as Component)?.transform;
            Quaternion tilt = sourceTransform != null ? Quaternion.Inverse(Quaternion.Euler(0, sourceTransform.eulerAngles.y, 0)) *
                sourceTransform.rotation : Quaternion.identity;
            Bounds aligned = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = sourceMesh.bounds.center + Vector3.Scale(sourceMesh.bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 point = tilt * Vector3.Scale(corner, propScale);
                if (i == 0) aligned = new Bounds(point, Vector3.zero); else aligned.Encapsulate(point);
            }

            if (visualRoot != null)
            {
                visualRoot.transform.localScale = propScale;
                visualRoot.transform.localRotation = tilt;

                // 메쉬 바운드의 최하단(min.y)과 XZ 중심을 계산하여
                // 사물의 바닥면이 로컬 Y = 0에 닿고 중심이 로컬 (0, 0)에 오도록 정렬
                float bottomOffsetY = -aligned.min.y;
                float centerOffsetX = -aligned.center.x;
                float centerOffsetZ = -aligned.center.z;

                visualRoot.transform.localPosition = new Vector3(centerOffsetX, bottomOffsetY, centerOffsetZ);
            }

            // 3. 콜라이더 및 CharacterController 히트박스 크기 조정
            // 메쉬의 원본 바운드에 사물 스케일을 적용하여 회전 무관 순수 로컬 크기 산출
            Vector3 localSize = aligned.size;

            // 안전 가드: 크기가 너무 작지 않도록 보정
            localSize.x = Mathf.Max(localSize.x, 0.08f);
            localSize.y = Mathf.Max(localSize.y, 0.08f);
            localSize.z = Mathf.Max(localSize.z, 0.08f);

            // BoxCollider 크기 및 중심 (지면 Y=0 기준 밀착, Trigger로 설정하여 이동 충돌 간섭 차단 및 술래 사격 감지)
            if (playerBoxCollider != null)
            {
                playerBoxCollider.isTrigger = true;
                playerBoxCollider.size = localSize;
                playerBoxCollider.center = new Vector3(0, localSize.y * 0.5f, 0) + prop.GetCenterOffset();
            }

            // CharacterController 히트박스 동적 조정
            if (characterController != null)
            {
                characterController.enabled = false;

                // 짧은 수평 폭과 높이 안에 캡슐을 맞춰 얇고 긴 사물의 과대 반경을 방지한다.
                float minHorizontal = Mathf.Min(localSize.x, localSize.z);
                float idealRadius = Mathf.Min(minHorizontal * .45f, localSize.y * .45f);

                // 아주 작은 사물도 유지하되 반경은 0.025~0.45m로 제한한다.
                float ccRadius = Mathf.Clamp(idealRadius, 0.025f, 0.45f);
                // Unity CC 제약: height >= radius * 2.05f
                float ccHeight = Mathf.Max(localSize.y, ccRadius * 2.05f);

                characterController.radius = ccRadius;
                characterController.height = ccHeight;
                characterController.center = new Vector3(0, ccHeight * 0.5f, 0);
                characterController.skinWidth = Mathf.Clamp(ccRadius * .1f, .002f, .02f);
                characterController.minMoveDistance = 0;

                // 작은 사물에서 캡슐 붕괴 및 에러 방지용 stepOffset 동적 클램핑
                characterController.stepOffset = Mathf.Min(0.3f, ccHeight * 0.35f);

                characterController.enabled = true;
            }

            isMorphed = true;
            currentPropName = prop.PropName;
            OnMorphed?.Invoke(currentPropName);
            OnMorphedWithMode?.Invoke(currentPropName, isPrecision);
            OnMorphDimensionsChanged?.Invoke(localSize);

            string modeTag = debugMode ? "🛠️ [디버그 무제한]" : (isPrecision ? "🎯 [정밀 복제]" : "🎲 [무작위 변신]");
            Debug.Log($"[PropMorpher] {modeTag} '{currentPropName}'(으)로 변신 완료! (크기: {localSize}, 남은 복제권: {currentPrecisionTokens}/{maxPrecisionTokens})");
            return true;
        }

        /// <summary>
        /// 씬에 존재하는 유효한 사물 중 무작위 하나를 골라 변신 (토큰 소모 없음)
        /// </summary>
        public bool MorphToRandom()
        {
            PropObject[] allProps = UnityEngine.Object.FindObjectsByType<PropObject>(FindObjectsSortMode.None);
            List<PropObject> validProps = new List<PropObject>();

            foreach (var prop in allProps)
            {
                if (prop != null && prop.isActiveAndEnabled && !prop.transform.IsChildOf(transform) && prop.IsMorphAllowed)
                {
                    validProps.Add(prop);
                }
            }

            if (validProps.Count == 0)
            {
                Debug.LogWarning("[PropMorpher] 씬에서 변신 가능한 사물을 찾을 수 없습니다.");
                return false;
            }

            PropObject randomSelected = validProps[UnityEngine.Random.Range(0, validProps.Count)];
            return MorphTo(randomSelected, isPrecision: false);
        }

        /// <summary>
        /// 기본 탈주 로봇 외형으로 복구
        /// </summary>
        public void RevertMorph()
        {
            if (!isMorphed) return;

            if (targetMeshFilter != null)
            {
                targetMeshFilter.sharedMesh = defaultMesh;
            }
            if (targetMeshRenderer != null)
            {
                targetMeshRenderer.sharedMaterials = defaultMaterials;
                targetMeshRenderer.enabled = true;
            }
            if (visualRoot != null)
            {
                visualRoot.transform.localScale = defaultVisualScale != Vector3.zero ? defaultVisualScale : new Vector3(0.8f, 0.9f, 0.8f);
                visualRoot.transform.localPosition = defaultVisualLocalPos;
                visualRoot.transform.localRotation = Quaternion.identity;
            }
            if (playerBoxCollider != null)
            {
                playerBoxCollider.center = defaultColliderCenter;
                playerBoxCollider.size = defaultColliderSize;
            }
            if (characterController != null)
            {
                characterController.enabled = false;
                characterController.height = defaultControllerHeight > 0 ? defaultControllerHeight : 1.8f;
                characterController.radius = defaultControllerRadius > 0 ? defaultControllerRadius : 0.4f;
                characterController.center = defaultControllerCenter;
                characterController.stepOffset = defaultControllerStepOffset > 0 ? defaultControllerStepOffset : 0.3f;
                characterController.skinWidth = defaultSkinWidth;
                characterController.minMoveDistance = defaultMinMoveDistance;
                characterController.enabled = true;
            }

            isMorphed = false;
            currentPropName = "Default Robot";
            OnReverted?.Invoke();
            OnMorphDimensionsChanged?.Invoke(defaultColliderSize);
            Debug.Log("[PropMorpher] 기본 로봇 외형 및 히트박스로 복구되었습니다.");
        }
    }
}
