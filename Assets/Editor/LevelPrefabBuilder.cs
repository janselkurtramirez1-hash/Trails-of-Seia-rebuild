using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools/Build Level and UI Prefabs. Builds, in edit mode, the screen wipe, results screen, leaderboard panel, boss health
/// bar, transition zone and destination, level end zone and run stats tracker prefabs from UI Images, Text and basic shapes.
/// Also: Tools/Generate Iris Texture writes IrisHole.png, a real asset the designer can replace.
/// </summary>
public static class LevelPrefabBuilder
{
	private const string uiFolder = "Assets/Prefabs/UI"; //UI prefabs
	private const string levelFolder = "Assets/Prefabs/Level"; //Level prefabs
	private const string irisAssetPath = "Assets/Sprites/UI/IrisHole.png"; //Iris texture
	private const int irisTextureSize = 512; //Iris texture width and height in pixels
	private const float irisEdgeSize = 400000f; //Size of the black edge images that extend past the hole

	private static readonly Color navy = new Color(0.06f, 0.07f, 0.17f, 0.96f);
	private static readonly Color lightText = new Color(0.93f, 0.9f, 1f, 1f);
	private static readonly Color pinkText = new Color(1f, 0.5f, 0.75f, 1f);
	private static readonly Color peachText = new Color(1f, 0.78f, 0.6f, 1f);
	private static readonly Color purpleAccent = new Color(0.45f, 0.3f, 0.7f, 1f);
	private static readonly Color alphaBlue = new Color(0.4f, 0.6f, 1f, 0.18f);

	[MenuItem("Tools/Build Level and UI Prefabs")]
	public static void BuildAll()
	{
		BuilderUtil.GenerateShapeSprites();
		GenerateIrisTexture();

		BuildScreenWipe();
		GameObject leaderboard = BuildLeaderboardPanel();
		BuildResultsScreen(leaderboard);
		BuildBossHealthBar();

		BuildAreaTransitionZone();
		BuildTransitionDestination();
		BuildLevelEndZone();
		BuildRunStatsTracker();

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log("Level and UI prefabs built under Assets/Prefabs/UI and Assets/Prefabs/Level.");
	}

	// ------------------------------------------------------------------ iris texture

	/// <summary>Writes IrisHole.png: opaque black everywhere except a transparent circle that touches the image edges.</summary>
	[MenuItem("Tools/Generate Iris Texture")]
	public static void GenerateIrisTexture()
	{
		BuilderUtil.EnsureFolder(BuilderUtil.UiSpriteFolder);
		float radius = irisTextureSize * 0.5f;
		Vector2 center = new Vector2(radius, radius);

		BuilderUtil.WriteSprite(BuilderUtil.UiSpriteFolder, "IrisHole", irisTextureSize, irisTextureSize, 100f, Vector4.zero, (x, y) =>
		{
			float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
			return Mathf.Clamp01(distance - radius + 1f);
		});

		// WriteSprite makes the texture white; the iris must be black. Re-tint through the image colour in the prefab.
		AssetDatabase.Refresh();
	}

	// ------------------------------------------------------------------ UI helpers

	private static RectTransform NewUi(string objectName, Transform parent)
	{
		var go = new GameObject(objectName, typeof(RectTransform));
		go.transform.SetParent(parent, false);
		return (RectTransform)go.transform;
	}

	private static void Stretch(RectTransform rect)
	{
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
	}

	private static void Place(RectTransform rect, Vector2 anchoredPosition, Vector2 size)
	{
		rect.anchorMin = new Vector2(0.5f, 0.5f);
		rect.anchorMax = new Vector2(0.5f, 0.5f);
		rect.pivot = new Vector2(0.5f, 0.5f);
		rect.anchoredPosition = anchoredPosition;
		rect.sizeDelta = size;
	}

	private static Image AddImage(RectTransform rect, Color color, Sprite sprite = null, bool sliced = false)
	{
		var image = rect.gameObject.AddComponent<Image>();
		image.color = color;
		image.raycastTarget = false;
		if (sprite != null)
		{
			image.sprite = sprite;
			image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
		}
		return image;
	}

	private static Text AddText(Transform parent, string objectName, string content, int fontSize, TextAnchor anchor, Color color, Vector2 position, Vector2 size, FontStyle style = FontStyle.Bold)
	{
		RectTransform rect = NewUi(objectName, parent);
		Place(rect, position, size);

		var text = rect.gameObject.AddComponent<Text>();
		text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		text.text = content;
		text.fontSize = fontSize;
		text.fontStyle = style;
		text.alignment = anchor;
		text.color = color;
		text.raycastTarget = false;
		text.horizontalOverflow = HorizontalWrapMode.Overflow;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		return text;
	}

	private static Canvas AddOverlayCanvas(GameObject root, int sortingOrder, bool raycaster)
	{
		var canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = sortingOrder;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		if (raycaster) root.AddComponent<GraphicRaycaster>();
		return canvas;
	}

	private static Sprite UiSprite(string name)
	{
		return BuilderUtil.GetSprite(name);
	}

	// ------------------------------------------------------------------ ScreenWipe

	private static void BuildScreenWipe()
	{
		var root = new GameObject("ScreenWipe", typeof(RectTransform));
		AddOverlayCanvas(root, 999, false);
		var group = root.AddComponent<CanvasGroup>();
		group.alpha = 0f;
		group.blocksRaycasts = false;
		var wipe = root.AddComponent<ScreenWipe>();

		Sprite square = UiSprite("Square");

		RectTransform left = NewUi("PanelLeft", root.transform);
		left.anchorMin = new Vector2(0f, 0f);
		left.anchorMax = new Vector2(0.5f, 1f);
		left.offsetMin = Vector2.zero;
		left.offsetMax = Vector2.zero;
		AddImage(left, Color.black, square);

		RectTransform right = NewUi("PanelRight", root.transform);
		right.anchorMin = new Vector2(0.5f, 0f);
		right.anchorMax = new Vector2(1f, 1f);
		right.offsetMin = Vector2.zero;
		right.offsetMax = Vector2.zero;
		AddImage(right, Color.black, square);

		RectTransform slide = NewUi("PanelSlide", root.transform);
		Stretch(slide);
		AddImage(slide, Color.black, square);

		RectTransform fade = NewUi("FadeImage", root.transform);
		Stretch(fade);
		Image fadeImage = AddImage(fade, new Color(0f, 0f, 0f, 0f), square);

		RectTransform iris = NewUi("IrisRoot", root.transform);
		Place(iris, Vector2.zero, new Vector2(1000f, 1000f));

		RectTransform hole = NewUi("HoleImage", iris);
		Place(hole, Vector2.zero, new Vector2(1000f, 1000f));
		var holeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(irisAssetPath);
		AddImage(hole, Color.black, holeSprite);

		AddEdge(iris, "EdgeTop", new Vector2(0.5f, 0f), new Vector2(0f, 500f), new Vector2(irisEdgeSize, irisEdgeSize));
		AddEdge(iris, "EdgeBottom", new Vector2(0.5f, 1f), new Vector2(0f, -500f), new Vector2(irisEdgeSize, irisEdgeSize));
		AddEdge(iris, "EdgeLeft", new Vector2(1f, 0.5f), new Vector2(-500f, 0f), new Vector2(irisEdgeSize, irisEdgeSize));
		AddEdge(iris, "EdgeRight", new Vector2(0f, 0.5f), new Vector2(500f, 0f), new Vector2(irisEdgeSize, irisEdgeSize));

		BuilderUtil.SetObject(wipe, "group", group);
		BuilderUtil.SetObject(wipe, "panelLeft", left);
		BuilderUtil.SetObject(wipe, "panelRight", right);
		BuilderUtil.SetObject(wipe, "panelSlide", slide);
		BuilderUtil.SetObject(wipe, "fadeImage", fadeImage);
		BuilderUtil.SetObject(wipe, "irisRoot", iris);

		BuilderUtil.SavePrefab(root, uiFolder + "/ScreenWipe.prefab");
	}

	private static void AddEdge(RectTransform parent, string edgeName, Vector2 pivot, Vector2 position, Vector2 size)
	{
		RectTransform edge = NewUi(edgeName, parent);
		edge.anchorMin = new Vector2(0.5f, 0.5f);
		edge.anchorMax = new Vector2(0.5f, 0.5f);
		edge.pivot = pivot;
		edge.anchoredPosition = position;
		edge.sizeDelta = size;
		AddImage(edge, Color.black, UiSprite("Square"));
	}

	// ------------------------------------------------------------------ LeaderboardPanel

	private static GameObject BuildLeaderboardPanel()
	{
		const int rowCount = 5;
		const float rowHeight = 52f;

		var root = new GameObject("LeaderboardPanel", typeof(RectTransform));
		Place((RectTransform)root.transform, Vector2.zero, new Vector2(600f, 330f));
		var panel = root.AddComponent<LeaderboardPanel>();

		AddImage((RectTransform)root.transform, new Color(0f, 0f, 0f, 0.25f), UiSprite("RoundedSquare"), true);
		AddText(root.transform, "Title", "TOP RUNS", 28, TextAnchor.MiddleCenter, peachText, new Vector2(0f, 145f), new Vector2(560f, 40f));

		for (int i = 0; i < rowCount; i++)
		{
			RectTransform row = NewUi("Row" + (i + 1), root.transform);
			Place(row, new Vector2(0f, 95f - i * rowHeight), new Vector2(580f, 46f));
			Image background = AddImage(row, new Color(1f, 1f, 1f, 0.06f), UiSprite("Square"));

			Text rank = AddText(row, "Rank", "-", 30, TextAnchor.MiddleCenter, pinkText, new Vector2(-240f, 0f), new Vector2(80f, 44f));
			Text score = AddText(row, "Score", "0", 30, TextAnchor.MiddleCenter, lightText, new Vector2(-90f, 0f), new Vector2(200f, 44f));
			Text time = AddText(row, "Time", "00:00.00", 28, TextAnchor.MiddleCenter, lightText, new Vector2(100f, 0f), new Vector2(170f, 44f));
			Text date = AddText(row, "Date", "", 24, TextAnchor.MiddleCenter, new Color(0.75f, 0.75f, 0.85f, 1f), new Vector2(235f, 0f), new Vector2(130f, 44f));

			BuilderUtil.SetObjectInElement(panel, "rows", i, rowCount, "root", row.gameObject);
			BuilderUtil.SetObjectInElement(panel, "rows", i, rowCount, "rankText", rank);
			BuilderUtil.SetObjectInElement(panel, "rows", i, rowCount, "scoreText", score);
			BuilderUtil.SetObjectInElement(panel, "rows", i, rowCount, "timeText", time);
			BuilderUtil.SetObjectInElement(panel, "rows", i, rowCount, "dateText", date);
			BuilderUtil.SetObjectInElement(panel, "rows", i, rowCount, "background", background);
			row.gameObject.SetActive(false);
		}

		return BuilderUtil.SavePrefab(root, uiFolder + "/LeaderboardPanel.prefab");
	}

	// ------------------------------------------------------------------ ResultsScreen

	private static void BuildResultsScreen(GameObject leaderboardPrefab)
	{
		var root = new GameObject("ResultsScreen", typeof(RectTransform));
		AddOverlayCanvas(root, 900, true);
		var canvasGroup = root.AddComponent<CanvasGroup>();
		var results = root.AddComponent<ResultsScreen>();

		RectTransform dimRect = NewUi("Dim", root.transform);
		Stretch(dimRect);
		Image dim = AddImage(dimRect, new Color(0f, 0f, 0f, 0f), UiSprite("Square"));

		RectTransform panelRect = NewUi("Panel", root.transform);
		Place(panelRect, Vector2.zero, new Vector2(1500f, 940f));
		AddImage(panelRect, navy, UiSprite("RoundedSquare"), true);

		Text title = AddText(panelRect, "Title", "MAP CLEARED", 84, TextAnchor.MiddleCenter, lightText, new Vector2(0f, 390f), new Vector2(1300f, 110f));

		// The five stat rows.
		RectTransform rowsRoot = NewUi("Rows", panelRect);
		Place(rowsRoot, Vector2.zero, new Vector2(10f, 10f));
		string[] labels = { "TIME", "HITS TAKEN", "DEATHS", "SPELLS CAST", "ACCURACY" };
		string[] names = { "RowTime", "RowHits", "RowDeaths", "RowSpells", "RowAccuracy" };
		for (int i = 0; i < labels.Length; i++)
		{
			RectTransform row = NewUi(names[i], rowsRoot);
			Place(row, new Vector2(-370f, 250f - i * 85f), new Vector2(700f, 70f));
			AddImage(row, alphaBlue, UiSprite("Square"));

			AddText(row, "Label", labels[i], 36, TextAnchor.MiddleLeft, peachText, new Vector2(-120f, 0f), new Vector2(380f, 64f));
			Text value = AddText(row, "Value", "0", 40, TextAnchor.MiddleCenter, lightText, new Vector2(120f, 0f), new Vector2(240f, 64f));
			Text points = AddText(row, "Points", "+0", 36, TextAnchor.MiddleCenter, pinkText, new Vector2(280f, 0f), new Vector2(150f, 64f));

			BuilderUtil.SetObjectInElement(results, "rows", i, labels.Length, "root", row.gameObject);
			BuilderUtil.SetObjectInElement(results, "rows", i, labels.Length, "valueText", value);
			BuilderUtil.SetObjectInElement(results, "rows", i, labels.Length, "pointsText", points);
		}

		RectTransform scoreRow = NewUi("ScoreRow", panelRect);
		Place(scoreRow, new Vector2(-370f, -190f), new Vector2(700f, 110f));
		AddImage(scoreRow, new Color(purpleAccent.r, purpleAccent.g, purpleAccent.b, 0.35f), UiSprite("Square"));
		AddText(scoreRow, "Label", "FINAL SCORE", 34, TextAnchor.MiddleLeft, peachText, new Vector2(-170f, 0f), new Vector2(330f, 90f));
		Text scoreValue = AddText(scoreRow, "Value", "0", 76, TextAnchor.MiddleRight, lightText, new Vector2(150f, 0f), new Vector2(380f, 100f));

		Text rank = AddText(panelRect, "RankStamp", "S", 320, TextAnchor.MiddleCenter, Color.white, new Vector2(400f, 230f), new Vector2(400f, 360f));
		Text newRecord = AddText(panelRect, "NewRecord", "NEW RECORD!", 52, TextAnchor.MiddleCenter, pinkText, new Vector2(400f, 30f), new Vector2(560f, 70f));

		// The leaderboard prefab, nested inside the results screen.
		var leaderboardInstance = (GameObject)PrefabUtility.InstantiatePrefab(leaderboardPrefab, panelRect);
		var leaderboardRect = (RectTransform)leaderboardInstance.transform;
		leaderboardRect.anchoredPosition = new Vector2(400f, -210f);
		var leaderboardGroup = leaderboardInstance.AddComponent<CanvasGroup>();
		leaderboardGroup.alpha = 0f;

		RectTransform buttonsRect = NewUi("Buttons", panelRect);
		Place(buttonsRect, new Vector2(0f, -400f), new Vector2(1300f, 90f));
		var buttonsGroup = buttonsRect.gameObject.AddComponent<CanvasGroup>();
		buttonsGroup.alpha = 0f;
		buttonsGroup.interactable = false;
		buttonsGroup.blocksRaycasts = false;

		Button retry = AddButton(buttonsRect, "RetryButton", "RETRY", new Vector2(-420f, 0f));
		Button next = AddButton(buttonsRect, "NextMapButton", "NEXT MAP", new Vector2(0f, 0f));
		Button menu = AddButton(buttonsRect, "MainMenuButton", "MAIN MENU", new Vector2(420f, 0f));
		UnityEventTools.AddPersistentListener(retry.onClick, results.OnRetryClicked);
		UnityEventTools.AddPersistentListener(next.onClick, results.OnNextMapClicked);
		UnityEventTools.AddPersistentListener(menu.onClick, results.OnMainMenuClicked);

		BuilderUtil.SetObject(results, "canvasGroup", canvasGroup);
		BuilderUtil.SetObject(results, "dim", dim);
		BuilderUtil.SetObject(results, "panel", panelRect);
		BuilderUtil.SetObject(results, "titleText", title);
		BuilderUtil.SetObject(results, "scoreRow", scoreRow.gameObject);
		BuilderUtil.SetObject(results, "scoreValueText", scoreValue);
		BuilderUtil.SetObject(results, "rankStampText", rank);
		BuilderUtil.SetObject(results, "newRecordText", newRecord);
		BuilderUtil.SetObject(results, "leaderboard", leaderboardInstance.GetComponent<LeaderboardPanel>());
		BuilderUtil.SetObject(results, "leaderboardGroup", leaderboardGroup);
		BuilderUtil.SetObject(results, "buttonsGroup", buttonsGroup);
		BuilderUtil.SetObject(results, "retryButton", retry);
		BuilderUtil.SetObject(results, "nextMapButton", next);
		BuilderUtil.SetObject(results, "mainMenuButton", menu);

		// Off until a LevelEndZone calls Show().
		root.SetActive(false);
		BuilderUtil.SavePrefab(root, uiFolder + "/ResultsScreen.prefab");
	}

	private static Button AddButton(RectTransform parent, string buttonName, string label, Vector2 position)
	{
		RectTransform rect = NewUi(buttonName, parent);
		Place(rect, position, new Vector2(360f, 80f));
		Image image = AddImage(rect, new Color(0.9f, 0.9f, 0.95f, 1f), UiSprite("RoundedSquare"), true);
		image.raycastTarget = true;

		var button = rect.gameObject.AddComponent<Button>();
		button.targetGraphic = image;
		ColorBlock colors = button.colors;
		colors.normalColor = new Color(0.85f, 0.85f, 0.92f, 1f);
		colors.highlightedColor = Color.white;
		colors.selectedColor = new Color(1f, 0.8f, 0.9f, 1f);
		colors.pressedColor = new Color(0.65f, 0.65f, 0.75f, 1f);
		button.colors = colors;

		AddText(rect, "Label", label, 38, TextAnchor.MiddleCenter, new Color(0.1f, 0.08f, 0.2f, 1f), Vector2.zero, new Vector2(340f, 70f));
		return button;
	}

	// ------------------------------------------------------------------ BossHealthBar

	private static void BuildBossHealthBar()
	{
		var root = new GameObject("BossHealthBar", typeof(RectTransform));
		AddOverlayCanvas(root, 800, false);
		var bar = root.AddComponent<BossHealthBar>();

		RectTransform shown = NewUi("Root", root.transform);
		Stretch(shown);

		RectTransform back = NewUi("Back", shown);
		back.anchorMin = back.anchorMax = new Vector2(0.5f, 1f);
		back.pivot = new Vector2(0.5f, 1f);
		back.anchoredPosition = new Vector2(0f, -70f);
		back.sizeDelta = new Vector2(840f, 36f);
		AddImage(back, new Color(0f, 0f, 0f, 0.75f), UiSprite("Square"));

		RectTransform fillRect = NewUi("Fill", back);
		Stretch(fillRect);
		fillRect.offsetMin = new Vector2(4f, 4f);
		fillRect.offsetMax = new Vector2(-4f, -4f);
		Image fill = AddImage(fillRect, new Color(1f, 0.4f, 0.15f, 1f), UiSprite("Square"));
		fill.type = Image.Type.Filled;
		fill.fillMethod = Image.FillMethod.Horizontal;
		fill.fillOrigin = 0;
		fill.fillAmount = 1f;

		Text name = AddText(shown, "BossName", "BLAZARD", 34, TextAnchor.MiddleCenter, peachText, new Vector2(0f, 0f), new Vector2(600f, 44f));
		name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(0.5f, 1f);
		name.rectTransform.anchoredPosition = new Vector2(0f, -40f);

		BuilderUtil.SetObject(bar, "root", shown.gameObject);
		BuilderUtil.SetObject(bar, "fill", fill);
		BuilderUtil.SetObject(bar, "bossNameText", name);

		BuilderUtil.SavePrefab(root, uiFolder + "/BossHealthBar.prefab");
	}

	// ------------------------------------------------------------------ level prefabs

	private static void BuildAreaTransitionZone()
	{
		var root = new GameObject("AreaTransitionZone");
		var box = root.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(2f, 6f);
		box.offset = new Vector2(0f, 3f);
		root.AddComponent<AreaTransitionZone>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Portal", "Square", new Color(0.5f, 0.8f, 1f, 0.2f), new Vector3(0f, 3f, 0f), new Vector3(2f, 6f, 1f), 0);

		BuilderUtil.SavePrefab(root, levelFolder + "/AreaTransitionZone.prefab");
	}

	private static void BuildTransitionDestination()
	{
		var root = new GameObject("TransitionDestination");
		root.AddComponent<TransitionDestination>();
		BuilderUtil.SavePrefab(root, levelFolder + "/TransitionDestination.prefab");
	}

	private static void BuildLevelEndZone()
	{
		var root = new GameObject("LevelEndZone");
		var box = root.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(2.4f, 6f);
		box.offset = new Vector2(0f, 3f);
		root.AddComponent<LevelEndZone>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Pad", "Circle", new Color(1f, 0.85f, 0.4f, 0.9f), new Vector3(0f, 0.1f, 0f), new Vector3(2.6f, 0.4f, 1f), 1);
		BuilderUtil.AddShape(visual.transform, "PadGlow", "Circle", new Color(1f, 0.95f, 0.7f, 0.4f), new Vector3(0f, 0.15f, 0f), new Vector3(3.2f, 0.7f, 1f), 0);
		BuilderUtil.AddShape(visual.transform, "LightColumn", "Square", new Color(1f, 0.95f, 0.7f, 0.25f), new Vector3(0f, 3.1f, 0f), new Vector3(1.8f, 6f, 1f), 0);

		BuilderUtil.SavePrefab(root, levelFolder + "/LevelEndZone.prefab");
	}

	private static void BuildRunStatsTracker()
	{
		var root = new GameObject("RunStatsTracker");
		root.AddComponent<RunStatsTracker>();
		BuilderUtil.SavePrefab(root, levelFolder + "/RunStatsTracker.prefab");
	}
}
