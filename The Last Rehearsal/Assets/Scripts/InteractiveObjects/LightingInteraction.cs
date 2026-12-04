using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class LightingInteraction : MonoBehaviour
{
    [Header("场景对象")]
    [SerializeField] private RectTransform lightBeam;
    [SerializeField] private Image stageShade;
    [SerializeField] private GameObject beamHandle;
    [SerializeField] private Slider positionSlider;
    [SerializeField] private Button lightSwitch;
    [SerializeField] private TMP_Text lightingThought;

    [Header("尺寸可按舞台调整")]
    [SerializeField] private float moveDistance = 220f;
    [SerializeField] private float narrowWidth = 100f;
    [SerializeField] private float wideWidth = 440f;
    [SerializeField] private bool testSecondLoop;

    [Header("流程上报")]
    [SerializeField] private UnityEvent onOldActionCompleted;
    [SerializeField] private UnityEvent onNewActionCompleted;

    private Vector2 center;
    private bool secondLoop;
    private bool completed;

    private void Start()
    {
        center = lightBeam.anchoredPosition;
        positionSlider.minValue = -1f;
        positionSlider.maxValue = 1f;
        positionSlider.wholeNumbers = false;

        SetSecondLoop(testSecondLoop);
    }

    public void SetSecondLoop(bool active)
    {
        secondLoop = active;
        completed = false;

        positionSlider.SetValueWithoutNotify(0f);
        positionSlider.gameObject.SetActive(!active);
        positionSlider.interactable = !active;
        lightSwitch.gameObject.SetActive(!active);
        lightSwitch.interactable = true;
        beamHandle.SetActive(active);
        lightBeam.anchoredPosition = center;

        SetBeamWidth(active ? narrowWidth : narrowWidth * 1.5f);
        SetShade(active ? 0.65f : 0.2f);
        lightingThought.text = "";
    }

    public void MoveLight(float value)
    {
        if (secondLoop || completed)
            return;

        lightBeam.anchoredPosition =
            center + Vector2.right * (value * moveDistance);
    }

    public void SnapLightToCenter()
    {
        if (secondLoop || completed || Mathf.Abs(positionSlider.value) > 0.12f)
            return;

        positionSlider.SetValueWithoutNotify(0f);
        MoveLight(0f);
    }

    public void OpenLight()
    {
        if (secondLoop || completed)
            return;

        if (Mathf.Abs(positionSlider.value) > 0.12f)
        {
            SetBeamWidth(narrowWidth);
            lightingThought.text = "灯光还没对准。";
            return;
        }

        SnapLightToCenter();
        completed = true;

        SetBeamWidth(narrowWidth);
        SetShade(0.65f);
        positionSlider.interactable = false;
        lightSwitch.interactable = false;
        lightingThought.text = "这一次不能再出错。";
        onOldActionCompleted?.Invoke();
    }

    public void ExpandBeam(BaseEventData eventData)
    {
        if (!secondLoop || completed ||
            !(eventData is PointerEventData pointer))
        {
            return;
        }

        RectTransform beamParent = (RectTransform)lightBeam.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                beamParent, pointer.position, pointer.pressEventCamera,
                out Vector2 localPoint))
        {
            return;
        }

        float centerX = lightBeam.localPosition.x;
        float width = Mathf.Clamp(
            (localPoint.x - centerX) * 2f, narrowWidth, wideWidth);

        SetBeamWidth(width);
        float progress = Mathf.InverseLerp(narrowWidth, wideWidth, width);
        SetShade(Mathf.Lerp(0.65f, 0.08f, progress));

        if (width < wideWidth)
            return;

        completed = true;
        lightingThought.text = "原来舞台不只有我站着的那一小块。";
        onNewActionCompleted?.Invoke();
    }

    private void SetBeamWidth(float width)
    {
        lightBeam.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }

    private void SetShade(float alpha)
    {
        Color color = stageShade.color;
        color.a = alpha;
        stageShade.color = color;
    }
}