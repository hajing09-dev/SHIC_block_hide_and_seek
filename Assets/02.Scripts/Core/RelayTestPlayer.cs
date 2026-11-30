using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SHIC.Core
{
    /// <summary>TSK-021 전용 서버 권한 이동 실험. 기존 게임 컨트롤러와 독립적이다.</summary>
    public class RelayTestPlayer : NetworkBehaviour
    {
        private Vector2 requestedMove;
        private Vector2 lastSent;
        private float nextSend;
        private float lastRequestTime;
        private RelayConnectionTest test;

        public override void OnNetworkSpawn()
        {
            if (IsOwner) test = FindFirstObjectByType<RelayConnectionTest>();
            if (IsServer)
                transform.position = new Vector3((OwnerClientId % 4) * 2f - 3f, 1f, 0);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                Vector2 move = Vector2.zero;
                var keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    move.x = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
                    move.y = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
                }
                if (test != null) move += test.TouchMove;
                move = Vector2.ClampMagnitude(move, 1);
                if (move != lastSent || Time.unscaledTime >= nextSend)
                {
                    SubmitMoveServerRpc(move);
                    lastSent = move;
                    nextSend = Time.unscaledTime + 0.1f;
                }
            }
            if (IsServer)
            {
                if (Time.unscaledTime - lastRequestTime > 0.5f) requestedMove = Vector2.zero;
                var pos = transform.position + new Vector3(requestedMove.x, 0, requestedMove.y) * (4f * Time.deltaTime);
                pos.x = Mathf.Clamp(pos.x, -8, 8);
                pos.z = Mathf.Clamp(pos.z, -8, 8);
                transform.position = pos;
            }
        }

        [ServerRpc]
        private void SubmitMoveServerRpc(Vector2 move)
        {
            if (float.IsNaN(move.x) || float.IsNaN(move.y) || float.IsInfinity(move.x) || float.IsInfinity(move.y)) return;
            requestedMove = Vector2.ClampMagnitude(move, 1);
            lastRequestTime = Time.unscaledTime;
        }
    }
}
