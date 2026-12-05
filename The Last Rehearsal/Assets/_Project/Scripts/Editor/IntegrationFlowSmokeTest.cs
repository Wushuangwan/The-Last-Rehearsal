using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>真实场景回归；调用生产按钮/输入处理器，不向正式游戏加入测试完成按钮。</summary>
[InitializeOnLoad]
public static class IntegrationFlowSmokeTest
{
    private const string Key = "LastRehearsal.IntegrationSmoke";
    private static readonly List<string> checks = new List<string>();
    private static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    private static double deadline;
    private static int errors;
    private static bool stopped;
    static IntegrationFlowSmokeTest()
    {
        if (!SessionState.GetBool(Key, false)) return;
        deadline = EditorApplication.timeSinceStartup + 300;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }
    [MenuItem("最后一遍排练/联调/验证一周目与物件接入")]
    public static void Run() { StartRun(false); }
    [MenuItem("最后一遍排练/联调/验证输入边界与周目直达")]
    public static void RunBoundaries() { StartRun(true); }
    private static void StartRun(bool boundaries)
    {
        if (!Application.isBatchMode)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请先退出 Play Mode。");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("请先保存场景，再运行回归；测试不会代为保存。");
        }
        Directory.CreateDirectory("Logs");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/SCN_01_StageWide.unity");
        SessionState.SetBool(Key + ".Boundaries", boundaries);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }
    private static void OnLog(string text, string trace, LogType type)
    { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
    private static void Check(bool value, string label)
    {
        if (!value) throw new InvalidOperationException(label);
        checks.Add(label);
    }
    private static void Tick()
    {
        if (!EditorApplication.isPlaying || stopped) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("联调回归总超时");
            if (stack.Count == 0) stack.Push(SessionState.GetBool(Key + ".Boundaries", false) ? Boundaries() : Scenario());
            while (stack.Count > 0)
            {
                var routine = stack.Peek();
                if (!routine.MoveNext()) { stack.Pop(); continue; }
                if (routine.Current is IEnumerator nested) { stack.Push(nested); continue; }
                return;
            }
            Check(errors == 0, "运行中没有 Error / Exception / Assert");
            Finish(true, "");
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }
    [Serializable] private class Result { public bool passed; public int count; public string[] checks; public string failure; }
    private static void Finish(bool passed, string failure)
    {
        stopped = true; SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        File.WriteAllText(SessionState.GetBool(Key + ".Boundaries", false) ? "Logs/IntegrationBoundary-result.json" : "Logs/IntegrationFlow-result.json", JsonUtility.ToJson(new Result {
            passed = passed, count = checks.Count, checks = checks.ToArray(), failure = failure }, true));
        if (passed) Debug.Log("INTEGRATION_FLOW_PASS: " + checks.Count);
        else Debug.LogError("INTEGRATION_FLOW_FAIL: " + failure);
        if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        else EditorApplication.isPlaying = false;
    }
    private static IEnumerator Until(Func<bool> condition, string label, float seconds = 25)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > end) throw new TimeoutException(label);
            yield return null;
        }
    }
    private static IEnumerator Pause(float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < end) yield return null;
    }
    private static IEnumerator Ready(GamePhase phase, SceneId scene)
    {
        yield return Until(() => GameManager.Instance != null && !GameManager.Instance.IsBusy
            && LoopState.Phase == phase && LoopState.CurrentScene == scene, "等待 " + phase + "/" + scene);
        yield return null; yield return null;
    }
    private static T Find<T>() where T : Object
    {
        var value = Object.FindObjectOfType<T>();
        if (value == null) throw new InvalidOperationException("缺少 " + typeof(T).Name);
        return value;
    }
    private static Button Button(string name)
    {
        foreach (var b in Object.FindObjectsOfType<Button>(true)) if (b.name == name) return b;
        throw new InvalidOperationException("缺少按钮 " + name);
    }
    private static void Click(string name)
    {
        var b = Button(name);
        Check(b.gameObject.activeInHierarchy && b.interactable, "按钮可用：" + name);
        Check(Hits(b.GetComponent<RectTransform>()), "按钮射线可命中：" + name);
        b.onClick.Invoke();
    }
    private static bool Hits(RectTransform target)
    {
        Canvas.ForceUpdateCanvases();
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(Pointer(RectTransformUtility.WorldToScreenPoint(null,
            target.TransformPoint(target.rect.center))), hits);
        bool valid = hits.Count > 0 && (hits[0].gameObject.transform == target || hits[0].gameObject.transform.IsChildOf(target));
        if (!valid)
        {
            var report = new System.Text.StringBuilder();
            report.AppendLine("Target " + target.name + " screen=" + Screen.width + "x" + Screen.height
                + " position=" + RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));
            foreach (var hit in hits) report.AppendLine("Hit " + hit.gameObject.name + " layer=" + hit.sortingLayer
                + " order=" + hit.sortingOrder + " depth=" + hit.depth + " module=" + hit.module.name);
            foreach (var canvas in Object.FindObjectsOfType<Canvas>()) report.AppendLine("Canvas " + canvas.name
                + " layer=" + canvas.sortingLayerID + " order=" + canvas.sortingOrder + " override=" + canvas.overrideSorting
                + " root=" + canvas.isRootCanvas + " mode=" + canvas.renderMode + " enabled=" + canvas.enabled);
            File.WriteAllText("Logs/Integration-RaycastFailure.txt", report.ToString());
        }
        return valid;
    }
    private static object Field(object target, string name) => target.GetType().GetField(name,
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name,
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(target, value);
    private static void Call(object target, string name) => target.GetType().GetMethod(name,
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(target, null);
    private static PointerEventData Pointer(Vector2 position) => new PointerEventData(EventSystem.current)
        { position = position, button = PointerEventData.InputButton.Left };
    private static bool Mark(ScriptBookInteraction book, bool reverse = false)
    {
        var bounds = book.GetComponent<BoxCollider2D>().bounds;
        Vector3 a = bounds.center, b = bounds.center;
        a.x = bounds.min.x + bounds.size.x * 0.05f; b.x = bounds.max.x - bounds.size.x * 0.05f;
        return book.TryMarkLine(reverse ? b : a, reverse ? a : b);
    }
    private static IEnumerator MirrorOld()
    {
        var mirror = Find<MirrorInteraction>(); int old = LoopState.GetOldActionCount(ObjectId.Mirror);
        Call(mirror, "FirstLoopInteraction");
        yield return Until(() => LoopState.GetOldActionCount(ObjectId.Mirror) == old + 1, "镜子真实反馈与计数", 4);
        Check(LoopState.GetOldActionCount(ObjectId.Mirror) == old + 1, "镜子成功一次仅计一次，兼容旧事件");
    }
    private static void Navigate(SceneId scene)
    { Check(GameManager.Instance.RequestNavigate(scene), "合法导航：" + scene); }
    private static IEnumerator CompleteKeywordsDirectly()
    {
        var manager = GameManager.Instance;
        Check(manager.Settings.skipFirstLoopInterlude, "开发直达配置显式启用");
        Check(!manager.RequestPhase(GamePhase.Replay), "简化路线拒绝进入回放阶段");
        int previousOldCount = LoopState.OldActionCount;
        var scenes = new List<SceneId>();
        var phases = new List<GamePhase>();
        Action<SceneId, GamePhase> onScene = (scene, phase) => scenes.Add(scene);
        Action onState = () => phases.Add(LoopState.Phase);
        manager.SceneReady += onScene;
        LoopState.StateChanged += onState;
        try
        {
            Click("Keyword_0"); Click("Keyword_1");
            yield return Pause(0.6f);
            Check(LoopState.CurrentLoop == 1 && LoopState.Phase == GamePhase.KeywordFailure,
                "仅消散两个词不会提前换周目");
            Click("Keyword_2");
            yield return Until(() => !manager.IsBusy && LoopState.Phase == GamePhase.SecondLoopPreparation
                && LoopState.CurrentScene == SceneId.Mirror, "第三词消散后直达二周目", 6);
            yield return null; yield return null;
        }
        finally
        {
            manager.SceneReady -= onScene;
            LoopState.StateChanged -= onState;
        }
        Check(scenes.Count == 1 && scenes[0] == SceneId.Mirror, "07 后只加载 02，不绕行 05 或 07");
        Check(!phases.Contains(GamePhase.Replay) && !phases.Contains(GamePhase.LoopEnd), "不进入回放与冻结阶段");
        var dialogue = Object.FindObjectOfType<DialoguePresenter>();
        Check(dialogue == null || !dialogue.IsRunning, "二周目入口无觉察独白阻塞");
        Check(LoopState.CurrentLoop == 2 && !LoopState.InputLocked && LoopState.CanUse(ObjectId.Mirror),
            "二周目周目号、阶段与物件输入正常");
        Check(LoopState.OldActionCount == previousOldCount && LoopState.ReplayCount == 0,
            "保留一周目旧记录，不伪造回放次数");
        Check(LoopState.NewActionCount == 0 && LoopState.ProgressLightCount == 0 && !LoopState.CanEnterStage,
            "二周目从零项新完成开始，五选三入口仍锁定");
        for (int i = 0; i < 5; i++)
            Check(LoopState.GetCurrentLoopOldActionCount((ObjectId)i) == 0, "换周目清空本周旧计数：" + (ObjectId)i);
        Capture("Logs/Integration-DirectSecondLoop.png");
    }
    private static IEnumerator CompleteInterlude(bool interact)
    {
        var manager = GameManager.Instance;
        Check(!manager.Settings.skipFirstLoopInterlude, "正式配置启用完整周目衔接");
        Check(!manager.RequestPhase(GamePhase.SecondLoopPreparation), "关键词阶段不能绕过完整衔接");
        int oldCount = LoopState.OldActionCount;
        var scenes = new List<SceneId>();
        Action<SceneId, GamePhase> onScene = (scene, phase) => scenes.Add(scene);
        manager.SceneReady += onScene;
        try
        {
            Click("Keyword_0"); Click("Keyword_1"); yield return Pause(0.6f);
            Check(LoopState.Phase == GamePhase.KeywordFailure && LoopState.CurrentLoop == 1,
                "完整路线仅消散两个词不提前进入回放");
            Click("Keyword_2");
            yield return Ready(GamePhase.Replay, SceneId.Recording);
            var recorder = Find<RecordingInteraction>();
            float replayStart = Time.unscaledTime;
            var waves = (GameObject[])Field(recorder, "waveformLayers");
            Check(LoopState.CurrentLoop == 1 && LoopState.ReplayCount == 0
                && Button("RecordButton").gameObject.activeInHierarchy && Button("RecordButton").interactable,
                "05 以一周目回放模式进入，原录音按钮可用");
            Check(!waves[0].activeSelf && !waves[1].activeSelf && !waves[2].activeSelf,
                "原版回放从空波形开始，不被三次旧录制痕迹填满");
            bool replayCancelled = false;
            Action onCancel = () => replayCancelled = Field(recorder, "replayRoutine") == null;
            if (interact)
            {
                for (int take = 1; take <= 3; take++)
                {
                    Click("RecordButton");
                    Check(LoopState.ReplayCount == take && !Button("RecordButton").interactable,
                        "原版播放期间禁用按钮，独立计数：" + take);
                    recorder.ToggleRecording();
                    Check(LoopState.ReplayCount == take && LoopState.OldActionCount == oldCount,
                        "播放中重复输入不刷回放次数，不上报旧操作");
                    yield return Until(() => recorder.CompletedReplayCount == take, "原版五秒回放结束", 10);
                    Check(Button("RecordButton").interactable
                        && ((TMPro.TMP_Text)Field(recorder, "recordButtonLabel")).text == "重播"
                        && waves[take - 1].activeSelf && (take == 3 || !waves[take].activeSelf),
                        "原版重播恢复按钮并叠加一层波形：" + take);
                }
                Capture("Logs/Integration-Replay.png");
                // 三层后仍能重播；在自动离页前启动一次，验证转场会中止尚未播完的片段。
                yield return Pause(Mathf.Max(0, manager.Settings.replayTimeoutSeconds - (Time.unscaledTime - replayStart) - 1f));
                Click("RecordButton");
                Check(LoopState.ReplayCount == 4 && recorder.CompletedReplayCount == 3,
                    "三层后仍可重播，不强制听满次数才前进");
                manager.InputCancelled += onCancel;
            }
            try { yield return Ready(GamePhase.LoopEnd, SceneId.StageClose); }
            finally { if (interact) manager.InputCancelled -= onCancel; }
            Check(LoopState.CurrentLoop == 1 && LoopState.OldActionCount == oldCount,
                "回放后回到 07，未提前换周目或改写旧记录");
            Check(interact ? replayCancelled && LoopState.ReplayCount == 4 : LoopState.ReplayCount == 0,
                interact ? "离开回放取消正在播放的协程" : "不播放录音也能自动进入一周目终点");
            var narrative = Find<FirstLoopNarrative>();
            Check(!Button("LoopEndRestart").gameObject.activeInHierarchy, "重来按钮等待三次残句推进后出现");
            if (interact)
            {
                Click("LoopEndLine"); Click("LoopEndLine"); Click("LoopEndLine");
                Check((int)Field(narrative, "lineClicks") == 3 && !Button("LoopEndLine").interactable
                    && Button("LoopEndRestart").gameObject.activeInHierarchy, "三次残句后字幕停住，显示重来按钮");
                // 新显示的 UI 需经过一帧完成 Graphic 注册，再验证真实射线。
                yield return null;
                Click("LoopEndRestart"); Click("LoopEndRestart"); Click("LoopEndRestart");
                Check((int)Field(narrative, "restartClicks") == 3 && !Button("LoopEndRestart").interactable
                    && Button("LoopEndRestart").GetComponentInChildren<Text>(true).text == "已经重来过",
                    "三次重来不重置场景，第三次按钮变灰");
                Check(!Find<DialoguePresenter>().IsRunning && LoopState.Phase == GamePhase.LoopEnd,
                    "重复点击不会跳过三秒冻结");
                Capture("Logs/Integration-LoopFreeze.png");
            }
            yield return Until(() => Find<DialoguePresenter>().IsRunning, "冻结后进入黑屏独白",
                manager.Settings.loopEndTimeoutSeconds + manager.Settings.loopEndFreezeSeconds + 5);
            var dialogue = Find<DialoguePresenter>();
            Check(LoopState.InputLocked && !Button("LoopEndLine").gameObject.activeInHierarchy
                && !Button("LoopEndRestart").gameObject.activeInHierarchy
                && Mathf.Approximately(((CanvasGroup)Field(narrative, "shade")).alpha, 1),
                "黑屏独白锁定物件输入并隐藏旧循环按钮");
            Capture("Logs/Integration-Awareness.png");
            for (int i = 0; i < 6; i++) { Click("NextLine"); yield return null; }
            yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Mirror);
            Check(scenes.Count == 3 && scenes[0] == SceneId.Recording
                && scenes[1] == SceneId.StageClose && scenes[2] == SceneId.Mirror,
                "完整衔接顺序严格为 07→05→07→02");
            Check(LoopState.CurrentLoop == 2 && !LoopState.InputLocked && LoopState.CanUse(ObjectId.Mirror)
                && LoopState.OldActionCount == oldCount && LoopState.NewActionCount == 0
                && LoopState.ProgressLightCount == 0 && !LoopState.CanEnterStage,
                "独白结束进入可操作的二周目，保留旧痕迹并从零项新操作开始");
            for (int i = 0; i < 5; i++)
                Check(LoopState.GetCurrentLoopOldActionCount((ObjectId)i) == 0, "完整衔接清空本周旧计数：" + (ObjectId)i);
            Capture("Logs/Integration-SecondLoop.png");
        }
        finally { manager.SceneReady -= onScene; }
    }
    private static IEnumerator Scenario()
    {
        ValidatePureState();
        yield return Ready(GamePhase.Menu, SceneId.StageWide);
        Click("PrimaryAction"); yield return Ready(GamePhase.Prologue, SceneId.StageWide);
        Click("PrimaryAction");
        yield return Until(() => Find<DialoguePresenter>().IsRunning, "开场字幕");
        var dialogue = Find<DialoguePresenter>();
        for (int i = 0; i < 6; i++) Click("NextLine");
        yield return Ready(GamePhase.Preparation, SceneId.Mirror);
        yield return MirrorOld(); yield return MirrorOld(); yield return MirrorOld();
        Check(LoopState.GetOldActionCount(ObjectId.Mirror) == 3, "一周目镜子三次无双重计数");
        Click("PrimaryAction"); yield return Ready(GamePhase.Preparation, SceneId.Script);
        var book = Find<ScriptBookInteraction>();
        Check(!Mark(book, true), "反向划线不计成功");
        Check(Mark(book) && Mark(book) && !Mark(book), "可见高亮最多三层");
        book.EraseTopHighlight(); Check(Mark(book), "擦除后可继续累计第三次划线");
        Check(LoopState.GetOldActionCount(ObjectId.Script) == 3, "擦除不清累计划线次数");
        int layers = (int)Field(book, "visibleLayers");
        GameManager.Instance.SetDialogueInputLocked(true);
        book.EraseTopHighlight(); Check((int)Field(book, "visibleLayers") == layers && !Mark(book), "字幕锁阻止擦除与划线");
        GameManager.Instance.SetDialogueInputLocked(false);
        book.OpenPageCorner(); yield return Ready(GamePhase.Preparation, SceneId.Metronome);
        var metro = Find<MetronomeInteraction>(); var slider = metro.GetComponent<Slider>();
        for (int i = 0; i < 3; i++)
        { metro.OnPointerDown(Pointer(Vector2.zero)); slider.value = 90 + i * 10; metro.OnPointerUp(Pointer(Vector2.zero)); }
        Check(LoopState.GetOldActionCount(ObjectId.Metronome) == 3, "节拍器旧调整上报");
        Click("PrimaryAction"); yield return Ready(GamePhase.Preparation, SceneId.Recording);
        for (int i = 0; i < 6; i++) Click("RecordButton");
        Check(LoopState.GetOldActionCount(ObjectId.Microphone) == 3, "麦克风开始停止三次上报");
        Click("PrimaryAction"); yield return Ready(GamePhase.Preparation, SceneId.Lighting);
        var lighting = Find<LightingInteraction>();
        Check(((Slider)Field(lighting, "positionSlider")).value < -0.12f, "一周目光束从偏左开始");
        lighting.OpenLight();
        Check(LoopState.GetOldActionCount(ObjectId.Spotlight) == 0, "偏左时不能直接开灯");
        lighting.MoveLight(0);
        ((Slider)Field(lighting, "positionSlider")).SetValueWithoutNotify(0);
        lighting.OpenLight();
        Check(LoopState.GetOldActionCount(ObjectId.Spotlight) == 1, "灯光旧操作上报");
        Click("PrimaryAction"); yield return Ready(GamePhase.KeywordFailure, SceneId.StageClose);
        Capture("Logs/Integration-Keywords.png");
        yield return CompleteInterlude(true);
        Check(LoopState.GetOldActionCount(ObjectId.Script) == 3
            && LoopState.GetOldActionCount(ObjectId.Microphone) == 3 && LoopState.ReplayCount == 4,
            "完整衔接保留旧划线与录制，回放次数独立记录");
        var mirror = Find<MirrorInteraction>();
        Check(mirror.currentLoop == 2, "镜子同步正式二周目");
        Vector3 mirrorOrigin = (Vector3)Field(mirror, "reflectionStartPosition");
        int mirrorOld = LoopState.GetOldActionCount(ObjectId.Mirror);
        Set(mirror, "pressed", true); Call(mirror, "OnMouseUp");
        Call(mirror, "FirstLoopInteraction"); yield return Pause(0.4f);
        Check(LoopState.GetOldActionCount(ObjectId.Mirror) == mirrorOld && !LoopState.MirrorCompleted, "原版镜子二周目点击不执行旧检查");
        Check(((Text)Field(Find<SceneHud>(), "hint")).text.Contains("向左拖"), "镜子先显示拖动提示");
        mirror.reflectionView.position = mirrorOrigin + Vector3.left * mirror.dragDistance;
        Set(mirror, "pressed", true); Call(mirror, "OnMouseUp");
        Check(LoopState.MirrorCompleted && LoopState.NewActionCount == 1 && LoopState.ProgressLightCount == 1
            && !LoopState.CanEnterStage, "镜子完成计一项、亮一格，单项不能上场");
        Set(mirror, "pressed", true); Call(mirror, "OnMouseUp");
        Check(LoopState.NewActionCount == 1 && ((Text)Field(Find<SceneHud>(), "hint")).text.Contains("1 / 5"),
            "镜子重复完成不刷分，HUD 同步五项进度");
        Navigate(SceneId.Script); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Script);
        book = Find<ScriptBookInteraction>(); Check((int)Field(book, "visibleLayers") == 3, "二周目保留高亮痕迹");
        Check(((Text)Field(Find<SceneHud>(), "hint")).text.Contains("翻页"), "台词本先显示翻页拖词条提示");
        book.OpenPageCorner(); yield return null;
        Capture("Logs/Integration-ScriptSecondLoop.png");
        var cards = Object.FindObjectsOfType<ScriptWordCard>();
        Check(cards.Length == 3, "二周目词条面板按阶段激活");
        var card = cards[0];
        var rect = card.GetComponent<RectTransform>(); var drop = (RectTransform)Field(card, "dropArea");
        var start = RectTransformUtility.WorldToScreenPoint(null, rect.position);
        card.OnBeginDrag(Pointer(start)); card.OnEndDrag(Pointer(new Vector2(-10000, -10000)));
        Check(!LoopState.ScriptNewAction, "词条放错位置不完成");
        card.OnBeginDrag(Pointer(start));
        card.OnEndDrag(Pointer(RectTransformUtility.WorldToScreenPoint(null, drop.TransformPoint(drop.rect.center))));
        Check(LoopState.ScriptNewAction && LoopState.NewActionCount == 2, "任一词条落在页边即上报");
        card.OnBeginDrag(Pointer(start)); card.OnEndDrag(Pointer(start));
        Check(LoopState.NewActionCount == 2 && !LoopState.CanEnterStage
            && !Button("PrimaryAction").interactable, "镜子加词条只有两项，上场按钮仍锁定");
        Navigate(SceneId.Metronome); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Metronome);
        metro = Find<MetronomeInteraction>(); Check(metro.GetComponent<Slider>().value == 110, "BPM 跨周目恢复");
        Check(!(bool)Field(metro, "playing") && ((Text)Field(Find<SceneHud>(), "hint")).text.Contains("先点击停止"), "节拍器原版二周目默认不播放且先给停止长按提示");
        int beforeAdjust = LoopState.OldActionCount;
        metro.OnPointerDown(Pointer(Vector2.zero)); metro.GetComponent<Slider>().value = 120; metro.OnPointerUp(Pointer(Vector2.zero));
        Check((bool)Field(metro, "playing") && LoopState.OldActionCount == beforeAdjust, "原版二周目调速只播放节拍，不报告旧完成");
        metro.StopMetronome(); metro.BeginHold(); yield return Pause(0.5f); metro.CancelHold();
        Check(!LoopState.MetronomeStopped, "节拍器不足两秒不完成");
        metro.BeginHold(); yield return Until(() => LoopState.MetronomeStopped, "停止后长按两秒", 4);
        Check(LoopState.NewActionCount == 3 && LoopState.ProgressLightCount == 3 && LoopState.CanEnterStage
            && Button("PrimaryAction").interactable, "镜子、词条、节拍器三项完成即开放舞台入口");
        Navigate(SceneId.Recording); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Recording);
        var hold = Find<RecordingHoldInteraction>();
        Check(!Button("RecordButton").gameObject.activeInHierarchy
            && Hits(((GameObject)Field(hold, "continueHoldArea")).GetComponent<RectTransform>()), "原版二周目隐藏录音按钮，只显示可命中的长按区");
        Capture("Logs/Integration-MicrophoneSecondLoop.png");
        Check(((Text)Field(Find<SceneHud>(), "hint")).text.Contains("4秒"), "录音先显示四秒长按和停顿提示");
        int beforeReplay = LoopState.OldActionCount; Find<RecordingInteraction>().ToggleRecording();
        Check(LoopState.OldActionCount == beforeReplay, "二周目不启用旧录音回放入口");
        foreach (var nav in (Button[])Field(Find<SceneHud>(), "navigation"))
            if (nav.interactable) Check(Hits(nav.GetComponent<RectTransform>()), "录音页导航可命中：" + nav.name);
        hold.BeginHold(); yield return Pause(1.4f); hold.ReleaseHold();
        float progress = LoopState.ReadNumber(ObjectId.Microphone, "hold.progress");
        Check(progress > 0 && progress < 1 && !LoopState.MicContinueAction, "麦克风松手保留中途进度");
        hold.BeginHold(); Navigate(SceneId.Lighting);
        yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Lighting);
        float saved = LoopState.ReadNumber(ObjectId.Microphone, "hold.progress"); yield return Pause(0.2f);
        Check(Mathf.Approximately(saved, LoopState.ReadNumber(ObjectId.Microphone, "hold.progress")), "转场取消麦克风按压，不在后台继续计时");
        Navigate(SceneId.Recording); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Recording);
        hold = Find<RecordingHoldInteraction>();
        Check(Mathf.Abs((float)Field(hold, "elapsed") / 4 - saved) < 0.01f, "麦克风离页返回恢复进度");
        hold.BeginHold(); yield return Until(() => LoopState.MicContinueAction, "麦克风续接完成", 5);
        Check(LoopState.NewActionCount == 4 && LoopState.ProgressLightCount == 3 && LoopState.CanEnterStage, "第四项完成保持三格灯和舞台入口可用");
        Navigate(SceneId.Lighting); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Lighting);
        lighting = Find<LightingInteraction>(); var beam = (RectTransform)Field(lighting, "lightBeam");
        Check(!((Slider)Field(lighting, "positionSlider")).gameObject.activeInHierarchy
            && !((Button)Field(lighting, "lightSwitch")).gameObject.activeInHierarchy
            && Mathf.Approximately(beam.rect.width, 100)
            && Mathf.Approximately(((Image)Field(lighting, "stageShade")).color.a, 0.65f), "原版二周目灯光隐藏旧控件并从窄光束和暗场开始");
        Check(((Text)Field(Find<SceneHud>(), "hint")).text.Contains("边缘"), "灯光先显示两侧边缘拖动提示");
        Capture("Logs/Integration-LightingSecondLoop.png");
        var parent = (RectTransform)beam.parent;
        var left = (GameObject)Field(lighting, "leftBeamHandle");
        var right = (GameObject)Field(lighting, "beamHandle");
        Check(Hits((RectTransform)left.transform) && Hits((RectTransform)right.transform), "光束两侧透明拖动区均可命中");
        var leftPoint = RectTransformUtility.WorldToScreenPoint(null, parent.TransformPoint(new Vector3(beam.localPosition.x - 83, beam.localPosition.y, 0)));
        lighting.ExpandBeam(Pointer(leftPoint));
        Check(beam.rect.width > 260 && !LoopState.SpotlightWidened, "向左小幅外拉即可扩大光束");
        var point = RectTransformUtility.WorldToScreenPoint(null, parent.TransformPoint(new Vector3(beam.localPosition.x + 260, beam.localPosition.y, 0)));
        lighting.ExpandBeam(Pointer(point)); lighting.ExpandBeam(Pointer(point));
        Check(LoopState.SpotlightWidened && LoopState.NewActionCount == 5 && LoopState.ProgressLightCount == 3, "五项全完成仍只显示三灯，重复完成幂等");
        lighting.OpenLight(); lighting.MoveLight(1);
        Check(Mathf.Approximately(beam.rect.width, 520) && Mathf.Approximately(((Image)Field(lighting, "stageShade")).color.a, 0.08f), "二周目完成后旧开灯及调位置不能改变光束");
        Navigate(SceneId.Script); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Script);
        Check(LoopState.ScriptNewAction && LoopState.ReadNumber(ObjectId.Script, "script.word") > 0, "词条返回仍保留");
        Navigate(SceneId.Metronome); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Metronome);
        Check(!Find<MetronomeInteraction>().GetComponent<Slider>().interactable && LoopState.MetronomeStopped, "返回节拍器不会自动重启");
        Navigate(SceneId.Lighting); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Lighting);
        Check(Mathf.Abs(((RectTransform)Field(Find<LightingInteraction>(), "lightBeam")).rect.width - 520) < 1, "返回灯光恢复扩大范围");
        Navigate(SceneId.StageClose); yield return Ready(GamePhase.Performance, SceneId.StageClose);
        // A3 剧情不在本轮范围：经合法阶段 API 到达结尾，仅验证只读约束。
        Check(GameManager.Instance.RequestPhase(GamePhase.PerformanceChoice), "合法演出选择阶段"); yield return Ready(GamePhase.PerformanceChoice, SceneId.StageClose);
        GameManager.Instance.ContinuePerformance(); yield return Ready(GamePhase.PerformanceContinue, SceneId.StageClose);
        Check(GameManager.Instance.RequestPhase(GamePhase.CurtainCall), "合法谢幕阶段"); yield return Ready(GamePhase.CurtainCall, SceneId.StageWide);
        Check(GameManager.Instance.RequestPhase(GamePhase.EndingExplore), "合法结尾阶段"); yield return Ready(GamePhase.EndingExplore, SceneId.Mirror);
        int totalOld = LoopState.OldActionCount;
        Call(Find<MirrorInteraction>(), "FirstLoopInteraction"); yield return Pause(1);
        Check(totalOld == LoopState.OldActionCount, "结尾镜子拒绝操作");
        Navigate(SceneId.Script); yield return Ready(GamePhase.EndingExplore, SceneId.Script);
        book = Find<ScriptBookInteraction>(); layers = (int)Field(book, "visibleLayers"); book.EraseTopHighlight();
        Check((int)Field(book, "visibleLayers") == layers && !Mark(book), "结尾台词本只读，痕迹保留");
        Navigate(SceneId.Recording); yield return Ready(GamePhase.EndingExplore, SceneId.Recording);
        hold = Find<RecordingHoldInteraction>(); float elapsed = (float)Field(hold, "elapsed");
        Find<RecordingInteraction>().ToggleRecording(); hold.BeginHold(); yield return Pause(0.2f);
        Check(!Button("RecordButton").interactable && (float)Field(hold, "elapsed") == elapsed, "结尾录音保留且不能录制或长按");
        Navigate(SceneId.Lighting); yield return Ready(GamePhase.EndingExplore, SceneId.Lighting);
        lighting = Find<LightingInteraction>(); beam = (RectTransform)Field(lighting, "lightBeam"); float width = beam.rect.width;
        lighting.OpenLight(); lighting.MoveLight(1); lighting.ExpandBeam(Pointer(point));
        Check(beam.rect.width == width && totalOld == LoopState.OldActionCount, "结尾灯光只读");
        Capture("Logs/Integration-ReadOnlyLighting.png");
        GameManager.Instance.ReturnToMenu(); yield return Ready(GamePhase.Menu, SceneId.StageWide);
        Check(LoopState.NewActionCount == 0 && LoopState.OldActionCount == 0 && LoopState.ReplayCount == 0, "返回菜单清空本次运行");
    }
    private static IEnumerator Boundaries()
    {
        yield return Ready(GamePhase.Menu, SceneId.StageWide);
        Check(GameManager.Instance.StartScenePreview(), "进入独立预览");
        yield return Until(() => !GameManager.Instance.IsBusy && GameManager.Instance.IsScenePreview, "预览入口");
        Check(GameManager.Instance.RequestPreviewStep(1), "预览镜子");
        yield return Until(() => !GameManager.Instance.IsBusy && GameManager.Instance.PreviewScene == SceneId.Mirror, "预览镜子就绪");
        yield return null; yield return null;
        Call(Find<MirrorInteraction>(), "FirstLoopInteraction"); yield return Pause(1);
        Check(LoopState.OldActionCount == 0, "预览禁止镜子局部操作及完成上报");
        Check(GameManager.Instance.RequestPreviewStep(1), "预览台词本");
        yield return Until(() => !GameManager.Instance.IsBusy && GameManager.Instance.PreviewScene == SceneId.Script, "预览台词本就绪");
        yield return null; yield return null;
        Check(!Mark(Find<ScriptBookInteraction>()), "预览禁止划线");
        GameManager.Instance.ReturnToMenu(); yield return Ready(GamePhase.Menu, SceneId.StageWide);
        var originalSettings = GameManager.Instance.Settings;
        var testSettings = Object.Instantiate(originalSettings);
        testSettings.skipFirstLoopInterlude = true;
        testSettings.keywordBlankSeconds = 30f; testSettings.replayTimeoutSeconds = 30f;
        testSettings.loopEndTimeoutSeconds = 30f; testSettings.loopEndFreezeSeconds = 30f;
        Set(GameManager.Instance, "settings", testSettings);
        // 延长旧衔接计时，验证直达路线不依赖这些等待；不修改 CFG_Flow 资产。
        GameManager.Instance.StartNewGame(); yield return Ready(GamePhase.Prologue, SceneId.StageWide);
        Check(GameManager.Instance.RequestPhase(GamePhase.Preparation), "边界测试合法进入准备区");
        yield return Ready(GamePhase.Preparation, SceneId.Mirror);
        yield return MirrorOld(); yield return MirrorOld(); yield return MirrorOld();
        Navigate(SceneId.Script); yield return Ready(GamePhase.Preparation, SceneId.Script);
        var book = Find<ScriptBookInteraction>();
        Check(Mark(book) && Mark(book), "边界路径真实划线"); book.EraseTopHighlight(); Check(Mark(book), "边界路径第三次划线");
        Navigate(SceneId.Metronome); yield return Ready(GamePhase.Preparation, SceneId.Metronome);
        Navigate(SceneId.Recording); yield return Ready(GamePhase.Preparation, SceneId.Recording);
        Navigate(SceneId.Lighting); yield return Ready(GamePhase.Preparation, SceneId.Lighting);
        Navigate(SceneId.StageClose); yield return Ready(GamePhase.KeywordFailure, SceneId.StageClose);
        yield return CompleteKeywordsDirectly();
        Navigate(SceneId.Recording); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Recording);
        var hold = Find<RecordingHoldInteraction>(); hold.BeginHold(); yield return Pause(0.4f);
        float before = LoopState.ReadNumber(ObjectId.Microphone, "hold.progress");
        var presenter = Find<DialoguePresenter>(); presenter.Show("test.lock", "内心", new[] { "输入锁测试" });
        yield return Pause(0.3f);
        Check(!((bool)Field(hold, "holding")) && Mathf.Approximately(before, LoopState.ReadNumber(ObjectId.Microphone, "hold.progress")), "字幕取消按压并保留进度");
        Check(!Button("RecordButton").interactable, "字幕期间旧录音按钮禁用");
        Check(Hits(Button("NextLine").GetComponent<RectTransform>()), "字幕显示期间下一句可命中");
        Capture("Logs/Integration-DialogueInputLock.png");
        Click("NextLine"); presenter.Clear();
        hold.enabled = false; hold.enabled = true;
        Check(Mathf.Abs((float)Field(hold, "elapsed") / 4 - before) < 0.01f, "物件禁用重启保留进度且重新绑定生命周期");
        hold.BeginHold(); yield return Until(() => LoopState.MicContinueAction, "字幕后可续接完成", 6);
        Check(LoopState.NewActionCount == 1 && !LoopState.CanEnterStage, "边界测试不会误开五选三门槛");
        // 本轮只验只读，不实现 A3 剧情；经合法 API 到达结尾。
        Navigate(SceneId.Script); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Script);
        book = Find<ScriptBookInteraction>(); book.OpenPageCorner(); yield return null;
        var card = Find<ScriptWordCard>(); var drop = (RectTransform)Field(card, "dropArea");
        card.OnBeginDrag(Pointer(RectTransformUtility.WorldToScreenPoint(null, card.transform.position)));
        card.OnEndDrag(Pointer(RectTransformUtility.WorldToScreenPoint(null, drop.TransformPoint(drop.rect.center))));
        Navigate(SceneId.Lighting); yield return Ready(GamePhase.SecondLoopPreparation, SceneId.Lighting);
        var lighting = Find<LightingInteraction>(); var beam = (RectTransform)Field(lighting, "lightBeam");
        var parent = (RectTransform)beam.parent;
        lighting.ExpandBeam(Pointer(RectTransformUtility.WorldToScreenPoint(null,
            parent.TransformPoint(new Vector3(beam.localPosition.x + 260, beam.localPosition.y, 0)))));
        Check(LoopState.NewActionCount == 3, "边界路径用真实操作完成另外两项");
        Navigate(SceneId.StageClose); yield return Ready(GamePhase.Performance, SceneId.StageClose);
        GameManager.Instance.RequestPhase(GamePhase.PerformanceChoice); yield return Ready(GamePhase.PerformanceChoice, SceneId.StageClose);
        GameManager.Instance.ContinuePerformance(); yield return Ready(GamePhase.PerformanceContinue, SceneId.StageClose);
        GameManager.Instance.RequestPhase(GamePhase.CurtainCall); yield return Ready(GamePhase.CurtainCall, SceneId.StageWide);
        GameManager.Instance.RequestPhase(GamePhase.EndingExplore); yield return Ready(GamePhase.EndingExplore, SceneId.Mirror);
        Navigate(SceneId.Script); yield return Ready(GamePhase.EndingExplore, SceneId.Script);
        Check(!((Button)Field(Find<ScriptBookInteraction>(), "eraserButton")).interactable, "结尾橡皮按钮视觉禁用");
        Navigate(SceneId.Metronome); yield return Ready(GamePhase.EndingExplore, SceneId.Metronome);
        var metro = Find<MetronomeInteraction>();
        Check(!((GameObject)Field(metro, "stopButton")).activeInHierarchy
            && !metro.GetComponent<Slider>().interactable, "结尾未完成的节拍器也不显示新操作提示");
        Navigate(SceneId.Recording); yield return Ready(GamePhase.EndingExplore, SceneId.Recording);
        Check(!((CanvasGroup)Field(Find<RecordingHoldInteraction>(), "holdInput")).blocksRaycasts, "结尾长按区不再接收射线命中");
        Set(GameManager.Instance, "settings", originalSettings); Object.Destroy(testSettings);
        GameManager.Instance.ReturnToMenu(); yield return Ready(GamePhase.Menu, SceneId.StageWide);
        yield return InterludeWithoutInput();
    }
    private static IEnumerator InterludeWithoutInput()
    {
        var manager = GameManager.Instance;
        var original = manager.Settings;
        var fast = Object.Instantiate(original);
        fast.skipFirstLoopInterlude = false;
        fast.firstLoopRequiredActions = new int[5];
        fast.fadeSeconds = 0.05f; fast.keywordBlankSeconds = 0.05f;
        fast.replayTimeoutSeconds = 1f; fast.loopEndTimeoutSeconds = 1f; fast.loopEndFreezeSeconds = 0.15f;
        Set(manager, "settings", fast);
        try
        {
            manager.StartNewGame(); yield return Ready(GamePhase.Prologue, SceneId.StageWide);
            Check(manager.RequestPhase(GamePhase.Preparation), "无人输入衔接测试进入准备区");
            yield return Ready(GamePhase.Preparation, SceneId.Mirror);
            for (int i = 3; i <= 7; i++)
            {
                Navigate((SceneId)i);
                yield return Ready(i == 7 ? GamePhase.KeywordFailure : GamePhase.Preparation, (SceneId)i);
            }
            yield return CompleteInterlude(false);
        }
        finally { Set(manager, "settings", original); Object.Destroy(fast); }
        manager.ReturnToMenu(); yield return Ready(GamePhase.Menu, SceneId.StageWide);
    }
    private static void ValidatePureState()
    {
        var direct = new RunState(); direct.StartNewGame();
        Check(!direct.TryAdvance(GamePhase.SecondLoopPreparation, true), "直达配置不允许开场跳二周目");
        direct.TryAdvance(GamePhase.Preparation);
        Check(!direct.TryAdvance(GamePhase.SecondLoopPreparation, true), "直达配置不允许准备中跳二周目");
        direct.RegisterOldAction(ObjectId.Mirror); direct.TryWriteNumber(ObjectId.Mirror, "reflection.offset", 0.45f);
        for (int i = 3; i <= 7; i++) direct.TryNavigate((SceneId)i, 0);
        Check(!direct.TryAdvance(GamePhase.SecondLoopPreparation), "未启用直达时保留完整路线校验");
        Check(!direct.TryAdvance(GamePhase.Replay, true), "启用直达时禁止回放分支");
        direct.SetInputLocked(true);
        Check(!direct.TryAdvance(GamePhase.SecondLoopPreparation, true), "锁输入时不能直达换周目");
        direct.SetInputLocked(false);
        Check(direct.TryAdvance(GamePhase.SecondLoopPreparation, true), "关键词阶段允许正式直达二周目");
        Check(direct.CurrentLoop == 2 && direct.CurrentScene == SceneId.Mirror && direct.OldCount(ObjectId.Mirror) == 1
            && direct.CurrentLoopOldCount(ObjectId.Mirror) == 0 && direct.ReadNumber(ObjectId.Mirror, "reflection.offset") == 0.45f,
            "直达与完整路线共用周目初始化和记忆保留");
        int combinations = 0;
        for (int omittedA = 0; omittedA < 4; omittedA++)
        for (int omittedB = omittedA + 1; omittedB < 5; omittedB++)
        {
            string combination = omittedA + "-" + omittedB;
            var s = new RunState(); s.StartNewGame(); s.TryAdvance(GamePhase.Preparation);
            Check(!s.RegisterReplay(), "准备阶段不可伪报回放");
            for (int i = 3; i <= 7; i++) s.TryNavigate((SceneId)i, 0);
            s.TryAdvance(GamePhase.Replay); Check(s.RegisterReplay(), "Replay 可独立报告");
            s.TryAdvance(GamePhase.LoopEnd); s.TryAdvance(GamePhase.SecondLoopPreparation);
            for (int i = 0; i < 5; i++)
            {
                if (i == omittedA || i == omittedB) continue;
                var id = (ObjectId)i;
                s.TryNavigate(SceneCatalog.SceneFor(id), 0);
                Check(s.TryCompleteNewAction(id), "组合完成 " + i + "/排除" + combination);
                Check(!s.TryCompleteNewAction(id), "组合重复完成不计数：" + i + "/" + combination);
                if (s.NewActionCount < 3)
                    Check(!s.CanEnterStage && !s.CanNavigate(SceneId.StageClose, 0), "不足三项不能上场：" + combination);
            }
            Check(s.NewActionCount == 3 && s.CanEnterStage && s.ProgressLightCount == 3
                && s.CanNavigate(SceneId.StageClose, 0), "五选三组合通过：排除" + combination);
            s.SetInputLocked(true);
            Check(!s.TryWriteNumber((ObjectId)((int)s.CurrentScene - 2), "locked", 1)
                && !s.CanEnterStage && !s.CanNavigate(SceneId.StageClose, 0), "输入锁拒绝写入与上场");
            combinations++;
        }
        Check(combinations == 10, "五选三全部十种组合覆盖");
    }
    private static void Capture(string path)
    {
        var camera = Camera.main;
        if (camera == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var canvases = Object.FindObjectsOfType<Canvas>();
        var modes = new RenderMode[canvases.Length]; var cameras = new Camera[canvases.Length]; var distances = new float[canvases.Length];
        var roots = new bool[canvases.Length];
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var rt = new RenderTexture(1920, 1080, 24); var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            // 先读完快照再变更；子 Canvas 的 renderMode 跟随父级，不可逐个写回。
            for (int i = 0; i < canvases.Length; i++)
            {
                roots[i] = canvases[i].isRootCanvas;
                modes[i] = canvases[i].renderMode; cameras[i] = canvases[i].worldCamera; distances[i] = canvases[i].planeDistance;
            }
            for (int i = 0; i < canvases.Length; i++)
                if (roots[i] && modes[i] == RenderMode.ScreenSpaceOverlay)
                { canvases[i].renderMode = RenderMode.ScreenSpaceCamera; canvases[i].worldCamera = camera; canvases[i].planeDistance = 1; }
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
                if (roots[i]) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance = distances[i]; }
            camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
            Object.DestroyImmediate(texture); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
