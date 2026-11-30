using Unity.Netcode;
using UnityEngine;

namespace SHIC.Core
{
    public class BoothBootstrap : MonoBehaviour
    {
        [SerializeField] private GameObject sessionPrefab;
        private void Awake()
        {
            if (NetworkManager.Singleton == null && BoothSessionFlow.Instance == null)
                Instantiate(sessionPrefab);
        }
    }
}
