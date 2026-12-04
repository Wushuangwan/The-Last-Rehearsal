using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A 首轮公共 UI 调整，只编辑自己维护的源 Prefab，不重写 B 场景。</summary>
public static class CommonCanvasPolish
{
    public static void Apply()
    {
        const string path = "Assets/_Project/Prefabs/UI/PFB_CommonCanvas.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Rect(root, "Header/Heading", new Vector2(24, 52), new Vector2(-250, -8));
            Rect(root, "Header/Status", new Vector2(24, 10), new Vector2(-250, -68));
            Rect(root, "DialoguePanel/Speaker", new Vector2(32, 200), new Vector2(-32, -20));
            var note = root.transform.Find("DevelopmentNote").GetComponent<RectTransform>();
            note.anchorMin = Vector2.zero; note.anchorMax = Vector2.right;
            note.offsetMin = new Vector2(48, 16); note.offsetMax = new Vector2(-48, 46);
            root.transform.Find("TransitionOverlay").GetComponent<Image>().raycastTarget = true;
            var hud = new SerializedObject(root.GetComponent<SceneHud>());
            hud.FindProperty("actionCard").objectReferenceValue = root.transform.Find("ActionCard").gameObject;
            hud.FindProperty("navigationRoot").objectReferenceValue = root.transform.Find("ObjectNavigation").gameObject;
            hud.ApplyModifiedPropertiesWithoutUndo();
            root.transform.Find("ObjectNavigation").gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        A0Validation.Run();
    }
    private static void Rect(GameObject root, string name, Vector2 lower, Vector2 upper)
    {
        var rect = root.transform.Find(name).GetComponent<RectTransform>();
        rect.offsetMin = lower; rect.offsetMax = upper;
    }
}

