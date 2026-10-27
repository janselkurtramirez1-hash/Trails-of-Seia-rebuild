using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class EnergyBallProjectile : PoolObject
{
	private const float speed = 14f; //Speed
	private const float lifetime = 2f; //Lifetime
	private const int damage = 2; //Damage
	private const float knockbackForce = 3f; //Knockback force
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
