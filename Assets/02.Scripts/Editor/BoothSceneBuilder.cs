#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using SHIC.Core;
using SHIC.UI;

namespace SHIC.EditorTools
{
    public static class BoothSceneBuilder
    {
        [MenuItem("Tools/SHIC Block Hunt/Create Booth Menu and Game Scenes")]
        public static void Create()
        {
            const string source = "Assets/01.Scenes/NetworkHuntTest.unity";
            const string gamePath = "Assets/01.Scenes/BoothGame.unity";
            const string menuPath = "Assets/01.Scenes/MainMenu.unity";
            const string sessionPath = "Assets/05.Prefabs/BoothSession.prefab";
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (string path in new[] { gamePath, menuPath, sessionPath })
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                    throw new InvalidOperationException("Output already exists: " + path + ". Existing assets will not be overwritten.");
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/05.Prefabs/NetworkHuntPlayer.prefab");
            if (playerPrefab == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(source) == null)
                throw new InvalidOperationException("Create and save NetworkHuntTest first.");

            if (!AssetDatabase.CopyAsset(source, gamePath)) throw new InvalidOperationException("Game scene copy failed.");
            Scene game = EditorSceneManager.OpenScene(gamePath, OpenSceneMode.Single);
            foreach (var root in game.GetRootGameObjects())
                foreach (var manager in root.GetComponentsInChildren<NetworkManager>(true))
                    UnityEngine.Object.DestroyImmediate(manager.gameObject);
            EditorSceneManager.MarkSceneDirty(game);
            if (!EditorSceneManager.SaveScene(game)) throw new InvalidOperationException("Game save failed.");

            Scene menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var session = new GameObject("BoothSession");
            var transport = session.AddComponent<UnityTransport>(); transport.UseWebSockets = true;
            var network = session.AddComponent<NetworkManager>();
            network.NetworkConfig.NetworkTransport = transport;
            network.NetworkConfig.PlayerPrefab = playerPrefab;
            network.NetworkConfig.EnableSceneManagement = true;
            var relay = session.AddComponent<RelayConnectionTest>();
            var relaySO = new SerializedObject(relay);
            relaySO.FindProperty("huntGameplay").boolValue = true;
            relaySO.ApplyModifiedPropertiesWithoutUndo();
            session.AddComponent<BoothSessionFlow>();
            session.AddComponent<BoothSessionUI>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(session, sessionPath);
            UnityEngine.Object.DestroyImmediate(session);

            var bootstrap = new GameObject("BoothBootstrap").AddComponent<BoothBootstrap>();
            var bootstrapSO = new SerializedObject(bootstrap);
            bootstrapSO.FindProperty("sessionPrefab").objectReferenceValue = prefab;
            bootstrapSO.ApplyModifiedPropertiesWithoutUndo();
            var camera = new GameObject("MenuCamera", typeof(Camera));
            camera.tag = "MainCamera";
            camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor = new Color(0.025f, 0.04f, 0.065f);
            if (!EditorSceneManager.SaveScene(menu, menuPath)) throw new InvalidOperationException("Menu save failed.");

            // Keep earlier test entries available, but launch the new flow from MainMenu.
            var retained = EditorBuildSettings.scenes.Where(s => s.path != menuPath && s.path != gamePath)
                .Select(s => new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(menuPath, true),
                new EditorBuildSettingsScene(gamePath, true) }.Concat(retained).ToArray();
            Debug.Log("Booth flow created: MainMenu first, BoothGame second. Open MainMenu for host and Web builds. Profile scene-list overrides must include both scenes in this order.");
        }
    }
}
#endif
