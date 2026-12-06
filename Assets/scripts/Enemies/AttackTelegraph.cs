using System.Collections;
using UnityEngine;

/// <summary>
/// Circle-outline "attack incoming" indicator. Starts big, shrinks down to small over the
/// windup time, then disappears — the attack lands the moment it vanishes.
/// Built entirely from a LineRenderer at runtime, so there is nothing to set up in the editor.
/// EnemyBase creates one automatically as a child of each enemy.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class AttackTelegraph : MonoBehaviour
{
	private const int Segments = 48; //Segments

	private static Material s_lineMaterial;

	private LineRenderer m_line;
	private Coroutine m_routine;
	private Color m_color;

	public static AttackTelegraph Create(Transform parent, Vector2 localOffset, Color color, float lineWidth)
	{
		var go = new GameObject("AttackTelegraph");
		go.transform.SetParent(parent, false);
		go.transform.localPosition = localOffset;

		var telegraph = go.AddComponent<AttackTelegraph>();
		telegraph.Init(color, lineWidth);
		return telegraph;
	}

	/// <summary>Prepares the ring (colour, width, material). EnemyBase calls this on a telegraph child that already exists in the prefab.</summary>
	public void Init(Color color, float lineWidth, bool keepAssignedMaterial = false)
	{
		m_color = color;
		m_line = GetComponent<LineRenderer>();

		if (s_lineMaterial == null)
			s_lineMaterial = new Material(Shader.Find("Sprites/Default"));

		if (!keepAssignedMaterial || m_line.sharedMaterial == null) m_line.sharedMaterial = s_lineMaterial;
		m_line.useWorldSpace = true; // so the parent flipping its scale never mirrors/distorts the ring
		m_line.loop = true;
		m_line.positionCount = Segments;
		m_line.widthMultiplier = lineWidth;
		m_line.sortingOrder = 100;
		m_line.numCapVertices = 0;
		m_line.enabled = false;
	}

	/// <summary>Shrinks the ring from startRadius to endRadius over duration, then hides it.</summary>
	public void Play(float duration, float startRadius, float endRadius)
	{
		Cancel();
		m_routine = StartCoroutine(PlayRoutine(Mathf.Max(0.01f, duration), startRadius, endRadius));
	}

	public void Cancel()
	{
		if (m_routine != null)
		{
			StopCoroutine(m_routine);
			m_routine = null;
		}

		if (m_line != null) m_line.enabled = false;
	}

	private IEnumerator PlayRoutine(float duration, float startRadius, float endRadius)
	{
		m_line.enabled = true;

		float t = 0f;
		while (t < 1f)
		{
			t += Time.deltaTime / duration;
			float k = Mathf.Clamp01(t);

			// Ring gets more opaque as the attack gets closer.
			Color c = m_color;
			c.a = Mathf.Lerp(0.35f, 1f, k) * m_color.a;
			m_line.startColor = c;
			m_line.endColor = c;

			DrawCircle(Mathf.Lerp(startRadius, endRadius, k));
			yield return null;
		}

		m_line.enabled = false;
		m_routine = null;
	}

	private void DrawCircle(float radius)
	{
		Vector3 center = transform.position;
		for (int i = 0; i < Segments; i++)
		{
			float angle = (i / (float)Segments) * Mathf.PI * 2f;
			m_line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
		}
	}
}
