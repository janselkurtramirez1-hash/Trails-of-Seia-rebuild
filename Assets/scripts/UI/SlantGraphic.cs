using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class SlantGraphic : MaskableGraphic
{
	[SerializeField] private float m_skew = 24f;
	[SerializeField] [Range(0.2f, 1f)] private float m_bottomShade = 0.78f;

	public float skew
	{
		get { return m_skew; }
		set
		{
			if (Mathf.Approximately(m_skew, value)) return;
			m_skew = value;
			SetVerticesDirty();
		}
	}

	public float bottomShade
	{
		get { return m_bottomShade; }
		set
		{
			if (Mathf.Approximately(m_bottomShade, value)) return;
			m_bottomShade = value;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();

		Rect r = rectTransform.rect;
		float half = m_skew * 0.5f;
		Color32 top = color;
		Color32 bottom = new Color(color.r * m_bottomShade, color.g * m_bottomShade, color.b * m_bottomShade, color.a);

		vh.AddVert(new Vector3(r.xMin - half, r.yMin), bottom, new Vector2(0f, 0f));
		vh.AddVert(new Vector3(r.xMin + half, r.yMax), top, new Vector2(0f, 1f));
		vh.AddVert(new Vector3(r.xMax + half, r.yMax), top, new Vector2(1f, 1f));
		vh.AddVert(new Vector3(r.xMax - half, r.yMin), bottom, new Vector2(1f, 0f));
		vh.AddTriangle(0, 1, 2);
		vh.AddTriangle(2, 3, 0);
	}
}
