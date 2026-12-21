using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight UI graphic that draws a smooth, anti-aliased polyline with optional soft outer glow halo.
/// Used by PlatformSummonOverlay so rune guides and drawn strokes stay razor-sharp in Screen Space Overlay.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class RuneLineGraphic : MaskableGraphic
{
	[SerializeField] private float thickness = 10f;
	[SerializeField] private float glowMultiplier = 2.6f;
	[SerializeField, Range(0f, 1f)] private float glowAlpha = 0.28f;
	[SerializeField] private bool drawGlow = true;
	[SerializeField] private bool dashed;
	[SerializeField] private float dashLength = 26f;
	[SerializeField] private float gapLength = 18f;
	[SerializeField] private int capSegments = 6;

	private readonly List<Vector2> m_points = new List<Vector2>();

	public float Thickness
	{
		get => thickness;
		set { thickness = Mathf.Max(1f, value); SetVerticesDirty(); }
	}

	public bool DrawGlow
	{
		get => drawGlow;
		set { drawGlow = value; SetVerticesDirty(); }
	}

	public float GlowAlpha
	{
		get => glowAlpha;
		set { glowAlpha = Mathf.Clamp01(value); SetVerticesDirty(); }
	}

	public float GlowMultiplier
	{
		get => glowMultiplier;
		set { glowMultiplier = Mathf.Max(1f, value); SetVerticesDirty(); }
	}

	public bool Dashed
	{
		get => dashed;
		set { dashed = value; SetVerticesDirty(); }
	}

	public float DashLength
	{
		get => dashLength;
		set { dashLength = Mathf.Max(2f, value); SetVerticesDirty(); }
	}

	public float GapLength
	{
		get => gapLength;
		set { gapLength = Mathf.Max(2f, value); SetVerticesDirty(); }
	}

	public void SetPoints(IReadOnlyList<Vector2> points)
	{
		m_points.Clear();
		if (points != null)
		{
			for (int i = 0; i < points.Count; i++)
				m_points.Add(points[i]);
		}
		SetVerticesDirty();
	}

	public void ClearPoints()
	{
		m_points.Clear();
		SetVerticesDirty();
	}

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();
		if (m_points.Count < 2) return;

		if (drawGlow)
		{
			Color gc = color;
			gc.a *= glowAlpha;
			PopulateStroke(vh, thickness * glowMultiplier, gc);
		}

		PopulateStroke(vh, thickness, color);
	}

	private void PopulateStroke(VertexHelper vh, float width, Color col)
	{
		float halfW = width * 0.5f;
		Color32 c = col;

		if (dashed)
		{
			float period = dashLength + gapLength;
			float distAccum = 0f;
			for (int i = 0; i < m_points.Count - 1; i++)
			{
				Vector2 a = m_points[i];
				Vector2 b = m_points[i + 1];
				float segLen = Vector2.Distance(a, b);
				if (segLen < 0.001f) continue;

				Vector2 dir = (b - a) / segLen;
				float walked = 0f;
				while (walked < segLen)
				{
					float phase = Mathf.Repeat(distAccum + walked, period);
					if (phase < dashLength)
					{
						float remainDash = dashLength - phase;
						float step = Mathf.Min(remainDash, segLen - walked);
						Vector2 p0 = a + dir * walked;
						Vector2 p1 = a + dir * (walked + step);
						AddSegment(vh, p0, p1, halfW, c);
						walked += step;
					}
					else
					{
						float remainGap = period - phase;
						walked += Mathf.Min(remainGap, segLen - walked);
					}
				}
				distAccum += segLen;
			}
			return;
		}

		for (int i = 0; i < m_points.Count - 1; i++)
		{
			Vector2 a = m_points[i];
			Vector2 b = m_points[i + 1];
			if ((b - a).sqrMagnitude < 0.0001f) continue;
			AddSegment(vh, a, b, halfW, c);
		}
		AddCap(vh, m_points[0], halfW, c);
		AddCap(vh, m_points[m_points.Count - 1], halfW, c);
	}

	private void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float halfW, Color32 c)
	{
		Vector2 dir = (b - a).normalized;
		Vector2 n = new Vector2(-dir.y, dir.x) * halfW;

		int idx = vh.currentVertCount;
		vh.AddVert(a - n, c, Vector2.zero);
		vh.AddVert(a + n, c, Vector2.zero);
		vh.AddVert(b + n, c, Vector2.zero);
		vh.AddVert(b - n, c, Vector2.zero);

		vh.AddTriangle(idx, idx + 1, idx + 2);
		vh.AddTriangle(idx, idx + 2, idx + 3);
	}

	private void AddCap(VertexHelper vh, Vector2 center, float radius, Color32 c)
	{
		if (capSegments < 3) return;
		int centerIdx = vh.currentVertCount;
		vh.AddVert(center, c, Vector2.zero);
		for (int i = 0; i <= capSegments; i++)
		{
			float angle = (i / (float)capSegments) * Mathf.PI * 2f;
			Vector2 p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
			vh.AddVert(p, c, Vector2.zero);
			if (i > 0)
				vh.AddTriangle(centerIdx, centerIdx + i, centerIdx + i + 1);
		}
	}
}
