using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>七场景共享 Canvas、准备区导航和一周目剧情入口。</summary>
public sealed partial class SceneHud : MonoBehaviour
{
    [SerializeField] private Text heading;
    [SerializeField] private Text status;
    [SerializeField] private Text hint;
    [SerializeField] private GameObject actionCard;
    [SerializeField] private Text developmentNote;
    [SerializeField] private Button primary;
    [SerializeField] private Text primaryLabel;
    [SerializeField] private Button menu;
    [SerializeField] private Button[] navigation;
    [SerializeField] private GameObject navigationRoot;
    [SerializeField] private Image[] progressLights;
    [SerializeField] private DialoguePresenter dialogue;
    [SerializeField] private CanvasGroup stageShade;
    private Canvas navigationCanvas;
    private Button previewEntry;
    private Button previewPrevious;
    private bool prologueStarted;
    private FirstLoopNarrative narrative;
    private GameManager manager;
    private static readonly Color Gold = new Color(0.84f, 0.69f, 0.43f);
    private static readonly Color Dim = new Color(0.27f, 0.27f, 0.25f);

    private void OnEnable() { LoopState.StateChanged += Refresh; }
    private IEnumerator Start()
    {
        manager = GameManager.EnsureInstance();
        manager.SceneReady += OnSceneReady;
        CreatePreviewControls();
        primary.onClick.AddListener(OnPrimary);
        menu.onClick.AddListener(manager.ReturnToMenu);
        for (int i = 0; i < navigation.Length; i++)
        {
            var target = (SceneId)(i + 2);
            navigation[i].onClick.AddListener(() => manager.RequestNavigate(target));
        }
        while (manager.IsBusy) yield return null;
        Refresh();
        if (!manager.IsScenePreview && (LoopState.Phase == GamePhase.KeywordFailure
            || LoopState.Phase == GamePhase.Replay || LoopState.Phase == GamePhase.LoopEnd))
        {
            narrative = gameObject.AddComponent<FirstLoopNarrative>();
            narrative.Initialize(manager, dialogue, hint, primary, stageShade);
        }
    }
    private void OnDisable()
    {
        LoopState.StateChanged -= Refresh;
        if (manager != null) manager.SceneReady -= OnSceneReady;
    }
    private void OnSceneReady(SceneId scene, GamePhase phase) => Refresh();
    private void Refresh()
    {
        if (manager == null) manager = GameManager.Instance;
        if (manager == null) return;
        if (previewEntry != null)
        {
            previewEntry.gameObject.SetActive(!manager.IsScenePreview && (LoopState.Phase == GamePhase.Menu || LoopState.Phase == GamePhase.Preparation || LoopState.Phase == GamePhase.SecondLoopPreparation));
            previewEntry.interactable = !manager.IsBusy && !LoopState.InputLocked;
        }
        if (previewPrevious != null) previewPrevious.gameObject.SetActive(manager.IsScenePreview);
        if (manager.IsScenePreview) { RefreshPreview(); return; }
        var phase = LoopState.Phase;
        if (actionCard != null) actionCard.SetActive(!(phase == GamePhase.Prologue && prologueStarted));
        heading.text = SceneCatalog.Label(LoopState.CurrentScene);
        status.text = phase == GamePhase.Menu ? "最后一遍排练  /  THE LAST REHEARSAL" : $"第 {LoopState.CurrentLoop} 周目    ·    {PhaseLabel(phase)}";
        bool exploring = phase == GamePhase.SecondLoopPreparation || phase == GamePhase.EndingExplore;
        if (navigationRoot != null) navigationRoot.SetActive(exploring);
        if (exploring) RefreshNavigationLayer();
        for (int i = 0; i < navigation.Length; i++)
        {
            navigation[i].gameObject.SetActive(exploring);
            navigation[i].interactable = manager.CanNavigate((SceneId)(i + 2));
        }
        for (int i = 0; i < progressLights.Length; i++)
        {
            progressLights[i].gameObject.SetActive(LoopState.CurrentLoop == 2);
            progressLights[i].color = i < LoopState.ProgressLightCount ? Gold : Dim;
        }
        menu.gameObject.SetActive(phase != GamePhase.Menu && phase != GamePhase.KeywordFailure && phase != GamePhase.Replay && phase != GamePhase.LoopEnd);
        menu.interactable = !manager.IsBusy && !LoopState.InputLocked;
        primary.gameObject.SetActive(true);
        primary.interactable = !manager.IsBusy && !LoopState.InputLocked;
        developmentNote.text = "七场景联调 · 一周目剧情 / 二周目交互";
        if (phase == GamePhase.Menu)
        {
            heading.text = "最后一遍排练";
            hint.text = "灯亮之前，先给自己一点时间。";
            primaryLabel.text = "开始排练";
        }
        else if (phase == GamePhase.Prologue)
        {
            hint.text = "舞台很安静。按下开关，让灯亮起来。";
            primaryLabel.text = "打开舞台灯";
            primary.gameObject.SetActive(!prologueStarted);
            if (!prologueStarted) stageShade.alpha = 0.8f;
            if (manager.Settings.usesPlaceholderDialogue) developmentNote.text = "开场六句为临时程序文案；最终台词后续在 CFG_Flow 中替换。";
        }
        else if (phase == GamePhase.Preparation)
        {
            int required = manager.Settings.RequiredActions(LoopState.CurrentScene);
            var objectId = (ObjectId)((int)LoopState.CurrentScene - 2);
            int count = LoopState.GetCurrentLoopOldActionCount(objectId);
            hint.text = required > 0 ? $"准备 · {SceneCatalog.Label(LoopState.CurrentScene)}\n完成操作 {count} / {required}。" : "可以操作物件，也可以前往下一处。";
            primaryLabel.text = LoopState.CurrentScene == SceneId.Lighting ? "走向舞台" : "前往下一处";
            primary.interactable = manager.CanNavigate((SceneId)((int)LoopState.CurrentScene + 1));
        }
        else if (phase == GamePhase.SecondLoopPreparation)
        {
            hint.text = $"{SecondLoopHint()}\n关键行动 {LoopState.NewActionCount} / 5 · 任意完成3项可上场";
            primaryLabel.text = LoopState.CanEnterStage ? "走向舞台" : $"走向舞台（还需 {Mathf.Max(0, 3 - LoopState.NewActionCount)} 项）";
            primary.interactable = manager.CanNavigate(SceneId.StageClose);
        }
        else if (phase == GamePhase.KeywordFailure || phase == GamePhase.Replay || phase == GamePhase.LoopEnd)
        {
            if (narrative == null) hint.text = "舞台安静下来。";
            primary.gameObject.SetActive(false);
        }
        else
        {
            hint.text = phase == GamePhase.EndingExplore ? "物件与录音还保留着。现在可以离开。" : "二周目舞台演出与结尾将在下一阶段接续。";
            primary.gameObject.SetActive(false);
        }
    }
    // 录音页原版波形区域会覆盖右侧导航；仅提升导航层级，保留物件布局。
    private void RefreshNavigationLayer()
    {
        if (navigationRoot == null) return;
        var root = GetComponentInParent<Canvas>().rootCanvas;
        if (navigationCanvas == null)
        {
            navigationCanvas = navigationRoot.GetComponent<Canvas>();
            if (navigationCanvas == null) navigationCanvas = navigationRoot.AddComponent<Canvas>();
            if (navigationRoot.GetComponent<GraphicRaycaster>() == null)
                navigationRoot.AddComponent<GraphicRaycaster>();
        }
        int order = root.sortingOrder;
        foreach (var canvas in FindObjectsOfType<Canvas>())
            if (canvas != root && !canvas.transform.IsChildOf(root.transform)
                && canvas.sortingLayerID == root.sortingLayerID)
                order = Mathf.Max(order, canvas.sortingOrder);
        navigationCanvas.overrideSorting = true;
        navigationCanvas.sortingLayerID = root.sortingLayerID;
        navigationCanvas.sortingOrder = order + 1;
    }
    // 操作提示只说明协作者已有的动作，不新增剧情文案或完成方式。
    private static string SecondLoopHint()
    {
        switch (LoopState.CurrentScene)
        {
            case SceneId.Mirror:
                return LoopState.MirrorCompleted ? "镜面已移开，已计入上场进度。"
                    : "提示：按住镜面向左拖到尽头，再松手。";
            case SceneId.Script:
                return LoopState.ScriptNewAction ? "词条已放好。"
                    : LoopState.ReadNumber(ObjectId.Script, "script.margin") > 0
                    ? "提示：把任意词条拖到页边放置区。"
                    : "提示：点击页角“翻页”，再拖放任意词条。";
            case SceneId.Metronome:
                return LoopState.MetronomeStopped ? "已完成：节拍器停止后的长按。"
                    : LoopState.ReadNumber(ObjectId.Metronome, "metronome.stopped") > 0
                    ? "提示：连续按住长按区2秒，松手需重新开始。"
                    : "提示：先点击停止，再连续按住长按区2秒。";
            case SceneId.Recording:
                return LoopState.MicContinueAction ? "已完成：录音长按续接。"
                    : "提示：长按累计4秒，中间停顿也请按住；可松手续接。";
            case SceneId.Lighting:
                return LoopState.SpotlightWidened ? "光束已扩大，完成后保持当前范围。"
                    : "提示：向右拖动光束边缘手柄，扩大照亮范围。";
            default: return "可自由选择物件，完成任意三项关键行动。";
        }
    }
    // 复用源 Prefab 的按钮样式；只创建预览导航，不创建物件或完成报告。
    private void CreatePreviewControls()
    {
        previewEntry = Instantiate(menu, menu.transform.parent);
        previewEntry.name = "ScenePreviewEntry";
        previewEntry.onClick = new Button.ButtonClickedEvent();
        previewEntry.GetComponentInChildren<Text>(true).text = "预览七场景";
        var entryRect = previewEntry.GetComponent<RectTransform>();
        entryRect.offsetMin = new Vector2(-430, -26);
        entryRect.offsetMax = new Vector2(-225, 26);
        previewEntry.onClick.AddListener(() => manager.StartScenePreview());
        previewEntry.gameObject.SetActive(true);

        previewPrevious = Instantiate(primary, primary.transform.parent);
        previewPrevious.name = "ScenePreviewPrevious";
        previewPrevious.onClick = new Button.ButtonClickedEvent();
        previewPrevious.GetComponentInChildren<Text>(true).text = "← 上一场景";
        previewPrevious.onClick.AddListener(() => manager.RequestPreviewStep(-1));
        previewPrevious.gameObject.SetActive(false);
    }
    private void RefreshPreview()
    {
        int index = (int)manager.PreviewScene;
        heading.text = SceneCatalog.Label(manager.PreviewScene);
        status.text = $"七场景预览    ·    {index} / 7    ·    不含物件交互";
        hint.text = $"{SceneCatalog.Name(manager.PreviewScene)}\n无需完成交互，直接切换场景。";
        developmentNote.text = "开发预览 · 不报告操作/完成项，不代表双周目剧情已跑通";
        actionCard.SetActive(true);
        navigationRoot.SetActive(false);
        foreach (var light in progressLights) light.gameObject.SetActive(false);
        stageShade.alpha = 0;
        menu.gameObject.SetActive(true);
        menu.interactable = !manager.IsBusy;
        primary.gameObject.SetActive(true);
        primary.interactable = !manager.IsBusy;
        primaryLabel.text = index == 7 ? "预览完成 · 返回菜单" : "下一场景 →";
        var nextRect = primary.GetComponent<RectTransform>();
        nextRect.anchorMin = new Vector2(0.5f, 0); nextRect.anchorMax = Vector2.right;
        nextRect.offsetMin = new Vector2(10, 24); nextRect.offsetMax = new Vector2(-28, 82);
        var previousRect = previewPrevious.GetComponent<RectTransform>();
        previousRect.anchorMin = Vector2.zero; previousRect.anchorMax = new Vector2(0.5f, 0);
        previousRect.offsetMin = new Vector2(28, 24); previousRect.offsetMax = new Vector2(-10, 82);
        previewPrevious.interactable = !manager.IsBusy && index > 1;
    }
    private static string PhaseLabel(GamePhase phase)
    {
        switch (phase)
        {
            case GamePhase.Prologue: return "开场";
            case GamePhase.Preparation: return "准备";
            case GamePhase.SecondLoopPreparation: return "重新看见";
            case GamePhase.Replay: return "回放";
            case GamePhase.EndingExplore: return "谢幕后";
            default: return "舞台";
        }
    }
    private void OnPrimary()
    {
        if (manager.IsBusy || LoopState.InputLocked) return;
        if (manager.IsScenePreview)
        {
            if (manager.PreviewScene == SceneId.StageClose) manager.ReturnToMenu();
            else manager.RequestPreviewStep(1);
            return;
        }
        switch (LoopState.Phase)
        {
            case GamePhase.Menu: manager.StartNewGame(); break;
            case GamePhase.Prologue:
                StartCoroutine(Prologue()); break;
            case GamePhase.Preparation:
                manager.RequestNavigate((SceneId)((int)LoopState.CurrentScene + 1)); break;
            case GamePhase.SecondLoopPreparation: manager.EnterStage(); break;
        }
    }
    private IEnumerator Prologue()
    {
        prologueStarted = true;
        manager.SetDialogueInputLocked(true);
        for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
        { stageShade.alpha = Mathf.Lerp(0.8f, 0, t / 0.6f); yield return null; }
        stageShade.alpha = 0;
        manager.SetDialogueInputLocked(false);
        bool finished = false;
        dialogue.Show("prologue", "内心", manager.Settings.prologueLines, () => finished = true, true);
        while (!finished) yield return null;
        manager.SetDialogueInputLocked(true);
        yield return new WaitForSecondsRealtime(manager.Settings.prologueFreezeSeconds);
        manager.SetDialogueInputLocked(false);
        manager.RequestPhase(GamePhase.Preparation);
    }
}




