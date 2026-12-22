using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class EnergyBallProjectile : PoolObject
{
	private const float speed = 14f; //Speed
	private const float lifetime = 2f; //Lifetime
	private const int damage = 2; //Damage
	private const float knockbackForce = 3f; //Knockback force
	[SerializeField] private LayerMask enemyLayer;
	[Tooltip("Walls and floor. The bolt plays the impact VFX and disappears when it hits one of these.")]
	[SerializeField] private LayerMask obstacleLayer = 1 << 8;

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
		int mask = 1 << other.gameObject.layer;

		if ((mask & enemyLayer) != 0)
		{
			var damageable = other.GetComponent<IDamageable>();
			damageable?.TakeDamage(new DamageInfo(damage, (Vector2)transform.right * knockbackForce, isProjectile: true, source: DamageSource.Missile));
			Impact(other, true);
			return;
		}

		if ((mask & obstacleLayer) != 0)
			Impact(other, false);
	}

	private void Impact(Collider2D other, bool hitEnemy)
	{
		Vector2 point = other != null ? other.ClosestPoint(transform.position) : (Vector2)transform.position;
		Sfx.Play("bolt_skill_hit", hitEnemy ? 0.42f : 0.24f, 0.1f);

if (SpellImpactFX.instance != null)
			SpellImpactFX.instance.PlayAt(point);

		gameObject.SetActive(false);
	}
}
