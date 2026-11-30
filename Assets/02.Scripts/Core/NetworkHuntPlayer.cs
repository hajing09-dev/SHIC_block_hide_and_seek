using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using SHIC.Hider;
using SHIC.Props;

namespace SHIC.Core
{
    /// <summary>소유자 즉시 이동 / 서버 권한 게임 규칙. 부스 MVP의 이동은 소유자 위치를 신뢰한다.</summary>
    [RequireComponent(typeof(CharacterController), typeof(PropMorpher), typeof(NetworkTransform))]
    public class NetworkHuntPlayer : NetworkBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Transform cameraPivot;
        public readonly NetworkVariable<bool> Seeker = new NetworkVariable<bool>();
        public readonly NetworkVariable<bool> Ready = new NetworkVariable<bool>();
        public readonly NetworkVariable<FixedString64Bytes> Nickname = new NetworkVariable<FixedString64Bytes>();
        public readonly NetworkVariable<bool> Captured = new NetworkVariable<bool>();
        public readonly NetworkVariable<bool> Locked = new NetworkVariable<bool>();
        private bool localLocked, lockPending;
        private uint lockRequestVersion, resetVersion;
        public bool IsLocked => IsOwner ? localLocked : Locked.Value;
        public bool IsLockPending => IsOwner && lockPending;
        public readonly NetworkVariable<int> PropId = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<int> Tokens = new NetworkVariable<int>(2);
        public readonly NetworkVariable<float> MorphCooldown = new NetworkVariable<float>();
        public readonly NetworkVariable<float> ShotCooldown = new NetworkVariable<float>();
        // yaw/pitch/FOV/aspect; sent only while a connected debug observer requests it.
        private readonly NetworkVariable<Vector4> debugCamera = new NetworkVariable<Vector4>(
            new Vector4(0, 0, 60, 16f / 9), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private float nextDebugSample;
        public void GetDebugView(out Pose cameraPose, out Vector3 eye, out float fov, out float aspect)
        {
            eye = transform.position + Vector3.up * cameraPivot.localPosition.y;
            if (IsOwner)
            {
                cameraPose = new Pose(view.transform.position, view.transform.rotation);
                fov = view.fieldOfView; aspect = view.aspect; return;
            }
            var data = debugCamera.Value;
            Quaternion rotation = Quaternion.Euler(data.y, data.x, 0);
            cameraPose = new Pose(eye + rotation * view.transform.localPosition, rotation);
            fov = Mathf.Clamp(data.z, 10, 150); aspect = Mathf.Clamp(data.w, .3f, 4);
        }
        private readonly NetworkVariable<double> moveUnlocks = new NetworkVariable<double>();
        private CharacterController controller;
        private NetworkTransform networkTransform;
        private PropMorpher morpher;
        private float yaw, pitch, aimYaw, aimPitch, verticalSpeed;
        private Renderer[] visuals;
        private BoxCollider hitCollider;
        public event System.Action LocalShotRequested;
        private float nextShotFeedback;
        internal Camera ViewCamera => view;
        public bool HasActiveAudioListener => view != null && view.enabled && view.GetComponent<AudioListener>() != null && view.GetComponent<AudioListener>().enabled;
        private Vector3 thirdPersonOffset;
        private int normalCullingMask;
        private CameraClearFlags normalClearFlags;
        private Color normalBackground;
        private Vector2 touchMove, latestMove;
        private bool pendingJump, touchZoom, uiBlocked;
        private float normalFov = 60;
        private RelayConnectionTest connection;
        private Vector3 lastSpawn;
        private Quaternion lastSpawnRotation = Quaternion.identity;
        private float jumpExpires, lastGrounded = float.NegativeInfinity, nextCopyProbe, messageExpires;
        private string copyHint = "복제할 사물을 조준하세요", actionMessage = "";
        public string CopyHint => Time.unscaledTime < messageExpires ? actionMessage : copyHint;
        public bool UnlimitedMorph => NetworkHuntRound.Instance != null && NetworkHuntRound.Instance.DebugUnlimitedMorph.Value;

        private void Awake()
        {
            // Configure before NetworkTransform.OnNetworkSpawn, including existing generated prefabs.
            networkTransform = GetComponent<NetworkTransform>();
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            networkTransform.PositionThreshold = .02f;
            networkTransform.RotAngleThreshold = .5f;
        }

        public override void OnNetworkSpawn()
        {
            controller = GetComponent<CharacterController>();
            localLocked = Locked.Value;
            morpher = GetComponent<PropMorpher>();
            visuals = GetComponentsInChildren<Renderer>(true);
            hitCollider = GetComponent<BoxCollider>();
            NetworkObject.DestroyWithScene = false;
            controller.enabled = IsOwner && !IsLocked && !Captured.Value;
            view.enabled = IsOwner;
            normalFov = view.fieldOfView;
            thirdPersonOffset = view.transform.localPosition;
            normalCullingMask = view.cullingMask; normalClearFlags = view.clearFlags; normalBackground = view.backgroundColor;
            connection = FindFirstObjectByType<RelayConnectionTest>();
            var listener = view.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = IsOwner;
            PropId.OnValueChanged += MorphChanged;
            morpher.OnMorphDimensionsChanged += ResizeCamera;
            if (IsServer) { Seeker.Value = OwnerClientId == NetworkManager.ServerClientId; ResetRound(); }
            ApplyMorph(PropId.Value);
        }

        public override void OnNetworkDespawn()
        {
            PropId.OnValueChanged -= MorphChanged;
            if (morpher != null) morpher.OnMorphDimensionsChanged -= ResizeCamera;
            if (view != null) view.enabled = false;
            var listener = view != null ? view.GetComponent<AudioListener>() : null;
            if (listener != null) listener.enabled = false;
        }

        private void ResizeCamera(Vector3 size)
        {
            if (cameraPivot != null) cameraPivot.localPosition = new Vector3(0, Seeker.Value ? 1.65f : Mathf.Clamp(size.y * 0.7f, 0.3f, 1.7f), 0);
        }

        private void MorphChanged(int oldId, int newId) { ApplyMorph(newId); }
        private void ApplyMorph(int id)
        {
            var round = NetworkHuntRound.Instance;
            if (morpher == null || round == null) return;
            if (hitCollider != null) hitCollider.isTrigger = true;
            if (id < 0) morpher.RevertMorph();
            else if (id < round.Props.Length && round.Props[id] != null)
                morpher.MorphTo(round.Props[id], false);
            ApplyLockCollision(round.IsSpawned);
        }

        public void ResetRound()
        {
            if (!IsServer) return;
            resetVersion++;
            Captured.Value = false; Locked.Value = false; PropId.Value = -1;
            Tokens.Value = 2; MorphCooldown.Value = ShotCooldown.Value = 0;
            verticalSpeed = 0; moveUnlocks.Value = 0;
            controller.enabled = false;
            var round = NetworkHuntRound.Instance;
            Pose spawn = round != null ? round.GetSpawn(OwnerClientId, Seeker.Value) :
                new Pose(new Vector3((OwnerClientId % 4) * 3 - 4.5f, .1f, Seeker.Value ? -7 : 3), Quaternion.identity);
            transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            ApplyMorph(-1);
            // The motion authority must publish the reset, otherwise an old owner position wins.
            ResetPositionClientRpc(spawn.position, spawn.rotation, resetVersion, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
            });
        }

        [ClientRpc]
        private void ResetPositionClientRpc(Vector3 position, Quaternion rotation, uint epoch, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner) return;
            resetVersion = epoch; localLocked = lockPending = false; lockRequestVersion++;
            lastSpawn = position; lastSpawnRotation = rotation;
            SetOwnerPosition(position, rotation);
        }

        private void SetOwnerPosition(Vector3 position, Quaternion rotation)
        {
            ResetTouchInput(); verticalSpeed = 0; yaw = rotation.eulerAngles.y; pitch = 0;
            nextShotFeedback = 0;
            lastGrounded = float.NegativeInfinity;
            controller.enabled = false;
            networkTransform.Teleport(position, rotation, transform.localScale);
            controller.enabled = NetworkHuntRound.Instance != null && NetworkHuntRound.Instance.IsSpawned;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var round = NetworkHuntRound.Instance;
            bool inGame = round != null && round.IsSpawned;
            view.transform.localPosition = Seeker.Value ? Vector3.zero : thirdPersonOffset;
            if (Seeker.Value) cameraPivot.localPosition = Vector3.up * 1.65f;
            bool blinded = inGame && Seeker.Value && round.Phase.Value == HuntPhase.Ready;
            view.cullingMask = blinded ? 0 : normalCullingMask;
            view.clearFlags = blinded ? CameraClearFlags.SolidColor : normalClearFlags;
            view.backgroundColor = blinded ? Color.black : normalBackground;
            view.enabled = IsOwner && inGame;
            var listener = view.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = IsOwner && inGame && !blinded;
            foreach (var visual in visuals) visual.enabled = inGame && !Captured.Value && !(IsOwner && Seeker.Value);
            ApplyLockCollision(inGame);
            if (!inGame) { if (IsOwner) ResetTouchInput(); return; }
            if (IsServer)
            {
                MorphCooldown.Value = Mathf.Max(0, MorphCooldown.Value - Time.deltaTime);
                ShotCooldown.Value = Mathf.Max(0, ShotCooldown.Value - Time.deltaTime);
            }
            if (!IsOwner) return;
            if (Captured.Value)
            {
                if (localLocked || lockPending) { localLocked = lockPending = false; lockRequestVersion++; }
                ResetTouchInput(); return;
            }
            if ((round.Phase.Value == HuntPhase.Ready || round.Phase.Value == HuntPhase.Hunting) && !round.ContainsPlayer(transform.position))
                SetOwnerPosition(lastSpawn, lastSpawnRotation);
            ReadInput();
            // Air lock holds the current pose; it intentionally suspends gravity as well as movement.
            if (IsLocked) { verticalSpeed = 0; pendingJump = false; latestMove = Vector2.zero; return; }
            bool canMove = !Captured.Value &&
                (round.Phase.Value == HuntPhase.Hunting || (round.Phase.Value == HuntPhase.Ready && !Seeker.Value));
            if (!canMove || (!UnlimitedMorph && NetworkManager.ServerTime.Time < moveUnlocks.Value))
                { pendingJump = false; latestMove = Vector2.zero; }
            else transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (controller.isGrounded && verticalSpeed <= 0) lastGrounded = Time.unscaledTime;
            float gravity = round.Balance != null ? round.Balance.MovementGravity : 18;
            float height = round.Balance != null ? round.Balance.JumpHeight : 1.6f;
            if (pendingJump && Time.unscaledTime <= jumpExpires && Time.unscaledTime - lastGrounded <= .1f)
            {
                verticalSpeed = Mathf.Sqrt(2 * gravity * height);
                pendingJump = false; lastGrounded = float.NegativeInfinity;
            }
            if (Time.unscaledTime > jumpExpires) pendingJump = false;
            Vector3 direction = transform.forward * latestMove.y + transform.right * latestMove.x;
            // Consume low-FPS frame time in small steps instead of silently slowing the game below 20 FPS.
            float remaining = Mathf.Min(Time.deltaTime, .2f);
            while (remaining > 0)
            {
                float dt = Mathf.Min(remaining, 1f / 60);
                if (controller.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
                verticalSpeed -= gravity * dt;
                var flags = controller.Move((direction * (Seeker.Value ? 6 : 5.5f) + Vector3.up * verticalSpeed) * dt);
                if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0;
                remaining = Mathf.Max(0, remaining - dt);
            }
        }

        private void LateUpdate()
        {
            if (IsSpawned && IsOwner && cameraPivot != null)
            {
                cameraPivot.rotation = Quaternion.Euler(pitch, yaw, 0);
                var round = NetworkHuntRound.Instance;
                if (round != null && round.IsSpawned && round.DebugTelemetryRequested.Value && Time.unscaledTime >= nextDebugSample)
                {
                    nextDebugSample = Time.unscaledTime + .1f;
                    debugCamera.Value = new Vector4(yaw, pitch, view.fieldOfView, view.aspect);
                }
            }
        }

        private void ReadInput()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = Vector2.zero;
            bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                (EventSystem.current.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null ||
                 EventSystem.current.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>() != null);
            bool acceptsInput = !uiBlocked && Application.isFocused && !typing && !Captured.Value;
            if (!acceptsInput) ResetTouchInput();
            if (acceptsInput && keyboard != null)
            {
                move = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                if (keyboard.rKey.wasPressedThisFrame) RequestRandomMorph();
                if (keyboard.eKey.wasPressedThisFrame) RequestPrecisionMorph();
                if (keyboard.qKey.wasPressedThisFrame) RequestLock();
                if (keyboard.spaceKey.wasPressedThisFrame) RequestJump();
            }
            if (acceptsInput && mouse != null && mouse.rightButton.isPressed)
            {
                ApplyLook(mouse.delta.ReadValue() * .15f);
            }
            // Preserve old standalone test buttons; booth play exclusively uses direct touch input.
            Vector2 legacyMove = BoothSessionFlow.Instance == null && connection != null ? connection.TouchMove : Vector2.zero;
            latestMove = acceptsInput ? Vector2.ClampMagnitude(move + touchMove + legacyMove, 1) : Vector2.zero;
            view.fieldOfView = acceptsInput && Seeker.Value && (touchZoom || (keyboard != null && keyboard.zKey.isPressed))
                ? normalFov * .6f : normalFov;
            if (acceptsInput && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) RequestFire();
            if (!Seeker.Value && Time.unscaledTime >= nextCopyProbe)
            {
                nextCopyProbe = Time.unscaledTime + .1f;
                if (!UnlimitedMorph && MorphCooldown.Value > 0) copyHint = $"R / E 공통 대기  {MorphCooldown.Value:F0}s";
                else if (!UnlimitedMorph && Tokens.Value <= 0) copyHint = "정밀 복제권을 모두 사용했습니다";
                else FindCopyTarget(out _, out copyHint);
            }
        }

        public void Turn(float amount) { if (IsOwner) yaw += amount; }
        private bool CanInput => IsSpawned && IsOwner && !uiBlocked && !Captured.Value && Application.isFocused;
        public void SetTouchMove(Vector2 value) { if (IsOwner) touchMove = CanInput ? Vector2.ClampMagnitude(value, 1) : Vector2.zero; }
        public void AddTouchLook(Vector2 delta)
        {
            if (!CanInput) return;
            ApplyLook(delta);
        }

        private void ApplyLook(Vector2 delta)
        {
            delta *= SHIC.UI.SeekPreferences.DragMultiplier;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y * SHIC.UI.SeekPreferences.VerticalSign, -65, 65);
        }
        public void RequestJump() { if (CanInput) { pendingJump = true; jumpExpires = Time.unscaledTime + .15f; } }
        public void SetTouchZoom(bool value) { touchZoom = value && CanInput && Seeker.Value; }
        public void ResetTouchInput()
        {
            touchMove = latestMove = Vector2.zero; touchZoom = pendingJump = false;
            if (view != null) view.fieldOfView = normalFov;
        }
        public void SetUIBlocked(bool value)
        {
            if (uiBlocked == value) return;
            uiBlocked = value; ResetTouchInput();
        }
        private void OnApplicationFocus(bool focused) { if (!focused) ResetTouchInput(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetTouchInput(); }
        public void RequestRandomMorph() { if (CanInput) MorphServerRpc(false, -1, Vector3.zero); }
        public void RequestPrecisionMorph()
        {
            if (!CanInput) return;
            int id = FindCopyTarget(out var point, out var hint);
            if (id < 0) { SetActionMessage(hint); return; }
            SetActionMessage("정밀 복제 요청 중…");
            MorphServerRpc(true, id, point);
        }
        public void RequestLock()
        {
            var round = NetworkHuntRound.Instance;
            if (!CanInput || Seeker.Value || round == null || !round.IsSpawned ||
                (round.Phase.Value != HuntPhase.Ready && round.Phase.Value != HuntPhase.Hunting)) return;
            localLocked = !localLocked; lockPending = true;
            uint request = ++lockRequestVersion;
            verticalSpeed = 0; pendingJump = false;
            if (localLocked) networkTransform.Teleport(transform.position, transform.rotation, transform.localScale);
            ApplyLockCollision(true);
            LockServerRpc(localLocked, transform.position, transform.rotation, request, resetVersion);
        }
        private void ApplyLockCollision(bool inGame)
        {
            bool solid = inGame && !Seeker.Value && !Captured.Value && IsLocked;
            // The owner capsule is disabled while its own solid box is active, avoiding self-collision.
            if (controller != null) controller.enabled = IsOwner && inGame && !Captured.Value && !solid;
            if (hitCollider != null)
            { hitCollider.isTrigger = !solid; hitCollider.enabled = inGame && !Captured.Value; }
        }
        public void RequestFire()
        {
            if (!CanInput) return;
            var round = NetworkHuntRound.Instance;
            if (Seeker.Value && round != null && round.Phase.Value == HuntPhase.Hunting && ShotCooldown.Value <= 0 && Time.unscaledTime >= nextShotFeedback)
            {
                nextShotFeedback = Time.unscaledTime + (round.Balance != null ? round.Balance.ShockCooldown : 2.5f);
                LocalShotRequested?.Invoke();
            }
            FireServerRpc(yaw, pitch);
        }
        public void ToggleReady() { if (IsOwner) ReadyServerRpc(); }
        public void SetNickname(string value)
        {
            if (!IsOwner || !IsSpawned) return;
            string clean = (value ?? "플레이어").Replace("\n", "").Replace("\r", "").Trim();
            if (string.IsNullOrEmpty(clean)) clean = "플레이어";
            if (clean.Length > 16) clean = clean.Substring(0, 16);
            SetNicknameServerRpc(new FixedString64Bytes(clean));
        }

        [ServerRpc]
        private void SetNicknameServerRpc(FixedString64Bytes value) { Nickname.Value = value; }

        [ServerRpc]
        private void ReadyServerRpc()
        {
            var flow = BoothSessionFlow.Instance;
            if (flow != null ? flow.CanJoin : NetworkHuntRound.Instance != null && NetworkHuntRound.Instance.Phase.Value == HuntPhase.Lobby)
                Ready.Value = !Ready.Value;
        }

        private bool HiderCanAct => !Seeker.Value && !Captured.Value && NetworkHuntRound.Instance != null &&
            (NetworkHuntRound.Instance.Phase.Value == HuntPhase.Ready || NetworkHuntRound.Instance.Phase.Value == HuntPhase.Hunting);

        [ServerRpc]
        private void LockServerRpc(bool wanted, Vector3 position, Quaternion rotation, uint request, uint epoch)
        {
            bool valid = HiderCanAct && epoch == resetVersion && Finite(position.x) && Finite(position.y) && Finite(position.z) &&
                Finite(rotation.x) && Finite(rotation.y) && Finite(rotation.z) && Finite(rotation.w) &&
                Quaternion.Dot(rotation, rotation) > .1f && NetworkHuntRound.Instance.ContainsPlayer(position);
            string reason = "지금은 고정할 수 없습니다.";
            if (valid && wanted)
            {
                rotation = rotation.normalized;
                Physics.SyncTransforms();
                Vector3 scale = transform.lossyScale;
                scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                var overlaps = Physics.OverlapBox(position + rotation * Vector3.Scale(hitCollider.center, scale),
                    Vector3.Scale(hitCollider.size * .5f, scale), rotation, ~0, QueryTriggerInteraction.Collide);
                foreach (var other in overlaps)
                {
                    if (other.transform.IsChildOf(transform)) continue;
                    if (other.isTrigger && other.GetComponentInParent<NetworkHuntPlayer>() == null) continue;
                    if (Physics.ComputePenetration(hitCollider, position, rotation, other, other.transform.position, other.transform.rotation,
                        out _, out float depth) && depth > .04f)
                    { valid = false; reason = "겹친 물체에서 벗어난 뒤 고정하세요."; break; }
                }
            }
            if (valid)
            {
                Locked.Value = wanted;
                if (wanted) transform.SetPositionAndRotation(position, rotation);
            }
            LockReplyClientRpc(request, epoch, Locked.Value, valid ? "" : reason, new ClientRpcParams
            { Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } } });
        }
        [ClientRpc]
        private void LockReplyClientRpc(uint request, uint epoch, bool locked, string reason, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner || request != lockRequestVersion || epoch != resetVersion) return;
            localLocked = locked && !Captured.Value; lockPending = false;
            verticalSpeed = 0; pendingJump = false; ApplyLockCollision(true);
            SetActionMessage(string.IsNullOrEmpty(reason) ? localLocked ? "고정 완료 · 공중에서도 유지됩니다" : "고정 해제 · 이동할 수 있습니다" : reason);
        }

        private RaycastHit? FirstHit(float range)
        {
            Physics.SyncTransforms();
            Quaternion aim = Quaternion.Euler(aimPitch, aimYaw, 0);
            Vector3 eye = transform.position + Vector3.up * cameraPivot.localPosition.y;
            Vector3 cameraPosition = eye + aim * view.transform.localPosition;
            Vector3 target = cameraPosition + aim * Vector3.forward * (range + 4);
            // Reconstruct the owner's third-person crosshair on the server, then
            // check line of sight from the body so a camera cannot shoot through walls.
            foreach (var hit in Physics.RaycastAll(new Ray(cameraPosition, aim * Vector3.forward), range + 4,
                         ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                target = hit.point;
                break;
            }
            foreach (var hit in Physics.RaycastAll(new Ray(eye, (target - eye).normalized), range,
                         ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
                if (!hit.transform.IsChildOf(transform)) return hit;
            return null;
        }

        private int PropIndex(Collider hit)
        {
            var props = NetworkHuntRound.Instance.Props;
            var parent = hit.GetComponentInParent<PropObject>();
            for (int i = 0; i < props.Length; i++)
                if (props[i] != null && props[i].IsMorphAllowed && (props[i] == parent || props[i].GetSourceCollider() == hit)) return i;
            return -1;
        }

        private int FindCopyTarget(out Vector3 point, out string hint)
        {
            point = Vector3.zero; hint = "복제 가능한 사물을 조준하세요";
            var round = NetworkHuntRound.Instance;
            if (round == null || view == null || !view.enabled) return -1;
            float range = round.Balance != null ? round.Balance.PrecisionMorphRange : 5;
            Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            float cameraOffset = Vector3.Distance(view.transform.position, cameraPivot.position);
            foreach (var hit in Physics.RaycastAll(ray, range + cameraOffset + 1, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                int id = PropIndex(hit.collider);
                if (id < 0) { hint = "이 사물은 복제할 수 없습니다"; return -1; }
                float distance = Vector3.Distance(cameraPivot.position, hit.point);
                if (distance > range) { hint = $"가까이 이동하세요 / {distance:F1}m > {range:F0}m"; return -1; }
                point = hit.point; hint = "E / 정밀 복제  " + round.Props[id].PropName;
                return id;
            }
            return -1;
        }

        private bool CanSeeCopyTarget(PropObject prop, Vector3 point, float range)
        {
            var collider = prop.GetSourceCollider();
            if (collider == null || !Finite(point.x) || !Finite(point.y) || !Finite(point.z)) return false;
            // Validate the client-selected surface, distance and the first obstruction on the host.
            // Bounds + first-hit validation also supports non-convex city MeshColliders.
            if (collider.bounds.SqrDistance(point) > .04f) return false;
            Vector3 eye = transform.position + Vector3.up * cameraPivot.localPosition.y;
            Vector3 delta = point - eye;
            if (delta.magnitude > range || delta.sqrMagnitude < .0001f) return false;
            foreach (var hit in Physics.RaycastAll(eye, delta.normalized, delta.magnitude + .1f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                return hit.collider == collider || hit.collider.GetComponentInParent<PropObject>() == prop;
            }
            return false;
        }

        private void SetActionMessage(string message) { actionMessage = message; messageExpires = Time.unscaledTime + 2.5f; }
        private void ReplyMorph(string message) => MorphFeedbackClientRpc(message, new ClientRpcParams
        {
            Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
        });
        [ClientRpc]
        private void MorphFeedbackClientRpc(string message, ClientRpcParams rpcParams = default)
        { if (IsOwner) SetActionMessage(message); }

        [ServerRpc]
        private void MorphServerRpc(bool precision, int targetId, Vector3 targetPoint)
        {
            if (!HiderCanAct) { ReplyMorph("지금 상태에서는 변신할 수 없습니다"); return; }
            if (!UnlimitedMorph && MorphCooldown.Value > 0) { ReplyMorph($"R / E 공통 대기  {MorphCooldown.Value:F0}s"); return; }
            if (!UnlimitedMorph && precision && Tokens.Value <= 0) { ReplyMorph("정밀 복제권을 모두 사용했습니다"); return; }
            var props = NetworkHuntRound.Instance.Props;
            int id = -1;
            if (precision)
            {
                Physics.SyncTransforms();
                float range = NetworkHuntRound.Instance.Balance != null ? NetworkHuntRound.Instance.Balance.PrecisionMorphRange : 5;
                if (targetId < 0 || targetId >= props.Length || props[targetId] == null || !props[targetId].IsMorphAllowed ||
                    !CanSeeCopyTarget(props[targetId], targetPoint, range))
                { ReplyMorph("복제가 차단됐습니다 / 가까이에서 다시 조준하세요"); return; }
                id = targetId;
            }
            else
            {
                var valid = Enumerable.Range(0, props.Length).Where(i => props[i] != null && props[i].IsMorphAllowed).ToArray();
                if (valid.Length > 0) id = valid[Random.Range(0, valid.Length)];
            }
            if (id < 0) { ReplyMorph("변신 가능한 사물이 없습니다"); return; }
            PropId.Value = id;
            if (precision && !UnlimitedMorph) Tokens.Value--;
            MorphCooldown.Value = UnlimitedMorph ? 0 : 25;
            moveUnlocks.Value = UnlimitedMorph ? 0 : NetworkManager.ServerTime.Time + 0.6;
            ReplyMorph((precision ? "정밀 복제 / " : "무작위 변신 / ") + props[id].PropName);
        }

        [ServerRpc]
        private void FireServerRpc(float lookYaw, float lookPitch)
        {
            var round = NetworkHuntRound.Instance;
            if (!SetAim(lookYaw, lookPitch) || !Seeker.Value || round == null || round.Phase.Value != HuntPhase.Hunting || ShotCooldown.Value > 0) return;
            ShotCooldown.Value = round.Balance != null ? round.Balance.ShockCooldown : 2.5f;
            var hit = FirstHit(round.Balance != null ? round.Balance.ShockRange : 10);
            if (!hit.HasValue) return;
            var target = hit.Value.collider.GetComponentInParent<NetworkHuntPlayer>();
            if (target != null && !target.Seeker.Value && !target.Captured.Value)
            {
                target.Captured.Value = true;
                round.RewardCapture();
            }
            else if (hit.Value.collider.GetComponentInParent<PropObject>() != null) round.PenalizeProp();
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private bool SetAim(float lookYaw, float lookPitch)
        {
            if (!Finite(lookYaw) || !Finite(lookPitch)) return false;
            aimYaw = Mathf.Repeat(lookYaw, 360); aimPitch = Mathf.Clamp(lookPitch, -65, 65);
            return true;
        }
    }
}
