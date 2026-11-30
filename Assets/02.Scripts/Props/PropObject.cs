using UnityEngine;

namespace SHIC.Props
{
    /// <summary>
    /// 맵에 배치되어 도망자가 위장하거나 술래가 조사할 수 있는 사물 컴포넌트
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PropObject : MonoBehaviour, IProp
    {
        [Header("사물 정보")]
        [SerializeField] private string propName = "Prop";
        [SerializeField] private Vector3 centerOffset = Vector3.zero;
        [Header("변신 품질 / 시연용 제외 설정")]
        [SerializeField] private bool allowMorph = true;
        [SerializeField] private bool allowSmallMorph;
        [Tooltip("단면 메쉬의 뒷면도 표시. 실제 구멍/없는 면을 메우지는 않습니다.")]
        [SerializeField] private bool doubleSidedMorph;
        [SerializeField] private Material[] morphMaterialOverrides;
        private Material[] correctedMaterials;
        public bool IsMorphAllowed
        {
            get
            {
                if (!allowMorph) return false;
                var mesh = GetMesh(); if (mesh == null) return false;
                var size = Vector3.Scale(mesh.bounds.size, GetScale());
                return allowSmallMorph || (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= .45f && size.x * size.y * size.z >= .02f);
            }
        }
        public Material[] GetMorphMaterials()
        {
            var source = morphMaterialOverrides != null && morphMaterialOverrides.Length > 0 ? morphMaterialOverrides : GetMaterials();
            if (!doubleSidedMorph) return source;
            if (correctedMaterials != null) return correctedMaterials;
            correctedMaterials = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == null) continue;
                var material = new Material(source[i]);
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0);
                if (material.HasProperty("_CullMode")) material.SetFloat("_CullMode", 0);
                correctedMaterials[i] = material;
            }
            return correctedMaterials;
        }
        private void OnDestroy()
        { if (correctedMaterials != null) foreach (var material in correctedMaterials) if (material != null) Destroy(material); }

        [Header("컴포넌트 캐싱 (비어있을 시 자동 탐색)")]
        [SerializeField] private Mesh originalMesh;
        [SerializeField] private MeshFilter meshFilter;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private Collider sourceCollider;

        public string PropName => string.IsNullOrEmpty(propName) ? gameObject.name : propName;
        public Mesh OriginalMesh { get => originalMesh; set => originalMesh = value; }

        private void Reset()
        {
            AutoSetupComponents();
        }

        private void Awake()
        {
            AutoSetupComponents();
        }

        public void AutoSetupComponents()
        {
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            if (sourceCollider == null) sourceCollider = GetComponent<Collider>();
            if (string.IsNullOrEmpty(propName)) propName = gameObject.name;

            // 정적 배칭(Static Batching)에 의해 메쉬가 병합되기 전의 순수 원본 에셋 메쉬 영구 보존
            if (originalMesh == null && meshFilter != null && meshFilter.sharedMesh != null && !meshFilter.sharedMesh.name.StartsWith("Combined Mesh"))
            {
                originalMesh = meshFilter.sharedMesh;
            }
            if (originalMesh == null)
            {
                MeshCollider mc = GetComponent<MeshCollider>();
                if (mc != null && mc.sharedMesh != null && !mc.sharedMesh.name.StartsWith("Combined Mesh"))
                {
                    originalMesh = mc.sharedMesh;
                }
            }
        }

        public Mesh GetMesh()
        {
            // 1순위: 에디터/초기화 시점에 캐싱된 순수 원본 에셋 메쉬
            if (originalMesh != null && !originalMesh.name.StartsWith("Combined Mesh"))
            {
                return originalMesh;
            }

            // 2순위: MeshCollider의 메쉬 (Unity Static Batching에 의해 절대 변형되지 않는 불변 원본)
            MeshCollider mc = GetComponent<MeshCollider>();
            if (mc != null && mc.sharedMesh != null && !mc.sharedMesh.name.StartsWith("Combined Mesh"))
            {
                originalMesh = mc.sharedMesh;
                return originalMesh;
            }

            // 3순위: MeshFilter의 메쉬 (배칭되지 않은 경우)
            if (meshFilter != null && meshFilter.sharedMesh != null && !meshFilter.sharedMesh.name.StartsWith("Combined Mesh"))
            {
                originalMesh = meshFilter.sharedMesh;
                return originalMesh;
            }

            return originalMesh != null ? originalMesh : (meshFilter != null ? meshFilter.sharedMesh : null);
        }

        public Material[] GetMaterials()
        {
            return meshRenderer != null ? meshRenderer.sharedMaterials : new Material[0];
        }

        public Vector3 GetScale()
        {
            Vector3 s = transform.lossyScale;
            return new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }

        public Vector3 GetCenterOffset()
        {
            return centerOffset;
        }

        public Collider GetSourceCollider()
        {
            return sourceCollider;
        }

        /// <summary>
        /// 술래가 오사했을 때 사물 흔들림 또는 스파크 피드백
        /// </summary>
        public void PlayHitFeedback()
        {
            // 간단한 흔들림 또는 사운드 연출
            Debug.Log($"[PropObject] 일반 사물 '{PropName}' 피격됨 (오인 사격)");
        }
    }
}
