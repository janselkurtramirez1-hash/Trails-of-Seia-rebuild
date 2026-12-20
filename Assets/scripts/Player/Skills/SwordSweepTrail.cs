using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(200)] //Builds its mesh after SwordSkill (150) has pushed this frame's samples
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SwordSweepTrail : MonoBehaviour
{
	public enum Mode
	{
		Sweep,
		Streak
	}

	private struct Sample
	{
		public Vector3 a;
		public Vector3 b;
		public float time;
	}

	[SerializeField] private float sweepLifetime = 0.2f;
	[SerializeField] private float streakLifetime = 0.3f;
	[SerializeField] private float streakHalfWidth = 0.14f;
	[SerializeField] private Color headColor = new Color(1f, 0.35f, 0.85f, 0.9f);
	[SerializeField] private Color tailColor = new Color(0.55f, 0.2f, 1f, 0f);
	[SerializeField, Range(0f, 1f)] private float hiltAlpha = 0.3f;

	public float widthScale = 1f;

	private readonly List<Sample> m_samples = new List<Sample>(64);
	private readonly List<Vector3> m_vertices = new List<Vector3>(128);
	private readonly List<Color> m_colors = new List<Color>(128);
	private readonly List<int> m_triangles = new List<int>(384);

	private Mesh m_mesh;
	private MeshRenderer m_renderer;
	private Mode m_mode = Mode.Sweep;
	private bool m_hasMode;

	private float Lifetime => m_mode == Mode.Sweep ? sweepLifetime : streakLifetime;

	private void Awake()
	{
		m_mesh = new Mesh { name = "SwordSweepTrail" };
		m_mesh.MarkDynamic();
		GetComponent<MeshFilter>().sharedMesh = m_mesh;

		m_renderer = GetComponent<MeshRenderer>();
		m_renderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
		m_renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		m_renderer.receiveShadows = false;
	}

	private void OnDestroy()
	{
		if (m_mesh != null) Destroy(m_mesh);
		if (m_renderer != null && m_renderer.sharedMaterial != null) Destroy(m_renderer.sharedMaterial);
	}

	public void Configure(int sortingLayerId, int sortingOrder)
	{
		if (m_renderer == null) m_renderer = GetComponent<MeshRenderer>();
		m_renderer.sortingLayerID = sortingLayerId;
		m_renderer.sortingOrder = sortingOrder;
	}

	public void Clear()
	{
		m_samples.Clear();
		if (m_mesh != null) m_mesh.Clear();
	}

	public void Push(Mode mode, Vector2 a, Vector2 b)
	{
		if (!m_hasMode || m_mode != mode)
		{
			m_samples.Clear();
			m_mode = mode;
			m_hasMode = true;
		}

		Vector3 pa = a;
		Vector3 pb = b;

		if (mode == Mode.Streak)
		{
			Vector3 point = a;
			Vector3 perp = Vector3.zero;

			if (m_samples.Count > 0)
			{
				Sample last = m_samples[m_samples.Count - 1];
				Vector3 direction = point - (last.a + last.b) * 0.5f;
				if (direction.sqrMagnitude > 0.000001f)
				{
					direction.Normalize();
					perp = new Vector3(-direction.y, direction.x, 0f) * streakHalfWidth * widthScale;
				}
			}

			pa = point + perp;
			pb = point - perp;
		}

		m_samples.Add(new Sample { a = pa, b = pb, time = Time.time });
	}

	private void LateUpdate()
	{
		if (m_samples.Count == 0) return;

		float now = Time.time;
		float life = Mathf.Max(0.01f, Lifetime);

		int expired = 0;
		while (expired < m_samples.Count && now - m_samples[expired].time >= life) expired++;
		if (expired > 0) m_samples.RemoveRange(0, expired);

		if (m_samples.Count < 2)
		{
			m_mesh.Clear();
			return;
		}

		BuildMesh(now, life);
	}

	private void BuildMesh(float now, float life)
	{
		m_vertices.Clear();
		m_colors.Clear();
		m_triangles.Clear();

		bool sweep = m_mode == Mode.Sweep;

		for (int i = 0; i < m_samples.Count; i++)
		{
			Sample s = m_samples[i];
			float t = 1f - Mathf.Clamp01((now - s.time) / life);
			Color color = Color.Lerp(tailColor, headColor, t);
			color.a *= t;

			if (sweep)
			{
				Color hilt = color;
				hilt.a *= hiltAlpha;
				m_vertices.Add(s.a);
				m_colors.Add(hilt);
				m_vertices.Add(s.b);
				m_colors.Add(color);
			}
			else
			{
				Vector3 mid = (s.a + s.b) * 0.5f;
				Vector3 half = (s.a - s.b) * 0.5f * t;
				m_vertices.Add(mid + half);
				m_colors.Add(color);
				m_vertices.Add(mid - half);
				m_colors.Add(color);
			}
		}

		for (int i = 0; i < m_samples.Count - 1; i++)
		{
			int v = i * 2;
			m_triangles.Add(v);
			m_triangles.Add(v + 1);
			m_triangles.Add(v + 3);
			m_triangles.Add(v);
			m_triangles.Add(v + 3);
			m_triangles.Add(v + 2);
		}

		m_mesh.Clear();
		m_mesh.SetVertices(m_vertices);
		m_mesh.SetColors(m_colors);
		m_mesh.SetTriangles(m_triangles, 0);
		m_mesh.RecalculateBounds();
	}
}
