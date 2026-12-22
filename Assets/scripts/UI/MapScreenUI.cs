using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public class Stage1ShowcaseArt
{
	public Sprite sky;
	public Sprite cloud1;
	public Sprite cloud2;
	public Sprite cloud3;
	public Sprite hills;
	public Sprite tree1;
	public Sprite tree2;
	public Sprite tree3;
	public Sprite house1;
	public Sprite house2;
	public Sprite fence;
	public Sprite lampPost;
	public Sprite bush1;
	public Sprite bush2;
	public Sprite longGroundPlatform;
	public Sprite groundPlatform;
	public Sprite floatingPlatform;
}

/// <summary>
/// Pause-Menu / Settings / Achievements / Leaderboard matched Map Selection screen inside MainMenu's mapPage.
/// Features an animated layered parallax showcase card built from Stage 1's actual art assets
/// (Assets/New Assets/Stage 1 & PLATFORMS/PLATEAU), live Stage 1 records & achievement progress
/// on the side detail card, spring-animated stage switching, and full keyboard + mouse support.
/// </summary>
public class MapScreenUI : MonoBehaviour
{
	private const float SpringStiffness = 260f;
	private const float SpringDamping = 12f;
	private const int MoteCount = 12;

	private static readonly Color WindowColor = new Color(0.10f, 0.04f, 0.15f, 0.98f);
	private static readonly Color FrameColor = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color TextColor = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color GoldColor = new Color(1f, 0.85f, 0.35f, 1f);
	private static readonly Color ButtonColor = new Color(0.26f, 0.10f, 0.35f, 1f);
	private static readonly Color SelectedColor = new Color(0.80f, 0.22f, 0.65f, 1f);
	private static readonly Color PlayColor = new Color(0.82f, 0.22f, 0.65f, 1f);
	private static readonly Color PlayHoverColor = new Color(1f, 0.32f, 0.78f, 1f);
	private static readonly Color TrackColor = new Color(0.06f, 0.02f, 0.10f, 0.95f);

	[Header("Stage 1 Showcase Assets (Assets/New Assets)")]
	public Stage1ShowcaseArt stage1Art = new Stage1ShowcaseArt();

	private sealed class SpringBtn
	{
		public RectTransform rect;
		public SlantGraphic bg, outline, flashGraphic;
		public Text label;
		public Color idleColor;
		public Color hoverColor;
		public Color currentColor;
		public float scale = 1f;
		public float vel;
		public float flash;
		public bool hovered;
		public bool interactable = true;
	}

	private sealed class CloudMover
	{
		public RectTransform rect;
		public float baseY;
		public float speed;
		public float x;
		public float wrapHalfW;
	}

	private sealed class DioramaMote
	{
		public RectTransform rect;
		public Image img;
		public float x, y, speed, sway, phase, baseAlpha;
	}

	private sealed class PillTab
	{
		public int index;
		public RectTransform rect;
		public SlantGraphic bg, outline, flashGraphic;
		public Text label;
		public Color currentColor = ButtonColor;
		public float scale = 1f;
		public float vel;
		public float flash;
		public bool hovered;
	}

	private List<MapEntry> m_maps = new List<MapEntry>();
	private Action m_onBack;
	private Action<MapEntry> m_onConfirm;
	private Font m_font;
	private bool m_built;

	private int m_selected;
	private float m_clock;
	private float m_cardClock;
	private float m_cardSlideDir = 1f;
	private float m_infoPunch;
	private float m_shownScore;
	private int m_targetScore;
	private bool m_hasBestScore;

	private RectTransform m_windowRoot;
	private CanvasGroup m_windowGroup;
	private RectTransform m_headerGroup;
	private RectTransform m_footerGroup;
	private RectTransform m_infoRoot;
	private CanvasGroup m_infoGroup;
	private Text m_indexText;

	// Hero card viewport & slide container
	private RectTransform m_cardHolder;
	private RectTransform m_cardFrameRect;
	private SlantGraphic m_cardOutline;
	private RectTransform m_dioramaRoot;
	private RectTransform m_fallbackRoot;
	private Text m_fallbackNum;
	private Text m_fallbackTitle;
	private Text m_fallbackSub;
	private Text m_bannerTitle;
	private Text m_bannerBadge;
	private SlantGraphic m_bannerBadgeBg;

	// Animated layers inside Stage 1 diorama
	private RectTransform m_parallaxSky;
	private RectTransform m_parallaxHills;
	private RectTransform m_parallaxMid;
	private RectTransform m_parallaxFg;
	private RectTransform m_floatingIsland;
	private float m_floatingBaseY;
	private Image m_lanternGlow;
	private readonly List<CloudMover> m_clouds = new List<CloudMover>();
	private readonly List<DioramaMote> m_motes = new List<DioramaMote>();

	// Side detail card (exact same slot as Settings / Achievements / Leaderboard)
	private Text m_infoCaption;
	private Text m_infoTitle;
	private Text m_infoDesc;
	private Text m_infoRank;
	private Text m_infoScore;
	private Text m_infoTime;
	private Text m_infoFeats;
	private SlantGraphic m_infoFeatFill;
	private float m_featDisplayed;
	private float m_featTarget;
	private Text m_infoStatus;
	private GameObject m_infoStatsBlock;

	private SpringBtn m_prevBtn;
	private SpringBtn m_nextBtn;
	private SpringBtn m_backBtn;
	private SpringBtn m_playBtn;
	private readonly List<PillTab> m_tabs = new List<PillTab>();
	private GameObject m_tabLine;

	private Sprite m_radialGlowSprite;
	private Sprite m_scrimSprite;
	private Vector2 m_lastMouse;

	public void Initialize(List<MapEntry> maps, Action onBack, Action<MapEntry> onConfirm)
	{
		m_maps = maps != null ? maps : new List<MapEntry>();
		m_onBack = onBack;
		m_onConfirm = onConfirm;
		m_selected = Mathf.Clamp(m_selected, 0, Mathf.Max(0, m_maps.Count - 1));
		if (!m_built) BuildUI();
		else RebuildTabs();
		RefreshStage(false);
	}

	private void OnEnable()
	{
		if (!m_built) BuildUI();
		HideLegacyChildren();
		m_clock = 0f;
		m_cardClock = 0f;
		m_cardSlideDir = 1f;
		m_shownScore = 0f;
		m_featDisplayed = 0f;
		m_lastMouse = Input.mousePosition;
		RefreshStage(false);
		ZigzagBorder.RegisterInteractiveTest(IsPointerOverControl);
	}

	private void OnDisable()
	{
		ZigzagBorder.UnregisterInteractiveTest(IsPointerOverControl);
	}

	private bool IsPointerOverControl(Vector2 screenPos)
	{
		if (!isActiveAndEnabled || !m_built) return false;
		if (m_prevBtn != null && m_prevBtn.interactable && m_prevBtn.rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_prevBtn.rect, screenPos, null)) return true;
		if (m_nextBtn != null && m_nextBtn.interactable && m_nextBtn.rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_nextBtn.rect, screenPos, null)) return true;
		if (m_backBtn != null && m_backBtn.interactable && m_backBtn.rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_backBtn.rect, screenPos, null)) return true;
		if (m_playBtn != null && m_playBtn.interactable && m_playBtn.rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_playBtn.rect, screenPos, null)) return true;
		for (int i = 0; i < m_tabs.Count; i++)
			if (m_tabs[i].rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_tabs[i].rect, screenPos, null)) return true;
		if (m_cardHolder != null && RectTransformUtility.RectangleContainsScreenPoint(m_cardHolder, screenPos, null)) return true;
		return false;
	}

	private void OnDestroy()
	{
		if (m_radialGlowSprite != null)
		{
			Destroy(m_radialGlowSprite.texture);
			Destroy(m_radialGlowSprite);
		}
		if (m_scrimSprite != null)
		{
			Destroy(m_scrimSprite.texture);
			Destroy(m_scrimSprite);
		}
	}

	private void Update()
	{
		if (!m_built) return;
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_clock += dt;
		m_cardClock += dt;

		HandleInput();
		Animate(dt);
	}

	private void HandleInput()
	{
		if (m_maps.Count > 1)
		{
			if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Step(-1);
			if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Step(1);
		}
		if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
			Confirm();

		Vector2 mouse = Input.mousePosition;
		m_lastMouse = mouse;

		CheckBtn(m_prevBtn, mouse, () => Step(-1), "ui_move");
		CheckBtn(m_nextBtn, mouse, () => Step(1), "ui_move");
		CheckBtn(m_backBtn, mouse, () => m_onBack?.Invoke(), "ui_back");
		CheckBtn(m_playBtn, mouse, Confirm, "ui_confirm");

		// Quick stage tabs
		for (int i = 0; i < m_tabs.Count; i++)
		{
			bool hov = RectTransformUtility.RectangleContainsScreenPoint(m_tabs[i].rect, mouse, null);
			m_tabs[i].hovered = hov;
			if (hov && Input.GetMouseButtonDown(0) && i != m_selected)
			{
				m_cardSlideDir = i > m_selected ? 1f : -1f;
				m_selected = i;
				Sfx.Play("ui_move", 0.55f);
				RefreshStage(true);
				m_tabs[i].flash = 1f;
				m_tabs[i].vel += 4.5f;
				return;
			}
		}

		// Clicking directly on the stage card launches the selected stage
		// The arrows sit on the card's edges, so clicking them must not also launch the stage.
		bool onArrow = (m_prevBtn != null && m_prevBtn.hovered) || (m_nextBtn != null && m_nextBtn.hovered);
		if (!onArrow && Input.GetMouseButtonDown(0) && m_cardHolder != null &&
		    RectTransformUtility.RectangleContainsScreenPoint(m_cardHolder, mouse, null))
		{
			Confirm();
		}
	}

	private static void CheckBtn(SpringBtn btn, Vector2 mouse, Action onClick, string sfx)
	{
		if (btn == null || btn.rect == null) return;
		btn.hovered = btn.interactable && RectTransformUtility.RectangleContainsScreenPoint(btn.rect, mouse, null);
		if (btn.hovered && Input.GetMouseButtonDown(0))
		{
			btn.flash = 1f;
			btn.vel += 5f;
			Sfx.Play(sfx, 0.6f);
			onClick?.Invoke();
		}
	}

	private void Step(int dir)
	{
		if (m_maps.Count == 0) return;
		int next = (m_selected + dir + m_maps.Count) % m_maps.Count;
		if (next == m_selected) return;
		m_cardSlideDir = dir >= 0 ? 1f : -1f;
		m_selected = next;
		Sfx.Play("ui_move", 0.55f);
		RefreshStage(true);
		if (m_selected >= 0 && m_selected < m_tabs.Count)
		{
			m_tabs[m_selected].flash = 1f;
			m_tabs[m_selected].vel += 4.5f;
		}
	}

	private void Confirm()
	{
		if (m_maps.Count == 0) return;
		var map = m_maps[Mathf.Clamp(m_selected, 0, m_maps.Count - 1)];
		if (map == null || map.locked) return;
		if (m_playBtn != null)
		{
			m_playBtn.flash = 1f;
			m_playBtn.vel += 5f;
		}
		m_onConfirm?.Invoke(map);
	}

	private bool IsStage1(MapEntry map)
	{
		if (map == null) return false;
		return string.Equals(map.id, "Stage1", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(map.sceneName, "Stage_1", StringComparison.OrdinalIgnoreCase);
	}

	private bool HasStage1Art()
	{
		return stage1Art != null && stage1Art.sky != null && stage1Art.longGroundPlatform != null;
	}

	private void RefreshStage(bool animateSwitch)
	{
		if (!m_built) return;
		MapEntry map = m_maps.Count > 0 ? m_maps[Mathf.Clamp(m_selected, 0, m_maps.Count - 1)] : null;
		bool showDiorama = IsStage1(map) && HasStage1Art();

		if (m_dioramaRoot != null) m_dioramaRoot.gameObject.SetActive(showDiorama);
		if (m_fallbackRoot != null) m_fallbackRoot.gameObject.SetActive(!showDiorama);

		if (m_indexText != null)
			m_indexText.text = m_maps.Count > 0 ? ((m_selected + 1) + " / " + m_maps.Count + "  STAGES") : "NO STAGES";

		if (showDiorama)
		{
			if (m_bannerTitle != null) m_bannerTitle.text = "STAGE 01  •  AUTUMN RUINS";
			if (m_bannerBadge != null) m_bannerBadge.text = map != null && map.locked ? "LOCKED" : "FEATURED";
			if (m_bannerBadgeBg != null) m_bannerBadgeBg.color = map != null && map.locked ? ButtonColor : GoldColor;
			if (m_bannerBadge != null) m_bannerBadge.color = map != null && map.locked ? TextColor : new Color(0.14f, 0.04f, 0.16f, 1f);
		}
		else if (map != null)
		{
			if (m_fallbackNum != null) m_fallbackNum.text = map.locked ? "?" : (m_selected + 1).ToString("00");
			if (m_fallbackTitle != null) m_fallbackTitle.text = map.displayName;
			if (m_fallbackSub != null) m_fallbackSub.text = map.locked ? "COMING SOON" : (string.IsNullOrEmpty(map.description) ? "STORY STAGE" : map.description.ToUpperInvariant());
		}

		// Update right-side detail card
		bool isS1 = IsStage1(map);
		if (m_infoCaption != null) m_infoCaption.text = isS1 ? "STORY  •  STAGE 01" : ("STORY  •  STAGE " + (m_selected + 1).ToString("00"));
		if (m_infoTitle != null) m_infoTitle.text = map != null ? map.displayName : "NO STAGE";

		if (isS1)
		{
			if (m_infoDesc != null)
				m_infoDesc.text = "Cross sunlit hills, twilight cottages, and autumn-vine ruins on the way to the sanctuary.";

			string leaderboardKey = "map01";
			var top = LeaderboardStore.GetTop(leaderboardKey, 1);
			if (top != null && top.Count > 0)
			{
				var best = top[0];
				m_hasBestScore = true;
				m_targetScore = best.score;
				if (m_infoRank != null)
				{
					m_infoRank.text = string.IsNullOrEmpty(best.rank) ? "—" : best.rank;
					m_infoRank.color = RankColor(best.rank);
				}
				if (m_infoTime != null) m_infoTime.text = "BEST TIME  " + LeaderboardPanel.FormatTime(best.timeSeconds);
			}
			else
			{
				m_hasBestScore = false;
				m_targetScore = 0;
				m_shownScore = 0f;
				if (m_infoRank != null) { m_infoRank.text = "—"; m_infoRank.color = new Color(TextColor.r, TextColor.g, TextColor.b, 0.4f); }
				if (m_infoScore != null) m_infoScore.text = "NO RECORD";
				if (m_infoTime != null) m_infoTime.text = "BEST TIME  --:--.--";
			}

			int totalFeats = AchievementStore.Definitions.Length;
			int doneFeats = AchievementStore.UnlockedCount;
			m_featTarget = totalFeats > 0 ? doneFeats / (float)totalFeats : 0f;
			if (m_infoFeats != null) m_infoFeats.text = "STAGE 1 FEATS  " + doneFeats + " / " + totalFeats;
			if (m_infoStatsBlock != null) m_infoStatsBlock.SetActive(true);
		}
		else
		{
			if (m_infoDesc != null)
				m_infoDesc.text = map != null && !string.IsNullOrEmpty(map.description)
					? map.description + " — playable preview ready to explore."
					: "Upcoming chapter of Trails of Seia.";
			m_hasBestScore = false;
			m_targetScore = 0;
			m_featTarget = 0f;
			if (m_infoStatsBlock != null) m_infoStatsBlock.SetActive(false);
		}

		bool locked = map != null && map.locked;
		if (m_infoStatus != null)
		{
			m_infoStatus.text = locked ? "STAGE LOCKED" : "ENTER / CLICK CARD TO PLAY";
			m_infoStatus.color = locked ? new Color(TextColor.r, TextColor.g, TextColor.b, 0.5f) : GoldColor;
		}
		if (m_playBtn != null)
		{
			m_playBtn.interactable = !locked;
			if (m_playBtn.label != null) m_playBtn.label.text = locked ? "LOCKED" : "PLAY";
		}

		if (animateSwitch)
		{
			m_cardClock = 0f;
			m_infoPunch = 1f;
		}
	}

	private void Animate(float dt)
	{
		float time = Time.unscaledTime;
		float pulse = 0.5f + 0.5f * Mathf.Sin(time * 6f);
		float colorBlend = 1f - Mathf.Exp(-14f * dt);

		// Unified fluid window entrance (exact match with Settings, Achievements & Leaderboard).
		float winEnter = UITween.EaseOutBack(Mathf.Clamp01(m_clock / 0.42f), 1.35f);
		if (m_windowRoot != null)
		{
			m_windowRoot.localScale = Vector3.one * Mathf.LerpUnclamped(0.88f, 1f, winEnter);
			m_windowRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(2.4f, 0f, winEnter));
		}
		if (m_windowGroup != null) m_windowGroup.alpha = Mathf.Clamp01(m_clock / 0.14f);

		float hdrEase = UITween.EaseOutCubic((m_clock - 0.04f) / 0.30f);
		if (m_headerGroup != null) m_headerGroup.anchoredPosition = new Vector2(Mathf.LerpUnclamped(-340f, 0f, hdrEase), 0f);
		float ftrEase = UITween.EaseOutCubic((m_clock - 0.22f) / 0.28f);
		if (m_footerGroup != null) m_footerGroup.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(-80f, 0f, ftrEase));

		// Side detail card slides in with EaseOutBack + selection punch.
		float infoEase = UITween.EaseOutBack(Mathf.Clamp01((m_clock - 0.08f) / 0.40f), 1.25f);
		m_infoPunch = Mathf.MoveTowards(m_infoPunch, 0f, dt * 4f);
		if (m_infoRoot != null)
		{
			m_infoRoot.anchoredPosition = new Vector2(Mathf.LerpUnclamped(260f, 0f, infoEase), 0f);
			m_infoRoot.localScale = Vector3.one * (Mathf.LerpUnclamped(0.90f, 1f, infoEase) + Mathf.Sin(m_infoPunch * Mathf.PI) * 0.03f);
		}
		if (m_infoGroup != null) m_infoGroup.alpha = Mathf.Clamp01((m_clock - 0.06f) / 0.18f);

		// Hero showcase card entrance & subtle hover tilt
		float cardEase = UITween.EaseOutBack(Mathf.Clamp01(m_cardClock / 0.36f), 1.28f);
		if (m_cardFrameRect != null)
		{
			float slideX = Mathf.LerpUnclamped(140f * m_cardSlideDir, 0f, cardEase);
			float bob = Mathf.Sin(time * 2.2f) * 2.5f;
			m_cardFrameRect.anchoredPosition = new Vector2(slideX, bob);
			m_cardFrameRect.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, cardEase);
		}
		if (m_cardOutline != null)
		{
			bool overCard = RectTransformUtility.RectangleContainsScreenPoint(m_cardHolder, m_lastMouse, null);
			m_cardOutline.color = overCard
				? Color.Lerp(GoldColor, Color.white, 0.35f * pulse)
				: Color.Lerp(FrameColor, GoldColor, 0.2f + 0.25f * pulse);
		}

		// Live score count-up & achievement progress bar lerp
		if (m_hasBestScore && m_infoScore != null)
		{
			m_shownScore = Mathf.Lerp(m_shownScore, m_targetScore, 1f - Mathf.Exp(-10f * dt));
			m_infoScore.text = Mathf.RoundToInt(m_shownScore).ToString("N0");
		}
		if (m_infoFeatFill != null)
		{
			m_featDisplayed = Mathf.Lerp(m_featDisplayed, m_featTarget, 1f - Mathf.Exp(-8f * dt));
			m_infoFeatFill.rectTransform.anchorMax = new Vector2(m_featDisplayed, 1f);
			m_infoFeatFill.rectTransform.offsetMax = Vector2.zero;
		}

		// Animate Stage 1 living diorama (only when active)
		if (m_dioramaRoot != null && m_dioramaRoot.gameObject.activeInHierarchy)
			AnimateDiorama(dt, time);

		// Animate stage tabs
		for (int i = 0; i < m_tabs.Count; i++)
		{
			var tab = m_tabs[i];
			bool active = i == m_selected;
			float target = active ? 1.08f : (tab.hovered ? 1.04f : 1f);
			tab.vel += (target - tab.scale) * SpringStiffness * dt;
			tab.vel -= tab.vel * Mathf.Min(1f, SpringDamping * dt);
			tab.scale += tab.vel * dt;
			tab.rect.localScale = Vector3.one * tab.scale;

			Color col = active ? SelectedColor : (tab.hovered ? Color.Lerp(ButtonColor, SelectedColor, 0.42f) : ButtonColor);
			tab.currentColor = Color.Lerp(tab.currentColor, col, colorBlend);
			tab.bg.color = tab.currentColor;
			tab.outline.color = new Color(TextColor.r, TextColor.g, TextColor.b, active ? 0.55f + 0.3f * pulse : (tab.hovered ? 0.35f : 0f));
			tab.label.color = active || tab.hovered ? Color.white : new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f);
			tab.flash = Mathf.MoveTowards(tab.flash, 0f, dt * 3.5f);
			tab.flashGraphic.color = new Color(1f, 1f, 1f, tab.flash * 0.75f);
		}

		AnimateBtn(m_prevBtn, dt, pulse, colorBlend);
		AnimateBtn(m_nextBtn, dt, pulse, colorBlend);
		AnimateBtn(m_backBtn, dt, pulse, colorBlend);
		AnimateBtn(m_playBtn, dt, pulse, colorBlend);
	}

	private void AnimateDiorama(float dt, float time)
	{
		// Gentle mouse-reactive parallax offset
		float nx = Mathf.Clamp((m_lastMouse.x / Mathf.Max(1f, Screen.width)) - 0.5f, -0.5f, 0.5f);
		float ny = Mathf.Clamp((m_lastMouse.y / Mathf.Max(1f, Screen.height)) - 0.5f, -0.5f, 0.5f);
		float drift = Mathf.Sin(time * 0.35f) * 6f;

		if (m_parallaxSky != null)
			m_parallaxSky.anchoredPosition = Vector2.Lerp(m_parallaxSky.anchoredPosition, new Vector2(-nx * 10f, -ny * 6f), dt * 4f);
		if (m_parallaxHills != null)
			m_parallaxHills.anchoredPosition = Vector2.Lerp(m_parallaxHills.anchoredPosition, new Vector2(-nx * 20f + drift * 0.4f, -ny * 8f), dt * 4f);
		if (m_parallaxMid != null)
			m_parallaxMid.anchoredPosition = Vector2.Lerp(m_parallaxMid.anchoredPosition, new Vector2(-nx * 30f + drift * 0.6f, -ny * 10f), dt * 4f);
		if (m_parallaxFg != null)
			m_parallaxFg.anchoredPosition = Vector2.Lerp(m_parallaxFg.anchoredPosition, new Vector2(-nx * 40f, -ny * 10f), dt * 4f);

		// Drifting clouds
		for (int i = 0; i < m_clouds.Count; i++)
		{
			var c = m_clouds[i];
			c.x += c.speed * dt;
			if (c.x > c.wrapHalfW) c.x = -c.wrapHalfW;
			if (c.x < -c.wrapHalfW) c.x = c.wrapHalfW;
			c.rect.anchoredPosition = new Vector2(c.x, c.baseY);
		}

		// Bobbing floating autumn-vine island
		if (m_floatingIsland != null)
		{
			float y = m_floatingBaseY + Mathf.Sin(time * 1.9f) * 6f;
			m_floatingIsland.anchoredPosition = new Vector2(m_floatingIsland.anchoredPosition.x, y);
		}

		// Soft warm lantern glow breathing
		if (m_lanternGlow != null)
		{
			float g = 0.62f + 0.18f * Mathf.Sin(time * 3.4f) + 0.08f * Mathf.Sin(time * 7.1f);
			m_lanternGlow.color = new Color(1f, 0.80f, 0.42f, g);
			float gs = 1f + 0.08f * Mathf.Sin(time * 3.4f);
			m_lanternGlow.rectTransform.localScale = Vector3.one * gs;
		}

		// Rising sunset dust motes
		for (int i = 0; i < m_motes.Count; i++)
		{
			var m = m_motes[i];
			m.y += m.speed * dt;
			if (m.y > 230f) m.y = -210f;
			float x = m.x + Mathf.Sin(time * m.sway + m.phase) * 16f;
			m.rect.anchoredPosition = new Vector2(x, m.y);
			float fade = Mathf.Clamp01((m.y + 210f) / 60f) * Mathf.Clamp01((230f - m.y) / 60f);
			m.img.color = new Color(1f, 0.90f, 0.68f, m.baseAlpha * fade);
		}
	}

	private static void AnimateBtn(SpringBtn btn, float dt, float pulse, float colorBlend)
	{
		if (btn == null || btn.rect == null) return;
		float target = btn.hovered ? 1.07f : 1f;
		btn.vel += (target - btn.scale) * SpringStiffness * dt;
		btn.vel -= btn.vel * Mathf.Min(1f, SpringDamping * dt);
		btn.scale += btn.vel * dt;
		btn.rect.localScale = Vector3.one * btn.scale;

		Color wanted = !btn.interactable ? new Color(0.16f, 0.08f, 0.22f, 0.65f)
			: (btn.hovered ? btn.hoverColor : btn.idleColor);
		btn.currentColor = Color.Lerp(btn.currentColor, wanted, colorBlend);
		btn.bg.color = btn.currentColor;
		btn.outline.color = new Color(TextColor.r, TextColor.g, TextColor.b, btn.hovered ? 0.55f + 0.3f * pulse : 0f);
		btn.flash = Mathf.MoveTowards(btn.flash, 0f, dt * 3.5f);
		btn.flashGraphic.color = new Color(1f, 1f, 1f, btn.flash * 0.8f);
	}

	private void HideLegacyChildren()
	{
		for (int i = 0; i < transform.childCount; i++)
		{
			var ch = transform.GetChild(i);
			if (ch.name != "ZigzagBackground" && ch.name != "SpeedLines" && ch.name != "MapWindowRoot" && ch.name != "MapInfoCard")
				ch.gameObject.SetActive(false);
		}
	}

	private void BuildUI()
	{
		m_built = true;
		m_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		m_radialGlowSprite = CreateRadialGlowSprite();
		m_scrimSprite = CreateVerticalScrimSprite();

		HideLegacyChildren();

		// The stage art floats straight on the background; only the info card keeps a panel.
		m_windowRoot = MakeRect("MapWindowRoot", transform, new Vector2(0.06f, 0.125f), new Vector2(0.60f, 0.805f));
		m_windowGroup = m_windowRoot.gameObject.AddComponent<CanvasGroup>();


		// Header strip matching Settings / Achievements / Leaderboard.
		m_headerGroup = MakeRect("HeaderGroup", m_windowRoot, Vector2.zero, Vector2.one);
		var hdr = MakeLabel("HeaderText", m_headerGroup, new Vector2(0f, 0.885f), new Vector2(0.60f, 0.985f), 44, Color.white, TextAnchor.MiddleLeft);
		hdr.text = "SELECT STAGE";
		var hs = hdr.gameObject.AddComponent<Shadow>();
		hs.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		hs.effectDistance = new Vector2(3f, -3f);

		m_indexText = MakeLabel("StageCount", m_headerGroup, new Vector2(0.60f, 0.885f), new Vector2(1f, 0.972f), 22, GoldColor, TextAnchor.MiddleRight);

		// Quick stage number tabs (01..05)
		RebuildTabs();

		// Hero stage showcase card, slanted to match the info card
		m_cardHolder = MakeRect("CardHolder", m_windowRoot, new Vector2(0f, 0.135f), new Vector2(1f, 0.855f));
		m_cardFrameRect = MakeRect("CardFrame", m_cardHolder, Vector2.zero, Vector2.one);

		var shadow = MakeSlant("Shadow", m_cardFrameRect, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.45f), 34f, 1f);
		shadow.rectTransform.offsetMin = new Vector2(10f, -12f);
		shadow.rectTransform.offsetMax = new Vector2(10f, -12f);

		m_cardOutline = MakeSlant("Outline", m_cardFrameRect, Vector2.zero, Vector2.one, FrameColor, 34f, 1f);
		m_cardOutline.rectTransform.offsetMin = new Vector2(-5f, -5f);
		m_cardOutline.rectTransform.offsetMax = new Vector2(5f, 5f);

		var mask = MakeSlant("CardMask", m_cardFrameRect, Vector2.zero, Vector2.one, new Color(0.12f, 0.05f, 0.18f, 1f), 34f, 1f);
		mask.gameObject.AddComponent<Mask>();
		var maskRect = mask.rectTransform;


		BuildStage1Diorama(maskRect);
		BuildFallbackCard(maskRect);

		// Slanted left/right arrows overlapping the card edges
		m_prevBtn = BuildBtn("PrevArrow", m_windowRoot, new Vector2(-0.027f, 0.42f), new Vector2(0.040f, 0.57f), "<", 32, ButtonColor, SelectedColor);
		m_nextBtn = BuildBtn("NextArrow", m_windowRoot, new Vector2(0.960f, 0.42f), new Vector2(1.027f, 0.57f), ">", 32, ButtonColor, SelectedColor);

		// BACK + PLAY, with the key hints underneath
		m_footerGroup = MakeRect("FooterGroup", m_windowRoot, Vector2.zero, Vector2.one);
		var hints = MakeLabel("Hints", m_footerGroup, new Vector2(0f, -0.065f), new Vector2(1f, -0.005f), 16, new Color(TextColor.r, TextColor.g, TextColor.b, 0.7f), TextAnchor.MiddleLeft);
		hints.text = "A / D  STAGE      ENTER  PLAY      ESC  BACK";
		hints.horizontalOverflow = HorizontalWrapMode.Overflow;

		m_backBtn = BuildBtn("BackBtn", m_footerGroup, new Vector2(0.625f, 0.018f), new Vector2(0.795f, 0.09f), "BACK", 21, ButtonColor, SelectedColor);
		m_playBtn = BuildBtn("PlayBtn", m_footerGroup, new Vector2(0.825f, 0.018f), new Vector2(0.995f, 0.09f), "PLAY", 22, PlayColor, PlayHoverColor);


		// Right-side stage detail card (exact same slot as Settings / Achievements / Leaderboard!)
		m_infoRoot = MakeRect("MapInfoCard", transform, new Vector2(0.635f, 0.36f), new Vector2(0.94f, 0.77f));
		m_infoGroup = m_infoRoot.gameObject.AddComponent<CanvasGroup>();

		var iFrame = MakeSlant("Frame", m_infoRoot, Vector2.zero, Vector2.one, FrameColor, 34f, 1f);
		iFrame.rectTransform.offsetMin = new Vector2(-8f, -8f);
		iFrame.rectTransform.offsetMax = new Vector2(8f, 8f);
		MakeSlant("Body", m_infoRoot, Vector2.zero, Vector2.one, WindowColor, 34f, 1f);

		m_infoCaption = MakeLabel("Caption", m_infoRoot, new Vector2(0.10f, 0.80f), new Vector2(0.90f, 0.92f), 18, new Color(TextColor.r, TextColor.g, TextColor.b, 0.72f), TextAnchor.MiddleLeft);
		m_infoTitle = MakeLabel("Title", m_infoRoot, new Vector2(0.10f, 0.62f), new Vector2(0.90f, 0.80f), 40, Color.white, TextAnchor.MiddleLeft);
		var ts = m_infoTitle.gameObject.AddComponent<Shadow>();
		ts.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		ts.effectDistance = new Vector2(3f, -3f);

		m_infoDesc = MakeLabel("Desc", m_infoRoot, new Vector2(0.10f, 0.45f), new Vector2(0.90f, 0.63f), 17, new Color(TextColor.r, TextColor.g, TextColor.b, 0.86f), TextAnchor.UpperLeft);
		m_infoDesc.fontStyle = FontStyle.Normal;

		// Live Stage 1 stats block (rank + score + time + feats bar)
		m_infoStatsBlock = MakeRect("StatsBlock", m_infoRoot, new Vector2(0.10f, 0.165f), new Vector2(0.90f, 0.435f)).gameObject;
		var sr = (RectTransform)m_infoStatsBlock.transform;

		var rankBg = MakeSlant("RankBox", sr, new Vector2(0f, 0.46f), new Vector2(0.24f, 1.00f), new Color(0.18f, 0.07f, 0.27f, 0.95f), 12f, 0.82f);
		m_infoRank = MakeLabel("Rank", rankBg.rectTransform, Vector2.zero, Vector2.one, 38, GoldColor, TextAnchor.MiddleCenter);
		m_infoScore = MakeLabel("Score", sr, new Vector2(0.29f, 0.72f), new Vector2(1f, 1.00f), 26, GoldColor, TextAnchor.MiddleLeft);
		m_infoTime = MakeLabel("Time", sr, new Vector2(0.29f, 0.46f), new Vector2(1f, 0.72f), 16, TextColor, TextAnchor.MiddleLeft);
		m_infoTime.fontStyle = FontStyle.Normal;

		m_infoFeats = MakeLabel("Feats", sr, new Vector2(0f, 0.19f), new Vector2(1f, 0.39f), 15, new Color(TextColor.r, TextColor.g, TextColor.b, 0.85f), TextAnchor.MiddleLeft);
		var featBg = MakeSlant("FeatTrack", sr, new Vector2(0f, 0.02f), new Vector2(1f, 0.15f), TrackColor, 8f, 1f);
		m_infoFeatFill = MakeSlant("FeatFill", featBg.rectTransform, Vector2.zero, new Vector2(0f, 1f), GoldColor, 8f, 0.85f);

		m_infoStatus = MakeLabel("Status", m_infoRoot, new Vector2(0.10f, 0.045f), new Vector2(0.90f, 0.145f), 17, GoldColor, TextAnchor.MiddleLeft);
	}

	private void RebuildTabs()
	{
		for (int i = 0; i < m_tabs.Count; i++) Destroy(m_tabs[i].rect.gameObject);
		m_tabs.Clear();
		if (m_windowRoot == null) return;

		int count = Mathf.Min(m_maps.Count, 6);

		// A line joining the tabs, so they read as a path through the stages
		if (m_tabLine != null) Destroy(m_tabLine);
		if (count > 1)
		{
			m_tabLine = MakeSlant("TabLine", m_windowRoot, new Vector2(0.040f, 0.051f), new Vector2(0.040f + (count - 1) * 0.110f, 0.057f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.6f), 0f, 1f).gameObject;
			m_tabLine.transform.SetAsFirstSibling();
		}

		for (int i = 0; i < count; i++)
		{
			float x0 = i * 0.110f;
			var rt = MakeRect("StageTab_" + i, m_windowRoot, new Vector2(x0, 0.022f), new Vector2(x0 + 0.080f, 0.086f));
			var outl = MakeSlant("Outline", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 16f, 1f);
			outl.rectTransform.offsetMin = new Vector2(-2f, -2f);
			outl.rectTransform.offsetMax = new Vector2(2f, 2f);
			var bg = MakeSlant("Bg", rt, Vector2.zero, Vector2.one, ButtonColor, 14f, 0.82f);
			var fl = MakeSlant("Flash", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 14f, 1f);
			var lbl = MakeLabel("Label", rt, Vector2.zero, Vector2.one, 18, TextColor, TextAnchor.MiddleCenter);
			lbl.text = (i + 1).ToString("00");
			m_tabs.Add(new PillTab { index = i, rect = rt, bg = bg, outline = outl, flashGraphic = fl, label = lbl });
		}
	}

	private void BuildStage1Diorama(Transform parent)
	{
		m_dioramaRoot = MakeRect("Stage1Diorama", parent, Vector2.zero, Vector2.one);
		var a = stage1Art;

		// Layer 1: Sunset pink sky (oversized slightly so parallax never reveals seams)
		m_parallaxSky = MakeRect("Layer_Sky", m_dioramaRoot, new Vector2(-0.06f, -0.06f), new Vector2(1.06f, 1.06f));
		if (a.sky != null)
		{
			var sky = MakeSprite("Sky", m_parallaxSky, a.sky, Vector2.zero, Vector2.one, false, Color.white);
			sky.preserveAspect = false;
		}

		// Drifting sky clouds
		m_clouds.Clear();
		if (a.cloud2 != null) AddCloud(m_parallaxSky, "Cloud2", a.cloud2, 0.36f, 0.16f, -220f, 115f, 8.5f, 0.88f);
		if (a.cloud3 != null) AddCloud(m_parallaxSky, "Cloud3", a.cloud3, 0.34f, 0.15f, 210f, 165f, -6.5f, 0.84f);
		if (a.cloud1 != null) AddCloud(m_parallaxSky, "Cloud1", a.cloud1, 0.56f, 0.28f, 35f, 108f, 5.2f, 0.94f);

		// Layer 2: Sunlit green/peach rolling hills
		m_parallaxHills = MakeRect("Layer_Hills", m_dioramaRoot, new Vector2(-0.08f, -0.04f), new Vector2(1.08f, 1.04f));
		if (a.hills != null)
		{
			var hills = MakeSprite("Hills", m_parallaxHills, a.hills, new Vector2(-0.08f, 0.21f), new Vector2(1.08f, 0.56f), false, new Color(1f, 0.97f, 0.95f, 1f));
			hills.preserveAspect = false;
		}

		// Layer 3: Midground trees, wooden fence & village cottages seated firmly on the brick terrace
		m_parallaxMid = MakeRect("Layer_Midground", m_dioramaRoot, new Vector2(-0.06f, -0.04f), new Vector2(1.06f, 1.04f));
		if (a.tree3 != null)
			MakeSprite("Tree3", m_parallaxMid, a.tree3, new Vector2(0.76f, 0.25f), new Vector2(1.03f, 0.72f), true, new Color(0.95f, 0.92f, 0.94f, 1f));
		if (a.tree2 != null)
			MakeSprite("Tree2", m_parallaxMid, a.tree2, new Vector2(0.17f, 0.25f), new Vector2(0.47f, 0.74f), true, Color.white);
		if (a.fence != null)
			MakeSprite("Fence", m_parallaxMid, a.fence, new Vector2(0.18f, 0.245f), new Vector2(0.68f, 0.345f), true, Color.white);
		if (a.house2 != null)
			MakeSprite("House2", m_parallaxMid, a.house2, new Vector2(0.44f, 0.25f), new Vector2(0.72f, 0.61f), true, Color.white);
		if (a.house1 != null)
			MakeSprite("House1", m_parallaxMid, a.house1, new Vector2(0.22f, 0.25f), new Vector2(0.48f, 0.58f), true, Color.white);

		// Floating autumn-vine brick island hovering cleanly below the top-right badge
		if (a.floatingPlatform != null)
		{
			var floatImg = MakeSprite("FloatingIsland", m_parallaxMid, a.floatingPlatform, new Vector2(0.70f, 0.55f), new Vector2(0.94f, 0.78f), true, Color.white);
			m_floatingIsland = floatImg.rectTransform;
			m_floatingBaseY = m_floatingIsland.anchoredPosition.y;
		}

		// Layer 4: Foreground brick terrace, hero tree, glowing lamp post & bushes
		m_parallaxFg = MakeRect("Layer_Foreground", m_dioramaRoot, new Vector2(-0.06f, -0.04f), new Vector2(1.06f, 1.04f));

		if (a.longGroundPlatform != null)
		{
			var g1 = MakeSprite("GroundLong", m_parallaxFg, a.longGroundPlatform, new Vector2(-0.08f, -0.10f), new Vector2(0.74f, 0.29f), false, Color.white);
			g1.preserveAspect = false;
		}
		if (a.groundPlatform != null)
		{
			var g2 = MakeSprite("GroundRight", m_parallaxFg, a.groundPlatform, new Vector2(0.64f, -0.14f), new Vector2(1.08f, 0.29f), false, Color.white);
			g2.preserveAspect = false;
		}
		if (a.tree1 != null)
			MakeSprite("HeroTree", m_parallaxFg, a.tree1, new Vector2(-0.06f, 0.23f), new Vector2(0.32f, 0.96f), true, Color.white);

		if (a.lampPost != null)
		{
			var lp = MakeSprite("LampPost", m_parallaxFg, a.lampPost, new Vector2(0.66f, 0.265f), new Vector2(0.84f, 0.625f), true, Color.white);
			// Warm golden radial lantern glow positioned over the hanging lamp
			m_lanternGlow = MakeSprite("LanternGlow", lp.rectTransform, m_radialGlowSprite, new Vector2(0.10f, 0.48f), new Vector2(0.54f, 0.84f), true, new Color(1f, 0.80f, 0.42f, 0.72f));
		}

		if (a.bush1 != null)
			MakeSprite("BushLeft", m_parallaxFg, a.bush1, new Vector2(0.02f, 0.22f), new Vector2(0.24f, 0.41f), true, Color.white);
		if (a.bush2 != null)
			MakeSprite("BushRight", m_parallaxFg, a.bush2, new Vector2(0.78f, 0.22f), new Vector2(0.96f, 0.41f), true, Color.white);

		// Floating golden ambient motes
		m_motes.Clear();
		for (int i = 0; i < MoteCount; i++)
		{
			var go = new GameObject("Mote_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(m_dioramaRoot, false);
			var rt = (RectTransform)go.transform;
			float sz = UnityEngine.Random.Range(4f, 9f);
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(sz, sz);
			var img = go.GetComponent<Image>();
			img.sprite = m_radialGlowSprite;
			img.raycastTarget = false;
			float x = UnityEngine.Random.Range(-390f, 390f);
			float y = UnityEngine.Random.Range(-200f, 220f);
			rt.anchoredPosition = new Vector2(x, y);
			m_motes.Add(new DioramaMote
			{
				rect = rt,
				img = img,
				x = x,
				y = y,
				speed = UnityEngine.Random.Range(14f, 30f),
				sway = UnityEngine.Random.Range(0.7f, 1.8f),
				phase = UnityEngine.Random.Range(0f, 6.28f),
				baseAlpha = UnityEngine.Random.Range(0.45f, 0.85f)
			});
		}

		// Bottom plum gradient scrim for crisp title readability
		var scrim = MakeSprite("BottomScrim", m_dioramaRoot, m_scrimSprite, new Vector2(0f, 0f), new Vector2(1f, 0.30f), false, new Color(0.08f, 0.02f, 0.12f, 0.88f));
		scrim.preserveAspect = false;

		// Slanted bottom ribbon & top-right pill badge
		MakeSlant("BannerBg", m_dioramaRoot, new Vector2(0f, 0.04f), new Vector2(0.62f, 0.145f), new Color(0.10f, 0.04f, 0.15f, 0.92f), 26f, 0.85f);
		m_bannerTitle = MakeLabel("BannerTitle", m_dioramaRoot, new Vector2(0.035f, 0.04f), new Vector2(0.60f, 0.145f), 22, Color.white, TextAnchor.MiddleLeft);
		var bs = m_bannerTitle.gameObject.AddComponent<Shadow>();
		bs.effectColor = new Color(0f, 0f, 0f, 0.7f);
		bs.effectDistance = new Vector2(2f, -2f);

		m_bannerBadgeBg = MakeSlant("BadgeBg", m_dioramaRoot, new Vector2(0.78f, 0.86f), new Vector2(0.97f, 0.95f), GoldColor, 18f, 0.9f);
		m_bannerBadge = MakeLabel("BadgeText", m_bannerBadgeBg.rectTransform, Vector2.zero, Vector2.one, 15, new Color(0.14f, 0.04f, 0.16f, 1f), TextAnchor.MiddleCenter);
	}

	private void AddCloud(Transform parent, string name, Sprite sp, float wFrac, float hFrac, float xStart, float yPos, float speed, float alpha)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		go.transform.SetParent(parent, false);
		var rt = (RectTransform)go.transform;
		rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
		rt.sizeDelta = new Vector2(860f * wFrac, 480f * hFrac);
		rt.anchoredPosition = new Vector2(xStart, yPos);
		var img = go.GetComponent<Image>();
		img.sprite = sp;
		img.preserveAspect = true;
		img.color = new Color(1f, 0.96f, 0.98f, alpha);
		img.raycastTarget = false;
		m_clouds.Add(new CloudMover { rect = rt, x = xStart, baseY = yPos, speed = speed, wrapHalfW = 620f });
	}

	private void BuildFallbackCard(Transform parent)
	{
		m_fallbackRoot = MakeRect("FallbackCard", parent, Vector2.zero, Vector2.one);
		MakeSlant("Bg", m_fallbackRoot, Vector2.zero, Vector2.one, new Color(0.15f, 0.06f, 0.24f, 1f), 0f, 0.72f);
		MakeSlant("DiagBand", m_fallbackRoot, new Vector2(0.55f, 0f), new Vector2(0.75f, 1f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.14f), 140f, 1f);
		MakeSlant("DiagSlash", m_fallbackRoot, new Vector2(0f, 0.16f), new Vector2(1f, 0.24f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.35f), 20f, 1f);

		m_fallbackNum = MakeLabel("Num", m_fallbackRoot, new Vector2(0f, 0.30f), new Vector2(1f, 0.90f), 130, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter);
		m_fallbackNum.fontStyle = FontStyle.BoldAndItalic;
		m_fallbackTitle = MakeLabel("Title", m_fallbackRoot, new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.32f), 32, Color.white, TextAnchor.MiddleCenter);
		m_fallbackSub = MakeLabel("Sub", m_fallbackRoot, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.16f), 18, GoldColor, TextAnchor.MiddleCenter);
	}

	private SpringBtn BuildBtn(string name, Transform parent, Vector2 aMin, Vector2 aMax, string text, int fontSize, Color idle, Color hover)
	{
		var rt = MakeRect(name, parent, aMin, aMax);
		var outl = MakeSlant("Outline", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 20f, 1f);
		outl.rectTransform.offsetMin = new Vector2(-3f, -3f);
		outl.rectTransform.offsetMax = new Vector2(3f, 3f);
		var bg = MakeSlant("Bg", rt, Vector2.zero, Vector2.one, idle, 18f, 0.80f);
		var fl = MakeSlant("Flash", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 18f, 1f);
		var lbl = MakeLabel("Label", rt, Vector2.zero, Vector2.one, fontSize, Color.white, TextAnchor.MiddleCenter);
		lbl.text = text;
		return new SpringBtn { rect = rt, bg = bg, outline = outl, flashGraphic = fl, label = lbl, idleColor = idle, hoverColor = hover, currentColor = idle };
	}

	private static Color RankColor(string rank)
	{
		switch (rank)
		{
			case "S": return GoldColor;
			case "A": return new Color(1f, 0.50f, 0.75f, 1f);
			case "B": return new Color(0.45f, 0.86f, 1f, 1f);
			case "C": return new Color(1f, 0.78f, 0.55f, 1f);
			default: return new Color(0.65f, 0.62f, 0.72f, 1f);
		}
	}

	private static Sprite CreateRadialGlowSprite()
	{
		const int sz = 64;
		var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		float half = (sz - 1) * 0.5f;
		for (int y = 0; y < sz; y++)
		{
			for (int x = 0; x < sz; x++)
			{
				float dx = (x - half) / half;
				float dy = (y - half) / half;
				float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
				float a = (1f - d) * (1f - d);
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
			}
		}
		tex.Apply();
		return Sprite.Create(tex, new Rect(0f, 0f, sz, sz), new Vector2(0.5f, 0.5f));
	}

	private static Sprite CreateVerticalScrimSprite()
	{
		const int h = 64;
		var tex = new Texture2D(1, h, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		for (int y = 0; y < h; y++)
		{
			float t = y / (float)(h - 1);
			float a = (1f - t) * (1f - t);
			tex.SetPixel(0, y, new Color(1f, 1f, 1f, a));
		}
		tex.Apply();
		return Sprite.Create(tex, new Rect(0f, 0f, 1f, h), new Vector2(0.5f, 0.5f));
	}

	private static RectTransform MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax)
	{
		var go = new GameObject(name, typeof(RectTransform));
		go.transform.SetParent(parent, false);
		var rt = (RectTransform)go.transform;
		rt.anchorMin = aMin;
		rt.anchorMax = aMax;
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;
		return rt;
	}

	private static SlantGraphic MakeSlant(string name, Transform parent, Vector2 aMin, Vector2 aMax, Color col, float skew, float shade)
	{
		var rt = MakeRect(name, parent, aMin, aMax);
		rt.gameObject.AddComponent<CanvasRenderer>();
		var sg = rt.gameObject.AddComponent<SlantGraphic>();
		sg.color = col;
		sg.skew = skew;
		sg.bottomShade = shade;
		sg.raycastTarget = false;
		return sg;
	}

	private static Image MakeSprite(string name, Transform parent, Sprite sp, Vector2 aMin, Vector2 aMax, bool preserveAspect, Color col)
	{
		var rt = MakeRect(name, parent, aMin, aMax);
		rt.gameObject.AddComponent<CanvasRenderer>();
		var img = rt.gameObject.AddComponent<Image>();
		img.sprite = sp;
		img.color = col;
		img.preserveAspect = preserveAspect;
		img.raycastTarget = false;
		return img;
	}

	private Text MakeLabel(string name, Transform parent, Vector2 aMin, Vector2 aMax, int size, Color col, TextAnchor align)
	{
		var rt = MakeRect(name, parent, aMin, aMax);
		var t = rt.gameObject.AddComponent<Text>();
		t.font = m_font;
		t.fontStyle = FontStyle.Bold;
		t.fontSize = size;
		t.color = col;
		t.alignment = align;
		t.horizontalOverflow = HorizontalWrapMode.Wrap;
		t.verticalOverflow = VerticalWrapMode.Overflow;
		t.raycastTarget = false;
		return t;
	}
}
