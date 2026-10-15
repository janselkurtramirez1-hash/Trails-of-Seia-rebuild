using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class GestureTrailDrawer : MonoBehaviour
{
	public float minPointDistance = 0.05f;

	[Header("Rendering")]
	[Tooltip("Must match (or sit above, in the Sorting Layers list under Project Settings) your tilemap's sorting layer, or the trail will render behind tiles regardless of Order In Layer.")]
	[SerializeField] private string sortingLayerName = "Default";
	[Tooltip("Higher draws on top of anything else in the same sorting layer — set above your tilemap renderers' order.")]
	[SerializeField] private int sortingOrder = 100;

	private LineRenderer m_line;
	private readonly List<Vector2> m_points = new List<Vector2>();
	private bool m_startSettled;

	private void Awake()
	{
		m_line = GetComponent<LineRenderer>();
		m_line.positionCount = 0;
		m_line.useWorldSpace = true;
		m_line.sortingLayerName = sortingLayerName;
		m_line.sortingOrder = sortingOrder;
	}

	public void BeginTrail(PenAimController aim)
	{
		m_points.Clear();
		m_line.positionCount = 0;
		gameObject.SetActive(true);
		m_startSettled = false;
		AddPoint(aim.AimWorldPosition);
	}

	public void AddPoint(Vector2 worldPos)
	{

		if (m_points.Count == 1 && !m_startSettled)
		{
			m_points[0] = worldPos;
			m_line.SetPosition(0, worldPos);
			m_startSettled = true;
			return;
		}

		if (m_points.Count > 0)
		{
			float dist = Vector2.Distance(m_points[m_points.Count - 1], worldPos);
			if (dist < minPointDistance) return;
		}

		m_points.Add(worldPos);
		m_line.positionCount = m_points.Count;
		m_line.SetPosition(m_points.Count - 1, worldPos);
	}

	public List<Vector2> EndTrail()
	{
		var result = new List<Vector2>(m_points);
		m_line.positionCount = 0;
		m_points.Clear();
		return result;
	}
}
