using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class ScriptWordCard : MonoBehaviour,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private RectTransform dropArea;
    [SerializeField] private CanvasGroup wordPanel;
    [SerializeField] private TMP_Text thoughtText;

    private RectTransform card;
    private RectTransform cardParent;
    private Vector2 homePosition;
    private Vector2 grabOffset;
    private bool dragging;

    private void Awake()
    {
        card = (RectTransform)transform;
        cardParent = (RectTransform)card.parent;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (dropArea == null || wordPanel == null || !wordPanel.blocksRaycasts)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            cardParent, eventData.position, eventData.pressEventCamera,
            out Vector2 pointerPosition))
        {
            return;
        }

        homePosition = card.anchoredPosition;
        grabOffset = homePosition - pointerPosition;
        dragging = true;
        card.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (dragging && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            cardParent, eventData.position, eventData.pressEventCamera,
            out Vector2 pointerPosition))
        {
            card.anchoredPosition = pointerPosition + grabOffset;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging)
        {
            return;
        }

        dragging = false;

        if (!RectTransformUtility.RectangleContainsScreenPoint(
            dropArea, eventData.position, eventData.pressEventCamera))
        {
            card.anchoredPosition = homePosition;
            return;
        }

        // 把词条中心贴到放置区中心，三张卡同时停止接收输入。
        card.position += dropArea.TransformPoint(dropArea.rect.center)
            - card.TransformPoint(card.rect.center);
        wordPanel.blocksRaycasts = false;
        wordPanel.interactable = false;

        if (thoughtText != null)
        {
            thoughtText.text = "我不需要把所有痕迹都擦掉。";
        }
    }

    private void OnDisable()
    {
        if (dragging)
        {
            card.anchoredPosition = homePosition;
            dragging = false;
        }
    }
}