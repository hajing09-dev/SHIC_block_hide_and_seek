using UnityEngine;

namespace SHIC.Props
{
    /// <summary>
    /// 도망자가 복제 및 변신할 수 있는 사물 인터페이스
    /// </summary>
    public interface IProp
    {
        string PropName { get; }
        Mesh GetMesh();
        Material[] GetMaterials();
        Vector3 GetScale();
        Vector3 GetCenterOffset();
        Collider GetSourceCollider();
    }
}
