using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class DialoguePresenter : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Text lineText;
    [SerializeField] private Text speakerText;
    [SerializeField] private Button nextButton;
    private string nodeId;
    private string[] lines;
    private int index;
    private bool finishOnLastLine;
    private bool running;
    private Action finished;
    public bool IsRunning => running;

    private Canvas panelCanvas;
    private void Awake()
    {
        nextButton.onClick.AddListener(Next);
        // 物件场景使用独立 Canvas；字幕需独立排序并保留原生 UI 射线命中。
        panelCanvas = panel.GetComponent<Canvas>();
        if (panelCanvas == null) panelCanvas = panel.AddComponent<Canvas>();
        panelCanvas.overrideSorting = true;
        if (panel.GetComponent<GraphicRaycaster>() == null) panel.AddComponent<GraphicRaycaster>();
    }
    private void BringPanelToFront()
    {
        var root = GetComponentInParent<Canvas>().rootCanvas;
        panelCanvas.sortingLayerID = root.sortingLayerID;
        int order = root.sortingOrder;
        foreach (var canvas in FindObjectsOfType<Canvas>())
            if (canvas != panelCanvas && canvas.sortingLayerID == root.sortingLayerID)
                order = Mathf.Max(order, canvas.sortingOrder);
        panel.transform.SetAsLastSibling();
        // 嵌套 Canvas 首次激活会重新继承排序，因此在激活后明确覆盖。
        panelCanvas.overrideSorting = true;
        panelCanvas.sortingOrder = order + 1;
    }
    public void Show(string id, string speaker, string[] content, Action onFinished = null, bool stopAtLastLine = false)
    {
        Clear();
        nodeId = id; lines = content != null ? (string[])content.Clone() : Array.Empty<string>();
        finished = onFinished; finishOnLastLine = stopAtLastLine; index = 0;
        if (lines.Length == 0) { Finish(); return; }
        running = true;
        GameManager.EnsureInstance().SetDialogueInputLocked(true);
        panel.SetActive(true); BringPanelToFront(); speakerText.text = speaker;
        Draw();
    }
    public void Next()
    {
        if (!running || GameManager.EnsureInstance().IsBusy) return;
        if (index + 1 >= lines.Length) { Finish(); return; }
        index++;
        Draw();
    }
    private void Draw()
    {
        lineText.text = lines[index];
        nextButton.gameObject.SetActive(true);
        if (finishOnLastLine && index == lines.Length - 1) Finish();
    }
    private void Finish()
    {
        running = false;
        nextButton.gameObject.SetActive(false);
        GameManager.EnsureInstance().SetDialogueInputLocked(false);
        var callback = finished; finished = null;
        GameManager.EnsureInstance().NotifyDialogueFinished(nodeId);
        callback?.Invoke();
    }
    public void Clear()
    {
        if (running && GameManager.Instance != null) GameManager.Instance.SetDialogueInputLocked(false);
        running = false; finished = null; panel.SetActive(false);
    }
    private void OnDisable() { Clear(); }
}
