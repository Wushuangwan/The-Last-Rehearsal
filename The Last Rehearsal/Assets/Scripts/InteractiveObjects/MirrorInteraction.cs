using UnityEngine.Events;
using UnityEngine;
using System.Collections;

public class MirrorInteraction : MonoBehaviour
{
    [Header("周目设置")]
    public int currentLoop = 1;

    [Header("第一周目：主角与倒影")]
    [SerializeField] private SpriteRenderer characterSprite;
    public SpriteRenderer reflectionSprite;

    [SerializeField] private Sprite[] characterFrames = new Sprite[3];
    [SerializeField] private Sprite[] reflectionFrames = new Sprite[3];
    [SerializeField] private float[] reflectionDelays = { 0.3f, 0.6f, 0.9f };

    [SerializeField] private GameObject finalTrail;

    [Header("第一周目：反馈事件")]
    [SerializeField] private UnityEvent<string> onMirrorText;
    [SerializeField] private UnityEvent onOldActionCompleted;

    private static readonly string[] MirrorLines =
    {
    "先冷静下来。",
    "刚才只是没准备好。",
    "再检查一遍，就不会出错了。"
};

    private int completedClicks;

    [Header("第二周目：拖动镜面")]
    public Transform reflectionView;
    public float dragDistance = 3f;
    [SerializeField] private UnityEvent onMirrorNewActionCompleted;

    private Vector3 reflectionStartPosition;
    private bool mirrorDragCompleted;
    private bool hasShownMirrorDragIntro;

    private bool isDragging = false;
    private Vector3 dragStartMouse;
    private Vector3 dragStartPosition;
    private Coroutine reflectionCoroutine;
    private void Start()
    {
        if (reflectionView != null)
        {
            reflectionStartPosition = reflectionView.position;
        }
    }

    private void OnMouseDown()
    {
        Debug.Log($"收到镜子点击，当前周目：{currentLoop}", this);
        if (currentLoop == 1)
        {
            FirstLoopInteraction();
        }
        else if (currentLoop == 2)
        {
            StartDragging();
        }
    }


    // 第一周目：点击镜子
    private void FirstLoopInteraction()
    {
        // 等本轮倒影跟上后，才接受下一次点击。
        if (reflectionCoroutine != null || completedClicks >= MirrorLines.Length)
        {
            return;
        }

        int step = completedClicks;

        if (characterSprite == null || reflectionSprite == null ||
            step >= characterFrames.Length || characterFrames[step] == null ||
            step >= reflectionFrames.Length || reflectionFrames[step] == null ||
            step >= reflectionDelays.Length)
        {
            Debug.LogWarning($"请检查镜子第 {step + 1} 次交互的图片和延迟设置。", this);
            return;
        }

        // 主角先换图，镜中的倒影继续显示上一帧。
        characterSprite.sprite = characterFrames[step];
        reflectionCoroutine = StartCoroutine(DelayedReflection(step));
    }

    private IEnumerator DelayedReflection(int step)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, reflectionDelays[step]));

        reflectionSprite.sprite = reflectionFrames[step];
        completedClicks++;

        if (completedClicks == MirrorLines.Length && finalTrail != null)
        {
            finalTrail.SetActive(true);
        }

        reflectionCoroutine = null;
        onMirrorText?.Invoke(MirrorLines[step]);
        onOldActionCompleted?.Invoke();
    }

    private void OnDisable()
    {
        if (reflectionCoroutine != null)
        {
            StopCoroutine(reflectionCoroutine);
            reflectionCoroutine = null;
        }

        isDragging = false;
    }

    // 第二周目：开始拖动
    private void StartDragging()
    {
        if (reflectionView == null || mirrorDragCompleted)
        {
            return;
        }

        isDragging = true;

        dragStartMouse = GetMouseWorldPosition();
        dragStartPosition = reflectionView.position;
    }

    private void OnMouseDrag()
    {
        if (currentLoop != 2 || !isDragging ||
            reflectionView == null)
        {
            return;
        }

        Vector3 currentMouse = GetMouseWorldPosition();
        float offsetX = currentMouse.x - dragStartMouse.x;

        Vector3 newPosition = dragStartPosition;
        newPosition.x += offsetX;

        newPosition.x = Mathf.Clamp(
        newPosition.x,
        reflectionStartPosition.x - dragDistance,
        reflectionStartPosition.x
);
        if (!hasShownMirrorDragIntro && newPosition.x < dragStartPosition.x)
        {
            hasShownMirrorDragIntro = true;
            onMirrorText?.Invoke("我一直盯着自己的表情。");
        }
        reflectionView.position = newPosition;
    }

    private void OnMouseUp()
    {
        bool wasDragging = isDragging;
        isDragging = false;

        if (!wasDragging || currentLoop != 2 || reflectionView == null)
        {
            return;
        }

        float targetX = reflectionStartPosition.x - dragDistance;

        if (reflectionView.position.x > targetX + 0.01f)
        {
            return;
        }

        mirrorDragCompleted = true;
        onMirrorText?.Invoke("可演出不只有我站着的这一小块地方。");
        onMirrorNewActionCompleted?.Invoke();
    }

    private Vector3 GetMouseWorldPosition()
    {
        Vector3 mousePosition = Input.mousePosition;
        mousePosition.z = Mathf.Abs(Camera.main.transform.position.z);

        return Camera.main.ScreenToWorldPoint(mousePosition);
    }

    public void ReportMirrorOldAction()
    {
        LoopState.RegisterOldAction(ObjectId.Mirror);
    }
}