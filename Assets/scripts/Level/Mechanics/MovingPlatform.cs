using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kinematic platform that glides from where it is placed to "travel" away from there and back, pausing at both ends.
/// The player standing on top is carried along. The path is drawn as a cyan line in the Scene view.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
	[Tooltip("Offset from the placed position to the far end of the path.")]
	[SerializeField] private Vector2 travel = new Vector2(8f, 0f);
	[SerializeField] private float speed = 3f; //Units per second
	[SerializeField] private float pauseAtEnds = 0.8f;
	[Tooltip("Start this far along the path (0 to 1) so neighbouring platforms don't move in step.")]
	[SerializeField, Range(0f, 1f)] private float startProgress;
	[SerializeField] private string playerTag = "Player";

	private const float standingTolerance = 0.35f; //How far below the top edge a rider's feet may be and still count as standing on it

	private Rigidbody2D m_rb;
	private Collider2D m_col;
	private Vector2 m_origin;
	private float m_progress;
	private int m_direction = 1;
	private float m_pauseUntil;
	private readonly HashSet<Rigidbody2D> m_riders = new HashSet<Rigidbody2D>();

	private void Awake()
	{
		m_rb = GetComponent<Rigidbody2D>();
		m_rb.bodyType = RigidbodyType2D.Kinematic;
		m_rb.interpolation = RigidbodyInterpolation2D.Interpolate;
		m_col = GetComponentInChildren<Collider2D>();

		m_origin = transform.position;
		m_progress = startProgress;
		transform.position = m_origin + travel * Mathf.SmoothStep(0f, 1f, m_progress);
	}

	private void OnDisable()
	{
		m_riders.Clear();
	}

	private void FixedUpdate()
	{
		float length = travel.magnitude;
		if (length < 0.001f || Time.time < m_pauseUntil) return;

		m_progress += m_direction * speed * Time.fixedDeltaTime / length;
		if (m_progress >= 1f || m_progress <= 0f)
		{
			m_progress = Mathf.Clamp01(m_progress);
			m_direction = -m_direction;
			m_pauseUntil = Time.time + pauseAtEnds;
		}

		Vector2 target = m_origin + travel * Mathf.SmoothStep(0f, 1f, m_progress);
		Vector2 delta = target - m_rb.position;
		m_rb.MovePosition(target);

		m_riders.RemoveWhere(r => r == null);
		foreach (Rigidbody2D rider in m_riders)
			rider.position += delta;
	}

	private void OnCollisionStay2D(Collision2D collision)
	{
		Rigidbody2D body = collision.rigidbody;
		if (body == null || !body.CompareTag(playerTag) || m_col == null) return;

		bool onTop = collision.collider.bounds.min.y >= m_col.bounds.max.y - standingTolerance;
		if (onTop) m_riders.Add(body);
		else m_riders.Remove(body);
	}

	private void OnCollisionExit2D(Collision2D collision)
	{
		if (collision.rigidbody != null) m_riders.Remove(collision.rigidbody);
	}

	private void OnDrawGizmosSelected()
	{
		Vector3 start = Application.isPlaying ? (Vector3)m_origin : transform.position;
		Gizmos.color = Color.cyan;
		Gizmos.DrawLine(start, start + (Vector3)travel);
		Gizmos.DrawWireSphere(start + (Vector3)travel, 0.3f);
	}
}
