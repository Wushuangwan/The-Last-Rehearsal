#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 临时二周目入口，仅编辑器 Play Mode 生效。删除本文件及 .meta 即可完整移除；
/// 三个原类上的 partial 可保留，不改变其行为。不要移入 Editor 文件夹。
/// </summary>
[DisallowMultipleComponent]
public sealed class TemporarySecondLoopEntry : MonoBehaviour
{
    private GameManager manager;
    private Button entry;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
        Attach(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }
    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        foreach (var hud in FindObjectsOfType<SceneHud>())
            if (hud.GetComponent<TemporarySecondLoopEntry>() == null)
                hud.gameObject.AddComponent<TemporarySecondLoopEntry>();
    }
    private void OnEnable()
    {
        manager = GameManager.EnsureInstance();
        if (entry == null) entry = GetComponent<SceneHud>().CreateTemporarySecondLoopEntry(StartSecondLoop);
        LoopState.StateChanged += Refresh;
        manager.SceneReady += OnSceneReady;
        Refresh();
    }
    private void OnDisable()
    {
        LoopState.StateChanged -= Refresh;
        if (manager != null) manager.SceneReady -= OnSceneReady;
        if (entry != null) entry.gameObject.SetActive(false);
    }
    private void OnSceneReady(SceneId scene, GamePhase phase) => Refresh();
    private void Refresh()
    {
        bool atMenu = manager != null && !manager.IsScenePreview && LoopState.Phase == GamePhase.Menu;
        entry.gameObject.SetActive(atMenu);
        entry.interactable = atMenu && !manager.IsBusy && !LoopState.InputLocked;
    }
    private void StartSecondLoop() => manager.StartTemporarySecondLoop();
}

public sealed partial class SceneHud
{
    internal Button CreateTemporarySecondLoopEntry(UnityAction onClick)
    {
        var entry = Instantiate(menu, menu.transform.parent);
        entry.name = "TemporarySecondLoopEntry";
        entry.onClick = new Button.ButtonClickedEvent();
        entry.onClick.AddListener(onClick);
        var label = entry.GetComponentInChildren<Text>(true);
        label.text = "临时测试二周目";
        label.color = Gold;
        var rect = entry.GetComponent<RectTransform>();
        rect.offsetMin = new Vector2(-720, -26);
        rect.offsetMax = new Vector2(-450, 26);
        return entry;
    }
}

public sealed partial class GameManager
{
    internal bool StartTemporarySecondLoop()
    {
        if (IsBusy || IsScenePreview || LoopState.InputLocked || LoopState.Phase != GamePhase.Menu
            || !CheckScene(SceneId.Mirror)) return false;
        // 仍使用正式转场：取消输入、淡出、加载、淡入、解除输入锁与 SceneReady。
        return BeginTransition(SceneId.Mirror, () => LoopState.Data.StartTemporarySecondLoop());
    }
}

public sealed partial class RunState
{
    internal bool StartTemporarySecondLoop()
    {
        if (InputLocked || Phase != GamePhase.Menu) return false;
        // 全新测试状态：不伪造一周目痕迹，不预先完成新操作或解锁上场。
        Reset();
        CurrentLoop = 2;
        CurrentScene = SceneId.Mirror;
        Phase = GamePhase.SecondLoopPreparation;
        StateChanged?.Invoke();
        return true;
    }
}
#endif
