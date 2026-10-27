using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Common ranged enemy. Picks a firing spot it can actually walk/jump to, from where it has a clear line to the
/// player along the X axis, charges up (shrinking ring), then shoots a straight arrow.
///  - It never starts a shot unless the arrow's whole path is clear (no walls/ground in the way, and the arrow
///    doesn't spawn inside a wall), so arrows are no longer wasted on terrain.
///  - Not lined up / no clear shot: it scores candidate spots around the player (distance, travel cost,
///    which side it's on) and follows a planned route to the best reachable one.
///  - If the player happens to be directly above/below with a clear line, it shoots vertically too.
/// After each shot it strafes back and forth around where it fired from instead of standing still.
/// The arrow direction is locked in when the charge-up starts, so the player can dodge it.
/// </summary>
public class RangerEnemy : EnemyBase
{
	private const float moveSpeed = 2.5f; //Move speed
	private const float preferredDistance = 7f; //Preferred distance
	private const float minDistance = 4f; //Min distance

	[Header("Movement")]
	[Tooltip("Each ranger's preferred/min distance is randomly scaled by up to this much (0.2 = +-20%), so some play closer and some further.")]
	[Range(0f, 0.4f)]
	[SerializeField] private float distanceVariation = 0.2f;

	[Header("Shooting")]
	[Tooltip("Prefab with an EnemyArrow component. Pooled automatically.")]
	[SerializeField] private GameObject arrowPrefab;
	private const int arrowPoolSize = 5; //Arrow pool size
	private const float shootRange = 12f; //Shoot range
	private const float axisTolerance = 1.5f; //Axis tolerance
	private const float windupTime = 0.8f; //Windup time
	private const float shootCooldown = 2f; //Shoot cooldown
	private const float arrowSpawnDistance = 0.6f; //Arrow spawn distance

	[Header("Aiming")]
	[Tooltip("ON: shoots straight at the player from any angle, as long as the way is clear. OFF: old behaviour, only straight along the X or Y axis.")]
	[SerializeField] private bool freeAim = true;
	private const float verticalSpotRange = 4f; //Vertical spot range

	[Header("Clear shot check")]
	[Tooltip("Layers that stop an arrow. Should match the arrow prefab's Obstacle Layer. Leave empty to use the enemy's Ground mask.")]
	[SerializeField] private LayerMask shotBlockers;
	private const float arrowClearRadius = 0.15f; //Arrow clear radius

	private const float spotRefreshInterval = 0.6f; //Spot refresh interval
	private const float crossPlayerPenalty = 6f; //Cross player penalty

	private const float strafeRange = 2.5f; //Strafe range
	private const float strafeSpeedMultiplier = 0.8f; //Strafe speed multiplier
	[Header("Repositioning (while the shot is on cooldown)")]
	[Tooltip("It reverses direction every random time between X and Y seconds (or at the end of its range).")]
	[SerializeField] private Vector2 strafeInterval = new Vector2(0.6f, 1.2f);

	[Header("High ground")]
	[Tooltip("Looks for elevated tiles (platforms, ledges, roofs) above the player to shoot from, and prefers them over the ground.")]
	[SerializeField] private bool preferHighGround = true;
	[Tooltip("Once it is standing on an elevated tile it stays up there: it only moves along that tile (never hops or drops down), even if the player is below or there is no clear shot.")]
	[SerializeField] private bool stayOnHighGround = true;
	private const float highGroundMinHeight = 1.5f; //High ground min height
	private const float highGroundSearchHeight = 8f; //High ground search height
	private const float highGroundBonus = 8f; //High ground bonus

	private struct Spot
	{
		public Vector2 feet;
		public float score;
	}

	private readonly List<Spot> m_spots = new List<Spot>();
	private readonly float[] m_distances = new float[3];
	private Vector2 m_spot;
	private bool m_hasSpot;
	private float m_nextSpotPick;

	private float m_strafeAnchorX;
	private float m_strafeDir = 1f;
	private float m_nextStrafeSwitch;
	private bool m_hasAnchor;

	// Shooting up/down needs it to stay put under the player, so don't hop toward them.
	protected override bool ShouldHopToHigherPlayer => false;

	private float PrefDist => preferredDistance * (1f + distanceVariation * Personality);
	private float MinDist => minDistance * (1f + distanceVariation * Personality);

	private LayerMask BlockerMask => shotBlockers.value != 0 ? shotBlockers : GroundMask;

	/// <summary>Standing on an elevated tile (clearly above where the player stands): it stays there.</summary>
	private bool IsPerched => preferHighGround && stayOnHighGround && OnGround && FeetPos.y >= PlayerGroundFeet.y + highGroundMinHeight;

	private void Start()
	{
		if (arrowPrefab == null || PoolManager.instance == null) return;

		if (!PoolManager.instance.HasPool(arrowPrefab))
			PoolManager.instance.CreatePool(arrowPrefab, arrowPoolSize);
	}

	protected override void Think()
	{
		Vector2 myCenter = BodyCenter;
		Vector2 playerCenter = PlayerCenter;
		Vector2 toPlayer = playerCenter - myCenter;
		float adx = Mathf.Abs(toPlayer.x);
		float dirX = toPlayer.x >= 0f ? 1f : -1f;

		if (adx > 0.1f)
			FaceDirection(toPlayer.x);

		// 1) Shoot if there is a clear, lined-up shot and it's ready.
		if (AttackReady && arrowPrefab != null && TryGetShot(myCenter, playerCenter, out Vector2 shotDir))
		{
			StopHorizontal();
			StartAttack(ShootRoutine(shotDir));
			return;
		}

		// 2) Shot on cooldown: keep moving instead of standing still.
		if (!AttackReady)
		{
			Strafe(adx, dirX);
			return;
		}

		// 3) Ready but no clear shot from here: go to a better spot.
		MoveToFiringSpot(adx, dirX);
	}

	// ------------------------------------------------------------------ shot checks

	/// <summary>Lined up on X or Y within range AND nothing solid in the arrow's way.</summary>
	private bool TryGetShot(Vector2 from, Vector2 target, out Vector2 dir)
	{
		dir = Vector2.zero;

		Vector2 d = target - from;

		if (freeAim)
		{
			float dist = Mathf.Sqrt(d.x * d.x + d.y * d.y);
			if (dist < 0.3f || dist > shootRange) return false;

			Vector2 aim = d.normalized;
			if (!ShotIsClear(from, aim, dist)) return false;

			dir = aim;
			return true;
		}

		float adx = Mathf.Abs(d.x);
		float ady = Mathf.Abs(d.y);

		if (ady <= axisTolerance && adx > 0.1f && adx <= shootRange)
		{
			Vector2 h = new Vector2(d.x >= 0f ? 1f : -1f, 0f);
			if (ShotIsClear(from, h, adx))
			{
				dir = h;
				return true;
			}
		}

		if (adx <= axisTolerance && ady > 0.1f && ady <= shootRange)
		{
			Vector2 v = new Vector2(0f, d.y >= 0f ? 1f : -1f);
			if (ShotIsClear(from, v, ady))
			{
				dir = v;
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// True if an arrow fired from 'from' along 'dir' would reach 'distance' without hitting terrain,
	/// and wouldn't spawn inside a wall in the first place.
	/// </summary>
	private bool ShotIsClear(Vector2 from, Vector2 dir, float distance)
	{
		LayerMask mask = BlockerMask;
		if (mask.value == 0) return true;

		Vector2 spawn = from + dir * arrowSpawnDistance;

		// The arrow would be killed the instant it appears.
		if (Physics2D.OverlapCircle(spawn, arrowClearRadius, mask) != null) return false;

		// A wall between the muzzle and the player (circle cast = respects the arrow's thickness at corners).
		float remaining = Mathf.Max(0f, distance - arrowSpawnDistance);
		RaycastHit2D hit = Physics2D.CircleCast(spawn, arrowClearRadius, dir, remaining, mask);
		return hit.collider == null;
	}

	// ------------------------------------------------------------------ positioning

	private void MoveToFiringSpot(float adx, float dirX)
	{
		if (!m_hasSpot || Time.time >= m_nextSpotPick)
			PickFiringSpot();

		if (m_hasSpot)
		{
			Vector2 feet = FeetPos;
			if (Mathf.Abs(feet.x - m_spot.x) < 0.2f && Mathf.Abs(feet.y - m_spot.y) < 0.6f)
			{
				StopHorizontal(); // standing on the spot: next Think() will shoot once lined up and clear
				return;
			}

			if (FollowPathTo(m_spot, moveSpeed)) return;
		}

		// No spot found / pathfinding off: simple distance keeping.
		if (adx < MinDist)
			MoveHorizontal(-dirX, moveSpeed, !IsPerched);
		else if (adx > PrefDist)
			MoveHorizontal(dirX, moveSpeed, !IsPerched);
		else
			StopHorizontal();
	}

	/// <summary>
	/// Scores standable spots on both sides of the player at a few distances: must have a clear shot,
	/// prefers about PrefDist, short travel, and staying on its current side. Elevated tiles get a big
	/// bonus, and a ranger that is already up on one only considers spots at the same height or higher,
	/// so it never walks back down. Then it plans a route to the best few and takes the first it can reach.
	/// </summary>
	private void PickFiringSpot()
	{
		m_nextSpotPick = Time.time + spotRefreshInterval * Random.Range(0.8f, 1.25f);

		Vector2 playerCenter = PlayerCenter;
		Vector2 playerGround = PlayerGroundFeet;
		// Where the player's chest would be if he were standing: keeps the choice stable while he jumps.
		Vector2 aimPoint = playerGround + (playerCenter - PlayerFeet);

		Vector2 myFeet = FeetPos;
		float chestOffset = BodyCenter.y - myFeet.y;
		float targetFeetY = aimPoint.y - chestOffset;
		float tol = freeAim ? verticalSpotRange : axisTolerance * 0.7f;
		float mySide = Mathf.Sign(myFeet.x - aimPoint.x);
		bool perched = IsPerched;
		PathAgentProfile profile = BuildPathProfile(moveSpeed);

		m_distances[0] = Mathf.Clamp(PrefDist, MinDist + 0.3f, shootRange - 0.5f);
		m_distances[1] = Mathf.Clamp(PrefDist - 2f, MinDist + 0.3f, shootRange - 0.5f);
		m_distances[2] = Mathf.Clamp(PrefDist + 2f, MinDist + 0.3f, shootRange - 0.5f);

		m_spots.Clear();

		// Spots near the player's own level (a perched ranger only looks at its own height and above).
		float nearMin = perched ? myFeet.y - 0.4f : targetFeetY - tol;
		float nearMax = targetFeetY + tol;
		if (perched) nearMax = Mathf.Max(nearMax, myFeet.y + tol);

		// Elevated spots.
		float highMin = targetFeetY + highGroundMinHeight;
		if (perched) highMin = Mathf.Max(highMin, myFeet.y - 0.4f);
		float highMax = targetFeetY + highGroundSearchHeight;

		for (int side = -1; side <= 1; side += 2)
		{
			for (int i = 0; i < m_distances.Length; i++)
			{
				float d = m_distances[i];
				float x = aimPoint.x + side * d;

				TryAddSpot(profile, x, nearMin, nearMax, targetFeetY, side, d, aimPoint, chestOffset, myFeet, mySide, targetFeetY);

				if (preferHighGround && highMax > highMin)
					TryAddSpot(profile, x, highMin, highMax, highMin + 1f, side, d, aimPoint, chestOffset, myFeet, mySide, targetFeetY);
			}
		}

		m_spots.Sort((a, b) => a.score.CompareTo(b.score));

		int tries = Mathf.Min(3, m_spots.Count);
		for (int i = 0; i < tries; i++)
		{
			if (PlanPathTo(m_spots[i].feet, moveSpeed))
			{
				m_spot = m_spots[i].feet;
				m_hasSpot = true;
				return;
			}
		}

		m_hasSpot = false;
	}

	private void TryAddSpot(PathAgentProfile profile, float x, float yMin, float yMax, float preferY, int side, float d,
		Vector2 aimPoint, float chestOffset, Vector2 myFeet, float mySide, float targetFeetY)
	{
		if (yMax < yMin) return;
		if (!PlatformerPathfinder.FindStandableInColumn(profile, x, yMin, yMax, preferY, out Vector2 feet)) return;

		Vector2 chest = feet + new Vector2(0f, chestOffset);
		if (freeAim)
		{
			Vector2 aim = aimPoint - chest;
			float aimDist = Mathf.Sqrt(aim.x * aim.x + aim.y * aim.y);
			if (aimDist < 0.3f || aimDist > shootRange) return;
			if (!ShotIsClear(chest, aim.normalized, aimDist)) return;
		}
		else
		{
			Vector2 toPlayerDir = new Vector2(-side, 0f);
			if (!ShotIsClear(chest, toPlayerDir, Mathf.Abs(aimPoint.x - chest.x))) return;
		}

		float travel = Mathf.Abs(feet.x - myFeet.x) + Mathf.Abs(feet.y - myFeet.y) * 2f;
		float score = travel + Mathf.Abs(d - PrefDist) * 1.5f;
		if (side != mySide) score += crossPlayerPenalty;
		if (preferHighGround && feet.y >= targetFeetY + highGroundMinHeight) score -= highGroundBonus;
		if (m_hasSpot && (feet - m_spot).sqrMagnitude < 1f) score -= 2f; // don't dither between near-equal spots

		m_spots.Add(new Spot { feet = feet, score = score });
	}

	// ------------------------------------------------------------------ cooldown strafing

	private void Strafe(float adx, float dirX)
	{
		// Too close: back off first.
		if (adx < MinDist)
		{
			MoveHorizontal(-dirX, moveSpeed, !IsPerched);
			return;
		}

		// Drifted too far from the player: close in.
		if (adx > PrefDist + strafeRange)
		{
			MoveHorizontal(dirX, moveSpeed, !IsPerched);
			return;
		}

		float x = transform.position.x;
		if (!m_hasAnchor)
		{
			m_strafeAnchorX = x;
			m_hasAnchor = true;
		}

		bool atLimit = (x - m_strafeAnchorX) * m_strafeDir >= strafeRange;
		if (Time.time >= m_nextStrafeSwitch || atLimit)
		{
			m_strafeDir = -m_strafeDir;
			m_nextStrafeSwitch = Time.time + Random.Range(strafeInterval.x, strafeInterval.y);
		}

		// allowJump:false -> turns around at walls/ledges instead of hopping them while strafing.
		if (!MoveHorizontal(m_strafeDir, moveSpeed * strafeSpeedMultiplier, false))
		{
			m_strafeDir = -m_strafeDir;
			m_nextStrafeSwitch = Time.time + 0.3f;
		}
	}

	private IEnumerator ShootRoutine(Vector2 direction)
	{
		yield return Windup(windupTime);

		// Last safety check: if the shot got blocked while charging, don't waste the arrow into a wall.
		Vector2 from = BodyCenter;
		Vector2 spawnPos = from + direction * arrowSpawnDistance;
		float distToPlayer = Mathf.Clamp(Vector2.Dot(PlayerCenter - from, direction), arrowSpawnDistance + 0.5f, shootRange);
		if (!ShotIsClear(from, direction, distToPlayer))
		{
			SetAttackCooldown(0.4f);
			yield break;
		}

		float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
		RaiseAttackStruck();

		if (PoolManager.instance != null)
			PoolManager.instance.ReuseObject(arrowPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));

		SetAttackCooldown(shootCooldown);

		// Strafe around the spot it just fired from.
		m_strafeAnchorX = transform.position.x;
		m_hasAnchor = true;
		m_strafeDir = Random.value < 0.5f ? -1f : 1f;
		m_nextStrafeSwitch = Time.time + Random.Range(strafeInterval.x, strafeInterval.y);
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		Gizmos.color = Color.green;
		Gizmos.DrawWireSphere(transform.position, PrefDist);
		Gizmos.color = Color.magenta;
		Gizmos.DrawWireSphere(transform.position, MinDist);
		Gizmos.color = new Color(1f, 0.5f, 0f);
		Gizmos.DrawWireSphere(transform.position, shootRange);

		if (m_hasSpot)
		{
			Gizmos.color = Color.cyan;
			Gizmos.DrawWireCube(m_spot, new Vector3(0.5f, 0.5f, 0f));
		}
	}
}
