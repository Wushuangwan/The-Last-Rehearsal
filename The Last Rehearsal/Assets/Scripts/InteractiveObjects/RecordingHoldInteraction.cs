using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class RecordingHoldInteraction : MonoBehaviour
{
    [SerializeField] private GameObject recordButton;
    [SerializeField] private GameObject continueHoldArea;
    [SerializeField] private Image holdProgress;
    [SerializeField] private TMP_Text holdLabel;
    [SerializeField] private TMP_Text recordingThought;
    [SerializeField] private UnityEvent onNewActionCompleted;
    [SerializeField] private bool testSecondLoop;

    private const float PauseStart = 1f;
    private const float PauseEnd = 3f;
    private const float FinishTime = 4f;

    private float elapsed;
    private bool secondLoop;
    private bool holding;
    private bool completed;

    private void Start()
    {
        if (testSecondLoop)
        {
            EnterSecondLoop();
        }
    }

    public void EnterSecondLoop()
    {
        if (secondLoop)
        {
            return;
        }

        secondLoop = true;
        recordButton.SetActive(false);
        continueHoldArea.SetActive(true);
        holdProgress.fillAmount = 0f;
        holdLabel.text = "按住继续";
        recordingThought.text = "";
    }

    public void BeginHold()
    {
        if (!secondLoop || completed)
        {
            return;
        }

        holding = true;
        holdLabel.text = "继续按住";
        RefreshFeedback();
    }

    public void ReleaseHold()
    {
        if (!holding)
        {
            return;
        }

        holding = false;
        holdLabel.text = "按住续接";
    }

    private void Update()
    {
        if (!holding)
        {
            return;
        }

        elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, FinishTime);
        RefreshFeedback();

        if (elapsed >= FinishTime)
        {
            completed = true;
            holding = false;
            holdLabel.text = "已完成";
            onNewActionCompleted?.Invoke();
        }
    }

    private void RefreshFeedback()
    {
        // 进度在两秒停顿期间保持不动，仍需继续按住。
        float progressTime = Mathf.Min(elapsed, PauseStart)
            + Mathf.Max(0f, elapsed - PauseEnd);
        holdProgress.fillAmount = progressTime
            / (PauseStart + FinishTime - PauseEnd);

        if (elapsed < PauseEnd)
        {
            recordingThought.text = "我刚才……";
        }
        else if (elapsed < FinishTime)
        {
            recordingThought.text = "我刚才……忘词了。";
        }
        else
        {
            recordingThought.text = "我刚才……忘词了。\n但我还可以继续说下去。";
        }
    }

    private void OnDisable()
    {
        ReleaseHold();
    }
    public void ReportMicrophoneNewAction()
    {
        bool accepted = LoopState.TryCompleteNewAction(ObjectId.Microphone);
        Debug.Log($"麦克风完成上报：{accepted}，周目：{LoopState.CurrentLoop}，阶段：{LoopState.Phase}", this);
    }
}