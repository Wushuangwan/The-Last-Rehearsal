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

    private void Awake() { nextButton.onClick.AddListener(Next); }
    public void Show(string id, string speaker, string[] content, Action onFinished = null, bool stopAtLastLine = false)
    {
        Clear();
        nodeId = id; lines = content != null ? (string[])content.Clone() : Array.Empty<string>();
        finished = onFinished; finishOnLastLine = stopAtLastLine; index = 0;
        if (lines.Length == 0) { Finish(); return; }
        running = true;
        GameManager.EnsureInstance().SetDialogueInputLocked(true);
        panel.SetActive(true); speakerText.text = speaker;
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
