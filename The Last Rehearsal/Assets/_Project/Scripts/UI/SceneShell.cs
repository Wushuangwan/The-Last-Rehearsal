using UnityEngine;

/// <summary>
/// Lightweight theatre-themed flow preview, separate from the scene background.
/// Replace with a production Canvas later without changing the shared flow API.
/// </summary>
public sealed class SceneShell : MonoBehaviour
{
    public enum ScreenKind { Intro, Backstage, Stage, Exit }

    [SerializeField] private ScreenKind screenKind;
    [SerializeField] private string title;
    [SerializeField, TextArea] private string description;

    private static readonly Color Gold = new Color(0.80f, 0.66f, 0.43f);
    private static readonly Color Paper = new Color(0.95f, 0.91f, 0.83f);
    private static readonly Color Muted = new Color(0.65f, 0.63f, 0.58f);
    [System.NonSerialized] private GUIStyle titleStyle;
    [System.NonSerialized] private GUIStyle bodyStyle;
    [System.NonSerialized] private GUIStyle smallStyle;
    [System.NonSerialized] private GUIStyle valueStyle;
    [System.NonSerialized] private GUIStyle buttonStyle;
    [System.NonSerialized] private GUIStyle arrowStyle;

    private void Awake()
    {
        GameManager.EnsureInstance();
    }

    private void OnGUI()
    {
        BuildStyles();
        var scale = Mathf.Max(0.01f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
        var previousMatrix = GUI.matrix;
        var previousColor = GUI.color;
        var previousEnabled = GUI.enabled;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
        GUI.color = Color.white;
        try
        {
            DrawPanel(Screen.width / scale, Screen.height / scale);
        }
        finally
        {
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
            GUI.enabled = previousEnabled;
        }
    }

    private void DrawPanel(float viewportWidth, float viewportHeight)
    {
        const float padding = 28f;
        var width = Mathf.Min(460f, viewportWidth - 96f);
        var innerWidth = width - padding * 2f;
        var bodyHeight = bodyStyle.CalcHeight(new GUIContent(description ?? string.Empty), innerWidth);
        var secondLoopBackstage = screenKind == ScreenKind.Backstage && LoopState.CurrentLoop != 1;
        var actionHeight = secondLoopBackstage ? 118f : 44f;
        var height = 248f + bodyHeight + actionHeight;
        var panel = new Rect(48f, viewportHeight - height - 40f, width, height);
        var left = panel.x + padding;
        var y = panel.y + 24f;

        // A smaller, warm charcoal card leaves the centre of the supplied artwork open.
        DrawRect(new Rect(panel.x + 5f, panel.y + 7f, panel.width, panel.height), new Color(0f, 0f, 0f, 0.16f));
        DrawRect(panel, new Color(0.055f, 0.052f, 0.046f, 0.91f));
        DrawOutline(panel, new Color(Gold.r, Gold.g, Gold.b, 0.22f));
        DrawRect(new Rect(left, panel.y, 36f, 2f), Gold);

        GUI.Label(new Rect(left, y, innerWidth, 16f), ChapterLabel(), smallStyle);
        y += 29f;
        // Keep existing serialized titles compatible, but avoid crowded bilingual headings.
        var heading = string.IsNullOrEmpty(title) ? string.Empty : title.Split('/')[0].Trim();
        GUI.Label(new Rect(left - 2f, y, innerWidth + 2f, 43f), heading, titleStyle);
        y += 51f;
        GUI.Label(new Rect(left, y, innerWidth, bodyHeight), description, bodyStyle);
        y += bodyHeight + 20f;
        DrawRect(new Rect(left, y, innerWidth, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.18f));
        y += 16f;

        var columnWidth = innerWidth / 3f;
        DrawStat(new Rect(left, y, columnWidth, 44f), "当前周目", "第 " + LoopState.CurrentLoop + " 遍");
        DrawStat(new Rect(left + columnWidth, y, columnWidth, 44f), "旧操作", LoopState.OldActionCount + " 次");
        DrawStat(new Rect(left + columnWidth * 2f, y, columnWidth, 44f), "新交互", LoopState.NewActionCount + " / 5");
        y += 62f;
        DrawActions(new Rect(left, y, innerWidth, actionHeight));
        GUI.Label(new Rect(left, panel.yMax - 33f, innerWidth, 16f), "开发预览  /  流程占位", smallStyle);
    }

    private string ChapterLabel()
    {
        switch (screenKind)
        {
            case ScreenKind.Intro: return SceneHud.GameTitle + "    /    PROLOGUE";
            case ScreenKind.Backstage: return "01    /    BACKSTAGE";
            case ScreenKind.Stage: return "02    /    ON STAGE";
            default: return "03    /    EPILOGUE";
        }
    }

    private void DrawStat(Rect rect, string label, string value)
    {
        GUI.Label(new Rect(rect.x, rect.y, rect.width, 16f), label, smallStyle);
        GUI.Label(new Rect(rect.x, rect.y + 21f, rect.width, 24f), value, valueStyle);
    }

    private void DrawActions(Rect area)
    {
        var manager = GameManager.EnsureInstance();
        var button = new Rect(area.x, area.y, area.width, 44f);
        switch (screenKind)
        {
            case ScreenKind.Intro:
                if (DrawButton(button, "进入后台")) manager.EnterBackstage();
                break;
            case ScreenKind.Backstage:
                if (LoopState.CurrentLoop == 1)
                {
                    if (DrawButton(button, "进入舞台")) manager.EnterStage();
                }
                else
                {
                    if (DrawButton(button, "模拟完成三项新交互", true))
                    {
                        LoopState.CompleteScriptNewAction();
                        LoopState.CompleteMetronomeStopped();
                        LoopState.CompleteMicContinueAction();
                    }
                    button.y += 54f;
                    var previousEnabled = GUI.enabled;
                    GUI.enabled = previousEnabled && LoopState.CanEnterStage;
                    try
                    {
                        if (DrawButton(button, "进入舞台")) manager.EnterStage();
                    }
                    finally
                    {
                        GUI.enabled = previousEnabled;
                    }
                    GUI.Label(new Rect(area.x, area.y + 104f, area.width, 16f),
                        LoopState.CanEnterStage ? "准备就绪，可以上场。" : "完成至少 3 项新交互后开放舞台入口。", smallStyle);
                }
                break;
            case ScreenKind.Stage:
                if (LoopState.CurrentLoop == 1)
                {
                    if (DrawButton(button, "进入二周目")) manager.StartSecondLoop();
                }
                else if (DrawButton(button, "完成排练，走向结尾")) manager.FinishGame();
                break;
            case ScreenKind.Exit:
                if (DrawButton(button, "返回开场")) manager.StartNewGame();
                break;
        }
    }

    private bool DrawButton(Rect rect, string label, bool secondary = false)
    {
        var enabled = GUI.enabled;
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var controlName = "SceneShell_" + label;
        GUI.SetNextControlName(controlName);
        var focused = enabled && GUI.GetNameOfFocusedControl() == controlName;
        var fill = secondary ? new Color(0.18f, 0.16f, 0.12f) : Gold;
        if (hovered) fill = secondary ? new Color(0.26f, 0.22f, 0.16f) : new Color(0.90f, 0.77f, 0.54f);
        if (!enabled) fill = new Color(0.20f, 0.19f, 0.17f);
        DrawRect(rect, fill);
        if (secondary || focused)
            DrawOutline(rect, focused ? Paper : new Color(Gold.r, Gold.g, Gold.b, 0.45f));

        var ink = !enabled || secondary ? Paper : new Color(0.12f, 0.10f, 0.07f);
        buttonStyle.normal.textColor = ink;
        buttonStyle.hover.textColor = ink;
        buttonStyle.active.textColor = ink;
        buttonStyle.focused.textColor = ink;
        var clicked = GUI.Button(rect, label, buttonStyle);
        arrowStyle.normal.textColor = enabled ? ink : Muted;
        GUI.Label(new Rect(rect.xMax - 38f, rect.y, 26f, rect.height), "→", arrowStyle);
        return clicked;
    }

    private static void DrawRect(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static void DrawOutline(Rect rect, Color color)
    {
        DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), color);
        DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), color);
        DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), color);
        DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), color);
    }

    private void BuildStyles()
    {
        if (titleStyle != null && bodyStyle != null && smallStyle != null && valueStyle != null && buttonStyle != null && arrowStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 32, fontStyle = FontStyle.Bold, padding = new RectOffset(),
            normal = { textColor = Paper }
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15, wordWrap = true, padding = new RectOffset(),
            normal = { textColor = new Color(0.76f, 0.73f, 0.67f) }
        };
        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12, padding = new RectOffset(), normal = { textColor = Muted }
        };
        valueStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18, padding = new RectOffset(), normal = { textColor = Paper }
        };
        // Explicitly clear every skin background to remove Unity's default bevel and gradient.
        buttonStyle = new GUIStyle()
        {
            font = GUI.skin.font, fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(18, 48, 0, 0),
            border = new RectOffset(), margin = new RectOffset(),
            normal = { background = null }, hover = { background = null },
            active = { background = null }, focused = { background = null },
            onNormal = { background = null }, onHover = { background = null },
            onActive = { background = null }, onFocused = { background = null }
        };
        arrowStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20, alignment = TextAnchor.MiddleCenter, padding = new RectOffset()
        };
    }
}
