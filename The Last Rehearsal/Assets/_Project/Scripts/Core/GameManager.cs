using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-200)]
public sealed partial class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    [SerializeField] private FlowSettings settings;
    public FlowSettings Settings => settings;
    public bool IsBusy { get; private set; }
    public bool IsScenePreview { get; private set; }
    public SceneId PreviewScene { get; private set; } = SceneId.StageWide;
    public event Action InputCancelled;
    public event Action<SceneId, GamePhase> SceneReady;
    public event Action<string> DialogueFinished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; }
    public static GameManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = FindObjectOfType<GameManager>();
        return existing != null ? existing : new GameObject("GM_GameManager").AddComponent<GameManager>();
    }
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (settings == null) settings = Resources.Load<FlowSettings>("CFG_Flow");
        if (settings == null) settings = ScriptableObject.CreateInstance<FlowSettings>();
        DontDestroyOnLoad(gameObject);
        if (GetComponent<AudioManager>() == null) gameObject.AddComponent<AudioManager>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 从中间场景直接点 Play：回到正式入口，不凭空伪造准备进度/跳到二周目。
        if (!IsBusy && !IsScenePreview && SceneCatalog.TryFromName(scene.name, out var id) && id != LoopState.CurrentScene)
        {
            Debug.LogWarning("从中间场景启动，返回 01 菜单；请从正式入口验收流程。");
            ReturnToMenu();
        }
    }
    private IEnumerator Start()
    {
        GetComponent<AudioManager>().PlayMusic(settings.backgroundMusic, 0.32f);
        yield return null;
        if (!IsBusy && !IsScenePreview && SceneManager.GetActiveScene().name != SceneCatalog.Name(LoopState.CurrentScene)) ReturnToMenu();
    }
    public bool CanNavigate(SceneId target) => !IsBusy && !IsScenePreview && LoopState.Data.CanNavigate(target, settings.RequiredActions(LoopState.CurrentScene));
    public bool RequestNavigate(SceneId target)
    {
        if (!CanNavigate(target) || !CheckScene(target)) return false;
        return BeginTransition(target, () => LoopState.Data.TryNavigate(target, settings.RequiredActions(LoopState.CurrentScene)));
    }
    public bool RequestPhase(GamePhase next)
    {
        var target = RunState.SceneForPhase(next);
        bool skipInterlude = settings.skipFirstLoopInterlude;
        if (IsBusy || IsScenePreview || !LoopState.Data.CanAdvance(next, skipInterlude) || !CheckScene(target)) return false;
        return BeginTransition(target, () => LoopState.Data.TryAdvance(next, skipInterlude));
    }
    public void StartNewGame()
    {
        if (!IsBusy && !IsScenePreview && CheckScene(SceneId.StageWide)) BeginTransition(SceneId.StageWide, () => LoopState.Data.StartNewGame());
    }
    public void ReturnToMenu()
    {
        if (!IsBusy && CheckScene(SceneId.StageWide))
            BeginTransition(SceneId.StageWide, () => { IsScenePreview = false; LoopState.Data.Reset(); return true; });
    }
    // 独立开发预览：只换场景，不写入周目/操作次数/完成项，也不放宽正式路由。
    public bool StartScenePreview()
    {
        if (IsBusy || LoopState.InputLocked || !CheckScene(SceneId.StageWide)) return false;
        return BeginTransition(SceneId.StageWide, () =>
        {
            IsScenePreview = true; PreviewScene = SceneId.StageWide; return true;
        });
    }
    public bool RequestPreviewStep(int direction)
    {
        if (!IsScenePreview || IsBusy || (direction != -1 && direction != 1)) return false;
        var target = (SceneId)((int)PreviewScene + direction);
        if (!SceneCatalog.IsValid(target) || !CheckScene(target)) return false;
        return BeginTransition(target, () => { PreviewScene = target; return true; });
    }
    public void EnterBackstage() => RequestPhase(GamePhase.Preparation);
    public void EnterStage() => RequestNavigate(SceneId.StageClose);
    public void StartSecondLoop() => RequestPhase(GamePhase.SecondLoopPreparation);
    public void RestartPerformance() => RequestPhase(GamePhase.Performance);
    public void ContinuePerformance() => RequestPhase(GamePhase.PerformanceContinue);
    public void FinishGame() => RequestPhase(GamePhase.FinalText);
    public void NotifyDialogueFinished(string nodeId) => DialogueFinished?.Invoke(nodeId);
    public void SetDialogueInputLocked(bool locked)
    {
        if (IsBusy) return;
        if (locked) InputCancelled?.Invoke();
        LoopState.Data.SetInputLocked(locked);
    }
    private bool CheckScene(SceneId id)
    {
        if (SceneFlow.IsAvailable(id)) return true;
        Debug.LogError($"缺少构建场景：{SceneCatalog.Name(id)}，未更改运行状态。");
        return false;
    }
    private bool BeginTransition(SceneId target, Func<bool> apply)
    {
        if (IsBusy) return false;
        IsBusy = true;
        StartCoroutine(Transition(target, apply));
        return true;
    }
    private IEnumerator Transition(SceneId target, Func<bool> apply)
    {
        // 整个淡出/加载/淡入期间取消物件输入，阻止重复点击与延迟完成回调。
        InputCancelled?.Invoke();
        LoopState.Data.SetInputLocked(true);
        var overlay = FindObjectOfType<TransitionOverlay>();
        if (overlay != null) yield return overlay.Fade(1, settings.fadeSeconds);
        LoopState.Data.SetInputLocked(false);
        if (!apply())
        {
            if (overlay != null) yield return overlay.Fade(0, settings.fadeSeconds);
            IsBusy = false;
            yield break;
        }
        LoopState.Data.SetInputLocked(true);
        // 即使在同一内容场景切换阶段，也重载其公共表现，运行状态由持久层保留。
        var operation = SceneManager.LoadSceneAsync(SceneCatalog.Name(target));
        if (operation == null)
        {
            Debug.LogError("场景加载未启动，请检查 Build Settings。");
            LoopState.Data.SetInputLocked(false); IsBusy = false; yield break;
        }
        yield return operation;
        overlay = FindObjectOfType<TransitionOverlay>();
        if (overlay != null) { overlay.SetAlpha(1); yield return overlay.Fade(0, settings.fadeSeconds); }
        LoopState.Data.SetInputLocked(false);
        IsBusy = false;
        SceneReady?.Invoke(IsScenePreview ? PreviewScene : LoopState.CurrentScene, LoopState.Phase);
    }
}

