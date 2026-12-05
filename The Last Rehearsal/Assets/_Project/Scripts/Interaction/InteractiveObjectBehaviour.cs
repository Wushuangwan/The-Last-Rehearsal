using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>物件的正式生命周期：阶段权限、离页取消和表现恢复共用一个入口。</summary>
public abstract class InteractiveObjectBehaviour : MonoBehaviour
{
    protected abstract ObjectId Id { get; }
    protected bool SecondLoop => LoopState.CurrentLoop == 2;
    protected bool ReadOnly => LoopState.Phase == GamePhase.EndingExplore;
    protected bool CanUse => isActiveAndEnabled && LoopState.CanUse(Id);
    protected bool CanReplay => isActiveAndEnabled && LoopState.Phase == GamePhase.Replay
        && LoopState.CurrentScene == SceneId.Recording && Manager != null
        && !Manager.IsBusy && !Manager.IsScenePreview && !LoopState.InputLocked;
    protected GameManager Manager { get; private set; }
    // 普通字幕／高亮条不挡世界物件，按钮、拖拽卡片等实际 UI 控件才拦截。
    protected bool PointerOverControl
    {
        get
        {
            if (EventSystem.current == null) return false;
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Input.mousePosition }, hits);
            foreach (var hit in hits)
                if (hit.gameObject.GetComponentInParent<Selectable>() != null
                    || hit.gameObject.GetComponentInParent<ScriptWordCard>() != null
                    || hit.gameObject.GetComponentInParent<EventTrigger>() != null) return true;
            return false;
        }
    }
    private bool started;

    protected virtual void OnEnable()
    {
        Manager = GameManager.EnsureInstance();
        Manager.InputCancelled += CancelInput;
        Manager.SceneReady += SceneReady;
        LoopState.StateChanged += RefreshAvailability;
        if (started) { RestoreState(); RefreshAvailability(); }
    }
    protected virtual void Start()
    {
        started = true;
        RestoreState();
        RefreshAvailability();
    }
    private void SceneReady(SceneId scene, GamePhase phase)
    {
        if (!started) return;
        RestoreState();
        RefreshAvailability();
    }
    protected virtual void OnDisable()
    {
        CancelInput();
        if (Manager != null)
        {
            Manager.InputCancelled -= CancelInput;
            Manager.SceneReady -= SceneReady;
        }
        LoopState.StateChanged -= RefreshAvailability;
    }
    protected float Read(string key, float fallback = 0f) => LoopState.ReadNumber(Id, key, fallback);
    protected bool Save(string key, float value) => LoopState.TryWriteNumber(Id, key, value);
    protected bool ReportOld() => CanUse && LoopState.RegisterOldAction(Id);
    protected bool CompleteNew() => CanUse && LoopState.TryCompleteNewAction(Id);
    protected virtual void RestoreState() { }
    protected virtual void RefreshAvailability() { }
    protected virtual void CancelInput() { }
}
