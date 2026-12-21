using UnityEngine;

/// <summary>
/// Persistent settings store shared between the Main Menu settings screen and Pause Menu.
/// Auto-applies audio and display preferences at startup via PlayerPrefs.
/// </summary>
public static class GameSettings
{
	private const string KeyVolume = "settings.volume";
	private const string KeyMuted = "settings.muted";
	private const string KeySlowMo = "settings.slowmo_enabled";
	private const string KeySlowMoPower = "settings.slowmo_power";

	private static float s_volumeBeforeMute = 1f;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void ApplySavedOnBoot()
	{
		bool muted = Muted;
		float vol = SavedVolume;
		if (vol > 0.0001f) s_volumeBeforeMute = vol;
		AudioListener.volume = muted ? 0f : vol;
	}

	public static float SavedVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolume, 1f));

	public static bool Muted => PlayerPrefs.GetInt(KeyMuted, 0) == 1;

	public static bool SlowMoEnabled
	{
		get => PlayerPrefs.GetInt(KeySlowMo, 1) == 1;
		set
		{
			PlayerPrefs.SetInt(KeySlowMo, value ? 1 : 0);
			PlayerPrefs.Save();
		}
	}

	public static float SlowMoPower
	{
		get => Mathf.Clamp(PlayerPrefs.GetFloat(KeySlowMoPower, 0.15f), 0.05f, 1f);
		set
		{
			value = Mathf.Clamp(value, 0.05f, 1f);
			PlayerPrefs.SetFloat(KeySlowMoPower, value);
			PlayerPrefs.Save();
		}
	}

	public static float GetEffectiveVolume() => Muted ? 0f : AudioListener.volume;

	public static void SetVolume(float value)
	{
		value = Mathf.Clamp01(value);
		if (value > 0.0001f)
		{
			s_volumeBeforeMute = value;
			PlayerPrefs.SetInt(KeyMuted, 0);
		}
		else
		{
			PlayerPrefs.SetInt(KeyMuted, 1);
		}
		PlayerPrefs.SetFloat(KeyVolume, value);
		PlayerPrefs.Save();
		AudioListener.volume = value;
	}

	public static void SetMuted(bool muted)
	{
		if (muted)
		{
			if (AudioListener.volume > 0.0001f)
				s_volumeBeforeMute = AudioListener.volume;
			PlayerPrefs.SetFloat(KeyVolume, Mathf.Clamp01(s_volumeBeforeMute));
			PlayerPrefs.SetInt(KeyMuted, 1);
			AudioListener.volume = 0f;
		}
		else
		{
			float restored = Mathf.Max(0.05f, s_volumeBeforeMute);
			PlayerPrefs.SetFloat(KeyVolume, restored);
			PlayerPrefs.SetInt(KeyMuted, 0);
			AudioListener.volume = restored;
		}
		PlayerPrefs.Save();
	}

	public static float EffectiveCastTimeScale()
	{
		return SlowMoEnabled ? SlowMoPower : 1f;
	}

	public static string QualityName()
	{
		string[] levels = QualitySettings.names;
		if (levels == null || levels.Length == 0) return "-";
		return levels[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, levels.Length - 1)].ToUpperInvariant();
	}

	public static void CycleQuality(int direction)
	{
		string[] levels = QualitySettings.names;
		if (levels == null || levels.Length == 0) return;

		int next = (QualitySettings.GetQualityLevel() + (direction >= 0 ? 1 : -1) + levels.Length) % levels.Length;
		QualitySettings.SetQualityLevel(next, true);
	}
}
