using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>一次性初始化；已有七场景或公共 Prefab 时拒绝覆盖，避免覆盖 B 的工作。</summary>
public static class SevenSceneSetup
{
    private const string Root = "Assets/_Project/";
    private const string UiPath = Root + "Prefabs/UI/PFB_CommonCanvas.prefab";
    private static readonly Color Paper = new Color(0.95f, 0.91f, 0.82f);
    private static readonly Color Gold = new Color(0.78f, 0.63f, 0.39f);
    private static Font font;

    [MenuItem("最后一遍排练/A0/创建七场景（不覆盖已有资源）")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
        for (int i = 1; i <= 7; i++)
            if (File.Exists(Root + "Scenes/" + SceneCatalog.Name((SceneId)i) + ".unity"))
                throw new InvalidOperationException("七场景已存在，拒绝重新生成覆盖。请在现有场景/Prefab 编辑。");
        if (File.Exists(UiPath)) throw new InvalidOperationException("公共 UI 已存在，拒绝覆盖。");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Root + "Resources");
        var settings = AssetDatabase.LoadAssetAtPath<FlowSettings>(Root + "Resources/CFG_Flow.asset");
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<FlowSettings>();
            AssetDatabase.CreateAsset(settings, Root + "Resources/CFG_Flow.asset");
        }
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var canvas = BuildCanvas();
        var prefab = PrefabUtility.SaveAsPrefabAsset(canvas, UiPath);
        UnityEngine.Object.DestroyImmediate(canvas);
        for (int i = 1; i <= 7; i++) CreateScene((SceneId)i, settings, prefab);
        EditorBuildSettings.scenes = Enumerable.Range(1, 7).Select(i =>
            new EditorBuildSettingsScene(Root + "Scenes/" + SceneCatalog.Name((SceneId)i) + ".unity", true)).ToArray();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Root + "Scenes/SCN_01_StageWide.unity");
        Debug.Log("A0 七场景/公共 Canvas 已生成；旧四场景保留但不在构建列表。");
    }
    private static void CreateScene(SceneId id, FlowSettings settings, GameObject canvasPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var manager = new GameObject("GM_GameManager").AddComponent<GameManager>();
        Set(manager, "settings", settings);
        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera"; camera.orthographic = true; camera.orthographicSize = 5;
        camera.transform.position = new Vector3(0, 0, -10);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.035f, 0.04f, 0.055f);
        camera.gameObject.AddComponent<AudioListener>();
        var background = new GameObject("BG_Background");
        background.transform.position = new Vector3(0, 0, 10);
        var renderer = background.AddComponent<SpriteRenderer>(); renderer.sortingOrder = -1000;
        string bg = id == SceneId.StageWide || id == SceneId.StageClose ? "Stage" : "Backstage";
        renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/Backgrounds/ART_BG_" + bg + ".png");
        var fit = background.AddComponent<SceneBackground>(); Set(fit, "targetCamera", camera);
        var content = new GameObject("Content_ProgramB_Mount");
        if (id == SceneId.StageWide || id == SceneId.StageClose) content.name = "Content_ProgramA_Mount";
        new GameObject("Hotspots_Mount").transform.SetParent(content.transform);
        new GameObject("ObjectVisuals_Mount").transform.SetParent(content.transform);
        new GameObject("LocalAudio_Mount").transform.SetParent(content.transform);
        PrefabUtility.InstantiatePrefab(canvasPrefab, scene);
        var eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();
        eventSystem.gameObject.AddComponent<StandaloneInputModule>();
        EditorSceneManager.SaveScene(scene, Root + "Scenes/" + SceneCatalog.Name(id) + ".unity");
    }
    private static GameObject BuildCanvas()
    {
        var root = new GameObject("UI_CommonCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<CanvasFont>();
        var hud = root.AddComponent<SceneHud>();
        var top = Panel("Header", root.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -144), new Vector2(-32, -28), new Color(0.055f, 0.06f, 0.07f, 0.82f));
        var title = Label("Heading", top.transform, "Before the Final Act", 32, new Vector2(24, 52), new Vector2(-250, -8));
        var status = Label("Status", top.transform, "A0 · 七场景公共骨架", 20, new Vector2(24, 10), new Vector2(-250, -68));
        var menu = Button("Menu", top.transform, "返回菜单", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-205, -26), new Vector2(-24, 26), false);
        var bottom = Panel("ActionCard", root.transform, Vector2.zero, Vector2.zero, new Vector2(48, 64), new Vector2(790, 338), new Color(0.045f, 0.05f, 0.06f, 0.90f));
        var hint = Label("Hint", bottom.transform, "这里将显示字幕、导航与准备进度。", 24, new Vector2(28, 105), new Vector2(-28, -24));
        hint.alignment = TextAnchor.UpperLeft;
        var action = Button("PrimaryAction", bottom.transform, "开始排练", Vector2.zero, Vector2.right, new Vector2(28, 24), new Vector2(-28, 82), true);
        var note = Label("DevelopmentNote", root.transform, "程序 A · 公共底座 / 物件等待接入", 16, new Vector2(48, 16), new Vector2(-48, -1020));
        var noteRect = note.GetComponent<RectTransform>(); noteRect.anchorMax = Vector2.right; noteRect.offsetMin = new Vector2(48, 16); noteRect.offsetMax = new Vector2(-48, 46);
        var nav = Panel("ObjectNavigation", root.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-310, 64), new Vector2(-48, 460), new Color(0.045f, 0.05f, 0.06f, 0.8f));
        var navButtons = new Button[5];
        for (int i = 0; i < 5; i++)
        {
            float y = -20 - i * 72;
            navButtons[i] = Button("Navigate_" + ((SceneId)(i + 2)), nav.transform, SceneCatalog.Label((SceneId)(i + 2)), Vector2.up, Vector2.one, new Vector2(16, y - 58), new Vector2(-16, y), false);
            navButtons[i].gameObject.SetActive(false);
        }
        var lights = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var light = Panel("ProgressLight_" + (i + 1), root.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-48 + i * 36, -70), new Vector2(-28 + i * 36, -50), Gold);
            lights[i] = light.GetComponent<Image>(); light.SetActive(false);
        }
        var localUi = new GameObject("LocalUI_ProgramB_Mount", typeof(RectTransform)); localUi.transform.SetParent(root.transform, false);
        Stretch(localUi.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var shade = Panel("StageLightShade", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
        var shadeGroup = shade.AddComponent<CanvasGroup>(); shadeGroup.alpha = 0; shadeGroup.blocksRaycasts = false; shadeGroup.interactable = false;
        shade.GetComponent<Image>().raycastTarget = false;
        var dialoguePanel = Panel("DialoguePanel", root.transform, new Vector2(0.12f, 0), new Vector2(0.88f, 0), new Vector2(0, 100), new Vector2(0, 360), new Color(0.04f, 0.045f, 0.055f, 0.96f));
        var speaker = Label("Speaker", dialoguePanel.transform, "内心", 20, new Vector2(32, 200), new Vector2(-32, -20)); speaker.color = Gold;
        var line = Label("Line", dialoguePanel.transform, "为什么……", 30, new Vector2(32, 80), new Vector2(-32, -68));
        var next = Button("NextLine", dialoguePanel.transform, "继续  →", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-220, 22), new Vector2(-32, 70), false);
        var presenter = root.AddComponent<DialoguePresenter>();
        Set(presenter, "panel", dialoguePanel); Set(presenter, "lineText", line); Set(presenter, "speakerText", speaker); Set(presenter, "nextButton", next);
        dialoguePanel.SetActive(false);
        var fade = Panel("TransitionOverlay", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
        var fadeGroup = fade.AddComponent<CanvasGroup>(); fadeGroup.alpha = 0; fadeGroup.blocksRaycasts = false;
        fade.AddComponent<TransitionOverlay>();
        fade.GetComponent<Image>().raycastTarget = true;
        Set(hud, "actionCard", bottom);
        Set(hud, "heading", title); Set(hud, "status", status); Set(hud, "hint", hint); Set(hud, "developmentNote", note);
        Set(hud, "primary", action); Set(hud, "primaryLabel", action.GetComponentInChildren<Text>()); Set(hud, "menu", menu);
        Set(hud, "navigationRoot", nav); nav.SetActive(false);
        Set(hud, "dialogue", presenter); Set(hud, "stageShade", shadeGroup);
        SetArray(hud, "navigation", navButtons); SetArray(hud, "progressLights", lights);
        return root;
    }
    private static GameObject Panel(string name, Transform parent, Vector2 min, Vector2 max, Vector2 lower, Vector2 upper, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>(), min, max, lower, upper);
        go.GetComponent<Image>().color = color; go.GetComponent<Image>().raycastTarget = false;
        return go;
    }
    private static Text Label(string name, Transform parent, string value, int size, Vector2 lower, Vector2 upper)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)); go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, lower, upper);
        var t = go.GetComponent<Text>(); t.font = font; t.text = value; t.fontSize = size; t.color = Paper;
        t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap;
        return t;
    }
    private static Button Button(string name, Transform parent, string label, Vector2 min, Vector2 max, Vector2 lower, Vector2 upper, bool main)
    {
        var go = Panel(name, parent, min, max, lower, upper, main ? Gold : new Color(0.2f, 0.21f, 0.22f));
        var button = go.AddComponent<Button>(); button.targetGraphic = go.GetComponent<Image>(); go.GetComponent<Image>().raycastTarget = true;
        var colors = button.colors; colors.highlightedColor = new Color(1, 0.94f, 0.8f); colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f); button.colors = colors;
        var text = Label("Label", go.transform, label, 23, new Vector2(12, 0), new Vector2(-12, 0));
        text.alignment = TextAnchor.MiddleCenter; text.color = main ? new Color(0.09f, 0.09f, 0.09f) : Paper;
        return button;
    }
    private static void Stretch(RectTransform t, Vector2 min, Vector2 max, Vector2 lower, Vector2 upper)
    { t.anchorMin = min; t.anchorMax = max; t.offsetMin = lower; t.offsetMax = upper; }
    private static void Set(UnityEngine.Object obj, string key, UnityEngine.Object value)
    { var so = new SerializedObject(obj); so.FindProperty(key).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    private static void SetArray(UnityEngine.Object obj, string key, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(obj); var p = so.FindProperty(key); p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}


