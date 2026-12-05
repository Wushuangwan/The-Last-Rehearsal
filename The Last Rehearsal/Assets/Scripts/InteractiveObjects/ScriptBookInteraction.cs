using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider2D))]
public class ScriptBookInteraction : InteractiveObjectBehaviour
{
    [SerializeField] private GameObject[] highlightLayers = new GameObject[3];
    [SerializeField] private TMP_Text thoughtText;
    [SerializeField] private GameObject pageCorner;
    protected override ObjectId Id => ObjectId.Script;
    private static readonly string[] Thoughts = { "就是这一句。", "我明明背过很多遍。", "这次一定要记住，不能再忘。" };
    private int visibleLayers = 1;
    private Bounds lineBounds;
    private bool startedOnLeft;
    private Vector3 strokeStart;
    private Button cornerButton;
    private Button eraserButton;
    private ScriptWordCard[] wordCards;

    private void Awake()
    {
        wordCards = FindObjectsOfType<ScriptWordCard>(true);
        foreach (var button in FindObjectsOfType<Button>(true))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == this
                    && button.onClick.GetPersistentMethodName(i) == nameof(EraseTopHighlight)) eraserButton = button;
        if (pageCorner != null)
        {
            cornerButton = pageCorner.GetComponent<Button>();
            if (cornerButton != null) cornerButton.onClick.AddListener(OpenPageCorner);
        }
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
        if (!CanUse) return;
        visibleLayers = Mathf.Max(0, visibleLayers - 1);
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
    protected override void CancelInput() { startedOnLeft = false; }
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
