using System;

public enum SceneId { StageWide = 1, Mirror, Script, Metronome, Recording, Lighting, StageClose }
public enum ObjectId { Mirror, Script, Metronome, Microphone, Spotlight }
public enum GamePhase
{
    Menu, Prologue, Preparation, KeywordFailure, Replay, LoopEnd,
    SecondLoopPreparation, Performance, PerformanceChoice, PerformanceContinue,
    CurtainCall, EndingExplore, FinalText
}

public static class SceneCatalog
{
    public static string Name(SceneId id)
    {
        switch (id)
        {
            case SceneId.StageWide: return "SCN_01_StageWide";
            case SceneId.Mirror: return "SCN_02_Mirror";
            case SceneId.Script: return "SCN_03_Script";
            case SceneId.Metronome: return "SCN_04_Metronome";
            case SceneId.Recording: return "SCN_05_Recording";
            case SceneId.Lighting: return "SCN_06_Lighting";
            case SceneId.StageClose: return "SCN_07_StageClose";
            default: throw new ArgumentOutOfRangeException(nameof(id));
        }
    }

    public static string Label(SceneId id)
    {
        string[] labels = { "舞台全景", "化妆镜", "台词本", "节拍器", "录音电脑", "灯光控制台", "舞台近景" };
        return IsValid(id) ? labels[(int)id - 1] : "未知场景";
    }

    public static bool IsValid(SceneId id) => (int)id >= 1 && (int)id <= 7;
    public static bool IsObjectScene(SceneId id) => (int)id >= 2 && (int)id <= 6;
    public static SceneId SceneFor(ObjectId id) => (SceneId)((int)id + 2);
    public static bool TryFromName(string name, out SceneId id)
    {
        for (int i = 1; i <= 7; i++)
            if (Name((SceneId)i) == name) { id = (SceneId)i; return true; }
        id = default;
        return false;
    }
}
