using System.Collections;
using UnityEngine;

/// <summary>
/// Huge, slow, mossy brute. Walks and jumps like a Zombie (but rarely and heavily). Every hard landing sends two ground
/// shockwaves left and right that raise the floor tiles. Up close he swings a slow slam that hurts and stuns.
/// He has super-armor (hits never stun him) and is weak to ranged damage (Missile and Beam do double).
/// </summary>
public class MoundEnemy : EnemyBase
{
	private const int maxHealthValue = 90; //Max health
	private const float moveSpeed = 1.2f; //Walking speed
	private const float heavyJumpForce = 10f; //Jump force
	private const float heavyJumpCooldown = 3.5f; //Seconds between jumps
	private const float knockbackKept = 0.2f; //Share of knockback that moves him
	private const float rangedMultiplier = 2f; //Missile and Beam damage multiplier

	private const float slamStartRange = 1.8f; //Distance to the player that starts a slam
	private const float slamWindup = 1.2f; //Slam charge-up
	private const float slamRadius = 1.6f; //Slam hit circle radius
	private const int slamDamage = 25; //Slam damage
	private const float slamKnockback = 10f; //Slam knockback
	private const float slamStun = 1f; //Player stun after a slam
	private const float slamCooldown = 3f; //Cooldown after a slam

	private const float minFallForShockwave = 0.8f; //Smallest fall that sends a wave
	private const float minAliveForShockwave = 0.5f; //Seconds alive before landings count (skips the spawn drop)
	private const float shakeMagnitude = 0.12f; //Camera shake strength on landing
	private const float shakeDuration = 0.25f; //Camera shake length on landing
	private const int shockwavePoolSize = 4; //Pooled shockwaves
	private const float landingMarkRayLength = 30f; //How far down the landing mark looks

	[Header("Slam")]
	[Tooltip("Centre of the slam circle in front of the Mound (X is flipped with facing).")]
	[SerializeField] private Vector2 slamOffset = new Vector2(1.2f, 0f);

	[Header("Shockwave")]
	[Tooltip("Prefab with a MoundShockwave component. Pooled at Start.")]
	[SerializeField] private GameObject shockwavePrefab;
	[Tooltip("Where the waves start, relative to the feet.")]
	[SerializeField] private Vector2 shockwaveSpawnOffset = new Vector2(0f, 0.1f);

	[Header("Prefab children")]
	[Tooltip("Dark circle shown on the ground under him while airborne.")]
	[SerializeField] private Transform landingMark;
	[Tooltip("Particle system that plays on landing.")]
	[SerializeField] private ParticleSystem dustFx;

	private float m_spawnTime;

	protected override int MaxHP => maxHealthValue;
	protected override float JumpForceValue => heavyJumpForce;
	protected override float JumpCooldownValue => heavyJumpCooldown;

	/// <summary>Super-armor: hits never stun him, the 0.15 s knockback lock would otherwise freeze him under Missile fire.</summary>
	protected override bool HitStaggers(DamageInfo info) => false;

	protected override Vector2 ModifyKnockback(DamageInfo info) => info.knockback * knockbackKept;

	protected override int ModifyDamage(DamageInfo info)
	{
		float multiplier = (info.source == DamageSource.Missile || info.source == DamageSource.Beam) ? rangedMultiplier : 1f;
		return Mathf.RoundToInt(info.amount * multiplier);
	}

	protected override void Awake()
	{
		base.Awake();
		m_spawnTime = Time.time;
		if (landingMark != null) landingMark.gameObject.SetActive(false);
	}

	private void Start()
	{
		if (shockwavePrefab == null || PoolManager.instance == null) return;

		if (!PoolManager.instance.HasPool(shockwavePrefab))
			PoolManager.instance.CreatePool(shockwavePrefab, shockwavePoolSize);
	}

	private void Update()
	{
		UpdateLandingMark();
	}

	protected override void Think()
	{
		Vector2 toPlayer = Player.position - transform.position;

		if (Mathf.Abs(toPlayer.x) > 0.1f)
			FaceDirection(toPlayer.x);

		if (AttackReady && toPlayer.magnitude <= slamStartRange)
		{
			StopHorizontal();
			StartAttack(SlamRoutine());
			return;
		}

		if (FollowPathTo(ChaseGoal, moveSpeed)) return;

		if (Mathf.Abs(toPlayer.x) <= 0.1f)
		{
			StopHorizontal();
			return;
		}

		MoveHorizontal(toPlayer.x, moveSpeed);
	}

	protected override void OnLanded(float fallHeight)
	{
		if (dustFx != null && fallHeight >= minFallForShockwave) dustFx.Play();

		if (fallHeight < minFallForShockwave) return;
		if (Time.time - m_spawnTime <= minAliveForShockwave) return;

		SpawnShockwaves(fallHeight);

		if (CameraFollow.Current != null)
			CameraFollow.Current.Shake(shakeMagnitude, shakeDuration);
	}

	/// <summary>Spawns the left and right ground waves from the pool.</summary>
	private void SpawnShockwaves(float fallHeight)
	{
		if (shockwavePrefab == null || PoolManager.instance == null) return;

		Vector2 origin = FeetPos + shockwaveSpawnOffset;
		for (int side = -1; side <= 1; side += 2)
		{
			GameObject wave = PoolManager.instance.ReuseObject(shockwavePrefab, origin, Quaternion.identity);
			if (wave == null) continue;

			var shockwave = wave.GetComponent<MoundShockwave>();
			if (shockwave != null) shockwave.Launch(side, fallHeight);
		}
	}

	private void UpdateLandingMark()
	{
		if (landingMark == null) return;

		bool airborne = !IsDead && !OnGround && GroundMask.value != 0;
		if (landingMark.gameObject.activeSelf != airborne) landingMark.gameObject.SetActive(airborne);
		if (!airborne) return;

		RaycastHit2D hit = Physics2D.Raycast(FeetPos, Vector2.down, landingMarkRayLength, GroundMask);
		if (hit.collider != null)
			landingMark.position = new Vector3(hit.point.x, hit.point.y + 0.02f, landingMark.position.z);
	}

	private IEnumerator SlamRoutine()
	{
		yield return Windup(slamWindup);
		RaiseAttackStruck();

		float facing = FacingRight ? 1f : -1f;
		Vector2 center = (Vector2)transform.position + new Vector2(slamOffset.x * facing, slamOffset.y);

		foreach (var hit in Physics2D.OverlapCircleAll(center, slamRadius))
		{
			if (!hit.CompareTag("Player")) continue;

			var damageable = hit.GetComponentInParent<IDamageable>();
			if (damageable == null) continue;

			Vector2 knockDir = new Vector2(facing, 0.3f).normalized;
			damageable.TakeDamage(new DamageInfo(slamDamage, knockDir * slamKnockback, isProjectile: false, source: DamageSource.Melee, stunDuration: slamStun));
			break;
		}

		SetAttackCooldown(slamCooldown);
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		float facing = FacingRight ? 1f : -1f;
		Gizmos.color = Color.red;
		Gizmos.DrawWireSphere((Vector2)transform.position + new Vector2(slamOffset.x * facing, slamOffset.y), slamRadius);
		Gizmos.DrawWireSphere(transform.position, slamStartRange);

		// Wave range (min and max) and ripple column width along the floor.
		Gizmos.color = new Color(0.5f, 1f, 0.3f);
		Vector3 floor = transform.position + Vector3.down * 0.5f;
		Gizmos.DrawLine(floor + Vector3.left * 6f, floor + Vector3.right * 6f);
		Gizmos.color = new Color(0.3f, 0.8f, 0.2f);
		Gizmos.DrawLine(floor + Vector3.left * 10f + Vector3.up * 0.1f, floor + Vector3.right * 10f + Vector3.up * 0.1f);
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireCube(floor + Vector3.right * 1.5f, new Vector3(1f, 0.4f, 0f));
	}
}
