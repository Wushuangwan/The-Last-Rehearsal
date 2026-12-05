using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class RecordingInteraction : InteractiveObjectBehaviour
{
    [SerializeField] private Button recordButton;
    [SerializeField] private TMP_Text recordButtonLabel;
    [SerializeField] private GameObject recordIndicator;
    [SerializeField] private GameObject[] waveformLayers = new GameObject[3];
    [SerializeField] private TMP_Text recordingThought;
    [SerializeField] private UnityEvent onOldActionCompleted;
    [SerializeField] private AudioSource replayAudio;
    [SerializeField] private AudioClip firstLoopPlayback;
    protected override ObjectId Id => ObjectId.Microphone;
    public int CompletedReplayCount { get; private set; }
    private static readonly string[] RecordingLines = { "喂？听得到吗？", "再说一次。", "刚才那个停顿不能有。" };
    private static readonly string[] ReplayLines = { "就是这里。", "如果我再听一次，也许能发现问题。", "再听一次。" };
    private static readonly float[] ReplaySpeeds = { 1f, 1.14f, 1.28f };
    private static readonly float[] ReplayLimits = { 3.6f, 3.1f, 2.7f };
    private bool recording;
    private Coroutine replayRoutine;
    private bool PlaybackMode => LoopState.Phase == GamePhase.Replay;
    private AudioClip transitionPlayback;
    private float sourceVolume;
    private void Awake()
    {
        if (replayAudio == null) return;
        transitionPlayback = replayAudio.clip;
        sourceVolume = replayAudio.volume;
    }
    protected override void RestoreState()
    {
        recording = false;
        RefreshWaveforms(); RefreshAvailability();
        if (recordingThought != null && LoopState.Phase == GamePhase.Replay) recordingThought.text = "";
        else if (recordingThought != null && !SecondLoop)
        {
            int takes = Mathf.RoundToInt(Read("recording.takes"));
            recordingThought.text = takes > 0 ? RecordingLines[Mathf.Min(takes - 1, 2)] : "";
        }
    }
    protected override void RefreshAvailability()
    {
        if (recordButton == null) return;
        recordButton.interactable = !SecondLoop && (CanUse || CanReplay) && replayRoutine == null
            && (PlaybackMode || Read("recording.takes") < RecordingLines.Length);
        if (recordIndicator != null) recordIndicator.SetActive(recording);
        if (recordButtonLabel != null && replayRoutine == null)
            recordButtonLabel.text = ReadOnly ? "保留的录音" : PlaybackMode
                ? (LoopState.ReplayCount == 0 ? "播放" : "重播")
                : Read("recording.takes") >= RecordingLines.Length ? "录制完成"
                : recording ? "停止录制" : "开始录制";
    }
    public void ToggleRecording()
    {
        if (SecondLoop || (!CanUse && !CanReplay) || replayRoutine != null) return;
        if (PlaybackMode)
        {
            if (CanReplay ? !LoopState.RegisterReplay() : !ReportOld()) return;
            replayRoutine = StartCoroutine(PlayReplay());
            return;
        }
        if (Read("recording.takes") >= RecordingLines.Length) return;
        if (!recording)
        {
            recording = true;
            if (replayAudio != null && firstLoopPlayback != null)
            {
                replayAudio.clip = AudioManager.Instance != null
                    ? AudioManager.Instance.GetFirstLoopRecording(firstLoopPlayback) : firstLoopPlayback;
                replayAudio.pitch = 1f;
                replayAudio.Play();
            }
            RefreshAvailability();
            return;
        }
        if (!ReportOld()) return;
        recording = false;
        if (replayAudio != null) replayAudio.Stop();
        int takes = LoopState.GetOldActionCount(Id);
        Save("recording.takes", takes);
        if (recordingThought != null) recordingThought.text = RecordingLines[Mathf.Min(takes - 1, 2)];
        RefreshWaveforms(); RefreshAvailability();
        onOldActionCompleted?.Invoke();
    }
    public void EnterReplayMode() { RestoreState(); }
    private IEnumerator PlayReplay()
    {
        if (recordButton != null) recordButton.interactable = false;
        if (recordButtonLabel != null) recordButtonLabel.text = "播放中…";
        if (recordingThought != null) recordingThought.text = ReplayLines[Mathf.Clamp(LoopState.ReplayCount - 1, 0, 2)];
        RefreshWaveforms();
        int variant = Mathf.Max(0, LoopState.ReplayCount - 1) % ReplaySpeeds.Length;
        float duration = ReplayLimits[variant];
        if (replayAudio != null && transitionPlayback != null)
        {
            replayAudio.clip = transitionPlayback;
            replayAudio.pitch = ReplaySpeeds[variant];
            replayAudio.Play();
            duration = Mathf.Min(duration, transitionPlayback.length / replayAudio.pitch);
        }
        float end = Time.unscaledTime + duration;
        while (Time.unscaledTime < end)
        {
            if (replayAudio != null)
                replayAudio.volume = sourceVolume * Mathf.Clamp01((end - Time.unscaledTime) / 0.12f);
            yield return null;
        }
        StopPlayback();
        replayRoutine = null; CompletedReplayCount++; RefreshAvailability();
    }
    private void StopPlayback()
    {
        if (replayAudio == null) return;
        replayAudio.Stop();
        replayAudio.pitch = 1f;
        replayAudio.volume = sourceVolume;
    }
    private void RefreshWaveforms()
    {
        // 原版回放从空波形开始，按本段重播次数逐层叠加；保留一周目录制痕迹。
        int layers = PlaybackMode ? LoopState.ReplayCount
            : Mathf.Max(Mathf.RoundToInt(Read("recording.takes")), LoopState.ReplayCount);
        for (int i = 0; i < waveformLayers.Length; i++)
            if (waveformLayers[i] != null) waveformLayers[i].SetActive(i < layers);
    }
    protected override void CancelInput()
    {
        recording = false;
        if (replayRoutine != null) { StopCoroutine(replayRoutine); replayRoutine = null; }
        StopPlayback();
        RefreshAvailability();
    }
}
