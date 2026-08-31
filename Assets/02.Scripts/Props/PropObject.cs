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

        [Header("컴포넌트 캐싱 (비어있을 시 자동 탐색)")]
        [SerializeField] private MeshFilter meshFilter;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private Collider sourceCollider;

        public string PropName => string.IsNullOrEmpty(propName) ? gameObject.name : propName;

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
        }

        public Mesh GetMesh()
        {
            return meshFilter != null ? meshFilter.sharedMesh : null;
        }

        public Material[] GetMaterials()
        {
            return meshRenderer != null ? meshRenderer.sharedMaterials : new Material[0];
        }

        public Vector3 GetScale()
        {
            return transform.localScale;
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
