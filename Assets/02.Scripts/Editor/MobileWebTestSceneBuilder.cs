#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SHIC.Core;
using SHIC.Hider;
using SHIC.Props;
using SHIC.UI;

namespace SHIC.EditorTools
{
    /// <summary>도시 소품 일부만 참조하는 독립적인 모바일 Web 입력/렌더링 테스트 씬.</summary>
    public static class MobileWebTestSceneBuilder
    {
        public const string ScenePath = "Assets/01.Scenes/MobileWebTest.unity";
        private const string SourcePath = "Assets/01.Scenes/CyberCityMap.unity";

        [MenuItem("Tools/SHIC Block Hunt/Create Mobile Web Test Scene")]
        public static void Create()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("MobileWebTest already exists. Rename it before creating another test scene.");
            if (!AssetDatabase.IsValidFolder("Assets/CyberGirl"))
                throw new InvalidOperationException("Install the licensed CyberGirl assets locally first.");

            Scene source = EditorSceneManager.OpenScene(SourcePath, OpenSceneMode.Additive);
            Scene target = default;
            try
            {
                var candidates = source.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PropObject>(true))
                    .Where(prop => prop.GetMesh() != null && prop.GetComponent<MeshRenderer>() != null)
                    .GroupBy(prop => prop.GetMesh()).Select(group => group.First())
                    .OrderBy(prop => prop.name, StringComparer.Ordinal).Take(12).ToArray();
                if (candidates.Length == 0) throw new InvalidOperationException("No usable city props found.");

                target = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(target);
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "TestGround";
                ground.transform.position = new Vector3(0, -0.25f, 0);
                ground.transform.localScale = new Vector3(20, 0.5f, 20);
                Wall(new Vector3(0, 1.5f, 10), new Vector3(20, 3, 0.3f));
                Wall(new Vector3(0, 1.5f, -10), new Vector3(20, 3, 0.3f));
                Wall(new Vector3(10, 1.5f, 0), new Vector3(0.3f, 3, 20));
                Wall(new Vector3(-10, 1.5f, 0), new Vector3(0.3f, 3, 20));
                var light = new GameObject("Sun").AddComponent<Light>();
                light.type = LightType.Directional;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(50, -30, 0);

                for (int i = 0; i < candidates.Length; i++)
                {
                    PropObject original = candidates[i];
                    var propObject = new GameObject("WebProp_" + original.name);
                    var mesh = propObject.AddComponent<MeshFilter>();
                    mesh.sharedMesh = original.GetMesh();
                    propObject.AddComponent<MeshRenderer>().sharedMaterials = original.GetMaterials();
                    propObject.transform.localScale = original.transform.lossyScale;
                    var bounds = mesh.sharedMesh.bounds;
                    propObject.transform.position = new Vector3(-6 + (i % 4) * 4,
                        -bounds.min.y * propObject.transform.localScale.y, -4 + (i / 4) * 4);
                    var collider = propObject.AddComponent<BoxCollider>();
                    collider.center = bounds.center;
                    collider.size = bounds.size;
                    var prop = propObject.AddComponent<PropObject>();
                    prop.OriginalMesh = mesh.sharedMesh;
                    prop.AutoSetupComponents();
                }

                var managers = new GameObject("_Managers");
                managers.AddComponent<BatteryManager>();
                managers.AddComponent<GameManager>();
                managers.AddComponent<RoleSwitchManager>();
                PrototypeMapBuilder.CreateHiderPlayer(new Vector3(-2, 0.1f, -7), "Player_Hider");
                PrototypeMapBuilder.CreateSeekerPlayer(new Vector3(2, 0.1f, -7));
                PrototypeMapBuilder.CreateHiderDummy(new Vector3(0, 0.1f, 5), "WebTestDummy");
                PrototypeUIBuilder.BuildIngameUICanvas();
                foreach (var root in target.GetRootGameObjects())
                foreach (var controls in root.GetComponentsInChildren<MobileTouchControls>(true))
                {
                    var serialized = new SerializedObject(controls);
                    serialized.FindProperty("forceShowOnPC").boolValue = true;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!EditorSceneManager.SaveScene(target, ScenePath))
                    throw new InvalidOperationException("Failed to save mobile test scene.");
                Debug.Log($"[MobileWebTest] Saved {ScenePath}; {candidates.Length} city props. This is an offline smoke test, not a network build.");
            }
            finally
            {
                EditorSceneManager.CloseScene(source, true);
                if (target.IsValid()) SceneManager.SetActiveScene(target);
            }
        }

        private static void Wall(Vector3 position, Vector3 scale)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Boundary";
            wall.transform.position = position;
            wall.transform.localScale = scale;
        }
    }
}
#endif
