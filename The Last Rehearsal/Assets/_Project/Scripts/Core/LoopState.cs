using System;
using UnityEngine;

/// <summary>B 只经此门面读写状态；不另建全局周目。旧 API 保留签名，但不再绕过阶段校验。</summary>
public static class LoopState
{
    internal static RunState Data { get; private set; } = new RunState();
    public static int CurrentLoop => Data.CurrentLoop;
    public static GamePhase Phase => Data.Phase;
    public static SceneId CurrentScene => Data.CurrentScene;
    public static int ReplayCount => Data.ReplayCount;
    public static bool RegisterReplay() => !FlowBusy && Data.RegisterReplay();
    public static int OldActionCount => Data.OldActionCount;
    public static int NewActionCount => Data.NewActionCount;
    public static int ProgressLightCount => Data.ProgressLightCount;
    public static bool InputLocked => Data.InputLocked;
    private static bool FlowBusy => GameManager.Instance != null && (GameManager.Instance.IsBusy || GameManager.Instance.IsScenePreview);
    public static bool CanInteract => !FlowBusy && Data.CanInteract;
    public static bool CanEnterStage => GameManager.Instance != null && GameManager.Instance.CanNavigate(SceneId.StageClose);
    public static bool PerformanceContinue => Data.PerformanceContinue;
    public static bool MirrorCompleted => Data.IsCompleted(ObjectId.Mirror);
    public static bool ScriptNewAction => Data.IsCompleted(ObjectId.Script);
    public static bool MetronomeStopped => Data.IsCompleted(ObjectId.Metronome);
    public static bool MicContinueAction => Data.IsCompleted(ObjectId.Microphone);
    public static bool SpotlightWidened => Data.IsCompleted(ObjectId.Spotlight);
    public static event Action StateChanged { add { Data.StateChanged += value; } remove { Data.StateChanged -= value; } }
    public static event Action<ObjectId> OldActionRegistered { add { Data.OldActionRegistered += value; } remove { Data.OldActionRegistered -= value; } }
    public static event Action<ObjectId> NewActionCompleted { add { Data.NewActionCompleted += value; } remove { Data.NewActionCompleted -= value; } }
    public static int GetOldActionCount(ObjectId id) => Data.OldCount(id);
    public static int GetCurrentLoopOldActionCount(ObjectId id) => Data.CurrentLoopOldCount(id);
    public static bool IsNewActionComplete(ObjectId id) => Data.IsCompleted(id);
    public static bool CanUse(ObjectId id) => !FlowBusy && Data.CanUse(id);
    public static float ReadNumber(ObjectId id, string key, float fallback = 0f) => Data.ReadNumber(id, key, fallback);
    public static bool TryWriteNumber(ObjectId id, string key, float value) => !FlowBusy && Data.TryWriteNumber(id, key, value);
    public static bool RegisterOldAction(ObjectId id) => !FlowBusy && Data.RegisterOldAction(id);
    public static bool TryCompleteNewAction(ObjectId id) => !FlowBusy && Data.TryCompleteNewAction(id);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Data = new RunState(); }

    [Obsolete("仅兼容四场景原型；正式新游戏请用 GameManager.StartNewGame。")]
    public static void Reset() => Data.Reset();
    [Obsolete("请用 GameManager.StartSecondLoop，由流程层校验。")]
    public static void BeginSecondLoop() => GameManager.EnsureInstance().StartSecondLoop();
    [Obsolete("请明确传入 ObjectId。")]
    public static void RegisterOldAction()
    {
        if (SceneCatalog.IsObjectScene(CurrentScene)) RegisterOldAction((ObjectId)((int)CurrentScene - 2));
    }
    public static void CompleteScriptNewAction() => TryCompleteNewAction(ObjectId.Script);
    public static void CompleteMetronomeStopped() => TryCompleteNewAction(ObjectId.Metronome);
    public static void CompleteMicContinueAction() => TryCompleteNewAction(ObjectId.Microphone);
    public static void CompleteSpotlightWidened() => TryCompleteNewAction(ObjectId.Spotlight);
}


