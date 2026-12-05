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
    [SerializeField] private Sprite knobArtwork;
    [SerializeField] private SpriteRenderer metronomeArtwork;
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
    private Sprite knobSprite;
    private Texture2D knobTexture;
    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 60; slider.maxValue = 160; slider.wholeNumbers = true;
        if (knobArtwork != null && knobArtwork.texture.isReadable && slider.targetGraphic is Image handle)
        {
            const int width = 34, height = 46;
            var pixels = knobArtwork.texture.GetPixels(523, 297, width, height);
            for (int i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                // Remove the white paper surrounding the knob in the supplied JPEG.
                pixel.a = 1f - Mathf.InverseLerp(0.76f, 0.97f, Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b)));
                pixels[i] = pixel;
            }
            knobTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            knobTexture.SetPixels(pixels);
            knobTexture.Apply(false, true);
            knobSprite = Sprite.Create(knobTexture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
            handle.sprite = knobSprite;
            handle.type = Image.Type.Simple;
            handle.preserveAspect = true;
        }
    }
    private void LateUpdate()
    {
        if (metronomeArtwork == null || metronomeArtwork.sprite == null || Camera.main == null) return;
        var rect = (RectTransform)transform;
        var parent = (RectTransform)rect.parent;
        var bounds = metronomeArtwork.sprite.bounds;
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var railX = bounds.center.x;
        var top = metronomeArtwork.transform.TransformPoint(railX, bounds.max.y - bounds.size.y * 0.22f, 0);
        var bottom = metronomeArtwork.transform.TransformPoint(railX, bounds.max.y - bounds.size.y * 0.60f, 0);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Camera.main.WorldToScreenPoint(top), uiCamera, out var upper) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Camera.main.WorldToScreenPoint(bottom), uiCamera, out var lower)) return;
        rect.anchoredPosition = (upper + lower) * 0.5f - parent.rect.center;
        rect.sizeDelta = new Vector2(36f, Mathf.Abs(upper.y - lower.y) + 20f);
    }
    private void OnDestroy()
    {
        if (knobSprite != null) Destroy(knobSprite);
        if (knobTexture != null) Destroy(knobTexture);
    }
    protected override void RestoreState()
    {
        if (tickAudio == null && AudioManager.Instance != null && GameManager.Instance != null)
        {
            var cue = AudioManager.Instance.GetMetronomeTick(GameManager.Instance.Settings.metronomeSound);
            if (cue != null)
            {
                tickAudio = gameObject.AddComponent<AudioSource>();
                tickAudio.playOnAwake = false;
                tickAudio.clip = cue;
                tickAudio.volume = 0.68f;
            }
        }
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
