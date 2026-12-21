using UnityEngine;
using System.Collections.Generic;

/// <summary>Plays one-shot sound effects loaded from Resources/SFX. Usage: Sfx.Play("jump", 0.7f, 0.05f);</summary>
public static class Sfx
{
    /// <summary>Master switch. false = every Sfx.Play call is silent. Set true to bring sound back.</summary>
	public static bool Enabled = false;

	/// <summary>Clip name used for footsteps. Change per region (e.g. "step_stone" in the City).</summary>
    public static string StepSurface = "step_grass";

    private const int PoolSize = 10;
    private static readonly Dictionary<string, AudioClip> s_clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, float> s_last = new Dictionary<string, float>();
    private static AudioSource[] s_pool;
    private static int s_next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_clips.Clear();
        s_last.Clear();
        s_pool = null;
        s_next = 0;
        StepSurface = "step_grass";
    }

    private static void EnsurePool()
    {
        if (s_pool != null && s_pool[0] != null) return;
        GameObject go = new GameObject("[Sfx]");
        Object.DontDestroyOnLoad(go);
        s_pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            s_pool[i] = a;
        }
    }

    public static AudioClip Get(string name)
    {
        AudioClip clip;
        if (s_clips.TryGetValue(name, out clip) && clip != null) return clip;
        clip = Resources.Load<AudioClip>("SFX/" + name);
        if (clip == null) Debug.LogWarning("[Sfx] Missing clip: SFX/" + name);
        s_clips[name] = clip;
        return clip;
    }

    public static void Play(string name, float volume = 1f, float pitchVariance = 0f)
    {
		if (!Enabled) return;
        AudioClip clip = Get(name);
        if (clip == null) return;

        float now = Time.unscaledTime;
        float last;
        if (s_last.TryGetValue(name, out last) && now - last < 0.05f) return;
        s_last[name] = now;

        EnsurePool();
        AudioSource src = null;
        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource a = s_pool[(s_next + i) % PoolSize];
            if (!a.isPlaying) { src = a; s_next = (s_next + i + 1) % PoolSize; break; }
        }
        if (src == null) { src = s_pool[s_next]; s_next = (s_next + 1) % PoolSize; }

        src.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.Play();
    }
}
