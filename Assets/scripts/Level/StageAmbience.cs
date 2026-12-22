using UnityEngine;

/// <summary>
/// Plays a soft, looping ambient soundscape throughout a stage.
/// Waits for StageIntroCinematic (if running) so it crossfades cleanly in after the intro ends.
/// Drop one on a GameObject in any stage scene and set clipName (loaded from Resources/SFX/).
/// </summary>
public class StageAmbience : MonoBehaviour
{
	[SerializeField] private string clipName = "stage1_ambience";
	[Range(0f, 1f)] [SerializeField] private float volume = 0.22f;
	[SerializeField] private float fadeInSeconds = 2.5f;
	[SerializeField] private bool waitForIntro = true;

	private AudioSource m_source;
	private float m_currentVolume;
	private int m_waitFrames = 3; // Let StageIntroCinematic.Start() run first so IsPlaying is set.
	private bool m_started;

	private void Awake()
	{
		m_source = gameObject.AddComponent<AudioSource>();
		m_source.playOnAwake = false;
		m_source.loop = true;
		m_source.spatialBlend = 0f;
		m_source.volume = 0f;
	}

	private void Update()
	{
		if (!m_started)
		{
			if (waitForIntro)
			{
				if (m_waitFrames > 0) { m_waitFrames--; return; }
				if (StageIntroCinematic.IsPlaying) return;
			}
			BeginPlayback();
			return;
		}

		if (m_source == null) return;

		float target = Sfx.Enabled ? volume : 0f;
		float rate = fadeInSeconds > 0.01f ? volume / fadeInSeconds : 10f;
		m_currentVolume = Mathf.MoveTowards(m_currentVolume, target, rate * Time.unscaledDeltaTime);
		m_source.volume = m_currentVolume;
	}

	private void BeginPlayback()
	{
		if (m_started || string.IsNullOrEmpty(clipName)) return;
		AudioClip clip = Sfx.Get(clipName);
		if (clip == null) return;

		m_started = true;
		m_source.clip = clip;
		m_source.volume = 0f;
		m_source.Play();
	}

	private void OnDestroy()
	{
		if (m_source != null && m_source.isPlaying)
			m_source.Stop();
	}
}
