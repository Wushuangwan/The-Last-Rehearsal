using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>只测七场景预览，不完成任何物件交互。供 batchmode -executeMethod 调用。</summary>
[InitializeOnLoad]
public static class ScenePreviewSmokeTest
{
    private const string Key = "LastRehearsal.ScenePreviewSmoke";
    private static double deadline;
    private static int step;
    private static int expected = 1;
    private static int errors;
    private static int frames;
    static ScenePreviewSmokeTest()
    {
        if (!SessionState.GetBool(Key, false)) return;
        deadline = EditorApplication.timeSinceStartup + 100;
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }
    public static void Run()
    {
        A0Validation.Run();
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/SCN_01_StageWide.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }
    private static void OnLog(string text, string stack, LogType type)
    { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; }
    private static void Require(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }
    private static Button Button(string name)
    {
        foreach (var b in UnityEngine.Object.FindObjectsOfType<Button>(true)) if (b.name == name) return b;
        throw new InvalidOperationException("缺少预览按钮：" + name);
    }
    private static void Click(string name)
    {
        var b = Button(name);
        Require(b.gameObject.activeInHierarchy && b.interactable, "按钮不可操作：" + name);
        b.onClick.Invoke();
    }
    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("预览超时 step=" + step);
            var gm = GameManager.Instance;
            if (gm == null || gm.IsBusy || ++frames < 15) return;
            if (step == 0)
            {
                Require(!gm.IsScenePreview && LoopState.Phase == GamePhase.Menu, "正式菜单初始态");
                Click("ScenePreviewEntry"); step = 1; return;
            }
            if (step == 1)
            {
                Require(gm.IsScenePreview && (int)gm.PreviewScene == expected, "预览场景编号");
                Require(SceneManager.GetActiveScene().name == SceneCatalog.Name((SceneId)expected), "实际加载场景名");
                Require(LoopState.NewActionCount == 0 && LoopState.OldActionCount == 0 && LoopState.CurrentLoop == 1 && LoopState.Phase == GamePhase.Menu, "预览污染了正式状态");
                Require(!LoopState.CanInteract && !LoopState.RegisterOldAction(ObjectId.Mirror) && !LoopState.TryCompleteNewAction(ObjectId.Script), "预览不应接收交互报告");
                Require(!gm.RequestPhase(GamePhase.Preparation) && !gm.RequestNavigate(SceneId.StageClose), "预览不应走正式路由");
                Require(!gm.RequestPreviewStep(0) && !gm.RequestPreviewStep(2), "预览非法步长未拒绝");
                var sprite = UnityEngine.Object.FindObjectOfType<SceneBackground>().GetComponent<SpriteRenderer>().sprite;
                Require(sprite != null && sprite.name == "ART_BG_Sketch_" + SceneCatalog.Name((SceneId)expected).Substring(4), "草图背景顺序错误");
                Require(sprite.rect.width == 1920 && sprite.rect.height == 1080, "背景规格错误");
                if (expected == 1) Require(!Button("ScenePreviewPrevious").interactable && !gm.RequestPreviewStep(-1), "第一场景不能再后退");
                if (expected < 7) { Click("PrimaryAction"); expected++; return; }
                Require(!gm.RequestPreviewStep(1), "第七场景不能越界");
                Click("ScenePreviewPrevious"); step = 2; return;
            }
            if (step == 2)
            {
                Require(gm.PreviewScene == SceneId.Lighting, "上一页未返回06");
                Click("PrimaryAction"); step = 3; return;
            }
            if (step == 3)
            {
                Require(gm.PreviewScene == SceneId.StageClose, "下一页未回07");
                Click("PrimaryAction"); step = 4; return;
            }
            if (step == 4)
            {
                Require(!gm.IsScenePreview && LoopState.Phase == GamePhase.Menu, "预览结束未返回菜单");
                Require(!gm.RequestPreviewStep(1), "正式模式不可调用预览步进");
                Click("PrimaryAction"); step = 5; return;
            }
            Require(LoopState.Phase == GamePhase.Prologue && !gm.IsScenePreview, "正式开场被预览污染");
            Require(errors == 0, "运行出现异常");
            File.WriteAllText("Docs/七场景预览验证记录.md", "# 七场景预览验证记录\n\nUnity Play Mode 自动调用公共按钮事件通过：01→02→03→04→05→06→07，上一页回06，再到07，结束返回菜单，仍能开始正式开场。\n\n- 七张 Sprite 依次对应草图，均为1920×1080。\n- 不报告操作次数，不标记新完成，不切换周目；预览期间拒绝正式路由和交互上报。\n- 首尾越界与非法步长被拒绝。\n- 本次未捕获 Error/Exception/Assert。\n\n范围：只验证场景预览、资源引用和状态隔离，不代表物件交互/双周目剧情完成；不是鼠标命中测试。\n");
            Debug.Log("SEVEN_SCENE_PREVIEW_PASS"); Finish(0);
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
    private static void Finish(int code)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        EditorApplication.Exit(code);
    }
}
