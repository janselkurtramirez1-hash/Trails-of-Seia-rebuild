using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class EnergyBallProjectile : PoolObject
{
	[SerializeField] private float speed = 14f;
	[SerializeField] private float lifetime = 2f;
	[SerializeField] private int damage = 2;
	[Tooltip("Terraria-style knockback strength — applied along the projectile's travel direction on impact.")]
	[SerializeField] private float knockbackForce = 3f;
	[SerializeField] private LayerMask enemyLayer;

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
		if (((1 << other.gameObject.layer) & enemyLayer) == 0) return;

		var damageable = other.GetComponent<IDamageable>();
		damageable?.TakeDamage(new DamageInfo(damage, (Vector2)transform.right * knockbackForce, isProjectile: true));

		gameObject.SetActive(false);
	}
}
