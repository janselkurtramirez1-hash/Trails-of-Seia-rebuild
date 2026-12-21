using System.Collections;
using UnityEngine;

/// <summary>
/// A hanging hazard that trembles with falling dust crumbs when the player approaches,
/// then plummets under real gravity acceleration and slams into the ground with a rubble burst,
/// shockwave ring, camera shake, and brief hitstop. Respawns cleanly with a quick pop-in.
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class FallingHazard : MonoBehaviour
{
	private enum State { Hanging, Warning, Falling, Gone }

	[SerializeField] private float triggerRange = 5f; //Horizontal distance at which it starts to warn
	[SerializeField] private float warnTime = 0.7f;
	[SerializeField] private float fallSpeed = 14f; //Legacy fallback; treated as initial drop speed when gravity is used
	[SerializeField] private float gravity = 38f;
	[SerializeField] private float maxFallSpeed = 28f;
	[SerializeField] private int damage = 10;
	[SerializeField] private float resetDelay = 4f;
	[SerializeField] private LayerMask groundMask;
	[SerializeField] private string playerTag = "Player";

	private const float shakeAmount = 0.09f;

	private Collider2D m_col;
	private Renderer[] m_renderers;
	private PlayerController m_player;
	private Vector3 m_home;
	private Vector3 m_baseScale;
	private State m_state;
	private float m_warnStarted;
	private float m_currentFallSpeed;
	private float m_crumbTimer;

	private static Sprite s_discSprite;
	private static Sprite s_ringSprite;
	private static Material s_fxMat;

	private void Reset()
	{
		GetComponent<Collider2D>().isTrigger = true;
	}

	private void Awake()
	{
		m_col = GetComponent<Collider2D>();
		m_col.isTrigger = true;
		m_renderers = GetComponentsInChildren<Renderer>();
		m_home = transform.position;
		m_baseScale = transform.localScale;

		var body = GetComponent<Rigidbody2D>();
		body.bodyType = RigidbodyType2D.Kinematic;
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		transform.position = m_home;
		transform.localScale = m_baseScale;
		m_state = State.Hanging;
		SetVisible(true);
	}

	private void Update()
	{
		switch (m_state)
		{
			case State.Hanging:
				if (m_player == null) m_player = FindAnyObjectByType<PlayerController>();
				if (m_player != null && Mathf.Abs(m_player.transform.position.x - m_home.x) <= triggerRange)
				{
					m_state = State.Warning;
					m_warnStarted = Time.time;
					m_crumbTimer = 0f;
				}
				break;

			case State.Warning:
				float progress = Mathf.Clamp01((Time.time - m_warnStarted) / Mathf.Max(0.05f, warnTime));
				float amp = shakeAmount * (0.5f + 0.9f * progress);
				transform.position = m_home + new Vector3(Random.Range(-1f, 1f) * amp, Random.Range(-0.2f, 0.2f) * amp, 0f);

				m_crumbTimer -= Time.deltaTime;
				if (m_crumbTimer <= 0f)
				{
					m_crumbTimer = Mathf.Lerp(0.14f, 0.05f, progress);
					SpawnWarningCrumbs();
				}

				if (progress >= 1f)
				{
					transform.position = m_home;
					m_currentFallSpeed = Mathf.Max(2f, fallSpeed * 0.25f);
					m_state = State.Falling;
				}
				break;

			case State.Falling:
				m_currentFallSpeed = Mathf.Min(maxFallSpeed, m_currentFallSpeed + gravity * Time.deltaTime);
				transform.position += Vector3.down * m_currentFallSpeed * Time.deltaTime;
				break;
		}
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (m_state != State.Falling) return;

		if (other.CompareTag(playerTag))
		{
			PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
			if (health != null) health.TakeEnvironmentDamage(damage);
			SpawnSlamImpact(true);
			StartCoroutine(VanishThenReset());
			return;
		}

		if (((1 << other.gameObject.layer) & groundMask.value) != 0)
		{
			SpawnSlamImpact(false);
			StartCoroutine(VanishThenReset());
		}
	}

	private IEnumerator VanishThenReset()
	{
		m_state = State.Gone;
		SetVisible(false);

		yield return new WaitForSeconds(resetDelay);

		transform.position = m_home;
		transform.localScale = m_baseScale * 0.3f;
		SetVisible(true);

		// Quick elastic pop-in when re-hanging.
		float t = 0f;
		const float dur = 0.24f;
		while (t < dur)
		{
			t += Time.deltaTime;
			float u = Mathf.Clamp01(t / dur);
			float s = Mathf.Lerp(0.3f, 1f, 1f - (1f - u) * (1f - u)) + Mathf.Sin(u * Mathf.PI) * 0.14f;
			transform.localScale = m_baseScale * s;
			yield return null;
		}
		transform.localScale = m_baseScale;
		m_state = State.Hanging;
	}

	private void SpawnWarningCrumbs()
	{
		var go = new GameObject("HazardCrumb");
		go.transform.position = m_home + new Vector3(Random.Range(-0.8f, 0.8f), -0.55f, 0f);
		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.2f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
		main.gravityModifier = 1.8f;
		main.startColor = new Color(0.75f, 0.65f, 0.80f, 0.85f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;
		var em = ps.emission;
		em.rateOverTime = 0f;
		em.SetBursts(new[] { new ParticleSystem.Burst(0f, 3) });
		var sh = ps.shape;
		sh.shapeType = ParticleSystemShapeType.Box;
		sh.scale = new Vector3(0.9f, 0.1f, 0.05f);
		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetFxMat();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 2;
		ps.Play();
	}

	private void SpawnSlamImpact(bool hitPlayer)
	{
		Vector3 slamPos = m_col != null ? new Vector3(m_col.bounds.center.x, m_col.bounds.min.y, 0f) : transform.position;

		if (CameraFollow.Current != null)
			CameraFollow.Current.Shake(hitPlayer ? 0.28f : 0.22f, 0.18f);
		Hitstop.Trigger(hitPlayer ? 0.05f : 0.032f, 0.06f);
		Sfx.Play("hazard_crash", 0.55f, 0.08f);

		// Shockwave ring on impact.
		var ring = new GameObject("HazardSlamRing");
		ring.transform.position = slamPos;
		ring.transform.localScale = new Vector3(1.1f, 0.35f, 1f);
		var sr = ring.AddComponent<SpriteRenderer>();
		sr.sprite = GetRingSprite();
		sr.sharedMaterial = GetFxMat();
		sr.sortingLayerName = "Closer Objects";
		sr.sortingOrder = 3;
		sr.color = hitPlayer ? new Color(1f, 0.45f, 0.38f, 0.9f) : new Color(0.95f, 0.82f, 0.92f, 0.78f);
		ring.AddComponent<QuickRingFade>().Init(0.28f, new Vector3(4.2f, 1.15f, 1f));

		// Flying stone rubble & dust blast.
		var go = new GameObject("HazardSlamRubble");
		go.transform.position = slamPos + Vector3.up * 0.2f;
		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.25f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 10.5f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.40f);
		main.gravityModifier = 1.6f;
		main.startColor = new Color(0.55f, 0.44f, 0.60f, 0.95f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;
		var em = ps.emission;
		em.rateOverTime = 0f;
		em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
		var sh = ps.shape;
		sh.shapeType = ParticleSystemShapeType.Hemisphere;
		sh.radius = 0.6f;
		sh.rotation = new Vector3(-90f, 0f, 0f);
		var col = ps.colorOverLifetime;
		col.enabled = true;
		var g = new Gradient();
		g.SetKeys(
			new[] { new GradientColorKey(new Color(0.85f, 0.62f, 0.72f), 0f), new GradientColorKey(new Color(0.32f, 0.24f, 0.40f), 1f) },
			new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = g;
		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetFxMat();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 4;
		ps.Play();
	}

	private void SetVisible(bool visible)
	{
		if (m_col != null) m_col.enabled = visible;
		if (m_renderers == null) return;

		foreach (Renderer rend in m_renderers) rend.enabled = visible;
	}

	private class QuickRingFade : MonoBehaviour
	{
		private float m_dur, m_t;
		private Vector3 m_s0, m_s1;
		private SpriteRenderer m_sr;
		private Color m_c0;
		public void Init(float dur, Vector3 s1) { m_dur = dur; m_s0 = transform.localScale; m_s1 = s1; m_sr = GetComponent<SpriteRenderer>(); m_c0 = m_sr.color; }
		private void Update()
		{
			m_t += Time.deltaTime;
			float u = Mathf.Clamp01(m_t / m_dur);
			transform.localScale = Vector3.Lerp(m_s0, m_s1, 1f - (1f - u) * (1f - u));
			Color c = m_c0; c.a = m_c0.a * (1f - u); m_sr.color = c;
			if (u >= 1f) Destroy(gameObject);
		}
	}

	private static Material GetFxMat()
	{
		if (s_fxMat == null)
		{
			Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
			if (s == null) s = Shader.Find("Sprites/Default");
			s_fxMat = new Material(s);
		}
		return s_fxMat;
	}

	private static Sprite GetRingSprite()
	{
		if (s_ringSprite != null) return s_ringSprite;
		const int size = 64;
		var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		float r = (size - 1) * 0.5f;
		for (int y = 0; y < size; y++)
			for (int x = 0; x < size; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
				float band = 1f - Mathf.Clamp01(Mathf.Abs(d - 0.78f) / 0.16f);
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, band * band));
			}
		tex.Apply();
		s_ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		return s_ringSprite;
	}

	private void OnDrawGizmosSelected()
	{
		Vector3 home = Application.isPlaying ? m_home : transform.position;
		Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
		Gizmos.DrawLine(home + Vector3.left * triggerRange, home + Vector3.right * triggerRange);
	}
}
