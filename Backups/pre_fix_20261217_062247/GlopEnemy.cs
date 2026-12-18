using System.Collections;
using UnityEngine;

/// <summary>
/// Burrowing sniper. It hides underground (collider off, only a bulge is visible and slides along the floor), surfaces far from
/// the player, lobs one arcing goo glob, stays exposed for a short damage window and burrows again.
/// It is weak to ranged damage and flees from melee: if the player walks up while it is surfaced it burrows and leaves a puddle.
/// The whole cycle runs as one attack routine; it has super-armor so hits never interrupt the cycle.
/// </summary>
public class GlopEnemy : EnemyBase
{
	private const int maxHealthValue = 24; //Max health
	private const float burrowSlideSpeed = 7f; //Speed of the bulge underground
	private const float minSpotDistance = 3f; //Never surface closer than this
	private const float spotDistanceNear = 6f; //Closest preferred surfacing distance
	private const float spotDistanceFar = 9f; //Farthest preferred surfacing distance
	private const float ambushChance = 0.2f; //Chance to surface right under the player
	private const float ambushWarning = 0.9f; //Warning time for an ambush
	private const float surfaceWarning = 0.5f; //Warning time for a normal surfacing
	private const float shootWindup = 0.7f; //Charge-up before the goo is thrown
	private const float gooFlightTime = 0.9f; //Seconds the goo is in the air
	private const float exposedTime = 2f; //Seconds surfaced after the shot
	private const float panicRange = 2.5f; //Player distance that makes it burrow
	private const float panicMinSurfaceTime = 1.2f; //Minimum seconds up before it may panic
	private const float panicDelay = 0.4f; //Delay between noticing the player and burrowing
	private const float startHiddenTime = 0.5f; //Hidden time after spawning
	private const float popRadius = 1f; //Emerge pop radius
	private const int popDamage = 10; //Emerge pop damage
	private const float popKnockbackX = 3f; //Emerge pop sideways knockback
	private const float popKnockbackY = 8f; //Emerge pop upward knockback
	private const float knockbackKept = 0.3f; //Share of knockback that moves it
	private const float splashPuddleScale = 0.5f; //Size of the puddle left when hit in melee
	private const float shotSpawnDistance = 0.5f; //Distance from the muzzle where goo appears (line-of-fire check)
	private const float shotClearRadius = 0.2f; //Goo thickness (line-of-fire check)
	private const int spotAttempts = 14; //Random tries to find a surfacing spot
	private const float groundSearchUp = 3f; //Height above the player where the ground search starts
	private const float groundSearchLength = 8f; //Length of the ground search
	private const float maxSpotHeightDifference = 3f; //Largest height difference between player floor and spot
	private const int projectilePoolSize = 4; //Pooled goo globs
	private const int puddlePoolSize = 6; //Pooled puddles

	[Header("Prefab children")]
	[Tooltip("The visible blob. Hidden while underground.")]
	[SerializeField] private GameObject visual;
	[Tooltip("Small dark half circle shown while moving underground.")]
	[SerializeField] private GameObject bulge;
	[Tooltip("Where the goo spawns.")]
	[SerializeField] private Transform muzzle;
	[Tooltip("Plays on emerge and on burrow.")]
	[SerializeField] private ParticleSystem surfaceBurst;

	[Header("Goo")]
	[Tooltip("Prefab with a GlopProjectile component.")]
	[SerializeField] private GameObject projectilePrefab;
	[Tooltip("Prefab with a GooPuddle component.")]
	[SerializeField] private GameObject puddlePrefab;
	[Tooltip("Layers that block the line of fire when picking a spot. Leave empty to use the enemy's Ground mask.")]
	[SerializeField] private LayerMask shotBlockers;

	private Collider2D m_bodyCollider;
	private float m_feetOffset;
	private float m_muzzleLift;
	private bool m_surfaced;
	private bool m_firstCycle = true;
	private float m_lastSpotX = float.NaN;
	private Vector2 m_currentSpot;
	private bool m_hasSpot;
	private GlopProjectile m_projectileTemplate;

	protected override int MaxHP => maxHealthValue;

	/// <summary>Super-armor: hits never interrupt the burrow cycle.</summary>
	protected override bool HitStaggers(DamageInfo info) => false;

	protected override Vector2 ModifyKnockback(DamageInfo info) => info.knockback * knockbackKept;

	protected override int ModifyDamage(DamageInfo info)
	{
		float multiplier;
		switch (info.source)
		{
			case DamageSource.Missile: multiplier = 2f; break;
			case DamageSource.Beam: multiplier = 1.5f; break;
			default: multiplier = 0.5f; break; // Sword and Melee
		}

		// Hit in melee while surfaced: it splashes goo at its feet, so attacking up close costs speed.
		if (m_surfaced && (info.source == DamageSource.Melee || info.source == DamageSource.Sword))
			SpawnPuddle(FeetPos, splashPuddleScale);

		return Mathf.Max(1, Mathf.RoundToInt(info.amount * multiplier));
	}

	protected override void Awake()
	{
		base.Awake();

		m_bodyCollider = GetComponent<Collider2D>();
		if (m_bodyCollider != null) m_feetOffset = transform.position.y - m_bodyCollider.bounds.min.y;
		if (muzzle != null) m_muzzleLift = muzzle.position.y - transform.position.y;
		if (projectilePrefab != null) m_projectileTemplate = projectilePrefab.GetComponent<GlopProjectile>();

		EnterHiddenState();
	}

	private void Start()
	{
		if (PoolManager.instance == null) return;

		if (projectilePrefab != null && !PoolManager.instance.HasPool(projectilePrefab))
			PoolManager.instance.CreatePool(projectilePrefab, projectilePoolSize);
		if (puddlePrefab != null && !PoolManager.instance.HasPool(puddlePrefab))
			PoolManager.instance.CreatePool(puddlePrefab, puddlePoolSize);
	}

	protected override void Think()
	{
		StartAttack(CycleRoutine());
	}

	// ------------------------------------------------------------------ the burrow cycle

	private IEnumerator CycleRoutine()
	{
		EnterHiddenState();

		if (m_firstCycle)
		{
			m_firstCycle = false;
			yield return new WaitForSeconds(startHiddenTime);
		}

		bool ambush = PickSpot(out Vector2 spot);
		m_currentSpot = spot;
		m_hasSpot = true;

		// 1) Slide underground to the chosen spot.
		while (Mathf.Abs(transform.position.x - spot.x) > 0.05f)
		{
			SlideTowards(spot.x);
			yield return new WaitForFixedUpdate();
		}

		// 2) Warning ring at the spot.
		yield return Windup(ambush ? ambushWarning : surfaceWarning);

		// 3) Emerge with a pop.
		Emerge();
		float surfacedAt = Time.time;

		// 4) Shoot.
		yield return Windup(shootWindup);
		FireGoo();
		float firedAt = Time.time;

		// 5) Exposed window, or panic burrow if the player gets too close.
		while (Time.time - firedAt < exposedTime)
		{
			bool tooClose = Vector2.Distance(BodyCenter, PlayerCenter) <= panicRange;
			if (tooClose && Time.time - surfacedAt >= panicMinSurfaceTime)
			{
				yield return new WaitForSeconds(panicDelay);
				SpawnPuddle(FeetPos, 1f); // goo trap at the hole
				break;
			}
			yield return null;
		}

		// 6) Burrow.
		if (surfaceBurst != null) surfaceBurst.Play();
		EnterHiddenState();
		SetAttackCooldown(0f);
	}

	/// <summary>Underground: no collider, no visual, only the bulge. The body is kinematic so it never falls through the floor.</summary>
	private void EnterHiddenState()
	{
		m_surfaced = false;
		if (visual != null) visual.SetActive(false);
		if (bulge != null) bulge.SetActive(true);
		if (m_bodyCollider != null) m_bodyCollider.enabled = false;

		Rb.linearVelocity = Vector2.zero;
		Rb.bodyType = RigidbodyType2D.Kinematic;
	}

	private void Emerge()
	{
		m_surfaced = true;
		if (visual != null) visual.SetActive(true);
		if (bulge != null) bulge.SetActive(false);
		if (m_bodyCollider != null) m_bodyCollider.enabled = true;

		Rb.bodyType = RigidbodyType2D.Dynamic;
		Rb.linearVelocity = Vector2.zero;

		if (Player != null) FaceDirection(Player.position.x - transform.position.x);
		if (surfaceBurst != null) surfaceBurst.Play();

		// Pop: hurts anyone standing on the spot.
		foreach (var hit in Physics2D.OverlapCircleAll(transform.position, popRadius))
		{
			if (!hit.CompareTag("Player")) continue;

			var damageable = hit.GetComponentInParent<IDamageable>();
			if (damageable == null) continue;

			float side = hit.transform.position.x >= transform.position.x ? 1f : -1f;
			damageable.TakeDamage(new DamageInfo(popDamage, new Vector2(side * popKnockbackX, popKnockbackY), isProjectile: false));
			break;
		}

		RaiseAttackStruck();
	}

	/// <summary>Moves the bulge along the floor toward x, snapping Y to the ground with a downward raycast.</summary>
	private void SlideTowards(float targetX)
	{
		Vector2 position = transform.position;
		position.x = Mathf.MoveTowards(position.x, targetX, burrowSlideSpeed * Time.fixedDeltaTime);

		RaycastHit2D floor = Physics2D.Raycast(new Vector2(position.x, position.y + 1f), Vector2.down, 4f, GroundMask);
		if (floor.collider != null) position.y = floor.point.y + m_feetOffset;

		Rb.position = position;
	}

	private void FireGoo()
	{
		if (projectilePrefab == null || PoolManager.instance == null || muzzle == null || Player == null) return;

		RaiseAttackStruck();
		FaceDirection(Player.position.x - transform.position.x);

		Vector2 origin = muzzle.position;
		Vector2 target = PlayerGroundFeet;
		float gravityY = Physics2D.gravity.y * (m_projectileTemplate != null ? m_projectileTemplate.GravityScale : 1f);

		// Fixed flight time: solve the launch velocity so the glob lands exactly on the target.
		Vector2 velocity = new Vector2(
			(target.x - origin.x) / gooFlightTime,
			(target.y - origin.y - 0.5f * gravityY * gooFlightTime * gooFlightTime) / gooFlightTime);

		GameObject glob = PoolManager.instance.ReuseObject(projectilePrefab, origin, Quaternion.identity);
		if (glob == null) return;

		var projectile = glob.GetComponent<GlopProjectile>();
		if (projectile != null) projectile.Launch(velocity);
	}

	private void SpawnPuddle(Vector2 position, float scale)
	{
		if (puddlePrefab == null || PoolManager.instance == null) return;

		GameObject puddle = PoolManager.instance.ReuseObject(puddlePrefab, position, Quaternion.identity);
		if (puddle == null) return;

		var goo = puddle.GetComponent<GooPuddle>();
		if (goo != null) goo.SetSize(scale);
	}

	// ------------------------------------------------------------------ spot picking

	private LayerMask BlockerMask => shotBlockers.value != 0 ? shotBlockers : GroundMask;

	/// <summary>
	/// Chooses where to surface: 6 to 9 units from the player on either side with a clear line of fire from muzzle height,
	/// never closer than 3 and never the same spot twice in a row. 20 percent of the time it picks the spot under the player.
	/// Returns true for that ambush.
	/// </summary>
	private bool PickSpot(out Vector2 spot)
	{
		Vector2 playerFeet = PlayerGroundFeet;
		Vector2 playerChest = PlayerCenter;

		if (Random.value < ambushChance && TryGroundAt(playerFeet.x, playerFeet.y, out spot))
		{
			m_lastSpotX = spot.x;
			return true;
		}

		for (int i = 0; i < spotAttempts; i++)
		{
			float side = Random.value < 0.5f ? -1f : 1f;
			float distance = Random.Range(spotDistanceNear, spotDistanceFar);
			float x = playerFeet.x + side * distance;

			if (!TryGroundAt(x, playerFeet.y, out spot)) continue;
			if (Mathf.Abs(spot.x - playerFeet.x) < minSpotDistance) continue;
			if (!float.IsNaN(m_lastSpotX) && Mathf.Abs(spot.x - m_lastSpotX) < 1f) continue;

			Vector2 muzzlePoint = spot + Vector2.up * m_muzzleLift;
			Vector2 toPlayer = playerChest - muzzlePoint;
			float distanceToPlayer = toPlayer.magnitude;
			if (distanceToPlayer < 0.3f) continue;
			if (!ShotCheck.IsClear(muzzlePoint, toPlayer / distanceToPlayer, distanceToPlayer, BlockerMask, shotSpawnDistance, shotClearRadius)) continue;

			m_lastSpotX = spot.x;
			return false;
		}

		// Nothing suitable: stay on the current floor spot.
		spot = transform.position;
		return false;
	}

	/// <summary>Finds standable ground under column x near referenceY. The returned point is where the pivot should sit.</summary>
	private bool TryGroundAt(float x, float referenceY, out Vector2 spot)
	{
		spot = default;
		RaycastHit2D floor = Physics2D.Raycast(new Vector2(x, referenceY + groundSearchUp), Vector2.down, groundSearchLength, GroundMask);
		if (floor.collider == null) return false;
		if (floor.normal.y < 0.7f) return false;
		if (Mathf.Abs(floor.point.y - referenceY) > maxSpotHeightDifference) return false;

		spot = new Vector2(x, floor.point.y + m_feetOffset);
		return true;
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		Vector3 center = Player != null ? Player.position : transform.position;

		Gizmos.color = Color.red;
		Gizmos.DrawWireSphere(center, minSpotDistance);
		Gizmos.color = new Color(1f, 0.6f, 0f);
		Gizmos.DrawWireSphere(center, spotDistanceNear);
		Gizmos.DrawWireSphere(center, spotDistanceFar);

		Gizmos.color = Color.magenta;
		Gizmos.DrawWireSphere(transform.position, panicRange);

		if (m_hasSpot)
		{
			Gizmos.color = Color.cyan;
			Gizmos.DrawWireCube(m_currentSpot, new Vector3(0.6f, 0.6f, 0f));
		}
	}
}
