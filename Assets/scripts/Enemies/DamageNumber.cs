using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Floating damage number (pooled TextMesh, no TextMeshPro / prefab needed).
/// Call DamageNumber.Spawn(...) — EnemyBase does it for you on every hit.
/// </summary>
public class DamageNumber : MonoBehaviour
{
	private const float Lifetime = 0.8f; //Lifetime
	private const float RiseHeight = 1.0f; //Rise height
	private const float DriftX = 0.5f; //Drift x
	private const float BaseCharacterSize = 0.06f; //Base character size
	private const int SortingOrder = 200; //Sorting order

	private static readonly Stack<DamageNumber> s_pool = new Stack<DamageNumber>();
	private static Font s_font;

	private TextMesh m_text;
	private float m_age;
	private float m_size;
	private float m_drift;
	private Vector3 m_start;
	private Color m_color;

	public static void Spawn(Vector3 position, int amount, Color color, float size = 1f)
	{
		DamageNumber n = null;
		while (s_pool.Count > 0 && n == null)
			n = s_pool.Pop(); // skips instances destroyed by a scene reload

		if (n == null) n = Create();
		n.Begin(position, amount, color, size);
	}

	private static DamageNumber Create()
	{
		if (s_font == null)
		{
			s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
			if (s_font == null) s_font = Font.CreateDynamicFontFromOSFont("Arial", 64);
		}

		var go = new GameObject("DamageNumber");
		var n = go.AddComponent<DamageNumber>();

		n.m_text = go.AddComponent<TextMesh>();
		n.m_text.font = s_font;
		n.m_text.fontSize = 64;
		n.m_text.fontStyle = FontStyle.Bold;
		n.m_text.anchor = TextAnchor.MiddleCenter;
		n.m_text.alignment = TextAlignment.Center;

		var r = go.GetComponent<MeshRenderer>();
		r.sharedMaterial = s_font.material;
		r.sortingOrder = SortingOrder;
		return n;
	}

	private void Begin(Vector3 position, int amount, Color color, float size)
	{
		m_age = 0f;
		m_size = size;
		m_color = color;
		m_start = position;
		m_drift = Random.Range(-DriftX, DriftX);

		m_text.text = amount.ToString();
		m_text.characterSize = BaseCharacterSize;
		m_text.color = color;

		transform.position = position;
		transform.localScale = Vector3.zero;
		gameObject.SetActive(true);
	}

	private void Update()
	{
		m_age += Time.deltaTime;
		float t = m_age / Lifetime;

		if (t >= 1f)
		{
			gameObject.SetActive(false);
			s_pool.Push(this);
			return;
		}

		// Rises fast then slows down (ease-out), drifting a little sideways.
		float ease = 1f - (1f - t) * (1f - t);
		transform.position = m_start + new Vector3(m_drift * t, RiseHeight * ease, 0f);

		// Pops big on spawn, settles to normal size.
		float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.3f, t / 0.15f) : Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((t - 0.15f) / 0.25f));
		transform.localScale = Vector3.one * (pop * m_size);

		// Fades out over the last 40%.
		Color c = m_color;
		c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
		m_text.color = c;
	}
}
