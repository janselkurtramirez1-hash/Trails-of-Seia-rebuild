using UnityEngine;

/// <summary>
/// Put this on the Player. It remembers the last SAFE spot the player stood on (solid ground under both
/// sides of the feet, so never the very edge of a ledge). When a PitZone calls Fall(), the player takes
/// damage and is put back on that spot. If the damage kills them, PlayerDeath shows Game Over instead.
/// No UI: your health bar updates through PlayerHealth.OnHealthChanged.
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerHealth))]
public class PitRespawn : MonoBehaviour
{
	private const float edgeMargin = 0.35f; //Edge margin
	private const float probeDepth = 0.6f; //Probe depth

	[Header("On death")]
	[Tooltip("If the pit damage kills the player, stop the body so it doesn't keep falling.")]
	[SerializeField] private bool freezeOnDeath = true;

	/// <summary>Raised after the player was put back on the ledge (hook your own effects / sounds here).</summary>
	public System.Action OnRespawned;

	private PlayerController m_controller;
	private PlayerHealth m_health;
	private Rigidbody2D m_rb;
	private Vector2 m_safePos;
	private float m_nextFallAllowed;

	private void Awake()
	{
		m_controller = GetComponent<PlayerController>();
		m_health = GetComponent<PlayerHealth>();
		m_rb = GetComponent<Rigidbody2D>();
		m_safePos = m_rb.position;
	}

	private void FixedUpdate()
	{
		if (m_health.IsDead || !m_controller.isGrounded) return;

		Transform gc = m_controller.GroundCheck;
		Vector2 origin = (gc != null ? (Vector2)gc.position : m_rb.position) + Vector2.up * 0.2f;
		LayerMask mask = m_controller.GroundMask;

		bool left = Physics2D.Raycast(origin + Vector2.left * edgeMargin, Vector2.down, probeDepth, mask);
		bool right = Physics2D.Raycast(origin + Vector2.right * edgeMargin, Vector2.down, probeDepth, mask);

		if (left && right)
			m_safePos = m_rb.position;
	}

	/// <summary>Called by PitZone.</summary>
	public void Fall(int damage)
	{
		if (m_health.IsDead || Time.time < m_nextFallAllowed) return;
		m_nextFallAllowed = Time.time + 0.2f;

		m_health.TakeEnvironmentDamage(damage);

		if (m_health.IsDead)
		{
			if (freezeOnDeath)
			{
				m_rb.linearVelocity = Vector2.zero;
				m_rb.simulated = false;
			}
			return; // PlayerDeath takes it from here
		}

		m_controller.isDashing = false;
		m_rb.linearVelocity = Vector2.zero;
		m_rb.position = m_safePos;
		transform.position = m_safePos;

		OnRespawned?.Invoke();
	}
}
