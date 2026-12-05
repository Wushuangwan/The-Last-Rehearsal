using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class LightingInteraction : InteractiveObjectBehaviour
{
    [SerializeField] private RectTransform lightBeam;
    [SerializeField] private Image stageShade;
    [SerializeField] private GameObject beamHandle;
    [SerializeField] private Slider positionSlider;
    [SerializeField] private Button lightSwitch;
    [SerializeField] private TMP_Text lightingThought;
    [SerializeField] private float moveDistance = 220f;
    [SerializeField] private float narrowWidth = 100f;
    [SerializeField] private float wideWidth = 440f;
    [SerializeField] private UnityEvent onOldActionCompleted;
    [SerializeField] private UnityEvent onNewActionCompleted;
    protected override ObjectId Id => ObjectId.Spotlight;
    private Vector2 center;
    private bool CanUseOldControls => CanUse && !SecondLoop && LoopState.GetOldActionCount(Id) == 0;
    private void Awake()
    {
        if (lightBeam != null) center = lightBeam.anchoredPosition;
        if (positionSlider != null) { positionSlider.minValue = -1; positionSlider.maxValue = 1; positionSlider.wholeNumbers = false; }
    }
    protected override void RestoreState()
    {
        float position = SecondLoop ? 0 : Mathf.Clamp(Read("light.position"), -1, 1);
        if (positionSlider != null) positionSlider.SetValueWithoutNotify(position);
        if (lightBeam != null) lightBeam.anchoredPosition = center + Vector2.right * (position * moveDistance);
        // 周目切换按原版从居中的窄光束开始；二周目自己的扩大进度跨页保留。
        float width = SecondLoop ? Read("light.second.width", narrowWidth) : Read("light.width", narrowWidth * 1.5f);
        float shade = SecondLoop ? Read("light.second.shade", 0.65f) : Read("light.shade", 0.2f);
        SetBeamWidth(LoopState.SpotlightWidened ? wideWidth : Mathf.Clamp(width, narrowWidth, wideWidth));
        SetShade(LoopState.SpotlightWidened ? 0.08f : Mathf.Clamp01(shade));
        if (lightingThought != null) lightingThought.text = LoopState.SpotlightWidened
            ? "原来舞台不只有我站着的那一小块。" : !SecondLoop && LoopState.GetOldActionCount(Id) > 0 ? "这一次不能再出错。" : "";
        RefreshAvailability();
    }
    public void SetSecondLoop(bool active) { RestoreState(); }
    protected override void RefreshAvailability()
    {
        if (positionSlider != null)
        {
            positionSlider.gameObject.SetActive(!SecondLoop);
            positionSlider.interactable = CanUseOldControls;
        }
        if (lightSwitch != null)
        {
            lightSwitch.gameObject.SetActive(!SecondLoop);
            lightSwitch.interactable = CanUseOldControls;
        }
        if (beamHandle != null) beamHandle.SetActive(SecondLoop && !ReadOnly);
    }
    public void MoveLight(float value)
    {
        if (!CanUseOldControls || lightBeam == null) return;
        value = Mathf.Clamp(value, -1, 1);
        lightBeam.anchoredPosition = center + Vector2.right * (value * moveDistance);
        Save("light.position", value);
    }
    public void SnapLightToCenter()
    {
        if (!CanUseOldControls || positionSlider == null || Mathf.Abs(positionSlider.value) > 0.12f) return;
        positionSlider.SetValueWithoutNotify(0); MoveLight(0);
    }
    public void OpenLight()
    {
        if (!CanUseOldControls || positionSlider == null) return;
        if (Mathf.Abs(positionSlider.value) > 0.12f)
        {
            SetBeamWidth(narrowWidth); Save("light.width", narrowWidth);
            if (lightingThought != null) lightingThought.text = "灯光还没对准。";
            return;
        }
        SnapLightToCenter();
        if (!ReportOld()) return;
        SetBeamWidth(narrowWidth); SetShade(0.65f);
        Save("light.width", narrowWidth); Save("light.shade", 0.65f);
        if (lightingThought != null) lightingThought.text = "这一次不能再出错。";
        RefreshAvailability(); onOldActionCompleted?.Invoke();
    }
    public void ExpandBeam(BaseEventData eventData)
    {
        if (!CanUse || !SecondLoop || LoopState.SpotlightWidened || lightBeam == null
            || !(eventData is PointerEventData pointer)) return;
        RectTransform parent = (RectTransform)lightBeam.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer.position,
            pointer.pressEventCamera, out Vector2 local)) return;
        float width = Mathf.Clamp((local.x - lightBeam.localPosition.x) * 2, narrowWidth, wideWidth);
        float shade = Mathf.Lerp(0.65f, 0.08f, Mathf.InverseLerp(narrowWidth, wideWidth, width));
        SetBeamWidth(width); SetShade(shade); Save("light.second.width", width); Save("light.second.shade", shade);
        if (width < wideWidth || !CompleteNew()) return;
        if (lightingThought != null) lightingThought.text = "原来舞台不只有我站着的那一小块。";
        RefreshAvailability(); onNewActionCompleted?.Invoke();
    }
    private void SetBeamWidth(float width)
    {
        if (lightBeam != null) lightBeam.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }
    private void SetShade(float alpha)
    {
        if (stageShade == null) return;
        Color color = stageShade.color; color.a = alpha; stageShade.color = color;
    }
}
