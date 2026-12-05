using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>无额外测试依赖的批量断言：纯状态与真实 Unity 场景/Prefab 引用检查。</summary>
public static class A0Validation
{
    private static readonly List<string> checks = new List<string>();
    private static void Check(bool value, string label)
    {
        if (!value) throw new InvalidOperationException("A0 验证失败：" + label);
        checks.Add("- [x] " + label);
    }
    [MenuItem("最后一遍排练/A0/验证状态与场景")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        checks.Clear();
        ValidateState();
        ValidateAssets();
        Directory.CreateDirectory("Docs");
        File.WriteAllText("Docs/A0自动验证记录.md", "# A0 自动验证记录\n\n由 Unity 2022.3 编辑器执行 A0Validation.Run 生成。\n\n" + string.Join("\n", checks) +
            "\n\n边界：此记录不代表物件交互、A2/A3 演出、双机协作或发布构建已完成。\n", new System.Text.UTF8Encoding(false));
        Debug.Log($"A0_VALIDATION_PASS: {checks.Count} 项断言通过。");
    }
    private static RunState Preparation()
    {
        var s = new RunState(); s.StartNewGame(); s.TryAdvance(GamePhase.Preparation); return s;
    }
    private static RunState SecondLoop()
    {
        var s = Preparation();
        for (int i = 3; i <= 7; i++) s.TryNavigate((SceneId)i, 0);
        s.TryAdvance(GamePhase.Replay); s.TryAdvance(GamePhase.LoopEnd); s.TryAdvance(GamePhase.SecondLoopPreparation);
        return s;
    }
    private static void ValidateState()
    {
        var s = new RunState();
        Check(s.Phase == GamePhase.Menu && s.CurrentScene == SceneId.StageWide && s.NewActionCount == 0, "初始菜单与空状态");
        Check(!s.RegisterOldAction(ObjectId.Mirror) && !s.TryCompleteNewAction(ObjectId.Mirror), "菜单不可报告物件完成");
        Check(s.StartNewGame() && s.Phase == GamePhase.Prologue && !s.CanEnterStage, "新游戏从开场开始，不准周目一直接上台");
        Check(!s.TryNavigate(SceneId.StageClose, 0) && !s.TryAdvance(GamePhase.Replay), "非法跳场景和跳阶段均拒绝");
        Check(s.TryAdvance(GamePhase.Preparation), "开场只能进入镜子准备");
        Check(!s.TryCompleteNewAction(ObjectId.Mirror), "一周目拒绝新交互完成");
        Check(!s.RegisterOldAction(ObjectId.Script), "跨页回调不能完成另一物件");
        s.SetInputLocked(true);
        Check(!s.RegisterOldAction(ObjectId.Mirror) && !s.TryNavigate(SceneId.Script, 0), "锁输入期间拒绝上报与导航");
        s.SetInputLocked(false);
        s.RegisterOldAction(ObjectId.Mirror); s.RegisterOldAction(ObjectId.Mirror);
        Check(!s.TryNavigate(SceneId.Script, 3), "镜子不足三次不放行");
        s.RegisterOldAction(ObjectId.Mirror);
        Check(s.TryWriteNumber(ObjectId.Mirror, "reflection.offset", 0.45f), "物件表现数值可写入");
        Check(!s.TryWriteNumber(ObjectId.Mirror, "invalid", float.NaN), "拒绝非有限表现数值");
        Check(s.TryNavigate(SceneId.Script, 3), "镜子三次可导航本子");
        s.RegisterOldAction(ObjectId.Script); s.RegisterOldAction(ObjectId.Script); s.RegisterOldAction(ObjectId.Script);
        s.TryWriteNumber(ObjectId.Script, "highlight.layers", 1);
        Check(s.CurrentLoopOldCount(ObjectId.Script) == 3 && s.ReadNumber(ObjectId.Script, "highlight.layers") == 1, "累计操作与可见层数独立，擦除不清累计次数");
        Check(s.TryNavigate(SceneId.Metronome, 3), "本子累计三次可导航下一页");
        Check(!s.TryNavigate(SceneId.Mirror, 0), "一周目不允许无序逆向导航");
        s.TryNavigate(SceneId.Recording, 0); s.TryNavigate(SceneId.Lighting, 0); s.TryNavigate(SceneId.StageClose, 0);
        Check(s.Phase == GamePhase.KeywordFailure && s.CurrentScene == SceneId.StageClose, "一周目上台进入关键词阶段");
        Check(s.TryAdvance(GamePhase.Replay) && s.CurrentScene == SceneId.Recording && s.Phase == GamePhase.Replay, "同一录音场景明确区分 Replay 阶段");
        Check(!s.RegisterOldAction(ObjectId.Microphone) && !s.TryCompleteNewAction(ObjectId.Microphone), "回放不能误记准备操作");
        s.TryAdvance(GamePhase.LoopEnd); s.TryAdvance(GamePhase.SecondLoopPreparation);
        Check(s.CurrentLoop == 2 && s.OldCount(ObjectId.Mirror) == 3 && s.CurrentLoopOldCount(ObjectId.Mirror) == 0 && s.ReadNumber(ObjectId.Mirror, "reflection.offset") == 0.45f, "换周目保留旧痕迹并清本周计数");
        int events = 0; s.NewActionCompleted += _ => events++;
        Check(s.TryCompleteNewAction(ObjectId.Mirror) && !s.TryCompleteNewAction(ObjectId.Mirror) && events == 1, "新完成幂等，事件仅一次");
        Check(s.NewActionCount == 1 && s.ProgressLightCount == 1 && !s.CanEnterStage, "镜子单独完成计一项并亮一格，不足三项不能上场");
        Check(!s.TryCompleteNewAction((ObjectId)99) && !s.TryNavigate((SceneId)99, 0), "非法枚举安全拒绝");
        Check(s.TryNavigate(SceneId.Recording, 0) && s.TryWriteNumber(ObjectId.Microphone, "hold.progress", 0.4f), "二周目支持无序导航与中断进度");
        s.TryNavigate(SceneId.Mirror, 0); s.TryNavigate(SceneId.Recording, 0);
        Check(s.ReadNumber(ObjectId.Microphone, "hold.progress") == 0.4f, "离开/返回保留中途进度");
        for (int omittedA = 0; omittedA < 4; omittedA++)
        for (int omittedB = omittedA + 1; omittedB < 5; omittedB++)
        {
            string omitted = omittedA + "-" + omittedB;
            var c = SecondLoop();
            for (int i = 0; i < 5; i++)
            {
                if (i == omittedA || i == omittedB) continue;
                c.TryNavigate(SceneCatalog.SceneFor((ObjectId)i), 0);
                Check(c.TryCompleteNewAction((ObjectId)i), $"组合{omitted}：物件{i}首次完成");
                if (c.NewActionCount < 3) Check(!c.CanEnterStage && !c.CanNavigate(SceneId.StageClose, 0), $"组合{omitted}：仅{c.NewActionCount}项不可上场");
            }
            Check(c.NewActionCount == 3 && c.ProgressLightCount == 3 && c.CanEnterStage && c.TryNavigate(SceneId.StageClose, 0), $"五选三组合 {omitted} 可由玩家进入舞台");
            Check(c.TryAdvance(GamePhase.PerformanceChoice) && c.TryAdvance(GamePhase.Performance), $"组合{omitted}：重演阶段合法");
            Check(c.CurrentLoop == 2 && c.NewActionCount == 3 && !c.PerformanceContinue, $"组合{omitted}：重演不清物件进度");
            c.TryAdvance(GamePhase.PerformanceChoice); c.TryAdvance(GamePhase.PerformanceContinue);
            Check(c.PerformanceContinue && c.TryAdvance(GamePhase.CurtainCall) && c.CurrentScene == SceneId.StageWide, $"组合{omitted}：继续后复用全景谢幕");
            c.TryAdvance(GamePhase.EndingExplore);
            Check(!c.RegisterOldAction(ObjectId.Mirror) && !c.TryCompleteNewAction(ObjectId.Mirror) && !c.TryWriteNumber(ObjectId.Mirror, "x", 1), $"组合{omitted}：结尾物件只读");
            Check(c.TryNavigate(SceneId.Script, 0) && !c.TryNavigate(SceneId.StageClose, 0), $"组合{omitted}：结尾浏览不可重新上场");
            Check(c.TryAdvance(GamePhase.FinalText) && c.CurrentScene == SceneId.StageWide, $"组合{omitted}：最终文字不加第八个场景");
            Check(!c.TryAdvance(GamePhase.PerformanceChoice), $"组合{omitted}：结尾不能重复继续选择");
            c.StartNewGame();
            Check(c.CurrentLoop == 1 && c.NewActionCount == 0 && c.OldActionCount == 0 && !c.PerformanceContinue, $"组合{omitted}：新游戏清除全部运行状态");
        }
        var all = SecondLoop();
        for (int i = 0; i < 5; i++) { all.TryNavigate(SceneCatalog.SceneFor((ObjectId)i), 0); all.TryCompleteNewAction((ObjectId)i); }
        Check(all.NewActionCount == 5 && all.ProgressLightCount == 3, "完成五项时依然只亮三格灯");
        Check(!all.CanNavigate(SceneId.StageWide, 0), "二周目准备不能绕过近景演出直去谢幕");
    }
    private static void ValidateAssets()
    {
        var build = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
        Check(build.Length == 7, "构建清单恰好七个内容场景");
        int missing = 0;
        var allScenePaths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Scenes" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        foreach (var path in allScenePaths)
        {
            var scene = EditorSceneManager.OpenScene(path);
            int sceneMissing = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    sceneMissing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            missing += sceneMissing;
            Check(sceneMissing == 0, "Missing Script 扫描：" + Path.GetFileName(path));
            if (!SceneCatalog.TryFromName(scene.name, out var id)) continue;
            Check(build[(int)id - 1].path == path, scene.name + " 构建顺序");
            var hud = UnityEngine.Object.FindObjectOfType<SceneHud>();
            Check(hud != null && hud.GetComponent<Canvas>() != null, scene.name + " 使用真实 Canvas");
            Check(UnityEngine.Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null, scene.name + " EventSystem 已配置");
            Check(UnityEngine.Object.FindObjectOfType<SceneBackground>()?.GetComponent<SpriteRenderer>().sprite != null, scene.name + " 编辑态背景引用");
            var serialized = new SerializedObject(hud);
            foreach (string field in new[] { "heading", "status", "hint", "actionCard", "developmentNote", "primary", "primaryLabel", "menu", "dialogue", "stageShade", "navigationRoot" })
                Check(serialized.FindProperty(field).objectReferenceValue != null, scene.name + " HUD 绑定 " + field);
            Check(hud.GetComponentsInChildren<Button>(true).Length >= 8, scene.name + " 导航与对话按钮齐全");
            Check(UnityEngine.Object.FindObjectOfType<ObjectApiExample>() == null && UnityEngine.Object.FindObjectOfType<SceneShell>() == null, scene.name + " 未挂模拟交互或旧 IMGUI");
        }
        Check(missing == 0, "旧四场景 + 新七场景均未发现持久化 Missing Script");
        var config = AssetDatabase.LoadAssetAtPath<FlowSettings>("Assets/_Project/Resources/CFG_Flow.asset");
        Check(config != null && config.prologueLines.Length == 7 && config.prologueFreezeSeconds == 2, "开场七句与两秒停顿配置");
        Check(config.firstLoopRequiredActions.SequenceEqual(new[] { 3, 3, 0, 0, 0 }), "仅对已明确的镜子、本子设置三次导航门槛");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/SCN_01_StageWide.unity");
    }
}



