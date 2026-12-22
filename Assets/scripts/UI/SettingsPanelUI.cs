using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause-Menu-styled Settings screen built inside MainMenu's settingsPage.
/// Matches PauseMenu visuals (slanted plum panels, dancing magenta border, gold accents,
/// spring-animated rows, draggable sliders, side info card, keyboard + mouse control).
/// Writes directly through GameSettings so preferences persist across scenes and restarts.
/// </summary>
public class SettingsPanelUI : MonoBehaviour
{
	private const float RowSkew = 22f;
	private const float SpringStiffness = 260f;
	private const float SpringDamping = 12f;

	private static readonly Color WindowColor = new Color(0.10f, 0.04f, 0.15f, 0.98f);
	private static readonly Color FrameColor = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color TextColor = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color GoldColor = new Color(1f, 0.85f, 0.35f, 1f);
	private static readonly Color ButtonColor = new Color(0.26f, 0.10f, 0.35f, 1f);
	private static readonly Color SelectedColor = new Color(0.80f, 0.22f, 0.65f, 1f);
	private static readonly Color TrackColor = new Color(0.07f, 0.02f, 0.11f, 0.95f);

	private enum Kind { Button, Toggle, Slider, Cycle }

	private sealed class Item
	{
		public Kind kind;
		public string label;
		public string tip;
		public Action action;
		public Func<string> valueText;
		public Action<int> step;
		public Func<float> getSlider;
		public Action<float> setSlider;

		public RectTransform rect;
		public CanvasGroup group;
		public SlantGraphic body, outline, flashGraphic, marker, trackBg, fill;
		public Text labelText, valueLabel;

		public Color currentColor = ButtonColor;
		public float scale = 1f;
		public float scaleVelocity;
		public float appearStart;
		public float flash;
		public float baseY;
	}

	private Action m_onBack;
	private Font m_font;
	private bool m_built;
	private float m_clock;
	private int m_selected;
	private Item m_dragging;
	private Vector2 m_lastMouse;
	private float m_infoPunch;
	private readonly List<Item> m_items = new List<Item>();

	private RectTransform m_windowRoot;
	private CanvasGroup m_windowGroup;
	private RectTransform m_headerGroup;
	private RectTransform m_footerGroup;
	private RectTransform m_content;
	private RectTransform m_infoRoot;
	private CanvasGroup m_infoGroup;
	private Text m_tipTitle;
	private Text m_tipBody;
	private Text m_statusText;

	public void Initialize(Action onBack)
	{
		m_onBack = onBack;
		if (!m_built) BuildUI();
	}

	private void OnEnable()
	{
		if (!m_built) BuildUI();
		HideLegacyChildren();
		m_clock = 0f;
		m_selected = 0;
		m_dragging = null;
		m_infoPunch = 0f;
		m_lastMouse = Input.mousePosition;
		for (int i = 0; i < m_items.Count; i++)
		{
			m_items[i].appearStart = 0.06f + i * 0.045f;
			m_items[i].scale = 1f;
			m_items[i].scaleVelocity = 0f;
			m_items[i].flash = 0f;
		}
		UpdateInfoCard();
		ZigzagBorder.RegisterInteractiveTest(IsPointerOverControl);
	}

	private void OnDisable()
	{
		ZigzagBorder.UnregisterInteractiveTest(IsPointerOverControl);
	}

	private bool IsPointerOverControl(Vector2 screenPos)
	{
		if (!isActiveAndEnabled || !m_built) return false;
		for (int i = 0; i < m_items.Count; i++)
			if (m_items[i].rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_items[i].rect, screenPos, null)) return true;
		return false;
	}

	private void Update()
	{
		if (!m_built) return;
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_clock += dt;

		HandleInput();
		Animate(dt);
	}

	private void HandleInput()
	{
		if (m_items.Count == 0) return;

		if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Select(m_selected - 1);
		if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Select(m_selected + 1);
		if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Adjust(m_items[m_selected], -1);
		if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Adjust(m_items[m_selected], 1);

		if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
			Activate(m_items[m_selected]);

		Vector2 mouse = Input.mousePosition;
		bool moved = (mouse - m_lastMouse).sqrMagnitude > 0.25f;
		m_lastMouse = mouse;

		if (m_dragging != null)
		{
			if (Input.GetMouseButton(0)) DragSlider(m_dragging, mouse);
			else m_dragging = null;
			return;
		}

		int hovered = -1;
		for (int i = 0; i < m_items.Count; i++)
		{
			if (m_items[i].rect == null) continue;
			if (!RectTransformUtility.RectangleContainsScreenPoint(m_items[i].rect, mouse, null)) continue;
			hovered = i;
			break;
		}

		if (moved && hovered >= 0) Select(hovered);
		if (!Input.GetMouseButtonDown(0) || hovered < 0) return;

		Select(hovered);
		var item = m_items[hovered];
		if (item.kind == Kind.Slider)
		{
			m_dragging = item;
			DragSlider(item, mouse);
			return;
		}
		Activate(item);
	}

	private void DragSlider(Item item, Vector2 mouse)
	{
		if (item.trackBg == null) return;
		Vector2 local;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(item.trackBg.rectTransform, mouse, null, out local)) return;
		float value = Mathf.InverseLerp(item.trackBg.rectTransform.rect.xMin, item.trackBg.rectTransform.rect.xMax, local.x);
		item.setSlider(Mathf.Round(Mathf.Clamp01(value) * 100f) / 100f);
		item.flash = Mathf.Max(item.flash, 0.25f);
	}

	private void Select(int index)
	{
		if (m_items.Count == 0) return;
		index = (index + m_items.Count) % m_items.Count;
		if (index == m_selected) return;
		m_selected = index;
		Sfx.Play("ui_move", 0.5f);
		m_items[index].scaleVelocity += 3.5f;
		m_infoPunch = 1f;
		UpdateInfoCard();
	}

	private void Adjust(Item item, int direction)
	{
		if (item == null) return;
		if (item.kind == Kind.Slider)
		{
			item.setSlider(Mathf.Clamp01(item.getSlider() + direction * 0.05f));
			item.flash = Mathf.Max(item.flash, 0.3f);
		}
		else if (item.kind == Kind.Toggle || item.kind == Kind.Cycle)
		{
			Sfx.Play("ui_toggle", 0.6f);
			item.step(direction);
			item.flash = 1f;
		}
	}

	private void Activate(Item item)
	{
		if (item == null) return;
		if (item.kind == Kind.Toggle || item.kind == Kind.Cycle)
		{
			Adjust(item, 1);
			return;
		}
		Sfx.Play("ui_confirm", 0.6f);
		if (item.kind == Kind.Slider) return;
		item.scaleVelocity += 5f;
		item.flash = 1f;
		item.action?.Invoke();
	}

	private void UpdateInfoCard()
	{
		if (m_selected < 0 || m_selected >= m_items.Count) return;
		Item item = m_items[m_selected];
		if (m_tipTitle != null) m_tipTitle.text = item.label;
		if (m_tipBody != null) m_tipBody.text = item.tip;
		if (m_statusText != null) m_statusText.text = "CHANGES APPLY INSTANTLY";
	}

	private void Animate(float dt)
	{
		float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);

		// Unified fluid window entrance (matches Achievements & Leaderboard).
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

		float infoEase = UITween.EaseOutBack(Mathf.Clamp01((m_clock - 0.08f) / 0.40f), 1.25f);
		m_infoPunch = Mathf.MoveTowards(m_infoPunch, 0f, dt * 4f);
		if (m_infoRoot != null)
		{
			m_infoRoot.anchoredPosition = new Vector2(Mathf.LerpUnclamped(260f, 0f, infoEase), 0f);
			m_infoRoot.localScale = Vector3.one * (Mathf.LerpUnclamped(0.90f, 1f, infoEase) + Mathf.Sin(m_infoPunch * Mathf.PI) * 0.03f);
		}
		if (m_infoGroup != null) m_infoGroup.alpha = Mathf.Clamp01((m_clock - 0.06f) / 0.18f);

		for (int i = 0; i < m_items.Count; i++)
		{
			var item = m_items[i];
			bool selected = i == m_selected;

			float appear = Mathf.Clamp01((m_clock - item.appearStart) / 0.34f);
			float slide = Mathf.LerpUnclamped(-320f, 0f, UITween.EaseOutBack(appear, 1.3f));
			item.group.alpha = Mathf.Clamp01(appear * 2.5f);
			item.rect.anchoredPosition = new Vector2(slide, item.baseY);

			float target = selected ? 1.04f : 1f;
			item.scaleVelocity += (target - item.scale) * SpringStiffness * dt;
			item.scaleVelocity -= item.scaleVelocity * Mathf.Min(1f, SpringDamping * dt);
			item.scale += item.scaleVelocity * dt;
			item.rect.localScale = Vector3.one * item.scale;
			item.rect.localRotation = Quaternion.Euler(0f, 0f, selected ? Mathf.Sin(Time.unscaledTime * 3f) * 0.4f : 0f);

			Color wanted = selected ? SelectedColor : ButtonColor;
			item.currentColor = Color.Lerp(item.currentColor, wanted, 1f - Mathf.Exp(-14f * dt));
			item.body.color = item.currentColor;

			item.outline.color = new Color(TextColor.r, TextColor.g, TextColor.b, selected ? 0.45f + 0.3f * pulse : 0f);
			item.marker.color = new Color(GoldColor.r, GoldColor.g, GoldColor.b, selected ? 1f : 0f);

			item.flash = Mathf.MoveTowards(item.flash, 0f, dt * 3.2f);
			item.flashGraphic.color = new Color(1f, 1f, 1f, item.flash * 0.8f);

			Color ink = selected ? Color.white : TextColor;
			item.labelText.color = ink;

			if (item.valueText != null && item.valueLabel != null)
			{
				string val = item.valueText();
				if (item.valueLabel.text != val) item.valueLabel.text = val;
				bool off = item.kind == Kind.Toggle && val == "OFF";
				item.valueLabel.color = off ? new Color(ink.r, ink.g, ink.b, 0.5f) : GoldColor;
			}

			if (item.fill != null)
			{
				item.fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(item.getSlider()), 1f);
				item.fill.rectTransform.offsetMax = Vector2.zero;
			}
		}
	}

	private void HideLegacyChildren()
	{
		for (int i = 0; i < transform.childCount; i++)
		{
			var ch = transform.GetChild(i);
			if (ch.name != "ZigzagBackground" && ch.name != "SettingsWindowRoot" && ch.name != "SettingsInfoCard")
				ch.gameObject.SetActive(false);
		}
	}

	private void BuildUI()
	{
		m_built = true;
		m_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		HideLegacyChildren();

		// Left main window (exact same silhouette & proportions as Achievements & Leaderboard).
		m_windowRoot = MakeRect("SettingsWindowRoot", transform, new Vector2(0.06f, 0.125f), new Vector2(0.60f, 0.805f));
		m_windowGroup = m_windowRoot.gameObject.AddComponent<CanvasGroup>();

		var frame = MakeSlant("Frame", m_windowRoot, Vector2.zero, Vector2.one, FrameColor, 0f, 1f);
		frame.rectTransform.offsetMin = new Vector2(-12f, -12f);
		frame.rectTransform.offsetMax = new Vector2(12f, 12f);
		var dance = frame.gameObject.AddComponent<DancingBorder>();
		dance.bobHeight = 4f;

		MakeSlant("Window", m_windowRoot, Vector2.zero, Vector2.one, WindowColor, 0f, 1f);
		MakeSlant("AccentBand", m_windowRoot, new Vector2(0.72f, 0f), new Vector2(0.84f, 1f), new Color(0.30f, 0.10f, 0.40f, 0.35f), 140f, 1f);
		MakeSlant("AccentLine", m_windowRoot, new Vector2(0.86f, 0f), new Vector2(0.875f, 1f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.25f), 140f, 1f);

		// Header strip inside window (exact match with Achievements & Leaderboard).
		m_headerGroup = MakeRect("HeaderGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("HeaderStrip", m_headerGroup, new Vector2(0f, 0.875f), new Vector2(0.50f, 0.985f), FrameColor, 38f, 0.8f);
		var hdr = MakeLabel("HeaderText", m_headerGroup, new Vector2(0.045f, 0.875f), new Vector2(0.49f, 0.985f), 34, Color.white, TextAnchor.MiddleLeft);
		hdr.text = "PREFERENCES";
		var hdrShadow = hdr.gameObject.AddComponent<Shadow>();
		hdrShadow.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		hdrShadow.effectDistance = new Vector2(3f, -3f);

		m_content = MakeRect("Content", m_windowRoot, new Vector2(0.055f, 0.105f), new Vector2(0.945f, 0.845f));

		var defs = new List<Item>
		{
			new Item
			{
				kind = Kind.Slider,
				label = "MASTER VOLUME",
				tip = "Adjust overall game volume. Saved automatically for future sessions.",
				getSlider = () => GameSettings.GetEffectiveVolume(),
				setSlider = GameSettings.SetVolume,
				valueText = () => Mathf.RoundToInt(GameSettings.GetEffectiveVolume() * 100f) + "%"
			},
			new Item
			{
				kind = Kind.Toggle,
				label = "MUTE",
				tip = "Quickly silence or restore all game audio without losing your volume level.",
				valueText = () => GameSettings.Muted ? "ON" : "OFF",
				step = _ => GameSettings.SetMuted(!GameSettings.Muted)
			},
			new Item
			{
				kind = Kind.Toggle,
				label = "SLOW-MO CASTING",
				tip = "Slow down time while drawing rune spells so gestures feel calm and precise.",
				valueText = () => GameSettings.SlowMoEnabled ? "ON" : "OFF",
				step = _ => GameSettings.SlowMoEnabled = !GameSettings.SlowMoEnabled
			},
			new Item
			{
				kind = Kind.Slider,
				label = "SLOW-MO POWER",
				tip = "Controls how strongly time slows during spell drawing (lower = slower).",
				getSlider = () => GameSettings.SlowMoPower,
				setSlider = v => GameSettings.SlowMoPower = v,
				valueText = () => Mathf.RoundToInt(GameSettings.SlowMoPower * 100f) + "%"
			},
			new Item
			{
				kind = Kind.Toggle,
				label = "FULLSCREEN",
				tip = "Switch between borderless fullscreen and windowed display mode.",
				valueText = () => Screen.fullScreen ? "ON" : "OFF",
				step = _ => Screen.fullScreen = !Screen.fullScreen
			},
			new Item
			{
				kind = Kind.Toggle,
				label = "VSYNC",
				tip = "Sync frames with your monitor refresh rate to prevent screen tearing.",
				valueText = () => QualitySettings.vSyncCount > 0 ? "ON" : "OFF",
				step = _ => QualitySettings.vSyncCount = QualitySettings.vSyncCount > 0 ? 0 : 1
			},
			new Item
			{
				kind = Kind.Cycle,
				label = "QUALITY",
				tip = "Cycle Unity graphics quality presets using Left/Right or clicking the row.",
				valueText = GameSettings.QualityName,
				step = GameSettings.CycleQuality
			},
			new Item
			{
				kind = Kind.Button,
				label = "BACK",
				tip = "Return to the Main Menu. All changes are already saved.",
				action = () => m_onBack?.Invoke()
			}
		};

		float rowH = 54f;
		float gap = 9f;
		for (int i = 0; i < defs.Count; i++)
		{
			BuildItem(defs[i], i, rowH, gap);
			m_items.Add(defs[i]);
		}

		// Footer hint bar.
		m_footerGroup = MakeRect("FooterGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("FooterStrip", m_footerGroup, new Vector2(0f, 0.018f), new Vector2(0.92f, 0.082f), new Color(0.18f, 0.06f, 0.25f, 0.92f), 28f, 1f);
		var hints = MakeLabel("Hints", m_footerGroup, new Vector2(0.04f, 0.018f), new Vector2(0.90f, 0.082f), 19, new Color(TextColor.r, TextColor.g, TextColor.b, 0.78f), TextAnchor.MiddleLeft);
		hints.text = "W / S  SELECT      A / D  ADJUST      CLICK / DRAG      ESC  BACK";
		hints.horizontalOverflow = HorizontalWrapMode.Overflow;

		// Right-side PauseMenu-style info card (exact same slot as Achievements & Leaderboard).
		m_infoRoot = MakeRect("SettingsInfoCard", transform, new Vector2(0.635f, 0.36f), new Vector2(0.94f, 0.77f));
		m_infoGroup = m_infoRoot.gameObject.AddComponent<CanvasGroup>();
		var iFrame = MakeSlant("Frame", m_infoRoot, Vector2.zero, Vector2.one, FrameColor, 34f, 1f);
		iFrame.rectTransform.offsetMin = new Vector2(-8f, -8f);
		iFrame.rectTransform.offsetMax = new Vector2(8f, 8f);
		MakeSlant("Body", m_infoRoot, Vector2.zero, Vector2.one, WindowColor, 34f, 1f);

		var cap = MakeLabel("Caption", m_infoRoot, new Vector2(0.10f, 0.74f), new Vector2(0.90f, 0.90f), 20, new Color(TextColor.r, TextColor.g, TextColor.b, 0.72f), TextAnchor.MiddleLeft);
		cap.text = "SELECTED OPTION";

		m_tipTitle = MakeLabel("TipTitle", m_infoRoot, new Vector2(0.10f, 0.54f), new Vector2(0.90f, 0.74f), 38, Color.white, TextAnchor.MiddleLeft);
		var ts = m_tipTitle.gameObject.AddComponent<Shadow>();
		ts.effectColor = new Color(0.10f, 0.04f, 0.15f, 0.9f);
		ts.effectDistance = new Vector2(3f, -3f);

		m_tipBody = MakeLabel("TipBody", m_infoRoot, new Vector2(0.10f, 0.24f), new Vector2(0.90f, 0.54f), 22, new Color(TextColor.r, TextColor.g, TextColor.b, 0.88f), TextAnchor.UpperLeft);
		m_tipBody.fontStyle = FontStyle.Normal;

		m_statusText = MakeLabel("Status", m_infoRoot, new Vector2(0.10f, 0.07f), new Vector2(0.90f, 0.22f), 22, GoldColor, TextAnchor.MiddleLeft);
		m_statusText.text = "CHANGES APPLY INSTANTLY";
	}

	private void BuildItem(Item item, int index, float rowHeight, float gap)
	{
		var rect = MakeRect("Item_" + item.label, m_content, new Vector2(0f, 1f), new Vector2(1f, 1f));
		rect.pivot = new Vector2(0.5f, 1f);
		rect.sizeDelta = new Vector2(0f, rowHeight);
		item.baseY = -index * (rowHeight + gap);
		rect.anchoredPosition = new Vector2(-320f, item.baseY);
		item.rect = rect;
		item.group = rect.gameObject.AddComponent<CanvasGroup>();
		item.group.alpha = 0f;

		var shadow = MakeSlant("Shadow", rect, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.48f), RowSkew, 1f);
		shadow.rectTransform.offsetMin = new Vector2(5f, -6f);
		shadow.rectTransform.offsetMax = new Vector2(5f, -6f);

		item.outline = MakeSlant("Outline", rect, Vector2.zero, Vector2.one, new Color(TextColor.r, TextColor.g, TextColor.b, 0f), RowSkew + 6f, 1f);
		item.outline.rectTransform.offsetMin = new Vector2(-3f, -3f);
		item.outline.rectTransform.offsetMax = new Vector2(3f, 3f);

		item.currentColor = ButtonColor;
		item.body = MakeSlant("Body", rect, Vector2.zero, Vector2.one, item.currentColor, RowSkew, 0.78f);
		item.flashGraphic = MakeSlant("Flash", rect, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), RowSkew, 1f);

		item.marker = MakeSlant("Marker", rect, new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0f), 6f, 1f);
		item.marker.rectTransform.offsetMin = new Vector2(-2f, 0f);
		item.marker.rectTransform.offsetMax = new Vector2(10f, 0f);

		bool slider = item.kind == Kind.Slider;
		float labelMax = slider ? 0.46f : 0.62f;
		item.labelText = MakeLabel("Label", rect, new Vector2(0.05f, 0f), new Vector2(labelMax, 1f), 25, TextColor, TextAnchor.MiddleLeft);
		item.labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
		item.labelText.text = item.label;

		if (item.valueText != null)
		{
			float valueMin = slider ? 0.80f : 0.62f;
			item.valueLabel = MakeLabel("Value", rect, new Vector2(valueMin, 0f), new Vector2(0.95f, 1f), 25, GoldColor, TextAnchor.MiddleRight);
			item.valueLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
		}

		if (slider)
		{
			item.trackBg = MakeSlant("Track", rect, new Vector2(0.47f, 0.31f), new Vector2(0.78f, 0.69f), TrackColor, 10f, 1f);
			item.fill = MakeSlant("Fill", item.trackBg.rectTransform, Vector2.zero, new Vector2(Mathf.Clamp01(item.getSlider()), 1f), GoldColor, 10f, 0.8f);
		}
	}

	private static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
	{
		var go = new GameObject(name, typeof(RectTransform));
		go.transform.SetParent(parent, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = anchorMin;
		rect.anchorMax = anchorMax;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
		return rect;
	}

	private static SlantGraphic MakeSlant(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color, float skew, float bottomShade)
	{
		var rect = MakeRect(name, parent, anchorMin, anchorMax);
		rect.gameObject.AddComponent<CanvasRenderer>();
		var graphic = rect.gameObject.AddComponent<SlantGraphic>();
		graphic.color = color;
		graphic.skew = skew;
		graphic.bottomShade = bottomShade;
		graphic.raycastTarget = false;
		return graphic;
	}

	private Text MakeLabel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, int size, Color color, TextAnchor alignment)
	{
		var rect = MakeRect(name, parent, anchorMin, anchorMax);
		var text = rect.gameObject.AddComponent<Text>();
		text.font = m_font;
		text.fontStyle = FontStyle.Bold;
		text.fontSize = size;
		text.color = color;
		text.alignment = alignment;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		text.raycastTarget = false;
		return text;
	}
}
