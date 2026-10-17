#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SHIC.Core;
using SHIC.Props;
using SHIC.Hider;
using SHIC.Seeker;

namespace SHIC.EditorTools
{
    /// <summary>
    /// CyberGirl (Stylized Cyberpunk City Props) 에셋의 사이버펑크 거리 씬(SampleScene_URP)을
    /// 우리 게임의 공식 플레이 맵(01.Scenes/CyberCityMap.unity)으로 즉시 변환하는 원클릭 세팅 툴
    /// </summary>
    public class CyberCityMapSetupTool : EditorWindow
    {
        private const string OriginalScenePath = "Assets/CyberGirl/URP/Scenes/SampleScene_URP.unity";
        private const string TargetScenePath = "Assets/01.Scenes/CyberCityMap.unity";

        [MenuItem("Tools/SHIC Block Hunt/Setup Cyber City Map")]
        public static void ShowWindow()
        {
            GetWindow<CyberCityMapSetupTool>("Cyber City Map Setup");
        }

        private void OnGUI()
        {
            GUILayout.Label("🏙️ 사이버펑크 도시(Cyber City) 맵 원클릭 변환기", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.HelpBox(
                "CyberGirl(Stylized Cyberpunk City Props)의 완성된 거리 씬을 우리 게임의 공식 맵으로 변환합니다.\n\n" +
                "• 거리 내 모든 소품(ATM, 핫도그 카트, 실외기, 피자 박스, 쓰레기통, 드럼통 등)을 PropObject로 자동 변환\n" +
                "• 데모 카메라 정리 및 플레이어(Hider/Seeker) / 더미 로봇 2대 자동 스폰\n" +
                "• 인게임 HUD Canvas (배터리, 정밀 복제권, 소리 레이더) 자동 생성\n" +
                "• 'Assets/01.Scenes/CyberCityMap.unity'로 안전하게 복제 저장",
                MessageType.Info);

            EditorGUILayout.Space();

            if (GUILayout.Button("🚀 사이버펑크 도시 맵 즉시 구성 (새 씬 복제 및 세팅)", GUILayout.Height(45)))
            {
                SetupCyberCityMap(cloneNewScene: true);
            }

            EditorGUILayout.Space();

            if (GUILayout.Button("현재 열린 씬에 사이버 시티 세팅 적용", GUILayout.Height(30)))
            {
                SetupCyberCityMap(cloneNewScene: false);
            }
        }

        public static void SetupCyberCityMap(bool cloneNewScene)
        {
            // 1. 씬 열기 및 복제
            if (cloneNewScene)
            {
                if (!System.IO.File.Exists(OriginalScenePath))
                {
                    EditorUtility.DisplayDialog("오류", $"원본 데모 씬을 찾을 수 없습니다:\n{OriginalScenePath}", "확인");
                    return;
                }

                if (!AssetDatabase.IsValidFolder("Assets/01.Scenes"))
                {
                    AssetDatabase.CreateFolder("Assets", "01.Scenes");
                }

                AssetDatabase.CopyAsset(OriginalScenePath, TargetScenePath);
                AssetDatabase.Refresh();

                EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup Cyber City Map");
            int undoGroup = Undo.GetCurrentGroup();

            Scene currentScene = SceneManager.GetActiveScene();

            // 2. 데모용 독립 Main Camera 및 오디오 리스너 충돌 정리
            CleanSceneCameras();

            // 3. 사이버펑크 소품 자동 탐색 및 PropObject 등록
            int convertedPropsCount = ConvertCyberPropsInScene();

            // 4. 스폰 기준 위치 탐색 (도로/인도 바닥 레이캐스트)
            Vector3 spawnFloorPos = FindCitySpawnPosition();

            // 5. 게임 매니저 (_Managers) 생성
            if (Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include) == null)
            {
                GameObject managers = new GameObject("_Managers");
                Undo.RegisterCreatedObjectUndo(managers, "Create Managers");
                managers.AddComponent<BatteryManager>();
                managers.AddComponent<GameManager>();
                managers.AddComponent<RoleSwitchManager>();
            }

            // 6. 플레이어 스폰 (Hider, Seeker)
            HiderController existingHider = FindFirstPlayableHider();
            if (existingHider == null)
            {
                PrototypeMapBuilder.CreateHiderPlayer(spawnFloorPos + Vector3.up * 0.1f, "Player_Hider");
            }
            else
            {
                existingHider.transform.position = spawnFloorPos + Vector3.up * 0.1f;
            }

            SeekerController existingSeeker = Object.FindFirstObjectByType<SeekerController>(FindObjectsInactive.Include);
            if (existingSeeker == null)
            {
                PrototypeMapBuilder.CreateSeekerPlayer(spawnFloorPos + Vector3.forward * 4.5f + Vector3.up * 0.1f);
            }
            else
            {
                existingSeeker.transform.position = spawnFloorPos + Vector3.forward * 4.5f + Vector3.up * 0.1f;
            }

            // 7. 더미 로봇 2대 스폰 (사물 위장 봇)
            HiderDummy[] existingDummies = Object.FindObjectsByType<HiderDummy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existingDummies.Length == 0)
            {
                PrototypeMapBuilder.CreateHiderDummy(spawnFloorPos + new Vector3(-3.5f, 0.1f, 3.0f), "Dummy_Hider_1");
                PrototypeMapBuilder.CreateHiderDummy(spawnFloorPos + new Vector3(3.5f, 0.1f, -3.0f), "Dummy_Hider_2");
            }

            // 8. 인게임 HUD Canvas 생성 및 참조 자동 연결
            PrototypeUIBuilder.BuildIngameUICanvas();

            // 9. 씬 저장
            EditorSceneManager.MarkSceneDirty(currentScene);
            EditorSceneManager.SaveScene(currentScene);

            Undo.CollapseUndoOperations(undoGroup);

            EditorUtility.DisplayDialog(
                "사이버펑크 도시 맵 세팅 완료!",
                $"Cyberpunk City 맵 세팅이 성공적으로 완료되었습니다!\n\n" +
                $"• 변신 가능 사물(Prop): {convertedPropsCount}개 등록 완료\n" +
                $"  (ATM, 핫도그 카트, 실외기, 피자 박스, 쓰레기통, 드럼통 등)\n" +
                $"• 플레이어 스폰 위치: {spawnFloorPos}\n" +
                $"• 1-PC 역할 전환: [F1] 도망자 / [F2] 술래 / [F3] 더미 위장\n" +
                $"• 저장 위치: {(cloneNewScene ? TargetScenePath : currentScene.path)}\n\n" +
                $"지금 바로 Play(▶)를 눌러 사이버펑크 도시에서 플레이해 보세요!",
                "확인");
        }

        /// <summary>
        /// 씬 내 모든 오브젝트 중 CyberGirl 소품(ATM, Cart, Trash, AC, Pizza 등)을 찾아 PropObject로 등록
        /// </summary>
        private static int ConvertCyberPropsInScene()
        {
            GameObject[] allObjects = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;

            foreach (GameObject go in allObjects)
            {
                if (go == null) continue;
                string name = go.name.ToLower();

                // 사물 패턴 매칭
                string propDisplayName = null;

                if (name.Contains("air_conditioning"))
                {
                    propDisplayName = "Air Conditioner Unit";
                }
                else if (name.Contains("prop_atm"))
                {
                    propDisplayName = "ATM Machine";
                }
                else if (name.Contains("barrel"))
                {
                    propDisplayName = "Fuel Barrel";
                }
                else if (name.Contains("cart_hot_dog"))
                {
                    propDisplayName = "Hot Dog Stand";
                }
                else if (name.Contains("cart_ice_cream"))
                {
                    propDisplayName = "Ice Cream Cart";
                }
                else if (name.Contains("pizzabox"))
                {
                    propDisplayName = "Pizza Box";
                }
                else if (name.Contains("trash_can"))
                {
                    propDisplayName = "Street Trash Can";
                }
                else if (name.Contains("trash_bag"))
                {
                    propDisplayName = "Trash Bag";
                }
                else if (name.Contains("cardboard"))
                {
                    propDisplayName = "Cardboard Box";
                }
                else if (name.Contains("concrete_barrier"))
                {
                    propDisplayName = "Road Barrier";
                }
                else if (name.Contains("bump_stop"))
                {
                    propDisplayName = "Parking Stopper";
                }
                else if (name.Contains("mattress"))
                {
                    propDisplayName = "Mattress";
                }
                else if (name.Contains("spray_paint"))
                {
                    propDisplayName = "Spray Paint Can";
                }
                else if (name.Contains("bottle"))
                {
                    propDisplayName = "Glass Bottle";
                }
                else if (name.Contains("prop_can"))
                {
                    propDisplayName = "Soda Can";
                }
                else if (name.Contains("prop_cup"))
                {
                    propDisplayName = "Paper Cup";
                }
                else if (name.Contains("prop_sign"))
                {
                    propDisplayName = "Cyber Sign";
                }
                else if (name.Contains("fence"))
                {
                    propDisplayName = "Metal Fence";
                }
                else if (name.Contains("grill"))
                {
                    propDisplayName = "Vent Grill";
                }
                else if (name.Contains("tube_") || name.Contains("tubes"))
                {
                    propDisplayName = "Industrial Pipe";
                }

                if (propDisplayName == null) continue;

                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                // 3.5m를 초과하는 거대 환경 구조물(5.6m 연속 주차턱 등)은 플레이어 위장 소품에서 제외
                Vector3 scaledSize = Vector3.Scale(mf.sharedMesh.bounds.size, go.transform.lossyScale);
                if (scaledSize.x > 3.5f || scaledSize.y > 3.5f || scaledSize.z > 3.5f || name.Contains("bump_stop_03"))
                {
                    PropObject existing = go.GetComponent<PropObject>();
                    if (existing != null)
                    {
                        Undo.DestroyObjectImmediate(existing);
                    }
                    continue;
                }

                // 1. Collider 확인 및 부착
                Collider col = go.GetComponent<Collider>();
                if (col == null)
                {
                    col = Undo.AddComponent(go, typeof(BoxCollider)) as Collider;
                }

                // 2. PropObject 컴포넌트 추가 및 필드 바인딩
                PropObject prop = go.GetComponent<PropObject>();
                if (prop == null)
                {
                    prop = Undo.AddComponent(go, typeof(PropObject)) as PropObject;
                }

                if (prop != null)
                {
                    SerializedObject so = new SerializedObject(prop);
                    
                    SerializedProperty pName = so.FindProperty("propName");
                    if (pName != null) pName.stringValue = propDisplayName;

                    SerializedProperty pFilter = so.FindProperty("meshFilter");
                    if (pFilter != null) pFilter.objectReferenceValue = mf;

                    SerializedProperty pRenderer = so.FindProperty("meshRenderer");
                    if (pRenderer != null) pRenderer.objectReferenceValue = go.GetComponent<MeshRenderer>();

                    SerializedProperty pCol = so.FindProperty("sourceCollider");
                    if (pCol != null) pCol.objectReferenceValue = col;

                    SerializedProperty pOriginalMesh = so.FindProperty("originalMesh");
                    if (pOriginalMesh != null) pOriginalMesh.objectReferenceValue = mf.sharedMesh;

                    so.ApplyModifiedProperties();
                    prop.AutoSetupComponents();

                    // 사물이 런타임에 도시 전체 메쉬와 합쳐지지 않도록 BatchingStatic 플래그 해제
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                    flags &= ~StaticEditorFlags.BatchingStatic;
                    GameObjectUtility.SetStaticEditorFlags(go, flags);

                    EditorUtility.SetDirty(go);
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 도로/인도 바닥으로 레이캐스트하여 플레이어 스폰 위치 탐색
        /// </summary>
        private static Vector3 FindCitySpawnPosition()
        {
            // 중앙 도로/인도 좌표 기준 레이캐스트
            Vector3 testPos = new Vector3(0f, 10f, -2f);
            if (Physics.Raycast(testPos, Vector3.down, out RaycastHit hit, 30f))
            {
                return hit.point;
            }

            // Fallback
            return new Vector3(0f, 0.1f, -2f);
        }

        /// <summary>
        /// 씬의 기본 Main Camera 비활성화 및 중복 AudioListener 제거
        /// </summary>
        private static void CleanSceneCameras()
        {
            Camera[] allCams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Camera cam in allCams)
            {
                if (!cam.name.Contains("PlayerCamera") && !cam.name.Contains("SeekerCamera"))
                {
                    AudioListener listener = cam.GetComponent<AudioListener>();
                    if (listener != null)
                    {
                        Undo.DestroyObjectImmediate(listener);
                    }
                    cam.gameObject.SetActive(false);
                }
            }
        }

        private static HiderController FindFirstPlayableHider()
        {
            HiderController[] hiders = Object.FindObjectsByType<HiderController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var h in hiders)
            {
                if (h.GetComponent<HiderDummy>() == null) return h;
            }
            return null;
        }

        [MenuItem("Tools/SHIC Block Hunt/Clean Oversized Props from Scene")]
        [InitializeOnLoadMethod]
        public static void CleanOversizedPropsInActiveScene()
        {
            PropObject[] allProps = Object.FindObjectsByType<PropObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int removed = 0;
            int updated = 0;
            foreach (var p in allProps)
            {
                if (p == null) continue;
                Mesh m = p.GetMesh();
                string goName = p.gameObject.name.ToLower();
                bool isOversized = false;
                if (m != null)
                {
                    Vector3 s = Vector3.Scale(m.bounds.size, p.transform.lossyScale);
                    if (s.x > 3.5f || s.y > 3.5f || s.z > 3.5f)
                    {
                        isOversized = true;
                    }
                }
                if (goName.Contains("bump_stop_03") || isOversized)
                {
                    Undo.DestroyObjectImmediate(p);
                    removed++;
                    continue;
                }

                // 모든 유효한 사물에 대해 BatchingStatic 해제 및 원본 에셋 메쉬 바인딩
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(p.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0)
                {
                    flags &= ~StaticEditorFlags.BatchingStatic;
                    GameObjectUtility.SetStaticEditorFlags(p.gameObject, flags);
                    updated++;
                }

                MeshFilter mf = p.GetComponent<MeshFilter>();
                MeshCollider mc = p.GetComponent<MeshCollider>();
                Mesh validSourceMesh = (mf != null && mf.sharedMesh != null && !mf.sharedMesh.name.StartsWith("Combined Mesh")) 
                    ? mf.sharedMesh 
                    : (mc != null && mc.sharedMesh != null && !mc.sharedMesh.name.StartsWith("Combined Mesh") ? mc.sharedMesh : null);

                if (validSourceMesh != null && p.OriginalMesh == null)
                {
                    p.OriginalMesh = validSourceMesh;
                    EditorUtility.SetDirty(p);
                    updated++;
                }
            }

            if (removed > 0 || updated > 0)
            {
                Debug.Log($"[CyberCityMapSetupTool] 사물 데이터 정비 완료: 대형 구조물 {removed}개 제거, BatchingStatic 해제 및 원본 메쉬 바인딩 {updated}건 완료.");
                var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (activeScene.isDirty)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(activeScene);
                }
            }
        }
    }
}
#endif
