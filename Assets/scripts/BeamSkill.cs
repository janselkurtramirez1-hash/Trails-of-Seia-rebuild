using UnityEngine;

public class BeamSkill : MonoBehaviour
{
	[SerializeField] private Transform player;
	[Tooltip("Empty parent object (e.g. 'BeamPivot') that the beam sprite sits under as a CHILD, offset out to the side in the Editor — keep that offset roughly equal to originDistance below so what you see lines up with what actually deals damage. This pivot is what gets rotated/positioned — never the sprite directly.")]
	[SerializeField] private Transform pivot;
	[SerializeField] private float length = 6f;
	[SerializeField] private float width = 0.4f;
	[Tooltip("How far in front of the player the beam's DAMAGE AREA originates. Keep the beam sprite's local offset under the pivot matching this value.")]
	[SerializeField] private float originDistance = 0.6f;
	[SerializeField] private LayerMask enemyLayer;
	[SerializeField] private int damagePerTick = 4;
	[Tooltip("Terraria-style knockback strength — applied along the beam's current direction, pushing hit enemies away from the player.")]
	[SerializeField] private float knockbackForce = 4f;
	[SerializeField] private float tickInterval = 0.25f;
	[Tooltip("How long the beam stays up after casting.")]
	[SerializeField] private float activeDuration = 3f;

	public bool IsActive { get; private set; }

	private float m_activeTimer;
	private float m_tickTimer;
	private Vector2 m_direction = Vector2.right;

	private void Awake()
	{

		if (pivot != null)
			pivot.SetParent(null, true);
	}

	public void Activate(Vector2 aimDirection)
	{
		IsActive = true;
		m_activeTimer = activeDuration;
		m_tickTimer = 0f;
		if (aimDirection.sqrMagnitude > 0.0001f)
			m_direction = aimDirection.normalized;

		if (pivot != null) pivot.gameObject.SetActive(true);
		PositionVisual();
	}

	public void Deactivate()
	{
		IsActive = false;
		if (pivot != null) pivot.gameObject.SetActive(false);
	}

	public void SetAim(Vector2 aimDirection)
	{
		if (!IsActive) return;
		if (aimDirection.sqrMagnitude > 0.0001f)
			m_direction = aimDirection.normalized;
	}

	private void Update()
	{
		if (!IsActive) return;

		m_activeTimer -= Time.deltaTime;
		if (m_activeTimer <= 0f)
		{
			Deactivate();
			return;
		}

		PositionVisual();

		m_tickTimer -= Time.deltaTime;
		if (m_tickTimer <= 0f)
		{
			m_tickTimer = tickInterval;
			DamageEnemiesInBeam();
		}
	}

	private void PositionVisual()
	{
		if (pivot == null || player == null) return;

		float angle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		pivot.position = player.position;
		pivot.rotation = Quaternion.Euler(0f, 0f, angle);
	}

	private void DamageEnemiesInBeam()
	{

		float angle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		Vector2 origin = (Vector2)player.position + m_direction * originDistance;
		Vector2 center = origin + m_direction * (length / 2f);

		Collider2D[] hits = Physics2D.OverlapBoxAll(center, new Vector2(length, width), angle, enemyLayer);
		foreach (var hit in hits)
		{
			var damageable = hit.GetComponent<IDamageable>();
			damageable?.TakeDamage(new DamageInfo(damagePerTick, m_direction * knockbackForce, isProjectile: false));
		}
	}
}
