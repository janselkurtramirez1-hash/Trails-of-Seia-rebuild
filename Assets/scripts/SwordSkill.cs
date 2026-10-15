using UnityEngine;

public class SwordSkill : MonoBehaviour
{
	[Tooltip("Empty parent object (e.g. 'SwordPivot') that the sword sprite sits under as a CHILD, offset out to the side in the Editor. This pivot is what gets rotated/positioned — never the sprite directly.")]
	[SerializeField] private Transform pivot;
	[SerializeField] private Transform player;
	[SerializeField] private float radius = 1.5f;
	[SerializeField] private LayerMask enemyLayer;
	[SerializeField] private int damagePerSpin = 10;
	[Tooltip("Terraria-style knockback strength for this weapon — applied radially outward from the player toward whatever it hits.")]
	[SerializeField] private float knockbackForce = 6f;
	[Tooltip("How long after casting the player has to swing it before it auto-deactivates.")]
	[SerializeField] private float activeDuration = 2f;
	[Tooltip("Optional — pooled like dashEffect/jumpEffect in PlayerController. Register it with PoolManager.CreatePool at Start if you use one.")]
	[SerializeField] private GameObject spinHitEffect;

	private bool m_active;
	private float m_activeTimer;
	private float m_currentAngle;
	private float m_cumulativeAngle;
	private bool m_hasAngle;

	public bool IsActive => m_active;

	private void Awake()
	{

		if (pivot != null)
			pivot.SetParent(null, true);
	}

	public void Activate(float startAngleDegrees)
	{
		m_active = true;
		m_activeTimer = activeDuration;
		m_currentAngle = startAngleDegrees;
		m_cumulativeAngle = 0f;
		m_hasAngle = true;

		if (pivot != null) pivot.gameObject.SetActive(true);
		PositionVisual();
	}

	public void Deactivate()
	{
		m_active = false;
		m_hasAngle = false;
		if (pivot != null) pivot.gameObject.SetActive(false);
	}

	public void SetAim(float aimAngleDegrees)
	{
		if (!m_active) return;

		if (!m_hasAngle)
		{
			m_currentAngle = aimAngleDegrees;
			m_hasAngle = true;
		}
		else
		{

			float delta = Mathf.DeltaAngle(m_currentAngle, aimAngleDegrees);
			m_currentAngle += delta;
			m_cumulativeAngle += Mathf.Abs(delta);

			while (m_cumulativeAngle >= 360f)
			{
				m_cumulativeAngle -= 360f;
				DealSpinDamage();
			}
		}

		PositionVisual();
	}

	private void Update()
	{
		if (!m_active) return;

		m_activeTimer -= Time.deltaTime;
		if (m_activeTimer <= 0f)
		{
			Deactivate();
		}
	}

	private void PositionVisual()
	{
		if (pivot == null || player == null) return;

		pivot.position = player.position;
		pivot.rotation = Quaternion.Euler(0f, 0f, m_currentAngle);
	}

	private void DealSpinDamage()
	{
		Collider2D[] hits = Physics2D.OverlapCircleAll(player.position, radius, enemyLayer);
		foreach (var hit in hits)
		{
			var damageable = hit.GetComponent<IDamageable>();
			if (damageable == null) continue;

			Vector2 knockDir = (Vector2)hit.transform.position - (Vector2)player.position;
			if (knockDir.sqrMagnitude < 0.0001f) knockDir = Vector2.up;
			knockDir.Normalize();

			damageable.TakeDamage(new DamageInfo(damagePerSpin, knockDir * knockbackForce, isProjectile: false));
		}

		if (spinHitEffect != null && PoolManager.instance != null)
		{
			PoolManager.instance.ReuseObject(spinHitEffect, player.position, Quaternion.identity);
		}
	}
}
