using UnityEngine;

/// <summary>
/// Pooled arcing goo glob thrown by Glop. Glop gives it a launch velocity that makes it land on the player's feet after a fixed
/// flight time. It moves under gravity itself (no Rigidbody2D needed), hurts the player on contact (the shield blocks it),
/// and on any landing or hit it leaves a GooPuddle.
/// </summary>
public class GlopProjectile : PoolObject
{
	private const int damage = 8; //Damage to the player
	private const float knockbackForce = 5f; //Knockback strength
	private const float hitRadius = 0.25f; //Contact radius
	private const float maxLifetime = 4f; //Safety despawn time

	[Header("References")]
	[Tooltip("Layers that stop the glob (ground and walls).")]
	[SerializeField] private LayerMask groundMask;
	[Tooltip("Puddle prefab left behind. Must have a GooPuddle component.")]
	[SerializeField] private GameObject puddlePrefab;

	[Header("Flight")]
	[Tooltip("Multiplies Physics2D gravity. Glop reads this to aim the throw.")]
	[SerializeField] private float gravityScale = 1f;

	private Vector2 m_velocity;
	private float m_despawnTime;
	private bool m_flying;

	/// <summary>Gravity scale used by the arc, so the thrower can aim it.</summary>
	public float GravityScale => gravityScale;

	public override void OnObjectReuse()
	{
		m_flying = false;
		m_despawnTime = Time.time + maxLifetime;
	}

	/// <summary>Starts the flight with the given launch velocity.</summary>
	public void Launch(Vector2 velocity)
	{
		m_velocity = velocity;
		m_flying = true;
		m_despawnTime = Time.time + maxLifetime;
	}

	private void FixedUpdate()
	{
		if (!m_flying) return;

		m_velocity.y += Physics2D.gravity.y * gravityScale * Time.fixedDeltaTime;

		Vector2 from = transform.position;
		Vector2 step = m_velocity * Time.fixedDeltaTime;
		float distance = step.magnitude;

		// Player first, so a hit at the same moment as the ground still counts.
		foreach (var hit in Physics2D.OverlapCircleAll(from + step, hitRadius))
		{
			if (!hit.CompareTag("Player")) continue;

			var damageable = hit.GetComponentInParent<IDamageable>();
			if (damageable != null)
				damageable.TakeDamage(new DamageInfo(damage, m_velocity.normalized * knockbackForce, isProjectile: true));

			Splat(from + step);
			return;
		}

		RaycastHit2D wall = Physics2D.CircleCast(from, hitRadius, step.normalized, distance, groundMask);
		if (wall.collider != null)
		{
			Splat(wall.point);
			return;
		}

		transform.position = from + step;

		if (Time.time >= m_despawnTime) Despawn();
	}

	private void Splat(Vector2 point)
	{
		if (puddlePrefab != null && PoolManager.instance != null)
		{
			// Drop the puddle on the floor under the impact so it never floats mid-air.
			RaycastHit2D floor = Physics2D.Raycast(point + Vector2.up * 0.3f, Vector2.down, 2f, groundMask);
			Vector2 puddlePos = floor.collider != null ? floor.point : point;
			PoolManager.instance.ReuseObject(puddlePrefab, puddlePos, Quaternion.identity);
		}

		Despawn();
	}

	private void Despawn()
	{
		m_flying = false;
		gameObject.SetActive(false);
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.magenta;
		Gizmos.DrawWireSphere(transform.position, hitRadius);
	}
}
