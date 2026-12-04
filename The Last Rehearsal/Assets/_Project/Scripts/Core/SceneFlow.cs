using UnityEngine;

/// <summary>仅集中名称与加载预检；物件不直接调用此底层类。</summary>
public static class SceneFlow
{
    // 旧 SceneShell 的编译兼容别名；四个旧文件保留，不进入新版 Build Settings。
    public const string Intro = "SCN_01_StageWide";
    public const string Backstage = "SCN_02_Mirror";
    public const string Stage = "SCN_07_StageClose";
    public const string Exit = "SCN_01_StageWide";
    public static bool IsAvailable(SceneId scene) => SceneCatalog.IsValid(scene) && Application.CanStreamedLevelBeLoaded(SceneCatalog.Name(scene));
    public static void Load(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName)) UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
        else Debug.LogError($"场景未加入 Build Settings：{sceneName}");
    }
}
