using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Everything the results screen needs to show a finished run.</summary>
public class ResultsData
{
	public RunSummary run;
	public ScoreBreakdown score;
	public bool isNewRecord;
	public string dateIso;
	public bool isFinalArea;
	public string nextSceneName;
	public string mapSceneName;
	public string mainMenuSceneName;
}

/// <summary>
/// Resident Evil style results screen. One coroutine plays the sequence on unscaled time: dim and title, the five stat rows
/// counting up one after another, the final score, the rank letter slamming in, a blinking NEW RECORD and the leaderboard
/// with the buttons. Any key or click skips to the finished state. Built from legacy UI Text and Image (the project does
/// not use TextMeshPro). Disabled in the prefab until a LevelEndZone calls Show().
/// </summary>
public class ResultsScreen : MonoBehaviour
{
	private const float dimFadeTime = 0.4f; //Dim fade-in time
	private const float dimAlpha = 0.7f; //Final dim opacity
	private const float titleSlideDistance = 400f; //How far above the title starts
	private const float rowInterval = 0.5f; //Seconds between row reveals
	private const float rowCountTime = 0.9f; //Count-up time of one row
	private const float pointsPopTime = 0.2f; //Pop time of a points value
	private const float scoreCountTime = 1.2f; //Count-up time of the final score
	private const float rankSlamTime = 0.25f; //Rank letter slam time
	private const float rankStartScale = 3f; //Rank letter scale before the slam
	private const float shakeTime = 0.3f; //Canvas shake length after the slam
	private const float shakeStrength = 18f; //Canvas shake size in pixels
	private const float blinkInterval = 0.35f; //NEW RECORD blink half-period
	private const float fadeInTime = 0.4f; //Leaderboard and button fade-in time

	[Serializable]
	private class ResultRow
	{
		[Tooltip("The whole row. Hidden until its turn.")]
		public GameObject root;
		public Text valueText;
		public Text pointsText;
	}

	[Header("Layout (built into the prefab)")]
	[SerializeField] private CanvasGroup canvasGroup;
	[SerializeField] private Image dim;
	[Tooltip("The panel that shakes after the rank slam.")]
	[SerializeField] private RectTransform panel;
	[SerializeField] private Text titleText;
	[Tooltip("Rows in order: Time, Hits, Deaths, Spells, Accuracy.")]
	[SerializeField] private ResultRow[] rows;
	[SerializeField] private GameObject scoreRow;
	[SerializeField] private Text scoreValueText;
	[SerializeField] private Text rankStampText;
	[SerializeField] private Text newRecordText;
	[SerializeField] private LeaderboardPanel leaderboard;
	[SerializeField] private CanvasGroup leaderboardGroup;
	[SerializeField] private CanvasGroup buttonsGroup;
	[SerializeField] private Button retryButton;
	[SerializeField] private Button nextMapButton;
	[SerializeField] private Button mainMenuButton;

	[Header("Titles")]
	[SerializeField] private string clearedTitle = "MAP CLEARED";
	[SerializeField] private string finalTitle = "GAME COMPLETE";

	[Header("Rank colors")]
	[SerializeField] private Color rankS = new Color(1f, 0.84f, 0.2f);
	[SerializeField] private Color rankA = new Color(1f, 0.5f, 0.75f);
	[SerializeField] private Color rankB = new Color(0.6f, 0.8f, 1f);
	[SerializeField] private Color rankC = new Color(1f, 0.78f, 0.6f);
	[SerializeField] private Color rankD = new Color(0.6f, 0.6f, 0.65f);

	[Header("Sounds (drop clips in later)")]
	[SerializeField] private AudioSource tickSound;
	[SerializeField] private AudioSource slamSound;

	private ResultsData m_data;
	private bool m_playing;
	private bool m_skip;
	private Vector2 m_panelRestPosition;
	private Vector2 m_titleRestPosition;
	private Coroutine m_blinkRoutine;

	private void Update()
	{
		if (!m_playing || m_skip) return;

		if (Input.anyKeyDown) m_skip = true;
	}

	/// <summary>Opens the screen and plays the sequence.</summary>
	public void Show(ResultsData data)
	{
		m_data = data;
		gameObject.SetActive(true);
		StartCoroutine(Sequence());
	}

	// ------------------------------------------------------------------ sequence

	private IEnumerator Sequence()
	{
		m_playing = true;
		m_skip = false;

		if (panel != null) m_panelRestPosition = panel.anchoredPosition;
		if (titleText != null) m_titleRestPosition = titleText.rectTransform.anchoredPosition;

		PrepareHidden();
		titleText.text = m_data.isFinalArea ? finalTitle : clearedTitle;

		// 1) Dim fades in, the title slides in from above.
		float t = 0f;
		while (t < dimFadeTime && !m_skip)
		{
			t += Time.unscaledDeltaTime;
			float k = Mathf.Clamp01(t / dimFadeTime);
			SetDimAlpha(dimAlpha * k);
			titleText.rectTransform.anchoredPosition = m_titleRestPosition + Vector2.up * (titleSlideDistance * (1f - EaseOut(k)));
			yield return null;
		}

		if (!m_skip)
		{
			// 2) Rows reveal every 0.5 s; each counts up, then its points pop in.
			int running = 0;
			for (int i = 0; i < rows.Length; i++)
			{
				int rowIndex = i;
				running++;
				StartCoroutine(RowRoutine(rowIndex, () => running--));
				yield return WaitSkippable(rowInterval);
				if (m_skip) break;
			}
			while (running > 0 && !m_skip) yield return null;
		}

		if (!m_skip)
		{
			// 3) Final score counts up.
			scoreRow.SetActive(true);
			t = 0f;
			while (t < scoreCountTime && !m_skip)
			{
				t += Time.unscaledDeltaTime;
				scoreValueText.text = Mathf.RoundToInt(Mathf.Lerp(0f, m_data.score.totalScore, Mathf.Clamp01(t / scoreCountTime))).ToString("N0");
				PlayTick();
				yield return null;
			}
		}

		if (!m_skip)
		{
			// 4) Rank letter slams in.
			rankStampText.gameObject.SetActive(true);
			rankStampText.text = m_data.score.rank;
			rankStampText.color = RankColor(m_data.score.rank);
			t = 0f;
			while (t < rankSlamTime && !m_skip)
			{
				t += Time.unscaledDeltaTime;
				float k = EaseOut(Mathf.Clamp01(t / rankSlamTime));
				rankStampText.rectTransform.localScale = Vector3.one * Mathf.Lerp(rankStartScale, 1f, k);
				yield return null;
			}

			if (!m_skip)
			{
				if (slamSound != null) slamSound.Play();
				t = 0f;
				while (t < shakeTime && !m_skip)
				{
					t += Time.unscaledDeltaTime;
					float fade = 1f - Mathf.Clamp01(t / shakeTime);
					if (panel != null) panel.anchoredPosition = m_panelRestPosition + UnityEngine.Random.insideUnitCircle * shakeStrength * fade;
					yield return null;
				}
			}
		}

		// 5) Leaderboard and buttons. A skip lands here too, in the finished state.
		ApplyFinalState();
		m_playing = false;

		t = 0f;
		while (t < fadeInTime)
		{
			t += Time.unscaledDeltaTime;
			float k = Mathf.Clamp01(t / fadeInTime);
			SetGroupAlpha(leaderboardGroup, k);
			SetGroupAlpha(buttonsGroup, k);
			yield return null;
		}

		SetGroupAlpha(leaderboardGroup, 1f);
		SetGroupAlpha(buttonsGroup, 1f);
		if (buttonsGroup != null)
		{
			buttonsGroup.interactable = true;
			buttonsGroup.blocksRaycasts = true;
		}

		SelectFirstButton();
	}

	private IEnumerator RowRoutine(int index, Action onDone)
	{
		ResultRow row = rows[index];
		row.root.SetActive(true);
		row.pointsText.gameObject.SetActive(false);

		float t = 0f;
		while (t < rowCountTime && !m_skip)
		{
			t += Time.unscaledDeltaTime;
			row.valueText.text = RowValueText(index, Mathf.Clamp01(t / rowCountTime));
			PlayTick();
			yield return null;
		}

		row.valueText.text = RowValueText(index, 1f);
		if (!m_skip)
		{
			row.pointsText.gameObject.SetActive(true);
			row.pointsText.text = PointsText(RowPoints(index));
			t = 0f;
			while (t < pointsPopTime && !m_skip)
			{
				t += Time.unscaledDeltaTime;
				float pop = 1f + 0.4f * Mathf.Sin(Mathf.Clamp01(t / pointsPopTime) * Mathf.PI);
				row.pointsText.rectTransform.localScale = Vector3.one * pop;
				yield return null;
			}
			row.pointsText.rectTransform.localScale = Vector3.one;
		}

		onDone();
	}

	private void ApplyFinalState()
	{
		SetDimAlpha(dimAlpha);
		titleText.rectTransform.anchoredPosition = m_titleRestPosition;
		if (panel != null) panel.anchoredPosition = m_panelRestPosition;

		for (int i = 0; i < rows.Length; i++)
		{
			rows[i].root.SetActive(true);
			rows[i].valueText.text = RowValueText(i, 1f);
			rows[i].pointsText.gameObject.SetActive(true);
			rows[i].pointsText.text = PointsText(RowPoints(i));
			rows[i].pointsText.rectTransform.localScale = Vector3.one;
		}

		scoreRow.SetActive(true);
		scoreValueText.text = m_data.score.totalScore.ToString("N0");

		rankStampText.gameObject.SetActive(true);
		rankStampText.text = m_data.score.rank;
		rankStampText.color = RankColor(m_data.score.rank);
		rankStampText.rectTransform.localScale = Vector3.one;

		if (newRecordText != null)
		{
			newRecordText.gameObject.SetActive(m_data.isNewRecord);
			if (m_data.isNewRecord && m_blinkRoutine == null) m_blinkRoutine = StartCoroutine(BlinkRoutine());
		}

		if (leaderboard != null) leaderboard.Refresh(m_data.run.mapId, m_data.dateIso);

		if (nextMapButton != null)
			nextMapButton.gameObject.SetActive(!m_data.isFinalArea && !string.IsNullOrEmpty(m_data.nextSceneName));
	}

	private void PrepareHidden()
	{
		SetDimAlpha(0f);
		foreach (var row in rows)
		{
			row.root.SetActive(false);
			row.pointsText.gameObject.SetActive(false);
		}

		scoreRow.SetActive(false);
		rankStampText.gameObject.SetActive(false);
		if (newRecordText != null) newRecordText.gameObject.SetActive(false);

		SetGroupAlpha(leaderboardGroup, 0f);
		SetGroupAlpha(buttonsGroup, 0f);
		if (buttonsGroup != null)
		{
			buttonsGroup.interactable = false;
			buttonsGroup.blocksRaycasts = false;
		}

		if (canvasGroup != null) canvasGroup.alpha = 1f;
	}

	private IEnumerator BlinkRoutine()
	{
		while (true)
		{
			newRecordText.enabled = !newRecordText.enabled;
			yield return new WaitForSecondsRealtime(blinkInterval);
		}
	}

	/// <summary>Waits real time but ends early when the player skips.</summary>
	private IEnumerator WaitSkippable(float seconds)
	{
		float t = 0f;
		while (t < seconds && !m_skip)
		{
			t += Time.unscaledDeltaTime;
			yield return null;
		}
	}

	// ------------------------------------------------------------------ row text

	private string RowValueText(int index, float progress)
	{
		switch (index)
		{
			case 0: return LeaderboardPanel.FormatTime(m_data.run.timeSeconds * progress);
			case 1: return Mathf.RoundToInt(m_data.run.hitsTaken * progress).ToString();
			case 2: return Mathf.RoundToInt(m_data.run.deaths * progress).ToString();
			case 3: return Mathf.RoundToInt(m_data.run.spellsCast * progress).ToString();
			default: return (m_data.run.accuracyPercent * progress).ToString("0.0") + "%";
		}
	}

	private int RowPoints(int index)
	{
		switch (index)
		{
			case 0: return m_data.score.timePoints;
			case 1: return m_data.score.hitPoints;
			case 2: return m_data.score.deathPoints;
			case 3: return m_data.score.spellPoints;
			default: return m_data.score.accuracyPoints;
		}
	}

	private static string PointsText(int points)
	{
		return points > 0 ? "+" + points : points.ToString();
	}

	// ------------------------------------------------------------------ helpers

	private Color RankColor(string rank)
	{
		switch (rank)
		{
			case "S": return rankS;
			case "A": return rankA;
			case "B": return rankB;
			case "C": return rankC;
			default: return rankD;
		}
	}

	private void SetDimAlpha(float alpha)
	{
		if (dim == null) return;

		Color c = dim.color;
		c.a = alpha;
		dim.color = c;
	}

	private static void SetGroupAlpha(CanvasGroup group, float alpha)
	{
		if (group != null) group.alpha = alpha;
	}

	private void PlayTick()
	{
		if (tickSound != null && !tickSound.isPlaying) tickSound.Play();
	}

	private static float EaseOut(float k)
	{
		return 1f - (1f - k) * (1f - k);
	}

	private void SelectFirstButton()
	{
		if (EventSystem.current == null) return;

		GameObject first = nextMapButton != null && nextMapButton.gameObject.activeSelf ? nextMapButton.gameObject : (retryButton != null ? retryButton.gameObject : null);
		if (first != null) EventSystem.current.SetSelectedGameObject(first);
	}

	// ------------------------------------------------------------------ buttons (hook these to the Button OnClick events)

	/// <summary>Resets the run and reloads the map.</summary>
	public void OnRetryClicked()
	{
		Time.timeScale = 1f;
		RunStatsStore.ResetRun();
		AchievementStore.ResetCurrentRun();
		SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
	}

	/// <summary>Loads the next map with a screen wipe.</summary>
	public void OnNextMapClicked()
	{
		if (m_data == null || string.IsNullOrEmpty(m_data.nextSceneName)) return;

		Time.timeScale = 1f;
		ScreenWipe.LoadScene(m_data.nextSceneName);
	}

	/// <summary>Loads the main menu scene.</summary>
	public void OnMainMenuClicked()
	{
		if (m_data == null || string.IsNullOrEmpty(m_data.mainMenuSceneName)) return;

		Time.timeScale = 1f;
		SceneManager.LoadScene(m_data.mainMenuSceneName);
	}
}
