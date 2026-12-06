using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings page of the pause menu: audio, controls/gameplay and graphics tabs.
/// Every control writes straight to the engine setting it represents.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
	[Header("Pages")]
	[SerializeField] private GameObject audioPage;
	[SerializeField] private GameObject controlsPage;
	[SerializeField] private GameObject graphicsPage;

	[Header("Tabs")]
	[SerializeField] private Button audioTab;
	[SerializeField] private Button controlsTab;
	[SerializeField] private Button graphicsTab;

	[Header("Audio")]
	[SerializeField] private Slider masterVolume;
	[SerializeField] private Toggle muteToggle;

	[Header("Controls / Game")]
	[SerializeField] private SpellCastController spellCast;
	[SerializeField] private Toggle slowMoToggle;
	[SerializeField] private Slider slowMoStrength;

	[Header("Graphics")]
	[SerializeField] private Toggle fullscreenToggle;
	[SerializeField] private Toggle vsyncToggle;
	[SerializeField] private Button qualityButton;
	[SerializeField] private Text qualityLabel;

	[Header("Restore on open")]
	[SerializeField] private bool syncFromGameOnOpen = true;

	private bool m_syncing;
	private float m_volumeBeforeMute = 1f;
	private float m_slowMoStrength = 0.15f;

	private void Awake()
	{
		if (audioTab != null) audioTab.onClick.AddListener(() => ShowPage(0));
		if (controlsTab != null) controlsTab.onClick.AddListener(() => ShowPage(1));
		if (graphicsTab != null) graphicsTab.onClick.AddListener(() => ShowPage(2));

		if (masterVolume != null) masterVolume.onValueChanged.AddListener(SetMasterVolume);
		if (muteToggle != null) muteToggle.onValueChanged.AddListener(SetMuted);

		if (slowMoToggle != null) slowMoToggle.onValueChanged.AddListener(SetSlowMoEnabled);
		if (slowMoStrength != null) slowMoStrength.onValueChanged.AddListener(SetSlowMoStrength);

		if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
		if (vsyncToggle != null) vsyncToggle.onValueChanged.AddListener(SetVSync);
		if (qualityButton != null) qualityButton.onClick.AddListener(CycleQuality);

		if (spellCast != null) m_slowMoStrength = spellCast.slowMoTimeScale;
	}

	private void OnEnable()
	{
		ShowPage(0);
		if (syncFromGameOnOpen) SyncFromGame();
	}

	private void SyncFromGame()
	{
		m_syncing = true;

		if (masterVolume != null) masterVolume.SetValueWithoutNotify(AudioListener.volume);
		if (muteToggle != null) muteToggle.SetIsOnWithoutNotify(AudioListener.volume <= 0.0001f);

		if (slowMoToggle != null) slowMoToggle.SetIsOnWithoutNotify(spellCast != null && spellCast.slowMoTimeScale < 0.999f);
		if (slowMoStrength != null) slowMoStrength.SetValueWithoutNotify(m_slowMoStrength);

		if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
		if (vsyncToggle != null) vsyncToggle.SetIsOnWithoutNotify(QualitySettings.vSyncCount > 0);
		UpdateQualityLabel();

		m_syncing = false;
	}

	public void ShowPage(int index)
	{
		SetPage(audioPage, index == 0);
		SetPage(controlsPage, index == 1);
		SetPage(graphicsPage, index == 2);
	}

	private void SetMasterVolume(float value)
	{
		if (m_syncing) return;

		if (value > 0.0001f)
		{
			m_volumeBeforeMute = value;
			if (muteToggle != null) muteToggle.SetIsOnWithoutNotify(false);
		}

		AudioListener.volume = value;
	}

	private void SetMuted(bool muted)
	{
		if (m_syncing) return;

		if (muted)
		{
			m_volumeBeforeMute = masterVolume != null && masterVolume.value > 0.0001f ? masterVolume.value : m_volumeBeforeMute;
			AudioListener.volume = 0f;
			if (masterVolume != null) masterVolume.SetValueWithoutNotify(0f);
		}
		else
		{
			float restored = Mathf.Max(0.05f, m_volumeBeforeMute);
			AudioListener.volume = restored;
			if (masterVolume != null) masterVolume.SetValueWithoutNotify(restored);
		}
	}

	private void SetSlowMoEnabled(bool enabled)
	{
		if (m_syncing || spellCast == null) return;

		spellCast.slowMoTimeScale = enabled ? Mathf.Clamp(m_slowMoStrength, 0.05f, 1f) : 1f;
	}

	private void SetSlowMoStrength(float value)
	{
		if (m_syncing) return;

		m_slowMoStrength = Mathf.Clamp(value, 0.05f, 1f);

		if (spellCast != null && slowMoToggle != null && slowMoToggle.isOn)
			spellCast.slowMoTimeScale = m_slowMoStrength;
	}

	private void SetFullscreen(bool enabled)
	{
		if (m_syncing) return;
		Screen.fullScreen = enabled;
	}

	private void SetVSync(bool enabled)
	{
		if (m_syncing) return;
		QualitySettings.vSyncCount = enabled ? 1 : 0;
	}

	private void CycleQuality()
	{
		string[] levels = QualitySettings.names;
		if (levels == null || levels.Length == 0) return;

		int next = (QualitySettings.GetQualityLevel() + 1) % levels.Length;
		QualitySettings.SetQualityLevel(next, true);
		UpdateQualityLabel();
	}

	private void UpdateQualityLabel()
	{
		if (qualityLabel == null) return;

		string[] levels = QualitySettings.names;
		if (levels == null || levels.Length == 0)
		{
			qualityLabel.text = "Quality: —";
			return;
		}

		int level = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, levels.Length - 1);
		qualityLabel.text = "Quality: " + levels[level];
	}

	private static void SetPage(GameObject page, bool visible)
	{
		if (page != null) page.SetActive(visible);
	}
}
