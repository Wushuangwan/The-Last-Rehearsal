using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class LightingInteraction : InteractiveObjectBehaviour
{
    [SerializeField] private RectTransform lightBeam;
    [SerializeField] private Sprite beamArt;
    [SerializeField] private Sprite consoleArt;
    [SerializeField] private Sprite consoleKnobArt;
    [SerializeField] private Image stageShade;
    [SerializeField] private Shader spotMaskShader;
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
    private GameObject leftBeamHandle;
    private Material spotMaskMaterial;
    private static readonly int BeamBounds = Shader.PropertyToID("_Beam");
    private readonly List<Object> generatedArt = new List<Object>();
    private bool CanUseOldControls => CanUse && !SecondLoop && LoopState.GetOldActionCount(Id) == 0;
    private void Awake()
    {
        if (lightBeam != null) center = lightBeam.anchoredPosition;
        if (positionSlider != null) { positionSlider.minValue = -1; positionSlider.maxValue = 1; positionSlider.wholeNumbers = false; }
        ApplyLightingArtwork();
        if (beamHandle != null)
        {
            leftBeamHandle = Instantiate(beamHandle, beamHandle.transform.parent);
            leftBeamHandle.name = "BeamHandleLeft";
            FitBeamHandle((RectTransform)beamHandle.transform, 1f);
            FitBeamHandle((RectTransform)leftBeamHandle.transform, 0f);
        }
    }
    private static void FitBeamHandle(RectTransform handle, float edge)
    {
        handle.localScale = Vector3.one;
        handle.anchorMin = new Vector2(edge, 0.12f);
        handle.anchorMax = new Vector2(edge, 0.88f);
        handle.anchoredPosition = Vector2.zero;
        handle.sizeDelta = new Vector2(112f, 0f);
        handle.pivot = new Vector2(0.5f, 0.5f);
    }
    private void ApplyLightingArtwork()
    {
        if (beamArt != null && stageShade != null)
        {
            var shadeRect = stageShade.rectTransform;
            shadeRect.localScale = Vector3.one;
            shadeRect.anchorMin = Vector2.zero;
            shadeRect.anchorMax = Vector2.one;
            shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
            shadeRect.SetAsFirstSibling();
            stageShade.raycastTarget = false;
        }
        if (spotMaskShader != null && stageShade != null && lightBeam != null)
        {
            spotMaskMaterial = new Material(spotMaskShader);
            stageShade.material = spotMaskMaterial;
            if (lightBeam.TryGetComponent<Image>(out var beam)) beam.enabled = false;
        }
        else if (lightBeam != null && lightBeam.TryGetComponent<Image>(out var beam))
        {
            var sprite = CutOut(beamArt, new RectInt(325, 248, 420, 359), true);
            if (sprite != null)
            {
                beam.sprite = sprite;
                beam.color = new Color(1, 0.88f, 0.69f, 0.9f);
                beam.raycastTarget = false;
            }
        }
        var console = CutOut(consoleArt, new RectInt(265, 0, 555, 140), false);
        if (console != null && lightBeam != null)
        {
            var layer = new GameObject("LightingConsoleArt", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)layer.transform;
            rect.SetParent(lightBeam.parent, false);
            rect.SetSiblingIndex(stageShade == null ? 0 : stageShade.transform.GetSiblingIndex() + 1);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.anchoredPosition = new Vector2(0, 58);
            rect.sizeDelta = new Vector2(450, 116);
            var image = layer.GetComponent<Image>();
            image.sprite = console;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        if (beamArt != null)
        {
            if (positionSlider != null) PlaceConsoleControl((RectTransform)positionSlider.transform, -70, 61);
            if (lightSwitch != null) PlaceConsoleControl((RectTransform)lightSwitch.transform, 116, 61);
        }
        var knob = CutOut(consoleKnobArt, new RectInt(296, 10, 34, 27), false);
        if (knob != null && positionSlider != null && positionSlider.targetGraphic is Image handle)
        {
            handle.sprite = knob;
            handle.type = Image.Type.Simple;
            handle.color = Color.white;
            handle.preserveAspect = true;
        }
    }
    private static void PlaceConsoleControl(RectTransform control, float x, float y)
    {
        control.anchorMin = control.anchorMax = new Vector2(0.5f, 0);
        control.anchoredPosition = new Vector2(x, y);
        control.SetAsLastSibling();
    }
    private Sprite CutOut(Sprite source, RectInt rect, bool isBeam)
    {
        if (source == null || !source.texture.isReadable ||
            rect.xMax > source.texture.width || rect.yMax > source.texture.height) return null;
        var pixels = source.texture.GetPixels(rect.x, rect.y, rect.width, rect.height);
        for (int i = 0; i < pixels.Length; i++)
        {
            var color = pixels[i];
            float light = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
            color.a = 1f - Mathf.InverseLerp(isBeam ? 0.88f : 0.92f, 0.99f, light);
            pixels[i] = color;
        }
        var texture = new Texture2D(rect.width, rect.height, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, rect.width, rect.height), new Vector2(0.5f, 0.5f));
        generatedArt.Add(sprite);
        generatedArt.Add(texture);
        return sprite;
    }
    private void OnDestroy()
    {
        if (spotMaskMaterial != null) Destroy(spotMaskMaterial);
        foreach (var asset in generatedArt) Destroy(asset);
    }
    private void LateUpdate()
    {
        if (spotMaskMaterial == null) return;
        var shade = stageShade.rectTransform;
        var area = lightBeam.rect;
        var min = shade.InverseTransformPoint(lightBeam.TransformPoint(area.xMin, area.yMin, 0));
        var max = shade.InverseTransformPoint(lightBeam.TransformPoint(area.xMax, area.yMax, 0));
        spotMaskMaterial.SetVector(BeamBounds, new Vector4(min.x, min.y, max.x - min.x, max.y - min.y));
    }
    protected override void RestoreState()
    {
        float position = SecondLoop ? 0 : Mathf.Clamp(Read("light.position", -0.55f), -1, 1);
        if (positionSlider != null) positionSlider.SetValueWithoutNotify(position);
        if (lightBeam != null) lightBeam.anchoredPosition = center + Vector2.right * (position * moveDistance);
        // 周目切换按原版从居中的窄光束开始；二周目自己的扩大进度跨页保留。
        float width = SecondLoop ? Read("light.second.width", narrowWidth) : Read("light.width", narrowWidth * 1.5f);
        float shade = SecondLoop ? Read("light.second.shade", 0.65f)
            : spotMaskMaterial != null ? Read("light.spotMaskShade", 0.65f) : Read("light.shade", 0.2f);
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
        bool canExpand = SecondLoop && !ReadOnly && !LoopState.SpotlightWidened;
        if (beamHandle != null) beamHandle.SetActive(canExpand);
        if (leftBeamHandle != null) leftBeamHandle.SetActive(canExpand);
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
        AudioManager.Instance?.PlaySpotlight(GameManager.Instance.Settings.spotlightSound);
        if (spotMaskMaterial == null)
        {
            SetBeamWidth(narrowWidth);
            SetShade(0.65f);
            Save("light.width", narrowWidth);
            Save("light.shade", 0.65f);
        }
        else
        {
            SetShade(0.45f);
            Save("light.spotMaskShade", 0.45f);
        }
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
        float distance = Mathf.Abs(local.x - lightBeam.localPosition.x);
        float width = Mathf.Clamp(Mathf.Max(lightBeam.rect.width, distance * 3.4f), narrowWidth, wideWidth);
        float shade = Mathf.Lerp(0.65f, 0.08f, Mathf.InverseLerp(narrowWidth, wideWidth, width));
        SetBeamWidth(width); SetShade(shade); Save("light.second.width", width); Save("light.second.shade", shade);
        if (width < wideWidth || !CompleteNew()) return;
        AudioManager.Instance?.PlaySpotlight(GameManager.Instance.Settings.spotlightSound);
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
