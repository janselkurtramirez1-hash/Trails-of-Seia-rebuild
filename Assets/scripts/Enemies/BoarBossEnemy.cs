using System.Collections;
using UnityEngine;

public class BoarBossEnemy : EnemyBase
{
	private const float entranceSpeed = 9f;
	private const float entranceInset = 4f;
	private const float spawnMargin = 3f;
	private const float idleBetweenAttacks = 1.1f;
	private const float recoveryTime = 0.8f;

	private const float dashWindupTime = 0.9f;
	private const float dashSpeed = 16f;
	private const float dashMaxTime = 1.8f;
	private const float dashOvershoot = 3f;
	private const int dashDamage = 22;
	private const float dashKnockback = 12f;
	private const float dashStun = 0.4f;
	private const float reboundSpeed = 9f;
	private const float reboundTime = 0.45f;

	private const int tantrumStomps = 3;
	private const float stompWindup = 0.6f;
	private const float stompGap = 0.35f;
	private const float tantrumShakeMagnitude = 0.35f;
	private const float tantrumShakeDuration = 0.4f;
	private const float waveFallHeight = 3f;
	private const float waveRangeScale = 1.8f;
	private const float waveHeightScale = 2.2f;
	private const float waveSpeedScale = 1.15f;
	private const int debrisMin = 4;
	private const int debrisMax = 5;
	private const int debrisDamage = 12;
	private const float debrisSideSpeedMin = 2f;
	private const float debrisSideSpeedMax = 9f;
	private const float debrisUpSpeedMin = 9f;
	private const float debrisUpSpeedMax = 14f;
	private const float debrisSize = 0.4f;

	private const float farDistance = 9f;
	private const float hopWindup = 0.5f;
	private const float hopTime = 0.9f;
	private const float hopMaxSpeed = 20f;
	private const int slamDamage = 25;
	private const float slamPadding = 0.8f;
	private const float slamKnockback = 11f;
	private const float slamStun = 0.5f;
	private const float slamShakeMagnitude = 0.5f;
	private const float slamShakeDuration = 0.45f;
	private const float slamRecovery = 1.1f;

	private const int shockwavePoolSize = 8;
	private const float shieldBreakShakeMagnitude = 0.4f;
	private const float bashShakeMagnitude = 0.2f;

	[Header("Health")]
	[SerializeField] private int maxHealthValue = 400;
	[SerializeField] private int maxShieldHealth = 3;
	[SerializeField] private float stunDuration = 3f;
	[SerializeField] private float stunDamageMultiplier = 1.5f;

	[Header("Shield")]
	[Tooltip("Optional. Shown while the shield health is above zero and hidden when it breaks.")]
	[SerializeField] private GameObject shieldVisual;

	[Header("Ground waves")]
	[Tooltip("Same prefab the Mound uses (has MoundShockwave). Pooled at Start.")]
	[SerializeField] private GameObject shockwavePrefab;
	[SerializeField] private Vector2 shockwaveSpawnOffset = new Vector2(0f, 0.1f);

	[Header("Debris")]
	[SerializeField] private Sprite debrisSprite;
	[SerializeField] private Color debrisColor = new Color(0.45f, 0.35f, 0.25f, 1f);

	public event System.Action ShieldChanged;
	public event System.Action ShieldBroken;
	public event System.Action Stunned;

	public int ShieldHealth => m_shieldHealth;
	public int MaxShieldHealth => maxShieldHealth;
	public bool IsStunned => m_stunned;

	private int m_shieldHealth;
	private bool m_stunned;
	private bool m_entering;
	private bool m_moving;
	private bool m_lastWasTantrum;
	private Collider2D m_bossCol;
	private Collider2D m_targetCol;
	private ShieldSkill m_shield;

	protected override int MaxHP => maxHealthValue;
	protected override bool FreezeDuringAttack => !m_moving;
	protected override bool HitStaggers(DamageInfo info) => false;
	protected override Vector2 ModifyKnockback(DamageInfo info) => Vector2.zero;
	protected override bool ShouldHopToHigherPlayer => false;

	protected override int ModifyDamage(DamageInfo info)
	{
		if (m_entering || m_shieldHealth > 0) return 0;
		return m_stunned ? Mathf.RoundToInt(info.amount * stunDamageMultiplier) : info.amount;
	}

	protected override void Awake()
	{
		base.Awake();
		m_bossCol = GetComponent<Collider2D>();
		if (m_bossCol == null) m_bossCol = GetComponentInChildren<Collider2D>();
		m_shieldHealth = maxShieldHealth;
		SetAlwaysAggro(true);
		UpdateShieldVisual();
	}

	private void Start()
	{
		if (shockwavePrefab != null && PoolManager.instance != null && !PoolManager.instance.HasPool(shockwavePrefab))
			PoolManager.instance.CreatePool(shockwavePrefab, shockwavePoolSize);

		StartAttack(EntranceRoutine());
	}

	protected override void Think()
	{
		Vector2 toPlayer = Player.position - transform.position;
		FaceDirection(toPlayer.x);
		StopHorizontal();

		if (!AttackReady) return;

		if (Mathf.Abs(toPlayer.x) > farDistance)
		{
			m_lastWasTantrum = false;
			StartAttack(HopSlamRoutine());
		}
		else if (!m_lastWasTantrum && Random.value < 0.5f)
		{
			m_lastWasTantrum = true;
			StartAttack(TantrumRoutine());
		}
		else
		{
			m_lastWasTantrum = false;
			StartAttack(ChargeRoutine());
		}
	}

	private IEnumerator EntranceRoutine()
	{
		m_entering = true;
		m_moving = true;

		Camera cam = Camera.main;
		if (cam != null)
		{
			float half = cam.orthographicSize * cam.aspect;
			float startX = cam.transform.position.x + half + spawnMargin;
			float pivotToFeet = Rb.position.y - FeetPos.y;
			float y = Rb.position.y;

			RaycastHit2D floor = Physics2D.Raycast(new Vector2(startX, Rb.position.y + 4f), Vector2.down, 25f, GroundMask);
			if (floor.collider != null) y = floor.point.y + pivotToFeet + 0.02f;

			Rb.position = new Vector2(startX, y);
			transform.position = new Vector3(startX, y, transform.position.z);
			Rb.linearVelocity = Vector2.zero;
			FaceDirection(-1f);

			while (cam != null && Rb.position.x > cam.transform.position.x + half - entranceInset)
			{
				Rb.linearVelocity = new Vector2(-entranceSpeed, Rb.linearVelocity.y);
				yield return new WaitForFixedUpdate();
			}
		}

		StopHorizontal();
		m_entering = false;
		m_moving = false;
		SetAttackCooldown(idleBetweenAttacks);
	}

	private IEnumerator ChargeRoutine()
	{
		FaceDirection(Player.position.x - transform.position.x);
		yield return Windup(dashWindupTime);

		FaceDirection(Player.position.x - transform.position.x);
		float dir = FacingRight ? 1f : -1f;
		float targetX = Player.position.x + dir * dashOvershoot;
		bool shieldWasBroken = m_shieldHealth <= 0;
		bool bashed = false;
		bool contacted = false;

		m_moving = true;
		for (float t = 0f; t < dashMaxTime; t += Time.fixedDeltaTime)
		{
			if (!GroundAhead(dir) || WallAhead(dir)) break;

			Rb.linearVelocity = new Vector2(dir * dashSpeed, Rb.linearVelocity.y);

			if (!contacted && TouchingPlayer(0f))
			{
				contacted = true;
				RaiseAttackStruck();

				if (TryBashShield(dir))
				{
					bashed = true;
					break;
				}

				HurtPlayer(dashDamage, new Vector2(dir * dashKnockback, 5f), dashStun);
			}

			if ((dir > 0f && FeetPos.x >= targetX) || (dir < 0f && FeetPos.x <= targetX)) break;
			yield return new WaitForFixedUpdate();
		}

		if (bashed)
		{
			Rb.linearVelocity = new Vector2(-dir * reboundSpeed, 3f);
			yield return new WaitForSeconds(reboundTime);
		}

		m_moving = false;
		StopHorizontal();

		if (shieldWasBroken) yield return StunRoutine();
		else yield return new WaitForSeconds(recoveryTime);

		SetAttackCooldown(idleBetweenAttacks);
	}

	private IEnumerator StunRoutine()
	{
		m_stunned = true;
		Stunned?.Invoke();
		ShakeCamera(bashShakeMagnitude, 0.2f);
		yield return new WaitForSeconds(stunDuration);
		m_stunned = false;
	}

	private IEnumerator TantrumRoutine()
	{
		for (int i = 0; i < tantrumStomps; i++)
		{
			FaceDirection(Player.position.x - transform.position.x);
			yield return Windup(stompWindup);

			RaiseAttackStruck();
			ShakeCamera(tantrumShakeMagnitude, tantrumShakeDuration);
			SpawnShockwaves(waveFallHeight);
			SpawnDebris();

			yield return new WaitForSeconds(stompGap);
		}

		yield return new WaitForSeconds(recoveryTime);
		SetAttackCooldown(idleBetweenAttacks);
	}

	private IEnumerator HopSlamRoutine()
	{
		FaceDirection(Player.position.x - transform.position.x);
		yield return Windup(hopWindup);

		float gravity = Mathf.Abs(Physics2D.gravity.y * Rb.gravityScale);
		float vx = Mathf.Clamp((PlayerGroundFeet.x - FeetPos.x) / hopTime, -hopMaxSpeed, hopMaxSpeed);
		FaceDirection(vx);

		m_moving = true;
		Rb.linearVelocity = new Vector2(vx, gravity * hopTime * 0.5f);
		yield return new WaitForSeconds(hopTime * 0.4f);

		for (float t = 0f; !OnGround && t < hopTime * 2f; t += Time.fixedDeltaTime)
			yield return new WaitForFixedUpdate();

		m_moving = false;
		StopHorizontal();

		RaiseAttackStruck();
		ShakeCamera(slamShakeMagnitude, slamShakeDuration);
		SpawnShockwaves(waveFallHeight + 1f);

		if (TouchingPlayer(slamPadding))
		{
			float side = Mathf.Sign(Player.position.x - transform.position.x);
			HurtPlayer(slamDamage, new Vector2(side * slamKnockback, 6f), slamStun);
		}

		yield return new WaitForSeconds(slamRecovery);
		SetAttackCooldown(idleBetweenAttacks);
	}

	private void SpawnShockwaves(float fallHeight)
	{
		if (shockwavePrefab == null || PoolManager.instance == null) return;

		Vector2 origin = FeetPos + shockwaveSpawnOffset;
		for (int side = -1; side <= 1; side += 2)
		{
			GameObject wave = PoolManager.instance.ReuseObject(shockwavePrefab, origin, Quaternion.identity);
			if (wave == null) continue;

			var shockwave = wave.GetComponent<MoundShockwave>();
			if (shockwave != null) shockwave.Launch(side, fallHeight, waveRangeScale, waveHeightScale, waveSpeedScale);
		}
	}

	private void SpawnDebris()
	{
		int count = Random.Range(debrisMin, debrisMax + 1);
		Vector2 origin = FeetPos + Vector2.up * 0.6f;

		for (int i = 0; i < count; i++)
		{
			float side = Random.value < 0.5f ? -1f : 1f;
			float vx = side * Random.Range(debrisSideSpeedMin, debrisSideSpeedMax);
			float vy = Random.Range(debrisUpSpeedMin, debrisUpSpeedMax);
			float size = debrisSize * Random.Range(0.8f, 1.3f);
			BoarDebris.Spawn(origin, new Vector2(vx, vy), debrisDamage, GroundMask, debrisSprite, debrisColor, size);
		}
	}

	private bool TryBashShield(float dir)
	{
		if (m_shield == null)
		{
			m_shield = Player.GetComponentInChildren<ShieldSkill>(true);
			if (m_shield == null) m_shield = FindAnyObjectByType<ShieldSkill>();
		}

		if (m_shield == null || !m_shield.IsActive || !m_shield.TryBlock(new Vector2(dir, 0f))) return false;

		if (m_shieldHealth > 0)
		{
			m_shieldHealth--;
			UpdateShieldVisual();
			ShieldChanged?.Invoke();

			if (m_shieldHealth <= 0)
			{
				ShakeCamera(shieldBreakShakeMagnitude, 0.35f);
				ShieldBroken?.Invoke();
			}
			else
			{
				ShakeCamera(bashShakeMagnitude, 0.2f);
			}
		}

		return true;
	}

	private void UpdateShieldVisual()
	{
		if (shieldVisual != null) shieldVisual.SetActive(m_shieldHealth > 0);
	}

	private void HurtPlayer(int amount, Vector2 knockback, float stun)
	{
		if (Player == null) return;

		var damageable = Player.GetComponentInParent<IDamageable>();
		if (damageable == null) damageable = Player.GetComponentInChildren<IDamageable>();
		if (damageable == null) return;

		damageable.TakeDamage(new DamageInfo(amount, knockback, isProjectile: false, source: DamageSource.Melee, stunDuration: stun));
	}

	private bool TouchingPlayer(float padding)
	{
		if (m_bossCol == null || Player == null) return false;
		if (m_targetCol == null) m_targetCol = Player.GetComponentInChildren<Collider2D>();
		if (m_targetCol == null) return false;

		Bounds b = m_bossCol.bounds;
		b.Expand(padding);
		return b.Intersects(m_targetCol.bounds);
	}

	private bool GroundAhead(float dir)
	{
		if (GroundMask.value == 0) return true;

		Bounds b = m_bossCol.bounds;
		Vector2 origin = new Vector2(b.center.x + dir * (b.extents.x + 0.3f), b.min.y + 0.2f);
		return Physics2D.Raycast(origin, Vector2.down, 1.5f, GroundMask).collider != null;
	}

	private bool WallAhead(float dir)
	{
		if (GroundMask.value == 0) return false;

		Bounds b = m_bossCol.bounds;
		Vector2 origin = new Vector2(b.center.x + dir * b.extents.x, b.min.y + 0.4f);
		return Physics2D.Raycast(origin, new Vector2(dir, 0f), 0.25f, GroundMask).collider != null;
	}

	private void ShakeCamera(float magnitude, float duration)
	{
		if (CameraFollow.Current != null) CameraFollow.Current.Shake(magnitude, duration);
	}
}
