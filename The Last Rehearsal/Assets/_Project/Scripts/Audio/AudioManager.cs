using UnityEngine;

/// <summary>公共音频空资源安全服务；没有音频素材也可运行，不涉及真实录音。</summary>
public sealed class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }
    private AudioSource music;
    private AudioSource sfx;
    private void Awake()
    {
        Instance = this;
        music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.playOnAwake = false;
        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false;
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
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
