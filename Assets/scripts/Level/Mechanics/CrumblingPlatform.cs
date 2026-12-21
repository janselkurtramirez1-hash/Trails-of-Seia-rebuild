using System.Collections;
using UnityEngine;

/// <summary>
/// Shakes for a moment after the player lands on it, then falls away, and comes back after a few seconds.
/// Needs a solid (non-trigger) Collider2D on it or on a child.
/// </summary>
public class CrumblingPlatform : MonoBehaviour
{
	[SerializeField] private float crumbleDelay = 0.6f;
	[SerializeField] private float respawnDelay = 3f;
	[SerializeField] private float shakeAmount = 0.06f;
	[SerializeField] private string playerTag = "Player";

	private const float standingTolerance = 0.35f; //How far below the top edge the player's feet may be and still count as landing on it

	private Collider2D[] m_colliders;
	private Renderer[] m_renderers;
	private Vector3 m_home;
	private Vector3 m_baseScale;
	private bool m_crumbling;

	private static Material s_fxMat;

	private void Awake()
	{
		m_colliders = GetComponentsInChildren<Collider2D>();
		m_renderers = GetComponentsInChildren<Renderer>();
		m_home = transform.position;
		m_baseScale = transform.localScale;
	}

	/// <summary>Updates the respawn/shake anchor position (used by PlatformSummonPlatform so it never anchors at the sunk pit position).</summary>
	public void SetHomePosition(Vector3 home)
	{
		m_home = home;
	}

	private void OnDisable()
	{
		if (m_colliders == null) return;

		transform.position = m_home;
		transform.localScale = m_baseScale;
		SetSolid(true);
		m_crumbling = false;
	}

	private void OnCollisionEnter2D(Collision2D collision)
	{
		if (m_crumbling || m_colliders.Length == 0) return;

		Rigidbody2D body = collision.rigidbody;
		if (body == null || !body.CompareTag(playerTag)) return;
		if (collision.collider.bounds.min.y < m_colliders[0].bounds.max.y - standingTolerance) return;

		StartCoroutine(Crumble());
	}

	private IEnumerator Crumble()
	{
		m_crumbling = true;

		for (float t = 0f; t < crumbleDelay; t += Time.deltaTime)
		{
			float p = Mathf.Clamp01(t / Mathf.Max(0.01f, crumbleDelay));
			float amp = shakeAmount * (0.6f + 1.1f * p);
			transform.position = m_home + new Vector3(Random.Range(-1f, 1f) * amp, Random.Range(-0.25f, 0.25f) * amp, 0f);
			yield return null;
		}

		transform.position = m_home;
		SpawnRubbleBurst();
		Sfx.Play("platform_crumble", 0.5f, 0.08f);
		SetSolid(false);
		yield return new WaitForSeconds(respawnDelay);

		transform.localScale = m_baseScale * 0.4f;
		SetSolid(true);

		// Crisp elastic pop-in on respawn.
		float rt = 0f;
		const float rDur = 0.22f;
		while (rt < rDur)
		{
			rt += Time.deltaTime;
			float u = Mathf.Clamp01(rt / rDur);
			float s = Mathf.Lerp(0.4f, 1f, 1f - (1f - u) * (1f - u)) + Mathf.Sin(u * Mathf.PI) * 0.14f;
			transform.localScale = m_baseScale * s;
			yield return null;
		}
		transform.localScale = m_baseScale;
		m_crumbling = false;
	}

	private void SpawnRubbleBurst()
	{
		var go = new GameObject("PlatformRubble");
		go.transform.position = m_home + Vector3.down * 0.2f;
		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.25f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.5f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
		main.gravityModifier = 2.0f;
		main.startColor = new Color(0.56f, 0.42f, 0.58f, 0.95f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;
		var em = ps.emission;
		em.rateOverTime = 0f;
		em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
		var sh = ps.shape;
		sh.shapeType = ParticleSystemShapeType.Box;
		sh.scale = new Vector3(2.8f, 0.3f, 0.1f);
		var col = ps.colorOverLifetime;
		col.enabled = true;
		var g = new Gradient();
		g.SetKeys(
			new[] { new GradientColorKey(new Color(0.9f, 0.72f, 0.8f), 0f), new GradientColorKey(new Color(0.32f, 0.22f, 0.38f), 1f) },
			new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = g;
		var r = ps.GetComponent<ParticleSystemRenderer>();
		if (s_fxMat == null)
		{
			Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
			if (s == null) s = Shader.Find("Sprites/Default");
			s_fxMat = new Material(s);
		}
		r.sharedMaterial = s_fxMat;
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 3;
		ps.Play();
	}

	private void SetSolid(bool solid)
	{
		foreach (Collider2D col in m_colliders) col.enabled = solid;
		foreach (Renderer rend in m_renderers) rend.enabled = solid;
	}
}
