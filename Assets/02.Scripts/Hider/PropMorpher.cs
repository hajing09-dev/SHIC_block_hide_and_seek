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

        public bool IsMorphed => isMorphed;
        public string CurrentPropName => currentPropName;
        public int CurrentPrecisionTokens => currentPrecisionTokens;
        public int MaxPrecisionTokens => maxPrecisionTokens;

        public event Action<string> OnMorphed;
        public event Action<string, bool> OnMorphedWithMode; // propName, isPrecision
        public event Action OnReverted;
        public event Action<int, int> OnPrecisionTokensChanged; // current, max

        private void Awake()
        {
            if (visualRoot == null && targetMeshFilter != null)
            {
                visualRoot = targetMeshFilter.gameObject;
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
                defaultVisualScale = visualRoot.transform.localScale;
                defaultVisualLocalPos = visualRoot.transform.localPosition;
            }

            if (playerBoxCollider != null)
            {
                defaultColliderCenter = playerBoxCollider.center;
                defaultColliderSize = playerBoxCollider.size;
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

            // 정밀 타겟 복제일 경우 토큰 잔여량 확인 및 차감
            if (isPrecision)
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
            Material[] sourceMaterials = prop.GetMaterials();

            if (sourceMesh == null)
            {
                Debug.LogWarning("[PropMorpher] 복제할 Mesh가 존재하지 않습니다.");
                return false;
            }

            // 1. 메시 & 머티리얼 적용
            if (targetMeshFilter != null)
            {
                targetMeshFilter.sharedMesh = sourceMesh;
            }
            if (targetMeshRenderer != null)
            {
                targetMeshRenderer.sharedMaterials = sourceMaterials;
            }

            // 2. 콜라이더 및 크기 조정
            Collider sourceCol = prop.GetSourceCollider();
            if (playerBoxCollider != null && sourceCol != null)
            {
                Bounds bounds = sourceCol.bounds;
                Vector3 worldSize = bounds.size;
                Vector3 parentScale = transform.lossyScale;
                Vector3 localSize = new Vector3(
                    parentScale.x > 0 ? worldSize.x / parentScale.x : worldSize.x,
                    parentScale.y > 0 ? worldSize.y / parentScale.y : worldSize.y,
                    parentScale.z > 0 ? worldSize.z / parentScale.z : worldSize.z
                );

                playerBoxCollider.size = localSize;
                playerBoxCollider.center = new Vector3(0, localSize.y * 0.5f, 0) + prop.GetCenterOffset();

                if (characterController != null)
                {
                    characterController.height = Mathf.Max(localSize.y, 0.5f);
                    characterController.radius = Mathf.Max(Mathf.Max(localSize.x, localSize.z) * 0.5f, 0.2f);
                    characterController.center = playerBoxCollider.center;
                }
            }

            isMorphed = true;
            currentPropName = prop.PropName;
            OnMorphed?.Invoke(currentPropName);
            OnMorphedWithMode?.Invoke(currentPropName, isPrecision);
            Debug.Log($"[PropMorpher] '{(isPrecision ? "🎯 [정밀 복제]" : "🎲 [무작위 변신]")}' '{currentPropName}'(으)로 변신 완료! (남은 복제권: {currentPrecisionTokens}/{maxPrecisionTokens})");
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
                if (prop != null && prop.isActiveAndEnabled && !prop.transform.IsChildOf(transform) && prop.GetMesh() != null)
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
            }
            if (visualRoot != null)
            {
                visualRoot.transform.localScale = defaultVisualScale;
                visualRoot.transform.localPosition = defaultVisualLocalPos;
            }
            if (playerBoxCollider != null)
            {
                playerBoxCollider.center = defaultColliderCenter;
                playerBoxCollider.size = defaultColliderSize;
            }

            isMorphed = false;
            currentPropName = "Default Robot";
            OnReverted?.Invoke();
            Debug.Log("[PropMorpher] 기본 로봇 외형으로 복구되었습니다.");
        }
    }
}
