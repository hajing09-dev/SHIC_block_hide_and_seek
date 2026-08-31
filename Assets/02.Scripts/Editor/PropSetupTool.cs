#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using SHIC.Props;

namespace SHIC.EditorTools
{
    /// <summary>
    /// 맵에 배치된 사물들에 PropObject 및 Collider를 한 번에 설정해주는 에디터 유틸리티 툴
    /// </summary>
    public class PropSetupTool : EditorWindow
    {
        [MenuItem("Tools/SHIC Block Hunt/Prop Setup Tool")]
        public static void ShowWindow()
        {
            GetWindow<PropSetupTool>("Prop Setup Tool");
        }

        private void OnGUI()
        {
            GUILayout.Label("🛠 사물(Prop) 일괄 세팅 도구", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.HelpBox("Hierarchy에서 변신 가능한 사물로 만들 게임 오브젝트들을 다중 선택한 후 아래 버튼을 누르세요.", MessageType.Info);

            EditorGUILayout.Space();

            if (GUILayout.Button("선택한 오브젝트를 사물(Prop)로 일괄 등록", GUILayout.Height(35)))
            {
                SetupSelectedObjectsAsProps();
            }

            EditorGUILayout.Space();

            if (GUILayout.Button("씬 내 모든 Prop 유효성 검사 (Missing 체크)", GUILayout.Height(25)))
            {
                ValidateAllSceneProps();
            }
        }

        private static void SetupSelectedObjectsAsProps()
        {
            GameObject[] selectedObjects = Selection.gameObjects;
            if (selectedObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("알림", "선택된 게임 오브젝트가 없습니다.", "확인");
                return;
            }

            int count = 0;
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup Props");
            int undoGroup = Undo.GetCurrentGroup();

            foreach (var go in selectedObjects)
            {
                // 1. Collider 확인 및 생성 (없으면 MeshCollider 또는 BoxCollider 부착)
                Collider col = go.GetComponent<Collider>();
                if (col == null)
                {
                    MeshFilter mf = go.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        col = Undo.AddComponent(go, typeof(MeshCollider)) as Collider;
                    }
                    else
                    {
                        col = Undo.AddComponent(go, typeof(BoxCollider)) as Collider;
                    }
                }

                // 2. PropObject 컴포넌트 추가
                PropObject prop = go.GetComponent<PropObject>();
                if (prop == null)
                {
                    prop = Undo.AddComponent(go, typeof(PropObject)) as PropObject;
                }

                if (prop != null)
                {
                    prop.AutoSetupComponents();
                    EditorUtility.SetDirty(go);
                    count++;
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.DisplayDialog("완료", $"{count}개의 오브젝트가 성공적으로 Prop으로 설정되었습니다.", "확인");
        }

        private static void ValidateAllSceneProps()
        {
            PropObject[] props = UnityEngine.Object.FindObjectsByType<PropObject>(FindObjectsSortMode.None);
            int validCount = 0;
            int warningCount = 0;

            foreach (var prop in props)
            {
                if (prop.GetMesh() == null || prop.GetSourceCollider() == null)
                {
                    Debug.LogWarning($"[PropSetupTool] 경고: '{prop.gameObject.name}' 오브젝트의 Mesh 또는 Collider가 비어 있습니다.", prop.gameObject);
                    warningCount++;
                }
                else
                {
                    validCount++;
                }
            }

            EditorUtility.DisplayDialog("검사 완료", $"정상 Prop: {validCount}개\n경고(수정 필요): {warningCount}개\n자세한 내용은 콘솔 창을 확인하세요.", "확인");
        }
    }
}
#endif
