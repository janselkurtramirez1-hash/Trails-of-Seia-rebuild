using System.Collections;
using UnityEngine;

/// <summary>
/// Common melee enemy: walks up to the player (jumping over terrain), stops, charges up
/// (shrinking ring), then swings. While the attack is on cooldown it doesn't stand still —
/// it paces back and forth around the player.
/// </summary>
public class ZombieEnemy : EnemyBase
{
	[Header("Movement")]
	[SerializeField] private float moveSpeed = 2f;

	[Header("Attack")]
	[SerializeField] private int attackDamage = 10;
	[Tooltip("Knockback applied to the PLAYER when the swing connects.")]
	[SerializeField] private float attackKnockbackForce = 8f;
	[Tooltip("Starts charging up once the player is this close.")]
	[SerializeField] private float attackStartRange = 1.2f;
	[Tooltip("Charge-up time = how long the ring takes to shrink. Player's window to dodge.")]
	[SerializeField] private float windupTime = 0.6f;
	[Tooltip("Hit area centre in front of the zombie (X is flipped automatically with facing).")]
	[SerializeField] private Vector2 attackHitOffset = new Vector2(0.8f, 0f);
	[SerializeField] private float attackHitRadius = 0.9f;
	[Tooltip("Time before it can attack again — it repositions during this.")]
	[SerializeField] private float attackCooldown = 1.2f;

	[Header("Repositioning (while attack is on cooldown)")]
	[Tooltip("It picks a spot this far from the player (min..max, on X) and walks to it.")]
	[SerializeField] private float repositionMinDistance = 1.8f;
	[SerializeField] private float repositionMaxDistance = 3.5f;
	[SerializeField] private float repositionSpeedMultiplier = 0.8f;
	[Tooltip("It re-picks a new spot every random time between X and Y seconds, so it keeps moving.")]
	[SerializeField] private Vector2 repositionInterval = new Vector2(0.5f, 1f);
	[Tooltip("Chance it picks a spot on the side it's already on (backs off). Otherwise it walks past the player to the other side.")]
	[Range(0f, 1f)]
	[SerializeField] private float stayOnSameSideChance = 0.7f;

	private float m_repositionOffset;
	private float m_nextRepositionPick;

	protected override void Think()
	{
		Vector2 toPlayer = Player.position - transform.position;

		if (Mathf.Abs(toPlayer.x) > 0.1f)
			FaceDirection(toPlayer.x);

		if (AttackReady)
		{
			if (toPlayer.magnitude <= attackStartRange)
			{
				StopHorizontal();
				StartAttack(AttackRoutine());
				return;
			}

			// Follow a planned route (walk / jump / drop) to wherever the player is standing.
			if (FollowPathTo(ChaseGoal, moveSpeed)) return;

			// No route (pathfinding off, or it has arrived): plain walk at the player.
			if (Mathf.Abs(toPlayer.x) <= 0.1f)
			{
				StopHorizontal();
				return;
			}

			MoveHorizontal(toPlayer.x, moveSpeed);
			return;
		}

		Reposition(toPlayer);
	}

	private void Reposition(Vector2 toPlayer)
	{
		if (Time.time >= m_nextRepositionPick)
		{
			// Side the zombie is currently on, relative to the player.
			float side = Mathf.Sign(-toPlayer.x);
			if (Random.value > stayOnSameSideChance) side = -side;

			m_repositionOffset = side * Random.Range(repositionMinDistance, repositionMaxDistance);
			m_nextRepositionPick = Time.time + Random.Range(repositionInterval.x, repositionInterval.y);
		}

		float targetX = Player.position.x + m_repositionOffset;
		float dx = targetX - transform.position.x;

		if (Mathf.Abs(dx) <= 0.15f)
		{
			StopHorizontal();
			return;
		}

		// allowJump:false -> turns around at walls/ledges instead of hopping them while pacing.
		if (!MoveHorizontal(dx, moveSpeed * repositionSpeedMultiplier, false))
		{
			m_repositionOffset = -m_repositionOffset;
			m_nextRepositionPick = Time.time + 0.3f;
		}
	}

	private IEnumerator AttackRoutine()
	{
		yield return Windup(windupTime);
		RaiseAttackStruck();

		float facing = FacingRight ? 1f : -1f;
		Vector2 center = (Vector2)transform.position + new Vector2(attackHitOffset.x * facing, attackHitOffset.y);

		foreach (var hit in Physics2D.OverlapCircleAll(center, attackHitRadius))
		{
			if (!hit.CompareTag("Player")) continue;

			var damageable = hit.GetComponentInParent<IDamageable>();
			if (damageable == null) continue;

			Vector2 knockDir = (Vector2)hit.transform.position - (Vector2)transform.position;
			if (knockDir.sqrMagnitude < 0.0001f) knockDir = Vector2.up;
			knockDir.Normalize();

			damageable.TakeDamage(new DamageInfo(attackDamage, knockDir * attackKnockbackForce, isProjectile: false));
			break;
		}

		SetAttackCooldown(attackCooldown);

		// Start repositioning immediately after the swing.
		m_nextRepositionPick = 0f;
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		Gizmos.color = Color.red;
		float facing = FacingRight ? 1f : -1f;
		Gizmos.DrawWireSphere((Vector2)transform.position + new Vector2(attackHitOffset.x * facing, attackHitOffset.y), attackHitRadius);
		Gizmos.DrawWireSphere(transform.position, attackStartRange);
	}
}
