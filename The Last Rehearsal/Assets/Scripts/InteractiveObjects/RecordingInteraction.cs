using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class RecordingInteraction : MonoBehaviour
{
    [Header("录制界面")]
    [SerializeField] private Button recordButton;
    [SerializeField] private TMP_Text recordButtonLabel;
    [SerializeField] private GameObject recordIndicator;
    [SerializeField] private GameObject[] waveformLayers = new GameObject[3];
    [SerializeField] private TMP_Text recordingThought;

    [Header("流程上报")]
    [SerializeField] private UnityEvent onOldActionCompleted;

    [Header("回放")]
    [SerializeField] private AudioSource replayAudio;
    [SerializeField] private bool testReplay;

    private static readonly string[] RecordingThoughts =
    {
        "喂？听得到吗？",
        "再说一次。",
        "刚才那个停顿不能有。"
    };

    private static readonly string[] ReplayThoughts =
    {
        "就是这里。",
        "如果我再听一次，也许能发现问题。",
        "再听一次。"
    };

    private bool recording;
    private bool replayMode;
    private int completedTakes;
    private int replayCount;
    private Coroutine replayRoutine;

    private void Start()
    {
        if (recordButton == null || recordButtonLabel == null ||
            recordIndicator == null || recordingThought == null ||
            waveformLayers == null ||
            waveformLayers.Length != RecordingThoughts.Length)
        {
            Debug.LogError("请检查 RecordingUI 的按钮、文字、红灯和三个波形槽。", this);
            enabled = false;
            return;
        }

        foreach (GameObject layer in waveformLayers)
        {
            if (layer == null)
            {
                Debug.LogError("请把三个波形对象依次拖进 Waveform Layers。", this);
                enabled = false;
                return;
            }
        }

        recordButton.interactable = true;
        recordButtonLabel.text = "开始录制";
        recordIndicator.SetActive(false);
        recordingThought.text = "";
        RefreshWaveforms(0);

        if (testReplay)
        {
            EnterReplayMode();
        }
    }

    public void ToggleRecording()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (replayMode)
        {
            if (replayRoutine == null)
            {
                replayRoutine = StartCoroutine(PlayReplay());
            }

            return;
        }

        if (completedTakes >= RecordingThoughts.Length)
        {
            return;
        }

        recording = !recording;
        recordIndicator.SetActive(recording);

        if (recording)
        {
            recordButtonLabel.text = "停止录制";
            return;
        }

        // 一次开始加一次停止，才算完成一轮。
        recordingThought.text = RecordingThoughts[completedTakes];
        completedTakes++;
        RefreshWaveforms(completedTakes);

        bool finished = completedTakes == RecordingThoughts.Length;
        recordButtonLabel.text = finished ? "录制完成" : "开始录制";
        recordButton.interactable = !finished;

        onOldActionCompleted?.Invoke();
    }

    public void EnterReplayMode()
    {
        if (!isActiveAndEnabled || replayMode)
        {
            return;
        }

        replayMode = true;
        recording = false;
        recordIndicator.SetActive(false);
        recordButton.interactable = true;
        recordButtonLabel.text = "播放";
        recordingThought.text = "";
        RefreshWaveforms(0);
    }

    private IEnumerator PlayReplay()
    {
        recordButton.interactable = false;
        recordButtonLabel.text = "播放中…";

        int thoughtIndex = Mathf.Min(replayCount, ReplayThoughts.Length - 1);
        recordingThought.text = ReplayThoughts[thoughtIndex];

        replayCount++;
        RefreshWaveforms(Mathf.Min(replayCount, waveformLayers.Length));

        float duration = 5f;

        if (replayAudio != null && replayAudio.clip != null)
        {
            replayAudio.Play();
            duration = replayAudio.clip.length;
        }

        yield return new WaitForSecondsRealtime(duration);

        recordButtonLabel.text = "重播";
        recordButton.interactable = true;
        replayRoutine = null;
    }

    private void RefreshWaveforms(int visibleLayers)
    {
        for (int i = 0; i < waveformLayers.Length; i++)
        {
            waveformLayers[i].SetActive(i < visibleLayers);
        }
    }

    private void OnDisable()
    {
        if (replayRoutine == null)
        {
            return;
        }

        StopCoroutine(replayRoutine);
        replayRoutine = null;

        if (replayAudio != null)
        {
            replayAudio.Stop();
        }

        recordButtonLabel.text = "重播";
        recordButton.interactable = true;
    }
}