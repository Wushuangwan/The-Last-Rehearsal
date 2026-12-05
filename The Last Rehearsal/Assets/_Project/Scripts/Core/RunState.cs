using System;
using System.Collections.Generic;

/// <summary>纯运行状态；不依赖场景、MonoBehaviour 或存盘。所有写入在这里校验。</summary>
public sealed partial class RunState
{
    private readonly int[] oldCounts = new int[5];
    private readonly int[] loopCounts = new int[5];
    private readonly bool[] completed = new bool[5];
    private readonly Dictionary<string, float>[] memory = new Dictionary<string, float>[5];

    public int CurrentLoop { get; private set; } = 1;
    public SceneId CurrentScene { get; private set; } = SceneId.StageWide;
    public GamePhase Phase { get; private set; } = GamePhase.Menu;
    public bool InputLocked { get; private set; }
    public bool PerformanceContinue { get; private set; }
    public int ReplayCount { get; private set; }
    public int OldActionCount { get { int n = 0; foreach (var v in oldCounts) n += v; return n; } }
    public int NewActionCount { get { int n = 0; for (int i = 0; i < completed.Length; i++) if (completed[i]) n++; return n; } }
    public int ProgressLightCount => Math.Min(NewActionCount, 3);
    public bool CanEnterStage => !InputLocked && Phase == GamePhase.SecondLoopPreparation && NewActionCount >= 3;
    public bool CanInteract => !InputLocked && (Phase == GamePhase.Preparation || Phase == GamePhase.SecondLoopPreparation);
    public event Action StateChanged;
    public event Action<ObjectId> OldActionRegistered;
    public event Action<ObjectId> NewActionCompleted;

    public RunState() { for (int i = 0; i < 5; i++) memory[i] = new Dictionary<string, float>(StringComparer.Ordinal); }
    private static bool Valid(ObjectId id) => (int)id >= 0 && (int)id < 5;
    public int OldCount(ObjectId id) => Valid(id) ? oldCounts[(int)id] : 0;
    public int CurrentLoopOldCount(ObjectId id) => Valid(id) ? loopCounts[(int)id] : 0;
    public bool IsCompleted(ObjectId id) => Valid(id) && completed[(int)id];
    public bool CanUse(ObjectId id) => Valid(id) && CanInteract && CurrentScene == SceneCatalog.SceneFor(id);
    public float ReadNumber(ObjectId id, string key, float fallback = 0f)
    {
        return Valid(id) && key != null && memory[(int)id].TryGetValue(key, out var value) ? value : fallback;
    }
    public bool TryWriteNumber(ObjectId id, string key, float value)
    {
        if (!CanUse(id) || string.IsNullOrWhiteSpace(key) || float.IsNaN(value) || float.IsInfinity(value)) return false;
        if (memory[(int)id].TryGetValue(key, out var previous) && previous == value) return true;
        memory[(int)id][key] = value;
        StateChanged?.Invoke();
        return true;
    }
    public bool RegisterOldAction(ObjectId id)
    {
        if (!CanUse(id)) return false;
        oldCounts[(int)id]++;
        loopCounts[(int)id]++;
        OldActionRegistered?.Invoke(id);
        StateChanged?.Invoke();
        return true;
    }
    public bool TryCompleteNewAction(ObjectId id)
    {
        if (!CanUse(id) || Phase != GamePhase.SecondLoopPreparation || completed[(int)id]) return false;
        completed[(int)id] = true;
        NewActionCompleted?.Invoke(id);
        StateChanged?.Invoke();
        return true;
    }
    public bool RegisterReplay()
    {
        if (InputLocked || Phase != GamePhase.Replay || CurrentScene != SceneId.Recording) return false;
        ReplayCount++;
        StateChanged?.Invoke();
        return true;
    }
    public void SetInputLocked(bool locked)
    {
        if (InputLocked == locked) return;
        InputLocked = locked;
        StateChanged?.Invoke();
    }
    public void Reset()
    {
        Array.Clear(oldCounts, 0, 5); Array.Clear(loopCounts, 0, 5); Array.Clear(completed, 0, 5);
        foreach (var values in memory) values.Clear();
        CurrentLoop = 1; CurrentScene = SceneId.StageWide; Phase = GamePhase.Menu;
        InputLocked = false; PerformanceContinue = false; ReplayCount = 0;
        StateChanged?.Invoke();
    }
    public bool StartNewGame()
    {
        if (InputLocked) return false;
        Reset();
        Phase = GamePhase.Prologue;
        StateChanged?.Invoke();
        return true;
    }
    // 正式阶段边：不能以任意 SceneId/Phase 强制跳转；先预检资源，再调用。
    public bool CanAdvance(GamePhase next, bool skipFirstLoopInterlude = false)
    {
        if (InputLocked) return false;
        switch (Phase)
        {
            case GamePhase.Prologue: return next == GamePhase.Preparation;
            case GamePhase.KeywordFailure: return next == (skipFirstLoopInterlude
                ? GamePhase.SecondLoopPreparation : GamePhase.Replay);
            case GamePhase.Replay: return next == GamePhase.LoopEnd;
            case GamePhase.LoopEnd: return next == GamePhase.SecondLoopPreparation;
            case GamePhase.Performance: return next == GamePhase.PerformanceChoice;
            case GamePhase.PerformanceChoice: return next == GamePhase.Performance || next == GamePhase.PerformanceContinue;
            case GamePhase.PerformanceContinue: return next == GamePhase.CurtainCall;
            case GamePhase.CurtainCall: return next == GamePhase.EndingExplore;
            case GamePhase.EndingExplore: return next == GamePhase.FinalText;
            default: return false;
        }
    }
    public static SceneId SceneForPhase(GamePhase phase)
    {
        switch (phase)
        {
            case GamePhase.Preparation: case GamePhase.SecondLoopPreparation: case GamePhase.EndingExplore: return SceneId.Mirror;
            case GamePhase.Replay: return SceneId.Recording;
            case GamePhase.KeywordFailure: case GamePhase.LoopEnd: case GamePhase.Performance:
            case GamePhase.PerformanceChoice: case GamePhase.PerformanceContinue: return SceneId.StageClose;
            default: return SceneId.StageWide;
        }
    }
    public bool TryAdvance(GamePhase next, bool skipFirstLoopInterlude = false)
    {
        if (!CanAdvance(next, skipFirstLoopInterlude)) return false;
        if (next == GamePhase.SecondLoopPreparation)
        {
            CurrentLoop = 2;
            Array.Clear(loopCounts, 0, 5);
            Array.Clear(completed, 0, 5);
        }
        if (next == GamePhase.PerformanceContinue) PerformanceContinue = true;
        if (next == GamePhase.Performance) PerformanceContinue = false;
        Phase = next; CurrentScene = SceneForPhase(next);
        StateChanged?.Invoke();
        return true;
    }
    public bool CanNavigate(SceneId target, int requiredOldActions)
    {
        if (InputLocked || !SceneCatalog.IsValid(target) || target == CurrentScene) return false;
        if (Phase == GamePhase.SecondLoopPreparation)
            return SceneCatalog.IsObjectScene(target) || (target == SceneId.StageClose && NewActionCount >= 3);
        if (Phase == GamePhase.EndingExplore) return SceneCatalog.IsObjectScene(target);
        if (Phase != GamePhase.Preparation || !SceneCatalog.IsObjectScene(CurrentScene)) return false;
        return (int)target == (int)CurrentScene + 1 && CurrentLoopOldCount((ObjectId)((int)CurrentScene - 2)) >= Math.Max(0, requiredOldActions);
    }
    public bool TryNavigate(SceneId target, int requiredOldActions)
    {
        if (!CanNavigate(target, requiredOldActions)) return false;
        CurrentScene = target;
        if (target == SceneId.StageClose)
            Phase = CurrentLoop == 1 ? GamePhase.KeywordFailure : GamePhase.Performance;
        StateChanged?.Invoke();
        return true;
    }
}
