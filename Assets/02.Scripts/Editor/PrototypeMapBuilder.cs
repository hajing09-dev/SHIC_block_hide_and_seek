#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using SHIC.Core;
using SHIC.Props;
using SHIC.Hider;
using SHIC.Seeker;
using SHIC.Audio;

namespace SHIC.EditorTools
{
    /// <summary>
    /// 버튼 한 번으로 창고/장난감 가게 컨셉의 프로토타입 테스트 룸과 도망자/술래/더미 봇을 자동 구성해 주는 에디터 도구
    /// </summary>
    public class PrototypeMapBuilder : EditorWindow
    {
        [MenuItem("Tools/SHIC Block Hunt/Build Prototype Test Room")]
        public static void ShowWindow()
        {
            GetWindow<PrototypeMapBuilder>("Prototype Room Builder");
        }

        private void OnGUI()
        {
            GUILayout.Label("🏗 원클릭 프로토타입 룸 생성기", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.HelpBox("현재 씬에 창고 컨셉의 바닥, 벽, 선반, 각종 블록 사물(박스, 드럼통, 구체) 및 게임 매니저, 도망자(F1), 술래(F2), 사물 위장 더미 로봇(F3)을 한 번에 생성합니다.", MessageType.Info);

            EditorGUILayout.Space();

            if (GUILayout.Button("🚀 프로토타입 테스트 룸 즉시 생성", GUILayout.Height(40)))
            {
                BuildRoom();
            }
        }

        private static void BuildRoom()
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Build Prototype Room");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 최상위 루트 생성
            GameObject roomRoot = new GameObject("[Prototype_Room]");
            Undo.RegisterCreatedObjectUndo(roomRoot, "Create Room Root");

            // 2. 바닥 (Floor)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(roomRoot.transform);
            floor.transform.position = new Vector3(0, -0.5f, 0);
            floor.transform.localScale = new Vector3(24f, 1f, 24f);

            // 3. 벽 4개 (Walls)
            CreateWall("Wall_North", new Vector3(0, 2f, 12f), new Vector3(24f, 4f, 0.5f), roomRoot.transform);
            CreateWall("Wall_South", new Vector3(0, 2f, -12f), new Vector3(24f, 4f, 0.5f), roomRoot.transform);
            CreateWall("Wall_East", new Vector3(12f, 2f, 0), new Vector3(0.5f, 4f, 24f), roomRoot.transform);
            CreateWall("Wall_West", new Vector3(-12f, 2f, 0), new Vector3(0.5f, 4f, 24f), roomRoot.transform);

            // 4. 선반 (Shelves) 그룹
            GameObject shelvesRoot = new GameObject("Shelves");
            shelvesRoot.transform.SetParent(roomRoot.transform);

            CreateShelf(new Vector3(-8f, 0, 8f), shelvesRoot.transform);
            CreateShelf(new Vector3(0f, 0, 8f), shelvesRoot.transform);
            CreateShelf(new Vector3(8f, 0, 8f), shelvesRoot.transform);
            CreateShelf(new Vector3(-8f, 0, -8f), shelvesRoot.transform);
            CreateShelf(new Vector3(8f, 0, -8f), shelvesRoot.transform);

            // 5. 사물들 (Props) 생성 및 배치
            GameObject propsRoot = new GameObject("Props");
            propsRoot.transform.SetParent(roomRoot.transform);

            // 큐브 박스들
            CreateProp(PrimitiveType.Cube, "Prop_Box_Small", new Vector3(-8f, 0.3f, 7.5f), new Vector3(0.6f, 0.6f, 0.6f), propsRoot.transform);
            CreateProp(PrimitiveType.Cube, "Prop_Box_Medium", new Vector3(-7.5f, 1.3f, 8f), new Vector3(0.8f, 0.8f, 0.8f), propsRoot.transform);
            CreateProp(PrimitiveType.Cube, "Prop_Box_Large", new Vector3(-3f, 0.6f, -3f), new Vector3(1.2f, 1.2f, 1.2f), propsRoot.transform);
            CreateProp(PrimitiveType.Cube, "Prop_Box_Large2", new Vector3(-2f, 0.5f, -3f), new Vector3(1.0f, 1.0f, 1.0f), propsRoot.transform);
            CreateProp(PrimitiveType.Cube, "Prop_Box_Stack", new Vector3(-3f, 1.5f, -3f), new Vector3(0.7f, 0.7f, 0.7f), propsRoot.transform);

            // 원통형 에너지 배터리/드럼통들
            CreateProp(PrimitiveType.Cylinder, "Prop_Energy_Barrel1", new Vector3(3f, 0.75f, 3f), new Vector3(0.8f, 0.75f, 0.8f), propsRoot.transform);
            CreateProp(PrimitiveType.Cylinder, "Prop_Energy_Barrel2", new Vector3(4f, 0.75f, 3.5f), new Vector3(0.8f, 0.75f, 0.8f), propsRoot.transform);
            CreateProp(PrimitiveType.Cylinder, "Prop_Small_Battery", new Vector3(0f, 1.3f, 8f), new Vector3(0.4f, 0.4f, 0.4f), propsRoot.transform);

            // 구체형 센서/로봇 코어
            CreateProp(PrimitiveType.Sphere, "Prop_Robot_Core1", new Vector3(8f, 1.3f, 8f), new Vector3(0.5f, 0.5f, 0.5f), propsRoot.transform);
            CreateProp(PrimitiveType.Sphere, "Prop_Robot_Core2", new Vector3(5f, 0.35f, -5f), new Vector3(0.7f, 0.7f, 0.7f), propsRoot.transform);

            // 6. 게임 매니저 (_Managers) 생성
            if (UnityEngine.Object.FindObjectsByType<GameManager>(FindObjectsSortMode.None).Length == 0)
            {
                GameObject managers = new GameObject("_Managers");
                Undo.RegisterCreatedObjectUndo(managers, "Create Managers");
                managers.AddComponent<BatteryManager>();
                managers.AddComponent<GameManager>();
                managers.AddComponent<RoleSwitchManager>();
            }

            // 7. 도망자 플레이어 (Player_Hider) 생성
            if (UnityEngine.Object.FindObjectsByType<HiderController>(FindObjectsSortMode.None).Length == 0)
            {
                CreateHiderPlayer(new Vector3(-2f, 1f, 0));
            }

            // 8. 술래 플레이어 (Player_Seeker) 생성
            if (UnityEngine.Object.FindObjectsByType<SeekerController>(FindObjectsSortMode.None).Length == 0)
            {
                CreateSeekerPlayer(new Vector3(2f, 1f, 0));
            }

            // 9. 사물 위장 더미 로봇 (Dummy_Hider) 2대 생성
            CreateHiderDummy(new Vector3(-7.5f, 0.9f, 6.5f), "Dummy_Hider_1");
            CreateHiderDummy(new Vector3(4f, 0.9f, -3f), "Dummy_Hider_2");

            // 10. 씬에 남아있는 독립 Main Camera의 AudioListener 정리
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.transform.parent == null)
            {
                AudioListener mainListener = mainCam.GetComponent<AudioListener>();
                if (mainListener != null)
                {
                    Undo.DestroyObjectImmediate(mainListener);
                }
            }

            // 11. 인게임 UI Canvas (SeekerHUD, HiderHUD, SoundRadarUI, Crosshair) 자동 생성
            PrototypeUIBuilder.BuildIngameUICanvas();

            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.DisplayDialog("생성 완료!", "프로토타입 룸, 플레이어, 더미 봇 및 [인게임 HUD Canvas]가 성공적으로 생성되었습니다.\n\n[1-PC 역할 전환 & 조작법]\n- [F1] 도망자 모드 (이동, E 변신, Q 고정)\n- [F2] 술래 모드 (좌클릭 사격, 우클릭 줌, F 청각 집중 레이더)\n- [F3] 더미 로봇 사물 재위장\n- 상단 배터리 게이지 & 크로스헤어 & 소리 레이더 연동", "확인");
        }

        private static void CreateWall(string name, Vector3 pos, Vector3 scale, Transform parent)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
        }

        private static void CreateShelf(Vector3 basePos, Transform parent)
        {
            GameObject shelf = new GameObject("Shelf");
            shelf.transform.SetParent(parent);
            shelf.transform.position = basePos;

            CreateShelfPlate(new Vector3(0, 0.1f, 0), shelf.transform);
            CreateShelfPlate(new Vector3(0, 1.0f, 0), shelf.transform);
            CreateShelfPlate(new Vector3(0, 2.0f, 0), shelf.transform);

            CreateShelfPillar(new Vector3(-1.4f, 1.0f, -0.4f), shelf.transform);
            CreateShelfPillar(new Vector3(1.4f, 1.0f, -0.4f), shelf.transform);
            CreateShelfPillar(new Vector3(-1.4f, 1.0f, 0.4f), shelf.transform);
            CreateShelfPillar(new Vector3(1.4f, 1.0f, 0.4f), shelf.transform);
        }

        private static void CreateShelfPlate(Vector3 localPos, Transform parent)
        {
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            plate.transform.SetParent(parent);
            plate.transform.localPosition = localPos;
            plate.transform.localScale = new Vector3(3f, 0.08f, 1f);
        }

        private static void CreateShelfPillar(Vector3 localPos, Transform parent)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = "Pillar";
            pillar.transform.SetParent(parent);
            pillar.transform.localPosition = localPos;
            pillar.transform.localScale = new Vector3(0.08f, 2.0f, 0.08f);
        }

        private static void CreateProp(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Transform parent)
        {
            GameObject propGo = GameObject.CreatePrimitive(type);
            propGo.name = name;
            propGo.transform.SetParent(parent);
            propGo.transform.position = pos;
            propGo.transform.localScale = scale;

            PropObject prop = propGo.AddComponent<PropObject>();
            prop.AutoSetupComponents();
        }

        public static GameObject CreateHiderPlayer(Vector3 spawnPos, string name = "Player_Hider")
        {
            GameObject player = new GameObject(name);
            player.transform.position = spawnPos;

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0, 0.9f, 0);

            BoxCollider col = player.AddComponent<BoxCollider>();
            col.size = new Vector3(0.8f, 1.8f, 0.8f);
            col.center = new Vector3(0, 0.9f, 0);

            // 로봇 시각용 모델 (Capsule)
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "VisualModel";
            visual.transform.SetParent(player.transform);
            visual.transform.localPosition = new Vector3(0, 0.9f, 0);
            visual.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);

            Collider visualCol = visual.GetComponent<Collider>();
            if (visualCol != null) UnityEngine.Object.DestroyImmediate(visualCol);

            // 카메라 타겟 및 카메라 생성
            GameObject camTarget = new GameObject("CameraTarget");
            camTarget.transform.SetParent(player.transform);
            camTarget.transform.localPosition = new Vector3(0, 1.6f, 0);

            GameObject camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(camTarget.transform);
            camGo.transform.localPosition = new Vector3(0, 0.5f, -3.0f);
            camGo.transform.localRotation = Quaternion.Euler(10f, 0, 0);
            Camera cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();

            // 스크립트 연결
            PropMorpher morpher = player.AddComponent<PropMorpher>();
            HiderController controller = player.AddComponent<HiderController>();
            RobotClueModule clueModule = player.AddComponent<RobotClueModule>();
            player.AddComponent<HitboxVisualizer>();
            player.AddComponent<SoundHintModule>();

            AudioSource audio = player.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;

            SerializedObject soMorpher = new SerializedObject(morpher);
            soMorpher.FindProperty("visualRoot").objectReferenceValue = visual;
            soMorpher.FindProperty("targetMeshFilter").objectReferenceValue = visual.GetComponent<MeshFilter>();
            soMorpher.FindProperty("targetMeshRenderer").objectReferenceValue = visual.GetComponent<MeshRenderer>();
            soMorpher.FindProperty("playerBoxCollider").objectReferenceValue = col;
            soMorpher.FindProperty("characterController").objectReferenceValue = cc;
            soMorpher.ApplyModifiedProperties();

            SerializedObject soController = new SerializedObject(controller);
            soController.FindProperty("cameraTarget").objectReferenceValue = camTarget.transform;
            soController.FindProperty("morpher").objectReferenceValue = morpher;
            soController.ApplyModifiedProperties();

            SerializedObject soClue = new SerializedObject(clueModule);
            soClue.FindProperty("visualRoot").objectReferenceValue = visual.transform;
            soClue.FindProperty("propMorpher").objectReferenceValue = morpher;
            soClue.FindProperty("hiderController").objectReferenceValue = controller;
            soClue.ApplyModifiedProperties();

            Undo.RegisterCreatedObjectUndo(player, "Create Hider Player");
            return player;
        }

        public static GameObject CreateSeekerPlayer(Vector3 spawnPos)
        {
            GameObject player = new GameObject("Player_Seeker");
            player.transform.position = spawnPos;

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0, 0.9f, 0);

            GameObject camGo = new GameObject("SeekerCamera");
            camGo.transform.SetParent(player.transform);
            camGo.transform.localPosition = new Vector3(0, 1.6f, 0);
            Camera cam = camGo.AddComponent<Camera>();
            AudioListener listener = camGo.AddComponent<AudioListener>();

            // 초기 도망자 모드일 때 비활성화 상태로 시작
            cam.enabled = false;
            listener.enabled = false;

            ShockBlaster blaster = player.AddComponent<ShockBlaster>();
            SeekerController controller = player.AddComponent<SeekerController>();
            controller.enabled = false;

            SerializedObject soBlaster = new SerializedObject(blaster);
            soBlaster.FindProperty("muzzlePoint").objectReferenceValue = camGo.transform;
            soBlaster.ApplyModifiedProperties();

            SerializedObject soController = new SerializedObject(controller);
            soController.FindProperty("seekerCamera").objectReferenceValue = cam;
            soController.FindProperty("blaster").objectReferenceValue = blaster;
            soController.ApplyModifiedProperties();

            Undo.RegisterCreatedObjectUndo(player, "Create Seeker Player");
            return player;
        }

        public static void CreateHiderDummy(Vector3 spawnPos, string name)
        {
            GameObject dummyGo = new GameObject(name);
            dummyGo.transform.position = spawnPos;

            CharacterController cc = dummyGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0, 0.9f, 0);

            BoxCollider col = dummyGo.AddComponent<BoxCollider>();
            col.size = new Vector3(0.8f, 1.8f, 0.8f);
            col.center = new Vector3(0, 0.9f, 0);

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "VisualModel";
            visual.transform.SetParent(dummyGo.transform);
            visual.transform.localPosition = new Vector3(0, 0.9f, 0);
            visual.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);

            Collider visualCol = visual.GetComponent<Collider>();
            if (visualCol != null) UnityEngine.Object.DestroyImmediate(visualCol);

            PropMorpher morpher = dummyGo.AddComponent<PropMorpher>();
            HiderController controller = dummyGo.AddComponent<HiderController>();
            dummyGo.AddComponent<SoundHintModule>();
            dummyGo.AddComponent<HiderDummy>();

            AudioSource audio = dummyGo.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;

            SerializedObject soMorpher = new SerializedObject(morpher);
            soMorpher.FindProperty("visualRoot").objectReferenceValue = visual;
            soMorpher.FindProperty("targetMeshFilter").objectReferenceValue = visual.GetComponent<MeshFilter>();
            soMorpher.FindProperty("targetMeshRenderer").objectReferenceValue = visual.GetComponent<MeshRenderer>();
            soMorpher.FindProperty("playerBoxCollider").objectReferenceValue = col;
            soMorpher.FindProperty("characterController").objectReferenceValue = cc;
            soMorpher.ApplyModifiedProperties();

            Undo.RegisterCreatedObjectUndo(dummyGo, "Create Dummy Hider");
        }
    }
}
#endif
