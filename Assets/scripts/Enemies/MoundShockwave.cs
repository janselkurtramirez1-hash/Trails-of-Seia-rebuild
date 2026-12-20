using UnityEngine;

/// <summary>
/// Pooled ground wave sent out by the Mound when he lands. It slides along the floor, following its height, and every time it
/// enters a new tile column it asks TileRippleEffect to raise that tile, so the visible ripple and the hitbox are in the same
/// place. It hurts the player once per wave, and only if the player is standing on the ground. It ends at a wall, at a gap
/// or at its range. Needs a trigger BoxCollider2D and a kinematic Rigidbody2D on the prefab.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class MoundShockwave : PoolObject
{
	private const float waveSpeed = 8f; //Travel speed along the floor
	private const float minRange = 6f; //Range of a small landing
	private const float maxRange = 10f; //Range of a big landing
	private const float minFallForRange = 0.8f; //Fall height that gives the minimum range
	private const float maxFallForRange = 5f; //Fall height that gives the maximum range
	private const int baseDamage = 10; //Damage of a landing with no fall
	private const int damagePerFallUnit = 2; //Extra damage per unit of fall height
	private const int maxDamage = 20; //Damage cap
	private const float knockbackUp = 7f; //Upward knockback
	private const float floorRayStartHeight = 0.6f; //Height above the wave from where the floor ray starts
	private const float floorRayLength = 1.8f; //How far down the floor ray looks before it counts as a gap
	private const float wallCheckHeight = 0.2f; //Height above the floor where the wall ray fires

	[Header("References")]
	[Tooltip("Layers that count as floor and wall for the wave.")]
	[SerializeField] private LayerMask groundMask;
	[Tooltip("Optional. Switched off when the wave ends.")]
	[SerializeField] private GameObject visual;

	[Header("Layout")]
	[Tooltip("Collider height above the floor. The wave is lifted by this much so its box sits on the ground.")]
	[SerializeField] private float heightAboveFloor = 0.25f;

	private BoxCollider2D m_box;
	private float m_direction = 1f;
	private float m_remainingRange;
	private int m_damage;
	private bool m_active;
	private float m_speed = waveSpeed;
	private Vector2 m_baseSize;
	private Vector2 m_baseOffset;
	private Vector3 m_baseVisualScale = Vector3.one;
	private bool m_hasHitPlayer;
	private int m_lastColumn;

	private void Awake()
	{
		m_box = GetComponent<BoxCollider2D>();
		m_box.isTrigger = true;
		m_baseSize = m_box.size;
		m_baseOffset = m_box.offset;
		if (visual != null) m_baseVisualScale = visual.transform.localScale;
	}

	public override void OnObjectReuse()
	{
		m_active = false;
		m_hasHitPlayer = false;
		if (visual != null) visual.SetActive(true);
	}

	/// <summary>Starts the wave. direction is -1 (left) or +1 (right); fallHeight scales range and damage.</summary>
	public void Launch(float direction, float fallHeight)
	{
		Launch(direction, fallHeight, 1f, 1f, 1f);
	}

	public void Launch(float direction, float fallHeight, float rangeScale, float heightScale, float speedScale)
	{
		m_direction = direction >= 0f ? 1f : -1f;
		m_remainingRange = Mathf.Lerp(minRange, maxRange, Mathf.InverseLerp(minFallForRange, maxFallForRange, fallHeight));
		m_damage = Mathf.Min(maxDamage, baseDamage + Mathf.RoundToInt(damagePerFallUnit * fallHeight));
		m_remainingRange *= rangeScale;
		m_speed = waveSpeed * speedScale;
		ApplyHeight(heightScale);
		m_hasHitPlayer = false;
		m_active = true;

		SnapToFloor();
		m_lastColumn = TileRippleEffect.GetColumn(transform.position);
		TileRippleEffect.RaiseAt(transform.position + Vector3.down * 0.1f);
	}

	private void FixedUpdate()
	{
		if (!m_active) return;

		float step = m_speed * Time.fixedDeltaTime;
		Vector2 position = transform.position;

		// Wall in front: the wave ends.
		RaycastHit2D wall = Physics2D.Raycast(position + Vector2.up * wallCheckHeight, Vector2.right * m_direction, step + m_box.size.x * 0.5f, groundMask);
		if (wall.collider != null)
		{
			End();
			return;
		}

		position.x += m_direction * step;
		m_remainingRange -= step;

		// Follow the floor height; no floor under the wave means a gap.
		RaycastHit2D floor = Physics2D.Raycast(position + Vector2.up * floorRayStartHeight, Vector2.down, floorRayLength, groundMask);
		if (floor.collider == null)
		{
			End();
			return;
		}

		position.y = floor.point.y + heightAboveFloor;
		transform.position = position;

		int column = TileRippleEffect.GetColumn(position);
		if (column != m_lastColumn)
		{
			m_lastColumn = column;
			TileRippleEffect.RaiseAt(new Vector3(position.x, floor.point.y - 0.1f, 0f));
		}

		if (m_remainingRange <= 0f) End();
	}

	private void ApplyHeight(float scale)
	{
		Vector2 size = m_baseSize;
		size.y = m_baseSize.y * scale;
		m_box.size = size;
		m_box.offset = m_baseOffset + Vector2.up * ((size.y - m_baseSize.y) * 0.5f);

		if (visual != null)
		{
			Vector3 s = m_baseVisualScale;
			s.y *= scale;
			visual.transform.localScale = s;
		}
	}

	private void SnapToFloor()
	{
		RaycastHit2D floor = Physics2D.Raycast((Vector2)transform.position + Vector2.up * floorRayStartHeight, Vector2.down, floorRayLength, groundMask);
		if (floor.collider != null)
			transform.position = new Vector3(transform.position.x, floor.point.y + heightAboveFloor, transform.position.z);
	}

	private void End()
	{
		m_active = false;
		gameObject.SetActive(false);
	}

	private void OnTriggerStay2D(Collider2D other)
	{
		TryHitPlayer(other);
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		TryHitPlayer(other);
	}

	private void TryHitPlayer(Collider2D other)
	{
		if (!m_active || m_hasHitPlayer || !other.CompareTag("Player")) return;

		// Jumping (or dash i-frames, handled by PlayerHealth) avoids the wave.
		var controller = other.GetComponentInParent<PlayerController>();
		if (controller == null || !controller.isGrounded) return;

		var damageable = other.GetComponentInParent<IDamageable>();
		if (damageable == null) return;

		m_hasHitPlayer = true;
		damageable.TakeDamage(new DamageInfo(m_damage, new Vector2(0f, knockbackUp), isProjectile: false));
	}

	private void OnDrawGizmosSelected()
	{
		var box = GetComponent<BoxCollider2D>();
		Gizmos.color = Color.red;
		if (box != null) Gizmos.DrawWireCube(transform.position + (Vector3)box.offset, box.size);

		Gizmos.color = Color.yellow;
		Gizmos.DrawLine(transform.position + Vector3.up * wallCheckHeight, transform.position + Vector3.up * wallCheckHeight + Vector3.right * m_direction * maxRange);
	}
}
