using UnityEngine;

[CreateAssetMenu(menuName = "最后一遍排练/流程配置")]
public sealed class FlowSettings : ScriptableObject
{
    [Tooltip("按镜子、本子、节拍器、麦克风、灯光排列。后三项暂为 0，不擅自认定每项强制三次。")]
    public int[] firstLoopRequiredActions = { 3, 3, 0, 0, 0 };
    [Min(0)] public float fadeSeconds = 0.45f;
    [Min(0)] public float prologueFreezeSeconds = 2f;
    [Tooltip("仅供开发联调：跳过回放、重来冻结和觉察独白，关键词消散后直达二周目；正式流程保持关闭。")]
    public bool skipFirstLoopInterlude = false;
    [Min(0)] public float keywordBlankSeconds = 3f;
    [Min(1)] public float replayTimeoutSeconds = 25f;
    [Min(1)] public float loopEndTimeoutSeconds = 15f;
    [Min(0)] public float loopEndFreezeSeconds = 3f;
    public AudioClip backgroundMusic;
    public AudioClip metronomeSound;
    public AudioClip spotlightSound;
    public AudioClip eraserSound;
    public AudioClip pauseBreathSound;
    [TextArea] public string[] prologueLines =
    {
        "灯亮了。", "我站在舞台中央。", "观众席很安静。", "这段台词，我已经练习了很多遍。",
        "只要按照排练的顺序说下去。", "这一次，一定不会出错。", "为什么……"
    };
    [Tooltip("当前六句为程序临时文案，非最终策划台词。")]
    public bool usesPlaceholderDialogue = true;
    public int RequiredActions(SceneId scene)
    {
        int index = (int)scene - 2;
        return firstLoopRequiredActions != null && index >= 0 && index < firstLoopRequiredActions.Length
            ? Mathf.Max(0, firstLoopRequiredActions[index]) : 0;
    }
}
