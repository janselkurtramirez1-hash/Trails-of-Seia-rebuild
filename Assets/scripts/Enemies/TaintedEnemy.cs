using System.Collections;
using UnityEngine;

/// <summary>
/// Skeleton knight with a shield. Hits from the front do nothing, hits from behind do 2.5x damage. He bashes forward in a
/// straight dash that stuns the player, and he turns slowly: the player has to get on the other side of him and stay there
/// for a moment before he faces them. A bash into a wall dazes him (shield down, everything hurts normally).
/// The prefab is built facing right: front on +X (shield), back on -X (cape).
/// </summary>
public class TaintedEnemy : EnemyBase
{
	private enum Phase { Idle, Windup, Dash, Dazed, Recovery }

	private const int maxHealthValue = 40; //Max health
	private const float moveSpeed = 1.8f; //Walking speed
	private const float approachStopDistance = 2.5f; //He stops walking this close
	private const float backDamageMultiplier = 2.5f; //Damage multiplier for hits from behind
	private const float frontPushLimit = 2f; //Largest sideways push from a blocked front hit
	private const float backKnockbackKept = 0.5f; //Share of knockback that moves him when hit from behind
	private const float turnDelay = 0.7f; //Seconds the player must be behind him before he turns

	private const float bashTriggerRangeX = 6f; //Horizontal range that starts a bash
	private const float bashTriggerRangeY = 1.5f; //Vertical range that starts a bash
	private const float bashWindup = 0.8f; //Bash charge-up
	private const float bashSpeed = 14f; //Dash speed
	private const float bashDistance = 7f; //Dash length
	private const int bashDamage = 12; //Dash damage
	private const float bashKnockbackAlong = 10f; //Knockback along the dash
	private const float bashKnockbackUp = 3f; //Upward knockback
	private const float bashStun = 0.8f; //Player stun
	private const float wallCheckDistance = 0.5f; //Wall feeler length in front of the body
	private const float ledgeCheckForward = 0.6f; //Ledge feeler distance in front of the feet
	private const float ledgeCheckDown = 0.6f; //Ledge feeler depth below the feet
	private const float ledgeCheckRadius = 0.15f; //Ledge feeler size
	private const float dazeDuration = 1.5f; //Daze after a wall hit
	private const float recoveryDuration = 1f; //Recovery after a normal bash
	private const float bashCooldown = 2.2f; //Cooldown after a bash
	private const float shakeMagnitude = 0.08f; //Camera shake strength on a wall hit
	private const float shakeDuration = 0.2f; //Camera shake length on a wall hit
	private const float glowPulseSpeed = 12f; //Back glow pulse speed
	private const float shieldLoweredAngle = -70f; //Shield rotation when dazed

	[Header("Bash")]
	[Tooltip("Size of the hit box in front of the shield while dashing.")]
	[SerializeField] private Vector2 bashHitSize = new Vector2(0.8f, 1.4f);

	[Header("Prefab children")]
	[Tooltip("The shield under Visual. Lowered when dazed.")]
	[SerializeField] private Transform shield;
	[Tooltip("Red glow on the back. Pulses during recovery.")]
	[SerializeField] private SpriteRenderer backGlow;
	[Tooltip("Translucent red strip shown along the dash path during the windup.")]
	[SerializeField] private SpriteRenderer bashLane;
	[Tooltip("Plays on a blocked hit and on a wall hit.")]
	[SerializeField] private ParticleSystem sparkFx;

	private Phase m_phase = Phase.Idle;
	private float m_behindTimer;
	private Quaternion m_shieldRestRotation;
	private Collider2D m_bodyCollider;

	protected override int MaxHP => maxHealthValue;

	/// <summary>He moves under his own control during the dash only.</summary>
	protected override bool FreezeDuringAttack => m_phase != Phase.Dash;

	private Vector2 FacingVector => FacingRight ? Vector2.right : Vector2.left;

	/// <summary>True when the hit travels the way he faces, meaning it came from behind.</summary>
	private bool IsFromBehind(DamageInfo info)
	{
		return Vector2.Dot(info.knockback, FacingVector) > 0f;
	}

	protected override int ModifyDamage(DamageInfo info)
	{
		if (m_phase == Phase.Dazed) return info.amount;
		if (IsFromBehind(info)) return Mathf.RoundToInt(info.amount * backDamageMultiplier);
		return 0;
	}

	protected override Vector2 ModifyKnockback(DamageInfo info)
	{
		// He never moves during a bash.
		if (m_phase == Phase.Dash) return Rb.linearVelocity;
		return info.knockback * backKnockbackKept;
	}

	protected override bool HitStaggers(DamageInfo info)
	{
		return m_phase != Phase.Dash && IsFromBehind(info);
	}

	protected override void OnHitBlocked(DamageInfo info)
	{
		if (sparkFx != null) sparkFx.Play();

		// A small shove from the front, but never from the Beam (its repeated ticks must not slide him) and never mid-attack.
		if (info.source == DamageSource.Beam || m_phase != Phase.Idle) return;
		float push = Mathf.Clamp(info.knockback.x, -frontPushLimit, frontPushLimit);
		Rb.linearVelocity = new Vector2(push, Rb.linearVelocity.y);
	}

	protected override void Awake()
	{
		base.Awake();
		m_bodyCollider = GetComponent<Collider2D>();
		if (shield != null) m_shieldRestRotation = shield.localRotation;
		SetBashVisuals(false);
	}

	protected override void Think()
	{
		// A hit from behind can cancel the bash mid-way: clean up what the routine left on.
		if (m_phase != Phase.Idle && !IsAttacking) ResetBashState();

		float dx = Player.position.x - transform.position.x;
		float dy = Player.position.y - transform.position.y;
		float playerSide = dx >= 0f ? 1f : -1f;
		float facing = FacingRight ? 1f : -1f;

		// Slow turning: the player has to stay on the other side for a while.
		if (playerSide != facing)
		{
			StopHorizontal();
			m_behindTimer += Time.fixedDeltaTime;
			if (m_behindTimer >= turnDelay)
			{
				FaceDirection(playerSide);
				m_behindTimer = 0f;
			}
			return;
		}

		m_behindTimer = 0f;

		if (AttackReady && Mathf.Abs(dx) <= bashTriggerRangeX && Mathf.Abs(dy) <= bashTriggerRangeY)
		{
			StopHorizontal();
			StartAttack(BashRoutine());
			return;
		}

		if (Mathf.Abs(dx) <= approachStopDistance)
		{
			StopHorizontal();
			return;
		}

		if (FollowPathTo(ChaseGoal, moveSpeed)) return;
		MoveHorizontal(dx, moveSpeed);
	}

	// ------------------------------------------------------------------ the bash

	private IEnumerator BashRoutine()
	{
		float direction = FacingRight ? 1f : -1f;

		m_phase = Phase.Windup;
		if (bashLane != null) bashLane.enabled = true;
		yield return Windup(bashWindup);
		if (bashLane != null) bashLane.enabled = false;

		RaiseAttackStruck();
		m_phase = Phase.Dash;

		bool hitWall = false;
		float startX = transform.position.x;

		while (Mathf.Abs(transform.position.x - startX) < bashDistance)
		{
			if (WallAhead(direction))
			{
				hitWall = true;
				break;
			}
			if (!GroundAhead(direction)) break; // stops at ledges
			if (TryHitPlayer(direction)) break;

			Rb.linearVelocity = new Vector2(direction * bashSpeed, Rb.linearVelocity.y);
			yield return new WaitForFixedUpdate();
		}

		Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);

		if (hitWall)
		{
			m_phase = Phase.Dazed;
			if (shield != null) shield.localRotation = Quaternion.Euler(0f, 0f, shieldLoweredAngle);
			if (sparkFx != null) sparkFx.Play();
			if (CameraFollow.Current != null) CameraFollow.Current.Shake(shakeMagnitude, shakeDuration);
			yield return new WaitForSeconds(dazeDuration);
		}
		else
		{
			m_phase = Phase.Recovery;
			float timer = 0f;
			if (backGlow != null) backGlow.enabled = true;
			while (timer < recoveryDuration)
			{
				timer += Time.deltaTime;
				if (backGlow != null)
				{
					Color glow = backGlow.color;
					glow.a = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(timer * glowPulseSpeed));
					backGlow.color = glow;
				}
				yield return null;
			}
		}

		ResetBashState();
		SetAttackCooldown(bashCooldown);
	}

	private void ResetBashState()
	{
		m_phase = Phase.Idle;
		m_behindTimer = 0f;
		SetBashVisuals(false);
		if (shield != null) shield.localRotation = m_shieldRestRotation;
	}

	private void SetBashVisuals(bool on)
	{
		if (bashLane != null) bashLane.enabled = on;
		if (backGlow != null) backGlow.enabled = on;
	}

	private bool WallAhead(float direction)
	{
		Vector2 origin = m_bodyCollider != null ? (Vector2)m_bodyCollider.bounds.center : (Vector2)transform.position;
		float halfWidth = m_bodyCollider != null ? m_bodyCollider.bounds.extents.x : 0.4f;
		return Physics2D.Raycast(origin, new Vector2(direction, 0f), halfWidth + wallCheckDistance, GroundMask).collider != null;
	}

	private bool GroundAhead(float direction)
	{
		Vector2 feet = FeetPos;
		Vector2 probe = feet + new Vector2(direction * ledgeCheckForward, -ledgeCheckDown);
		return Physics2D.OverlapCircle(probe, ledgeCheckRadius, GroundMask) != null;
	}

	/// <summary>Checks a box in front of the shield. Returns true when the player was hit (the dash then ends).</summary>
	private bool TryHitPlayer(float direction)
	{
		Bounds body = m_bodyCollider != null ? m_bodyCollider.bounds : new Bounds(transform.position, Vector3.one);
		Vector2 center = new Vector2(body.center.x + direction * (body.extents.x + bashHitSize.x * 0.5f), body.center.y);

		foreach (var hit in Physics2D.OverlapBoxAll(center, bashHitSize, 0f))
		{
			if (!hit.CompareTag("Player")) continue;

			var damageable = hit.GetComponentInParent<IDamageable>();
			if (damageable == null) continue;

			Vector2 knockback = new Vector2(direction * bashKnockbackAlong, bashKnockbackUp);
			damageable.TakeDamage(new DamageInfo(bashDamage, knockback, isProjectile: false, source: DamageSource.Melee, stunDuration: bashStun));
			return true;
		}

		return false;
	}

	protected override void OnDeath()
	{
		SetBashVisuals(false);
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		float facing = FacingRight ? 1f : -1f;

		// Bash trigger range and dash lane.
		Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
		Gizmos.DrawWireCube(transform.position, new Vector3(bashTriggerRangeX * 2f, bashTriggerRangeY * 2f, 0f));
		Gizmos.color = Color.red;
		Gizmos.DrawLine(transform.position, transform.position + Vector3.right * facing * bashDistance);

		// Hit box at the end of the shield.
		Gizmos.DrawWireCube(transform.position + Vector3.right * facing * (0.5f + bashHitSize.x * 0.5f), new Vector3(bashHitSize.x, bashHitSize.y, 0f));
	}
}
