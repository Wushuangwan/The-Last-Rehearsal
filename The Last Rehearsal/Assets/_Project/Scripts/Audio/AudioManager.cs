using UnityEngine;

/// <summary>公共音频空资源安全服务；没有音频素材也可运行，不涉及真实录音。</summary>
public sealed class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }
    private AudioSource music;
    private AudioSource sfx;
    private AudioClip metronomeTick;
    private AudioClip eraserCue;
    private AudioClip spotlightCue;
    private AudioClip breathCue;
    private AudioClip firstLoopRecordingCue;
    private void Awake()
    {
        Instance = this;
        music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.playOnAwake = false;
        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false;
    }
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (metronomeTick != null) Destroy(metronomeTick);
        if (eraserCue != null) Destroy(eraserCue);
        if (spotlightCue != null) Destroy(spotlightCue);
        if (breathCue != null) Destroy(breathCue);
        if (firstLoopRecordingCue != null) Destroy(firstLoopRecordingCue);
    }
    public AudioClip GetMetronomeTick(AudioClip source)
    {
        if (metronomeTick == null) metronomeTick = ExtractCue(source, 0.15f);
        return metronomeTick;
    }
    public void PlayEraser(AudioClip source)
    {
        if (eraserCue == null) eraserCue = ExtractCue(source, 0.42f, true);
        PlaySfx(eraserCue);
    }
    public void PlaySpotlight(AudioClip source)
    {
        if (source == null) return;
        if (spotlightCue == null) spotlightCue = ExtractCue(source, source.length, true);
        PlaySfx(spotlightCue != null ? spotlightCue : source);
    }
    public void PlayBreath(AudioClip source)
    {
        if (source == null) return;
        if (breathCue == null) breathCue = ExtractCue(source, source.length, true);
        PlaySfx(breathCue != null ? breathCue : source);
    }
    public AudioClip GetFirstLoopRecording(AudioClip source)
    {
        if (source == null) return null;
        if (firstLoopRecordingCue == null)
            firstLoopRecordingCue = ExtractCue(source, source.length, gain: 1.6f);
        return firstLoopRecordingCue != null ? firstLoopRecordingCue : source;
    }
    private static AudioClip ExtractCue(AudioClip source, float duration, bool boostQuietCue = false, float gain = 1f)
    {
        if (source == null || (source.loadState != AudioDataLoadState.Loaded && !source.LoadAudioData())) return null;
        int channels = source.channels, rate = source.frequency;
        int count = Mathf.Min(source.samples, Mathf.Max(rate, Mathf.CeilToInt(rate * duration)));
        var input = new float[count * channels];
        if (!source.GetData(input, 0)) return null;
        int onset = System.Array.FindIndex(input, sample => Mathf.Abs(sample) > 0.015f);
        int start = Mathf.Max(0, onset / channels - rate / 200);
        int frames = Mathf.Min(count - start, Mathf.RoundToInt(rate * duration));
        var data = new float[frames * channels];
        System.Array.Copy(input, start * channels, data, 0, data.Length);
        int fade = Mathf.Max(1, rate / 100);
        for (int i = 0; i < data.Length; i++)
            data[i] *= Mathf.Clamp01((frames - 1 - i / channels) / (float)fade);
        if (boostQuietCue)
        {
            float peak = 0f;
            foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
            if (peak > 0f && peak < 0.88f)
            {
                float quietGain = Mathf.Min(4f, 0.88f / peak);
                for (int i = 0; i < data.Length; i++) data[i] *= quietGain;
            }
        }
        if (gain > 1f)
        {
            const float knee = 0.7f;
            const float ceiling = 0.97f;
            for (int i = 0; i < data.Length; i++)
            {
                float sample = data[i] * gain;
                float amplitude = Mathf.Abs(sample);
                if (amplitude > knee)
                    amplitude = knee + (ceiling - knee) * (1f - Mathf.Exp(-(amplitude - knee) / (ceiling - knee)));
                data[i] = Mathf.Sign(sample) * amplitude;
            }
        }
        var cue = AudioClip.Create(source.name + " · cue", frames, channels, rate, false);
        cue.SetData(data, 0);
        return cue;
    }
    public void PlaySfx(AudioClip clip, float volume = 1f) { if (clip != null) sfx.PlayOneShot(clip, Mathf.Clamp01(volume)); }
    public void PlayMusic(AudioClip clip, float volume = 0.5f)
    {
        if (clip == null) { StopMusic(); return; }
        music.volume = Mathf.Clamp01(volume);
        if (music.clip == clip && music.isPlaying) return;
        music.clip = clip; music.Play();
    }
    public void StopMusic() { music.Stop(); music.clip = null; }
    public void StopLocalFeedback() { sfx.Stop(); }
}
