using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class ScriptBookInteraction : MonoBehaviour
{
    [SerializeField] private GameObject[] highlightLayers = new GameObject[3];
    [SerializeField] private TMP_Text thoughtText;
    [SerializeField] private GameObject pageCorner;

    private static readonly string[] Thoughts =
    {
        "就是这一句。",
        "我明明背过很多遍。",
        "这次一定要记住，不能再忘。"
    };

    private int visibleLayers = 1;
    private int totalMarks;
    private Bounds lineBounds;
    private bool startedOnLeft;

    private void Start()
    {
        RefreshHighlights();

        if (pageCorner != null)
        {
            pageCorner.SetActive(false);
        }
    }

    private void OnMouseDown()
    {
        lineBounds = GetComponent<BoxCollider2D>().bounds;
        startedOnLeft = TryGetPointerPosition(out Vector3 point)
            && point.x <= lineBounds.min.x + lineBounds.size.x * 0.3f;
    }

    private void OnMouseUp()
    {
        bool startedCorrectly = startedOnLeft;
        startedOnLeft = false;

        if (!startedCorrectly || !TryGetPointerPosition(out Vector3 point)
            || point.x < lineBounds.max.x - lineBounds.size.x * 0.3f
            || !lineBounds.Contains(point)
            || visibleLayers >= highlightLayers.Length)
        {
            return;
        }

        visibleLayers++;
        totalMarks++;
        LoopState.RegisterOldAction(ObjectId.Script);
        RefreshHighlights();

        if (thoughtText != null && totalMarks <= Thoughts.Length)
        {
            thoughtText.text = Thoughts[totalMarks - 1];
        }

        if (totalMarks >= Thoughts.Length && pageCorner != null)
        {
            pageCorner.SetActive(true);
        }
    }

    public void EraseTopHighlight()
    {
        visibleLayers = Mathf.Max(0, visibleLayers - 1);
        RefreshHighlights();
    }

    private void OnDisable()
    {
        startedOnLeft = false;
    }

    private void RefreshHighlights()
    {
        for (int i = 0; i < highlightLayers.Length; i++)
        {
            if (highlightLayers[i] != null)
            {
                highlightLayers[i].SetActive(i < visibleLayers);
            }
        }
    }

    private bool TryGetPointerPosition(out Vector3 point)
    {
        Camera camera = Camera.main;
        point = default;

        if (camera == null)
        {
            return false;
        }

        Ray ray = camera.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.forward, transform.position);

        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        point = ray.GetPoint(distance);
        point.z = lineBounds.center.z;
        return true;
    }
}