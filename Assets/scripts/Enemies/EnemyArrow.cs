using UnityEngine;

/// <summary>
/// Arrow fired by RangerEnemy. Pooled via PoolManager (extends PoolObject).
/// Prefab setup: sprite facing RIGHT + Collider2D (Is Trigger) + this script.
/// Flies along its own right vector, so the ranger just rotates it before spawning.
/// Damage is flagged isProjectile so your ShieldSkill can block it.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class EnemyArrow : PoolObject
{
	private const float speed = 10f; //Speed
	private const float lifetime = 3f; //Lifetime
	private const int damage = 8; //Damage
	private const float knockbackForce = 6f; //Knockback force
	[SerializeField] private string playerTag = "Player";
	[Tooltip("Layers that stop the arrow (ground / walls).")]
	[SerializeField] private LayerMask obstacleLayer;

	private float m_timer;

	public override void OnObjectReuse()
	{
		m_timer = lifetime;
	}

	private void Update()
	{
		transform.position += transform.right * speed * Time.deltaTime;

		m_timer -= Time.deltaTime;
		if (m_timer <= 0f)
			gameObject.SetActive(false);
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		// Arrows never interact with enemies (including the ranger that fired it).
		if (other.GetComponentInParent<EnemyBase>() != null) return;

		if (other.CompareTag(playerTag))
		{
			var damageable = other.GetComponentInParent<IDamageable>();
			damageable?.TakeDamage(new DamageInfo(damage, (Vector2)transform.right * knockbackForce, isProjectile: true));
			gameObject.SetActive(false);
			return;
		}

		if (((1 << other.gameObject.layer) & obstacleLayer) != 0)
			gameObject.SetActive(false);
	}
}
