using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>在真实 Play Mode 驱动公共 Button/字幕并加载场景；不生成物件进度或修改正式场景。</summary>
[InitializeOnLoad]
public static class A1SmokeTest
{
    private const string Key = "LastRehearsal.A1Smoke";
    private static int step;
    private static double deadline;
    private static double lineFinishedAt;
    private static int clicks;
    private static int frames;
    private static int errors;
    private static bool stopped;
    static A1SmokeTest()
    {
        if (SessionState.GetBool(Key, false))
        {
            deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }
    }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/SCN_01_StageWide.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }
    private static void OnLog(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
    }
    private static Button Find(string name)
    {
        foreach (var b in UnityEngine.Object.FindObjectsOfType<Button>(true)) if (b.name == name) return b;
        throw new InvalidOperationException("找不到按钮 " + name);
    }
    private static void Click(string name)
    {
        var button = Find(name);
        if (!button.gameObject.activeInHierarchy || !button.interactable) throw new InvalidOperationException("按钮不可操作 " + name);
        button.onClick.Invoke();
    }
    private static void Require(bool value, string label)
    { if (!value) throw new InvalidOperationException(label); }
    private static void Capture(string path)
    {
        var camera = Camera.main;
        var canvas = UnityEngine.Object.FindObjectOfType<Canvas>();
        var previousTarget = camera.targetTexture;
        var previousMode = canvas.renderMode;
        var previousCamera = canvas.worldCamera;
        var previousDistance = canvas.planeDistance;
        var previousActive = RenderTexture.active;
        var rt = new RenderTexture(1920, 1080, 24);
        var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            UnityEngine.Object.FindObjectOfType<SceneBackground>().SendMessage("FitToCamera");
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = previousMode; canvas.worldCamera = previousCamera; canvas.planeDistance = previousDistance;
            camera.targetTexture = previousTarget; RenderTexture.active = previousActive;
            UnityEngine.Object.DestroyImmediate(image); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
    }
    private static void Tick()
    {
        if (!EditorApplication.isPlaying || stopped) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("A1 Play Mode 超时，step=" + step);
            var gm = GameManager.Instance;
            if (gm == null || gm.IsBusy) return;
            switch (step)
            {
                case 0:
                    if (++frames < 10) return;
                    Require(LoopState.Phase == GamePhase.Menu, "不是菜单初始态");
                    Require(UnityEngine.Object.FindObjectsOfType<GameManager>().Length == 1, "GameManager 重复");
                    Capture("Logs/A1-Menu.png");
                    step++; break;
                case 1:
                    Click("PrimaryAction"); step++; break;
                case 2:
                    Require(LoopState.Phase == GamePhase.Prologue, "未进入 Prologue");
                    Click("PrimaryAction"); step++; break;
                case 3:
                    var dialogue = UnityEngine.Object.FindObjectOfType<DialoguePresenter>();
                    if (dialogue == null || !dialogue.IsRunning) return;
                    Require(LoopState.InputLocked, "字幕期间未锁物件输入");
                    Capture("Logs/A1-Dialogue.png");
                    step++; break;
                case 4:
                    Click("NextLine"); clicks++;
                    if (clicks == 6)
                    {
                        Require(!Find("NextLine").gameObject.activeInHierarchy, "第七句没有停止点击");
                        lineFinishedAt = EditorApplication.timeSinceStartup;
                        step++;
                    }
                    break;
                case 5:
                    if (SceneManager.GetActiveScene().name != "SCN_02_Mirror") return;
                    Require(EditorApplication.timeSinceStartup - lineFinishedAt >= 2, "忘词后未等待两秒");
                    Require(LoopState.Phase == GamePhase.Preparation && !LoopState.InputLocked, "镜子页阶段/解锁错误");
                    Require(!Find("PrimaryAction").interactable, "未接镜子操作却已放行");
                    Require(LoopState.OldActionCount == 0, "开场伪造了物件进度");
                    Require(UnityEngine.Object.FindObjectsOfType<GameManager>().Length == 1 && UnityEngine.Object.FindObjectsOfType<AudioManager>().Length == 1, "跨场景持久单例重复");
                    Require(!LoopState.TryCompleteNewAction(ObjectId.Mirror), "一周目镜子误记新完成");
                    Capture("Logs/A1-Mirror.png");
                    step++; break;
                case 6:
                    Click("Menu"); step++; break;
                case 7:
                    Require(LoopState.Phase == GamePhase.Menu && LoopState.OldActionCount == 0, "返回菜单未重置");
                    Require(UnityEngine.Object.FindObjectsOfType<GameManager>().Length == 1, "回菜单单例重复");
                    Require(errors == 0, "Play Mode 出现错误/异常：" + errors);
                    SessionState.SetBool(Key, false);
                    stopped = true;
                    File.WriteAllText("Docs/A1运行验证记录.md", "# A1 运行验证记录\n\n在 Unity 2022.3.62f3c1 的真实 Play Mode 自动驱动公共按钮，运行通过：\n\n- 菜单 → 开场 → 开灯 → 七句字幕。\n- 第七句禁继续，等待至少两秒后淡出进入镜子页。\n- 物件输入锁生效，转场后解锁。\n- 镜子无交互报告时，下一页保持禁用；旧次数仍为零。\n- 跨场景 GameManager/AudioManager 各一个。\n- 返回菜单清空状态。\n- 本次运行未捕获 Error/Exception/Assert。\n\n离屏渲染图片（将同一 Canvas 临时设为 ScreenSpaceCamera，使用 Unity 相机渲染）位于本机忽略目录 Logs/A1-{Menu,Dialogue,Mirror}.png。此自动测试调用按钮事件，未验证鼠标命中或 B 的真实物件输入。\n", new System.Text.UTF8Encoding(false));
                    Debug.Log("A1_SMOKE_PASS");
                    EditorApplication.Exit(0);
                    break;
            }
        }
        catch (Exception e)
        {
            SessionState.SetBool(Key, false); stopped = true;
            Debug.LogException(e); EditorApplication.Exit(1);
        }
    }
}


