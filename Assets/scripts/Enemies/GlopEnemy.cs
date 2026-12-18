using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GlopEnemy : EnemyBase
{
	private const int maxHealthValue = 24;
	private const float burrowSlideSpeed = 7f;
	private const float minSpotDistance = 3f;
	private const float spotDistanceNear = 6f;
	private const float spotDistanceFar = 9f;
	private const float ambushChance = 0.2f;
	private const float ambushWarning = 0.9f;
	private const float surfaceWarning = 0.5f;
	private const float shootWindup = 0.7f;
	private const float gooFlightTime = 0.9f;
	private const float exposedTime = 2f;
	private const float panicRange = 2.5f;
	private const float panicMinSurfaceTime = 1.2f;
	private const float panicDelay = 0.4f;
	private const float startHiddenTime = 0.5f;
	private const float popRadius = 1f;
	private const int popDamage = 10;
	private const float popKnockbackX = 3f;
	private const float popKnockbackY = 8f;
	private const float knockbackKept = 0.3f;
	private const float splashPuddleScale = 0.5f;
	private const float shotSpawnDistance = 0.5f;
	private const float shotClearRadius = 0.2f;
	private const int spotAttempts = 14;
	private const float groundSearchUp = 6f;
	private const float groundSearchLength = 14f;
	private const float maxSpotHeightDifference = 5f;
	private const int projectilePoolSize = 4;
	private const int puddlePoolSize = 6;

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

	private const float climbSpeed = 5f;
	private const float climbHalfWidth = 0.45f;
	private const float wallSpotChance = 0.65f;
	private const float wallSpotMinHeight = 1.5f;
	private const float maxSlideTime = 6f;
	private const float attachChance = 0.55f;
	private const float ceilingSearchHeight = 8f;
	private const float tunnelSpeedMultiplier = 1.3f;
	private const float bulgeContactRadius = 0.9f;
	private static readonly float[] wallProbeHeights = { 0.5f, 1.5f, 2.5f, 3.5f };

	private Collider2D m_bodyCollider;
	private float m_feetOffset;
	private float m_muzzleLift;
	private bool m_surfaced;
	private bool m_attached;
	private bool m_firstCycle = true;
	private float m_lastSpotX = float.NaN;
	private Vector2 m_currentSpot;
	private Vector2 m_currentNormal = Vector2.up;
	private bool m_hasSpot;
	private GlopProjectile m_projectileTemplate;

	protected override int MaxHP => maxHealthValue;

	protected override bool HitStaggers(DamageInfo info) => false;

	protected override Vector2 ModifyKnockback(DamageInfo info) => m_attached ? Vector2.zero : info.knockback * knockbackKept;

	protected override int ModifyDamage(DamageInfo info)
	{
		float multiplier;
		switch (info.source)
		{
			case DamageSource.Missile: multiplier = 2f; break;
			case DamageSource.Beam: multiplier = 1.5f; break;
			default: multiplier = 0.5f; break;
		}

		if (m_surfaced && (info.source == DamageSource.Melee || info.source == DamageSource.Sword))
			SpawnPuddle(PuddlePoint(), splashPuddleScale);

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

	private static bool IsFloor(Vector2 normal)
	{
		return normal.y > 0.7f;
	}

	private IEnumerator CycleRoutine()
	{
		EnterHiddenState();

		if (m_firstCycle)
		{
			m_firstCycle = false;
			yield return new WaitForSeconds(startHiddenTime);
		}

		bool ambush = PickSpot(out Vector2 spot, out Vector2 normal);
		bool tunnel = !IsFloor(normal) || !IsFloor(m_currentNormal);
		m_currentSpot = spot;
		m_hasSpot = true;

		float slideEnd = Time.time + maxSlideTime;
		while (Time.time < slideEnd && (Mathf.Abs(transform.position.x - spot.x) > 0.05f || Mathf.Abs(transform.position.y - spot.y) > 0.1f))
		{
			if (tunnel) TunnelTowards(spot);
			else SlideTowards(spot.x);
			yield return new WaitForFixedUpdate();
		}

		Rb.position = spot;
		transform.position = new Vector3(spot.x, spot.y, transform.position.z);
		m_currentNormal = normal;
		if (bulge != null)
		{
			bulge.SetActive(true);
			bulge.transform.rotation = Quaternion.Euler(0f, 0f, IsFloor(normal) ? 0f : Vector2.SignedAngle(Vector2.up, normal));
		}
		yield return Windup(ambush ? ambushWarning : surfaceWarning);

		Emerge(normal);
		float surfacedAt = Time.time;

		yield return Windup(shootWindup);
		FireGoo();
		float firedAt = Time.time;

		while (Time.time - firedAt < exposedTime)
		{
			bool tooClose = Vector2.Distance(BodyCenter, PlayerCenter) <= panicRange;
			if (tooClose && Time.time - surfacedAt >= panicMinSurfaceTime)
			{
				yield return new WaitForSeconds(panicDelay);
				SpawnPuddle(PuddlePoint(), 1f);
				break;
			}
			yield return null;
		}

		if (surfaceBurst != null) surfaceBurst.Play();
		EnterHiddenState();
		SetAttackCooldown(0f);
	}

	private void EnterHiddenState()
	{
		m_surfaced = false;
		m_attached = false;
		if (visual != null) visual.SetActive(false);
		if (bulge != null)
		{
			bulge.SetActive(true);
			bulge.transform.rotation = Quaternion.identity;
		}
		if (m_bodyCollider != null) m_bodyCollider.enabled = false;

		transform.rotation = Quaternion.identity;
		Rb.rotation = 0f;
		Rb.angularVelocity = 0f;
		Rb.linearVelocity = Vector2.zero;
		Rb.bodyType = RigidbodyType2D.Kinematic;
	}

	private void Emerge(Vector2 normal)
	{
		m_surfaced = true;
		m_attached = !IsFloor(normal);
		if (visual != null) visual.SetActive(true);
		if (bulge != null) bulge.SetActive(false);
		if (m_bodyCollider != null) m_bodyCollider.enabled = true;

		float angle = m_attached ? Vector2.SignedAngle(Vector2.up, normal) : 0f;
		transform.rotation = Quaternion.Euler(0f, 0f, angle);
		Rb.rotation = angle;
		Rb.angularVelocity = 0f;
		Rb.bodyType = m_attached ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
		Rb.linearVelocity = Vector2.zero;

		FacePlayer();
		if (surfaceBurst != null) surfaceBurst.Play();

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

	private void FacePlayer()
	{
		if (Player == null) return;

		Vector2 toPlayer = (Vector2)Player.position - Rb.position;
		FaceDirection(Vector2.Dot(toPlayer, transform.right));
	}

	private Vector2 PuddlePoint()
	{
		if (!m_attached) return FeetPos;

		RaycastHit2D hit = Physics2D.Raycast(Rb.position, Vector2.down, 12f, GroundMask);
		return hit.collider != null ? hit.point : Rb.position;
	}

	private void TunnelTowards(Vector2 target)
	{
		Rb.position = Vector2.MoveTowards(Rb.position, target, burrowSlideSpeed * tunnelSpeedMultiplier * Time.fixedDeltaTime);
		if (bulge != null) bulge.SetActive(Physics2D.OverlapCircle(Rb.position, bulgeContactRadius, GroundMask) != null);
	}

	private void SlideTowards(float targetX)
	{
		Vector2 position = Rb.position;
		float feetY = position.y - m_feetOffset;
		float remaining = targetX - position.x;
		float direction = remaining >= 0f ? 1f : -1f;
		float climbStep = climbSpeed * Time.fixedDeltaTime;

		bool wallAhead = Mathf.Abs(remaining) > 0.05f
			&& Physics2D.OverlapPoint(new Vector2(position.x + direction * climbHalfWidth, feetY + 0.15f), GroundMask) != null;

		if (wallAhead)
		{
			position.y += climbStep;
		}
		else
		{
			RaycastHit2D below = Physics2D.BoxCast(new Vector2(position.x, feetY + 0.1f), new Vector2(climbHalfWidth * 2.2f, 0.1f), 0f, Vector2.down, 20f, GroundMask);
			float gap = below.collider != null ? below.distance - 0.05f : 0f;

			if (gap > 0.05f)
				position.y -= Mathf.Min(gap, climbStep);
			else
				position.x = Mathf.MoveTowards(position.x, targetX, burrowSlideSpeed * Time.fixedDeltaTime);
		}

		Rb.position = position;
	}

	private void FireGoo()
	{
		if (projectilePrefab == null || PoolManager.instance == null || muzzle == null || Player == null) return;

		RaiseAttackStruck();
		FacePlayer();

		Vector2 origin = muzzle.position;
		Vector2 target = PlayerGroundFeet;
		float gravityY = Physics2D.gravity.y * (m_projectileTemplate != null ? m_projectileTemplate.GravityScale : 1f);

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

	private LayerMask BlockerMask => shotBlockers.value != 0 ? shotBlockers : GroundMask;

	private bool PickSpot(out Vector2 spot, out Vector2 normal)
	{
		normal = Vector2.up;
		Vector2 playerFeet = PlayerGroundFeet;
		Vector2 playerChest = PlayerCenter;

		if (Random.value < ambushChance && TryGroundAt(playerFeet.x, playerFeet.y, out spot))
		{
			m_lastSpotX = spot.x;
			return true;
		}

		if (Random.value < attachChance && TryAttachSpot(playerFeet, playerChest, out spot, out normal))
		{
			m_lastSpotX = spot.x;
			return false;
		}
		normal = Vector2.up;

		if (Random.value < wallSpotChance && TryWallSpot(playerFeet, playerChest, out spot))
		{
			m_lastSpotX = spot.x;
			return false;
		}

		for (int i = 0; i < spotAttempts; i++)
		{
			float side = Random.value < 0.5f ? -1f : 1f;
			float distance = Random.Range(spotDistanceNear, spotDistanceFar);
			float x = playerFeet.x + side * distance;

			if (!TryGroundAt(x, playerFeet.y, out spot)) continue;
			if (Mathf.Abs(spot.x - playerFeet.x) < minSpotDistance) continue;
			if (!float.IsNaN(m_lastSpotX) && Mathf.Abs(spot.x - m_lastSpotX) < 1f) continue;

			if (!HasClearShot(spot, Vector2.up, playerChest)) continue;

			m_lastSpotX = spot.x;
			return false;
		}

		spot = transform.position;
		normal = m_currentNormal;
		return false;
	}

	private bool HasClearShot(Vector2 spot, Vector2 normal, Vector2 playerChest)
	{
		Vector2 muzzlePoint = spot + normal * m_muzzleLift;
		Vector2 toPlayer = playerChest - muzzlePoint;
		float distance = toPlayer.magnitude;
		return distance >= 0.3f && ShotCheck.IsClear(muzzlePoint, toPlayer / distance, distance, BlockerMask, shotSpawnDistance, shotClearRadius);
	}

	private void ConsiderAttach(Vector2 pivot, Vector2 normal, Vector2 playerChest, List<Vector2> spots, List<Vector2> normals)
	{
		if (!float.IsNaN(m_lastSpotX) && Mathf.Abs(pivot.x - m_lastSpotX) < 1f) return;
		if (!WithinDivision(pivot.x)) return;
		if (Physics2D.OverlapCircle(pivot, m_feetOffset * 0.8f, GroundMask) != null) return;
		if (!HasClearShot(pivot, normal, playerChest)) return;

		spots.Add(pivot);
		normals.Add(normal);
	}

	private bool TryAttachSpot(Vector2 playerFeet, Vector2 playerChest, out Vector2 spot, out Vector2 normal)
	{
		var spots = new List<Vector2>();
		var normals = new List<Vector2>();
		float reach = spotDistanceFar + 3f;

		for (float distance = minSpotDistance; distance <= reach; distance += 0.5f)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				Vector2 origin = new Vector2(playerFeet.x + side * distance, playerFeet.y + 0.6f);
				if (Physics2D.OverlapPoint(origin, GroundMask) != null) continue;

				RaycastHit2D up = Physics2D.Raycast(origin, Vector2.up, ceilingSearchHeight, GroundMask);
				if (up.collider != null && up.normal.y < -0.7f && up.distance > m_feetOffset * 2f + 0.4f)
					ConsiderAttach(up.point + up.normal * m_feetOffset, up.normal, playerChest, spots, normals);
			}
		}

		for (int i = 0; i < wallProbeHeights.Length; i++)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				Vector2 origin = new Vector2(playerFeet.x, playerFeet.y + wallProbeHeights[i]);
				if (Physics2D.OverlapPoint(origin, GroundMask) != null) continue;

				RaycastHit2D across = Physics2D.Raycast(origin, new Vector2(side, 0f), reach, GroundMask);
				if (across.collider != null && Mathf.Abs(across.normal.x) > 0.7f && across.distance >= minSpotDistance)
					ConsiderAttach(across.point + across.normal * m_feetOffset, across.normal, playerChest, spots, normals);
			}
		}

		if (spots.Count == 0)
		{
			spot = default(Vector2);
			normal = Vector2.up;
			return false;
		}

		int pick = Random.Range(0, spots.Count);
		spot = spots[pick];
		normal = normals[pick];
		return true;
	}

	private bool TryWallSpot(Vector2 playerFeet, Vector2 playerChest, out Vector2 spot)
	{
		var candidates = new List<Vector2>();
		for (float distance = minSpotDistance; distance <= spotDistanceFar + 3f; distance += 0.5f)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				if (!TryGroundAt(playerFeet.x + side * distance, playerFeet.y, out Vector2 candidate)) continue;
				if (candidate.y - m_feetOffset < playerFeet.y + wallSpotMinHeight) continue;
				if (!float.IsNaN(m_lastSpotX) && Mathf.Abs(candidate.x - m_lastSpotX) < 1f) continue;
				if (HasClearShot(candidate, Vector2.up, playerChest)) candidates.Add(candidate);
			}
		}

		spot = candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : default(Vector2);
		return candidates.Count > 0;
	}

	private bool TryGroundAt(float x, float referenceY, out Vector2 spot)
	{
		spot = default;
		if (!WithinDivision(x)) return false;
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
