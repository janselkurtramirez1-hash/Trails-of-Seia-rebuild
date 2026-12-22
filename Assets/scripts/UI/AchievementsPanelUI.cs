using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause-Menu / Settings-matched Achievements screen inside MainMenu's achievementsPage.
/// Shares exact framing, dancing magenta border, diagonal accents, staggered EaseOutBack entrances,
/// spring hover/selection physics, glowing outline pulses, gold left markers, flash feedback,
/// smooth progress bar animation, side detail card, and full keyboard + mouse support.
/// </summary>
public class AchievementsPanelUI : MonoBehaviour
{
	private const float CardSkew = 18f;
	private const float SpringStiffness = 260f;
	private const float SpringDamping = 12f;

	private enum Filter { All, Unlocked, Locked }

	private static readonly Color WindowColor = new Color(0.10f, 0.04f, 0.15f, 0.98f);
	private static readonly Color FrameColor = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color TextColor = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color GoldColor = new Color(1f, 0.85f, 0.35f, 1f);
	private static readonly Color CardUnlocked = new Color(0.28f, 0.12f, 0.42f, 0.98f);
	private static readonly Color CardUnlockedSelected = new Color(0.80f, 0.22f, 0.65f, 1f);
	private static readonly Color CardLocked = new Color(0.14f, 0.07f, 0.21f, 0.94f);
	private static readonly Color CardLockedSelected = new Color(0.56f, 0.16f, 0.50f, 0.98f);
	private static readonly Color ButtonColor = new Color(0.26f, 0.10f, 0.35f, 1f);
	private static readonly Color SelectedColor = new Color(0.80f, 0.22f, 0.65f, 1f);
	private static readonly Color TrackColor = new Color(0.06f, 0.02f, 0.10f, 0.95f);

	private sealed class CardItem
	{
		public AchievementDefinition def;
		public AchievementState state;
		public Color tierColor;
		public RectTransform rect;
		public CanvasGroup group;
		public SlantGraphic body, outline, marker, flashGraphic;
		public Color currentColor;
		public float scale = 1f;
		public float scaleVelocity;
		public float appearStart;
		public float flash;
		public float baseY;
		public float slideFrom;
	}

	private sealed class TabItem
	{
		public Filter filter;
		public RectTransform rect;
		public SlantGraphic bg, outline, flashGraphic;
		public Text label;
		public Color currentColor = ButtonColor;
		public float scale = 1f;
		public float scaleVelocity;
		public float flash;
		public bool hovered;
	}

	private Action m_onBack;
	private Font m_font;
	private bool m_built;
	private Filter m_filter = Filter.All;
	private float m_clock;
	private float m_listClock;
	private int m_selected;
	private Vector2 m_lastMouse;
	private float m_displayedProgress;
	private float m_targetProgress;
	private float m_infoPunch;
	private float m_targetScroll = 1f;
	private bool m_scrollLerpActive;

	private RectTransform m_windowRoot;
	private CanvasGroup m_windowGroup;
	private RectTransform m_headerGroup;
	private RectTransform m_footerGroup;
	private RectTransform m_infoRoot;
	private CanvasGroup m_infoGroup;
	private Text m_countText;
	private SlantGraphic m_progressFill;
	private ScrollRect m_scroll;
	private RectTransform m_gridContent;

	// Right-side detail card (mirrors SettingsPanelUI's InfoCard)
	private SlantGraphic m_detailGem;
	private Text m_detailCat;
	private Text m_detailTitle;
	private Text m_detailDesc;
	private Text m_detailStatus;
	private SlantGraphic m_detailBarBg;
	private SlantGraphic m_detailBarFill;
	private float m_detailBarDisplay;
	private float m_detailBarTarget;

	// Animated BACK button
	private RectTransform m_backRect;
	private SlantGraphic m_backBg, m_backOutline, m_backFlash;
	private bool m_backHover;
	private float m_backScale = 1f;
	private float m_backVel;
	private float m_backFlashAmt;

	private readonly List<TabItem> m_tabs = new List<TabItem>();
	private readonly List<CardItem> m_cards = new List<CardItem>();
	private GameObject m_emptyObj;

	public void Initialize(Action onBack)
	{
		m_onBack = onBack;
		if (!m_built) BuildUI();
		RebuildList();
	}

	private void OnEnable()
	{
		if (!m_built) BuildUI();
		m_clock = 0f;
		m_listClock = 0f;
		m_displayedProgress = 0f;
		m_detailBarDisplay = 0f;
		m_lastMouse = Input.mousePosition;
		RebuildList();
		ZigzagBorder.RegisterInteractiveTest(IsPointerOverControl);
	}

	private void OnDisable()
	{
		ZigzagBorder.UnregisterInteractiveTest(IsPointerOverControl);
	}

	private bool IsPointerOverControl(Vector2 screenPos)
	{
		if (!isActiveAndEnabled || !m_built) return false;
		if (m_backRect != null && RectTransformUtility.RectangleContainsScreenPoint(m_backRect, screenPos, null)) return true;
		for (int i = 0; i < m_tabs.Count; i++)
			if (m_tabs[i].rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_tabs[i].rect, screenPos, null)) return true;
		if (m_scroll != null && m_scroll.viewport != null && RectTransformUtility.RectangleContainsScreenPoint(m_scroll.viewport, screenPos, null))
		{
			for (int i = 0; i < m_cards.Count; i++)
				if (m_cards[i].rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_cards[i].rect, screenPos, null)) return true;
		}
		return false;
	}

	private void Update()
	{
		if (!m_built) return;
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_clock += dt;
		m_listClock += dt;

		HandleInput();
		Animate(dt);
	}

	private void SetFilter(Filter filter)
	{
		if (m_filter == filter) return;
		m_filter = filter;
		Sfx.Play("ui_move", 0.55f);
		for (int i = 0; i < m_tabs.Count; i++)
		{
			if (m_tabs[i].filter == filter)
			{
				m_tabs[i].flash = 1f;
				m_tabs[i].scaleVelocity += 4.5f;
			}
		}
		m_listClock = 0f;
		RebuildList();
	}

	private void HandleInput()
	{
		if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Tab))
			SetFilter((Filter)(((int)m_filter + 1) % 3));
		if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
			SetFilter((Filter)(((int)m_filter + 2) % 3));
		if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
			SetFilter((Filter)(((int)m_filter + 1) % 3));

		if (m_cards.Count > 0)
		{
			if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) SelectCard(m_selected - 1, true);
			if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) SelectCard(m_selected + 1, true);
		}

		Vector2 mouse = Input.mousePosition;
		bool moved = (mouse - m_lastMouse).sqrMagnitude > 0.25f;
		m_lastMouse = mouse;

		// Back button hover / click
		bool backHov = m_backRect != null && RectTransformUtility.RectangleContainsScreenPoint(m_backRect, mouse, null);
		if (backHov && !m_backHover) Sfx.Play("ui_move", 0.5f);
		m_backHover = backHov;
		if (Input.GetMouseButtonDown(0) && m_backHover)
		{
			m_backFlashAmt = 1f;
			m_backVel += 5f;
			Sfx.Play("ui_back", 0.6f);
			m_onBack?.Invoke();
			return;
		}

		// Filter tabs hover / click
		for (int i = 0; i < m_tabs.Count; i++)
		{
			bool hov = RectTransformUtility.RectangleContainsScreenPoint(m_tabs[i].rect, mouse, null);
			if (hov && !m_tabs[i].hovered) Sfx.Play("ui_move", 0.5f);
			m_tabs[i].hovered = hov;
			if (hov && Input.GetMouseButtonDown(0))
			{
				SetFilter(m_tabs[i].filter);
				return;
			}
		}

		if (Input.mouseScrollDelta.sqrMagnitude > 0.01f) m_scrollLerpActive = false;

		// Card hover / click (only inside viewport!)
		if (m_scroll != null && RectTransformUtility.RectangleContainsScreenPoint(m_scroll.viewport, mouse, null))
		{
			for (int i = 0; i < m_cards.Count; i++)
			{
				if (RectTransformUtility.RectangleContainsScreenPoint(m_cards[i].rect, mouse, null))
				{
					if (moved) SelectCard(i, false);
					if (Input.GetMouseButtonDown(0))
					{
						SelectCard(i, false);
						Sfx.Play("ui_confirm", 0.55f);
						m_cards[i].flash = 0.85f;
						m_cards[i].scaleVelocity += 4.5f;
					}
					break;
				}
			}
		}
	}

	private void SelectCard(int index, bool scrollIntoView)
	{
		if (m_cards.Count == 0) return;
		index = (index + m_cards.Count) % m_cards.Count;
		if (index == m_selected) return;

		m_selected = index;
		Sfx.Play("ui_move", 0.5f);
		m_cards[index].scaleVelocity += 3.5f;
		m_cards[index].rect.SetAsLastSibling();
		m_infoPunch = 1f;
		UpdateDetailCard();

		if (scrollIntoView && m_scroll != null && m_cards.Count > 1)
		{
			float contentH = m_gridContent.rect.height;
			float viewH = m_scroll.viewport.rect.height;
			if (contentH > viewH + 1f)
			{
				float cardCenter = -m_cards[index].baseY + 37f;
				m_targetScroll = 1f - Mathf.Clamp01((cardCenter - viewH * 0.5f) / (contentH - viewH));
				m_scrollLerpActive = true;
			}
		}
	}

	private void UpdateDetailCard()
	{
		if (m_cards.Count == 0)
		{
			m_detailGem.color = new Color(0.35f, 0.25f, 0.42f, 0.7f);
			m_detailCat.text = "STAGE 1";
			m_detailCat.color = new Color(TextColor.r, TextColor.g, TextColor.b, 0.55f);
			m_detailTitle.text = m_filter == Filter.Unlocked ? "NONE YET" : "ALL CLEAR!";
			m_detailDesc.text = m_filter == Filter.Unlocked
				? "Clear Stage 1, awaken platform altars, and beat challenge records to earn medals."
				: "Every single Stage 1 achievement is unlocked!";
			m_detailStatus.text = "KEEP EXPLORING";
			m_detailStatus.color = FrameColor;
			m_detailBarTarget = m_filter == Filter.Unlocked ? 0f : 1f;
			return;
		}

		var card = m_cards[Mathf.Clamp(m_selected, 0, m_cards.Count - 1)];
		var def = card.def;
		var st = card.state;
		Color tierCol = card.tierColor;

		m_detailGem.color = st.unlocked ? tierCol : new Color(0.35f, 0.25f, 0.42f, 0.85f);
		m_detailCat.text = def.category + "  •  " + def.tier.ToString().ToUpperInvariant();
		m_detailCat.color = st.unlocked ? tierCol : new Color(TextColor.r, TextColor.g, TextColor.b, 0.65f);
		m_detailTitle.text = def.title;
		m_detailDesc.text = def.description;

		if (st.unlocked)
		{
			string dateStr = "";
			if (!string.IsNullOrEmpty(st.dateIso) && DateTime.TryParse(st.dateIso, out DateTime dt))
				dateStr = "  •  " + dt.ToLocalTime().ToString("yyyy-MM-dd");
			m_detailStatus.text = "UNLOCKED" + dateStr;
			m_detailStatus.color = GoldColor;
			m_detailBarTarget = 1f;
		}
		else
		{
			m_detailStatus.text = def.goal > 1 ? ("PROGRESS  " + st.progress + " / " + def.goal) : "LOCKED";
			m_detailStatus.color = FrameColor;
			m_detailBarTarget = def.goal > 1 ? Mathf.Clamp01(st.progress / (float)def.goal) : 0f;
		}
	}

	private void RebuildList()
	{
		if (!m_built) return;

		int total = AchievementStore.Definitions.Length;
		int unlocked = AchievementStore.UnlockedCount;
		m_targetProgress = total > 0 ? unlocked / (float)total : 0f;
		m_countText.text = unlocked + " / " + total + "  UNLOCKED  (" + Mathf.RoundToInt(m_targetProgress * 100f) + "%)";

		for (int i = 0; i < m_cards.Count; i++) Destroy(m_cards[i].rect.gameObject);
		m_cards.Clear();
		if (m_emptyObj != null) { Destroy(m_emptyObj); m_emptyObj = null; }

		var list = new List<AchievementDefinition>();
		for (int i = 0; i < AchievementStore.Definitions.Length; i++)
		{
			var def = AchievementStore.Definitions[i];
			var st = AchievementStore.GetState(def.id);
			if (m_filter == Filter.Unlocked && !st.unlocked) continue;
			if (m_filter == Filter.Locked && st.unlocked) continue;
			list.Add(def);
		}

		if (list.Count == 0)
		{
			var empty = MakeLabel("Empty", m_gridContent, new Vector2(0.05f, 0.25f), new Vector2(0.95f, 0.75f), 26,
				new Color(TextColor.r, TextColor.g, TextColor.b, 0.58f), TextAnchor.MiddleCenter);
			empty.text = m_filter == Filter.Unlocked
				? "NO ACHIEVEMENTS UNLOCKED YET — PLAY STAGE 1!"
				: "EVERY STAGE 1 ACHIEVEMENT IS COMPLETE!";
			m_emptyObj = empty.gameObject;
			m_gridContent.sizeDelta = new Vector2(0f, 340f);
			m_selected = 0;
			UpdateDetailCard();
			return;
		}

		const float rowH = 74f;
		const float gap = 10f;
		float contentH = list.Count * rowH + Mathf.Max(0, list.Count - 1) * gap + 12f;
		m_gridContent.sizeDelta = new Vector2(0f, contentH);
		m_targetScroll = 1f;
		m_scrollLerpActive = false;
		if (m_scroll != null) m_scroll.verticalNormalizedPosition = 1f;

		for (int i = 0; i < list.Count; i++)
		{
			var def = list[i];
			var st = AchievementStore.GetState(def.id);
			Color tierCol = AchievementToastUI.TierColor(def.tier);

			var rt = MakeRect("Card_" + def.id, m_gridContent, new Vector2(0f, 1f), new Vector2(1f, 1f));
			rt.pivot = new Vector2(0.5f, 1f);
			rt.offsetMin = new Vector2(22f, 0f);
			rt.offsetMax = new Vector2(-22f, 0f);
			rt.sizeDelta = new Vector2(rt.sizeDelta.x, rowH);
			float baseY = -i * (rowH + gap) - 6f;
			rt.anchoredPosition = new Vector2(-320f, baseY);
			var grp = rt.gameObject.AddComponent<CanvasGroup>();
			grp.alpha = 0f;

			var sh = MakeSlant("Shadow", rt, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.46f), CardSkew, 1f);
			sh.rectTransform.offsetMin = new Vector2(5f, -6f);
			sh.rectTransform.offsetMax = new Vector2(5f, -6f);

			var outline = MakeSlant("Outline", rt, Vector2.zero, Vector2.one, new Color(TextColor.r, TextColor.g, TextColor.b, 0f), CardSkew + 6f, 1f);
			outline.rectTransform.offsetMin = new Vector2(-3f, -3f);
			outline.rectTransform.offsetMax = new Vector2(3f, 3f);

			Color baseCol = st.unlocked ? CardUnlocked : CardLocked;
			var body = MakeSlant("Body", rt, Vector2.zero, Vector2.one, baseCol, CardSkew, 0.78f);
			var flash = MakeSlant("Flash", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), CardSkew, 1f);

			// Left gold selection Marker (matches SettingsPanelUI!).
			var marker = MakeSlant("Marker", rt, new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0f), 6f, 1f);
			marker.rectTransform.offsetMin = new Vector2(-2f, 0f);
			marker.rectTransform.offsetMax = new Vector2(10f, 0f);

			// Diamond tier gem.
			var gem = MakeSlant("Gem", rt, new Vector2(0.055f, 0.5f), new Vector2(0.055f, 0.5f),
				st.unlocked ? tierCol : new Color(0.35f, 0.25f, 0.42f, 0.85f), 0f, 1f);
			gem.rectTransform.sizeDelta = new Vector2(28f, 28f);
			gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

			var title = MakeLabel("Title", rt, new Vector2(0.11f, 0.46f), new Vector2(0.73f, 0.90f), 22,
				st.unlocked ? Color.white : new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f), TextAnchor.MiddleLeft);
			title.text = def.title;

			var desc = MakeLabel("Desc", rt, new Vector2(0.11f, 0.10f), new Vector2(0.76f, 0.48f), 15,
				new Color(TextColor.r, TextColor.g, TextColor.b, st.unlocked ? 0.88f : 0.68f), TextAnchor.MiddleLeft);
			desc.fontStyle = FontStyle.Normal;
			desc.text = def.description;

			var status = MakeLabel("Status", rt, new Vector2(0.74f, 0f), new Vector2(0.96f, 1f), 18,
				st.unlocked ? GoldColor : new Color(TextColor.r, TextColor.g, TextColor.b, 0.48f), TextAnchor.MiddleRight);
			status.text = st.unlocked ? "UNLOCKED" : (def.goal > 1 ? st.progress + " / " + def.goal : "LOCKED");

			m_cards.Add(new CardItem
			{
				def = def,
				state = st,
				tierColor = tierCol,
				rect = rt,
				group = grp,
				body = body,
				outline = outline,
				marker = marker,
				flashGraphic = flash,
				currentColor = baseCol,
				appearStart = 0.05f + i * 0.04f,
				baseY = baseY,
				slideFrom = -320f
			});
		}

		m_selected = 0;
		m_infoPunch = 0.6f;
		UpdateDetailCard();
	}

	private void Animate(float dt)
	{
		float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
		float colorBlend = 1f - Mathf.Exp(-14f * dt);

		// Unified fluid window entrance (exact match with Settings & Leaderboard).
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

		// Side detail card slides in with EaseOutBack + gentle selection punch.
		float infoEase = UITween.EaseOutBack(Mathf.Clamp01((m_clock - 0.08f) / 0.40f), 1.25f);
		m_infoPunch = Mathf.MoveTowards(m_infoPunch, 0f, dt * 4f);
		if (m_infoRoot != null)
		{
			m_infoRoot.anchoredPosition = new Vector2(Mathf.LerpUnclamped(260f, 0f, infoEase), 0f);
			m_infoRoot.localScale = Vector3.one * (Mathf.LerpUnclamped(0.90f, 1f, infoEase) + Mathf.Sin(m_infoPunch * Mathf.PI) * 0.03f);
		}
		if (m_infoGroup != null) m_infoGroup.alpha = Mathf.Clamp01((m_clock - 0.06f) / 0.18f);

		// Smoothly animate overall progress bar & side card bar.
		m_displayedProgress = Mathf.Lerp(m_displayedProgress, m_targetProgress, 1f - Mathf.Exp(-7f * dt));
		m_progressFill.rectTransform.anchorMax = new Vector2(m_displayedProgress, 1f);
		m_progressFill.rectTransform.offsetMax = Vector2.zero;

		m_detailBarDisplay = Mathf.Lerp(m_detailBarDisplay, m_detailBarTarget, 1f - Mathf.Exp(-10f * dt));
		m_detailBarFill.rectTransform.anchorMax = new Vector2(m_detailBarDisplay, 1f);
		m_detailBarFill.rectTransform.offsetMax = Vector2.zero;

		if (m_scrollLerpActive && m_scroll != null)
		{
			float next = Mathf.Lerp(m_scroll.verticalNormalizedPosition, m_targetScroll, 1f - Mathf.Exp(-12f * dt));
			m_scroll.verticalNormalizedPosition = next;
			if (Mathf.Abs(next - m_targetScroll) < 0.002f)
			{
				m_scroll.verticalNormalizedPosition = m_targetScroll;
				m_scrollLerpActive = false;
			}
		}

		// Animate filter tabs with spring feedback.
		for (int i = 0; i < m_tabs.Count; i++)
		{
			var tab = m_tabs[i];
			bool active = tab.filter == m_filter;
			float target = active ? 1.06f : (tab.hovered ? 1.035f : 1f);
			tab.scaleVelocity += (target - tab.scale) * SpringStiffness * dt;
			tab.scaleVelocity -= tab.scaleVelocity * Mathf.Min(1f, SpringDamping * dt);
			tab.scale += tab.scaleVelocity * dt;
			tab.rect.localScale = Vector3.one * tab.scale;

			Color tabCol = active ? SelectedColor : (tab.hovered ? Color.Lerp(ButtonColor, SelectedColor, 0.42f) : ButtonColor);
			tab.currentColor = Color.Lerp(tab.currentColor, tabCol, colorBlend);
			tab.bg.color = tab.currentColor;
			tab.outline.color = new Color(TextColor.r, TextColor.g, TextColor.b, active ? 0.5f + 0.3f * pulse : (tab.hovered ? 0.35f : 0f));
			tab.label.color = active || tab.hovered ? Color.white : new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f);
			tab.flash = Mathf.MoveTowards(tab.flash, 0f, dt * 3.5f);
			tab.flashGraphic.color = new Color(1f, 1f, 1f, tab.flash * 0.75f);
		}

		// Animate cards with exact SettingsPanelUI spring feel!
		for (int i = 0; i < m_cards.Count; i++)
		{
			var card = m_cards[i];
			bool selected = i == m_selected;

			float appear = Mathf.Clamp01((m_listClock - card.appearStart) / 0.34f);
			float slide = Mathf.LerpUnclamped(card.slideFrom, 0f, UITween.EaseOutBack(appear, 1.3f));
			card.group.alpha = Mathf.Clamp01(appear * 2.6f);
			card.rect.anchoredPosition = new Vector2(slide, card.baseY);

			float target = selected ? 1.028f : 1f;
			card.scaleVelocity += (target - card.scale) * SpringStiffness * dt;
			card.scaleVelocity -= card.scaleVelocity * Mathf.Min(1f, SpringDamping * dt);
			card.scale += card.scaleVelocity * dt;
			card.rect.localScale = Vector3.one * card.scale;
			card.rect.localRotation = Quaternion.Euler(0f, 0f, selected ? Mathf.Sin(Time.unscaledTime * 3f) * 0.35f : 0f);

			Color wanted = card.state.unlocked
				? (selected ? CardUnlockedSelected : CardUnlocked)
				: (selected ? CardLockedSelected : CardLocked);
			card.currentColor = Color.Lerp(card.currentColor, wanted, colorBlend);
			card.body.color = card.currentColor;

			Color outlCol = card.state.unlocked ? card.tierColor : TextColor;
			card.outline.color = new Color(outlCol.r, outlCol.g, outlCol.b, selected ? 0.55f + 0.32f * pulse : (card.state.unlocked ? 0.22f : 0f));
			card.marker.color = new Color(GoldColor.r, GoldColor.g, GoldColor.b, selected ? 1f : 0f);

			card.flash = Mathf.MoveTowards(card.flash, 0f, dt * 3.2f);
			card.flashGraphic.color = new Color(1f, 1f, 1f, card.flash * 0.75f);
		}

		// Animate BACK button.
		if (m_backRect != null)
		{
			float bt = m_backHover ? 1.08f : 1f;
			m_backVel += (bt - m_backScale) * SpringStiffness * dt;
			m_backVel -= m_backVel * Mathf.Min(1f, SpringDamping * dt);
			m_backScale += m_backVel * dt;
			m_backRect.localScale = Vector3.one * m_backScale;
			m_backBg.color = Color.Lerp(m_backBg.color, m_backHover ? SelectedColor : ButtonColor, colorBlend);
			m_backOutline.color = new Color(TextColor.r, TextColor.g, TextColor.b, m_backHover ? 0.55f + 0.3f * pulse : 0f);
			m_backFlashAmt = Mathf.MoveTowards(m_backFlashAmt, 0f, dt * 3.5f);
			m_backFlash.color = new Color(1f, 1f, 1f, m_backFlashAmt * 0.8f);
		}
	}

	private void BuildUI()
	{
		m_built = true;
		m_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		for (int i = 0; i < transform.childCount; i++)
		{
			var ch = transform.GetChild(i);
			if (ch.name != "ZigzagBackground")
				ch.gameObject.SetActive(false);
		}

		// Exact same two-panel silhouette & proportions as SettingsPanelUI!
		m_windowRoot = MakeRect("AchievementsWindow", transform, new Vector2(0.06f, 0.125f), new Vector2(0.60f, 0.805f));
		m_windowGroup = m_windowRoot.gameObject.AddComponent<CanvasGroup>();

		var frame = MakeSlant("Frame", m_windowRoot, Vector2.zero, Vector2.one, FrameColor, 0f, 1f);
		frame.rectTransform.offsetMin = new Vector2(-12f, -12f);
		frame.rectTransform.offsetMax = new Vector2(12f, 12f);
		frame.gameObject.AddComponent<DancingBorder>().bobHeight = 4f;

		MakeSlant("Window", m_windowRoot, Vector2.zero, Vector2.one, WindowColor, 0f, 1f);
		MakeSlant("AccentBand", m_windowRoot, new Vector2(0.72f, 0f), new Vector2(0.84f, 1f), new Color(0.30f, 0.10f, 0.40f, 0.35f), 140f, 1f);
		MakeSlant("AccentLine", m_windowRoot, new Vector2(0.86f, 0f), new Vector2(0.875f, 1f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.25f), 140f, 1f);

		// Header strip matching SettingsPanelUI.
		m_headerGroup = MakeRect("HeaderGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("HeaderStrip", m_headerGroup, new Vector2(0f, 0.875f), new Vector2(0.50f, 0.985f), FrameColor, 38f, 0.8f);
		var hdr = MakeLabel("HeaderText", m_headerGroup, new Vector2(0.045f, 0.875f), new Vector2(0.49f, 0.985f), 34, Color.white, TextAnchor.MiddleLeft);
		hdr.text = "STAGE 1 FEATS";
		var hs = hdr.gameObject.AddComponent<Shadow>();
		hs.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		hs.effectDistance = new Vector2(3f, -3f);

		m_countText = MakeLabel("Count", m_headerGroup, new Vector2(0.51f, 0.925f), new Vector2(0.955f, 0.982f), 20, GoldColor, TextAnchor.MiddleRight);
		var barBg = MakeSlant("ProgressTrack", m_headerGroup, new Vector2(0.53f, 0.882f), new Vector2(0.955f, 0.916f), TrackColor, 10f, 1f);
		m_progressFill = MakeSlant("ProgressFill", barBg.rectTransform, Vector2.zero, new Vector2(0f, 1f), GoldColor, 10f, 0.82f);

		// Filter tabs.
		string[] tabNames = { "ALL", "UNLOCKED", "LOCKED" };
		for (int i = 0; i < 3; i++)
		{
			float x0 = 0.04f + i * 0.185f;
			var rt = MakeRect("Tab_" + tabNames[i], m_windowRoot, new Vector2(x0, 0.79f), new Vector2(x0 + 0.168f, 0.852f));
			var outl = MakeSlant("Outline", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 20f, 1f);
			outl.rectTransform.offsetMin = new Vector2(-2f, -2f);
			outl.rectTransform.offsetMax = new Vector2(2f, 2f);
			var bg = MakeSlant("Bg", rt, Vector2.zero, Vector2.one, ButtonColor, 18f, 0.82f);
			var fl = MakeSlant("Flash", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 18f, 1f);
			var lbl = MakeLabel("Label", rt, Vector2.zero, Vector2.one, 18, TextColor, TextAnchor.MiddleCenter);
			lbl.text = tabNames[i];
			m_tabs.Add(new TabItem { filter = (Filter)i, rect = rt, bg = bg, outline = outl, flashGraphic = fl, label = lbl });
		}

		// Scrollable list viewport.
		var vp = MakeRect("Viewport", m_windowRoot, new Vector2(0.02f, 0.11f), new Vector2(0.98f, 0.77f));
		vp.gameObject.AddComponent<RectMask2D>();
		var vpImg = vp.gameObject.AddComponent<Image>();
		vpImg.color = new Color(0f, 0f, 0f, 0f);
		vpImg.raycastTarget = true;

		m_gridContent = MakeRect("Content", vp, new Vector2(0f, 1f), new Vector2(1f, 1f));
		m_gridContent.pivot = new Vector2(0.5f, 1f);

		m_scroll = vp.gameObject.AddComponent<ScrollRect>();
		m_scroll.content = m_gridContent;
		m_scroll.viewport = vp;
		m_scroll.horizontal = false;
		m_scroll.vertical = true;
		m_scroll.movementType = ScrollRect.MovementType.Elastic;
		m_scroll.scrollSensitivity = 36f;

		// Footer strip matching SettingsPanelUI.
		m_footerGroup = MakeRect("FooterGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("FooterStrip", m_footerGroup, new Vector2(0f, 0.018f), new Vector2(0.76f, 0.082f), new Color(0.18f, 0.06f, 0.25f, 0.92f), 28f, 1f);
		var hints = MakeLabel("Hints", m_footerGroup, new Vector2(0.04f, 0.018f), new Vector2(0.74f, 0.082f), 18, new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f), TextAnchor.MiddleLeft);
		hints.text = "W / S  SELECT      A / D  FILTER      ESC  BACK";
		hints.horizontalOverflow = HorizontalWrapMode.Overflow;

		m_backRect = MakeRect("BackBtn", m_footerGroup, new Vector2(0.79f, 0.018f), new Vector2(0.96f, 0.082f));
		m_backOutline = MakeSlant("Outline", m_backRect, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 22f, 1f);
		m_backOutline.rectTransform.offsetMin = new Vector2(-3f, -3f);
		m_backOutline.rectTransform.offsetMax = new Vector2(3f, 3f);
		m_backBg = MakeSlant("Bg", m_backRect, Vector2.zero, Vector2.one, ButtonColor, 20f, 0.8f);
		m_backFlash = MakeSlant("Flash", m_backRect, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 20f, 1f);
		MakeLabel("Label", m_backRect, Vector2.zero, Vector2.one, 22, TextColor, TextAnchor.MiddleCenter).text = "BACK";

		// Right-side detail card (exact same slot as SettingsPanelUI's InfoCard!).
		m_infoRoot = MakeRect("AchievementDetailCard", transform, new Vector2(0.635f, 0.36f), new Vector2(0.94f, 0.77f));
		m_infoGroup = m_infoRoot.gameObject.AddComponent<CanvasGroup>();

		var iFrame = MakeSlant("Frame", m_infoRoot, Vector2.zero, Vector2.one, FrameColor, 34f, 1f);
		iFrame.rectTransform.offsetMin = new Vector2(-8f, -8f);
		iFrame.rectTransform.offsetMax = new Vector2(8f, 8f);
		MakeSlant("Body", m_infoRoot, Vector2.zero, Vector2.one, WindowColor, 34f, 1f);

		m_detailGem = MakeSlant("DetailGem", m_infoRoot, new Vector2(0.18f, 0.78f), new Vector2(0.18f, 0.78f), GoldColor, 0f, 1f);
		m_detailGem.rectTransform.sizeDelta = new Vector2(44f, 44f);
		m_detailGem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

		m_detailCat = MakeLabel("DetailCat", m_infoRoot, new Vector2(0.29f, 0.70f), new Vector2(0.92f, 0.86f), 17, GoldColor, TextAnchor.MiddleLeft);
		m_detailTitle = MakeLabel("DetailTitle", m_infoRoot, new Vector2(0.10f, 0.49f), new Vector2(0.90f, 0.68f), 32, Color.white, TextAnchor.MiddleLeft);
		var dts = m_detailTitle.gameObject.AddComponent<Shadow>();
		dts.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		dts.effectDistance = new Vector2(3f, -3f);

		m_detailDesc = MakeLabel("DetailDesc", m_infoRoot, new Vector2(0.10f, 0.25f), new Vector2(0.90f, 0.49f), 20, new Color(TextColor.r, TextColor.g, TextColor.b, 0.88f), TextAnchor.UpperLeft);
		m_detailDesc.fontStyle = FontStyle.Normal;

		m_detailBarBg = MakeSlant("DetailBarTrack", m_infoRoot, new Vector2(0.10f, 0.17f), new Vector2(0.90f, 0.22f), TrackColor, 10f, 1f);
		m_detailBarFill = MakeSlant("DetailBarFill", m_detailBarBg.rectTransform, Vector2.zero, new Vector2(0f, 1f), GoldColor, 10f, 0.85f);

		m_detailStatus = MakeLabel("DetailStatus", m_infoRoot, new Vector2(0.10f, 0.05f), new Vector2(0.90f, 0.16f), 20, GoldColor, TextAnchor.MiddleLeft);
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
