using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Carries the finished run from the level to the Results scene.</summary>
public static class ResultsHandoff
{
	public static ResultsData Data;
}

/// <summary>
/// Offline results scene, shown after a level is cleared. Same purple zigzag look as the skin selector: the selected skin as a
/// close-up portrait on the left, the run stats, score, rank and the local leaderboard on the right.
/// Put it on the MenuCanvas of the Results scene. Everything is built at runtime. The skin prefabs are read from the
/// SkinCarousel that sits (inactive) in this scene, so there is one list of skins to maintain.
/// Press Play with the Results scene open to preview it with sample data.
/// </summary>
public class ResultsSceneController : MonoBehaviour
{
	private const int textureSize = 2048;
	private const int leaderboardRows = 5;
	private const float rowHeight = 38f;
	private const float buttonWidth = 210f;
	private const float buttonHeight = 54f;
	private const float buttonGap = 16f;

	private static readonly Color accent = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color soft = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color buttonFill = new Color(0.22f, 0.08f, 0.42f, 0.92f);

	[Header("Scenes")]
	[SerializeField] private string fallbackMenuScene = "MainMenu";

	[Header("Portrait (same framing as the skin selector)")]
	[Tooltip("Fraction of the character's height shown, from the head down. Smaller = closer up.")]
	[Range(0.3f, 1f)] [SerializeField] private float closeUp = 0.62f;
	[Tooltip("Portrait height as a fraction of the screen height.")]
	[Range(0.5f, 1.2f)] [SerializeField] private float portraitHeight = 0.85f;
	[Tooltip("Where the portrait's top edge sits, as a fraction of the screen height.")]
	[Range(0.5f, 1f)] [SerializeField] private float portraitTop = 0.885f;
	[Tooltip("Horizontal centre of the portrait, as a fraction of the screen width.")]
	[Range(0.1f, 0.5f)] [SerializeField] private float portraitCenterX = 0.27f;
	[SerializeField] private Vector2 stageOrigin = new Vector2(5000f, 5000f);

	[Header("Rank colors")]
	[SerializeField] private Color rankS = new Color(1f, 0.84f, 0.2f);
	[SerializeField] private Color rankA = new Color(1f, 0.5f, 0.75f);
	[SerializeField] private Color rankB = new Color(0.6f, 0.8f, 1f);
	[SerializeField] private Color rankC = new Color(1f, 0.78f, 0.6f);
	[SerializeField] private Color rankD = new Color(0.6f, 0.6f, 0.65f);

	private ResultsData m_data;
	private Font m_font;
	private RectTransform m_page;
	private ZigzagBorder m_zigzag;
	private GameObject m_stage;
	private RenderTexture m_texture;
	private Animator m_animator;
	private Camera m_camera;
	private string m_idleState = "Idle";

	private CanvasGroup m_titleGroup;
	private CanvasGroup m_scoreGroup;
	private CanvasGroup m_leaderboardGroup;
	private CanvasGroup m_buttonsGroup;
	private readonly List<CanvasGroup> m_rowGroups = new List<CanvasGroup>();
	private Text m_scoreValue;
	private Text m_rankText;
	private Text m_recordText;
	private Button m_firstButton;
	private bool m_busy;

	private IEnumerator Start()
	{
		Time.timeScale = 1f;
		m_data = ResultsHandoff.Data;
		if (m_data == null) m_data = BuildPreviewData();

		// One frame so the canvas has its final size before anything is laid out.
		yield return null;

		Build();
		yield return Play();
	}

	private void OnDestroy()
	{
		if (m_stage != null) Destroy(m_stage);
		if (m_texture != null)
		{
			m_texture.Release();
			Destroy(m_texture);
		}
	}

	private void Update()
	{
		if (m_animator != null) m_animator.Update(0f);
		if (MenuInput.Escape()) OnMainMenu();
	}

	// ------------------------------------------------------------------ build

	private void Build()
	{
		var canvas = GetComponent<Canvas>();
		Rect r = ((RectTransform)transform).rect;
		float W = r.width, H = r.height;
		float edge = W * 0.045f;
		float safe = H * 0.125f;

		var skinSource = FindSkinSource();
		m_font = skinSource != null && skinSource.labelFont != null ? skinSource.labelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		var pageGo = new GameObject("ResultsPage", typeof(RectTransform));
		pageGo.transform.SetParent(transform, false);
		m_page = (RectTransform)pageGo.transform;
		m_page.anchorMin = Vector2.zero;
		m_page.anchorMax = Vector2.one;
		m_page.offsetMin = Vector2.zero;
		m_page.offsetMax = Vector2.zero;

		// Same purple background and zigzag borders as the skin selector.
		m_zigzag = ZigzagBorder.Create(transform);
		m_zigzag.CreateBackground(m_page);
		m_zigzag.SetVisible(true);

		BuildPortrait(skinSource, W, H, safe, edge);
		BuildStats(W, H, safe, edge);
		BuildButtons(edge, safe);

		// The borders were just created above the page; keep them on top.
		m_zigzag.transform.SetAsLastSibling();
	}

	private SkinCarousel FindSkinSource()
	{
		var all = FindObjectsByType<SkinCarousel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		return all.Length > 0 ? all[0] : null;
	}

	private SkinEntry PickSkin(SkinCarousel source)
	{
		if (source == null || source.skins == null) return null;

		string saved = SkinSelection.Id;
		foreach (var skin in source.skins)
			if (skin.id == saved && !skin.locked) return skin;
		foreach (var skin in source.skins)
			if (!skin.locked && skin.prefab != null) return skin;
		return null;
	}

	private void BuildPortrait(SkinCarousel source, float W, float H, float safe, float edge)
	{
		SkinEntry skin = PickSkin(source);

		var portraitGo = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
		portraitGo.transform.SetParent(m_page, false);
		var raw = portraitGo.GetComponent<RawImage>();
		raw.raycastTarget = false;

		float ph = H * portraitHeight;
		var pr = (RectTransform)portraitGo.transform;
		pr.anchorMin = pr.anchorMax = Vector2.zero;
		pr.pivot = new Vector2(0.5f, 0f);
		pr.sizeDelta = new Vector2(ph, ph);
		pr.anchoredPosition = new Vector2(W * portraitCenterX, H * portraitTop - ph);

		if (skin != null && BuildPreview(skin)) raw.texture = m_texture;
		else raw.enabled = false;

		if (skin == null) return;
	}

	private bool BuildPreview(SkinEntry skin)
	{
		if (skin.prefab == null) return false;

		m_stage = new GameObject("ResultsPreviewStage");
		var parking = new GameObject("Parking");
		parking.SetActive(false);
		parking.transform.SetParent(m_stage.transform, false);

		var holder = new GameObject("Preview_" + skin.id);
		holder.transform.SetParent(m_stage.transform, false);
		holder.transform.position = new Vector3(stageOrigin.x, stageOrigin.y, 0f);

		// Created under an inactive parent so the gameplay scripts never run here.
		GameObject rig = Instantiate(skin.prefab, parking.transform);
		foreach (var behaviour in rig.GetComponentsInChildren<MonoBehaviour>(true))
			DestroyImmediate(behaviour);
		rig.transform.SetParent(holder.transform, false);
		rig.transform.localPosition = Vector3.zero;
		rig.transform.localRotation = Quaternion.identity;
		Destroy(parking);

		m_idleState = skin.idleState;
		m_animator = rig.GetComponent<Animator>();
		if (m_animator != null)
		{
			m_animator.updateMode = AnimatorUpdateMode.UnscaledTime;
			m_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			m_animator.Play(m_idleState, 0, 0f);
			m_animator.Update(0f);
		}

		Bounds bounds = new Bounds(holder.transform.position, Vector3.one);
		bool any = false;
		foreach (var sprite in rig.GetComponentsInChildren<SpriteRenderer>())
		{
			if (!any) { bounds = sprite.bounds; any = true; }
			else bounds.Encapsulate(sprite.bounds);
		}

		// Close-up of the head and torso, square view, exactly like the skin selector.
		float half = any ? Mathf.Max(bounds.size.y * closeUp * 0.5f, bounds.extents.x * 1.05f) : 3f;
		float top = any ? bounds.max.y + bounds.size.y * 0.04f : holder.transform.position.y + half;
		float centerX = any ? bounds.center.x : holder.transform.position.x;

		m_texture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4, filterMode = FilterMode.Bilinear, useMipMap = false };
		m_texture.name = "ResultsPortrait";
		m_texture.Create();

		var camGo = new GameObject("PreviewCamera");
		camGo.transform.SetParent(holder.transform, false);
		camGo.transform.position = new Vector3(centerX, top - half, -20f);

		m_camera = camGo.AddComponent<Camera>();
		m_camera.orthographic = true;
		m_camera.orthographicSize = half;
		m_camera.clearFlags = CameraClearFlags.SolidColor;
		m_camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
		m_camera.nearClipPlane = 0.1f;
		m_camera.farClipPlane = 60f;
		m_camera.allowHDR = false;
		m_camera.allowMSAA = true;
		m_camera.targetTexture = m_texture;
		return true;
	}

	private void BuildStats(float W, float H, float safe, float edge)
	{
		float x0 = W * 0.52f;
		float colW = W * 0.43f;
		float y0 = -safe;

		// Title + rank.
		var titleGo = NewGroup("TitleBlock", out m_titleGroup);
		Label(titleGo, "Title", m_data.isFinalArea ? "GAME COMPLETE" : "MAP CLEARED", 52, soft, TextAnchor.UpperLeft, FontStyle.BoldAndItalic, new Vector2(x0, y0), new Vector2(colW - 230f, 64f));
		Label(titleGo, "MapName", m_data.run.mapId, 26, accent, TextAnchor.UpperLeft, FontStyle.BoldAndItalic, new Vector2(x0, y0 - 62f), new Vector2(colW - 230f, 34f));

		// Score.
		var scoreGo = NewGroup("ScoreBlock", out m_scoreGroup);
		Label(scoreGo, "ScoreLabel", "SCORE", 24, soft, TextAnchor.UpperLeft, FontStyle.Bold, new Vector2(x0, y0 - 104f), new Vector2(300f, 30f));
		m_scoreValue = Label(scoreGo, "ScoreValue", "0", 78, accent, TextAnchor.UpperLeft, FontStyle.BoldAndItalic, new Vector2(x0, y0 - 128f), new Vector2(colW - 230f, 92f));

		m_rankText = Label(m_page, "Rank", m_data.score.rank, 170, RankColor(m_data.score.rank), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic, new Vector2(x0 + colW - 220f, y0), new Vector2(220f, 220f));
		m_rankText.gameObject.SetActive(false);

		// Stat rows: label, value, points.
		string[] names = { "TIME", "HITS", "DEATHS", "SPELLS", "ACCURACY" };
		string[] values =
		{
			LeaderboardPanel.FormatTime(m_data.run.timeSeconds),
			m_data.run.hitsTaken.ToString(),
			m_data.run.deaths.ToString(),
			m_data.run.spellsCast.ToString(),
			m_data.run.accuracyPercent.ToString("0.0") + "%"
		};
		int[] points = { m_data.score.timePoints, m_data.score.hitPoints, m_data.score.deathPoints, m_data.score.spellPoints, m_data.score.accuracyPoints };

		float rowsTop = y0 - 230f;
		for (int i = 0; i < names.Length; i++)
		{
			var rowGo = NewGroup("Row_" + names[i], out CanvasGroup group);
			float y = rowsTop - i * rowHeight;
			Label(rowGo, "Name", names[i], 28, soft, TextAnchor.UpperLeft, FontStyle.Bold, new Vector2(x0, y), new Vector2(colW * 0.36f, rowHeight));
			Label(rowGo, "Value", values[i], 28, Color.white, TextAnchor.UpperRight, FontStyle.Bold, new Vector2(x0 + colW * 0.36f, y), new Vector2(colW * 0.36f, rowHeight));
			Label(rowGo, "Points", points[i] > 0 ? "+" + points[i] : points[i].ToString(), 28, accent, TextAnchor.UpperRight, FontStyle.BoldAndItalic, new Vector2(x0 + colW * 0.72f, y), new Vector2(colW * 0.28f, rowHeight));
			m_rowGroups.Add(group);
		}

		float afterRows = rowsTop - names.Length * rowHeight;
		m_recordText = Label(m_page, "NewRecord", "NEW RECORD!", 32, rankS, TextAnchor.UpperLeft, FontStyle.BoldAndItalic, new Vector2(x0, afterRows - 4f), new Vector2(colW, 40f));
		m_recordText.gameObject.SetActive(false);

		// Local leaderboard for this map.
		var boardGo = NewGroup("Leaderboard", out m_leaderboardGroup);
		float boardTop = afterRows - 52f;
		Label(boardGo, "BoardTitle", "BEST RUNS", 26, accent, TextAnchor.UpperLeft, FontStyle.BoldAndItalic, new Vector2(x0, boardTop), new Vector2(colW, 32f));

		List<LeaderboardEntry> top = LeaderboardStore.GetTop(m_data.run.mapId, leaderboardRows);
		if (top == null || top.Count == 0)
		{
			Label(boardGo, "Empty", "No runs yet.", 24, soft, TextAnchor.UpperLeft, FontStyle.Bold, new Vector2(x0, boardTop - 36f), new Vector2(colW, 30f));
			return;
		}

		for (int i = 0; i < top.Count; i++)
		{
			LeaderboardEntry entry = top[i];
			bool mine = !string.IsNullOrEmpty(m_data.dateIso) && entry.dateIso == m_data.dateIso;
			Color color = mine ? rankS : soft;
			float y = boardTop - 36f - i * 32f;
			Label(boardGo, "Place" + i, (i + 1) + ".", 24, color, TextAnchor.UpperLeft, FontStyle.Bold, new Vector2(x0, y), new Vector2(colW * 0.1f, 30f));
			Label(boardGo, "Score" + i, entry.score.ToString("N0"), 24, color, TextAnchor.UpperRight, FontStyle.Bold, new Vector2(x0 + colW * 0.1f, y), new Vector2(colW * 0.3f, 30f));
			Label(boardGo, "Rank" + i, entry.rank, 24, RankColor(entry.rank), TextAnchor.UpperCenter, FontStyle.BoldAndItalic, new Vector2(x0 + colW * 0.42f, y), new Vector2(colW * 0.16f, 30f));
			Label(boardGo, "Time" + i, LeaderboardPanel.FormatTime(entry.timeSeconds), 24, color, TextAnchor.UpperRight, FontStyle.Bold, new Vector2(x0 + colW * 0.6f, y), new Vector2(colW * 0.3f, 30f));
		}
	}

private void BuildButtons(float edge, float safe)
	{
		var groupGo = NewGroup("Buttons", out m_buttonsGroup);

		bool hasNext = !m_data.isFinalArea && !string.IsNullOrEmpty(m_data.nextSceneName);
		bool hasRetry = !string.IsNullOrEmpty(m_data.mapSceneName);

		var actions = new List<KeyValuePair<string, Action>>();
		if (hasRetry) actions.Add(new KeyValuePair<string, Action>("RETRY", OnRetry));
		actions.Add(new KeyValuePair<string, Action>("MAIN MENU", OnMainMenu));
		if (hasNext) actions.Add(new KeyValuePair<string, Action>("NEXT STAGE", OnNextMap));

		// The last action is the forward one (NEXT STAGE, or MAIN MENU on the final stage). It is drawn big and
		// pulsing on the far right so nobody hits MAIN MENU by accident.
		float x = -edge;
		for (int i = actions.Count - 1; i >= 0; i--)
		{
			bool highlight = i == actions.Count - 1;
			float width = highlight ? buttonWidth * 1.45f : buttonWidth;
			Button button = MakeButton(groupGo, actions[i].Key, actions[i].Value, new Vector2(x, safe), highlight);
			if (highlight) m_firstButton = button;
			x -= width + buttonGap;
		}
	}

private Button MakeButton(Transform parent, string label, Action onClick, Vector2 pos, bool highlight)
	{
		var go = new GameObject(label + "Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
		go.transform.SetParent(parent, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
		rect.pivot = new Vector2(1f, 0f);
		rect.anchoredPosition = pos;
		rect.sizeDelta = highlight ? new Vector2(buttonWidth * 1.45f, buttonHeight * 1.35f) : new Vector2(buttonWidth, buttonHeight);

		var image = go.GetComponent<Image>();
		image.color = highlight ? accent : new Color(buttonFill.r, buttonFill.g, buttonFill.b, 0.6f);

		if (highlight)
		{
			var glow = go.AddComponent<Outline>();
			glow.effectColor = new Color(1f, 0.89f, 1f, 0.9f);
			glow.effectDistance = new Vector2(4f, -4f);
			go.AddComponent<ButtonPulse>();
		}

		var button = go.GetComponent<Button>();
		button.targetGraphic = image;
		var colors = button.colors;
		colors.normalColor = Color.white;
		colors.highlightedColor = new Color(1f, 0.75f, 0.95f, 1f);
		colors.selectedColor = new Color(1f, 0.75f, 0.95f, 1f);
		colors.pressedColor = new Color(0.8f, 0.5f, 0.8f, 1f);
		button.colors = colors;
		button.onClick.AddListener(() => onClick());

		var text = Label(go.transform, "Label", label, highlight ? 36 : 28, highlight ? Color.white : soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic, Vector2.zero, Vector2.zero);
		var tr = text.rectTransform;
		tr.anchorMin = Vector2.zero;
		tr.anchorMax = Vector2.one;
		tr.offsetMin = Vector2.zero;
		tr.offsetMax = Vector2.zero;
		tr.pivot = new Vector2(0.5f, 0.5f);
		return button;
	}

	// ------------------------------------------------------------------ sequence

	private IEnumerator Play()
	{
		SetAlpha(m_titleGroup, 0f);
		SetAlpha(m_scoreGroup, 0f);
		SetAlpha(m_leaderboardGroup, 0f);
		SetAlpha(m_buttonsGroup, 0f);
		foreach (var row in m_rowGroups) SetAlpha(row, 0f);
		m_buttonsGroup.interactable = false;
		m_buttonsGroup.blocksRaycasts = false;

		// The swipe is still uncovering the scene; let it finish before the numbers start.
		while (ZigzagSwipe.IsRunning) yield return null;

		yield return Fade(m_titleGroup, 0.25f);

		foreach (var row in m_rowGroups)
		{
			StartCoroutine(Fade(row, 0.2f));
			yield return new WaitForSecondsRealtime(0.16f);
		}

		SetAlpha(m_scoreGroup, 1f);
		float t = 0f;
		const float countTime = 1f;
		while (t < countTime)
		{
			t += Time.unscaledDeltaTime;
			m_scoreValue.text = Mathf.RoundToInt(Mathf.Lerp(0f, m_data.score.totalScore, Mathf.Clamp01(t / countTime))).ToString("N0");
			yield return null;
		}
		m_scoreValue.text = m_data.score.totalScore.ToString("N0");

		// Rank slams in.
		m_rankText.gameObject.SetActive(true);
		t = 0f;
		const float slamTime = 0.25f;
		while (t < slamTime)
		{
			t += Time.unscaledDeltaTime;
			float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / slamTime), 2f);
			m_rankText.rectTransform.localScale = Vector3.one * Mathf.Lerp(3f, 1f, k);
			yield return null;
		}
		m_rankText.rectTransform.localScale = Vector3.one;

		if (m_data.isNewRecord) StartCoroutine(BlinkRecord());

		StartCoroutine(Fade(m_leaderboardGroup, 0.4f));
		yield return Fade(m_buttonsGroup, 0.4f);

		m_buttonsGroup.interactable = true;
		m_buttonsGroup.blocksRaycasts = true;
		if (EventSystem.current != null && m_firstButton != null) EventSystem.current.SetSelectedGameObject(m_firstButton.gameObject);
	}

	private IEnumerator BlinkRecord()
	{
		while (true)
		{
			m_recordText.gameObject.SetActive(!m_recordText.gameObject.activeSelf);
			yield return new WaitForSecondsRealtime(0.35f);
		}
	}

	private static IEnumerator Fade(CanvasGroup group, float duration)
	{
		float t = 0f;
		while (t < duration)
		{
			t += Time.unscaledDeltaTime;
			group.alpha = Mathf.Clamp01(t / duration);
			yield return null;
		}
		group.alpha = 1f;
	}

	private static void SetAlpha(CanvasGroup group, float alpha)
	{
		if (group != null) group.alpha = alpha;
	}

	// ------------------------------------------------------------------ buttons

	private void OnRetry()
	{
		if (m_busy) return;
		RunStatsStore.ResetRun();
		Load(m_data.mapSceneName);
	}

	private void OnNextMap()
	{
		if (m_busy) return;
		RunStatsStore.ResetRun();
		Load(m_data.nextSceneName);
	}

	private void OnMainMenu()
	{
		if (m_busy) return;
		Load(string.IsNullOrEmpty(m_data.mainMenuSceneName) ? fallbackMenuScene : m_data.mainMenuSceneName);
	}

	private void Load(string sceneName)
	{
		m_busy = true;
		ZigzagSwipe.LoadScene(sceneName, () => m_busy = false);
	}

	// ------------------------------------------------------------------ helpers

	private Transform NewGroup(string name, out CanvasGroup group)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
		go.transform.SetParent(m_page, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
		group = go.GetComponent<CanvasGroup>();
		return go.transform;
	}

	// Text anchored to a corner of its parent: pos is measured from the top left (negative y goes down),
	// unless the parent is a bottom anchored button.
	private Text Label(Transform parent, string name, string value, int size, Color color, TextAnchor align, FontStyle style, Vector2 pos, Vector2 sizeDelta)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
		go.transform.SetParent(parent, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
		rect.pivot = new Vector2(0f, 1f);
		rect.anchoredPosition = pos;
		rect.sizeDelta = sizeDelta;

		var text = go.GetComponent<Text>();
		text.font = m_font;
		text.text = value;
		text.fontSize = size;
		text.fontStyle = style;
		text.color = color;
		text.alignment = align;
		text.horizontalOverflow = HorizontalWrapMode.Overflow;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		text.raycastTarget = false;
		return text;
	}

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

	// Sample data so the scene can be previewed on its own.
	private static ResultsData BuildPreviewData()
	{
		var run = new RunSummary { mapId = "Preview", timeSeconds = 95.4f, hitsTaken = 3, deaths = 0, spellsCast = 42, accuracyPercent = 72.5f };
		return new ResultsData
		{
			run = run,
			score = ScoreCalculator.Calculate(run),
			isNewRecord = true,
			dateIso = "",
			isFinalArea = false,
			nextSceneName = "",
			mapSceneName = "",
			mainMenuSceneName = "MainMenu"
		};
	}
}
