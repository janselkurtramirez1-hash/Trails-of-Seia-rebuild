using UnityEngine;

/// <summary>
/// Pooled sticky puddle left by Glop. While the player stands inside it, walking speed is cut in half.
/// It disappears by itself after a few seconds. Needs a circle trigger Collider2D on the prefab.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class GooPuddle : PoolObject
{
	private const float lifetime = 4f; //Seconds the puddle stays
	private const float slowMultiplier = 0.5f; //Player speed while inside (0.5 = half)
	private const float slowRefreshTime = 0.2f; //How long one overlap step keeps the slow alive
	private const float puddleRadius = 1.2f; //Trigger radius at full size

	private float m_expireTime;
	private CircleCollider2D m_circle;

	private void Awake()
	{
		m_circle = GetComponent<CircleCollider2D>();
		m_circle.isTrigger = true;
		m_circle.radius = puddleRadius;
	}

	public override void OnObjectReuse()
	{
		transform.localScale = Vector3.one;
		m_expireTime = Time.time + lifetime;
	}

	/// <summary>Scales the whole puddle (1 = full size). Used for the small splash left when Glop is hit in melee.</summary>
	public void SetSize(float scale)
	{
		transform.localScale = new Vector3(scale, scale, 1f);
	}

	private void Update()
	{
		if (Time.time >= m_expireTime) gameObject.SetActive(false);
	}

	private void OnTriggerStay2D(Collider2D other)
	{
		if (!other.CompareTag("Player")) return;

		var controller = other.GetComponentInParent<PlayerController>();
		if (controller != null) controller.ApplySlow(slowMultiplier, slowRefreshTime);
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = new Color(0.5f, 0.2f, 0.7f);
		Gizmos.DrawWireSphere(transform.position, puddleRadius * transform.localScale.x);
	}
}
