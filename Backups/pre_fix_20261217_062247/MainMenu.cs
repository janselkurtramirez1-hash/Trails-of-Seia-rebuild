using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
	[SerializeField] private string gameSceneName = "Enemy test";

	[SerializeField] private GameObject mainPage;
	[SerializeField] private GameObject settingsPage;
	[SerializeField] private GameObject achievementsPage;

	[SerializeField] private Button playButton;
	[SerializeField] private Button settingsButton;
	[SerializeField] private Button achievementsButton;
	[SerializeField] private Button exitButton;
	[SerializeField] private Button settingsBackButton;
	[SerializeField] private Button achievementsBackButton;

	private void Awake()
	{
		Time.timeScale = 1f;

		if (playButton != null) playButton.onClick.AddListener(Play);
		if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
		if (achievementsButton != null) achievementsButton.onClick.AddListener(OpenAchievements);
		if (exitButton != null) exitButton.onClick.AddListener(QuitGame);
		if (settingsBackButton != null) settingsBackButton.onClick.AddListener(ShowMain);
		if (achievementsBackButton != null) achievementsBackButton.onClick.AddListener(ShowMain);

		ShowMain();
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.Escape)) ShowMain();
	}

	public void Play()
	{
		SceneManager.LoadScene(gameSceneName);
	}

	public void OpenSettings()
	{
		Show(settingsPage);
	}

	public void OpenAchievements()
	{
		Show(achievementsPage);
	}

	public void ShowMain()
	{
		Show(mainPage);
	}

	public void QuitGame()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#else
		Application.Quit();
#endif
	}

	private void Show(GameObject page)
	{
		if (mainPage != null) mainPage.SetActive(page == mainPage);
		if (settingsPage != null) settingsPage.SetActive(page == settingsPage);
		if (achievementsPage != null) achievementsPage.SetActive(page == achievementsPage);
	}
}
