using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc pause menu. The whole window is built at runtime in the same look as the Skill Tree
/// (slanted panels, magenta frame, spring-animated rows), so there is nothing to lay out in the scene.
/// Pages: main (resume / settings / restart / main menu / exit) and settings (audio, slow-mo, graphics).
/// </summary>
public class PauseMenu : MonoBehaviour
{
	[Header("Pause")]
	[SerializeField] private bool stopTime = true;
	[Tooltip("Optional: disabled while paused so a gesture that is mid-draw cannot finish behind the menu.")]
	[SerializeField] private SpellCastController spellCast;

	[Header("Scenes")]
	[SerializeField] private string mainMenuScene = "MainMenu";

	[Header("Canvas")]
	[SerializeField] private int canvasSortingOrder = 700; //Above the Skill Tree (600)

	public bool IsPaused => m_paused;

	private const float closeDuration = 0.26f;
	private const float inputUnlockTime = 0.3f;
	private const float rowSkew = 22f;
	private const float springStiffness = 260f;
	private const float springDamping = 12f;
	private const float confirmTimeout = 3f;
	private const int moteCount = 16;

	private static readonly Color dimColor = new Color(0.03f, 0.01f, 0.06f, 0.8f);
	private static readonly Color windowColor = new Color(0.1f, 0.04f, 0.15f, 0.99f);
	private static readonly Color frameColor = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color textColor = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color goldColor = new Color(1f, 0.85f, 0.35f, 1f);
	private static readonly Color buttonColor = new Color(0.26f, 0.1f, 0.35f, 1f);
	private static readonly Color selectedColor = new Color(0.8f, 0.22f, 0.65f, 1f);
	private static readonly Color dangerColor = new Color(0.34f, 0.09f, 0.2f, 1f);
	private static readonly Color dangerSelectedColor = new Color(0.85f, 0.2f, 0.35f, 1f);
	private static readonly Color armedColor = new Color(0.95f, 0.15f, 0.25f, 1f);
	private static readonly Color trackColor = new Color(0.07f, 0.02f, 0.11f, 0.95f);

	private enum Kind { Button, Toggle, Slider, Cycle }
	private enum Page { Main, Settings }

	private sealed class Item
	{
		public Kind kind;
		public string label;
		public bool danger;
		public bool confirm;
		public Action action;
		public Func<string> valueText;
		public Action<int> step;
		public Func<float> getSlider;
		public Action<float> setSlider;

		public RectTransform rect;
		public CanvasGroup group;
		public SlantGraphic body, outline, flashGraphic, marker, trackBg, fill;
		public Text labelText, valueLabel;

		public Color currentColor = buttonColor;
		public float scale = 1f;
		public float scaleVelocity;
		public float appearStart;
		public float flash;
		public float baseY;
	}

	private sealed class Mote
	{
		public RectTransform rect;
		public SlantGraphic graphic;
		public float x, y, speed, sway, phase, alpha;
	}

	private readonly List<Item> m_items = new List<Item>();
	private readonly List<Mote> m_motes = new List<Mote>();
	private readonly RectTransform[] m_slashBars = new RectTransform[3];

	private Font m_font;
	private GameObject m_root;
	private GameObject m_panel;
	private RectTransform m_canvasRect;
	private SlantGraphic m_dim;
	private RectTransform m_windowRoot;
	private CanvasGroup m_windowGroup;
	private RectTransform m_content;
	private RectTransform m_titleGroup;
	private RectTransform m_footerGroup;
	private RectTransform m_infoRoot;
	private CanvasGroup m_infoGroup;
	private Text m_title;
	private Text m_subtitle;
	private Text m_stageText;
	private Text m_pointsText;

	private Page m_page = Page.Main;
	private bool m_paused;
	private bool m_open; //The window is on screen (also while it plays its close animation)
	private bool m_closing;
	private float m_clock;
	private float m_closeClock;
	private int m_selected;
	private Item m_armed;
	private float m_armedAt;
	private Item m_dragging;
	private Vector2 m_lastMouse;

	private float m_savedTimeScale = 1f;
	private float m_savedFixedDelta = 0.02f;
	private bool m_prevBlocked;

	private float m_volumeBeforeMute = 1f;
	private float m_slowMoStrength = 0.15f;

	private void Awake()
	{
		m_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		if (spellCast != null && spellCast.slowMoTimeScale < 0.999f) m_slowMoStrength = spellCast.slowMoTimeScale;
		BuildUI();
		m_panel.SetActive(false);
	}

	private void OnDisable()
	{
		if (m_paused) RestoreGame();
		if (m_open) FinishClose();
	}

	private void OnDestroy()
	{
		if (m_root != null) Destroy(m_root);
	}

	private void Update()
	{
		if (!m_open)
		{
			if (MenuInput.Escape() && CanPause()) Pause();
			return;
		}

		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_clock += dt;

		if (m_closing)
		{
			m_closeClock += dt;
			if (m_closeClock >= closeDuration) FinishClose();
		}
		else
		{
			HandleInput();
		}

		if (m_open) Animate(dt);
	}

	// ------------------------------------------------------------------ public API

	/// <summary>Esc: opens the menu, backs out of the settings page, or resumes.</summary>
	public void Toggle()
	{
		if (!m_paused) Pause();
		else if (m_page == Page.Settings) ShowPage(Page.Main);
		else Resume();
	}

	public void Pause()
	{
		Sfx.Play("ui_pause", 0.7f);
		if (m_paused) return;
		m_paused = true;

		// Cancel a cast before freezing time: SpellCastController restores the time scale in OnDisable.
		if (spellCast != null) spellCast.enabled = false;

		if (stopTime)
		{
			m_savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
			m_savedFixedDelta = Time.fixedDeltaTime;
			Time.timeScale = 0f;
		}

		//Clicks on the menu must not reach the gameplay input (attack / draw).
		m_prevBlocked = InputSystem.Blocked;
		InputSystem.Blocked = true;

		OpenUI();
	}

	public void Resume()
	{
		Sfx.Play("ui_back", 0.6f);
		if (!m_paused) return;
		RestoreGame();
		if (m_open && !m_closing)
		{
			m_closing = true;
			m_closeClock = 0f;
		}
	}

	public void OpenSettings()
	{
		if (m_paused) ShowPage(Page.Settings);
	}

	public void ShowMain()
	{
		if (m_paused) ShowPage(Page.Main);
	}

	public void QuitGame()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#else
		Application.Quit();
#endif
	}

	// ------------------------------------------------------------------ pause state

	private static bool CanPause()
	{
		return Time.timeScale > 0.01f && !ZigzagSwipe.IsRunning;
	}

	private void RestoreGame()
	{
		m_paused = false;

		if (stopTime)
		{
			Time.timeScale = m_savedTimeScale;
			Time.fixedDeltaTime = m_savedFixedDelta;
		}

		if (spellCast != null) spellCast.enabled = true;
		InputSystem.Blocked = m_prevBlocked;
	}

	private void OpenUI()
	{
		m_open = true;
		m_closing = false;
		m_clock = 0f;
		m_closeClock = 0f;
		m_dragging = null;
		m_lastMouse = Input.mousePosition;
		m_panel.SetActive(true);
		m_panel.transform.SetAsLastSibling();

		string stage = SceneManager.GetActiveScene().name.Replace('_', ' ').ToUpperInvariant();
		m_stageText.text = stage;
		ShowPage(Page.Main);
		for (int i = 0; i < m_slashBars.Length; i++) m_slashBars[i].gameObject.SetActive(true);
	}

	private void FinishClose()
	{
		m_open = false;
		m_closing = false;
		m_dragging = null;
		if (m_panel != null) m_panel.SetActive(false);
	}

	// ------------------------------------------------------------------ pages

	private void ShowPage(Page page)
	{
		m_page = page;
		m_armed = null;
		m_dragging = null;

		foreach (var item in m_items)
			if (item.rect != null) Destroy(item.rect.gameObject);
		m_items.Clear();

		List<Item> defs = page == Page.Main ? MainItems() : SettingsItems();
		bool main = page == Page.Main;
		float rowHeight = main ? 92f : 66f;
		float gap = main ? 18f : 10f;
		int fontSize = main ? 38 : 30;

		for (int i = 0; i < defs.Count; i++)
		{
			BuildItem(defs[i], i, rowHeight, gap, fontSize);
			defs[i].appearStart = m_clock + 0.12f + i * 0.055f;
			m_items.Add(defs[i]);
		}

		m_selected = 0;
		m_title.text = main ? "PAUSED" : "SETTINGS";
		m_subtitle.text = main ? "TAKE A BREATH" : "CHANGES APPLY INSTANTLY";
		StartCoroutine(UITween.Punch(m_title.transform, 0.18f, 0.35f));
	}

	private List<Item> MainItems()
	{
		var list = new List<Item>();
		list.Add(Button("RESUME", Resume, false, false));
		list.Add(Button("SETTINGS", () => ShowPage(Page.Settings), false, false));
		list.Add(Button("RESTART STAGE", RestartStage, false, true));
		list.Add(Button("MAIN MENU", GoToMainMenu, false, true));
		list.Add(Button("EXIT GAME", QuitGame, true, true));
		return list;
	}

	private List<Item> SettingsItems()
	{
		var list = new List<Item>();

		list.Add(Slider("MASTER VOLUME", () => AudioListener.volume, SetVolume));
		list.Add(Toggle("MUTE", () => AudioListener.volume <= 0.0001f, SetMuted));

		if (spellCast != null)
		{
			list.Add(Toggle("SLOW-MO CASTING", () => spellCast.slowMoTimeScale < 0.999f, SetSlowMo));
			list.Add(Slider("SLOW-MO POWER", () => m_slowMoStrength, SetSlowMoStrength));
		}

		list.Add(Toggle("FULLSCREEN", () => Screen.fullScreen, on => Screen.fullScreen = on));
		list.Add(Toggle("VSYNC", () => QualitySettings.vSyncCount > 0, on => QualitySettings.vSyncCount = on ? 1 : 0));
		list.Add(Cycle("QUALITY", QualityName, CycleQuality));
		list.Add(Button("BACK", () => ShowPage(Page.Main), false, false));
		return list;
	}

	private static Item Button(string label, Action action, bool danger, bool confirm)
	{
		return new Item { kind = Kind.Button, label = label, action = action, danger = danger, confirm = confirm };
	}

	private static Item Toggle(string label, Func<bool> get, Action<bool> set)
	{
		return new Item
		{
			kind = Kind.Toggle,
			label = label,
			valueText = () => get() ? "ON" : "OFF",
			step = dir => set(!get())
		};
	}

	private static Item Slider(string label, Func<float> get, Action<float> set)
	{
		return new Item
		{
			kind = Kind.Slider,
			label = label,
			getSlider = get,
			setSlider = set,
			valueText = () => Mathf.RoundToInt(get() * 100f) + "%"
		};
	}

	private static Item Cycle(string label, Func<string> value, Action<int> step)
	{
		return new Item { kind = Kind.Cycle, label = label, valueText = value, step = step };
	}

	// ------------------------------------------------------------------ settings logic

	private void SetVolume(float value)
	{
		value = Mathf.Clamp01(value);
		if (value > 0.0001f) m_volumeBeforeMute = value;
		AudioListener.volume = value;
	}

	private void SetMuted(bool muted)
	{
		if (muted)
		{
			if (AudioListener.volume > 0.0001f) m_volumeBeforeMute = AudioListener.volume;
			AudioListener.volume = 0f;
		}
		else
		{
			AudioListener.volume = Mathf.Max(0.05f, m_volumeBeforeMute);
		}
	}

	private void SetSlowMo(bool enabled)
	{
		if (spellCast == null) return;
		spellCast.slowMoTimeScale = enabled ? Mathf.Clamp(m_slowMoStrength, 0.05f, 1f) : 1f;
	}

	private void SetSlowMoStrength(float value)
	{
		m_slowMoStrength = Mathf.Clamp(value, 0.05f, 1f);
		if (spellCast != null && spellCast.slowMoTimeScale < 0.999f) spellCast.slowMoTimeScale = m_slowMoStrength;
	}

	private static string QualityName()
	{
		string[] levels = QualitySettings.names;
		if (levels == null || levels.Length == 0) return "-";
		return levels[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, levels.Length - 1)].ToUpperInvariant();
	}

	private static void CycleQuality(int direction)
	{
		string[] levels = QualitySettings.names;
		if (levels == null || levels.Length == 0) return;

		int next = (QualitySettings.GetQualityLevel() + (direction >= 0 ? 1 : -1) + levels.Length) % levels.Length;
		QualitySettings.SetQualityLevel(next, true);
	}

	// ------------------------------------------------------------------ scene actions

	private void RestartStage()
	{
		LeaveScene(SceneManager.GetActiveScene().name);
	}

	private void GoToMainMenu()
	{
		LeaveScene(mainMenuScene);
	}

	private void LeaveScene(string sceneName)
	{
		if (string.IsNullOrEmpty(sceneName)) return;

		RestoreGame();
		FinishClose();
		ZigzagSwipe.LoadScene(sceneName);
	}

	// ------------------------------------------------------------------ input

	private void HandleInput()
	{
		if (MenuInput.Escape())
		{
			if (m_page == Page.Settings) ShowPage(Page.Main);
			else Resume();
			return;
		}

		if (m_clock < inputUnlockTime) return;

		if (m_armed != null && Time.unscaledTime - m_armedAt > confirmTimeout) m_armed = null;

		if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Select(m_selected - 1);
		if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Select(m_selected + 1);
		if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Adjust(m_items[m_selected], -1);
		if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Adjust(m_items[m_selected], 1);

		if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
			Activate(m_items[m_selected]);

		HandlePointer();
	}

	private void HandlePointer()
	{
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
			if (Mathf.Clamp01((m_clock - m_items[i].appearStart) / 0.4f) < 0.6f) continue;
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

		var track = item.trackBg.rectTransform;
		Vector2 local;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, mouse, null, out local)) return;

		float value = Mathf.InverseLerp(track.rect.xMin, track.rect.xMax, local.x);
		item.setSlider(Mathf.Round(Mathf.Clamp01(value) * 100f) / 100f);
		item.flash = Mathf.Max(item.flash, 0.25f);
	}

	private void Select(int index)
	{
		if (m_items.Count == 0) return;

		index = (index + m_items.Count) % m_items.Count;
		if (index == m_selected) return;

		m_selected = index;
		m_armed = null;
		m_items[index].scaleVelocity += 3.5f;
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
			item.step(direction);
			item.flash = 1f;
		}
	}

	private void Activate(Item item)
	{
		Sfx.Play("ui_confirm", 0.6f);
		if (item == null) return;

		switch (item.kind)
		{
			case Kind.Toggle:
			case Kind.Cycle:
				Adjust(item, 1);
				return;
			case Kind.Slider:
				return;
		}

		item.scaleVelocity += 5f;

		if (item.confirm && m_armed != item)
		{
			m_armed = item;
			m_armedAt = Time.unscaledTime;
			item.flash = 0.6f;
			return;
		}

		m_armed = null;
		item.flash = 1f;
		if (item.action != null) item.action();
	}

	// ------------------------------------------------------------------ animation

	private void Animate(float dt)
	{
		float enter = UITween.EaseOutBack(Mathf.Clamp01(m_clock / 0.5f), 1.5f);
		float scale = Mathf.LerpUnclamped(0.6f, 1f, enter);
		float rotation = Mathf.LerpUnclamped(7f, 0f, enter);
		float alpha = Mathf.Clamp01(m_clock / 0.12f);
		float dimAlpha = Mathf.Clamp01(m_clock / 0.15f);

		if (m_closing)
		{
			float k = Mathf.Clamp01(m_closeClock / closeDuration);
			float e = UITween.EaseInBack(k);
			scale *= Mathf.Lerp(1f, 0.6f, e);
			rotation += Mathf.Lerp(0f, -7f, e);
			alpha *= 1f - k;
			dimAlpha *= 1f - k;
		}

		m_windowRoot.localScale = Vector3.one * scale;
		m_windowRoot.localRotation = Quaternion.Euler(0f, 0f, rotation);
		m_windowGroup.alpha = alpha;
		m_dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, dimColor.a * dimAlpha);

		float title = UITween.EaseOutCubic((m_clock - 0.05f) / 0.3f);
		float footer = UITween.EaseOutCubic((m_clock - 0.45f) / 0.3f);
		float info = UITween.EaseOutCubic((m_clock - 0.15f) / 0.4f);
		m_titleGroup.anchoredPosition = new Vector2(Mathf.LerpUnclamped(-420f, 0f, title), 0f);
		m_footerGroup.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(-120f, 0f, footer));
		m_infoRoot.anchoredPosition = new Vector2(Mathf.LerpUnclamped(700f, 0f, info), 0f);
		m_infoGroup.alpha = alpha;

		if (SkillTreeManager.TreeUnlocked) m_pointsText.text = "SKILL POINTS  " + SkillTreeManager.Points;
		else m_pointsText.text = "FIND YOUR FIRST SKILL";

		AnimateItems(dt);
		AnimateSlashes();
		AnimateMotes(dt, dimAlpha);
	}

	private void AnimateItems(float dt)
	{
		float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);

		for (int i = 0; i < m_items.Count; i++)
		{
			var item = m_items[i];
			if (item.rect == null) continue;

			bool selected = i == m_selected;
			bool armed = item == m_armed;

			float appear = Mathf.Clamp01((m_clock - item.appearStart) / 0.4f);
			float slide = Mathf.LerpUnclamped(-620f, 0f, UITween.EaseOutBack(appear, 1.3f));
			item.group.alpha = Mathf.Clamp01(appear * 2.5f);
			item.rect.anchoredPosition = new Vector2(slide, item.baseY);

			//Spring toward the selected size, same feel as the Skill Tree nodes.
			float target = selected ? 1.045f : 1f;
			item.scaleVelocity += (target - item.scale) * springStiffness * dt;
			item.scaleVelocity -= item.scaleVelocity * Mathf.Min(1f, springDamping * dt);
			item.scale += item.scaleVelocity * dt;
			item.rect.localScale = Vector3.one * item.scale;
			item.rect.localRotation = Quaternion.Euler(0f, 0f, selected ? Mathf.Sin(Time.unscaledTime * 3f) * 0.5f : 0f);

			Color wanted = armed ? armedColor
				: selected ? (item.danger ? dangerSelectedColor : selectedColor)
				: (item.danger ? dangerColor : buttonColor);
			item.currentColor = Color.Lerp(item.currentColor, wanted, 1f - Mathf.Exp(-14f * dt));
			item.body.color = item.currentColor;

			float outlineAlpha = selected ? 0.45f + 0.3f * pulse : 0f;
			item.outline.color = new Color(textColor.r, textColor.g, textColor.b, outlineAlpha);
			item.marker.color = new Color(goldColor.r, goldColor.g, goldColor.b, selected ? 1f : 0f);

			item.flash = Mathf.MoveTowards(item.flash, 0f, dt * 3.2f);
			item.flashGraphic.color = new Color(1f, 1f, 1f, item.flash * 0.8f);

			Color ink = selected ? Color.white : textColor;
			item.labelText.color = ink;
			item.labelText.text = armed ? "SURE?  PRESS AGAIN" : item.label;

			if (item.valueText != null && item.valueLabel != null)
			{
				string value = item.valueText();
				if (item.valueLabel.text != value) item.valueLabel.text = value;

				bool off = item.kind == Kind.Toggle && value == "OFF";
				item.valueLabel.color = off ? new Color(ink.r, ink.g, ink.b, 0.5f) : goldColor;
			}

			if (item.fill != null)
			{
				item.fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(item.getSlider()), 1f);
				item.fill.rectTransform.offsetMax = Vector2.zero;
			}
		}
	}

	private void AnimateSlashes()
	{
		for (int i = 0; i < m_slashBars.Length; i++)
		{
			float k = Mathf.Clamp01((m_clock - i * 0.07f) / 0.45f);
			var bar = m_slashBars[i];
			if (k >= 1f)
			{
				bar.gameObject.SetActive(false);
				continue;
			}

			bar.anchoredPosition = new Vector2(Mathf.Lerp(-1700f, 1700f, UITween.EaseOutCubic(k)), 0f);
			var graphic = bar.GetComponent<SlantGraphic>();
			var c = graphic.color;
			graphic.color = new Color(c.r, c.g, c.b, (1f - k) * 0.55f);
		}
	}

	private void AnimateMotes(float dt, float fade)
	{
		float width = m_canvasRect.rect.width;
		float height = m_canvasRect.rect.height;

		foreach (var mote in m_motes)
		{
			mote.y += mote.speed * dt;
			if (mote.y > height + 60f)
			{
				mote.y = -60f;
				mote.x = UnityEngine.Random.Range(0f, width);
			}

			mote.rect.anchoredPosition = new Vector2(mote.x + Mathf.Sin(Time.unscaledTime * mote.sway + mote.phase) * 24f, mote.y);
			var c = frameColor;
			mote.graphic.color = new Color(c.r, c.g, c.b, mote.alpha * fade);
		}
	}

	// ------------------------------------------------------------------ building

	private void BuildItem(Item item, int index, float rowHeight, float gap, int fontSize)
	{
		var rect = MakeRect("Item_" + item.label, m_content, new Vector2(0f, 1f), new Vector2(1f, 1f));
		rect.pivot = new Vector2(0.5f, 1f);
		rect.sizeDelta = new Vector2(0f, rowHeight);
		item.baseY = -index * (rowHeight + gap);
		rect.anchoredPosition = new Vector2(-620f, item.baseY);
		item.rect = rect;
		item.group = rect.gameObject.AddComponent<CanvasGroup>();
		item.group.alpha = 0f;

		var shadow = MakeSlant("Shadow", rect, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.5f), rowSkew, 1f);
		shadow.rectTransform.offsetMin = new Vector2(6f, -8f);
		shadow.rectTransform.offsetMax = new Vector2(6f, -8f);

		item.outline = MakeSlant("Outline", rect, Vector2.zero, Vector2.one, new Color(textColor.r, textColor.g, textColor.b, 0f), rowSkew + 6f, 1f);
		item.outline.rectTransform.offsetMin = new Vector2(-4f, -4f);
		item.outline.rectTransform.offsetMax = new Vector2(4f, 4f);

		item.currentColor = item.danger ? dangerColor : buttonColor;
		item.body = MakeSlant("Body", rect, Vector2.zero, Vector2.one, item.currentColor, rowSkew, 0.78f);
		item.flashGraphic = MakeSlant("Flash", rect, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), rowSkew, 1f);

		item.marker = MakeSlant("Marker", rect, new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Color(goldColor.r, goldColor.g, goldColor.b, 0f), 6f, 1f);
		item.marker.rectTransform.offsetMin = new Vector2(-2f, 0f);
		item.marker.rectTransform.offsetMax = new Vector2(12f, 0f);

		bool slider = item.kind == Kind.Slider;
		float labelMax = slider ? 0.47f : 0.62f;
		item.labelText = MakeLabel("Label", rect, new Vector2(0.06f, 0f), new Vector2(labelMax, 1f), fontSize, textColor, TextAnchor.MiddleLeft);
		item.labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
		item.labelText.verticalOverflow = VerticalWrapMode.Overflow;
		item.labelText.text = item.label;

		if (item.valueText != null)
		{
			float valueMin = slider ? 0.8f : 0.62f;
			item.valueLabel = MakeLabel("Value", rect, new Vector2(valueMin, 0f), new Vector2(0.95f, 1f), fontSize, goldColor, TextAnchor.MiddleRight);
			item.valueLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
			item.valueLabel.verticalOverflow = VerticalWrapMode.Overflow;
		}

		if (slider)
		{
			item.trackBg = MakeSlant("Track", rect, new Vector2(0.48f, 0.34f), new Vector2(0.78f, 0.66f), trackColor, 10f, 1f);
			item.fill = MakeSlant("Fill", item.trackBg.rectTransform, Vector2.zero, new Vector2(Mathf.Clamp01(item.getSlider()), 1f), goldColor, 10f, 0.8f);
		}
	}

	private void BuildUI()
	{
		m_root = new GameObject("PauseMenuCanvas", typeof(RectTransform));

		var canvas = m_root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = canvasSortingOrder;

		var scaler = m_root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		m_canvasRect = (RectTransform)m_root.transform;

		var panel = MakeRect("Panel", m_canvasRect, Vector2.zero, Vector2.one);
		m_panel = panel.gameObject;

		m_dim = MakeSlant("Dim", panel, Vector2.zero, Vector2.one, dimColor, 0f, 1f);
		BuildMotes(MakeRect("Motes", panel, Vector2.zero, Vector2.one));

		m_windowRoot = MakeRect("WindowRoot", panel, new Vector2(0.06f, 0.08f), new Vector2(0.5f, 0.92f));
		m_windowGroup = m_windowRoot.gameObject.AddComponent<CanvasGroup>();

		var frame = MakeSlant("Frame", m_windowRoot, Vector2.zero, Vector2.one, frameColor, 0f, 1f);
		frame.rectTransform.offsetMin = new Vector2(-14f, -14f);
		frame.rectTransform.offsetMax = new Vector2(14f, 14f);
		frame.gameObject.AddComponent<DancingBorder>().bobHeight = 5f;

		MakeSlant("Window", m_windowRoot, Vector2.zero, Vector2.one, windowColor, 0f, 1f);
		MakeSlant("AccentBand", m_windowRoot, new Vector2(0.74f, 0f), new Vector2(0.86f, 1f), new Color(0.3f, 0.1f, 0.4f, 0.35f), 140f, 1f);
		MakeSlant("AccentLine", m_windowRoot, new Vector2(0.88f, 0f), new Vector2(0.895f, 1f), new Color(frameColor.r, frameColor.g, frameColor.b, 0.25f), 140f, 1f);

		m_titleGroup = MakeRect("TitleGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("TitleStrip", m_titleGroup, new Vector2(0f, 0.865f), new Vector2(0.62f, 0.985f), frameColor, 44f, 0.8f);
		m_title = MakeLabel("Title", m_titleGroup, new Vector2(0.05f, 0.865f), new Vector2(0.6f, 0.985f), 62, Color.white, TextAnchor.MiddleLeft);
		m_title.horizontalOverflow = HorizontalWrapMode.Overflow;
		m_title.verticalOverflow = VerticalWrapMode.Overflow;
		var titleShadow = m_title.gameObject.AddComponent<Shadow>();
		titleShadow.effectColor = new Color(0.1f, 0.04f, 0.15f, 0.9f);
		titleShadow.effectDistance = new Vector2(4f, -4f);
		m_subtitle = MakeLabel("Subtitle", m_titleGroup, new Vector2(0.05f, 0.80f), new Vector2(0.9f, 0.86f), 24, new Color(textColor.r, textColor.g, textColor.b, 0.7f), TextAnchor.MiddleLeft);

		m_content = MakeRect("Content", m_windowRoot, new Vector2(0.07f, 0.11f), new Vector2(0.9f, 0.78f));

		m_footerGroup = MakeRect("FooterGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("FooterStrip", m_footerGroup, new Vector2(0f, 0.02f), new Vector2(0.86f, 0.08f), new Color(0.18f, 0.06f, 0.25f, 0.9f), 30f, 1f);
		var hints = MakeLabel("Hints", m_footerGroup, new Vector2(0.04f, 0.02f), new Vector2(0.84f, 0.08f), 22, new Color(textColor.r, textColor.g, textColor.b, 0.75f), TextAnchor.MiddleLeft);
		hints.horizontalOverflow = HorizontalWrapMode.Overflow;
		hints.text = "W / S  SELECT      A / D  ADJUST      ENTER  CONFIRM      ESC  BACK";

		BuildInfoCard(panel);

		var slashLayer = MakeRect("Slashes", panel, Vector2.zero, Vector2.one);
		Color[] slashColors = { frameColor, new Color(0.02f, 0f, 0.04f, 1f), Color.white };
		float[] slashWidths = { 240f, 120f, 340f };
		for (int i = 0; i < m_slashBars.Length; i++)
		{
			var bar = MakeSlant("Slash" + i, slashLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), slashColors[i], 0f, 1f);
			bar.rectTransform.sizeDelta = new Vector2(slashWidths[i], 2600f);
			bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
			m_slashBars[i] = bar.rectTransform;
		}
	}

	private void BuildInfoCard(RectTransform parent)
	{
		m_infoRoot = MakeRect("InfoCard", parent, new Vector2(0.58f, 0.66f), new Vector2(0.94f, 0.9f));
		m_infoGroup = m_infoRoot.gameObject.AddComponent<CanvasGroup>();

		var frame = MakeSlant("Frame", m_infoRoot, Vector2.zero, Vector2.one, frameColor, 40f, 1f);
		frame.rectTransform.offsetMin = new Vector2(-8f, -8f);
		frame.rectTransform.offsetMax = new Vector2(8f, 8f);
		MakeSlant("Body", m_infoRoot, Vector2.zero, Vector2.one, windowColor, 40f, 1f);

		var caption = MakeLabel("Caption", m_infoRoot, new Vector2(0.1f, 0.68f), new Vector2(0.9f, 0.92f), 24, new Color(textColor.r, textColor.g, textColor.b, 0.7f), TextAnchor.MiddleLeft);
		caption.text = "CURRENT STAGE";

		m_stageText = MakeLabel("Stage", m_infoRoot, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.7f), 56, Color.white, TextAnchor.MiddleLeft);
		m_stageText.horizontalOverflow = HorizontalWrapMode.Overflow;
		m_stageText.verticalOverflow = VerticalWrapMode.Overflow;
		var shadow = m_stageText.gameObject.AddComponent<Shadow>();
		shadow.effectColor = new Color(0.1f, 0.04f, 0.15f, 0.9f);
		shadow.effectDistance = new Vector2(3f, -3f);

		m_pointsText = MakeLabel("Points", m_infoRoot, new Vector2(0.1f, 0.06f), new Vector2(0.9f, 0.3f), 30, goldColor, TextAnchor.MiddleLeft);
		m_pointsText.horizontalOverflow = HorizontalWrapMode.Overflow;
	}

	private void BuildMotes(RectTransform layer)
	{
		for (int i = 0; i < moteCount; i++)
		{
			var graphic = MakeSlant("Mote" + i, layer, Vector2.zero, Vector2.zero, frameColor, 14f, 1f);
			float size = UnityEngine.Random.Range(14f, 38f);
			graphic.rectTransform.sizeDelta = new Vector2(size, size * 1.6f);

			m_motes.Add(new Mote
			{
				rect = graphic.rectTransform,
				graphic = graphic,
				x = UnityEngine.Random.Range(0f, 1920f),
				y = UnityEngine.Random.Range(0f, 1080f),
				speed = UnityEngine.Random.Range(18f, 60f),
				sway = UnityEngine.Random.Range(0.4f, 1.2f),
				phase = UnityEngine.Random.Range(0f, 6.28f),
				alpha = UnityEngine.Random.Range(0.08f, 0.28f)
			});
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
		text.verticalOverflow = VerticalWrapMode.Truncate;
		text.raycastTarget = false;
		return text;
	}
}
