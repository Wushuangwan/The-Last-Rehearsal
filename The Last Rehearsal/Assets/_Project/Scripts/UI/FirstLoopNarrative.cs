using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>一周目关键词、原版录音回放、重来冻结与觉察衔接；开发直达模式由配置保留。</summary>
public sealed class FirstLoopNarrative : MonoBehaviour
{
    private static readonly string[] Words = { "钥匙", "窗台", "舞蹈室" };
    private readonly bool[] removed = new bool[3];
    private readonly Button[] wordButtons = new Button[3];
    private GameManager manager;
    private DialoguePresenter dialogue;
    private Text caption;
    private Button template;
    private CanvasGroup shade;
    private Button lineButton;
    private Button restartButton;
    private CanvasGroup restartPulse;
    private bool leaving;
    private bool frozen;
    private int lineClicks;
    private int restartClicks;
    private SceneBackground loopBackground;

    public void Initialize(GameManager game, DialoguePresenter presenter, Text hint, Button source, CanvasGroup stageShade)
    {
        manager = game; dialogue = presenter; caption = hint; template = source; shade = stageShade;
        if (LoopState.Phase == GamePhase.KeywordFailure) StartKeywords();
        else if (LoopState.Phase == GamePhase.Replay) StartCoroutine(Replay());
        else if (LoopState.Phase == GamePhase.LoopEnd) StartCoroutine(LoopEnd());
    }
    private Button MakeButton(string objectName, string label, int index, int columns, UnityEngine.Events.UnityAction action)
    {
        var button = Instantiate(template, template.transform.parent);
        button.name = objectName;
        button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(action);
        button.GetComponentInChildren<Text>(true).text = label;
        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2((float)index / columns, 0);
        rect.anchorMax = new Vector2((float)(index + 1) / columns, 0);
        rect.offsetMin = new Vector2(index == 0 ? 28 : 6, 24);
        rect.offsetMax = new Vector2(index == columns - 1 ? -28 : -6, 82);
        button.interactable = true; button.gameObject.SetActive(true);
        return button;
    }
    private bool CanAct(GamePhase phase) => manager != null && !manager.IsBusy
        && !manager.IsScenePreview && !LoopState.InputLocked && LoopState.Phase == phase && !leaving;
    private string Sentence()
    {
        string[] w = new string[3];
        for (int i = 0; i < 3; i++) w[i] = removed[i] ? "＿＿＿" : Words[i];
        return $"你走之前记得把{w[0]}放在{w[1]}上，\n我一会儿要去{w[2]}练习。";
    }
    private void StartKeywords()
    {
        caption.text = Sentence() + "\n\n点击闪烁的词，试着抓住它们。";
        for (int i = 0; i < 3; i++)
        {
            int word = i;
            wordButtons[i] = MakeButton("Keyword_" + i, Words[i], i, 3, () => RemoveWord(word));
        }
    }
    private void RemoveWord(int index)
    {
        if (!CanAct(GamePhase.KeywordFailure) || removed[index]) return;
        removed[index] = true;
        wordButtons[index].interactable = false;
        StartCoroutine(FloatWord(wordButtons[index]));
        caption.text = Sentence() + "\n\n怎么又是这里……";
        if (removed[0] && removed[1] && removed[2]) StartCoroutine(FinishKeywords());
    }
    private IEnumerator FloatWord(Button button)
    {
        var rect = button.GetComponent<RectTransform>(); var origin = rect.anchoredPosition;
        var label = button.GetComponentInChildren<Text>(true);
        for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            rect.anchoredPosition = origin + Vector2.up * (t * 40);
            label.color = new Color(0.6f, 0.6f, 0.6f, 1 - t * 2);
            yield return null;
        }
        button.gameObject.SetActive(false);
    }
    private IEnumerator FinishKeywords()
    {
        leaving = true;
        bool skipInterlude = manager.Settings.skipFirstLoopInterlude;
        manager.SetDialogueInputLocked(true);
        // 简化路线只等词语本身的消散动画，不等待回放或觉察段落。
        yield return new WaitForSecondsRealtime(skipInterlude ? 0.5f : manager.Settings.keywordBlankSeconds);
        manager.SetDialogueInputLocked(false);
        manager.RequestPhase(skipInterlude ? GamePhase.SecondLoopPreparation : GamePhase.Replay);
    }
    private IEnumerator Replay()
    {
        caption.text = "刚才的排练，停在了同一个地方。\n\n点击录音界面的“播放 / 重播”。";
        // 播放与重播由协作者原版 RecordingInteraction 处理；不以听满三遍为通关门槛。
        float elapsed = 0;
        while (elapsed < manager.Settings.replayTimeoutSeconds)
        { elapsed += Time.unscaledDeltaTime; yield return null; }
        leaving = true;
        manager.RequestPhase(GamePhase.LoopEnd);
    }
    private IEnumerator LoopEnd()
    {
        loopBackground = FindObjectOfType<SceneBackground>();
        loopBackground?.ShowLoopFrame(0);
        removed[0] = removed[1] = removed[2] = true;
        caption.text = Sentence() + "\n\n我明明已经练习过了。";
        lineButton = MakeButton("LoopEndLine", "继续台词", 0, 2, AdvanceBrokenLine);
        restartButton = MakeButton("LoopEndRestart", "再来一次", 1, 2, Restart);
        restartPulse = restartButton.gameObject.AddComponent<CanvasGroup>();
        restartButton.gameObject.SetActive(false);
        float elapsed = 0;
        while (!frozen && elapsed < manager.Settings.loopEndTimeoutSeconds)
        {
            PulseRestart();
            elapsed += Time.unscaledDeltaTime; yield return null;
        }
        frozen = true; lineButton.interactable = false;
        loopBackground?.ShowLoopFrame(1);
        caption.text = Sentence() + "\n\n为什么每一次，都停在这里？";
        var rect = caption.GetComponent<RectTransform>(); Vector2 origin = rect.anchoredPosition;
        bool showedFinalFrame = false;
        for (float t = 0; t < manager.Settings.loopEndFreezeSeconds; t += Time.unscaledDeltaTime)
        {
            if (!showedFinalFrame && t >= manager.Settings.loopEndFreezeSeconds * 0.5f)
            {
                loopBackground?.ShowLoopFrame(2);
                showedFinalFrame = true;
            }
            rect.anchoredPosition = origin + Vector2.right * (Mathf.Sin(t * 45) * 1.5f);
            PulseRestart();
            yield return null;
        }
        rect.anchoredPosition = origin;
        leaving = true; lineButton.gameObject.SetActive(false); restartButton.gameObject.SetActive(false);
        manager.SetDialogueInputLocked(true);
        if (shade != null)
        {
            shade.transform.SetAsLastSibling();
            float duration = Mathf.Max(0.01f, manager.Settings.fadeSeconds);
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            { shade.alpha = Mathf.Clamp01(t / duration); yield return null; }
            shade.alpha = 1;
        }
        bool finished = false;
        dialogue.Show("loop.awareness", "内心", new[] {
            "我又回到了这里。",
            "台词本、节拍器、麦克风……它们都还在原来的位置。",
            "我以为，只要把那一句练到不出错，就能把那天重新演好。",
            "可我已经重来这么多次了。每一次，我都只是更清楚地记得自己停住的样子。",
            "我一直在重演那一刻，却没有真正继续。",
            "如果这一次，我不再重复以前的做法，而是重新开始呢？"
        }, () => finished = true);
        while (!finished) yield return null;
        dialogue.Clear();
        manager.RequestPhase(GamePhase.SecondLoopPreparation);
    }
    private void AdvanceBrokenLine()
    {
        if (!CanAct(GamePhase.LoopEnd) || frozen || lineClicks >= 3) return;
        for (int i = 0; i < 3; i++) removed[i] = true;
        removed[lineClicks % 3] = false; lineClicks++;
        if (lineClicks == 3)
        {
            loopBackground?.ShowLoopFrame(1);
            removed[0] = removed[1] = removed[2] = true;
            lineButton.interactable = false;
            restartButton.gameObject.SetActive(true);
        }
        caption.text = Sentence() + (lineClicks == 3
            ? "\n\n我已经重新来过这么多次了。" : "\n\n下一句……是什么？");
    }
    private void PulseRestart()
    {
        if (restartPulse != null) restartPulse.alpha = restartClicks >= 3 ? 1f
            : 0.55f + 0.45f * (Mathf.Sin(Time.unscaledTime * 4f) * 0.5f + 0.5f);
    }
    private void Restart()
    {
        if (!CanAct(GamePhase.LoopEnd) || lineClicks < 3 || restartClicks >= 3) return;
        frozen = true; restartClicks++;
        lineButton.interactable = false;
        restartButton.GetComponentInChildren<Text>(true).text = restartClicks >= 3 ? "已经重来过" : "再来一次";
        restartButton.interactable = restartClicks < 3;
    }
}
