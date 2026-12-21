using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum SummonGuideShape
{
	BridgeArc,
	HorizontalLine,
	VerticalLine,
	DescendingLine,
	BounceWave
}

/// <summary>
/// Runtime-built drawing overlay for summoning floating and moving platforms.
/// Shows a sleek glowing rune guide over the live slow-mo scene, lets the player draw along it
/// with mouse or pen tablet (in either direction), flashes gold on completion, and invokes onComplete.
/// </summary>
public class PlatformSummonOverlay : MonoBehaviour
{
	private const float MinStrokePoints = 3f;
	private const float MinCoverageFraction = 0.62f;
	private const float MaxPointOffGuideDistance = 190f; // Generous corridor in reference-canvas pixels (1920x1080)
	private const float SlowMoScale = 0.14f;
	private const float ReferenceWidth = 1920f;
	private const float ReferenceHeight = 1080f;

	private static PlatformSummonOverlay s_instance;

	public static bool IsOpen => s_instance != null && s_instance.m_open;

	private CanvasGroup m_group;
	private RectTransform m_canvasRect;
	private RectTransform m_drawArea;
	private RuneLineGraphic m_guideLine;
	private RuneLineGraphic m_playerLine;
	private RectTransform m_cursorOrb;
	private Image m_cursorOrbImg;
	private RectTransform m_pulseBead;
	private Image m_pulseBeadImg;
	private Text m_titleText;
	private Text m_hintText;
	private readonly List<RectTransform> m_nodes = new List<RectTransform>();
	private readonly List<Image> m_nodeImgs = new List<Image>();
	private readonly List<bool> m_nodeLit = new List<bool>();
	private readonly List<Vector2> m_guidePoints = new List<Vector2>();
	private readonly List<Vector2> m_drawnPoints = new List<Vector2>();
	private readonly List<Spark> m_sparks = new List<Spark>();

	private bool m_open;
	private bool m_isDrawing;
	private bool m_finishing;
	private float m_targetAlpha;
	private float m_prevTimeScale = 1f;
	private float m_prevFixedDeltaTime = 0.02f;
	private float m_pulseT;
	private float m_failFlashTimer;
	private Action m_onComplete;
	private Action m_onCancel;
	private SummonGuideShape m_shape;
	private int m_openedFrame;

	private static readonly Color GuideIdleColor = new Color(0.95f, 0.78f, 1f, 0.50f);
	private static readonly Color PlayerStrokeColor = new Color(1f, 0.90f, 0.52f, 0.98f);
	private static readonly Color SuccessColor = new Color(1f, 0.97f, 0.80f, 1f);
	private static readonly Color FailColor = new Color(1f, 0.42f, 0.48f, 0.95f);
	private static readonly Color NodeIdleColor = new Color(0.92f, 0.72f, 1f, 0.65f);
	private static readonly Color NodeLitColor = new Color(1f, 0.92f, 0.55f, 1f);

	private struct Spark
	{
		public RectTransform rect;
		public Image img;
		public Vector2 vel;
		public float life;
		public float maxLife;
	}

	public static void Open(SummonGuideShape shape, string title, Action onComplete, Action onCancel = null)
	{
		if (s_instance == null) Build();
		s_instance.Begin(shape, title, onComplete, onCancel);
	}

	public static void ForceClose()
	{
		if (s_instance != null && s_instance.m_open)
			s_instance.CloseInternal(false);
	}

	private void Begin(SummonGuideShape shape, string title, Action onComplete, Action onCancel)
	{
		if (m_open) return;

		m_shape = shape;
		m_onComplete = onComplete;
		m_onCancel = onCancel;
		m_open = true;
		m_isDrawing = false;
		m_finishing = false;
		m_failFlashTimer = 0f;
		m_pulseT = 0f;
		m_openedFrame = Time.frameCount;

		m_prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
		m_prevFixedDeltaTime = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
		Time.timeScale = SlowMoScale;
		Time.fixedDeltaTime = m_prevFixedDeltaTime * SlowMoScale;
		InputSystem.Blocked = true;

		m_titleText.text = string.IsNullOrEmpty(title) ? "DRAW THE BRIDGE RUNE" : title;
		m_hintText.text = "Click & drag across the rune  •  ESC to cancel";
		m_hintText.color = new Color(1f, 1f, 1f, 0.80f);

		m_drawnPoints.Clear();
		m_playerLine.ClearPoints();
		m_playerLine.color = PlayerStrokeColor;
		m_guideLine.color = GuideIdleColor;
		m_cursorOrb.gameObject.SetActive(false);

		BuildGuideGeometry(shape);

		gameObject.SetActive(true);
		m_targetAlpha = 1f;
		m_group.alpha = 0f;
		m_group.blocksRaycasts = true;
		m_group.interactable = true;
	}

	private void BuildGuideGeometry(SummonGuideShape shape)
	{
		m_guidePoints.Clear();
		const int samples = 36;
		int nodeCount;

		if (shape == SummonGuideShape.BridgeArc)
		{
			nodeCount = 7;
			for (int i = 0; i <= samples; i++)
			{
				float t = i / (float)samples;
				float x = Mathf.Lerp(-520f, 520f, t);
				float arc = Mathf.Sin(t * Mathf.PI);
				float y = Mathf.Lerp(-120f, 130f, arc);
				m_guidePoints.Add(new Vector2(x, y));
			}
		}
		else if (shape == SummonGuideShape.VerticalLine)
		{
			nodeCount = 5;
			for (int i = 0; i <= samples; i++)
			{
				float t = i / (float)samples;
				m_guidePoints.Add(new Vector2(0f, Mathf.Lerp(-240f, 240f, t)));
			}
		}
		else if (shape == SummonGuideShape.DescendingLine)
		{
			nodeCount = 4;
			for (int i = 0; i <= samples; i++)
			{
				float t = i / (float)samples;
				m_guidePoints.Add(new Vector2(Mathf.Lerp(-360f, 360f, t), Mathf.Lerp(170f, -150f, t)));
			}
		}
		else if (shape == SummonGuideShape.BounceWave)
		{
			nodeCount = 5;
			for (int i = 0; i <= samples; i++)
			{
				float t = i / (float)samples;
				float x = Mathf.Lerp(-480f, 480f, t);
				float y = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 165f - 60f;
				m_guidePoints.Add(new Vector2(x, y));
			}
		}
		else // HorizontalLine
		{
			nodeCount = 5;
			for (int i = 0; i <= samples; i++)
			{
				float t = i / (float)samples;
				m_guidePoints.Add(new Vector2(Mathf.Lerp(-380f, 380f, t), 0f));
			}
		}

		m_guideLine.SetPoints(m_guidePoints);

		// Setup glowing anchor nodes along the guide.
		while (m_nodes.Count < nodeCount)
		{
			var go = new GameObject("Node", typeof(RectTransform), typeof(Image));
			go.transform.SetParent(m_drawArea, false);
			var rt = (RectTransform)go.transform;
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(36f, 36f);
			var img = go.GetComponent<Image>();
			img.sprite = GetGlowDisc();
			img.raycastTarget = false;
			m_nodes.Add(rt);
			m_nodeImgs.Add(img);
			m_nodeLit.Add(false);
		}

		for (int i = 0; i < m_nodes.Count; i++)
		{
			bool active = i < nodeCount;
			m_nodes[i].gameObject.SetActive(active);
			if (!active) continue;
			float t = nodeCount > 1 ? i / (float)(nodeCount - 1) : 0.5f;
			m_nodes[i].anchoredPosition = SampleGuide(t);
			bool isEndpoint = (i == 0 || i == nodeCount - 1);
			float size = isEndpoint ? 48f : 32f;
			m_nodes[i].sizeDelta = new Vector2(size, size);
			m_nodes[i].localScale = Vector3.one;
			m_nodeImgs[i].color = isEndpoint ? NodeLitColor * new Color(1f, 1f, 1f, 0.85f) : NodeIdleColor;
			m_nodeLit[i] = false;
		}
	}

	private Vector2 SampleGuide(float t)
	{
		if (m_guidePoints.Count == 0) return Vector2.zero;
		float f = Mathf.Clamp01(t) * (m_guidePoints.Count - 1);
		int i0 = Mathf.FloorToInt(f);
		int i1 = Mathf.Min(m_guidePoints.Count - 1, i0 + 1);
		return Vector2.Lerp(m_guidePoints[i0], m_guidePoints[i1], f - i0);
	}

	private void Update()
	{
		UpdateSparks(Time.unscaledDeltaTime);

		if (m_group != null)
		{
			float nextAlpha = Mathf.MoveTowards(m_group.alpha, m_targetAlpha, Time.unscaledDeltaTime * 7f);
			m_group.alpha = nextAlpha;
			if (!m_open && nextAlpha <= 0.001f && m_sparks.Count == 0)
			{
				gameObject.SetActive(false);
				return;
			}
		}

		if (!m_open || m_finishing) return;

		float dt = Time.unscaledDeltaTime;

		// Animate the pulsing guide bead flowing along the path.
		m_pulseT = Mathf.Repeat(m_pulseT + dt * 0.65f, 1f);
		m_pulseBead.anchoredPosition = SampleGuide(m_pulseT);
		float beadAlpha = Mathf.Sin(m_pulseT * Mathf.PI) * 0.9f;
		m_pulseBeadImg.color = new Color(1f, 0.93f, 0.68f, beadAlpha);
		float beadScale = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f);
		m_pulseBead.localScale = Vector3.one * beadScale;

		// Soft breathing pulse on unlit nodes.
		for (int i = 0; i < m_nodes.Count; i++)
		{
			if (!m_nodes[i].gameObject.activeSelf) continue;
			float targetScale = m_nodeLit[i] ? 1.25f : 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 5f + i * 0.7f);
			m_nodes[i].localScale = Vector3.Lerp(m_nodes[i].localScale, Vector3.one * targetScale, dt * 12f);
		}

		// Fail flash decay.
		if (m_failFlashTimer > 0f)
		{
			m_failFlashTimer -= dt;
			float shakeX = Mathf.Sin(m_failFlashTimer * 65f) * 14f * (m_failFlashTimer / 0.35f);
			m_playerLine.rectTransform.anchoredPosition = new Vector2(shakeX, 0f);
			if (m_failFlashTimer <= 0f)
			{
				m_playerLine.rectTransform.anchoredPosition = Vector2.zero;
				m_playerLine.ClearPoints();
				m_playerLine.color = PlayerStrokeColor;
				ResetNodes();
			}
		}

		// Cancel on ESC or pressing E again (skip opening frame so E doesn't immediately cancel).
		if (Time.frameCount != m_openedFrame && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)))
		{
			CloseInternal(false);
			return;
		}

		Vector2 localPos = PointerToDrawArea();

		if (Input.GetMouseButtonDown(0))
		{
			m_isDrawing = true;
			m_failFlashTimer = 0f;
			m_playerLine.rectTransform.anchoredPosition = Vector2.zero;
			m_playerLine.color = PlayerStrokeColor;
			m_drawnPoints.Clear();
			ResetNodes();
			m_drawnPoints.Add(localPos);
			m_playerLine.SetPoints(m_drawnPoints);
			m_cursorOrb.gameObject.SetActive(true);
			m_cursorOrb.anchoredPosition = localPos;
			UpdateLitNodes(localPos);
			SpawnSparkBurst(localPos, 4, PlayerStrokeColor, 180f);
		}
		else if (m_isDrawing && Input.GetMouseButton(0))
		{
			m_cursorOrb.anchoredPosition = localPos;
			if (m_drawnPoints.Count == 0 || Vector2.Distance(m_drawnPoints[m_drawnPoints.Count - 1], localPos) >= 10f)
			{
				m_drawnPoints.Add(localPos);
				m_playerLine.SetPoints(m_drawnPoints);
				UpdateLitNodes(localPos);
				if (UnityEngine.Random.value < 0.55f)
					SpawnSparkBurst(localPos, 1, PlayerStrokeColor, 130f);
			}
		}
		else if (m_isDrawing && Input.GetMouseButtonUp(0))
		{
			m_isDrawing = false;
			m_cursorOrb.gameObject.SetActive(false);

			if (EvaluateStroke())
			{
				StartCoroutine(SuccessSequence());
			}
			else
			{
				m_failFlashTimer = 0.35f;
				m_playerLine.color = FailColor;
				m_hintText.text = "Trace smoothly from one rune to the other  •  ESC to cancel";
				m_hintText.color = FailColor;
				Sfx.Play("spell_fail", 0.35f, 0.05f);
			}
		}
	}

	private void ResetNodes()
	{
		for (int i = 0; i < m_nodes.Count; i++)
		{
			if (!m_nodes[i].gameObject.activeSelf) continue;
			m_nodeLit[i] = false;
			bool isEnd = (i == 0 || i == CountActiveNodes() - 1);
			m_nodeImgs[i].color = isEnd ? NodeLitColor * new Color(1f, 1f, 1f, 0.85f) : NodeIdleColor;
		}
	}

	private int CountActiveNodes()
	{
		int c = 0;
		for (int i = 0; i < m_nodes.Count; i++) if (m_nodes[i].gameObject.activeSelf) c++;
		return c;
	}

	private void UpdateLitNodes(Vector2 pointerPos)
	{
		for (int i = 0; i < m_nodes.Count; i++)
		{
			if (!m_nodes[i].gameObject.activeSelf || m_nodeLit[i]) continue;
			if (Vector2.Distance(pointerPos, m_nodes[i].anchoredPosition) <= 135f)
			{
				m_nodeLit[i] = true;
				m_nodeImgs[i].color = NodeLitColor;
				m_nodes[i].localScale = Vector3.one * 1.55f;
				SpawnSparkBurst(m_nodes[i].anchoredPosition, 6, NodeLitColor, 220f);
			}
		}
	}

	private bool EvaluateStroke()
	{
		if (m_drawnPoints.Count < MinStrokePoints) return false;

		float minT = 1f;
		float maxT = 0f;
		int nearGuideCount = 0;

		// Generous check: whether player draws left→right, right→left, straight line or arc,
		// as long as the stroke spans enough of the guide corridor it succeeds!
		for (int i = 0; i < m_drawnPoints.Count; i++)
		{
			Vector2 p = m_drawnPoints[i];
			float bestDist = float.MaxValue;
			float bestT = 0f;

			for (int j = 0; j < m_guidePoints.Count; j++)
			{
				float d = Vector2.Distance(p, m_guidePoints[j]);
				if (d < bestDist)
				{
					bestDist = d;
					bestT = j / (float)(m_guidePoints.Count - 1);
				}
			}

			// For BridgeArc or BounceWave, also accept a straight horizontal line across the span.
			if (m_shape == SummonGuideShape.BridgeArc || m_shape == SummonGuideShape.BounceWave)
			{
				float halfSpan = m_shape == SummonGuideShape.BridgeArc ? 520f : 480f;
				float straightDist = Mathf.Abs(p.y);
				if (p.x >= -halfSpan - 40f && p.x <= halfSpan + 40f && straightDist < bestDist)
				{
					bestDist = straightDist;
					bestT = Mathf.InverseLerp(-halfSpan, halfSpan, p.x);
				}
			}

			if (bestDist <= MaxPointOffGuideDistance)
			{
				nearGuideCount++;
				if (bestT < minT) minT = bestT;
				if (bestT > maxT) maxT = bestT;
			}
		}

		float coverage = Mathf.Max(0f, maxT - minT);
		float onCorridorRatio = nearGuideCount / (float)m_drawnPoints.Count;

		return coverage >= MinCoverageFraction && onCorridorRatio >= 0.55f;
	}

	private IEnumerator SuccessSequence()
	{
		m_finishing = true;
		m_playerLine.color = SuccessColor;
		m_guideLine.color = SuccessColor;
		m_hintText.text = "BRIDGE AWAKENED";
		m_hintText.color = SuccessColor;
		Sfx.Play("spell_complete", 0.6f, 0.04f);

		// Burst sparks at every node.
		for (int i = 0; i < m_nodes.Count; i++)
		{
			if (!m_nodes[i].gameObject.activeSelf) continue;
			m_nodeImgs[i].color = SuccessColor;
			m_nodes[i].localScale = Vector3.one * 1.75f;
			SpawnSparkBurst(m_nodes[i].anchoredPosition, 10, SuccessColor, 340f);
		}

		yield return new WaitForSecondsRealtime(0.24f);
		CloseInternal(true);
	}

	private void CloseInternal(bool succeeded)
	{
		if (!m_open) return;

		m_open = false;
		m_isDrawing = false;
		m_finishing = false;
		m_targetAlpha = 0f;
		m_group.blocksRaycasts = false;
		m_group.interactable = false;

		Time.timeScale = m_prevTimeScale;
		Time.fixedDeltaTime = m_prevFixedDeltaTime;
		InputSystem.Blocked = false;

		Action cb = succeeded ? m_onComplete : m_onCancel;
		m_onComplete = null;
		m_onCancel = null;
		cb?.Invoke();
	}

	private void OnDestroy()
	{
		if (m_open)
		{
			Time.timeScale = m_prevTimeScale;
			Time.fixedDeltaTime = m_prevFixedDeltaTime;
			InputSystem.Blocked = false;
		}
		if (s_instance == this) s_instance = null;
	}

	private Vector2 PointerToDrawArea()
	{
		Vector2 local;
		RectTransformUtility.ScreenPointToLocalPointInRectangle(m_drawArea, Input.mousePosition, null, out local);
		return local;
	}

	private void SpawnSparkBurst(Vector2 center, int count, Color color, float maxSpeed)
	{
		for (int i = 0; i < count; i++)
		{
			var go = new GameObject("Spark", typeof(RectTransform), typeof(Image));
			go.transform.SetParent(m_drawArea, false);
			var rt = (RectTransform)go.transform;
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
			rt.anchoredPosition = center;
			float s = UnityEngine.Random.Range(10f, 22f);
			rt.sizeDelta = new Vector2(s, s);
			var img = go.GetComponent<Image>();
			img.sprite = GetGlowDisc();
			img.color = color;
			img.raycastTarget = false;

			float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
			float spd = UnityEngine.Random.Range(maxSpeed * 0.25f, maxSpeed);
			m_sparks.Add(new Spark
			{
				rect = rt,
				img = img,
				vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spd,
				life = 0f,
				maxLife = UnityEngine.Random.Range(0.28f, 0.52f)
			});
		}
	}

	private void UpdateSparks(float dt)
	{
		for (int i = m_sparks.Count - 1; i >= 0; i--)
		{
			Spark sp = m_sparks[i];
			sp.life += dt;
			if (sp.life >= sp.maxLife || sp.rect == null)
			{
				if (sp.rect != null) Destroy(sp.rect.gameObject);
				m_sparks.RemoveAt(i);
				continue;
			}
			float u = sp.life / sp.maxLife;
			sp.vel *= Mathf.Pow(0.18f, dt);
			sp.rect.anchoredPosition += sp.vel * dt;
			sp.rect.localScale = Vector3.one * (1f - u * 0.85f);
			Color c = sp.img.color;
			c.a = 1f - u;
			sp.img.color = c;
			m_sparks[i] = sp;
		}
	}

	private static Sprite s_glowDisc;
	private static Sprite GetGlowDisc()
	{
		if (s_glowDisc != null) return s_glowDisc;
		const int size = 32;
		var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		float r = (size - 1) * 0.5f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
				float a = Mathf.Clamp01(1f - d);
				a = a * a;
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
			}
		}
		tex.Apply();
		s_glowDisc = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		return s_glowDisc;
	}

	private static void Build()
	{
		var root = new GameObject("PlatformSummonOverlay");
		DontDestroyOnLoad(root);

		var canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 110;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
		scaler.matchWidthOrHeight = 0.5f;
		root.AddComponent<GraphicRaycaster>();

		var overlay = root.AddComponent<PlatformSummonOverlay>();
		overlay.m_canvasRect = (RectTransform)root.transform;
		overlay.m_group = root.AddComponent<CanvasGroup>();
		overlay.m_group.alpha = 0f;

		Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		// Subtle translucent backdrop so the level behind remains visible.
		var bg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
		bg.transform.SetParent(root.transform, false);
		var bgRect = (RectTransform)bg.transform;
		bgRect.anchorMin = Vector2.zero;
		bgRect.anchorMax = Vector2.one;
		bgRect.offsetMin = Vector2.zero;
		bgRect.offsetMax = Vector2.zero;
		var bgImg = bg.GetComponent<Image>();
		bgImg.color = new Color(0.08f, 0.04f, 0.16f, 0.52f);
		bgImg.raycastTarget = true;

		// Full-screen draw area container.
		var area = new GameObject("DrawArea", typeof(RectTransform));
		area.transform.SetParent(root.transform, false);
		var areaRect = (RectTransform)area.transform;
		areaRect.anchorMin = Vector2.zero;
		areaRect.anchorMax = Vector2.one;
		areaRect.offsetMin = Vector2.zero;
		areaRect.offsetMax = Vector2.zero;
		overlay.m_drawArea = areaRect;

		// Title above the rune guide.
		var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
		titleGo.transform.SetParent(root.transform, false);
		var titleRect = (RectTransform)titleGo.transform;
		titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 1f);
		titleRect.pivot = new Vector2(0.5f, 1f);
		titleRect.anchoredPosition = new Vector2(0f, -92f);
		titleRect.sizeDelta = new Vector2(1200f, 80f);
		var titleText = titleGo.GetComponent<Text>();
		titleText.font = font;
		titleText.fontSize = 46;
		titleText.fontStyle = FontStyle.Bold;
		titleText.alignment = TextAnchor.MiddleCenter;
		titleText.color = new Color(1f, 0.92f, 0.65f, 1f);
		titleText.raycastTarget = false;
		var titleShadow = titleGo.AddComponent<Shadow>();
		titleShadow.effectColor = new Color(0.18f, 0.04f, 0.28f, 0.85f);
		titleShadow.effectDistance = new Vector2(0f, -3f);
		overlay.m_titleText = titleText;

		// Hint below the rune guide.
		var hintGo = new GameObject("Hint", typeof(RectTransform), typeof(Text));
		hintGo.transform.SetParent(root.transform, false);
		var hintRect = (RectTransform)hintGo.transform;
		hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 0f);
		hintRect.pivot = new Vector2(0.5f, 0f);
		hintRect.anchoredPosition = new Vector2(0f, 84f);
		hintRect.sizeDelta = new Vector2(1200f, 60f);
		var hintText = hintGo.GetComponent<Text>();
		hintText.font = font;
		hintText.fontSize = 28;
		hintText.alignment = TextAnchor.MiddleCenter;
		hintText.color = new Color(1f, 1f, 1f, 0.8f);
		hintText.raycastTarget = false;
		overlay.m_hintText = hintText;

		// Dashed guide line.
		var guideGo = new GameObject("GuideLine", typeof(RectTransform), typeof(RuneLineGraphic));
		guideGo.transform.SetParent(areaRect, false);
		var guideRect = (RectTransform)guideGo.transform;
		guideRect.anchorMin = guideRect.anchorMax = new Vector2(0.5f, 0.5f);
		guideRect.sizeDelta = Vector2.zero;
		var guide = guideGo.GetComponent<RuneLineGraphic>();
		guide.Thickness = 8f;
		guide.GlowMultiplier = 2.8f;
		guide.GlowAlpha = 0.25f;
		guide.DrawGlow = true;
		guide.Dashed = true;
		guide.DashLength = 24f;
		guide.GapLength = 18f;
		guide.color = GuideIdleColor;
		guide.raycastTarget = false;
		overlay.m_guideLine = guide;

		// Animated pulsing bead moving along guide.
		var beadGo = new GameObject("PulseBead", typeof(RectTransform), typeof(Image));
		beadGo.transform.SetParent(areaRect, false);
		var beadRect = (RectTransform)beadGo.transform;
		beadRect.anchorMin = beadRect.anchorMax = new Vector2(0.5f, 0.5f);
		beadRect.sizeDelta = new Vector2(36f, 36f);
		var beadImg = beadGo.GetComponent<Image>();
		beadImg.sprite = GetGlowDisc();
		beadImg.raycastTarget = false;
		overlay.m_pulseBead = beadRect;
		overlay.m_pulseBeadImg = beadImg;

		// Player drawn glowing stroke.
		var drawGo = new GameObject("PlayerLine", typeof(RectTransform), typeof(RuneLineGraphic));
		drawGo.transform.SetParent(areaRect, false);
		var drawRect = (RectTransform)drawGo.transform;
		drawRect.anchorMin = drawRect.anchorMax = new Vector2(0.5f, 0.5f);
		drawRect.sizeDelta = Vector2.zero;
		var playerLine = drawGo.GetComponent<RuneLineGraphic>();
		playerLine.Thickness = 12f;
		playerLine.GlowMultiplier = 2.8f;
		playerLine.GlowAlpha = 0.35f;
		playerLine.DrawGlow = true;
		playerLine.Dashed = false;
		playerLine.color = PlayerStrokeColor;
		playerLine.raycastTarget = false;
		overlay.m_playerLine = playerLine;

		// Glowing orb following cursor while drawing.
		var orbGo = new GameObject("CursorOrb", typeof(RectTransform), typeof(Image));
		orbGo.transform.SetParent(areaRect, false);
		var orbRect = (RectTransform)orbGo.transform;
		orbRect.anchorMin = orbRect.anchorMax = new Vector2(0.5f, 0.5f);
		orbRect.sizeDelta = new Vector2(46f, 46f);
		var orbImg = orbGo.GetComponent<Image>();
		orbImg.sprite = GetGlowDisc();
		orbImg.color = new Color(1f, 0.96f, 0.78f, 0.95f);
		orbImg.raycastTarget = false;
		orbGo.SetActive(false);
		overlay.m_cursorOrb = orbRect;
		overlay.m_cursorOrbImg = orbImg;

		root.SetActive(false);
		s_instance = overlay;
	}
}
