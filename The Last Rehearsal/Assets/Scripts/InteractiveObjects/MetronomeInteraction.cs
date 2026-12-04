using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class MetronomeInteraction : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private TMP_Text bpmText;
    [SerializeField] private TMP_Text thoughtText;
    [SerializeField] private GameObject stopButton;
    [SerializeField] private GameObject holdArea;
    [SerializeField] private AudioSource tickAudio;
    [SerializeField] private UnityEvent onOldActionCompleted;
    [SerializeField] private UnityEvent onNewActionCompleted;

    [Header("正式场景的一周目保持关闭，勾选可单独测试二周目")]
    [SerializeField] private bool testSecondLoop;

    private static readonly string[] AdjustmentLines =
    {
        "刚才是不是太快了？",
        "还是慢一点比较好。",
        "再调一下。"
    };

    private Slider slider;
    private int appliedBpm = 80;
    private int adjustmentCount;
    private float nextTick;
    private float holdSeconds;
    private bool adjusting;
    private bool secondLoop;
    private bool playing;
    private bool stopped;
    private bool holding;
    private bool completed;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 60;
        slider.maxValue = 160;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(appliedBpm);
        PreviewBpm(appliedBpm);

        SetSecondLoop(testSecondLoop);
    }

    public void SetSecondLoop(bool active)
    {
        secondLoop = active;
        adjusting = false;
        stopped = false;
        holding = false;
        completed = false;
        holdSeconds = 0f;
        playing = !active;
        nextTick = Time.time;

        slider.interactable = true;

        if (tickAudio != null)
            tickAudio.Stop();

        if (stopButton != null)
            stopButton.SetActive(active);

        if (holdArea != null)
            holdArea.SetActive(false);
    }

    public void PreviewBpm(float value)
    {
        if (bpmText != null)
            bpmText.text = $"{Mathf.RoundToInt(value)} BPM";
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        adjusting = eventData.button == PointerEventData.InputButton.Left
            && slider.interactable;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !adjusting)
            return;

        adjusting = false;
        int newBpm = Mathf.RoundToInt(slider.value);

        if (newBpm == appliedBpm)
            return;

        appliedBpm = newBpm;
        playing = true;
        nextTick = Time.time;
        adjustmentCount++;

        if (adjustmentCount <= AdjustmentLines.Length && thoughtText != null)
            thoughtText.text = AdjustmentLines[adjustmentCount - 1];

        if (!secondLoop)
            onOldActionCompleted?.Invoke();
    }

    public void StopMetronome()
    {
        if (!secondLoop || stopped || completed)
            return;

        stopped = true;
        playing = false;
        slider.interactable = false;

        if (tickAudio != null)
            tickAudio.Stop();

        if (stopButton != null)
            stopButton.SetActive(false);

        if (holdArea != null)
            holdArea.SetActive(true);

        if (thoughtText != null)
            thoughtText.text = "滴答声停下来了。";
    }

    public void BeginHold()
    {
        if (!secondLoop || !stopped || completed)
            return;

        holding = true;
        holdSeconds = 0f;

        if (thoughtText != null)
            thoughtText.text = "原来安静的时候，我还能听见自己的呼吸。";
    }

    public void CancelHold()
    {
        holding = false;
        holdSeconds = 0f;
    }

    private void Update()
    {
        if (playing && tickAudio != null && tickAudio.clip != null
            && Time.time >= nextTick)
        {
            tickAudio.PlayOneShot(tickAudio.clip);
            nextTick = Time.time + 60f / appliedBpm;
        }

        if (!holding)
            return;

        holdSeconds += Time.deltaTime;
        if (holdSeconds < 2f)
            return;

        completed = true;
        CancelHold();

        if (holdArea != null)
            holdArea.SetActive(false);

        if (thoughtText != null)
            thoughtText.text = "我可以慢一点，也可以继续。";

        onNewActionCompleted?.Invoke();
    }

    private void OnDisable()
    {
        adjusting = false;
        CancelHold();

        if (tickAudio != null)
            tickAudio.Stop();
    }
}