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
	private bool m_crumbling;

	private void Awake()
	{
		m_colliders = GetComponentsInChildren<Collider2D>();
		m_renderers = GetComponentsInChildren<Renderer>();
		m_home = transform.position;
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
			transform.position = m_home + new Vector3(Random.Range(-1f, 1f) * shakeAmount, 0f, 0f);
			yield return null;
		}

		transform.position = m_home;
SetSolid(false);
		yield return new WaitForSeconds(respawnDelay);

		SetSolid(true);
		m_crumbling = false;
	}

	private void SetSolid(bool solid)
	{
		foreach (Collider2D col in m_colliders) col.enabled = solid;
		foreach (Renderer rend in m_renderers) rend.enabled = solid;
	}
}
