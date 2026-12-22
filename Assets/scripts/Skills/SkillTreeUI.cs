using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SkillTreeUI : MonoBehaviour
{
	private const int canvasSortingOrder = 600;
	private const KeyCode toggleKey = KeyCode.K;
	private const float toastHold = 2.5f;
	private const float toastFade = 0.5f;
	private const float slashDuration = 0.42f;
	private const float slashRotation = -18f;
	private const float windowStart = 0.12f;
	private const float windowDuration = 0.4f;
	private const float groupStart = 0.3f;
	private const float nodeStart = 0.42f;
	private const float nodeStagger = 0.055f;
	private const float nodeAppearTime = 0.34f;
	private const float inputUnlockTime = 0.6f;
	private const float closeDuration = 0.28f;
	private const float nodeSkew = 26f;
	private const float springStiffness = 260f;
	private const float springDamping = 12f;
	private const int shardCount = 14;

	private static readonly Color dimColor = new Color(0.03f, 0.01f, 0.06f, 0.8f);
	private static readonly Color windowColor = new Color(0.1f, 0.04f, 0.15f, 0.99f);
	private static readonly Color frameColor = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color textColor = new Color(1f, 0.89f, 1f, 1f);
	private static readonly Color darkTextColor = new Color(0.1f, 0.04f, 0.15f, 1f);
	private static readonly Color goldColor = new Color(1f, 0.85f, 0.35f, 1f);
	private static readonly Color lockedColor = new Color(0.14f, 0.1f, 0.17f, 1f);
	private static readonly Color unaffordableColor = new Color(0.26f, 0.1f, 0.35f, 1f);
	private static readonly Color affordableColor = new Color(0.8f, 0.22f, 0.65f, 1f);
	private static readonly Color activeColor = new Color(0.12f, 0.5f, 0.58f, 1f);
	private static readonly Color maxedColor = new Color(0.95f, 0.75f, 0.25f, 1f);
	private static readonly Color buttonColor = new Color(0.26f, 0.1f, 0.35f, 1f);
	private static readonly Color buttonHoverColor = new Color(0.46f, 0.17f, 0.6f, 1f);
	private static readonly Color pipEmptyColor = new Color(0.3f, 0.15f, 0.4f, 0.9f);
	private static readonly Color linkIdleColor = new Color(1f, 0.89f, 1f, 0.18f);
	private static readonly Color linkLitColor = new Color(1f, 0.27f, 0.85f, 0.9f);
	private static readonly Color[] shardColors =
	{
		new Color(1f, 0.27f, 0.85f, 1f),
		new Color(1f, 0.89f, 1f, 1f),
		new Color(1f, 0.85f, 0.35f, 1f),
		new Color(0.3f, 0.9f, 1f, 1f)
	};

	private struct RowDef
	{
		public string title;
		public SkillId[] ids;

		public RowDef(string title, SkillId[] ids)
		{
			this.title = title;
			this.ids = ids;
		}
	}

	private static readonly RowDef[] rowDefs =
	{
		new RowDef("SPELLS", new[] { SkillId.Heal, SkillId.Sword, SkillId.Shield, SkillId.Beam }),
		new RowDef("BASIC & MOVEMENT", new[] { SkillId.BasicAttack, SkillId.Jump, SkillId.DoubleJump, SkillId.Dash })
	};

	private sealed class Node
	{
		public SkillId id;
		public int row;
		public int column;
		public RectTransform rect;
		public SlantGraphic body;
		public SlantGraphic outline;
		public SlantGraphic flashGraphic;
		public Text title;
		public Text hint;
		public Text state;
		public SlantGraphic[] pips;
		public Color targetColor = lockedColor;
		public Color currentColor = lockedColor;
		public float scale = 1f;
		public float scaleVelocity;
		public float appear;
		public float tilt;
		public float tiltBase;
		public float tiltDirection;
		public float shake;
		public float flash;
	}

	private sealed class Link
	{
		public SlantGraphic graphic;
		public int a;
		public int b;
	}

	private sealed class Shard
	{
		public RectTransform rect;
		public SlantGraphic graphic;
		public Vector2 velocity;
		public float spin;
		public float angle;
		public float life;
		public float maxLife;
		public Color color;
	}

	private static SkillTreeUI s_ui;
	private static string s_lastAutoOpenScene;

	private readonly List<Node> m_nodes = new List<Node>();
	private readonly List<Link> m_links = new List<Link>();
	private readonly List<Shard> m_shards = new List<Shard>();
	private readonly RectTransform[] m_slashBars = new RectTransform[3];

	private Font m_font;
	private RectTransform m_canvasRect;
	private GameObject m_panel;
	private SlantGraphic m_dim;
	private RectTransform m_windowRoot;
	private CanvasGroup m_windowGroup;
	private RectTransform m_titleGroup;
	private RectTransform m_pointsGroup;
	private RectTransform m_footerGroup;
	private RectTransform m_fxLayer;
	private RectTransform m_slashLayer;
	private RectTransform m_closeRect;
	private SlantGraphic m_closeGraphic;
	private Text m_title;
	private Text m_pointsText;
	private Text m_killsText;
	private Text m_footerText;
	private ZigzagBorder m_border;

	private RectTransform m_toastGroup;
	private CanvasGroup m_toastCanvasGroup;
	private Text m_toast;
	private Coroutine m_toastRoutine;

	private bool m_open;
	private bool m_closing;
	private float m_clock;
	private float m_closeClock;
	private int m_selected;
	private Vector2 m_lastMouse;
	private bool m_closeHover;
	private float m_closeScale = 1f;
	private float m_closeVelocity;
	private float m_shake;
	private float m_footerPunch;
	private float m_pointsPunch;
	private float m_pointsShown;
	private int m_pointsTarget;

	private float m_previousTimeScale = 1f;
	private PlayerController m_player;
	private bool m_previousCanMove;
	private bool m_previousPlayable;

	public static void Toast(string message)
	{
		if (s_ui != null) s_ui.ShowToast(message);
	}

	private void Awake()
	{
		s_ui = this;
		m_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		BuildUI();
	}

	private void OnEnable()
	{
		SkillTreeManager.OnChanged += Refresh;
		SkillTreeManager.OnSkillAcquired += HandleSkillAcquired;
		SkillTreeManager.OnPointsGained += HandlePointsGained;
		SceneManager.sceneLoaded += HandleSceneLoaded;
		ZigzagBorder.RegisterInteractiveTest(IsPointerOverControl);
	}

	private void OnDisable()
	{
		SkillTreeManager.OnChanged -= Refresh;
		SkillTreeManager.OnSkillAcquired -= HandleSkillAcquired;
		SkillTreeManager.OnPointsGained -= HandlePointsGained;
		SceneManager.sceneLoaded -= HandleSceneLoaded;
		ZigzagBorder.UnregisterInteractiveTest(IsPointerOverControl);
	}

	private bool IsPointerOverControl(Vector2 screenPos)
	{
		if (!m_open || m_closing) return false;
		if (m_closeRect != null && RectTransformUtility.RectangleContainsScreenPoint(m_closeRect, screenPos, null)) return true;
		for (int i = 0; i < m_nodes.Count; i++)
			if (m_nodes[i].appear >= 0.6f && m_nodes[i].rect != null && RectTransformUtility.RectangleContainsScreenPoint(m_nodes[i].rect, screenPos, null)) return true;
		return false;
	}

	private void Start()
	{
		StartCoroutine(AutoOpenRoutine(SceneManager.GetActiveScene().name));
	}

	private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		if (mode != LoadSceneMode.Single) return;

		if (m_open) FinishClose();
		StartCoroutine(AutoOpenRoutine(scene.name));
	}

	private IEnumerator AutoOpenRoutine(string sceneName)
	{
		yield return null;
		yield return null;

		if (sceneName == s_lastAutoOpenScene) yield break;
		if (FindAnyObjectByType<PlayerController>() == null) yield break;

		s_lastAutoOpenScene = sceneName;
		Open();
	}

	private void Update()
	{
		if (m_open)
		{
			HandleInput();
			Animate(Time.unscaledDeltaTime);
			return;
		}

		if (Input.GetKeyDown(toggleKey) && CanOpen())
		{
			if (SkillTreeManager.TreeUnlocked) Open();
			else ShowToast("Skill Tree locked  -  find your first skill");
		}
	}

	private bool CanOpen()
	{
		if (Time.timeScale < 0.01f) return false;

		var player = FindAnyObjectByType<PlayerController>();
		return player != null && !player.isCasting;
	}

	private void Open()
	{
		if (m_open) return;
		if (!SkillTreeManager.TreeUnlocked) return; //Locked until the first skill is found (also stops the automatic opening at level start)

		m_player = FindAnyObjectByType<PlayerController>();
		m_previousTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
		Time.timeScale = 0f;

		if (m_player != null)
		{
			m_previousCanMove = m_player.canMove;
			m_previousPlayable = m_player.isCurrentlyPlayable;
			m_player.canMove = false;
			m_player.isCurrentlyPlayable = false;
		}

		m_open = true;
		m_closing = false;
		m_clock = 0f;
		m_closeClock = 0f;
		m_selected = 0;
		m_shake = 0f;
		m_footerPunch = 0f;
		m_closeScale = 1f;
		m_closeVelocity = 0f;
		m_lastMouse = Input.mousePosition;

		if (m_toastRoutine != null)
		{
			StopCoroutine(m_toastRoutine);
			m_toastRoutine = null;
		}
		m_toastCanvasGroup.alpha = 0f;
		m_footerText.text = string.Empty;

		m_panel.SetActive(true);
		Sfx.Play("skill_open", 0.65f);

		if (m_border != null) Destroy(m_border.gameObject);
		m_border = ZigzagBorder.Create(m_panel.transform);
		m_border.SetShape(0.042f, 0.028f); // Max reach 7% top & bottom so teeth never overlap WindowRoot (12% inset)
		m_border.transform.SetSiblingIndex(1);
		m_border.SetVisible(true);

		Refresh();
		m_pointsShown = m_pointsTarget;
		m_pointsPunch = 0f;

		foreach (var node in m_nodes)
		{
			node.currentColor = node.targetColor;
			node.scale = 1f;
			node.scaleVelocity = 0f;
			node.appear = 0f;
			node.tilt = node.tiltBase;
			node.shake = 0f;
			node.flash = 0f;
		}

		Animate(0f);
	}

	private void BeginClose()
	{
		if (!m_open || m_closing) return;

		m_closing = true;
		m_closeClock = 0f;
		Sfx.Play("ui_back", 0.6f);
		if (m_border != null) m_border.SetVisible(false);
	}

	private void FinishClose()
	{
		if (!m_open) return;

		m_open = false;
		m_closing = false;
		m_panel.SetActive(false);

		if (m_border != null)
		{
			Destroy(m_border.gameObject);
			m_border = null;
		}

		foreach (var shard in m_shards)
			if (shard.rect != null) Destroy(shard.rect.gameObject);
		m_shards.Clear();

		Time.timeScale = m_previousTimeScale;

		if (m_player != null)
		{
			m_player.canMove = m_previousCanMove;
			m_player.isCurrentlyPlayable = m_previousPlayable;
		}
	}

	private void HandleInput()
	{
		if (m_closing) return;

		if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Escape))
		{
			BeginClose();
			return;
		}

		if (m_clock < inputUnlockTime) return;

		if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Move(0, -1);
		if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Move(0, 1);
		if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Move(-1, 0);
		if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Move(1, 0);

		if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
			Activate(m_nodes[m_selected]);

		HandlePointer();
	}

	private void HandlePointer()
	{
		Vector2 mouse = Input.mousePosition;
		bool moved = (mouse - m_lastMouse).sqrMagnitude > 0.25f;
		m_lastMouse = mouse;

		bool closeHov = RectTransformUtility.RectangleContainsScreenPoint(m_closeRect, mouse, null);
		if (closeHov && !m_closeHover) Sfx.Play("skill_hover", 0.5f);
		m_closeHover = closeHov;

		int hovered = -1;
		for (int i = 0; i < m_nodes.Count; i++)
		{
			if (m_nodes[i].appear < 0.6f) continue;
			if (!RectTransformUtility.RectangleContainsScreenPoint(m_nodes[i].rect, mouse, null)) continue;

			hovered = i;
			break;
		}

		if (moved && hovered >= 0) Select(hovered);

		if (!Input.GetMouseButtonDown(0)) return;

		if (m_closeHover)
		{
			BeginClose();
			return;
		}

		if (hovered < 0) return;

		Select(hovered);
		Activate(m_nodes[hovered]);
	}

	private void Move(int rowDelta, int columnDelta)
	{
		var current = m_nodes[m_selected];
		int row = Mathf.Clamp(current.row + rowDelta, 0, rowDefs.Length - 1);
		int column = Mathf.Clamp(current.column + columnDelta, 0, rowDefs[row].ids.Length - 1);

		for (int i = 0; i < m_nodes.Count; i++)
		{
			if (m_nodes[i].row != row || m_nodes[i].column != column) continue;

			Select(i);
			return;
		}
	}

	private void Select(int index)
	{
		if (index < 0 || index >= m_nodes.Count || index == m_selected) return;

		m_selected = index;
		Sfx.Play("skill_hover", 0.55f);
		m_nodes[index].scaleVelocity += 3.5f;
		m_nodes[index].rect.SetAsLastSibling();
	}

	private void Activate(Node node)
	{
		string message;
		bool success = TryActivate(node.id, out message);

		m_footerText.text = message;
		m_footerPunch = 1f;

		if (success)
		{
			Sfx.Play("skill_upgrade", 0.7f);
			node.flash = 1f;
			m_shake = 1f;
			SpawnShards(node);
		}
		else
		{
			Sfx.Play("skill_error", 0.55f);
			node.shake = 1f;
		}
	}

	private static bool TryActivate(SkillId id, out string message)
	{
		string name = SkillInfo.DisplayName(id);

		if (SkillTreeManager.IsActive(id))
		{
			if (SkillUpgradeInfo.MaxLevel(id) == 0)
			{
				message = name + " is already active";
				return false;
			}

			if (SkillTreeManager.IsMaxLevel(id))
			{
				message = name + " is fully upgraded";
				return false;
			}

			int next = SkillTreeManager.Level(id) + 1;
			if (!SkillTreeManager.TryUpgrade(id))
			{
				message = "Not enough skill points";
				return false;
			}

			message = name + ": " + SkillUpgradeInfo.Name(id, next);
			return true;
		}

		if (!SkillTreeManager.IsAcquired(id))
		{
			message = name + " is locked. " + SkillInfo.AcquireHint(id);
			return false;
		}

		if (!SkillTreeManager.TrySpend(id))
		{
			message = "Not enough skill points";
			return false;
		}

		message = name + " activated";
		return true;
	}

	private void Refresh()
	{
		if (!m_open) return;

		int points = SkillTreeManager.Points;
		if (points != m_pointsTarget)
		{
			m_pointsTarget = points;
			m_pointsPunch = 1f;
		}

		m_killsText.text = "NEXT POINT  " + SkillTreeManager.KillProgress + "/" + SkillTreeManager.KillsPerPoint + " KILLS";

		foreach (var node in m_nodes) RefreshNode(node, points);

		foreach (var link in m_links)
		{
			bool lit = SkillTreeManager.IsAcquired(m_nodes[link.a].id) && SkillTreeManager.IsAcquired(m_nodes[link.b].id);
			link.graphic.color = lit ? linkLitColor : linkIdleColor;
		}
	}

	private void RefreshNode(Node node, int points)
	{
		bool active = SkillTreeManager.IsActive(node.id);
		bool acquired = SkillTreeManager.IsAcquired(node.id);
		int max = SkillUpgradeInfo.MaxLevel(node.id);
		int level = active ? SkillTreeManager.Level(node.id) : 0;

		Color color;
		string hint;
		string state;
		float fade = 1f;

		if (active)
		{
			if (max == 0)
			{
				color = activeColor;
				hint = SkillInfo.Description(node.id);
				state = "ACTIVE";
			}
			else if (level >= max)
			{
				color = maxedColor;
				hint = "All upgrades bought";
				state = "LV " + level + "/" + max + "\nMAXED";
			}
			else
			{
				int cost = SkillTreeManager.NextUpgradeCost(node.id);
				bool affordable = points >= cost;
				color = affordable ? affordableColor : activeColor;
				hint = "Next: " + SkillUpgradeInfo.Name(node.id, level + 1);
				state = "LV " + level + "/" + max + "\n" + (affordable ? "Upgrade: " + cost + " pt" : "Need " + cost + " pt");
			}
		}
		else if (acquired)
		{
			bool affordable = points >= SkillTreeManager.SkillCost;
			color = affordable ? affordableColor : unaffordableColor;
			hint = SkillInfo.Description(node.id);
			state = affordable ? "UNLOCKED\nClick to spend " + SkillTreeManager.SkillCost + " pt" : "UNLOCKED\nNeed " + SkillTreeManager.SkillCost + " pt";
		}
		else
		{
			color = lockedColor;
			hint = SkillInfo.AcquireHint(node.id);
			state = "LOCKED";
			fade = 0.55f;
		}

		node.targetColor = color;
		node.hint.text = hint;
		node.state.text = state;

		float luminance = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
		Color ink = luminance > 0.6f ? darkTextColor : textColor;
		node.title.color = new Color(ink.r, ink.g, ink.b, fade);
		node.hint.color = new Color(ink.r, ink.g, ink.b, 0.85f * fade);
		node.state.color = new Color(ink.r, ink.g, ink.b, fade);

		for (int i = 0; i < node.pips.Length; i++)
			node.pips[i].color = i < level ? goldColor : pipEmptyColor;
	}

	private void Animate(float dt)
	{
		m_clock += dt;
		if (m_closing) m_closeClock += dt;

		float spring = Mathf.Min(dt, 0.033f);

		ApplyWindow(dt);
		ApplyGroups();
		ApplyNodes(dt, spring);
		ApplyTexts(dt, spring);
		ApplyShards(dt);
		ApplySlash();

		if (m_closing && m_closeClock >= closeDuration) FinishClose();
	}

	private void ApplyWindow(float dt)
	{
		float enter = UITween.EaseOutBack(Mathf.Clamp01((m_clock - windowStart) / windowDuration), 1.6f);
		float scale = Mathf.LerpUnclamped(0.55f, 1f, enter);
		float rotation = Mathf.LerpUnclamped(9f, 0f, enter);
		float alpha = Mathf.Clamp01((m_clock - windowStart) / 0.12f);
		float dimAlpha = Mathf.Clamp01(m_clock / 0.15f);

		if (m_closing)
		{
			float k = Mathf.Clamp01(m_closeClock / closeDuration);
			float e = UITween.EaseInBack(k);
			scale *= Mathf.Lerp(1f, 0.6f, e);
			rotation += Mathf.Lerp(0f, -8f, e);
			alpha *= 1f - k;
			dimAlpha *= 1f - k;
		}

		m_shake = Mathf.MoveTowards(m_shake, 0f, dt * 4f);
		Vector2 jitter = Random.insideUnitCircle * (m_shake * m_shake * 16f);

		m_windowRoot.localScale = Vector3.one * scale;
		m_windowRoot.localRotation = Quaternion.Euler(0f, 0f, rotation);
		m_windowRoot.anchoredPosition = jitter;
		m_windowGroup.alpha = alpha;
		m_dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, dimColor.a * dimAlpha);
	}

	private void ApplyGroups()
	{
		float title = UITween.EaseOutCubic((m_clock - groupStart) / 0.3f);
		float points = UITween.EaseOutCubic((m_clock - groupStart - 0.06f) / 0.3f);
		float footer = UITween.EaseOutCubic((m_clock - 0.62f) / 0.3f);

		m_titleGroup.anchoredPosition = new Vector2(Mathf.LerpUnclamped(-420f, 0f, title), 0f);
		m_pointsGroup.anchoredPosition = new Vector2(Mathf.LerpUnclamped(420f, 0f, points), 0f);
		m_footerGroup.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(-160f, 0f, footer));

		float punch = Mathf.Clamp01((m_clock - 0.5f) / 0.4f);
		float titleScale = 1f + 0.25f * Mathf.Sin(punch * Mathf.PI * 3f) * (1f - punch);
		m_title.rectTransform.localScale = Vector3.one * titleScale;
		m_title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2f + Mathf.Sin(Time.unscaledTime * 2f) * 1.5f);
	}

	private void ApplyNodes(float dt, float spring)
	{
		float time = Time.unscaledTime;
		float colorBlend = 1f - Mathf.Exp(-12f * dt);
		float tiltBlend = 1f - Mathf.Exp(-14f * dt);

		for (int i = 0; i < m_nodes.Count; i++)
		{
			var node = m_nodes[i];
			bool selected = i == m_selected && !m_closing;

			node.appear = Mathf.Clamp01((m_clock - nodeStart - i * nodeStagger) / nodeAppearTime);
			float pop = UITween.EaseOutBack(node.appear, 1.9f);

			float target = selected ? 1.1f : 1f;
			node.scaleVelocity += (target - node.scale) * springStiffness * spring;
			node.scaleVelocity *= Mathf.Exp(-springDamping * spring);
			node.scale += node.scaleVelocity * spring;

			node.tilt = Mathf.Lerp(node.tilt, selected ? 0f : node.tiltBase, tiltBlend);
			float intro = (1f - UITween.EaseOutCubic(node.appear)) * 22f * node.tiltDirection;

			node.shake = Mathf.MoveTowards(node.shake, 0f, dt * 3.5f);
			float shakeX = Mathf.Sin(time * 70f) * 14f * node.shake;
			node.rect.offsetMin = new Vector2(shakeX, 0f);
			node.rect.offsetMax = new Vector2(shakeX, 0f);

			node.rect.localScale = Vector3.one * (node.scale * pop);
			node.rect.localRotation = Quaternion.Euler(0f, 0f, node.tilt + intro);

			node.currentColor = Color.Lerp(node.currentColor, node.targetColor, colorBlend);
			node.body.color = node.currentColor;

			node.flash = Mathf.MoveTowards(node.flash, 0f, dt * 3.2f);
			node.flashGraphic.color = new Color(1f, 1f, 1f, node.flash * 0.9f);

			float outlineAlpha = selected ? 0.7f + 0.3f * Mathf.Sin(time * 14f) : 0f;
			node.outline.color = new Color(textColor.r, textColor.g, textColor.b, outlineAlpha);
		}

		float closeTarget = m_closeHover && !m_closing ? 1.1f : 1f;
		m_closeVelocity += (closeTarget - m_closeScale) * springStiffness * spring;
		m_closeVelocity *= Mathf.Exp(-springDamping * spring);
		m_closeScale += m_closeVelocity * spring;
		m_closeRect.localScale = Vector3.one * m_closeScale;
		m_closeGraphic.color = Color.Lerp(m_closeGraphic.color, m_closeHover ? buttonHoverColor : buttonColor, colorBlend);
	}

	private void ApplyTexts(float dt, float spring)
	{
		m_pointsShown = Mathf.MoveTowards(m_pointsShown, m_pointsTarget, dt * 24f);
		m_pointsText.text = "SKILL POINTS  " + Mathf.RoundToInt(m_pointsShown);

		m_pointsPunch = Mathf.MoveTowards(m_pointsPunch, 0f, dt * 3f);
		m_pointsText.rectTransform.localScale = Vector3.one * (1f + 0.3f * m_pointsPunch * m_pointsPunch);

		m_footerPunch = Mathf.MoveTowards(m_footerPunch, 0f, dt * 4f);
		m_footerText.rectTransform.localScale = Vector3.one * (1f + 0.35f * m_footerPunch * m_footerPunch);
	}

	private void ApplyShards(float dt)
	{
		for (int i = m_shards.Count - 1; i >= 0; i--)
		{
			var shard = m_shards[i];
			shard.life += dt;
			float k = shard.life / shard.maxLife;

			if (k >= 1f)
			{
				if (shard.rect != null) Destroy(shard.rect.gameObject);
				m_shards.RemoveAt(i);
				continue;
			}

			shard.velocity *= Mathf.Exp(-3f * dt);
			shard.velocity.y -= 600f * dt;
			shard.angle += shard.spin * dt;

			shard.rect.anchoredPosition += shard.velocity * dt;
			shard.rect.localRotation = Quaternion.Euler(0f, 0f, shard.angle);
			shard.rect.localScale = Vector3.one * (1f - 0.5f * k);
			shard.graphic.color = new Color(shard.color.r, shard.color.g, shard.color.b, 1f - k * k);
		}
	}

	private void ApplySlash()
	{
		float k;
		float direction;

		if (m_closing)
		{
			k = Mathf.Clamp01(m_closeClock / closeDuration);
			direction = -1f;
		}
		else
		{
			k = Mathf.Clamp01(m_clock / slashDuration);
			direction = 1f;
		}

		bool visible = k > 0f && k < 1f;
		m_slashLayer.gameObject.SetActive(visible);
		if (!visible) return;

		float extent = m_canvasRect.rect.width * 0.5f + 700f;
		float x = Mathf.Lerp(-extent, extent, Mathf.SmoothStep(0f, 1f, k)) * direction;

		m_slashBars[0].anchoredPosition = new Vector2(x, 0f);
		m_slashBars[1].anchoredPosition = new Vector2(x - 380f * direction, 0f);
		m_slashBars[2].anchoredPosition = new Vector2(x + 230f * direction, 0f);
	}

	private void SpawnShards(Node node)
	{
		Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, node.rect.position);
		Vector2 origin;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_fxLayer, screen, null, out origin)) return;

		for (int i = 0; i < shardCount; i++)
		{
			var graphic = MakeSlant("Shard", m_fxLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), shardColors[i % shardColors.Length], 10f, 1f);
			graphic.rectTransform.sizeDelta = new Vector2(Random.Range(16f, 40f), Random.Range(8f, 18f));
			graphic.rectTransform.anchoredPosition = origin;

			float angle = Random.Range(0f, Mathf.PI * 2f);
			float speed = Random.Range(380f, 980f);

			m_shards.Add(new Shard
			{
				rect = graphic.rectTransform,
				graphic = graphic,
				velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
				spin = Random.Range(-720f, 720f),
				angle = Random.Range(0f, 360f),
				life = 0f,
				maxLife = Random.Range(0.45f, 0.8f),
				color = graphic.color
			});
		}
	}

	private void HandleSkillAcquired(SkillId id)
	{
		ShowToast("Skill unlocked: " + SkillInfo.DisplayName(id) + (SkillTreeManager.IsActive(id) ? (SkillTreeManager.AcquiredCount == 1 ? "  -  Skill Tree unlocked, press " + toggleKey + " to open it" : string.Empty) : "  -  press " + toggleKey + " to open the Skill Tree"));
	}

	private void HandlePointsGained(int amount)
	{
		ShowToast("+" + amount + " Skill Point" + (amount > 1 ? "s" : string.Empty));
	}

	private void ShowToast(string message)
	{
		if (m_open) return;

		if (m_toastRoutine != null) StopCoroutine(m_toastRoutine);
		m_toastRoutine = StartCoroutine(ToastRoutine(message));
	}

	private IEnumerator ToastRoutine(string message)
	{
		m_toast.text = message;
		m_toastGroup.sizeDelta = new Vector2(Mathf.Min(1500f, m_toast.preferredWidth + 140f), 70f);

		float t = 0f;
		const float slideTime = 0.25f;
		while (t < slideTime)
		{
			t += Time.unscaledDeltaTime;
			float k = UITween.EaseOutBack(t / slideTime, 1.7f);
			m_toastGroup.anchoredPosition = new Vector2(Mathf.LerpUnclamped(500f, 0f, k), -60f);
			m_toastCanvasGroup.alpha = Mathf.Clamp01(t / 0.1f);
			yield return null;
		}

		m_toastGroup.anchoredPosition = new Vector2(0f, -60f);
		m_toastCanvasGroup.alpha = 1f;

		t = 0f;
		while (t < toastHold)
		{
			t += Time.unscaledDeltaTime;
			yield return null;
		}

		t = 0f;
		while (t < toastFade)
		{
			t += Time.unscaledDeltaTime;
			m_toastCanvasGroup.alpha = 1f - Mathf.Clamp01(t / toastFade);
			yield return null;
		}

		m_toastCanvasGroup.alpha = 0f;
		m_toastRoutine = null;
	}

	private void BuildUI()
	{
		var canvasObject = new GameObject("SkillTreeCanvas", typeof(RectTransform));
		canvasObject.transform.SetParent(transform, false);

		var canvas = canvasObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = canvasSortingOrder;

		var scaler = canvasObject.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		m_canvasRect = (RectTransform)canvasObject.transform;

		var panelRect = MakeRect("Panel", m_canvasRect, Vector2.zero, Vector2.one);
		m_panel = panelRect.gameObject;

		m_dim = MakeSlant("Dim", panelRect, Vector2.zero, Vector2.one, dimColor, 0f, 1f);

		m_windowRoot = MakeRect("WindowRoot", panelRect, new Vector2(0.09f, 0.12f), new Vector2(0.91f, 0.88f));
		m_windowGroup = m_windowRoot.gameObject.AddComponent<CanvasGroup>();

		var frame = MakeSlant("Frame", m_windowRoot, Vector2.zero, Vector2.one, frameColor, 0f, 1f);
		frame.rectTransform.offsetMin = new Vector2(-14f, -14f);
		frame.rectTransform.offsetMax = new Vector2(14f, 14f);
		var dance = frame.gameObject.AddComponent<DancingBorder>();
		dance.bobHeight = 5f;

		MakeSlant("Window", m_windowRoot, Vector2.zero, Vector2.one, windowColor, 0f, 1f);
		MakeSlant("AccentBand", m_windowRoot, new Vector2(0.62f, 0f), new Vector2(0.72f, 1f), new Color(0.3f, 0.1f, 0.4f, 0.35f), 140f, 1f);
		MakeSlant("AccentLine", m_windowRoot, new Vector2(0.74f, 0f), new Vector2(0.755f, 1f), new Color(frameColor.r, frameColor.g, frameColor.b, 0.25f), 140f, 1f);

		m_titleGroup = MakeRect("TitleGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("TitleStrip", m_titleGroup, new Vector2(0f, 0.885f), new Vector2(0.46f, 0.985f), frameColor, 44f, 0.8f);
		m_title = MakeLabel("Title", m_titleGroup, new Vector2(0.03f, 0.885f), new Vector2(0.44f, 0.985f), 56, Color.white, TextAnchor.MiddleLeft, 0);
		m_title.text = "SKILL TREE";
		m_title.horizontalOverflow = HorizontalWrapMode.Overflow;
		m_title.verticalOverflow = VerticalWrapMode.Overflow;
		var titleShadow = m_title.gameObject.AddComponent<Shadow>();
		titleShadow.effectColor = new Color(0.1f, 0.04f, 0.15f, 0.9f);
		titleShadow.effectDistance = new Vector2(4f, -4f);

		m_pointsGroup = MakeRect("PointsGroup", m_windowRoot, Vector2.zero, Vector2.one);
		m_pointsText = MakeLabel("Points", m_pointsGroup, new Vector2(0.5f, 0.9f), new Vector2(0.96f, 0.985f), 40, goldColor, TextAnchor.MiddleRight, 0);
		m_pointsText.verticalOverflow = VerticalWrapMode.Overflow;
		m_killsText = MakeLabel("Kills", m_pointsGroup, new Vector2(0.5f, 0.85f), new Vector2(0.96f, 0.9f), 22, new Color(textColor.r, textColor.g, textColor.b, 0.7f), TextAnchor.MiddleRight, 0);

		float rowsTop = 0.83f;
		float rowsBottom = 0.15f;
		float rowHeight = (rowsTop - rowsBottom) / rowDefs.Length;
		for (int r = 0; r < rowDefs.Length; r++)
		{
			float yMax = rowsTop - r * rowHeight;
			float yMin = yMax - rowHeight;
			var row = MakeRect("Row_" + r, m_windowRoot, new Vector2(0.04f, yMin + 0.01f), new Vector2(0.96f, yMax - 0.005f));

			var header = MakeLabel("Header", row, new Vector2(0f, 0.87f), new Vector2(0.6f, 1f), 24, new Color(textColor.r, textColor.g, textColor.b, 0.7f), TextAnchor.MiddleLeft, 0);
			header.text = rowDefs[r].title;
			MakeSlant("Rule", row, new Vector2(0f, 0.855f), new Vector2(1f, 0.865f), new Color(frameColor.r, frameColor.g, frameColor.b, 0.55f), 0f, 1f);

			var strip = MakeRect("Strip", row, Vector2.zero, new Vector2(1f, 0.83f));
			BuildRow(strip, r);
		}

		m_footerGroup = MakeRect("FooterGroup", m_windowRoot, Vector2.zero, Vector2.one);
		MakeSlant("FooterStrip", m_footerGroup, new Vector2(0f, 0.02f), new Vector2(0.78f, 0.12f), new Color(0.18f, 0.06f, 0.25f, 0.9f), 30f, 1f);
		m_footerText = MakeLabel("Footer", m_footerGroup, new Vector2(0.03f, 0.02f), new Vector2(0.74f, 0.12f), 26, textColor, TextAnchor.MiddleLeft, 0);

		m_closeGraphic = MakeSlant("Close", m_footerGroup, new Vector2(0.8f, 0.025f), new Vector2(0.96f, 0.115f), buttonColor, 24f, 0.8f);
		m_closeRect = m_closeGraphic.rectTransform;
		var closeLabel = MakeLabel("CloseLabel", m_closeRect, Vector2.zero, Vector2.one, 26, textColor, TextAnchor.MiddleCenter, 0);
		closeLabel.text = "CLOSE [" + toggleKey + "]";

		m_fxLayer = MakeRect("Fx", panelRect, Vector2.zero, Vector2.one);

		m_slashLayer = MakeRect("Slash", panelRect, Vector2.zero, Vector2.one);
		float[] widths = { 520f, 150f, 34f };
		Color[] colors = { frameColor, new Color(0.02f, 0f, 0.04f, 1f), Color.white };
		for (int i = 0; i < m_slashBars.Length; i++)
		{
			var bar = MakeSlant("Bar_" + i, m_slashLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), colors[i], 0f, 1f);
			bar.rectTransform.sizeDelta = new Vector2(widths[i], 3400f);
			bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, slashRotation);
			m_slashBars[i] = bar.rectTransform;
		}
		m_slashLayer.gameObject.SetActive(false);

		m_panel.SetActive(false);

		m_toastGroup = MakeRect("ToastGroup", m_canvasRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
		m_toastGroup.pivot = new Vector2(0.5f, 1f);
		m_toastGroup.sizeDelta = new Vector2(900f, 70f);
		m_toastGroup.anchoredPosition = new Vector2(0f, -60f);
		m_toastCanvasGroup = m_toastGroup.gameObject.AddComponent<CanvasGroup>();
		m_toastCanvasGroup.alpha = 0f;
		m_toastCanvasGroup.blocksRaycasts = false;
		MakeSlant("ToastBackground", m_toastGroup, Vector2.zero, Vector2.one, frameColor, 30f, 0.8f);
		m_toast = MakeLabel("Toast", m_toastGroup, Vector2.zero, Vector2.one, 30, Color.white, TextAnchor.MiddleCenter, 0);
		m_toast.horizontalOverflow = HorizontalWrapMode.Overflow;
		m_toast.verticalOverflow = VerticalWrapMode.Overflow;
		var toastShadow = m_toast.gameObject.AddComponent<Shadow>();
		toastShadow.effectColor = new Color(0.1f, 0.04f, 0.15f, 0.9f);
		toastShadow.effectDistance = new Vector2(3f, -3f);
	}

	private void BuildRow(RectTransform strip, int rowIndex)
	{
		var ids = rowDefs[rowIndex].ids;
		int count = ids.Length;
		int firstIndex = m_nodes.Count;

		for (int i = 0; i < count - 1; i++)
		{
			var line = MakeSlant("Link", strip, new Vector2((i + 0.5f) / count, 0.46f), new Vector2((i + 1.5f) / count, 0.54f), linkIdleColor, 0f, 1f);
			m_links.Add(new Link { graphic = line, a = firstIndex + i, b = firstIndex + i + 1 });
		}

		for (int i = 0; i < count; i++)
		{
			var root = MakeRect("Node_" + ids[i], strip, new Vector2((i + 0.07f) / count, 0.04f), new Vector2((i + 0.93f) / count, 0.96f));

			var shadow = MakeSlant("Shadow", root, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.5f), nodeSkew, 1f);
			shadow.rectTransform.offsetMin = new Vector2(12f, -12f);
			shadow.rectTransform.offsetMax = new Vector2(12f, -12f);

			var outline = MakeSlant("Outline", root, Vector2.zero, Vector2.one, new Color(textColor.r, textColor.g, textColor.b, 0f), nodeSkew + 6f, 1f);
			outline.rectTransform.offsetMin = new Vector2(-9f, -9f);
			outline.rectTransform.offsetMax = new Vector2(9f, 9f);

			var body = MakeSlant("Body", root, Vector2.zero, Vector2.one, lockedColor, nodeSkew, 0.8f);

			var title = MakeLabel("Name", body.rectTransform, new Vector2(0.06f, 0.66f), new Vector2(0.94f, 0.94f), 32, textColor, TextAnchor.MiddleCenter, 16);
			title.text = SkillInfo.DisplayName(ids[i]);
			var hint = MakeLabel("Hint", body.rectTransform, new Vector2(0.07f, 0.38f), new Vector2(0.93f, 0.66f), 20, textColor, TextAnchor.MiddleCenter, 11);
			hint.fontStyle = FontStyle.Normal;
			var state = MakeLabel("State", body.rectTransform, new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.38f), 22, textColor, TextAnchor.MiddleCenter, 12);

			int max = Mathf.Min(SkillUpgradeInfo.MaxLevel(ids[i]), 6);
			var pips = new SlantGraphic[max];
			float pipWidth = 0.8f / Mathf.Max(1, max);
			for (int p = 0; p < max; p++)
			{
				float x = 0.1f + p * pipWidth;
				pips[p] = MakeSlant("Pip_" + p, body.rectTransform, new Vector2(x + pipWidth * 0.1f, 0.045f), new Vector2(x + pipWidth * 0.9f, 0.105f), pipEmptyColor, 10f, 1f);
			}

			var flash = MakeSlant("Flash", root, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f), nodeSkew, 1f);

			float direction = (rowIndex + i) % 2 == 0 ? 1f : -1f;
			m_nodes.Add(new Node
			{
				id = ids[i],
				row = rowIndex,
				column = i,
				rect = root,
				body = body,
				outline = outline,
				flashGraphic = flash,
				title = title,
				hint = hint,
				state = state,
				pips = pips,
				tiltDirection = direction,
				tiltBase = direction * 1.3f,
				tilt = direction * 1.3f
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

	private Text MakeLabel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, int size, Color color, TextAnchor alignment, int minSize)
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

		if (minSize > 0)
		{
			text.resizeTextForBestFit = true;
			text.resizeTextMinSize = minSize;
			text.resizeTextMaxSize = size;
		}

		return text;
	}
}
