using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using SHIC.Core;

namespace SHIC.UI
{
    /// <summary>Local, build-visible debug geometry. Remote camera telemetry is opt-in at round level.</summary>
    public class NetworkHuntDebugOverlay : MonoBehaviour
    {
        public bool Visible { get; private set; }
        private GameObject root;
        private Text legend;
        private Material boxMaterial, capsuleMaterial, viewMaterial, aimMaterial;
        private NetworkHuntRound requestedRound;
        private NetworkHuntPlayer[] players = new NetworkHuntPlayer[0];
        private readonly Dictionary<ulong, PlayerShapes> shapes = new Dictionary<ulong, PlayerShapes>();
        private float nextRoster, nextDraw;

        private sealed class PlayerShapes
        {
            public Lines Box, Capsule, View, Aim;
            public IEnumerable<Lines> All { get { yield return Box; yield return Capsule; yield return View; yield return Aim; } }
        }
        private sealed class Lines
        {
            public readonly GameObject Object;
            private readonly Mesh mesh;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int> indices = new List<int>();
            private Vector3 viewer;
            public Lines(Transform parent, string name, Material material)
            {
                Object = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                Object.transform.SetParent(parent, false);
                mesh = new Mesh { name = name }; mesh.MarkDynamic();
                Object.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = Object.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            public void Begin(Vector3 camera) { viewer = camera; vertices.Clear(); indices.Clear(); }
            public void Add(Vector3 from, Vector3 to)
            {
                Vector3 direction = to - from;
                if (direction.sqrMagnitude < .000001f) return;
                Vector3 middle = (from + to) * .5f;
                Vector3 right = Vector3.Cross(direction, middle - viewer);
                if (right.sqrMagnitude < .000001f) right = Vector3.Cross(direction, Vector3.up);
                if (right.sqrMagnitude < .000001f) right = Vector3.right;
                right = right.normalized * Mathf.Clamp(Vector3.Distance(viewer, middle) * .001f, .009f, .035f);
                int start = vertices.Count;
                vertices.Add(from - right); vertices.Add(from + right); vertices.Add(to - right); vertices.Add(to + right);
                indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
                indices.Add(start + 2); indices.Add(start + 1); indices.Add(start + 3);
            }
            public void End() { mesh.Clear(); mesh.SetVertices(vertices); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds(); }
            public void Dispose() { UnityEngine.Object.Destroy(Object); UnityEngine.Object.Destroy(mesh); }
        }

        private void Start()
        {
            legend = SeekUI.Label(transform, "디버그 / F4\n청록: 피격 박스   초록: 이동 캡슐\n노랑: 시야각(4m) / 카메라 조준선\n빨강: 몸체 기준 판정 방향 / 사거리",
                new Vector2(0, 1), new Vector2(265, -249), new Vector2(450, 110), 15);
            legend.gameObject.SetActive(Visible);
        }
        public void Toggle() { SetVisible(!Visible); }
        private void SetVisible(bool value)
        {
            Visible = value;
            if (legend != null) legend.gameObject.SetActive(value);
            if (root != null) root.SetActive(value);
            if (!value && requestedRound != null) requestedRound.RequestDebugTelemetry(false);
            if (!value) requestedRound = null;
        }
        private Material Material(Color color)
        {
            var shader = Resources.Load<Shader>("SeekDebugLine");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { name = "SEEK Debug" };
            material.SetColor("_BaseColor", color); return material;
        }
        private void EnsureRoot()
        {
            if (root != null) return;
            root = new GameObject("[SEEK Debug Geometry]");
            if (boxMaterial == null) boxMaterial = Material(Color.cyan);
            if (capsuleMaterial == null) capsuleMaterial = Material(Color.green);
            if (viewMaterial == null) viewMaterial = Material(new Color(1, .85f, .1f));
            if (aimMaterial == null) aimMaterial = Material(new Color(1, .2f, .25f));
        }
        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f4Key.wasPressedThisFrame) Toggle();
            if (!Visible) return;
            var round = NetworkHuntRound.Instance;
            if (round == null || !round.IsSpawned) return;
            if (requestedRound != round)
            {
                if (requestedRound != null) requestedRound.RequestDebugTelemetry(false);
                requestedRound = round; round.RequestDebugTelemetry(true);
            }
            EnsureRoot();
            if (Time.unscaledTime >= nextRoster)
            {
                nextRoster = Time.unscaledTime + .25f; players = round.Players;
                foreach (ulong id in shapes.Keys.Where(id => !players.Any(p => p.OwnerClientId == id)).ToArray())
                { foreach (var line in shapes[id].All) line.Dispose(); shapes.Remove(id); }
            }
            if (Time.unscaledTime < nextDraw) return;
            nextDraw = Time.unscaledTime + .05f;
            Vector3 viewer = Vector3.zero;
            var owner = players.FirstOrDefault(p => p != null && p.IsOwner);
            if (owner != null) { owner.GetDebugView(out var pose, out _, out _, out _); viewer = pose.position; }
            foreach (var player in players)
            {
                if (player == null || !player.IsSpawned) continue;
                if (!shapes.TryGetValue(player.OwnerClientId, out var shape))
                {
                    string name = player.Nickname.Value.ToString() + "_" + player.OwnerClientId;
                    shape = new PlayerShapes { Box = new Lines(root.transform, name + "_HitBox", boxMaterial),
                        Capsule = new Lines(root.transform, name + "_MoveCapsule", capsuleMaterial),
                        View = new Lines(root.transform, name + "_CameraView", viewMaterial),
                        Aim = new Lines(root.transform, name + "_BodyAim", aimMaterial) };
                    shapes.Add(player.OwnerClientId, shape);
                }
                foreach (var line in shape.All) line.Begin(viewer);
                DrawBox(shape.Box, player.GetComponent<BoxCollider>());
                DrawCapsule(shape.Capsule, player.GetComponent<CharacterController>());
                DrawView(shape, player, round);
                foreach (var line in shape.All) line.End();
            }
        }
        private static void DrawBox(Lines lines, BoxCollider collider)
        {
            if (collider == null || !collider.enabled) return;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++) corners[i] = collider.transform.TransformPoint(collider.center +
                Vector3.Scale(collider.size * .5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
            for (int i = 0; i < 8; i++) for (int axis = 1; axis <= 4; axis *= 2)
                if ((i & axis) == 0) lines.Add(corners[i], corners[i | axis]);
        }
        private static void DrawCapsule(Lines lines, CharacterController cc)
        {
            // Remote controllers are disabled by the owner-motion model; still show their configured shape.
            if (cc == null) return;
            float radius = cc.radius, half = Mathf.Max(0, cc.height * .5f - radius);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 center = cc.center + Vector3.up * (sign * half);
                for (int i = 0; i < 20; i++)
                {
                    float a = i * Mathf.PI * 2 / 20, b = (i + 1) * Mathf.PI * 2 / 20;
                    lines.Add(cc.transform.TransformPoint(center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius),
                        cc.transform.TransformPoint(center + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * radius));
                }
                for (int axis = 0; axis < 2; axis++) for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 12, b = (i + 1) * Mathf.PI / 12;
                    Vector3 side = axis == 0 ? Vector3.right : Vector3.forward;
                    lines.Add(cc.transform.TransformPoint(center + radius * (side * Mathf.Cos(a) + Vector3.up * (sign * Mathf.Sin(a)))),
                        cc.transform.TransformPoint(center + radius * (side * Mathf.Cos(b) + Vector3.up * (sign * Mathf.Sin(b)))));
                }
            }
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                lines.Add(cc.transform.TransformPoint(cc.center + side * radius + Vector3.up * half),
                    cc.transform.TransformPoint(cc.center + side * radius - Vector3.up * half));
        }
        private static Vector3 FirstObstruction(NetworkHuntPlayer player, Vector3 start, Vector3 direction, float distance)
        {
            foreach (var hit in Physics.RaycastAll(start, direction, distance, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
                if (!hit.transform.IsChildOf(player.transform)) return hit.point;
            return start + direction * distance;
        }
        private static void DrawView(PlayerShapes shape, NetworkHuntPlayer player, NetworkHuntRound round)
        {
            player.GetDebugView(out var camera, out var eye, out float fov, out float aspect);
            float height = Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * 4;
            var corners = new Vector3[4];
            for (int i = 0; i < 4; i++) corners[i] = camera.position + camera.rotation *
                new Vector3((i == 0 || i == 3 ? -1 : 1) * height * aspect, (i < 2 ? -1 : 1) * height, 4);
            for (int i = 0; i < 4; i++) { shape.View.Add(camera.position, corners[i]); shape.View.Add(corners[i], corners[(i + 1) % 4]); }
            float range = player.Seeker.Value ? (round.Balance != null ? round.Balance.ShockRange : 10) :
                (round.Balance != null ? round.Balance.PrecisionMorphRange : 5);
            Vector3 target = FirstObstruction(player, camera.position, camera.rotation * Vector3.forward,
                player.Seeker.Value ? range + 4 : range + Vector3.Distance(camera.position, eye) + 1);
            shape.View.Add(camera.position, target);
            Vector3 delta = target - eye;
            Vector3 end = delta.sqrMagnitude > .0001f ? FirstObstruction(player, eye, delta.normalized, Mathf.Min(range, delta.magnitude)) : eye;
            shape.Aim.Add(eye, end);
            shape.Aim.Add(end - Vector3.up * .09f, end + Vector3.up * .09f);
            shape.Aim.Add(end - Vector3.right * .09f, end + Vector3.right * .09f);
        }
        private void OnDisable()
        {
            SetVisible(false);
            foreach (var shape in shapes.Values) foreach (var line in shape.All) line.Dispose();
            shapes.Clear(); players = new NetworkHuntPlayer[0];
            if (root != null) Destroy(root);
            root = null; nextRoster = nextDraw = 0;
        }
        private void OnDestroy()
        {
            if (boxMaterial != null) Destroy(boxMaterial);
            if (capsuleMaterial != null) Destroy(capsuleMaterial);
            if (viewMaterial != null) Destroy(viewMaterial);
            if (aimMaterial != null) Destroy(aimMaterial);
        }
    }
}
