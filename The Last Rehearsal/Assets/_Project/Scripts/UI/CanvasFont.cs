using UnityEngine;
using UnityEngine.UI;

/// <summary>开发期使用系统中文字体，不把 Windows 商业字体复制进仓库。正式跨平台发布需提供可分发字体。</summary>
public sealed class CanvasFont : MonoBehaviour
{
    private Font runtimeFont;
    private void Awake()
    {
        runtimeFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 32);
        if (runtimeFont == null) return;
        foreach (var text in GetComponentsInChildren<Text>(true)) text.font = runtimeFont;
    }
    private void OnDestroy() { if (runtimeFont != null) Destroy(runtimeFont); }
}
