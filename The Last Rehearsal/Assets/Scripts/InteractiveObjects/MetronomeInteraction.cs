using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class MetronomeInteraction : InteractiveObjectBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private TMP_Text bpmText;
    [SerializeField] private TMP_Text thoughtText;
    [SerializeField] private GameObject stopButton;
    [SerializeField] private GameObject holdArea;
    [SerializeField] private AudioSource tickAudio;
    [SerializeField] private UnityEvent onOldActionCompleted;
    [SerializeField] private UnityEvent onNewActionCompleted;
    protected override ObjectId Id => ObjectId.Metronome;
    private static readonly string[] Lines = { "刚才是不是太快了？", "还是慢一点比较好。", "再调一下。" };
    private Slider slider;
    private int appliedBpm = 80;
    private float nextTick;
    private float holdSeconds;
    private bool adjusting;
    private bool stopped;
    private bool playing;
    private int adjustmentCount;
    private bool holding;
    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 60; slider.maxValue = 160; slider.wholeNumbers = true;
    }
    protected override void RestoreState()
    {
        appliedBpm = Mathf.Clamp(Mathf.RoundToInt(Read("metronome.bpm", 80)), 60, 160);
        stopped = SecondLoop && Read("metronome.stopped") > 0;
        if (LoopState.MetronomeStopped) stopped = true;
        playing = !stopped && (!SecondLoop || Read("metronome.secondLoopPlaying") > 0);
        adjustmentCount = Mathf.RoundToInt(Read("metronome.secondLoopAdjustments"));
        slider.SetValueWithoutNotify(appliedBpm); PreviewBpm(appliedBpm);
        nextTick = Time.unscaledTime;
        int count = SecondLoop ? adjustmentCount : LoopState.GetOldActionCount(Id);
        if (thoughtText != null) thoughtText.text = LoopState.MetronomeStopped ? "我可以慢一点，也可以继续。"
            : stopped ? "滴答声停下来了。" : count > 0 ? Lines[Mathf.Min(count - 1, 2)] : "";
        RefreshAvailability();
    }
    // 保留原 Inspector 可调用签名，模式取自正式状态，忽略外部测试开关。
    public void SetSecondLoop(bool active) { RestoreState(); }
    protected override void RefreshAvailability()
    {
        if (slider == null) return;
        slider.interactable = CanUse && !stopped;
        if (stopButton != null) stopButton.SetActive(SecondLoop && !ReadOnly && !stopped);
        if (holdArea != null) holdArea.SetActive(SecondLoop && !ReadOnly && stopped && !LoopState.MetronomeStopped);
        if (!CanUse && tickAudio != null) tickAudio.Stop();
    }
    public void PreviewBpm(float value)
    {
        if (bpmText != null) bpmText.text = $"{Mathf.RoundToInt(value)} BPM";
    }
    public void OnPointerDown(PointerEventData eventData)
    {
        adjusting = CanUse && slider.interactable && eventData.button == PointerEventData.InputButton.Left;
    }
    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !adjusting) return;
        adjusting = false;
        if (!CanUse || stopped) return;
        int bpm = Mathf.RoundToInt(slider.value);
        if (bpm == appliedBpm || (!SecondLoop && !ReportOld())) return;
        appliedBpm = bpm; Save("metronome.bpm", bpm); nextTick = Time.unscaledTime;
        playing = true;
        if (SecondLoop)
        {
            adjustmentCount++;
            Save("metronome.secondLoopPlaying", 1);
            Save("metronome.secondLoopAdjustments", adjustmentCount);
        }
        int count = SecondLoop ? adjustmentCount : LoopState.GetCurrentLoopOldActionCount(Id);
        if (thoughtText != null && count <= Lines.Length) thoughtText.text = Lines[Mathf.Max(0, count - 1)];
        if (!SecondLoop) onOldActionCompleted?.Invoke();
    }
    public void StopMetronome()
    {
        if (!CanUse || !SecondLoop || stopped) return;
        stopped = true; playing = false; Save("metronome.stopped", 1);
        Save("metronome.secondLoopPlaying", 0);
        if (tickAudio != null) tickAudio.Stop();
        if (thoughtText != null) thoughtText.text = "滴答声停下来了。";
        RefreshAvailability();
    }
    public void BeginHold()
    {
        if (!CanUse || !SecondLoop || !stopped || LoopState.MetronomeStopped) return;
        holding = true; holdSeconds = 0;
        if (thoughtText != null) thoughtText.text = "原来安静的时候，我还能听见自己的呼吸。";
    }
    public void CancelHold() { holding = false; holdSeconds = 0; }
    private void Update()
    {
        if (!CanUse) { if (holding) CancelHold(); return; }
        if (playing && !stopped && tickAudio != null && tickAudio.clip != null && Time.unscaledTime >= nextTick)
        {
            tickAudio.PlayOneShot(tickAudio.clip); nextTick = Time.unscaledTime + 60f / appliedBpm;
        }
        if (!holding) return;
        holdSeconds += Time.unscaledDeltaTime;
        if (holdSeconds < 2f) return;
        CancelHold();
        if (!CompleteNew()) return;
        if (thoughtText != null) thoughtText.text = "我可以慢一点，也可以继续。";
        RefreshAvailability(); onNewActionCompleted?.Invoke();
    }
    protected override void CancelInput()
    {
        adjusting = false; CancelHold();
        if (slider != null) slider.SetValueWithoutNotify(appliedBpm);
        if (tickAudio != null) tickAudio.Stop();
    }
}
