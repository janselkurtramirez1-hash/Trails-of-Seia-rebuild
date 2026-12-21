using UnityEngine;

/// <summary>
/// Appears and disappears on a fixed rhythm. It blinks for a moment before it vanishes, so the player can read it.
/// Use "phaseSeconds" to shift neighbouring platforms against each other.
/// </summary>
public class TimedPlatform : MonoBehaviour
{
	[SerializeField] private float solidTime = 1.5f;
	[SerializeField] private float goneTime = 1.5f;
	[SerializeField] private float warnTime = 0.5f;
	[SerializeField] private float phaseSeconds;

	private const float blinkRate = 40f; //Blink speed while the warning is showing
	private const float blinkDimAlpha = 0.35f;

	public bool IsActive => m_active;

	private Collider2D[] m_colliders;
	private SpriteRenderer[] m_sprites;
	private Color[] m_baseColors;
	private Vector3 m_baseScale;
	private float m_popTimer;
	private bool m_solid = true;
	private bool m_active = true;
	private float m_activatedAt;

	private void Awake()
	{
		m_colliders = GetComponentsInChildren<Collider2D>();
		m_sprites = GetComponentsInChildren<SpriteRenderer>();
		m_baseColors = new Color[m_sprites.Length];
		for (int i = 0; i < m_sprites.Length; i++) m_baseColors[i] = m_sprites[i].color;
		m_baseScale = transform.localScale;
	}

	/// <summary>Pauses or resumes the blink cycle (used by PlatformSummonPlatform while waiting to be summoned).</summary>
	public void SetDormant(bool dormant)
	{
		m_active = !dormant;
	}

	/// <summary>Starts the blink cycle fresh so the platform stays solid immediately after being summoned.</summary>
	public void Activate()
	{
		m_solid = true;
		m_activatedAt = Time.time;
		m_active = true;
		Apply(true, false);
	}

	private void OnDisable()
	{
		if (m_colliders == null) return;

		Apply(true, false);
	}

	private void Update()
	{
		if (!m_active) return;

		float cycle = Mathf.Max(0.01f, solidTime + goneTime);
		float t = Mathf.Repeat((Time.time - m_activatedAt) + phaseSeconds, cycle);

		bool solid = t < solidTime;
		bool warning = solid && t > solidTime - warnTime;
		Apply(solid, warning);
	}

	private void Apply(bool solid, bool warning)
	{
		if (solid != m_solid)
		{
			m_solid = solid;
			foreach (Collider2D col in m_colliders) col.enabled = solid;
			foreach (SpriteRenderer sprite in m_sprites) sprite.enabled = solid;
			if (solid) m_popTimer = 0.22f;
			else transform.localScale = m_baseScale;
		}

		if (!solid) return;

		// Crisp flash & scale pop-in when reappearing!
		float popFlash = 0f;
		if (m_popTimer > 0f)
		{
			m_popTimer = Mathf.Max(0f, m_popTimer - Time.deltaTime);
			float u = 1f - (m_popTimer / 0.22f);
			float s = Mathf.Lerp(0.72f, 1f, 1f - (1f - u) * (1f - u)) + Mathf.Sin(u * Mathf.PI) * 0.12f;
			transform.localScale = m_baseScale * s;
			popFlash = (1f - u) * 0.7f;
		}
		else
		{
			transform.localScale = m_baseScale;
		}

		bool dim = warning && Mathf.Sin(Time.time * blinkRate) > 0f;
		for (int i = 0; i < m_sprites.Length; i++)
		{
			Color c = Color.Lerp(m_baseColors[i], Color.white, popFlash);
			c.a = m_baseColors[i].a;
			if (dim) c.a *= blinkDimAlpha;
			m_sprites[i].color = c;
		}
	}
}
