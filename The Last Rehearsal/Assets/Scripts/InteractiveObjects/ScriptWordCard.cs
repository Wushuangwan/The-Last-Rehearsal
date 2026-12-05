using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class ScriptWordCard : InteractiveObjectBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private RectTransform dropArea;
    [SerializeField] private CanvasGroup wordPanel;
    [SerializeField] private TMP_Text thoughtText;
    protected override ObjectId Id => ObjectId.Script;
    private RectTransform card;
    private RectTransform cardParent;
    private Vector2 homePosition;
    private Vector2 grabOffset;
    private bool dragging;
    private int Choice => name.Contains("Pause") ? 1 : name.Contains("Breathe") ? 2 : 3;
    // 场景中的 SecondLoopPanel 默认关闭；由台词本在正式场景准备时唤醒。
    public void PreparePanelForPhase()
    {
        if (wordPanel != null) wordPanel.gameObject.SetActive(SecondLoop);
    }
    private void Awake()
    {
        card = (RectTransform)transform; cardParent = (RectTransform)card.parent;
        homePosition = card.anchoredPosition;
    }
    protected override void RestoreState()
    {
        card.anchoredPosition = homePosition;
        if (Mathf.RoundToInt(Read("script.word")) == Choice && dropArea != null) PlaceCard();
        RefreshAvailability();
    }
    protected override void RefreshAvailability()
    {
        if (wordPanel == null) return;
        bool visible = SecondLoop && Read("script.margin") > 0;
        wordPanel.alpha = visible ? 1 : 0;
        wordPanel.interactable = visible && CanUse && !LoopState.ScriptNewAction;
        wordPanel.blocksRaycasts = wordPanel.interactable;
    }
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanUse || !SecondLoop || LoopState.ScriptNewAction || dropArea == null || wordPanel == null
            || !wordPanel.blocksRaycasts || eventData.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(cardParent, eventData.position,
            eventData.pressEventCamera, out Vector2 pointer)) return;
        grabOffset = card.anchoredPosition - pointer;
        dragging = true; card.SetAsLastSibling();
    }
    public void OnDrag(PointerEventData eventData)
    {
        if (!CanUse) { CancelInput(); return; }
        if (dragging && RectTransformUtility.ScreenPointToLocalPointInRectangle(cardParent,
            eventData.position, eventData.pressEventCamera, out Vector2 pointer)) card.anchoredPosition = pointer + grabOffset;
    }
    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging) return;
        dragging = false;
        if (!CanUse || !RectTransformUtility.RectangleContainsScreenPoint(dropArea, eventData.position,
            eventData.pressEventCamera) || !CompleteNew()) { card.anchoredPosition = homePosition; return; }
        Save("script.word", Choice);
        if (Choice == 1 || Choice == 2)
            AudioManager.Instance?.PlaySfx(GameManager.Instance.Settings.pauseBreathSound, 0.72f);
        PlaceCard(); RefreshAvailability();
        if (thoughtText != null) thoughtText.text = "我不需要把所有痕迹都擦掉。";
    }
    private void PlaceCard()
    {
        card.position += dropArea.TransformPoint(dropArea.rect.center) - card.TransformPoint(card.rect.center);
    }
    protected override void CancelInput()
    {
        if (dragging && card != null) card.anchoredPosition = homePosition;
        dragging = false;
    }
}
