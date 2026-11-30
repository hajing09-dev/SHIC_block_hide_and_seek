#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using SHIC.Core;

namespace SHIC.EditorTools
{
    public static class RelayTestSceneBuilder
    {
        private const string ScenePath = "Assets/01.Scenes/RelayConnectionTest.unity";
        private const string PrefabPath = "Assets/05.Prefabs/RelayTestPlayer.prefab";

        [MenuItem("Tools/SHIC Block Hunt/Create Relay Connection Test Scene")]
        public static void Create()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                throw new InvalidOperationException("Relay test assets already exist. Open the existing scene or rename assets first.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0, -0.25f, 0);
            ground.transform.localScale = new Vector3(20, 0.5f, 20);

            var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener));
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 20, -10);
            camera.transform.LookAt(Vector3.zero);
            camera.GetComponent<Camera>().orthographic = true;
            camera.GetComponent<Camera>().orthographicSize = 13;
            var light = new GameObject("Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);

            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "RelayTestPlayer";
            player.AddComponent<NetworkObject>();
            player.AddComponent<NetworkTransform>();
            player.AddComponent<RelayTestPlayer>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(player, PrefabPath);
            UnityEngine.Object.DestroyImmediate(player);

            var root = new GameObject("RelayConnectionTest");
            var transport = root.AddComponent<UnityTransport>();
            transport.UseWebSockets = true;
            var manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = prefab;
            root.AddComponent<RelayConnectionTest>();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save Relay test scene.");
            Selection.activeGameObject = root;
            Debug.Log("Relay test scene created. Link Unity Services, run PC host, and build this same scene for Web.");
        }
    }
}
#endif
