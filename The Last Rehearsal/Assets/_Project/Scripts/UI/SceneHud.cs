using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>七场景共享 Canvas 表现。这里只实现 A0 和开场，不伪装 B 的真实交互已完成。</summary>
public sealed class SceneHud : MonoBehaviour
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
    private Button previewEntry;
    private Button previewPrevious;
    private bool prologueStarted;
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
            previewEntry.gameObject.SetActive(!manager.IsScenePreview);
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
        menu.gameObject.SetActive(phase != GamePhase.Menu);
        menu.interactable = !manager.IsBusy && !LoopState.InputLocked;
        primary.gameObject.SetActive(true);
        primary.interactable = !manager.IsBusy && !LoopState.InputLocked;
        developmentNote.text = "程序 A · 公共底座 / 开场原型   |   物件交互待程序 B 接入";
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
            hint.text = required > 0 ? $"准备 · {SceneCatalog.Label(LoopState.CurrentScene)}\n已报告操作 {count} / {required}。等待真实交互完成。" : "本页旧操作入口待 B 挂接。当前不额外设定强制次数，可前往下一页。";
            primaryLabel.text = LoopState.CurrentScene == SceneId.Lighting ? "走向舞台" : "前往下一处";
            primary.interactable = manager.CanNavigate((SceneId)((int)LoopState.CurrentScene + 1));
        }
        else if (phase == GamePhase.SecondLoopPreparation)
        {
            hint.text = $"不必按原来的顺序。\n关键行动 {LoopState.NewActionCount} / 4 · 镜子不计门槛";
            primaryLabel.text = "走向舞台";
            primary.interactable = manager.CanNavigate(SceneId.StageClose);
        }
        else
        {
            hint.text = "此阶段的合法路由已建立；具体剧情演出在 A2 / A3 接续实现。";
            primary.gameObject.SetActive(false);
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




