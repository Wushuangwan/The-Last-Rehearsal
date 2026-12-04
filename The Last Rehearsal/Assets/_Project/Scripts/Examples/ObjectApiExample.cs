using UnityEngine;

/// <summary>
/// 只作接口示例，不自动挂在正式场景，不含物件玩法或自动完成按钮。
/// B 在真实操作成功后调用这些入口；按压/拖拽必须处理取消与 OnDisable。
/// </summary>
public sealed class ObjectApiExample : MonoBehaviour
{
    [SerializeField] private ObjectId objectId;
    private bool pressing;
    private GameManager manager;
    private void OnEnable()
    {
        manager = GameManager.EnsureInstance();
        manager.InputCancelled += CancelInput;
        // 如需恢复中途表现：LoopState.ReadNumber(objectId, "hold.progress")。
    }
    private void OnDisable()
    {
        if (manager != null) manager.InputCancelled -= CancelInput;
        CancelInput();
    }
    public bool ReportOldActionSucceeded() => LoopState.RegisterOldAction(objectId);
    public bool ReportNewActionSucceeded() => LoopState.TryCompleteNewAction(objectId);
    public void BeginHold() { pressing = LoopState.CanUse(objectId); }
    public void SaveHoldProgress(float normalized)
    {
        if (pressing) LoopState.TryWriteNumber(objectId, "hold.progress", Mathf.Clamp01(normalized));
    }
    public void CancelInput() { pressing = false; }
}
