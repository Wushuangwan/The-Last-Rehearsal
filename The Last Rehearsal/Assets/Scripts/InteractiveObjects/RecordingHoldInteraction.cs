using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class RecordingHoldInteraction : InteractiveObjectBehaviour
{
    [SerializeField] private GameObject recordButton;
    [SerializeField] private GameObject waveformPanel;
    [SerializeField] private GameObject continueHoldArea;
    [SerializeField] private Image holdProgress;
    [SerializeField] private TMP_Text holdLabel;
    [SerializeField] private TMP_Text recordingThought;
    [SerializeField] private UnityEvent onNewActionCompleted;
    protected override ObjectId Id => ObjectId.Microphone;
    private const float FinishTime = 4f;
    private float elapsed;
    private bool holding;
    private CanvasGroup holdInput;
    private void Awake()
    {
        if (holdLabel != null)
        {
            holdLabel.color = new Color(0.98f, 0.91f, 0.81f);
            holdLabel.fontSize = 22f;
            holdLabel.raycastTarget = false;
            var labelRect = holdLabel.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(37, 0);
            labelRect.offsetMax = new Vector2(-8, 0);
        }
        if (holdProgress != null) holdProgress.raycastTarget = false;
        if (continueHoldArea != null)
        {
            holdInput = continueHoldArea.GetComponent<CanvasGroup>();
            if (holdInput == null) holdInput = continueHoldArea.AddComponent<CanvasGroup>();
        }
    }
    protected override void RestoreState()
    {
        elapsed = LoopState.MicContinueAction ? FinishTime : Mathf.Clamp01(Read("hold.progress")) * FinishTime;
        holding = false; RefreshFeedback(); RefreshAvailability();
    }
    protected override void RefreshAvailability()
    {
        if (continueHoldArea != null) continueHoldArea.SetActive(SecondLoop);
        if (holdInput != null)
        {
            holdInput.interactable = CanUse && SecondLoop && !LoopState.MicContinueAction;
            holdInput.blocksRaycasts = holdInput.interactable;
        }
        // 协作者原版：二周目隐藏录音按钮，在原位置显示长按续接区。
        if (recordButton != null) recordButton.SetActive(!SecondLoop);
        if (waveformPanel != null) waveformPanel.SetActive(!SecondLoop);
    }
    public void EnterSecondLoop() { RestoreState(); }
    public void BeginHold()
    {
        if (!CanUse || !SecondLoop || LoopState.MicContinueAction) return;
        holding = true; RefreshFeedback();
    }
    public void ReleaseHold()
    {
        holding = false; RefreshFeedback();
    }
    private void Update()
    {
        if (!holding) return;
        if (!CanUse || !SecondLoop) { ReleaseHold(); return; }
        elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, FinishTime);
        Save("hold.progress", elapsed / FinishTime);
        RefreshFeedback();
        if (elapsed < FinishTime) return;
        holding = false;
        if (CompleteNew()) onNewActionCompleted?.Invoke();
        RefreshFeedback();
    }
    private void RefreshFeedback()
    {
        if (holdProgress != null) holdProgress.fillAmount = Mathf.Clamp01(elapsed / FinishTime);
        if (holdLabel != null) holdLabel.text = LoopState.MicContinueAction ? "已完成" : holding ? "继续按住" : elapsed > 0 ? "按住续接" : "按住继续";
        if (!SecondLoop || recordingThought == null) return;
        recordingThought.text = elapsed <= 0 && !holding ? "" : elapsed < 2f ? "我刚才……" : elapsed < FinishTime
            ? "我刚才……忘词了。" : "我刚才……忘词了。\n但我还可以继续说下去。";
    }
    protected override void CancelInput() { ReleaseHold(); }
    // 旧场景已绑定此事件；正式完成路径也会直接上报，公共接口保证幂等。
    public void ReportMicrophoneNewAction()
    {
        if (CanUse && elapsed >= FinishTime) LoopState.TryCompleteNewAction(Id);
    }
}
