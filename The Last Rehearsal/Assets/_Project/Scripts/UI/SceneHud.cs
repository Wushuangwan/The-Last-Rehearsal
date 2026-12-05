using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>七场景共享 Canvas、准备区导航和一周目剧情入口。</summary>
public sealed partial class SceneHud : MonoBehaviour
{
    internal const string GameTitle = "Before the Final Act";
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
    private bool finalTextFinished;
    private FirstLoopNarrative narrative;
    private Button restartChoice;
    private Button continueChoice;
    private Coroutine endingSequence;
    private GamePhase? handledEndingPhase;
    private GameManager manager;
    private TMP_Text objectThought;
    private Text thoughtCaption;
    private static readonly Color Velvet = new Color(0.18f, 0.105f, 0.14f, 0.94f);
    private static readonly Color Paper = new Color(0.98f, 0.91f, 0.81f);
    private static readonly Color Gold = new Color(0.84f, 0.69f, 0.43f);
    private static readonly Color Dim = new Color(0.27f, 0.27f, 0.25f);

    private void OnEnable() { LoopState.StateChanged += Refresh; }
    private IEnumerator Start()
    {
        manager = GameManager.EnsureInstance();
        manager.SceneReady += OnSceneReady;
        StyleStageInterface();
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
        else HandleEndingPhase();
    }
    private void StyleStageInterface()
    {
        foreach (var panel in new[] { actionCard, navigationRoot, transform.Find("DialoguePanel")?.gameObject })
            if (panel != null && panel.TryGetComponent<Image>(out var image)) image.color = Velvet;
        developmentNote.gameObject.SetActive(false);
        foreach (var label in FindObjectsOfType<TMP_Text>(true))
        {
            if (label.gameObject.scene != gameObject.scene) continue;
            if (label.name != "MirrorTestText" && label.name != "ScriptThoughtText" &&
                label.name != "MetronomeThought" && label.name != "RecordingThought" &&
                label.name != "LightingThought") continue;
            objectThought = label;
            label.enabled = false;
        }
        foreach (var button in FindObjectsOfType<Button>(true))
        {
            if (button.gameObject.scene != gameObject.scene) continue;
            switch (button.name)
            {
                case "RecordButton":
                case "PauseCard":
                case "BreatheCard":
                case "ContinueCard":
                case "PageCorner":
                case "NextLine":
                    if (button.targetGraphic == null) break;
                    button.targetGraphic.color = Velvet;
                    foreach (var label in button.GetComponentsInChildren<Text>(true)) label.color = Paper;
                    foreach (var label in button.GetComponentsInChildren<TMP_Text>(true)) label.color = Paper;
                    break;
            }
        }
        if (objectThought == null) return;
        var card = new GameObject("ObjectThoughtCaption", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)card.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = new Vector2(0.025f, 1f);
        rect.anchorMax = new Vector2(0.33f, 1f);
        rect.offsetMin = new Vector2(0, -242);
        rect.offsetMax = new Vector2(0, -160);
        var backdrop = card.GetComponent<Image>();
        backdrop.color = Velvet;
        backdrop.raycastTarget = false;
        thoughtCaption = Instantiate(hint, rect, false);
        thoughtCaption.rectTransform.anchorMin = Vector2.zero;
        thoughtCaption.rectTransform.anchorMax = Vector2.one;
        thoughtCaption.rectTransform.offsetMin = new Vector2(18, 8);
        thoughtCaption.rectTransform.offsetMax = new Vector2(-18, -8);
        thoughtCaption.color = Paper;
        thoughtCaption.alignment = TextAnchor.MiddleLeft;
        thoughtCaption.resizeTextForBestFit = true;
        thoughtCaption.resizeTextMinSize = 16;
        thoughtCaption.resizeTextMaxSize = 24;
        thoughtCaption.raycastTarget = false;
        card.SetActive(false);
    }
    private void LateUpdate()
    {
        if (thoughtCaption == null || objectThought == null || manager == null) return;
        string line = objectThought.text;
        bool show = !manager.IsBusy && !manager.IsScenePreview && !dialogue.IsRunning
            && LoopState.Phase != GamePhase.EndingExplore && !string.IsNullOrWhiteSpace(line);
        if (show && thoughtCaption.text != line) thoughtCaption.text = line;
        var card = thoughtCaption.transform.parent.gameObject;
        if (card.activeSelf != show) card.SetActive(show);
    }
    private void OnDisable()
    {
        LoopState.StateChanged -= Refresh;
        if (manager != null) manager.SceneReady -= OnSceneReady;
        if (restartChoice != null) Destroy(restartChoice.gameObject);
        if (continueChoice != null) Destroy(continueChoice.gameObject);
    }
    private void OnSceneReady(SceneId scene, GamePhase phase)
    {
        Refresh();
        HandleEndingPhase();
    }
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
        bool hideActionCard = (phase == GamePhase.Prologue && prologueStarted)
            || phase == GamePhase.Performance
            || phase == GamePhase.PerformanceContinue
            || phase == GamePhase.CurtainCall
            || (phase == GamePhase.FinalText && !finalTextFinished);
        if (actionCard != null) actionCard.SetActive(!hideActionCard);
        heading.text = SceneCatalog.Label(LoopState.CurrentScene);
        status.text = phase == GamePhase.Menu ? "" : $"第 {LoopState.CurrentLoop} 周目    ·    {PhaseLabel(phase)}";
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
            stageShade.transform.SetAsFirstSibling();
            stageShade.alpha = 0.8f;
            heading.text = GameTitle;
            hint.text = "灯亮之前，先给自己一点时间。";
            primaryLabel.text = "开始排练";
        }
        else if (phase == GamePhase.Prologue)
        {
            hint.text = "舞台很安静。按下开关，让灯亮起来。";
            primaryLabel.text = "打开舞台灯";
            primary.gameObject.SetActive(!prologueStarted);
            if (!prologueStarted)
            {
                stageShade.transform.SetAsFirstSibling();
                stageShade.alpha = 0.8f;
            }
            if (manager.Settings.usesPlaceholderDialogue) developmentNote.text = "开场六句为临时程序文案；最终台词后续在 CFG_Flow 中替换。";
        }
        else if (phase == GamePhase.Preparation)
        {
            int required = manager.Settings.RequiredActions(LoopState.CurrentScene);
            var objectId = (ObjectId)((int)LoopState.CurrentScene - 2);
            int count = LoopState.GetCurrentLoopOldActionCount(objectId);
            hint.text = required > 0 ? $"准备 · {SceneCatalog.Label(LoopState.CurrentScene)}\n完成操作 {count} / {required}。" : "可以操作物件，也可以前往下一处。";
            if (LoopState.CurrentScene == SceneId.Script) hint.text += "\n拖动橡皮擦过高亮可擦除。";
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
        else if (phase == GamePhase.EndingExplore)
        {
            hint.text = "谢幕以后，后台仍保留着这次排练留下的痕迹。\n你可以再看一遍，也可以走向出口。";
            primaryLabel.text = "完成排练，走向出口";
            primary.gameObject.SetActive(true);
        }
        else if (phase == GamePhase.FinalText)
        {
            heading.text = GameTitle;
            hint.text = "这一次，我没有回到原点。";
            primaryLabel.text = "返回菜单";
            primary.gameObject.SetActive(true);
        }
        else
        {
            hint.text = phase == GamePhase.PerformanceChoice ? "台词停住了。\n这一次，你想怎么做？" : "";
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
                return LoopState.MirrorCompleted ? "已切换到舞台视角，已计入上场进度。"
                    : "提示：按住镜面向左拖到尽头，松手切换视角。";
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
                    : "按住继续，累计4秒。松手后可从原进度接上。";
            case SceneId.Lighting:
                return LoopState.SpotlightWidened ? "光束已扩大，完成后保持当前范围。"
                    : "按住光束左侧或右侧边缘，向外拖动。";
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
            case GamePhase.EndingExplore: manager.FinishGame(); break;
            case GamePhase.FinalText: manager.ReturnToMenu(); break;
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

    private void HandleEndingPhase()
    {
        if (manager == null || manager.IsScenePreview || LoopState.CurrentLoop != 2) return;
        if (handledEndingPhase == LoopState.Phase) return;
        handledEndingPhase = LoopState.Phase;
        HidePerformanceChoices();
        if (endingSequence != null) StopCoroutine(endingSequence);
        endingSequence = null;
        switch (LoopState.Phase)
        {
            case GamePhase.Performance:
                endingSequence = StartCoroutine(PlayPerformanceOpening());
                break;
            case GamePhase.PerformanceChoice:
                ShowPerformanceChoices();
                break;
            case GamePhase.PerformanceContinue:
                endingSequence = StartCoroutine(PlayPerformanceContinue());
                break;
            case GamePhase.CurtainCall:
                endingSequence = StartCoroutine(PlayCurtainCall());
                break;
            case GamePhase.FinalText:
                dialogue.Show("final-text", "内心", new[]
                {
                    "我还是会忘记，也还是会停下来。",
                    "但停下来，并不等于一切都要重新开始。",
                    "灯灭以后，我知道自己可以继续走下去。"
                }, () =>
                {
                    dialogue.Clear();
                    finalTextFinished = true;
                    Refresh();
                });
                break;
        }
    }

    private IEnumerator PlayPerformanceOpening()
    {
        bool stopped = false;
        dialogue.Show("second-performance", "我", new[]
        {
            "灯又亮了。",
            "我站在同一个位置，说起同一段话。",
            "下一句应该是……",
            "……"
        }, () => stopped = true, true);
        while (!stopped) yield return null;
        manager.SetDialogueInputLocked(true);
        yield return new WaitForSecondsRealtime(2f);
        manager.SetDialogueInputLocked(false);
        manager.RequestPhase(GamePhase.PerformanceChoice);
    }

    private void ShowPerformanceChoices()
    {
        actionCard.SetActive(true);
        primary.gameObject.SetActive(false);
        if (restartChoice == null) restartChoice = CreateEndingChoice("RestartPerformance", "重新开始", manager.RestartPerformance, true);
        if (continueChoice == null) continueChoice = CreateEndingChoice("ContinuePerformance", "继续", manager.ContinuePerformance, false);
        restartChoice.gameObject.SetActive(true);
        continueChoice.gameObject.SetActive(true);
    }

    private Button CreateEndingChoice(string objectName, string label, UnityEngine.Events.UnityAction action, bool left)
    {
        var choice = Instantiate(primary, primary.transform.parent);
        choice.name = objectName;
        choice.onClick = new Button.ButtonClickedEvent();
        choice.onClick.AddListener(action);
        choice.GetComponentInChildren<Text>(true).text = label;
        var rect = choice.GetComponent<RectTransform>();
        rect.anchorMin = left ? Vector2.zero : new Vector2(0.5f, 0);
        rect.anchorMax = left ? new Vector2(0.5f, 0) : Vector2.right;
        rect.offsetMin = new Vector2(left ? 28 : 10, 24);
        rect.offsetMax = new Vector2(left ? -10 : -28, 82);
        return choice;
    }

    private void HidePerformanceChoices()
    {
        if (restartChoice != null) restartChoice.gameObject.SetActive(false);
        if (continueChoice != null) continueChoice.gameObject.SetActive(false);
    }

    private IEnumerator PlayPerformanceContinue()
    {
        bool finished = false;
        dialogue.Show("performance-continue", "我", new[]
        {
            "我刚才……忘词了。",
            "但我还可以继续说下去。",
            "不是因为这一次没有出错，",
            "而是因为出错以后，我仍然站在这里。"
        }, () => finished = true);
        while (!finished) yield return null;
        manager.RequestPhase(GamePhase.CurtainCall);
    }

    private IEnumerator PlayCurtainCall()
    {
        bool finished = false;
        dialogue.Show("curtain-call", "内心", new[]
        {
            "最后一句落下，舞台安静了一会儿。",
            "然后，我向观众席鞠躬。",
            "灯光慢慢暗下来。"
        }, () => finished = true);
        while (!finished) yield return null;
        manager.RequestPhase(GamePhase.EndingExplore);
    }
}




