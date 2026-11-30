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
using SHIC.Hider;
using SHIC.Props;

namespace SHIC.EditorTools
{
    public static class NetworkHuntSceneBuilder
    {
        [MenuItem("Tools/SHIC Block Hunt/Create Network Hunt Test Scene")]
        public static void Create()
        {
            const string scenePath = "Assets/01.Scenes/NetworkHuntTest.unity";
            const string prefabPath = "Assets/05.Prefabs/NetworkHuntPlayer.prefab";
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null || AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                throw new InvalidOperationException("Network Hunt assets already exist. Open the existing scene or rename them first.");
            if (!AssetDatabase.IsValidFolder("Assets/08.Settings")) AssetDatabase.CreateFolder("Assets", "08.Settings");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Primitive("Ground", new Vector3(0, -0.25f, 0), new Vector3(22, 0.5f, 22));
            Primitive("North", new Vector3(0, 1.5f, 11), new Vector3(22, 3, 0.4f));
            Primitive("South", new Vector3(0, 1.5f, -11), new Vector3(22, 3, 0.4f));
            Primitive("East", new Vector3(11, 1.5f, 0), new Vector3(0.4f, 3, 22));
            Primitive("West", new Vector3(-11, 1.5f, 0), new Vector3(0.4f, 3, 22));
            var props = new PropObject[9];
            for (int i = 0; i < props.Length; i++)
            {
                var obj = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Cube : i % 3 == 1 ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
                obj.name = "Prop_" + i;
                obj.transform.position = new Vector3(-6 + (i % 3) * 6, 0.5f, -2 + (i / 3) * 4);
                if (i % 3 == 2) obj.transform.localScale = new Vector3(1, 0.5f, 1);
                props[i] = obj.AddComponent<PropObject>();
                props[i].OriginalMesh = obj.GetComponent<MeshFilter>().sharedMesh;
                props[i].AutoSetupComponents();
            }
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            var overview = new GameObject("Overview", typeof(Camera));
            overview.tag = "MainCamera";
            overview.transform.position = new Vector3(0, 20, -10);
            overview.transform.LookAt(Vector3.zero);

            var player = new GameObject("NetworkHuntPlayer", typeof(CharacterController), typeof(BoxCollider));
            var cc = player.GetComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = Vector3.up * 0.9f;
            var box = player.GetComponent<BoxCollider>();
            box.size = new Vector3(0.7f, 1.8f, 0.7f); box.center = Vector3.up * 0.9f; box.isTrigger = true;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "VisualModel"; visual.transform.SetParent(player.transform, false);
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.localScale = new Vector3(0.7f, 1.8f, 0.7f);
            visual.transform.localPosition = Vector3.up * 0.9f;
            var morpher = player.AddComponent<PropMorpher>();
            var morphSO = new SerializedObject(morpher);
            Ref(morphSO, "visualRoot", visual);
            Ref(morphSO, "targetMeshFilter", visual.GetComponent<MeshFilter>());
            Ref(morphSO, "targetMeshRenderer", visual.GetComponent<MeshRenderer>());
            Ref(morphSO, "playerBoxCollider", box); Ref(morphSO, "characterController", cc);
            morphSO.ApplyModifiedPropertiesWithoutUndo();
            var pivot = new GameObject("CameraPivot"); pivot.transform.SetParent(player.transform, false);
            pivot.transform.localPosition = Vector3.up * 1.3f;
            var camObj = new GameObject("View", typeof(Camera), typeof(AudioListener));
            camObj.transform.SetParent(pivot.transform, false);
            camObj.transform.localPosition = new Vector3(0, 0.2f, -3);
            camObj.GetComponent<Camera>().enabled = false;
            camObj.GetComponent<AudioListener>().enabled = false;
            player.AddComponent<NetworkObject>(); player.AddComponent<NetworkTransform>();
            var huntPlayer = player.AddComponent<NetworkHuntPlayer>();
            var playerSO = new SerializedObject(huntPlayer);
            Ref(playerSO, "view", camObj.GetComponent<Camera>()); Ref(playerSO, "cameraPivot", pivot.transform);
            playerSO.ApplyModifiedPropertiesWithoutUndo();
            var prefab = PrefabUtility.SaveAsPrefabAsset(player, prefabPath);
            UnityEngine.Object.DestroyImmediate(player);

            var root = new GameObject("NetworkHuntConnection");
            var transport = root.AddComponent<UnityTransport>(); transport.UseWebSockets = true;
            var manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = prefab;
            var connection = root.AddComponent<RelayConnectionTest>();
            var connectionSO = new SerializedObject(connection);
            connectionSO.FindProperty("huntGameplay").boolValue = true; connectionSO.ApplyModifiedPropertiesWithoutUndo();
            var roundRoot = new GameObject("NetworkHuntRound", typeof(NetworkObject));
            var round = roundRoot.AddComponent<NetworkHuntRound>();
            var roundSO = new SerializedObject(round);
            var array = roundSO.FindProperty("props"); array.arraySize = props.Length;
            for (int i = 0; i < props.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = props[i];
            var config = AssetDatabase.LoadAssetAtPath<BalanceConfig>("Assets/08.Settings/NetworkHuntBalance.asset");
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<BalanceConfig>();
                AssetDatabase.CreateAsset(config, "Assets/08.Settings/NetworkHuntBalance.asset");
            }
            Ref(roundSO, "balance", config); roundSO.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new InvalidOperationException("Scene save failed.");
            Debug.Log("Network Hunt scene saved. Add this same scene to PC/Web build list. Host=Seeker, joiners=Hiders. All READY, then host START.");
        }

        private static void Primitive(string name, Vector3 position, Vector3 scale)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name; obj.transform.position = position; obj.transform.localScale = scale;
        }
        private static void Ref(SerializedObject so, string field, UnityEngine.Object value)
        { so.FindProperty(field).objectReferenceValue = value; }
    }
}
#endif
