using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Esc pause menu. Lives on an always-active object in the UI canvas; the visual
/// root it shows is a separate child so this can keep listening for Esc while closed.
/// </summary>
public class PauseMenu : MonoBehaviour
{
	[Header("Pages")]
	[Tooltip("Root of the pause visuals. Hidden while the game is running.")]
	[SerializeField] private GameObject panel;
	[SerializeField] private GameObject mainPage;
	[SerializeField] private GameObject settingsPage;
	[SerializeField] private GameObject achievementsPage;

	[Header("Buttons")]
	[SerializeField] private Button resumeButton;
	[SerializeField] private Button settingsButton;
	[SerializeField] private Button achievementsButton;
	[SerializeField] private Button exitButton;
	[SerializeField] private Button settingsBackButton;
	[SerializeField] private Button achievementsBackButton;

	[Header("Pause")]
	[SerializeField] private bool stopTime = true;
	[Tooltip("Optional: disabled while paused so a gesture that is mid-draw cannot finish behind the menu.")]
	[SerializeField] private SpellCastController spellCast;

	public bool IsPaused => m_paused;

	private bool m_paused;
	private float m_savedTimeScale = 1f;
	private float m_savedFixedDelta = 0.02f;

	private void Awake()
	{
		if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
		if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
		if (achievementsButton != null) achievementsButton.onClick.AddListener(OpenAchievements);
		if (exitButton != null) exitButton.onClick.AddListener(QuitGame);
		if (settingsBackButton != null) settingsBackButton.onClick.AddListener(ShowMain);
		if (achievementsBackButton != null) achievementsBackButton.onClick.AddListener(ShowMain);

		if (panel != null) panel.SetActive(false);
	}

	private void OnDisable()
	{
		if (m_paused) Resume();
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.Escape)) Toggle();
	}

	/// <summary>Esc: opens the menu, backs out of a sub-page, or resumes.</summary>
	public void Toggle()
	{
		if (!m_paused)
		{
			Pause();
			return;
		}

		if (IsSubPageOpen())
		{
			ShowMain();
			return;
		}

		Resume();
	}

	public void Pause()
	{
		if (m_paused) return;
		m_paused = true;

		// Cancel a cast before freezing time — SpellCastController restores the time scale in OnDisable.
		if (spellCast != null) spellCast.enabled = false;

		if (stopTime)
		{
			m_savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
			m_savedFixedDelta = Time.fixedDeltaTime;
			Time.timeScale = 0f;
		}

		if (panel != null) panel.SetActive(true);
		ShowMain();
	}

	public void Resume()
	{
		if (!m_paused) return;
		m_paused = false;

		if (panel != null) panel.SetActive(false);

		if (stopTime)
		{
			Time.timeScale = m_savedTimeScale;
			Time.fixedDeltaTime = m_savedFixedDelta;
		}

		if (spellCast != null) spellCast.enabled = true;
	}

	public void OpenSettings()
	{
		SetPage(mainPage, false);
		SetPage(achievementsPage, false);
		SetPage(settingsPage, true);
	}

	public void OpenAchievements()
	{
		SetPage(mainPage, false);
		SetPage(settingsPage, false);
		SetPage(achievementsPage, true);
	}

	public void ShowMain()
	{
		SetPage(settingsPage, false);
		SetPage(achievementsPage, false);
		SetPage(mainPage, true);
	}

	public void QuitGame()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#else
		Application.Quit();
#endif
	}

	private bool IsSubPageOpen()
	{
		return (settingsPage != null && settingsPage.activeSelf)
			|| (achievementsPage != null && achievementsPage.activeSelf);
	}

	private static void SetPage(GameObject page, bool visible)
	{
		if (page != null) page.SetActive(visible);
	}
}
