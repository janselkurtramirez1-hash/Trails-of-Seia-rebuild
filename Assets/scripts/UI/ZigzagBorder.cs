using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Cinematic top/bottom zigzag borders for the PLAY -> MAP screens.
// Teeth sway left and right forever, colours flow purple/pink/cyan/yellow,
// and any click makes the jaws chomp shut and spring back open.
public class ZigzagBorder : MaskableGraphic
{
	[Header("Shape (fractions of screen height)")]
	[SerializeField] private float thickness = 0.06f;
	[SerializeField] private float toothDepth = 0.04f;
	[SerializeField] private int teethCount = 14;
	[SerializeField] private float accentStripe = 0.28f;

	[Header("Motion")]
	[SerializeField] private float swayTeeth = 2.5f;
	[SerializeField] private float swaySpeed = 0.9f;
	[SerializeField] private float shimmerSpeed = 0.8f;

	[Header("Chomp")]
	[SerializeField] [Range(0.3f, 1f)] private float chompAmount = 0.8f;
	[SerializeField] private float closeTime = 0.07f;
	[SerializeField] private float holdTime = 0.05f;
	[SerializeField] private float openTime = 0.4f;

	[Header("Theme")]
	[SerializeField] private Color borderColor = new Color(0.55f, 0.2f, 0.95f, 1f);
	[SerializeField] private Color accentColor = new Color(0.85f, 0.62f, 1f, 1f);
	[SerializeField] private Color backgroundColor = new Color(0.42f, 0.22f, 0.78f, 1f);

	private Image m_bg;


	private bool m_visible;
	private bool m_hideAfterChomp;
	private float m_show;
	private float m_chompClock = 999f;

	private static readonly List<System.Func<Vector2, bool>> s_interactiveTests = new List<System.Func<Vector2, bool>>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		s_interactiveTests.Clear();
	}

	/// <summary>Registers a hit-test callback for procedural UI controls so clicking them does not trigger a background chomp.</summary>
	public static void RegisterInteractiveTest(System.Func<Vector2, bool> test)
	{
		if (test != null && !s_interactiveTests.Contains(test)) s_interactiveTests.Add(test);
	}

	public static void UnregisterInteractiveTest(System.Func<Vector2, bool> test)
	{
		if (test != null) s_interactiveTests.Remove(test);
	}

	public static ZigzagBorder Create(Transform canvas)
	{
		var go = new GameObject("ZigzagBorder", typeof(RectTransform), typeof(CanvasRenderer), typeof(ZigzagBorder));
		go.transform.SetParent(canvas, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
		return go.GetComponent<ZigzagBorder>();
	}

	protected override void Awake()
	{
		base.Awake();
		raycastTarget = false;
	}

public void CreateBackground(params Transform[] pages)
	{
		if (m_bg != null) return;

		Transform first = null;
		foreach (var page in pages)
		{
			if (page != null) { first = page; break; }
		}
		if (first == null) return;

		var go = new GameObject("ZigzagBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		go.transform.SetParent(first.parent, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;

		// Sit just behind the lowest of the pages.
		int index = first.GetSiblingIndex();
		foreach (var page in pages)
		{
			if (page != null && page.parent == first.parent) index = Mathf.Min(index, page.GetSiblingIndex());
		}
		rect.SetSiblingIndex(index);

		m_bg = go.GetComponent<Image>();
		m_bg.raycastTarget = false;
		m_bg.color = new Color(backgroundColor.r, backgroundColor.g, backgroundColor.b, 0f);
	}

	public void SetVisible(bool visible)
	{
		if (visible)
		{
			m_hideAfterChomp = false;
			if (!m_visible)
			{
				// Appear with the jaws shut, then spring them open.
				m_visible = true;
				m_show = 1f;
				m_chompClock = closeTime + holdTime;
			}
		}
		else if (m_visible)
		{
			m_hideAfterChomp = true;
			m_chompClock = 0f;
		}
	}

	public void Chomp()
	{
		if (m_visible) m_chompClock = 0f;
	}

	/// <summary>Adjusts border band thickness and tooth depth (as fractions of screen height).</summary>
	public void SetShape(float newThickness, float newToothDepth)
	{
		thickness = Mathf.Max(0f, newThickness);
		toothDepth = Mathf.Max(0f, newToothDepth);
		SetVerticesDirty();
	}

	private void Update()
	{
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_chompClock += dt;

		if (m_visible && PointerPressed()) Chomp();

		if (m_hideAfterChomp && m_chompClock >= closeTime + holdTime)
		{
			m_hideAfterChomp = false;
			m_visible = false;
		}

		m_show = Mathf.MoveTowards(m_show, m_visible ? 1f : 0f, dt * 4f);
		if (m_bg != null)
		{
			Color bg = backgroundColor;
			bg.a = m_show;
			m_bg.color = bg;
		}
		SetVerticesDirty();
	}

	// 0 = jaws open, 1 = jaws shut. Overshoots below 0 on release for a bounce.
	private float ChompValue()
	{
		if (m_chompClock < closeTime)
		{
			float k = m_chompClock / closeTime;
			return k * k * k;
		}
		if (m_chompClock < closeTime + holdTime) return 1f;

		float r = (m_chompClock - closeTime - holdTime) / openTime;
		return 1f - UITween.EaseOutBack(r, 2.2f);
	}

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();

		if (m_show <= 0.001f) return;

		Rect r = rectTransform.rect;
		float chomp = ChompValue();
		float closed = Mathf.Max(0f, chomp);
		float depth = r.height * toothDepth;
		float body = r.height * thickness;
		float travel = (body + depth) * m_show;
		float time = Time.unscaledTime;

		float period = r.width / Mathf.Max(3, teethCount);
		float sway = Mathf.Sin(time * swaySpeed) * swayTeeth * period;
		float swayBottom = Mathf.Lerp(-sway, sway, Mathf.Clamp01(chomp * 1.5f));

		float centre = r.center.y;
		float topTip = Mathf.Lerp(r.yMax - travel, centre - depth * 0.5f, closed * chompAmount);
		float bottomTip = Mathf.Lerp(r.yMin + travel, centre + depth * 0.5f, closed * chompAmount);

		DrawBar(vh, r, true, topTip, depth, period, sway, time);
		DrawBar(vh, r, false, bottomTip, depth, period, swayBottom, time);
	}

	private void DrawBar(VertexHelper vh, Rect r, bool top, float tipY, float depth, float period, float offset, float time)
	{
		float s = top ? 1f : -1f;
		float half = period * 0.5f;
		float outerY = top ? r.yMax + 4f : r.yMin - 4f;
		float stripe = depth * accentStripe;
		float startX = r.xMin - period + Mathf.Repeat(offset, period);
		int points = Mathf.CeilToInt((r.width + period * 2f) / half) + 1;
		float colorShift = top ? 0f : 0.25f;

		var quad = new UIVertex[4];
		for (int k = 0; k < points - 1; k++)
		{
			float x0 = startX + k * half;
			float x1 = x0 + half;

			bool tip0 = top ? (k % 2 == 0) : (k % 2 != 0);
			float y0 = tip0 ? tipY : tipY + s * depth;
			float y1 = tip0 ? tipY + s * depth : tipY;

			Color bright0 = Sample(x0, r, time, colorShift);
			Color bright1 = Sample(x1, r, time, colorShift);
			Color dark0 = bright0 * 0.4f;
			Color dark1 = bright1 * 0.4f;
			dark0.a = dark1.a = 1f;

			// Body, dark at the screen edge, bright at the teeth.
			quad[0] = V(x0, outerY, dark0);
			quad[1] = V(x0, y0, bright0);
			quad[2] = V(x1, y1, bright1);
			quad[3] = V(x1, outerY, dark1);
			vh.AddUIVertexQuad(quad);

			// Accent stripe riding the zigzag edge in the opposite palette phase.
			Color a0 = Sample(x0, r, time, colorShift + 1f);
			Color a1 = Sample(x1, r, time, colorShift + 1f);
			quad[0] = V(x0, y0, a0);
			quad[1] = V(x0, y0 + s * stripe, a0);
			quad[2] = V(x1, y1 + s * stripe, a1);
			quad[3] = V(x1, y1, a1);
			vh.AddUIVertexQuad(quad);
		}
	}

	private static UIVertex V(float x, float y, Color color)
	{
		var v = UIVertex.simpleVert;
		v.position = new Vector3(x, y, 0f);
		v.color = color;
		return v;
	}

private Color Sample(float x, Rect r, float time, float shift)
	{
		float wave = 0.5f + 0.5f * Mathf.Sin((x - r.xMin) / Mathf.Max(1f, r.width) * 6.2832f * 2f + time * shimmerSpeed + shift * 6.2832f);
		Color c = shift >= 0.75f
			? Color.Lerp(accentColor * 0.9f, accentColor, wave)
			: Color.Lerp(borderColor * 0.85f, borderColor * 1.1f, wave);
		c.a = 1f;
		return c;
	}

// True only when the background was pressed: clicks that land on a button
	// (or anything else clickable, like a map card) are ignored.
	private static bool PointerPressed()
	{
		bool pressed = false;
		Vector2 position = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
		var mouse = UnityEngine.InputSystem.Mouse.current;
		if (mouse != null && mouse.leftButton.wasPressedThisFrame)
		{
			pressed = true;
			position = mouse.position.ReadValue();
		}
		var touch = UnityEngine.InputSystem.Touchscreen.current;
		if (!pressed && touch != null && touch.primaryTouch.press.wasPressedThisFrame)
		{
			pressed = true;
			position = touch.primaryTouch.position.ReadValue();
		}
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
		if (!pressed && Input.GetMouseButtonDown(0))
		{
			pressed = true;
			position = Input.mousePosition;
		}
#endif
		if (!pressed) return false;
		for (int i = 0; i < s_interactiveTests.Count; i++)
		{
			if (s_interactiveTests[i] != null && s_interactiveTests[i](position)) return false;
		}
		if (EventSystem.current == null) return true;

		var data = new PointerEventData(EventSystem.current) { position = position };
		var hits = new List<RaycastResult>();
		EventSystem.current.RaycastAll(data, hits);
		if (hits.Count == 0) return true;

		GameObject top = hits[0].gameObject;
		GameObject click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
		GameObject down = ExecuteEvents.GetEventHandler<IPointerDownHandler>(top);
		// Swipe-only surfaces are tagged ChompPassthrough and count as background.
		return (click == null || click.GetComponent<ChompPassthrough>() != null)
			&& (down == null || down.GetComponent<ChompPassthrough>() != null);
	}
}
