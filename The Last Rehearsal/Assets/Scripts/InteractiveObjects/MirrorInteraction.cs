
using UnityEngine;
using System.Collections;

public class MirrorInteraction : MonoBehaviour
{
    [Header("周目设置")]
    public int currentLoop = 1;

    [Header("第一周目：镜子反馈")]
    public Animator characterAnimator;
    public string straightenTrigger = "Straighten";
    public SpriteRenderer reflectionSprite;
    public GameObject[] reflectionTrails;

    [Header("第二周目：拖动镜面")]
    public Transform reflectionView;
    public float dragDistance = 3f;

    private bool isDragging = false;
    private Vector3 dragStartMouse;
    private Vector3 dragStartPosition;
    private int trailIndex = 0;
    private Coroutine reflectionCoroutine;

    private void OnMouseDown()
    {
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
        if (characterAnimator != null)
        {
            characterAnimator.SetTrigger(straightenTrigger);
        }

        if (reflectionSprite != null)
        {
            if (reflectionCoroutine != null)
            {
                StopCoroutine(reflectionCoroutine);
            }

            reflectionCoroutine = StartCoroutine(DelayedReflection());
        }

        // 依次显示倒影残影
        if (reflectionTrails != null &&
            trailIndex < reflectionTrails.Length)
        {
            GameObject trail = reflectionTrails[trailIndex];

            if (trail != null)
            {
                trail.SetActive(true);
            }

            trailIndex++;
        }
    }

    // 倒影延迟半拍出现
    private IEnumerator DelayedReflection()
    {
        reflectionSprite.enabled = false;

        yield return new WaitForSeconds(0.25f);

        reflectionSprite.enabled = true;
    }

    // 第二周目：开始拖动
    private void StartDragging()
    {
        if (reflectionView == null)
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
            dragStartPosition.x - dragDistance,
            dragStartPosition.x
        );

        reflectionView.position = newPosition;
    }

    private void OnMouseUp()
    {
        isDragging = false;
    }

    private Vector3 GetMouseWorldPosition()
    {
        Vector3 mousePosition = Input.mousePosition;
        mousePosition.z = Mathf.Abs(
            Camera.main.transform.position.z
        );

        return Camera.main.ScreenToWorldPoint(mousePosition);
    }
}

