using System.Collections.Generic;
using UnityEngine;

public class SwordSkill : MonoBehaviour, ISkillCooldown
{
	private enum State
	{
		Idle,
		Ready,
		Spinning,
		Thrown,
		Embedded,
		Returning
	}

	[Header("References")]
	[SerializeField] private Transform player;
	[SerializeField] private PlayerController controller;
	[SerializeField] private Transform sword;
	[SerializeField] private Transform swordHandle;
	[SerializeField] private Transform swordTip;
	[SerializeField] private TrailRenderer trail;
	[SerializeField] private LineRenderer chain;
	[SerializeField] private Transform chainOrigin;
	[SerializeField] private LayerMask enemyLayer;
	[SerializeField] private LayerMask obstacleLayer;
	[SerializeField] private GameObject hitEffect;

	private const float readyDuration = 10f; //Ready duration
	private const float readySpinSpeed = 180f; //Ready spin speed

	private const float orbitRadius = 0.6f; //Orbit radius
	private const float spinStartSpeed = 540f; //Spin start speed
	private const float spinMaxSpeed = 1440f; //Spin max speed
	private const float spinRampTime = 0.6f; //Spin ramp time
	private const float maxSpinTime = 5f; //Max spin time
	[Header("Spin")]
	[SerializeField] private bool spinClockwise = true;
	private const int spinDamage = 10; //Spin damage
	private const float spinKnockback = 8f; //Spin knockback
	private const float spinHitInterval = 0.25f; //Spin hit interval

	private const float bladeHitWidth = 1f; //Blade hit width
	private const float tipCastRadius = 0.15f; //Tip cast radius

	private const float throwSpeed = 20f; //Throw speed
	private const float throwGravity = 30f; //Throw gravity
	private const float maxThrowDistance = 9f; //Max throw distance
	private const float maxThrowTime = 2f; //Max throw time
	private const int throwDamage = 15; //Throw damage
	private const float throwKnockback = 8f; //Throw knockback
	private const float embedTime = 0.2f; //Embed time

	private const float returnStartSpeed = 10f; //Return start speed
	private const float returnMaxSpeed = 30f; //Return max speed
	private const float returnAcceleration = 60f; //Return acceleration
	private const float returnTurnSpeed = 1080f; //Return turn speed
	private const float catchDistance = 0.6f; //Catch distance
	private const int returnDamage = 8; //Return damage
	private const float returnKnockback = 5f; //Return knockback

	private const int chainSegments = 14; //Chain segments
	private const float maxChainSag = 1.2f; //Max chain sag
	private const float sagSpeed = 8f; //Sag speed

	[Header("Chain")]
	public bool IsActive => m_state != State.Idle;
	public bool ConsumesAttackInput => m_state == State.Ready || m_state == State.Spinning;

	public float CooldownRemaining => Mathf.Max(0f, m_cooldownEnd - Time.time);
	public float CooldownDuration => m_cooldownLength;

	private State m_state = State.Idle;
	private float m_stateTimer;
	private float m_spinAngle;
	private float m_spinElapsed;
	private float m_aimAngle;
	private float m_bladeDir;
	private float m_returnSpeed;
	private float m_sag;
	private float m_cooldownEnd;
	private float m_cooldownLength = readyDuration + maxSpinTime + maxThrowTime + embedTime + 1.5f;
	private Vector2 m_handle;
	private Vector2 m_velocity;

	private Vector2 m_handleOffset;
	private float m_restRotation;
	private float m_restBladeAngle;
	private float m_bladeLength = 1f;

	private readonly Dictionary<IDamageable, float> m_nextHitTime = new Dictionary<IDamageable, float>();

	private Vector2 Center => player.position;
	private Vector2 ChainStart => chainOrigin != null ? (Vector2)chainOrigin.position : Center;
	private float SpinSign => spinClockwise ? -1f : 1f;
	private bool IsCasting => controller != null && controller.isCasting;

	private void Awake()
	{
		if (player == null) player = transform;
		if (controller == null) controller = player.GetComponent<PlayerController>();

		if (sword != null)
		{
			sword.SetParent(null, true);
			CaptureBladeShape();
		}

		if (chain != null)
		{
			chain.useWorldSpace = true;
			chain.positionCount = Mathf.Max(2, chainSegments);
		}

		Deactivate();
	}

	private void Start()
	{
		if (hitEffect != null && PoolManager.instance != null)
			PoolManager.instance.CreatePool(hitEffect, 8);
	}

	private void CaptureBladeShape()
	{
		Vector2 origin = sword.position;
		Vector2 tipOffset = Vector2.right;

		m_restRotation = sword.eulerAngles.z;
		m_handleOffset = Vector2.zero;

		if (swordHandle != null && swordTip != null)
		{
			m_handleOffset = (Vector2)swordHandle.position - origin;
			tipOffset = (Vector2)swordTip.position - origin;
		}
		else
		{
			Debug.LogWarning("SwordSkill: assign Sword Handle and Sword Tip.", this);
		}

		Vector2 blade = tipOffset - m_handleOffset;
		m_bladeLength = Mathf.Max(0.01f, blade.magnitude);
		m_restBladeAngle = Mathf.Atan2(blade.y, blade.x) * Mathf.Rad2Deg;
	}

	public void Activate(float startAngleDegrees)
	{
		if (m_state == State.Ready)
		{
			m_aimAngle = startAngleDegrees;
			m_stateTimer = readyDuration;
			return;
		}

		if (m_state != State.Idle) return;

		m_state = State.Ready;
		m_stateTimer = readyDuration;
		m_aimAngle = startAngleDegrees;
		m_spinAngle = startAngleDegrees;
		m_nextHitTime.Clear();

		m_cooldownLength = readyDuration + maxSpinTime + maxThrowTime + embedTime + 1.5f;
		m_cooldownEnd = Time.time + m_cooldownLength;

		if (sword != null) sword.gameObject.SetActive(true);
		if (chain != null) chain.enabled = false;

		PlaceOnOrbit();
		ClearTrail();
	}

	public void Deactivate()
	{
		m_state = State.Idle;
		m_nextHitTime.Clear();
		m_cooldownEnd = 0f;

		if (sword != null) sword.gameObject.SetActive(false);
		if (chain != null) chain.enabled = false;
	}

	public void SetAim(float aimAngleDegrees)
	{
		if (m_state == State.Idle) return;
		m_aimAngle = aimAngleDegrees;
	}

	private void Update()
	{
		switch (m_state)
		{
			case State.Ready:
				UpdateReady();
				break;
			case State.Spinning:
				UpdateSpinning();
				break;
			case State.Thrown:
				UpdateThrown();
				break;
			case State.Embedded:
				UpdateEmbedded();
				break;
			case State.Returning:
				UpdateReturning();
				break;
			default:
				return;
		}

		UpdateChain();
	}

	private void UpdateReady()
	{
		m_stateTimer -= Time.deltaTime;
		if (m_stateTimer <= 0f)
		{
			Deactivate();
			return;
		}

		m_spinAngle += readySpinSpeed * SpinSign * Time.deltaTime;
		PlaceOnOrbit();

		if (!IsCasting && InputSystem.SwordDown())
			BeginSpin();
	}

	private void BeginSpin()
	{
		m_state = State.Spinning;
		m_stateTimer = maxSpinTime;
		m_spinElapsed = 0f;
		m_nextHitTime.Clear();
	}

	private void UpdateSpinning()
	{
		m_stateTimer -= Time.deltaTime;
		m_spinElapsed += Time.deltaTime;

		float ramp = Mathf.Clamp01(m_spinElapsed / Mathf.Max(0.01f, spinRampTime));
		float speed = Mathf.Lerp(spinStartSpeed, spinMaxSpeed, ramp);
		float delta = speed * SpinSign * Time.deltaTime;
		float previous = m_spinAngle;

		m_spinAngle += delta;
		PlaceOnOrbit();

		int samples = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(delta) / 20f), 1, 12);
		for (int i = 1; i <= samples; i++)
		{
			float angle = previous + delta * i / samples;
			DamageBlade(OrbitPoint(angle), angle, spinDamage, spinKnockback, Vector2.zero, spinHitInterval, SwordHitPhase.Spin);
		}

		if (!InputSystem.SwordHeld() || m_stateTimer <= 0f)
			Throw();
	}

	private void Throw()
	{
		float rad = m_aimAngle * Mathf.Deg2Rad;
		Vector2 direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

		m_state = State.Thrown;
		m_stateTimer = maxThrowTime;
		m_handle = Center + direction * orbitRadius;
		m_velocity = direction * throwSpeed;
		m_bladeDir = m_aimAngle;
		m_sag = 0f;
		m_nextHitTime.Clear();

		if (chain != null) chain.enabled = true;

		ApplySword();
		ClearTrail();
	}

	private void UpdateThrown()
	{
		m_stateTimer -= Time.deltaTime;
		m_velocity.y -= throwGravity * Time.deltaTime;

		Vector2 step = m_velocity * Time.deltaTime;
		float distance = step.magnitude;

		if (distance > 0.0001f)
		{
			Vector2 bladeVector = BladeVector();
			RaycastHit2D hit = Physics2D.CircleCast(m_handle + bladeVector, tipCastRadius, step / distance, distance, obstacleLayer);
			if (hit.collider != null)
			{
				m_handle = hit.centroid - bladeVector;
				Embed(hit.point);
				return;
			}

			m_handle += step;
		}

		ApplySword();

		DamageBlade(m_handle, m_bladeDir, throwDamage, throwKnockback, m_velocity.normalized, float.MaxValue, SwordHitPhase.Throw);

		if (m_stateTimer <= 0f || Vector2.Distance(Center, m_handle) >= maxThrowDistance)
			BeginReturn();
	}

	private void Embed(Vector2 point)
	{
		m_state = State.Embedded;
		m_stateTimer = embedTime;
		m_velocity = Vector2.zero;

		ApplySword();
		SpawnHitEffect(point);
	}

	private void UpdateEmbedded()
	{
		m_stateTimer -= Time.deltaTime;
		if (m_stateTimer <= 0f)
			BeginReturn();
	}

	private void BeginReturn()
	{
		m_state = State.Returning;
		m_returnSpeed = returnStartSpeed;
		m_nextHitTime.Clear();
	}

	private void UpdateReturning()
	{
		m_returnSpeed = Mathf.Min(m_returnSpeed + returnAcceleration * Time.deltaTime, returnMaxSpeed);

		Vector2 toPlayer = Center - m_handle;
		float distance = toPlayer.magnitude;

		if (distance <= catchDistance)
		{
			Deactivate();
			return;
		}

		Vector2 direction = toPlayer / distance;
		m_handle += direction * Mathf.Min(m_returnSpeed * Time.deltaTime, distance);

		Vector2 away = m_handle - Center;
		float targetAngle = Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg;
		m_bladeDir = Mathf.MoveTowardsAngle(m_bladeDir, targetAngle, returnTurnSpeed * Time.deltaTime);

		ApplySword();

		DamageBlade(m_handle, m_bladeDir, returnDamage, returnKnockback, direction, float.MaxValue, SwordHitPhase.Return);
	}

	private Vector2 OrbitPoint(float angleDegrees)
	{
		float rad = angleDegrees * Mathf.Deg2Rad;
		return Center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitRadius;
	}

	private Vector2 BladeVector()
	{
		float rad = m_bladeDir * Mathf.Deg2Rad;
		return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * m_bladeLength;
	}

	private void PlaceOnOrbit()
	{
		m_handle = OrbitPoint(m_spinAngle);
		m_bladeDir = m_spinAngle;
		ApplySword();
	}

	private static Vector2 Rotate(Vector2 vector, float degrees)
	{
		float rad = degrees * Mathf.Deg2Rad;
		float cos = Mathf.Cos(rad);
		float sin = Mathf.Sin(rad);
		return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
	}

	private void ApplySword()
	{
		if (sword == null) return;

		float delta = m_bladeDir - m_restBladeAngle;
		Vector2 position = m_handle - Rotate(m_handleOffset, delta);

		sword.SetPositionAndRotation(
			new Vector3(position.x, position.y, sword.position.z),
			Quaternion.Euler(0f, 0f, m_restRotation + delta));
	}

	private void UpdateChain()
	{
		if (chain == null) return;
		if (m_state != State.Thrown && m_state != State.Embedded && m_state != State.Returning) return;

		Vector2 start = ChainStart;
		Vector2 end = m_handle;

		float targetSag = 0f;
		if (m_state != State.Thrown)
			targetSag = maxChainSag * Mathf.Clamp01(1f - Vector2.Distance(start, end) / Mathf.Max(0.01f, maxThrowDistance));

		m_sag = Mathf.MoveTowards(m_sag, targetSag, sagSpeed * Time.deltaTime);

		int count = chain.positionCount;
		for (int i = 0; i < count; i++)
		{
			float t = i / (float)(count - 1);
			Vector2 point = Vector2.Lerp(start, end, t) + Vector2.down * (m_sag * 4f * t * (1f - t));
			chain.SetPosition(i, point);
		}
	}

	private void DamageBlade(Vector2 handle, float angleDegrees, int damage, float knockback, Vector2 direction, float rehitDelay, SwordHitPhase phase)
	{
		float rad = angleDegrees * Mathf.Deg2Rad;
		Vector2 bladeCenter = handle + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (m_bladeLength * 0.5f);

		Collider2D[] hits = Physics2D.OverlapBoxAll(bladeCenter, new Vector2(m_bladeLength, bladeHitWidth), angleDegrees, enemyLayer);
		foreach (var hit in hits)
		{
			var damageable = hit.GetComponent<IDamageable>();
			if (damageable == null) continue;

			if (m_nextHitTime.TryGetValue(damageable, out float nextTime) && Time.time < nextTime) continue;
			m_nextHitTime[damageable] = Time.time + rehitDelay;

			Vector2 knockDir = direction;
			if (knockDir.sqrMagnitude < 0.0001f)
				knockDir = (Vector2)hit.transform.position - Center;
			if (knockDir.sqrMagnitude < 0.0001f)
				knockDir = Vector2.up;
			knockDir.Normalize();

			damageable.TakeDamage(new DamageInfo(damage, knockDir * knockback, isProjectile: false, source: DamageSource.Sword, swordPhase: phase));
			SpawnHitEffect(hit.ClosestPoint(bladeCenter));
		}
	}

	private void SpawnHitEffect(Vector2 point)
	{
		if (hitEffect == null || PoolManager.instance == null) return;
		PoolManager.instance.ReuseObject(hitEffect, point, Quaternion.identity);
	}

	private void ClearTrail()
	{
		if (trail != null) trail.Clear();
	}
}