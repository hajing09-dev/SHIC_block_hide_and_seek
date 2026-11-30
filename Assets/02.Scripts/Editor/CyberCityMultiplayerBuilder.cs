#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using SHIC.Core;
using SHIC.Hider;
using SHIC.Props;
using SHIC.Seeker;

namespace SHIC.EditorTools
{
    /// <summary>Copies the licensed local city scene into a separate booth multiplayer map.</summary>
    public static class CyberCityMultiplayerBuilder
    {
        private const string Source = "Assets/01.Scenes/CyberCityMap.unity";
        public const string Output = "Assets/01.Scenes/CyberCityMultiplayer.unity";
        private const string Session = "Assets/05.Prefabs/BoothSession.prefab";
        private const string Menu = "Assets/01.Scenes/MainMenu.unity";
        private const string BalancePath = "Assets/08.Settings/CyberCityBalance.asset";
        private const float HalfWidth = 40;

        [MenuItem("Tools/SHIC Block Hunt/Create Cyber City Multiplayer Scene")]
        public static void Create()
        {
            RequireEditor();
            if (!AssetDatabase.IsValidFolder("Assets/CyberGirl"))
                throw new InvalidOperationException("Install the licensed CyberGirl assets locally first. They must remain Git-ignored.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Source) == null)
                throw new InvalidOperationException("CyberCityMap source scene is missing.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Output) != null)
                throw new InvalidOperationException("CyberCityMultiplayer already exists. Use 'Use Cyber City Multiplayer' or rename it before regenerating.");
            ValidateSession();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.CopyAsset(Source, Output)) throw new InvalidOperationException("City scene copy failed.");
            Scene city = default;
            bool saved = false;
            try
            {
                city = EditorSceneManager.OpenScene(Output, OpenSceneMode.Single);
                var hider = InScene<HiderController>(city).FirstOrDefault(p => p.GetComponent<HiderDummy>() == null);
                Vector3 anchor = hider != null ? hider.transform.position : new Vector3(0, .1f, -2);
                RemoveOfflineObjects(city);
                var missingMeshes = InScene<MeshFilter>(city).Where(f => f.gameObject.activeInHierarchy && f.sharedMesh == null).ToArray();
                if (missingMeshes.Length > 0)
                    throw new InvalidOperationException($"City has {missingMeshes.Length} missing meshes. Restore local CyberGirl assets before generating.");
                Physics.SyncTransforms();
                var used = new List<Vector3>();
                Vector3 center = FindSpawn(anchor, used);
                used.Clear();
                var bounds = new Bounds(center + Vector3.up * 10, new Vector3(HalfWidth * 2, 30, HalfWidth * 2));
                var setup = new GameObject("[SEEK_CityMultiplayer]");
                var spawnRoot = new GameObject("SpawnPoints"); spawnRoot.transform.SetParent(setup.transform, false);
                Transform seeker = Spawn(spawnRoot.transform, "SeekerSpawn", FindSpawn(center + Vector3.back * 6, used, bounds), center);
                var hiders = new Transform[3];
                for (int i = 0; i < hiders.Length; i++)
                    hiders[i] = Spawn(spawnRoot.transform, "HiderSpawn_" + (i + 1),
                        FindSpawn(center + new Vector3((i - 1) * 3, 0, 4), used, bounds), center);
                var props = PrepareProps(city, bounds, center.y);
                if (props.Length == 0) throw new InvalidOperationException("No usable city props in the play area. Check city spawn/PropObject setup.");

                var roundObject = new GameObject("NetworkHuntRound", typeof(NetworkObject), typeof(NetworkHuntRound));
                roundObject.transform.SetParent(setup.transform, false);
                var so = new SerializedObject(roundObject.GetComponent<NetworkHuntRound>());
                so.FindProperty("balance").objectReferenceValue = GetBalance();
                var propArray = so.FindProperty("props"); propArray.arraySize = props.Length;
                for (int i = 0; i < props.Length; i++) propArray.GetArrayElementAtIndex(i).objectReferenceValue = props[i];
                so.FindProperty("seekerSpawn").objectReferenceValue = seeker;
                var spawnArray = so.FindProperty("hiderSpawns"); spawnArray.arraySize = hiders.Length;
                for (int i = 0; i < hiders.Length; i++) spawnArray.GetArrayElementAtIndex(i).objectReferenceValue = hiders[i];
                so.FindProperty("enforcePlayArea").boolValue = true;
                so.FindProperty("playArea").boundsValue = bounds;
                so.ApplyModifiedPropertiesWithoutUndo();
                CreateBoundary(setup.transform, center);

                var overview = new GameObject("CityOverview", typeof(Camera));
                overview.transform.SetParent(setup.transform, false); overview.tag = "MainCamera";
                overview.transform.position = center + new Vector3(0, 18, -10);
                overview.transform.LookAt(center);
                EditorSceneManager.MarkSceneDirty(city);
                if (!EditorSceneManager.SaveScene(city)) throw new InvalidOperationException("City scene save failed.");
                saved = true;
                SelectMap(Output);
                Selection.activeGameObject = roundObject;
                Debug.Log($"[SEEK] City ready: {props.Length} morph props, 4 ground-checked spawns, 80m play area. " +
                    "Source and BoothGame preserved. Open MainMenu and run MPPM first. " +
                    "Check active Build Profile scene overrides before Web build. City textures have not been optimized.");
            }
            catch
            {
                // Only clean this newly created, unsaved copy; never touch the source/existing maps.
                if (!saved)
                {
                    if (city.IsValid() && city.isLoaded)
                    {
                        if (SceneManager.sceneCount == 1) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                        EditorSceneManager.CloseScene(city, true);
                    }
                    AssetDatabase.DeleteAsset(Output);
                }
                throw;
            }
        }

        [MenuItem("Tools/SHIC Block Hunt/Maps/Use Cyber City Multiplayer")]
        public static void UseCity() { RequireEditor(); SelectMap(Output); }
        [MenuItem("Tools/SHIC Block Hunt/Maps/Use Booth Test Arena")]
        public static void UseArena() { RequireEditor(); SelectMap("Assets/01.Scenes/BoothGame.unity"); }

        [MenuItem("Tools/SHIC Block Hunt/Maps/Expand City to 80m and Refresh Props")]
        public static void ExpandAndRefresh()
        {
            RequireEditor();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Output) == null)
                throw new InvalidOperationException("Create CyberCityMultiplayer first.");
            var city = EditorSceneManager.OpenScene(Output, OpenSceneMode.Single);
            var round = InScene<NetworkHuntRound>(city).FirstOrDefault();
            if (round == null) throw new InvalidOperationException("NetworkHuntRound is missing from the generated city.");
            var so = new SerializedObject(round);
            Bounds old = so.FindProperty("playArea").boundsValue;
            Vector3 center = new Vector3(old.center.x, old.min.y + 5, old.center.z);
            Bounds area = new Bounds(center + Vector3.up * 10, new Vector3(HalfWidth * 2, 30, HalfWidth * 2));
            int before = so.FindProperty("props").arraySize;
            var props = PrepareProps(city, area, center.y);
            if (props.Length == 0) throw new InvalidOperationException("No usable city props found; inspect the source meshes.");
            var array = so.FindProperty("props"); array.arraySize = props.Length;
            for (int i = 0; i < props.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = props[i];
            so.FindProperty("playArea").boundsValue = area;
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (var root in city.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray())
                if (root != null && (root.name == "PlayBoundary_36m" || root.name == "PlayBoundary_80m"))
                    UnityEngine.Object.DestroyImmediate(root.gameObject);
            CreateBoundary(round.transform.parent, center);
            EditorSceneManager.MarkSceneDirty(city);
            if (!EditorSceneManager.SaveScene(city)) throw new InvalidOperationException("City refresh save failed.");
            Selection.activeGameObject = round.gameObject;
            Debug.Log($"[SEEK] Updated existing city: 80m x 80m, props {before} -> {props.Length}. Source city and spawn transforms preserved.");
        }

        private static void RequireEditor()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
        }
        private static void ValidateSession()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Session);
            if (prefab == null || prefab.GetComponent<BoothSessionFlow>() == null ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(Menu) == null)
                throw new InvalidOperationException("Create the booth MainMenu and session prefab first.");
        }
        private static void SelectMap(string path)
        {
            ValidateSession();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                throw new InvalidOperationException("Generate this map first: " + path);
            var contents = PrefabUtility.LoadPrefabContents(Session);
            try
            {
                var so = new SerializedObject(contents.GetComponent<BoothSessionFlow>());
                so.FindProperty("gameSceneName").stringValue = System.IO.Path.GetFileNameWithoutExtension(path);
                so.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(contents, Session) == null)
                    throw new InvalidOperationException("Could not save session map selection.");
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            var retained = EditorBuildSettings.scenes.Where(s => s.path != Menu && s.path != path)
                .Select(s => new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Menu, true), new EditorBuildSettingsScene(path, true) }
                .Concat(retained).ToArray();
            Debug.Log("[SEEK] Selected map: " + path + ". Check scene-list overrides in the active Build Profile too.");
        }

        private static T[] InScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void RemoveOfflineObjects(Scene scene)
        {
            foreach (var player in InScene<HiderController>(scene))
                if (player != null) UnityEngine.Object.DestroyImmediate(player.gameObject);
            foreach (var player in InScene<HiderDummy>(scene))
                if (player != null) UnityEngine.Object.DestroyImmediate(player.gameObject);
            foreach (var player in InScene<SeekerController>(scene))
                if (player != null) UnityEngine.Object.DestroyImmediate(player.gameObject);
            foreach (var canvas in InScene<Canvas>(scene))
                if (canvas != null && canvas.renderMode != RenderMode.WorldSpace) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
            foreach (var events in InScene<EventSystem>(scene))
                if (events != null) UnityEngine.Object.DestroyImmediate(events.gameObject);
            foreach (var manager in InScene<NetworkManager>(scene))
                if (manager != null) UnityEngine.Object.DestroyImmediate(manager.gameObject);
            foreach (var round in InScene<NetworkHuntRound>(scene))
                if (round != null) UnityEngine.Object.DestroyImmediate(round.gameObject);
            foreach (var manager in InScene<GameManager>(scene)) UnityEngine.Object.DestroyImmediate(manager);
            foreach (var manager in InScene<BatteryManager>(scene)) UnityEngine.Object.DestroyImmediate(manager);
            foreach (var manager in InScene<RoleSwitchManager>(scene)) UnityEngine.Object.DestroyImmediate(manager);
            foreach (var camera in InScene<Camera>(scene)) { camera.enabled = false; camera.tag = "Untagged"; }
            foreach (var listener in InScene<AudioListener>(scene)) UnityEngine.Object.DestroyImmediate(listener);
        }

        private static Vector3 FindSpawn(Vector3 hint, List<Vector3> used, Bounds? area = null)
        {
            // Prefer the known offline spawn height; do not pick an overhead roof as the floor.
            for (int ring = 0; ring <= 6; ring++)
            for (int x = -ring; x <= ring; x++)
            for (int z = -ring; z <= ring; z++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                var probe = hint + new Vector3(x * 2, 2, z * 2);
                foreach (var hit in Physics.RaycastAll(probe, Vector3.down, 6, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                {
                    if (hit.normal.y < .8f || hit.collider.GetComponentInParent<PropObject>() != null) continue;
                    Vector3 feet = hit.point + Vector3.up * .08f;
                    if (area.HasValue && (!area.Value.Contains(feet + new Vector3(.6f, 0, .6f)) ||
                        !area.Value.Contains(feet - new Vector3(.6f, 0, .6f)))) continue;
                    if (used.Any(p => Vector3.Distance(p, feet) < 2)) continue;
                    if (Physics.CheckCapsule(feet + Vector3.up * .45f, feet + Vector3.up * 1.4f, .4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    used.Add(feet); return feet;
                }
            }
            throw new InvalidOperationException("No clear floor near " + hint + ". Check the source city's floor colliders/spawn position.");
        }

        private static Transform Spawn(Transform parent, string name, Vector3 position, Vector3 center)
        {
            var obj = new GameObject(name); obj.transform.SetParent(parent, false); obj.transform.position = position;
            Vector3 direction = center - position; direction.y = 0;
            if (direction.sqrMagnitude > .01f) obj.transform.rotation = Quaternion.LookRotation(direction);
            return obj.transform;
        }

        private static PropObject[] PrepareProps(Scene scene, Bounds area, float floor)
        {
            // Restore candidates excluded by the first small-area conversion and discover more loose props.
            string[] names = { "prop_", "barrel", "trash", "bottle", "cup", "pizza", "box", "cart", "air_condition",
                "bench", "chair", "stool", "table", "sign", "cone", "hydrant", "crate", "pallet", "bag", "mattress",
                "barrier", "fence", "grill", "tube", "pipe", "plant", "bollard", "basket", "tire", "vending", "atm" };
            foreach (var filter in InScene<MeshFilter>(scene))
            {
                if (!filter.gameObject.activeInHierarchy || filter.sharedMesh == null || filter.GetComponent<PropObject>() != null) continue;
                string name = filter.name.ToLowerInvariant();
                if (!names.Any(n => name.Contains(n))) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled || !area.Intersects(renderer.bounds)) continue;
                Vector3 size = renderer.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 3.5f) continue;
                if (filter.GetComponent<Collider>() == null)
                {
                    var box = filter.gameObject.AddComponent<BoxCollider>();
                    box.center = filter.sharedMesh.bounds.center; box.size = filter.sharedMesh.bounds.size;
                }
                var prop = filter.gameObject.AddComponent<PropObject>();
                var propSo = new SerializedObject(prop);
                propSo.FindProperty("propName").stringValue = filter.name;
                propSo.ApplyModifiedPropertiesWithoutUndo();
            }
            var valid = new List<PropObject>();
            foreach (var prop in InScene<PropObject>(scene))
            {
                prop.AutoSetupComponents();
                Mesh mesh = prop.GetMesh();
                var renderer = prop.GetComponent<MeshRenderer>();
                var collider = prop.GetSourceCollider();
                Vector3 size = mesh != null ? Vector3.Scale(mesh.bounds.size, prop.GetScale()) : Vector3.zero;
                bool usable = prop.gameObject.activeInHierarchy && mesh != null && !mesh.name.StartsWith("Combined Mesh") &&
                    renderer != null && renderer.enabled && prop.GetMaterials().Length > 0 && prop.GetMaterials().All(m => m != null) &&
                    collider != null && collider.enabled && !collider.isTrigger && size.x > .005f && size.y > .005f && size.z > .005f &&
                    Mathf.Max(size.x, Mathf.Max(size.y, size.z)) <= 3.5f && area.Contains(renderer.bounds.min) && area.Contains(renderer.bounds.max) &&
                    renderer.bounds.min.y >= floor - 3 && renderer.bounds.max.y <= floor + 12;
                // Retain per-object exclusions/material settings across refreshes.
                if (!usable || !prop.IsMorphAllowed) continue;
                prop.OriginalMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(prop.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(prop.gameObject) & ~StaticEditorFlags.BatchingStatic);
                EditorUtility.SetDirty(prop); valid.Add(prop);
            }
            return valid.OrderBy(p => HierarchyKey(p.transform), StringComparer.Ordinal).ToArray();
        }
        private static string HierarchyKey(Transform item) => item.parent == null ? item.GetSiblingIndex().ToString("D5") + item.name :
            HierarchyKey(item.parent) + "/" + item.GetSiblingIndex().ToString("D5") + item.name;

        private static BalanceConfig GetBalance()
        {
            var balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalancePath);
            if (balance != null) return balance;
            if (!AssetDatabase.IsValidFolder("Assets/08.Settings")) AssetDatabase.CreateFolder("Assets", "08.Settings");
            balance = ScriptableObject.CreateInstance<BalanceConfig>();
            var source = AssetDatabase.LoadAssetAtPath<BalanceConfig>("Assets/08.Settings/NetworkHuntBalance.asset");
            if (source != null) EditorUtility.CopySerialized(source, balance);
            AssetDatabase.CreateAsset(balance, BalancePath); return balance;
        }
        private static void CreateBoundary(Transform parent, Vector3 center)
        {
            var root = new GameObject("PlayBoundary_80m"); root.transform.SetParent(parent, false);
            for (int i = 0; i < 4; i++)
            {
                var wall = new GameObject("InvisibleBoundary_" + i, typeof(BoxCollider)); wall.transform.SetParent(root.transform, false);
                bool alongX = i < 2;
                wall.transform.position = center + (alongX ? Vector3.forward : Vector3.right) * ((i % 2 == 0 ? 1 : -1) * HalfWidth) + Vector3.up * 10;
                wall.GetComponent<BoxCollider>().size = alongX ? new Vector3(HalfWidth * 2 + 1, 40, .5f) : new Vector3(.5f, 40, HalfWidth * 2 + 1);
            }
        }
    }
}
#endif
