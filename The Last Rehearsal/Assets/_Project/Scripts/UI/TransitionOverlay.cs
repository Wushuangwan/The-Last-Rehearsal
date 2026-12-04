using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public sealed class TransitionOverlay : MonoBehaviour
{
    private CanvasGroup group;
    private CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();
    public void SetAlpha(float alpha)
    {
        Group.alpha = alpha;
        Group.blocksRaycasts = alpha > 0f;
    }
    public IEnumerator Fade(float target, float seconds)
    {
        float start = Group.alpha;
        Group.blocksRaycasts = true;
        if (seconds > 0f)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                Group.alpha = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
        }
        SetAlpha(target);
    }
}
