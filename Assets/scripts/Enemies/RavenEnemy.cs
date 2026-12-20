using System.Collections;
using UnityEngine;

/// <summary>
/// Fast, fragile flyer. It circles the player, then pulls back, shows a red dive line and dives along that locked line.
/// Only one Raven of a flock may dive at a time (a static dive lock). A hit during the windup cancels the dive;
/// a committed dive cannot be stopped. After the dive it drifts to a stop and takes extra damage (the reward window).
/// </summary>
public class RavenEnemy : FlyingEnemyBase
{
	private enum Phase { Orbit, Windup, Dive, Recovery }

	private const int maxHealthValue = 10; //Max health
	private const float orbitRadiusMin = 5f; //Smallest orbit radius
	private const float orbitRadiusMax = 6.5f; //Largest orbit radius
	private const float orbitHeightMin = 2.5f; //Lowest orbit height above the player's chest
	private const float orbitHeightMax = 4f; //Highest orbit height above the player's chest
	private const float orbitAngularSpeed = 40f; //Degrees per second around the player
	private const float orbitBobAmplitude = 0.4f; //Vertical bob size
	private const float orbitBobSpeed = 2.5f; //Vertical bob speed
	private const float ceilingMargin = 0.8f; //Gap kept under a ceiling

	private const int maxSimultaneousDivers = 1; //Ravens allowed to dive at once
	private const float diveRequestRange = 9f; //Player distance needed to ask for the dive lock
	private const float startCooldownMin = 1f; //Shortest first attack delay
	private const float startCooldownMax = 4f; //Longest first attack delay

	private const float diveWindup = 0.6f; //Charge-up before the dive
	private const float windupPullBack = 0.5f; //Distance pulled back during the windup
	private const float diveLineLength = 9f; //Length of the shown line
	private const float diveSpeed = 14f; //Dive speed
	private const float diveDistance = 9f; //Longest dive
	private const float diveBodyRadius = 0.4f; //Hit circle at the body
	private const int diveDamage = 10; //Dive damage
	private const float diveKnockback = 7f; //Knockback along the dive
	private const float recoveryTime = 0.6f; //Recovery after a normal dive
	private const float recoveryTimeAfterTerrain = 0.9f; //Recovery after hitting terrain
	private const float recoveryDamageMultiplier = 1.5f; //Damage multiplier during recovery
	private const float attackCooldown = 3f; //Cooldown after a dive
	private const float cancelledCooldown = 1.5f; //Cooldown after a cancelled dive
	private const float aimHeightOffset = 0f; //Extra height added to the chest aim point

	[Header("Prefab children")]
	[Tooltip("Thin red line shown during the dive warning.")]
	[SerializeField] private LineRenderer diveLine;
	[Tooltip("Dust that plays when it hits the ground.")]
	[SerializeField] private ParticleSystem dustFx;

	private static int s_activeDivers;

	private Phase m_phase = Phase.Orbit;
	private bool m_hasDiveLock;
	private Vector2 m_diveDirection = Vector2.right;
	private Vector2 m_diveOrigin;
	private bool m_showLine;

	/// <summary>Clears the shared dive counter so it never leaks between play sessions.</summary>
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		s_activeDivers = 0;
	}

	protected override int MaxHP => maxHealthValue;

	protected override int ModifyDamage(DamageInfo info)
	{
		float multiplier = m_phase == Phase.Recovery ? recoveryDamageMultiplier : 1f;
		return Mathf.RoundToInt(info.amount * multiplier);
	}

	protected override bool IgnoresTerrain => true;

	/// <summary>Hits stagger it except during the dive itself.</summary>
	protected override bool HitStaggers(DamageInfo info) => m_phase != Phase.Dive;

	protected override Vector2 ModifyKnockback(DamageInfo info)
	{
		// A committed dive keeps its velocity.
		return m_phase == Phase.Dive ? Rb.linearVelocity : info.knockback;
	}

	protected override void Awake()
	{
		base.Awake();

		// No collision with walls or tiles, so it can always reach the player. Hits from the player still land.
		foreach (var body in GetComponents<Collider2D>()) body.excludeLayers |= GroundMask;

		// Staggered flocks: each Raven waits a different time before its first dive.
		SetAttackCooldown(Random.Range(startCooldownMin, startCooldownMax));
		if (diveLine != null)
		{
			diveLine.useWorldSpace = true;
			diveLine.positionCount = 2;
			diveLine.enabled = false;
		}
	}

	private void Update()
	{
		// A hit can cancel the dive routine mid-way: give the lock back and tidy up.
		if (m_phase != Phase.Orbit && !IsAttacking && !IsDead)
		{
			ReleaseDiveLock();
			m_phase = Phase.Orbit;
			HideDiveLine();
			SetAttackCooldown(cancelledCooldown);
		}

		if (m_showLine) UpdateDiveLine();
	}

	protected override void Think()
	{
		Vector2 playerCenter = PlayerCenter;
		float distance = Vector2.Distance(transform.position, playerCenter);

		Vector2 orbitCenter = playerCenter + Vector2.up * OrbitHeight(playerCenter);
		Orbit(orbitCenter, OrbitRadius, orbitAngularSpeed, orbitBobAmplitude, orbitBobSpeed);

		if (AttackReady && distance <= diveRequestRange && TryTakeDiveLock())
			StartAttack(DiveRoutine());
	}

	private float OrbitRadius => Mathf.Lerp(orbitRadiusMin, orbitRadiusMax, (Personality + 1f) * 0.5f);

	/// <summary>Height above the player's chest, shortened if a ceiling is in the way.</summary>
	private float OrbitHeight(Vector2 playerCenter)
	{
		float height = Mathf.Lerp(orbitHeightMin, orbitHeightMax, (Personality + 1f) * 0.5f);
		if (IgnoresTerrain || GroundMask.value == 0) return height;

		RaycastHit2D ceiling = Physics2D.Raycast(playerCenter, Vector2.up, height + ceilingMargin, GroundMask);
		if (ceiling.collider != null) height = Mathf.Max(0.5f, ceiling.distance - ceilingMargin);
		return height;
	}

	// ------------------------------------------------------------------ dive lock

	private bool TryTakeDiveLock()
	{
		if (m_hasDiveLock) return true;
		if (s_activeDivers >= maxSimultaneousDivers) return false;

		s_activeDivers++;
		m_hasDiveLock = true;
		return true;
	}

	private void ReleaseDiveLock()
	{
		if (!m_hasDiveLock) return;

		m_hasDiveLock = false;
		s_activeDivers = Mathf.Max(0, s_activeDivers - 1);
	}

	protected override void OnDeath()
	{
		ReleaseDiveLock();
		HideDiveLine();
	}

	protected override void OnDestroy()
	{
		ReleaseDiveLock();
		base.OnDestroy();
	}

	// ------------------------------------------------------------------ the dive

	private IEnumerator DiveRoutine()
	{
		// Windup: lock the target, hover, pull back and show the line.
		m_phase = Phase.Windup;
		Vector2 lockedPoint = PlayerCenter + Vector2.up * aimHeightOffset;
		m_diveDirection = (lockedPoint - (Vector2)transform.position).normalized;
		if (m_diveDirection.sqrMagnitude < 0.01f) m_diveDirection = FacingRight ? Vector2.right : Vector2.left;

		FaceDirection(m_diveDirection.x);
		Rb.linearVelocity = -m_diveDirection * (windupPullBack / diveWindup);
		m_showLine = true;
		if (diveLine != null) diveLine.enabled = true;

		yield return Windup(diveWindup);

		// Dive along the locked line.
		m_phase = Phase.Dive;
		m_showLine = false;
		HideDiveLine();
		RaiseAttackStruck();

		m_diveOrigin = transform.position;
		bool hitTerrain = false;
		bool hitPlayer = false;
		Rb.linearVelocity = m_diveDirection * diveSpeed;

		while (Vector2.Distance(transform.position, m_diveOrigin) < diveDistance)
		{
			Vector2 center = transform.position;

			if (TryHitPlayer(center))
			{
				hitPlayer = true;
				break;
			}

			if (!IgnoresTerrain && GroundMask.value != 0 && Physics2D.OverlapCircle(center, diveBodyRadius, GroundMask) != null)
			{
				hitTerrain = true;
				break;
			}

			Rb.linearVelocity = m_diveDirection * diveSpeed;
			yield return new WaitForFixedUpdate();
		}

		// Recovery: slow to a stop and drift.
		m_phase = Phase.Recovery;
		ReleaseDiveLock();
		if (hitTerrain && dustFx != null) dustFx.Play();

		float duration = hitTerrain ? recoveryTimeAfterTerrain : recoveryTime;
		Vector2 startVelocity = hitPlayer ? Vector2.zero : Rb.linearVelocity;
		float timer = 0f;
		while (timer < duration)
		{
			timer += Time.deltaTime;
			Rb.linearVelocity = Vector2.Lerp(hitTerrain ? Vector2.zero : startVelocity, Vector2.zero, timer / duration);
			yield return null;
		}

		StopFlying();
		m_phase = Phase.Orbit;
		SetAttackCooldown(attackCooldown);
	}

	private bool TryHitPlayer(Vector2 center)
	{
		foreach (var hit in Physics2D.OverlapCircleAll(center, diveBodyRadius))
		{
			if (!hit.CompareTag("Player")) continue;

			var damageable = hit.GetComponentInParent<IDamageable>();
			if (damageable == null) continue;

			damageable.TakeDamage(new DamageInfo(diveDamage, m_diveDirection * diveKnockback, isProjectile: false));
			return true;
		}

		return false;
	}

	private void UpdateDiveLine()
	{
		if (diveLine == null) return;

		Vector3 start = transform.position;
		diveLine.SetPosition(0, start);
		diveLine.SetPosition(1, start + (Vector3)(m_diveDirection * diveLineLength));
	}

	private void HideDiveLine()
	{
		m_showLine = false;
		if (diveLine != null) diveLine.enabled = false;
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		// Orbit ring around the player and the dive request range.
		Vector3 center = Player != null ? Player.position : transform.position;
		Gizmos.color = new Color(0.6f, 0.3f, 1f);
		Gizmos.DrawWireSphere(center + Vector3.up * orbitHeightMin, orbitRadiusMin);
		Gizmos.DrawWireSphere(center + Vector3.up * orbitHeightMax, orbitRadiusMax);
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(center, diveRequestRange);

		// Dive line and dive range.
		Gizmos.color = Color.red;
		Vector2 direction = m_diveDirection;
		Gizmos.DrawLine(transform.position, transform.position + (Vector3)(direction * diveLineLength));
		Gizmos.DrawWireSphere(transform.position + (Vector3)(direction * diveDistance), diveBodyRadius);
	}
}
