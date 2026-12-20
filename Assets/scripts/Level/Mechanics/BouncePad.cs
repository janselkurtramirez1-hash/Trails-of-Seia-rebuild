using System.Collections;
using UnityEngine;

/// <summary>Launches the player upward when they land on it from above. Needs a solid Collider2D.</summary>
public class BouncePad : MonoBehaviour
{
	[SerializeField] private float bounceSpeed = 24f; //Upward speed given to the player
	[SerializeField] private string playerTag = "Player";

	private const float standingTolerance = 0.3f; //How far below the top edge the player's feet may be and still count as landing on it
	private const float squashDuration = 0.18f;
	private const float squashScale = 0.7f;

	private Collider2D m_col;
	private Vector3 m_baseScale;
	private Coroutine m_squash;

	private void Awake()
	{
		m_col = GetComponentInChildren<Collider2D>();
		m_baseScale = transform.localScale;
	}

	private void OnDisable()
	{
		transform.localScale = m_baseScale;
		m_squash = null;
	}

	private void OnCollisionEnter2D(Collision2D collision)
	{
		Rigidbody2D body = collision.rigidbody;
		if (body == null || !body.CompareTag(playerTag) || m_col == null) return;
		if (collision.collider.bounds.min.y < m_col.bounds.max.y - standingTolerance) return;

		Vector2 velocity = body.linearVelocity;
		velocity.y = bounceSpeed;
		body.linearVelocity = velocity;

		if (m_squash != null) StopCoroutine(m_squash);
		m_squash = StartCoroutine(Squash());
	}

	private IEnumerator Squash()
	{
		for (float t = 0f; t < squashDuration; t += Time.deltaTime)
		{
			float k = Mathf.Sin(t / squashDuration * Mathf.PI);
			transform.localScale = new Vector3(m_baseScale.x, Mathf.Lerp(m_baseScale.y, m_baseScale.y * squashScale, k), m_baseScale.z);
			yield return null;
		}

		transform.localScale = m_baseScale;
		m_squash = null;
	}
}
