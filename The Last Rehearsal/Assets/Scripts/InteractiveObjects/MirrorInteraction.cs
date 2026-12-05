using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class MirrorInteraction : InteractiveObjectBehaviour
{
    // 保留旧 Inspector 字段以兼容现有 Prefab；正式值始终由 LoopState 同步。
    public int currentLoop = 1;
    [SerializeField] private SpriteRenderer characterSprite;
    public SpriteRenderer reflectionSprite;
    [SerializeField] private Sprite[] characterFrames = new Sprite[3];
    [SerializeField] private Sprite[] reflectionFrames = new Sprite[3];
    [SerializeField] private float[] reflectionDelays = { 0.3f, 0.6f, 0.9f };
    [SerializeField] private GameObject finalTrail;
    [SerializeField] private UnityEvent<string> onMirrorText;
    [SerializeField] private UnityEvent onOldActionCompleted;
    public Transform reflectionView;
    public float dragDistance = 3f;
    [SerializeField] private UnityEvent onMirrorNewActionCompleted;
    protected override ObjectId Id => ObjectId.Mirror;
    private static readonly string[] Lines = {
        "先冷静下来。", "刚才只是没准备好。", "再检查一遍，就不会出错了。" };
    private Vector3 reflectionStartPosition;
    private Vector3 dragStartMouse;
    private Vector3 dragStartPosition;
    private bool pressed;
    private bool hasShownMirrorDragIntro;
    private bool reportPending;
    private Coroutine reflectionCoroutine;
    private SpriteRenderer stagePreview;
    private SceneBackground sceneBackground;

    private void Awake()
    {
        if (reflectionView != null)
        {
            reflectionStartPosition = reflectionView.position;
            var preview = reflectionView.Find("StagePreview");
            if (preview != null)
            {
                stagePreview = preview.GetComponent<SpriteRenderer>();
                preview.gameObject.SetActive(false);
                sceneBackground = FindObjectOfType<SceneBackground>();
            }
        }
    }
    protected override void RestoreState()
    {
        currentLoop = LoopState.CurrentLoop;
        if (reflectionView != null && stagePreview == null)
            reflectionView.position = reflectionStartPosition + Vector3.left * Mathf.Clamp(Read("reflection.offset"), 0f, dragDistance);
        int step = Mathf.Min(LoopState.GetOldActionCount(Id), 3) - 1;
        if (step >= 0)
        {
            if (characterSprite != null && step < characterFrames.Length) characterSprite.sprite = characterFrames[step];
            if (reflectionSprite != null && step < reflectionFrames.Length) reflectionSprite.sprite = reflectionFrames[step];
        }
        if (finalTrail != null) finalTrail.SetActive(stagePreview == null && LoopState.GetOldActionCount(Id) >= 3);
        if (SecondLoop && LoopState.MirrorCompleted) ShowStageAngle();
        if (SecondLoop) onMirrorText?.Invoke(ReadOnly || LoopState.MirrorCompleted ? ""
            : Read("reflection.offset") > 0 ? "我一直盯着自己的表情。" : "");
    }
    private void OnMouseDown()
    {
        if (!CanUse || PointerOverControl) return;
        if (!SecondLoop) { FirstLoopInteraction(); return; }
        if (reflectionView == null || LoopState.MirrorCompleted || !TryPointer(out dragStartMouse)) return;
        pressed = true;
        dragStartPosition = stagePreview == null ? reflectionView.position
            : reflectionStartPosition + Vector3.left * Read("reflection.offset");
    }
    private void FirstLoopInteraction()
    {
        if (!CanUse || SecondLoop || reflectionCoroutine != null) return;
        int count = LoopState.GetCurrentLoopOldActionCount(Id);
        if (count >= 3) return;
        int step = Mathf.Min(count, 2);
        if (characterSprite == null || reflectionSprite == null || step >= characterFrames.Length
            || step >= reflectionFrames.Length || step >= reflectionDelays.Length
            || characterFrames[step] == null || reflectionFrames[step] == null) return;
        characterSprite.sprite = characterFrames[step];
        reflectionCoroutine = StartCoroutine(DelayedReflection(step));
    }
    private IEnumerator DelayedReflection(int step)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, reflectionDelays[step]));
        reflectionCoroutine = null;
        if (!CanUse) { RestoreState(); yield break; }
        reportPending = true;
        ReportMirrorOldAction();
        if (reportPending) { reportPending = false; yield break; }
        reflectionSprite.sprite = reflectionFrames[step];
        if (finalTrail != null) finalTrail.SetActive(stagePreview == null && LoopState.GetOldActionCount(Id) >= 3);
        onMirrorText?.Invoke(Lines[step]);
        // 兼容场景中已有 ReportMirrorOldAction 绑定；pending 已清除，不会重复计数。
        onOldActionCompleted?.Invoke();
    }
    public void ReportMirrorOldAction()
    {
        if (reportPending && ReportOld()) reportPending = false;
    }
    private void OnMouseDrag()
    {
        if (!pressed || !CanUse || !SecondLoop || reflectionView == null || LoopState.MirrorCompleted
            || !TryPointer(out Vector3 point)) return;
        float offset = point.x - dragStartMouse.x;
        Vector3 position = dragStartPosition;
        position.x = Mathf.Clamp(position.x + offset, reflectionStartPosition.x - dragDistance, reflectionStartPosition.x);
        if (stagePreview == null) reflectionView.position = position;
        Save("reflection.offset", reflectionStartPosition.x - position.x);
        if (!hasShownMirrorDragIntro && position.x < dragStartPosition.x)
        {
            hasShownMirrorDragIntro = true;
            onMirrorText?.Invoke("我一直盯着自己的表情。");
        }
    }
    private void OnMouseUp()
    {
        if (!pressed) return;
        pressed = false;
        if (!CanUse || !SecondLoop) return;
        if (reflectionView == null) return;
        float offset = Mathf.Max(Read("reflection.offset"), reflectionStartPosition.x - reflectionView.position.x);
        if (offset < dragDistance - 0.01f) return;
        if (CompleteNew())
        {
            Save("reflection.offset", dragDistance);
            ShowStageAngle();
            onMirrorText?.Invoke("");
            onMirrorNewActionCompleted?.Invoke();
        }
    }
    private void ShowStageAngle()
    {
        if (stagePreview == null || stagePreview.sprite == null || sceneBackground == null) return;
        reflectionView.gameObject.SetActive(false);
        foreach (var visual in GetComponentsInChildren<SpriteRenderer>(true))
            visual.enabled = false;
        if (characterSprite != null) characterSprite.enabled = false;
        sceneBackground.ShowFittedSprite(stagePreview.sprite);
    }
    private bool TryPointer(out Vector3 point)
    {
        point = default;
        if (Camera.main == null) return false;
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!new Plane(Vector3.forward, transform.position).Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance); return true;
    }
    protected override void CancelInput()
    {
        pressed = false; reportPending = false;
        if (reflectionCoroutine != null) { StopCoroutine(reflectionCoroutine); reflectionCoroutine = null; }
        RestoreState();
    }
}
