using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
	[SerializeField] private string gameTitle = "TRAILS OF SEIA";
	[SerializeField] private Text title;

	[SerializeField] private GameObject mainPage;
	[SerializeField] private GameObject settingsPage;
	[SerializeField] private GameObject achievementsPage;
	[SerializeField] private GameObject leaderboardPage;
	[SerializeField] private GameObject modePage;
	[SerializeField] private GameObject mapPage;
	[SerializeField] private GameObject skinPage;

	[SerializeField] private Button playButton;
	[SerializeField] private Button settingsButton;
	[SerializeField] private Button achievementsButton;
	[SerializeField] private Button leaderboardButton;
	[SerializeField] private Button exitButton;
	[SerializeField] private Button storyButton;
	[SerializeField] private Button settingsBackButton;
	[SerializeField] private Button achievementsBackButton;
	[SerializeField] private Button leaderboardBackButton;
	[SerializeField] private Button modeBackButton;
	[SerializeField] private Button mapBackButton;
	[SerializeField] private Button skinBackButton;
	[SerializeField] private Text leaderboardBody;
	[SerializeField] private MapCarousel carousel;
	[SerializeField] private SkinCarousel skinCarousel;
	[SerializeField] private ZigzagBorder zigzag;

	[SerializeField] private float slideOutTime = 0.22f;
	[SerializeField] private float slideInTime = 0.45f;
	[SerializeField] private Color wipeColor = new Color(1f, 0.27f, 0.85f, 1f);

	private GameObject m_page;
	private RectTransform m_wipe;
	private bool m_busy;
	private MapEntry m_pendingMap;

	private float PageOffset => Mathf.Max(1600f, ((RectTransform)GetComponentInParent<Canvas>().transform).rect.width);

	private void Awake()
	{
		Time.timeScale = 1f;
		Bind(playButton, () => Go(modePage, 1));
		Bind(settingsButton, () => Go(settingsPage, 1));
		Bind(achievementsButton, () => Go(achievementsPage, 1));
		Bind(leaderboardButton, OpenLeaderboard);
		Bind(exitButton, QuitGame);
		Bind(storyButton, () => Go(mapPage, 1));
		Bind(settingsBackButton, Back);
		Bind(achievementsBackButton, Back);
		Bind(leaderboardBackButton, Back);
		Bind(modeBackButton, Back);
		Bind(mapBackButton, Back);
		Bind(skinBackButton, Back);
		if (carousel != null) carousel.MapConfirmed += PickMap;
		if (skinCarousel != null) skinCarousel.SkinConfirmed += OnSkinConfirmed;

		// Build polished Pause-Menu-styled screens inside the existing MainMenu page containers.
		if (settingsPage != null)
		{
			var sUi = settingsPage.GetComponent<SettingsPanelUI>();
			if (sUi == null) sUi = settingsPage.AddComponent<SettingsPanelUI>();
			sUi.Initialize(Back);
		}
		if (achievementsPage != null)
		{
			var aUi = achievementsPage.GetComponent<AchievementsPanelUI>();
			if (aUi == null) aUi = achievementsPage.AddComponent<AchievementsPanelUI>();
			aUi.Initialize(Back);
		}
		if (leaderboardPage != null)
		{
			var lUi = leaderboardPage.GetComponent<LeaderboardMenuUI>();
			if (lUi == null) lUi = leaderboardPage.AddComponent<LeaderboardMenuUI>();
			lUi.Initialize(Back);
		}
		if (mapPage != null)
		{
			var mUi = mapPage.GetComponent<MapScreenUI>();
			if (mUi == null) mUi = mapPage.AddComponent<MapScreenUI>();
			var entries = carousel != null ? carousel.maps : null;
			mUi.Initialize(entries, Back, PickMap);
		}

		if (zigzag == null) zigzag = ZigzagBorder.Create(GetComponentInParent<Canvas>().transform);
		zigzag.CreateBackground(
			settingsPage != null ? settingsPage.transform : null,
			achievementsPage != null ? achievementsPage.transform : null,
			leaderboardPage != null ? leaderboardPage.transform : null,
			modePage != null ? modePage.transform : null,
			mapPage != null ? mapPage.transform : null,
			skinPage != null ? skinPage.transform : null);
		BuildWipe();

		foreach (var page in new[] { mainPage, settingsPage, achievementsPage, leaderboardPage, modePage, mapPage, skinPage })
			if (page != null) page.SetActive(page == mainPage);
		m_page = mainPage;
		SetTitle();
		StartCoroutine(Slide(m_page, PageOffset, 0f, slideInTime, true));
	}

	private void Update()
	{
		if (MenuInput.Escape()) Back();
		if (title != null)
			title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2f) * 1.5f);
	}

	private static void Bind(Button button, UnityEngine.Events.UnityAction action)
	{
		if (button != null) button.onClick.AddListener(action);
	}

	private void Back()
	{
		if (m_page == mainPage) return;
		Sfx.Play("ui_back", 0.6f);
		Go(m_page == skinPage ? mapPage : m_page == mapPage ? modePage : mainPage, -1);
	}

	private void OpenLeaderboard()
	{
		if (leaderboardBody != null) leaderboardBody.text = BuildLeaderboardText();
		if (leaderboardPage != null)
		{
			var lUi = leaderboardPage.GetComponent<LeaderboardMenuUI>();
			if (lUi != null) lUi.Refresh();
		}
		Go(leaderboardPage, 1);
	}

	private void Go(GameObject next, int direction)
	{
		if (m_busy || next == null || next == m_page) return;
		StartCoroutine(Transition(next, direction));
	}

	// Entering the skin selector: black zigzag swipe covers the screen, the page switches while it is black, then it swipes away.
	private IEnumerator ZigzagTransition(GameObject next)
	{
		bool covered = false;
		Sfx.Play("ui_swipe", 0.55f);
		ZigzagSwipe.Play(() => covered = true);
		while (ZigzagSwipe.IsRunning && !covered) yield return null;

		m_page.SetActive(false);
		m_page = next;
		SetTitle();
		if (title != null) StartCoroutine(UITween.Punch(title.transform, 0.25f, 0.4f));
		next.SetActive(true);
		if (zigzag != null) zigzag.SetVisible(next != mainPage);
		yield return Slide(next, 0f, 0f, 0f, true);

		while (ZigzagSwipe.IsRunning) yield return null;
		m_busy = false;
	}

	private IEnumerator Transition(GameObject next, int direction)
	{
		m_busy = true;
		if (next == skinPage && direction > 0)
		{
			yield return ZigzagTransition(next);
			yield break;
		}

		StartCoroutine(Sweep(direction));
		yield return Slide(m_page, 0f, -PageOffset * direction, slideOutTime, false);
		m_page.SetActive(false);
		m_page = next;
		SetTitle();
		if (title != null) StartCoroutine(UITween.Punch(title.transform, 0.25f, 0.4f));
		next.SetActive(true);
		if (zigzag != null) zigzag.SetVisible(next != mainPage);
		yield return Slide(next, PageOffset * direction, 0f, slideInTime, true);
		m_busy = false;
	}

	private IEnumerator Slide(GameObject page, float from, float to, float duration, bool entering)
	{
		if (page == null) yield break;
		var rect = (RectTransform)page.transform;
		var group = page.GetComponent<CanvasGroup>();
		if (group == null) group = page.AddComponent<CanvasGroup>();
		group.interactable = false;

		for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
		{
			float k = time / duration;
			float eased = entering ? UITween.EaseOutBack(k, 1.3f) : UITween.EaseInBack(k);
			rect.anchoredPosition = new Vector2(Mathf.LerpUnclamped(from, to, eased), 0f);
			yield return null;
		}

		rect.anchoredPosition = new Vector2(to, 0f);
		group.interactable = true;
	}

	private void BuildWipe()
	{
		var canvas = GetComponentInParent<Canvas>();
		var go = new GameObject("Wipe", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		go.transform.SetParent(canvas.transform, false);
		var image = go.GetComponent<Image>();
		image.color = wipeColor;
		image.raycastTarget = false;
		m_wipe = (RectTransform)go.transform;
		m_wipe.sizeDelta = new Vector2(260f, 2600f);
		m_wipe.localRotation = Quaternion.Euler(0f, 0f, -18f);
		go.SetActive(false);
	}

	private IEnumerator Sweep(int direction)
	{
		Sfx.Play("ui_swipe", 0.5f);
		m_wipe.gameObject.SetActive(true);
		m_wipe.SetAsLastSibling();
		const float duration = 0.45f;
		for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
		{
			m_wipe.anchoredPosition = new Vector2(Mathf.Lerp(1600f, -1600f, time / duration) * direction, 0f);
			yield return null;
		}
		m_wipe.gameObject.SetActive(false);
	}

	private void SetTitle()
	{
		if (title == null) return;
		title.text = m_page == modePage ? "SELECT MODE"
			: m_page == mapPage ? "SELECT MAP"
			: m_page == skinPage ? "SELECT SKIN"
			: m_page == settingsPage ? "SETTINGS"
			: m_page == achievementsPage ? "ACHIEVEMENTS"
			: m_page == leaderboardPage ? "LEADERBOARD"
			: gameTitle;
	}

	private void PickMap(MapEntry map)
	{
		if (map == null || string.IsNullOrEmpty(map.sceneName)) return;
		m_pendingMap = map;
		if (skinPage == null || skinCarousel == null) LoadMap(map);
		else Go(skinPage, 1);
	}

	private void OnSkinConfirmed(SkinEntry skin)
	{
		if (m_pendingMap != null) LoadMap(m_pendingMap);
	}

	private void LoadMap(MapEntry map)
	{
		if (m_busy || string.IsNullOrEmpty(map.sceneName)) return;
		m_busy = true;
		ZigzagSwipe.LoadScene(map.sceneName, () => m_busy = false);
	}

	private static string BuildLeaderboardText()
	{
		var maps = LeaderboardStore.GetMapIds();
		if (maps.Count == 0) return "No runs yet.\nFinish a map to set a record.";

		var text = new System.Text.StringBuilder();
		int perMap = Mathf.Max(3, 10 / maps.Count);
		foreach (string mapId in maps)
		{
			text.AppendLine(mapId);
			var top = LeaderboardStore.GetTop(mapId, perMap);
			for (int i = 0; i < top.Count; i++)
				text.AppendLine((i + 1) + ".   " + top[i].score.ToString("N0") + "   " + top[i].rank + "   " + LeaderboardPanel.FormatTime(top[i].timeSeconds));
		}
		return text.ToString();
	}

	private void QuitGame()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#else
		Application.Quit();
#endif
	}
}
