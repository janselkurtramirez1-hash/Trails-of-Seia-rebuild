using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Stage opening. Black bars slide in, the camera scrolls out over the first three quarters of the map while the title and
/// a few intro lines fade in, a white flash cuts to a fast scroll back to the start, then the player walks in from the left
/// edge of the first platform to where the scene places them. Plays once per run (not after a retry) and can be skipped
/// with Space or Enter. All the text is editable in the Inspector.
/// </summary>
public class StageIntroCinematic : MonoBehaviour
{
	[Header("Text")]
	[SerializeField] private string title = "STAGE 1";
	[SerializeField] private string subtitle = "The Road Home";
	[SerializeField] private string[] introLines =
	{
		"The village sleeps under a pink dusk.",
		"Beyond the rooftops, the old road waits.",
		"Seia walks it alone."
	};

	[Header("Camera")]
	[Tooltip("How far along the map (start to level end) the preview begins. It scrolls back from there to the start.")]
	[Range(0.1f, 1f)] [SerializeField] private float panFraction = 0.9f;
	[SerializeField] private float forwardDuration = 20f;
	[Tooltip("Camera height during the scroll. 0 = use the first camera division's height.")]
	[SerializeField] private float panHeight;

	[Header("Walk-in")]
	[Tooltip("Horizontal input fed to the player while walking in (1 = full speed).")]
	[Range(0.2f, 1f)] [SerializeField] private float walkInput = 0.6f;
	[SerializeField] private float walkTimeout = 12f;

	[Header("Look")]
	[Range(0.05f, 0.25f)] [SerializeField] private float barShare = 0.12f;
	[SerializeField] private Color titleColor = new Color(1f, 0.96f, 0.92f);
	[SerializeField] private Color subtitleColor = new Color(1f, 0.78f, 0.86f);

	[Header("Audio")]
	[Range(0f, 1f)] [SerializeField] private float ambienceVolume = 0.75f;
	[SerializeField] private float ambienceMinPitch = 0.82f;
	[SerializeField] private float ambienceMaxPitch = 1.08f;

	[Header("HUD")]
	[Tooltip("Hidden during the intro and faded in when the player gets control.")]
	[SerializeField] private GameObject[] hideDuringIntro;
	[Tooltip("How far (canvas units) the HUD sits off-screen before it slides in. Objects anchored to the top slide down, the rest slide up from the bottom.")]
	[SerializeField] private float hudSlideDistance = 260f;

	private const float referenceWidth = 1920f;
	private const float referenceHeight = 1080f;
	private const float skipLockout = 0.6f;
	private const float freshRunSeconds = 1f;
	private const float titleStart = 0.8f;
	private const float titleFadeIn = 1.6f;
	private const float titleHold = 2.8f;
	private const float titleFadeOut = 1.2f;
	private const float lineFade = 0.7f;

	/// <summary>True from the moment the intro starts until the player has control. The run timer waits for it.</summary>
	public static bool IsPlaying { get; private set; }

	private PlayerController m_player;
	private Rigidbody2D m_rb;
	private Camera m_cam;
	private Vector3 m_startCam;
	private Vector3 m_origin;
	private float m_endX;
	private float m_topY;
	private float m_walkStartX;

	private Canvas m_canvas;
	private RectTransform m_topBar;
	private RectTransform m_bottomBar;
	private float m_barHeight;
	private CanvasGroup m_titleGroup;
	private TextMeshProUGUI m_titleText;
	private CanvasGroup m_lineGroup;
	private TextMeshProUGUI m_lineText;
	private float m_lineBaseY;
	private CanvasGroup m_hintGroup;
	private Image m_fade;
	private GameObject m_walkGround;
	private readonly System.Collections.Generic.List<Collider2D> m_openedWalls = new System.Collections.Generic.List<Collider2D>();
	private CanvasGroup[] m_hud;
	private RectTransform[] m_hudRect;
	private Vector2[] m_hudHome;
	private float[] m_hudDir;
	private Coroutine m_textRoutine;
	private AudioSource m_ambienceSource;
	private float m_barOpen;
	private float m_elapsed;
	private bool m_finishing;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		IsPlaying = false;
	}

	private void Start()
	{
		// Retrying after a death reloads the scene; the run time keeps counting across reloads, so a fresh run is the only time to play.
		if (RunStatsStore.TimeSeconds >= freshRunSeconds) return;

		m_player = FindAnyObjectByType<PlayerController>();
		m_cam = Camera.main;
		if (m_player == null || m_cam == null) return;

		m_rb = m_player.GetComponent<Rigidbody2D>();
		m_origin = m_player.transform.position;
		m_startCam = m_cam.transform.position;

		LevelEndZone levelEnd = FindAnyObjectByType<LevelEndZone>();
		float endX = levelEnd != null ? levelEnd.transform.position.x : m_startCam.x + 1000f;
		m_endX = Mathf.Lerp(m_startCam.x, endX, panFraction);
		m_topY = panHeight > 0f ? panHeight : FirstDivisionHeight(m_startCam.y);

		BuildUi();
		SetBars(0f); // closed: pure black until they open
		SetCamera(1f); // the scroll begins near the end of the map
		PrepareHud();
		PlacePlayerAtWalkStart();

		IsPlaying = true;
		InputSystem.Blocked = true;
		StartCoroutine(Play());
	}

	private void OnDestroy()
	{
		StopAmbience();
		if (!IsPlaying) return;

		IsPlaying = false;
		InputSystem.Blocked = false;
		InputSystem.ScriptedMove = false;
		InputSystem.ScriptedHorizontal = 0f;
	}

	private void Update()
	{
		if (!IsPlaying || m_finishing) return;

		if (Time.timeScale < 0.01f) return; // skill tree or pause menu is open

		m_elapsed += Time.unscaledDeltaTime;
		if (m_elapsed < skipLockout) return;

		if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
		{
			m_finishing = true;
			StopAllCoroutines();
			StartCoroutine(SkipRoutine());
		}
	}

	private static float FirstDivisionHeight(float fallback)
	{
		CameraDivisionZone first = null;
		foreach (CameraDivisionZone zone in FindObjectsByType<CameraDivisionZone>(FindObjectsSortMode.None))
		{
			if (first == null || zone.ViewpointPosition.x < first.ViewpointPosition.x) first = zone;
		}

		return first != null ? first.ViewpointPosition.y : fallback;
	}

	// ---------------------------------------------------------------- sequence

private IEnumerator Play()
	{
		// The skill tree auto-opens in the first frames of a stage and freezes time. Stay black until it is closed.
		for (int i = 0; i < 4; i++) yield return null;
		while (Time.timeScale < 0.01f) yield return null;
		m_elapsed = 0f;

		// The bars already cover the whole screen, so dropping the black cover is invisible. The camera starts scrolling
		// back toward the start the moment they begin to open.
		SetFade(0f);
		m_barOpen = 0f;
		StartAmbience();
		m_textRoutine = StartCoroutine(TextTimeline());
		StartCoroutine(Tween(1.4f, t =>
		{
			m_barOpen = Ease(t);
			SetBars(m_barOpen);
			m_hintGroup.alpha = t * 0.6f;
		}));
		yield return Tween(forwardDuration, t =>
		{
			SetCamera(ScrollProgress(t));
			UpdateAmbienceForScroll(ScrollSpeed(t));
		});

		HideText();
		m_cam.transform.position = m_startCam;
		float endVol = m_ambienceSource != null ? m_ambienceSource.volume : ambienceVolume * 0.35f;
		float endPitch = m_ambienceSource != null ? m_ambienceSource.pitch : ambienceMinPitch;
		Coroutine barsOut = StartCoroutine(Tween(1f, t =>
		{
			float e = Ease(t);
			SetBarHeight(m_barHeight * (1f - e));
			m_hintGroup.alpha = (1f - t) * 0.6f;
			SetAmbience(Mathf.Lerp(endVol, 0f, e), Mathf.Lerp(endPitch, ambienceMinPitch * 0.92f, e));
		}));
		yield return Walk();
		yield return barsOut;

		Finish();
	}

private IEnumerator Walk()
	{
		InputSystem.ScriptedMove = true;
		InputSystem.ScriptedHorizontal = walkInput;

		// The player starts out of frame; the HUD slides in once they step into view.
		float viewLeft = m_startCam.x - HalfViewWidth();
		bool hudStarted = false;
		float waited = 0f;
		while (m_player.transform.position.x < m_origin.x - 0.05f && waited < walkTimeout)
		{
			waited += Time.deltaTime;
			if (!hudStarted && m_player.transform.position.x > viewLeft + 0.5f)
			{
				hudStarted = true;
				StartCoroutine(Tween(1.1f, t => SetHud(Ease(t))));
			}

			yield return null;
		}

		if (!hudStarted) StartCoroutine(Tween(1.1f, t => SetHud(Ease(t))));

		InputSystem.ScriptedHorizontal = 0f;
		InputSystem.ScriptedMove = false;
		SnapPlayer(m_origin.x);
	}

	private IEnumerator SkipRoutine()
	{
		float startVol = m_ambienceSource != null ? m_ambienceSource.volume : 0f;
		yield return Tween(0.3f, t => { SetFade(t); m_hintGroup.alpha = (1f - t) * 0.6f; SetAmbienceVolume(Mathf.Lerp(startVol, 0f, t)); });

		m_cam.transform.position = m_startCam;
		SnapPlayer(m_origin.x);
		InputSystem.ScriptedMove = false;
		InputSystem.ScriptedHorizontal = 0f;
		SetBarHeight(0f);
		HideText();
		SetHud(1f);

		yield return Tween(0.4f, t => SetFade(1f - t));
		Finish();
	}

	private void Finish()
	{
		StopAmbience();
		m_finishing = true;
		IsPlaying = false;
		InputSystem.Blocked = false;
		InputSystem.ScriptedMove = false;
		InputSystem.ScriptedHorizontal = 0f;
		SetHud(1f);

		if (m_canvas != null) Destroy(m_canvas.gameObject);
		if (m_walkGround != null) Destroy(m_walkGround);
		foreach (Collider2D wall in m_openedWalls)
		{
			if (wall != null) wall.enabled = true;
		}

		m_openedWalls.Clear();
		enabled = false;
	}

	private IEnumerator TextTimeline()
	{
		yield return new WaitForSeconds(titleStart);
		yield return Tween(titleFadeIn, t =>
		{
			float e = Ease(t);
			m_titleGroup.alpha = e;
			m_titleText.characterSpacing = Mathf.Lerp(40f, 14f, e);
			m_titleGroup.transform.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, e);
		});
		yield return new WaitForSeconds(titleHold);
		yield return Tween(titleFadeOut, t => m_titleGroup.alpha = 1f - Ease(t));

		if (introLines == null || introLines.Length == 0) yield break;

		float remaining = forwardDuration - (titleStart + titleFadeIn + titleHold + titleFadeOut) - 1.2f;
		float perLine = Mathf.Max(1.4f, remaining / introLines.Length);
		float hold = Mathf.Max(0.4f, perLine - lineFade * 2f);

		yield return new WaitForSeconds(0.3f);
		foreach (string line in introLines)
		{
			m_lineText.text = line;
			yield return Tween(lineFade, t =>
			{
				m_lineGroup.alpha = Ease(t);
				SetLineY(Mathf.Lerp(-14f, 0f, Ease(t)));
			});
			yield return new WaitForSeconds(hold);
			yield return Tween(lineFade, t => m_lineGroup.alpha = 1f - Ease(t));
		}
	}

	private void HideText()
	{
		if (m_textRoutine != null) StopCoroutine(m_textRoutine);
		m_textRoutine = null;
		m_titleGroup.alpha = 0f;
		m_lineGroup.alpha = 0f;
	}

	private void StartAmbience()
	{
		if (!Sfx.Enabled) return;
		AudioClip clip = Sfx.Get("intro_ambience");
		if (clip == null) return;

		if (m_ambienceSource == null)
		{
			m_ambienceSource = gameObject.AddComponent<AudioSource>();
			m_ambienceSource.playOnAwake = false;
			m_ambienceSource.spatialBlend = 0f;
			m_ambienceSource.loop = false;
		}
		m_ambienceSource.clip = clip;
		m_ambienceSource.volume = 0f;
		m_ambienceSource.pitch = ambienceMinPitch;
		m_ambienceSource.Play();
	}

	private void UpdateAmbienceForScroll(float speed01)
	{
		if (m_ambienceSource == null) return;
		float vol = Mathf.Lerp(ambienceVolume * 0.35f, ambienceVolume, speed01) * m_barOpen;
		float pitch = Mathf.Lerp(ambienceMinPitch, ambienceMaxPitch, speed01);
		SetAmbience(vol, pitch);
	}

	private void SetAmbience(float volume, float pitch)
	{
		if (m_ambienceSource == null) return;
		m_ambienceSource.volume = Mathf.Clamp01(volume);
		m_ambienceSource.pitch = pitch;
	}

	private void SetAmbienceVolume(float volume)
	{
		if (m_ambienceSource != null) m_ambienceSource.volume = Mathf.Clamp01(volume);
	}

	private void StopAmbience()
	{
		if (m_ambienceSource == null) return;
		m_ambienceSource.Stop();
		Destroy(m_ambienceSource);
		m_ambienceSource = null;
	}

	// ---------------------------------------------------------------- helpers

	private IEnumerator Tween(float duration, System.Action<float> apply)
	{
		float t = 0f;
		while (t < duration)
		{
			t += Time.deltaTime;
			apply(Mathf.Clamp01(t / duration));
			yield return null;
		}

		apply(1f);
	}

	private static float Ease(float t)
	{
		return t * t * t * (t * (t * 6f - 15f) + 10f);
	}

	private void SetCamera(float p)
	{
		float x = Mathf.Lerp(m_startCam.x, m_endX, p);
		float y = Mathf.Lerp(m_startCam.y, m_topY, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.12f)));
		m_cam.transform.position = new Vector3(x, y, m_startCam.z);
	}

	/// <summary>Normalized camera scroll speed (0..1) matching the ease-in / cruise / ease-out curve of ScrollProgress.</summary>
	private static float ScrollSpeed(float t)
	{
		const float easeIn = 0.05f;
		const float easeOut = 0.12f;
		if (t < easeIn) return Mathf.Clamp01(t / easeIn);
		if (t <= 1f - easeOut) return 1f;
		return Mathf.Clamp01((1f - t) / easeOut);
	}

	/// <summary>Constant-speed scroll (eased in at the start) with one jump forward at the halfway flash.</summary>
private static float ScrollProgress(float t)
	{
		// Constant-speed scroll, eased in at the start and out at the end. Returns 1 (far point) down to 0 (stage start).
		const float easeIn = 0.05f;
		const float easeOut = 0.12f;
		float total = 1f - easeIn * 0.5f - easeOut * 0.5f;
		float f;
		if (t < easeIn) f = t * t / (2f * easeIn);
		else if (t <= 1f - easeOut) f = t - easeIn * 0.5f;
		else
		{
			float s = t - (1f - easeOut);
			f = (1f - easeOut - easeIn * 0.5f) + s - s * s / (2f * easeOut);
		}

		return 1f - f / total;
	}


private void PlacePlayerAtWalkStart()
	{
		// Start just outside the left edge of the first view so the player walks in from out of frame.
		int mask = m_player.GroundMask.value;
		float target = Mathf.Min(m_startCam.x - HalfViewWidth() - 2f, m_origin.x);

		RaycastHit2D under = Physics2D.Raycast(new Vector2(m_origin.x, m_origin.y + 2f), Vector2.down, 20f, mask);
		float groundY = under.collider != null ? under.point.y : m_origin.y - 1f;

		float edge = m_origin.x;
		for (int i = 0; i < 400; i++)
		{
			float x = m_origin.x - i * 0.25f;
			if (!Physics2D.Raycast(new Vector2(x, m_origin.y + 2f), Vector2.down, 20f, mask)) break;
			edge = x;
		}

		// The platform ends inside the view: lay an invisible floor under the off-screen stretch so the player can walk in.
		if (edge > target)
		{
			float left = target - 3f;
			float right = edge + 0.5f;
			m_walkGround = new GameObject("IntroWalkGround");
			m_walkGround.layer = LayerFromMask(mask);
			m_walkGround.transform.position = new Vector3((left + right) * 0.5f, groundY - 1f, 0f);
			m_walkGround.AddComponent<BoxCollider2D>().size = new Vector2(right - left, 2f);
		}

		// Invisible walls (like the one that keeps the player inside the stage) sit between the off-screen start and the
		// spawn point. Open them for the walk-in; Finish puts them back.
		Vector2 pathMin = new Vector2(target - 1f, groundY + 0.3f);
		Vector2 pathMax = new Vector2(m_origin.x, groundY + 6f);
		foreach (Collider2D wall in Physics2D.OverlapAreaAll(pathMin, pathMax, mask))
		{
			if (wall.isTrigger || !wall.enabled) continue;
			if (wall.bounds.max.y - groundY < 1f) continue; // flat ground, keep it

			wall.enabled = false;
			m_openedWalls.Add(wall);
		}

		m_walkStartX = target;
		SnapPlayer(m_walkStartX);
	}

	private void SnapPlayer(float x)
	{
		Vector3 p = m_player.transform.position;
		p.x = x;
		m_player.transform.position = p;
		m_rb.position = p;
		m_rb.linearVelocity = Vector2.zero;
		foreach (TrailRenderer trail in m_player.GetComponentsInChildren<TrailRenderer>()) trail.Clear();
		Physics2D.SyncTransforms();
	}

private float HalfViewWidth()
	{
		return m_cam.orthographic ? m_cam.orthographicSize * m_cam.aspect : 14f;
	}

	private static int LayerFromMask(int mask)
	{
		for (int i = 0; i < 32; i++)
		{
			if ((mask & (1 << i)) != 0) return i;
		}

		return 0;
	}


private void PrepareHud()
	{
		if (hideDuringIntro == null) return;

		int n = hideDuringIntro.Length;
		m_hud = new CanvasGroup[n];
		m_hudRect = new RectTransform[n];
		m_hudHome = new Vector2[n];
		m_hudDir = new float[n];
		for (int i = 0; i < n; i++)
		{
			if (hideDuringIntro[i] == null) continue;

			CanvasGroup group = hideDuringIntro[i].GetComponent<CanvasGroup>();
			if (group == null) group = hideDuringIntro[i].AddComponent<CanvasGroup>();
			m_hud[i] = group;
			m_hudRect[i] = hideDuringIntro[i].transform as RectTransform;
			if (m_hudRect[i] == null) continue;

			m_hudHome[i] = m_hudRect[i].anchoredPosition;
			m_hudDir[i] = m_hudRect[i].anchorMin.y >= 0.5f ? 1f : -1f; // +1 = waits above the screen, -1 = below
		}

		SetHud(0f);
	}

private void SetHud(float k)
	{
		if (m_hud == null) return;

		for (int i = 0; i < m_hud.Length; i++)
		{
			if (m_hud[i] == null) continue;

			m_hud[i].alpha = Mathf.Clamp01(k * 2f);
			if (m_hudRect[i] != null) m_hudRect[i].anchoredPosition = m_hudHome[i] + new Vector2(0f, m_hudDir[i] * hudSlideDistance * (1f - k));
		}
	}

	// ---------------------------------------------------------------- ui

	private void BuildUi()
	{
		var root = new GameObject("StageIntroCanvas");
		root.transform.SetParent(transform, false);
		m_canvas = root.AddComponent<Canvas>();
		m_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		m_canvas.sortingOrder = 200;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(referenceWidth, referenceHeight);
		scaler.matchWidthOrHeight = 0.5f;

		m_barHeight = referenceHeight * barShare;
		m_topBar = CreateBar(root.transform, "TopBar", 1f);
		m_bottomBar = CreateBar(root.transform, "BottomBar", 0f);

		RectTransform titleRoot = NewRect("Title", root.transform);
		titleRoot.anchorMin = titleRoot.anchorMax = new Vector2(0.5f, 0.6f);
		titleRoot.sizeDelta = new Vector2(1600f, 320f);
		m_titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
		m_titleGroup.alpha = 0f;

		m_titleText = NewText("Heading", titleRoot, title, 130f, titleColor, FontStyles.Bold, 14f);
		m_titleText.rectTransform.anchoredPosition = new Vector2(0f, 55f);

		RectTransform rule = NewRect("Rule", titleRoot);
		rule.sizeDelta = new Vector2(360f, 3f);
		rule.anchoredPosition = new Vector2(0f, -15f);
		var ruleImage = rule.gameObject.AddComponent<Image>();
		ruleImage.color = new Color(subtitleColor.r, subtitleColor.g, subtitleColor.b, 0.7f);
		ruleImage.raycastTarget = false;

		TextMeshProUGUI sub = NewText("Subtitle", titleRoot, subtitle, 46f, subtitleColor, FontStyles.Italic, 6f);
		sub.rectTransform.anchoredPosition = new Vector2(0f, -75f);

		m_lineText = NewText("IntroLine", m_canvas.transform, string.Empty, 46f, titleColor, FontStyles.Italic, 4f);
		m_lineText.rectTransform.anchorMin = m_lineText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
		m_lineBaseY = m_barHeight + 110f;
		SetLineY(0f);
		m_lineGroup = m_lineText.gameObject.AddComponent<CanvasGroup>();
		m_lineGroup.alpha = 0f;

		TextMeshProUGUI hint = NewText("SkipHint", m_canvas.transform, "SPACE   skip", 24f, Color.white, FontStyles.Normal, 6f);
		hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(1f, 0f);
		hint.rectTransform.pivot = new Vector2(1f, 0f);
		hint.rectTransform.anchoredPosition = new Vector2(-48f, 40f);
		hint.alignment = TextAlignmentOptions.Right;
		m_hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
		m_hintGroup.alpha = 0f;

		m_fade = NewFullscreenImage("Fade", Color.black);
	}

private void SetBars(float open)
	{
		// 0 = bars meet in the middle (pure black screen), 1 = letterbox.
		SetBarHeight(Mathf.Lerp(referenceHeight * 0.5f, m_barHeight, open));
	}

	private void SetBarHeight(float height)
	{
		m_topBar.sizeDelta = new Vector2(0f, height);
		m_bottomBar.sizeDelta = new Vector2(0f, height);
	}

	private void SetLineY(float offset)
	{
		m_lineText.rectTransform.anchoredPosition = new Vector2(0f, m_lineBaseY + offset);
	}

	private void SetFade(float alpha)
	{
		Color c = m_fade.color;
		c.a = alpha;
		m_fade.color = c;
	}



	private static RectTransform NewRect(string objectName, Transform parent)
	{
		var go = new GameObject(objectName, typeof(RectTransform));
		go.transform.SetParent(parent, false);
		return go.GetComponent<RectTransform>();
	}

	private static RectTransform CreateBar(Transform parent, string barName, float anchorY)
	{
		RectTransform rect = NewRect(barName, parent);
		rect.anchorMin = new Vector2(0f, anchorY);
		rect.anchorMax = new Vector2(1f, anchorY);
		rect.pivot = new Vector2(0.5f, anchorY);
		rect.anchoredPosition = Vector2.zero;
		rect.sizeDelta = Vector2.zero;
		var image = rect.gameObject.AddComponent<Image>();
		image.color = Color.black;
		image.raycastTarget = false;
		return rect;
	}

	private static TextMeshProUGUI NewText(string objectName, Transform parent, string text, float size, Color color, FontStyles style, float spacing)
	{
		RectTransform rect = NewRect(objectName, parent);
		rect.sizeDelta = new Vector2(1600f, size * 1.6f);
		var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
		label.text = text;
		label.fontSize = size;
		label.color = color;
		label.fontStyle = style;
		label.alignment = TextAlignmentOptions.Center;
		label.characterSpacing = spacing;
		label.raycastTarget = false;
		return label;
	}

	private Image NewFullscreenImage(string objectName, Color color)
	{
		RectTransform rect = NewRect(objectName, m_canvas.transform);
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
		var image = rect.gameObject.AddComponent<Image>();
		image.color = color;
		image.raycastTarget = false;
		return image;
	}
}
