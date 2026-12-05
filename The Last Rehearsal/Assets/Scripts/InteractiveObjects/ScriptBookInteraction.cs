using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider2D))]
public class ScriptBookInteraction : InteractiveObjectBehaviour
{
    [SerializeField] private GameObject[] highlightLayers = new GameObject[3];
    [SerializeField] private TMP_Text thoughtText;
    [SerializeField] private GameObject pageCorner;
    [SerializeField] private Sprite eraserArtwork;
    protected override ObjectId Id => ObjectId.Script;
    private static readonly string[] Thoughts = { "就是这一句。", "我明明背过很多遍。", "这次一定要记住，不能再忘。" };
    private int visibleLayers = 1;
    private Bounds lineBounds;
    private bool startedOnLeft;
    private Vector3 strokeStart;
    private Button cornerButton;
    private Button eraserButton;
    private Sprite eraserIcon;
    private RectTransform eraserRect;
    private Vector2 eraserHome;
    private Vector2 eraserGrabOffset;
    private Vector2 previousEraserPoint;
    private bool eraserDragging;
    private bool erasedThisDrag;
    private ScriptWordCard[] wordCards;

    private void Awake()
    {
        wordCards = FindObjectsOfType<ScriptWordCard>(true);
        foreach (var button in FindObjectsOfType<Button>(true))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == this
                    && button.onClick.GetPersistentMethodName(i) == nameof(EraseTopHighlight))
                {
                    eraserButton = button;
                    button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
                }
        if (eraserButton != null)
        {
            eraserRect = (RectTransform)eraserButton.transform;
            eraserHome = eraserRect.anchoredPosition;
            var trigger = eraserButton.GetComponent<EventTrigger>() ?? eraserButton.gameObject.AddComponent<EventTrigger>();
            AddEraserEvent(trigger, EventTriggerType.BeginDrag, BeginEraserDrag);
            AddEraserEvent(trigger, EventTriggerType.Drag, DragEraser);
            AddEraserEvent(trigger, EventTriggerType.EndDrag, _ => ResetEraser());
        }
        if (eraserArtwork != null && eraserButton != null && eraserButton.image != null)
        {
            var source = eraserArtwork.rect;
            // Crop the painted eraser from the alternate book art, in texture coordinates.
            var crop = new Rect(source.x + source.width * 138f / 1080f,
                source.y + source.height * 37f / 607f,
                source.width * 153f / 1080f, source.height * 156f / 607f);
            eraserIcon = Sprite.Create(eraserArtwork.texture, crop, new Vector2(0.5f, 0.5f));
            eraserButton.image.sprite = eraserIcon;
            eraserButton.image.type = Image.Type.Simple;
            eraserButton.image.preserveAspect = true;
            var label = eraserButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.gameObject.SetActive(false);
        }
        if (pageCorner != null)
        {
            cornerButton = pageCorner.GetComponent<Button>();
            if (cornerButton != null) cornerButton.onClick.AddListener(OpenPageCorner);
        }
    }
    private static void AddEraserEvent(EventTrigger trigger, EventTriggerType type, UnityAction<PointerEventData> handler)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => handler((PointerEventData)data));
        trigger.triggers.Add(entry);
    }
    private void BeginEraserDrag(PointerEventData pointer)
    {
        if (!CanUse || pointer.button != PointerEventData.InputButton.Left || !TryEraserPoint(pointer, out var point)) return;
        eraserGrabOffset = eraserRect.anchoredPosition - point;
        eraserDragging = true;
        erasedThisDrag = false;
        previousEraserPoint = EraserScreenCenter(pointer);
    }
    private void DragEraser(PointerEventData pointer)
    {
        if (!eraserDragging || !CanUse || !TryEraserPoint(pointer, out var point)) return;
        eraserRect.anchoredPosition = point + eraserGrabOffset;
        Vector2 current = EraserScreenCenter(pointer);
        if (!erasedThisDrag && visibleLayers > 0 && CrossesHighlight(previousEraserPoint, current))
        {
            erasedThisDrag = true;
            EraseTopHighlight();
        }
        previousEraserPoint = current;
    }
    private Vector2 EraserScreenCenter(PointerEventData pointer) =>
        RectTransformUtility.WorldToScreenPoint(pointer.pressEventCamera, eraserRect.TransformPoint(eraserRect.rect.center));
    private bool TryEraserPoint(PointerEventData pointer, out Vector2 point) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)eraserRect.parent,
            pointer.position, pointer.pressEventCamera, out point);

    private bool CrossesHighlight(Vector2 from, Vector2 to)
    {
        var camera = Camera.main;
        if (camera == null) return false;
        var area = GetComponent<BoxCollider2D>();
        var plane = new Plane(transform.forward, transform.position);
        var a = camera.ScreenPointToRay(from);
        var b = camera.ScreenPointToRay(to);
        if (!plane.Raycast(a, out float da) || !plane.Raycast(b, out float db)) return false;
        Vector3 start = transform.InverseTransformPoint(a.GetPoint(da));
        Vector3 end = transform.InverseTransformPoint(b.GetPoint(db));
        start.z = end.z = 0f;
        var bounds = new Bounds(area.offset, new Vector3(area.size.x, area.size.y, 1f));
        Vector3 delta = end - start;
        return bounds.Contains(start) || bounds.Contains(end) || (delta.sqrMagnitude > 0.0001f &&
            bounds.IntersectRay(new Ray(start, delta.normalized), out float distance) && distance <= delta.magnitude);
    }
    private void ResetEraser()
    {
        eraserDragging = false;
        if (eraserRect != null) eraserRect.anchoredPosition = eraserHome;
    }
    private void OnDestroy()
    {
        if (eraserIcon != null) Destroy(eraserIcon);
    }
    protected override void RestoreState()
    {
        if (wordCards != null) foreach (var card in wordCards) card.PreparePanelForPhase();
        visibleLayers = Mathf.Clamp(Mathf.RoundToInt(Read("highlight.layers", 1)), 0, highlightLayers.Length);
        RefreshHighlights();
        int oldCount = LoopState.GetOldActionCount(Id);
        if (thoughtText != null) thoughtText.text = LoopState.ScriptNewAction ? "我不需要把所有痕迹都擦掉。"
            : oldCount > 0 ? Thoughts[Mathf.Min(oldCount - 1, 2)] : "";
        if (pageCorner != null) pageCorner.SetActive(SecondLoop || LoopState.GetOldActionCount(Id) >= 3);
    }
    protected override void RefreshAvailability()
    {
        if (cornerButton != null) cornerButton.interactable = CanUse;
        if (eraserButton != null) eraserButton.interactable = CanUse;
    }
    private void OnMouseDown()
    {
        if (!CanUse || PointerOverControl) return;
        lineBounds = GetComponent<BoxCollider2D>().bounds;
        startedOnLeft = TryGetPointerPosition(out strokeStart)
            && strokeStart.x <= lineBounds.min.x + lineBounds.size.x * 0.3f;
    }
    private void OnMouseUp()
    {
        bool startedCorrectly = startedOnLeft; startedOnLeft = false;
        if (startedCorrectly && TryGetPointerPosition(out Vector3 point)) TryMarkLine(strokeStart, point);
    }
    // 沿用协作者原版：左侧 30% 起笔，右侧 30% 且仍在线框内松手；不增加起笔范围条件。
    public bool TryMarkLine(Vector3 start, Vector3 end)
    {
        lineBounds = GetComponent<BoxCollider2D>().bounds;
        start.z = end.z = lineBounds.center.z;
        if (!CanUse || !lineBounds.Contains(end)
            || start.x > lineBounds.min.x + lineBounds.size.x * 0.3f
            || end.x < lineBounds.max.x - lineBounds.size.x * 0.3f
            || visibleLayers >= highlightLayers.Length || !ReportOld()) return false;
        visibleLayers++;
        Save("highlight.layers", visibleLayers);
        RefreshHighlights();
        int total = LoopState.GetOldActionCount(Id);
        if (thoughtText != null && total <= Thoughts.Length) thoughtText.text = Thoughts[total - 1];
        if (pageCorner != null && total >= 3) pageCorner.SetActive(true);
        return true;
    }
    public void EraseTopHighlight()
    {
        if (!CanUse || visibleLayers == 0) return;
        visibleLayers--;
        AudioManager.Instance?.PlayEraser(GameManager.Instance.Settings.eraserSound);
        Save("highlight.layers", visibleLayers);
        RefreshHighlights();
    }
    public void OpenPageCorner()
    {
        if (!CanUse) return;
        if (SecondLoop)
        {
            Save("script.margin", 1);
        }
        else if (LoopState.GetCurrentLoopOldActionCount(Id) >= 3) Manager.RequestNavigate(SceneId.Metronome);
    }
    protected override void CancelInput() { startedOnLeft = false; ResetEraser(); }
    private void RefreshHighlights()
    {
        for (int i = 0; i < highlightLayers.Length; i++)
            if (highlightLayers[i] != null) highlightLayers[i].SetActive(i < visibleLayers);
    }
    private bool TryGetPointerPosition(out Vector3 point)
    {
        point = default;
        if (Camera.main == null) return false;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!new Plane(Vector3.forward, transform.position).Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance); point.z = lineBounds.center.z; return true;
    }
}
