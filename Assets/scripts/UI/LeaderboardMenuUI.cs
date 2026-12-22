using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause-Menu / Settings-matched Leaderboard screen inside MainMenu's leaderboardPage.
/// Shares exact framing, dancing magenta border, diagonal accents, staggered EaseOutBack entrances,
/// spring hover/selection physics, glowing outline pulses, gold left markers, flash feedback,
/// animated side detail card (score count-up!), and full keyboard + mouse support.
/// </summary>
public class LeaderboardMenuUI : MonoBehaviour
{
	private const float RowSkew = 18f;
	private const float SpringStiffness = 260f;
	private const float SpringDamping = 12f;

	private static readonly Color WindowColor = new Color(0.10f, 0.04f, 0.15f, 0.98f);
	private static readonly Color FrameColor = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color TextColor = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color GoldColor = new Color(1f, 0.85f, 0.35f, 1f);
	private static readonly Color SilverColor = new Color(0.75f, 0.86f, 1f, 1f);
	private static readonly Color BronzeColor = new Color(0.90f, 0.56f, 0.34f, 1f);
	private static readonly Color ButtonColor = new Color(0.26f, 0.10f, 0.35f, 1f);
	private static readonly Color SelectedColor = new Color(0.80f, 0.22f, 0.65f, 1f);
	private static readonly Color RowEven = new Color(0.20f, 0.08f, 0.30f, 0.95f);
	private static readonly Color RowOdd = new Color(0.15f, 0.06f, 0.23f, 0.95f);
	private static readonly Color RowTop = new Color(0.32f, 0.15f, 0.38f, 0.98f);

	private sealed class RowItem
	{
		public int position;
		public LeaderboardEntry entry;
		public RectTransform rect;
		public CanvasGroup group;
		public SlantGraphic body, outline, marker, flashGraphic;
		public Color baseColor;
		public Color currentColor;
		public float scale = 1f;
		public float scaleVelocity;
		public float appearStart;
		public float flash;
		public float baseY;
	}

	private sealed class TabItem
	{
		public string mapId;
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
	private string m_activeMapId = "map01";
	private float m_clock;
	private float m_listClock;
	private int m_selected;
	private Vector2 m_lastMouse;
	private float m_infoPunch;
	private float m_shownScore;
	private int m_targetScore;

	private RectTransform m_windowRoot;
	private CanvasGroup m_windowGroup;
	private RectTransform m_headerGroup;
	private RectTransform m_footerGroup;
	private RectTransform m_tabsRoot;
	private RectTransform m_rowsRoot;
	private RectTransform m_infoRoot;
	private CanvasGroup m_infoGroup;
	private Text m_cardCaption;
	private Text m_bestRankText;
	private Text m_bestScoreText;
	private Text m_bestTimeText;
	private Text m_detailMetaText;
	private Text m_totalRunsText;
	private GameObject m_emptyCard;

	// Animated BACK button
	private RectTransform m_backRect;
	private SlantGraphic m_backBg, m_backOutline, m_backFlash;
	private bool m_backHover;
	private float m_backScale = 1f;
	private float m_backVel;
	private float m_backFlashAmt;

	private readonly List<TabItem> m_tabs = new List<TabItem>();
	private readonly List<RowItem> m_rows = new List<RowItem>();
	private readonly List<string> m_mapIds = new List<string>();

	public void Initialize(Action onBack)
	{
		m_onBack = onBack;
		if (!m_built) BuildUI();
		Refresh();
	}

	private void OnEnable()
	{
		if (!m_built) BuildUI();
		m_clock = 0f;
		m_listClock = 0f;
		m_shownScore = 0f;
		m_lastMouse = Input.mousePosition;
		Refresh();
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
		for (int i = 0; i < m_rows.Count; i++)
			if (m_rows[i].rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_rows[i].rect, screenPos, null)) return true;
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

	private void HandleInput()
	{
		if (m_mapIds.Count > 1)
		{
			if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) StepMap(-1);
			if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) StepMap(1);
		}

		if (m_rows.Count > 0)
		{
			if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) SelectRow(m_selected - 1);
			if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) SelectRow(m_selected + 1);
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

		// Map tab hover / clicks
		for (int i = 0; i < m_tabs.Count; i++)
		{
			bool hov = RectTransformUtility.RectangleContainsScreenPoint(m_tabs[i].rect, mouse, null);
			if (hov && !m_tabs[i].hovered) Sfx.Play("ui_move", 0.5f);
			m_tabs[i].hovered = hov;
			if (hov && Input.GetMouseButtonDown(0))
			{
				if (m_activeMapId != m_tabs[i].mapId)
				{
					m_activeMapId = m_tabs[i].mapId;
					Sfx.Play("ui_move", 0.55f);
					m_listClock = 0f;
					Refresh();
					PulseActiveTab();
				}
				return;
			}
		}

		// Row hover / click
		for (int i = 0; i < m_rows.Count; i++)
		{
			if (RectTransformUtility.RectangleContainsScreenPoint(m_rows[i].rect, mouse, null))
			{
				if (moved) SelectRow(i);
				if (Input.GetMouseButtonDown(0))
				{
					SelectRow(i);
					Sfx.Play("ui_confirm", 0.55f);
					m_rows[i].flash = 0.85f;
					m_rows[i].scaleVelocity += 4.5f;
				}
				break;
			}
		}
	}

	private void StepMap(int dir)
	{
		int cur = m_mapIds.IndexOf(m_activeMapId);
		if (cur < 0) cur = 0;
		int next = (cur + dir + m_mapIds.Count) % m_mapIds.Count;
		m_activeMapId = m_mapIds[next];
		Sfx.Play("ui_move", 0.55f);
		m_listClock = 0f;
		Refresh();
		PulseActiveTab();
	}

	private void PulseActiveTab()
	{
		for (int i = 0; i < m_tabs.Count; i++)
		{
			if (m_tabs[i].mapId == m_activeMapId)
			{
				m_tabs[i].flash = 1f;
				m_tabs[i].scaleVelocity += 4.5f;
				break;
			}
		}
	}

	private void SelectRow(int index)
	{
		if (m_rows.Count == 0) return;
		index = (index + m_rows.Count) % m_rows.Count;
		if (index == m_selected) return;

		m_selected = index;
		Sfx.Play("ui_move", 0.5f);
		m_rows[index].scaleVelocity += 3.5f;
		m_rows[index].rect.SetAsLastSibling();
		m_infoPunch = 1f;
		UpdateDetailCard();
	}

	private void UpdateDetailCard()
	{
		if (m_rows.Count == 0)
		{
			m_cardCaption.text = "PERSONAL BEST";
			m_bestRankText.text = "—";
			m_bestRankText.color = new Color(TextColor.r, TextColor.g, TextColor.b, 0.38f);
			m_targetScore = 0;
			m_shownScore = 0f;
			m_bestScoreText.text = "—";
			m_bestTimeText.text = "--:--.--";
			m_detailMetaText.text = "NO RECORDED RUNS";
			m_totalRunsText.text = "0 RUNS";
			return;
		}

		var row = m_rows[Mathf.Clamp(m_selected, 0, m_rows.Count - 1)];
		var e = row.entry;
		m_cardCaption.text = row.position == 1 ? "PERSONAL BEST  #1" : ("SELECTED RUN  #" + row.position);
		m_bestRankText.text = string.IsNullOrEmpty(e.rank) ? "—" : e.rank;
		m_bestRankText.color = RankColor(e.rank);
		m_targetScore = e.score;
		m_bestTimeText.text = LeaderboardPanel.FormatTime(e.timeSeconds);
		m_detailMetaText.text = "HITS: " + e.hitsTaken + "   •   DEATHS: " + e.deaths;
		m_totalRunsText.text = m_rows.Count + (m_rows.Count == 1 ? " RECORD" : " RECORDS");
	}

	public void Refresh()
	{
		if (!m_built) return;

		m_mapIds.Clear();
		m_mapIds.AddRange(LeaderboardStore.GetMapIds());
		if (!m_mapIds.Contains("map01")) m_mapIds.Insert(0, "map01");
		if (!m_mapIds.Contains(m_activeMapId)) m_activeMapId = m_mapIds[0];

		// Rebuild tabs only when the list of maps changes so flash/spring bounce survives switches.
		int wantedTabs = Mathf.Min(m_mapIds.Count, 4);
		bool tabsMatch = m_tabs.Count == wantedTabs;
		if (tabsMatch)
		{
			for (int i = 0; i < wantedTabs; i++)
			{
				if (m_tabs[i].mapId != m_mapIds[i]) { tabsMatch = false; break; }
			}
		}
		if (!tabsMatch)
		{
			for (int i = 0; i < m_tabs.Count; i++) Destroy(m_tabs[i].rect.gameObject);
			m_tabs.Clear();

			for (int i = 0; i < wantedTabs; i++)
			{
				string mapId = m_mapIds[i];
				float x0 = 0.04f + i * 0.22f;
				var rt = MakeRect("Tab_" + mapId, m_tabsRoot, new Vector2(x0, 0f), new Vector2(x0 + 0.20f, 1f));
				var outl = MakeSlant("Outline", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 20f, 1f);
				outl.rectTransform.offsetMin = new Vector2(-2f, -2f);
				outl.rectTransform.offsetMax = new Vector2(2f, 2f);
				var bg = MakeSlant("Bg", rt, Vector2.zero, Vector2.one, ButtonColor, 18f, 0.82f);
				var fl = MakeSlant("Flash", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 18f, 1f);
				var lbl = MakeLabel("Label", rt, Vector2.zero, Vector2.one, 18, TextColor, TextAnchor.MiddleCenter);
				lbl.text = PrettyMapName(mapId);
				m_tabs.Add(new TabItem { mapId = mapId, rect = rt, bg = bg, outline = outl, flashGraphic = fl, label = lbl });
			}
		}

		// Clear rows.
		for (int i = 0; i < m_rows.Count; i++) Destroy(m_rows[i].rect.gameObject);
		m_rows.Clear();
		if (m_emptyCard != null) { Destroy(m_emptyCard); m_emptyCard = null; }

		var top = LeaderboardStore.GetTop(m_activeMapId, 10);
		if (top.Count == 0)
		{
			var emptyCard = MakeSlant("EmptyCard", m_rowsRoot, new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.76f), RowOdd, 28f, 0.85f);
			var et = MakeLabel("EmptyTitle", emptyCard.rectTransform, new Vector2(0.05f, 0.50f), new Vector2(0.95f, 0.85f), 32, GoldColor, TextAnchor.MiddleCenter);
			et.text = "NO RECORDS YET";
			var ed = MakeLabel("EmptySub", emptyCard.rectTransform, new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.50f), 20, new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f), TextAnchor.MiddleCenter);
			ed.fontStyle = FontStyle.Normal;
			ed.horizontalOverflow = HorizontalWrapMode.Wrap;
			ed.text = "Clear " + PrettyMapName(m_activeMapId) + " to set your first high score and claim #1!";
			m_emptyCard = emptyCard.gameObject;
			m_selected = 0;
			UpdateDetailCard();
			return;
		}

		const float rowH = 38f;
		const float gap = 5f;
		for (int i = 0; i < top.Count; i++)
		{
			var e = top[i];
			var rt = MakeRect("Row_" + i, m_rowsRoot, new Vector2(0f, 1f), new Vector2(1f, 1f));
			rt.pivot = new Vector2(0.5f, 1f);
			rt.sizeDelta = new Vector2(0f, rowH);
			float baseY = -i * (rowH + gap);
			rt.anchoredPosition = new Vector2(-320f, baseY);
			var grp = rt.gameObject.AddComponent<CanvasGroup>();
			grp.alpha = 0f;

			var sh = MakeSlant("Shadow", rt, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.42f), RowSkew, 1f);
			sh.rectTransform.offsetMin = new Vector2(4f, -4f);
			sh.rectTransform.offsetMax = new Vector2(4f, -4f);

			var outline = MakeSlant("Outline", rt, Vector2.zero, Vector2.one, new Color(TextColor.r, TextColor.g, TextColor.b, 0f), RowSkew + 6f, 1f);
			outline.rectTransform.offsetMin = new Vector2(-3f, -2f);
			outline.rectTransform.offsetMax = new Vector2(3f, 2f);

			Color bgCol = i == 0 ? RowTop : (i % 2 == 0 ? RowEven : RowOdd);
			var body = MakeSlant("Bg", rt, Vector2.zero, Vector2.one, bgCol, RowSkew, 0.80f);
			var flash = MakeSlant("Flash", rt, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), RowSkew, 1f);
			var marker = MakeSlant("Marker", rt, new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0f), 6f, 1f);
			marker.rectTransform.offsetMin = new Vector2(-2f, 0f);
			marker.rectTransform.offsetMax = new Vector2(9f, 0f);

			Color posCol = i == 0 ? GoldColor : (i == 1 ? SilverColor : (i == 2 ? BronzeColor : TextColor));
			MakeLabel("Pos", rt, new Vector2(0.03f, 0f), new Vector2(0.12f, 1f), 20, posCol, TextAnchor.MiddleCenter).text = "#" + (i + 1);
			MakeLabel("Score", rt, new Vector2(0.14f, 0f), new Vector2(0.39f, 1f), 20, i == 0 ? GoldColor : Color.white, TextAnchor.MiddleLeft).text = e.score.ToString("N0");
			MakeLabel("Grade", rt, new Vector2(0.41f, 0f), new Vector2(0.51f, 1f), 20, RankColor(e.rank), TextAnchor.MiddleCenter).text = string.IsNullOrEmpty(e.rank) ? "—" : e.rank;
			MakeLabel("Time", rt, new Vector2(0.53f, 0f), new Vector2(0.73f, 1f), 19, TextColor, TextAnchor.MiddleCenter).text = LeaderboardPanel.FormatTime(e.timeSeconds);

			string dateStr = "";
			if (DateTime.TryParse(e.dateIso, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime d))
				dateStr = d.ToLocalTime().ToString("yyyy-MM-dd");
			var dtLbl = MakeLabel("Date", rt, new Vector2(0.74f, 0f), new Vector2(0.97f, 1f), 16, new Color(TextColor.r, TextColor.g, TextColor.b, 0.65f), TextAnchor.MiddleRight);
			dtLbl.fontStyle = FontStyle.Normal;
			dtLbl.text = dateStr;

			m_rows.Add(new RowItem
			{
				position = i + 1,
				entry = e,
				rect = rt,
				group = grp,
				body = body,
				outline = outline,
				marker = marker,
				flashGraphic = flash,
				baseColor = bgCol,
				currentColor = bgCol,
				appearStart = 0.06f + i * 0.042f,
				baseY = baseY
			});
		}

		m_selected = 0;
		m_infoPunch = 0.65f;
		UpdateDetailCard();
	}

	private void Animate(float dt)
	{
		float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
		float colorBlend = 1f - Mathf.Exp(-14f * dt);

		// Unified fluid window entrance (exact match with Settings & Achievements).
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

		// Side personal-best / selected-run card slides in with EaseOutBack + selection punch.
		float infoEase = UITween.EaseOutBack(Mathf.Clamp01((m_clock - 0.08f) / 0.40f), 1.25f);
		m_infoPunch = Mathf.MoveTowards(m_infoPunch, 0f, dt * 4f);
		if (m_infoRoot != null)
		{
			m_infoRoot.anchoredPosition = new Vector2(Mathf.LerpUnclamped(260f, 0f, infoEase), 0f);
			m_infoRoot.localScale = Vector3.one * (Mathf.LerpUnclamped(0.90f, 1f, infoEase) + Mathf.Sin(m_infoPunch * Mathf.PI) * 0.03f);
		}
		if (m_infoGroup != null) m_infoGroup.alpha = Mathf.Clamp01((m_clock - 0.06f) / 0.18f);

		// Smooth score count-up on the side card.
		if (m_rows.Count > 0)
		{
			m_shownScore = Mathf.Lerp(m_shownScore, m_targetScore, 1f - Mathf.Exp(-10f * dt));
			m_bestScoreText.text = Mathf.RoundToInt(m_shownScore).ToString("N0");
		}

		// Animate map tabs with spring feel.
		for (int i = 0; i < m_tabs.Count; i++)
		{
			var tab = m_tabs[i];
			bool active = tab.mapId == m_activeMapId;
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

		// Animate rows with exact SettingsPanelUI spring feel!
		for (int i = 0; i < m_rows.Count; i++)
		{
			var row = m_rows[i];
			bool selected = i == m_selected;

			float appear = Mathf.Clamp01((m_listClock - row.appearStart) / 0.34f);
			float slide = Mathf.LerpUnclamped(-320f, 0f, UITween.EaseOutBack(appear, 1.3f));
			row.group.alpha = Mathf.Clamp01(appear * 2.6f);
			row.rect.anchoredPosition = new Vector2(slide, row.baseY);

			float target = selected ? 1.028f : 1f;
			row.scaleVelocity += (target - row.scale) * SpringStiffness * dt;
			row.scaleVelocity -= row.scaleVelocity * Mathf.Min(1f, SpringDamping * dt);
			row.scale += row.scaleVelocity * dt;
			row.rect.localScale = Vector3.one * row.scale;
			row.rect.localRotation = Quaternion.Euler(0f, 0f, selected ? Mathf.Sin(Time.unscaledTime * 3f) * 0.35f : 0f);

			Color wanted = selected ? SelectedColor : row.baseColor;
			row.currentColor = Color.Lerp(row.currentColor, wanted, colorBlend);
			row.body.color = row.currentColor;

			Color outlCol = row.position == 1 ? GoldColor : TextColor;
			row.outline.color = new Color(outlCol.r, outlCol.g, outlCol.b, selected ? 0.52f + 0.30f * pulse : (row.position == 1 ? 0.28f : 0f));
			row.marker.color = new Color(GoldColor.r, GoldColor.g, GoldColor.b, selected ? 1f : 0f);

			row.flash = Mathf.MoveTowards(row.flash, 0f, dt * 3.2f);
			row.flashGraphic.color = new Color(1f, 1f, 1f, row.flash * 0.75f);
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

		// Exact same two-panel silhouette & proportions as SettingsPanelUI & AchievementsPanelUI!
		m_windowRoot = MakeRect("LeaderboardWindow", transform, new Vector2(0.06f, 0.125f), new Vector2(0.60f, 0.805f));
		m_windowGroup = m_windowRoot.gameObject.AddComponent<CanvasGroup>();

		var frame = MakeSlant("Frame", m_windowRoot, Vector2.zero, Vector2.one, FrameColor, 0f, 1f);
		frame.rectTransform.offsetMin = new Vector2(-12f, -12f);
		frame.rectTransform.offsetMax = new Vector2(12f, 12f);
		frame.gameObject.AddComponent<DancingBorder>().bobHeight = 4f;

		MakeSlant("Window", m_windowRoot, Vector2.zero, Vector2.one, WindowColor, 0f, 1f);
		MakeSlant("AccentBand", m_windowRoot, new Vector2(0.72f, 0f), new Vector2(0.84f, 1f), new Color(0.30f, 0.10f, 0.40f, 0.35f), 140f, 1f);
		MakeSlant("AccentLine", m_windowRoot, new Vector2(0.86f, 0f), new Vector2(0.875f, 1f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.25f), 140f, 1f);

		// Header strip.
		m_headerGroup = MakeRect("HeaderGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("HeaderStrip", m_headerGroup, new Vector2(0f, 0.875f), new Vector2(0.50f, 0.985f), FrameColor, 38f, 0.8f);
		var hdr = MakeLabel("HeaderText", m_headerGroup, new Vector2(0.045f, 0.875f), new Vector2(0.49f, 0.985f), 34, Color.white, TextAnchor.MiddleLeft);
		hdr.text = "TOP RECORDS";
		var hs = hdr.gameObject.AddComponent<Shadow>();
		hs.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		hs.effectDistance = new Vector2(3f, -3f);

		m_tabsRoot = MakeRect("MapTabs", m_headerGroup, new Vector2(0.50f, 0.89f), new Vector2(0.96f, 0.962f));

		// Table header bar.
		var th = MakeRect("TableHeader", m_windowRoot, new Vector2(0.035f, 0.785f), new Vector2(0.965f, 0.845f));
		MakeSlant("HdrBg", th, Vector2.zero, Vector2.one, new Color(0.26f, 0.10f, 0.38f, 0.95f), 18f, 0.82f);
		MakeLabel("H_Pos", th, new Vector2(0.03f, 0f), new Vector2(0.12f, 1f), 17, GoldColor, TextAnchor.MiddleCenter).text = "POS";
		MakeLabel("H_Score", th, new Vector2(0.14f, 0f), new Vector2(0.39f, 1f), 17, GoldColor, TextAnchor.MiddleLeft).text = "SCORE";
		MakeLabel("H_Grade", th, new Vector2(0.41f, 0f), new Vector2(0.51f, 1f), 17, GoldColor, TextAnchor.MiddleCenter).text = "RANK";
		MakeLabel("H_Time", th, new Vector2(0.53f, 0f), new Vector2(0.73f, 1f), 17, GoldColor, TextAnchor.MiddleCenter).text = "TIME";
		MakeLabel("H_Date", th, new Vector2(0.74f, 0f), new Vector2(0.97f, 1f), 17, GoldColor, TextAnchor.MiddleRight).text = "DATE";

		m_rowsRoot = MakeRect("Rows", m_windowRoot, new Vector2(0.035f, 0.115f), new Vector2(0.965f, 0.768f));

		// Footer strip matching SettingsPanelUI & AchievementsPanelUI.
		m_footerGroup = MakeRect("FooterGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("FooterStrip", m_footerGroup, new Vector2(0f, 0.018f), new Vector2(0.76f, 0.082f), new Color(0.18f, 0.06f, 0.25f, 0.92f), 28f, 1f);
		var hints = MakeLabel("Hints", m_footerGroup, new Vector2(0.04f, 0.018f), new Vector2(0.74f, 0.082f), 18, new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f), TextAnchor.MiddleLeft);
		hints.text = "W / S  SELECT      A / D  MAP      ESC  BACK";
		hints.horizontalOverflow = HorizontalWrapMode.Overflow;

		m_backRect = MakeRect("BackBtn", m_footerGroup, new Vector2(0.79f, 0.018f), new Vector2(0.96f, 0.082f));
		m_backOutline = MakeSlant("Outline", m_backRect, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 22f, 1f);
		m_backOutline.rectTransform.offsetMin = new Vector2(-3f, -3f);
		m_backOutline.rectTransform.offsetMax = new Vector2(3f, 3f);
		m_backBg = MakeSlant("Bg", m_backRect, Vector2.zero, Vector2.one, ButtonColor, 20f, 0.8f);
		m_backFlash = MakeSlant("Flash", m_backRect, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), 20f, 1f);
		MakeLabel("Label", m_backRect, Vector2.zero, Vector2.one, 22, TextColor, TextAnchor.MiddleCenter).text = "BACK";

		// Right-side Personal Best / Selected Run card (exact same slot as SettingsPanelUI & AchievementsPanelUI!).
		m_infoRoot = MakeRect("BestRecordCard", transform, new Vector2(0.635f, 0.36f), new Vector2(0.94f, 0.77f));
		m_infoGroup = m_infoRoot.gameObject.AddComponent<CanvasGroup>();

		var iFrame = MakeSlant("Frame", m_infoRoot, Vector2.zero, Vector2.one, FrameColor, 34f, 1f);
		iFrame.rectTransform.offsetMin = new Vector2(-8f, -8f);
		iFrame.rectTransform.offsetMax = new Vector2(8f, 8f);
		MakeSlant("Body", m_infoRoot, Vector2.zero, Vector2.one, WindowColor, 34f, 1f);

		m_cardCaption = MakeLabel("Cap", m_infoRoot, new Vector2(0.10f, 0.82f), new Vector2(0.90f, 0.94f), 18, new Color(TextColor.r, TextColor.g, TextColor.b, 0.74f), TextAnchor.MiddleCenter);
		m_cardCaption.text = "PERSONAL BEST";

		m_bestRankText = MakeLabel("BestRank", m_infoRoot, new Vector2(0.10f, 0.49f), new Vector2(0.90f, 0.82f), 92, GoldColor, TextAnchor.MiddleCenter);
		var rs = m_bestRankText.gameObject.AddComponent<Shadow>();
		rs.effectColor = new Color(0.08f, 0.02f, 0.12f, 0.9f);
		rs.effectDistance = new Vector2(4f, -4f);

		m_bestScoreText = MakeLabel("BestScore", m_infoRoot, new Vector2(0.08f, 0.31f), new Vector2(0.92f, 0.46f), 40, GoldColor, TextAnchor.MiddleCenter);
		m_bestTimeText = MakeLabel("BestTime", m_infoRoot, new Vector2(0.10f, 0.20f), new Vector2(0.90f, 0.31f), 25, Color.white, TextAnchor.MiddleCenter);
		m_detailMetaText = MakeLabel("Meta", m_infoRoot, new Vector2(0.10f, 0.11f), new Vector2(0.90f, 0.20f), 17, new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f), TextAnchor.MiddleCenter);
		m_totalRunsText = MakeLabel("TotalRuns", m_infoRoot, new Vector2(0.10f, 0.03f), new Vector2(0.90f, 0.11f), 18, FrameColor, TextAnchor.MiddleCenter);
	}

	private static string PrettyMapName(string id)
	{
		if (string.IsNullOrEmpty(id)) return "STAGE";
		if (id.Equals("map01", StringComparison.OrdinalIgnoreCase)) return "STAGE 1";
		return id.Replace('_', ' ').ToUpperInvariant();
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
		t.horizontalOverflow = HorizontalWrapMode.Overflow;
		t.verticalOverflow = VerticalWrapMode.Overflow;
		t.raycastTarget = false;
		return t;
	}
}
