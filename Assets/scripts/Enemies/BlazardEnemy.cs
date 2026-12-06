using System.Collections;
using UnityEngine;

/// <summary>
/// Semi-boss fire mage who rides a tornado across the screen. While riding he is immune (his own collider is off) and the
/// player must break the tornado (BlazardTornado integrity) with any attack. Then he crashes, is stunned and takes full damage
/// (Sword x1.5), before taking off again. The whole pattern runs as one attack routine:
/// hover, lane warning, sweep to the screen edge, edge recharge, a second sweep on a different lane back across, repeat.
/// Phase 2 (below half health) is faster. Blazard_Suburbs can add an echo tornado that sweeps the mirrored way.
/// </summary>
public class BlazardEnemy : FlyingEnemyBase
{
	private const float hoverPause = 1.5f; //Pause at the centre between patterns
	private const float warningTime = 1f; //Lane warning before each sweep
	private const float sweepSpeed = 7f; //Sweep speed
	private const float edgeRechargeTime = 1.5f; //Calm window at each edge
	private const float phaseTwoHealthShare = 0.5f; //Health share below which phase 2 starts
	private const float phaseTwoSpeedMultiplier = 1.3f; //Phase 2 sweep speed factor
	private const float phaseTwoRechargeMultiplier = 0.7f; //Phase 2 recharge factor
	private const float edgeMargin = 1f; //Distance kept from the camera edge
	private const float hoverFlySpeed = 8f; //Speed of the flight back to the centre
	private const float hoverFlyAcceleration = 25f; //Acceleration of the flight back to the centre
	private const float hoverFlyMaxTime = 2.5f; //Longest time spent flying to the centre
	private const float tornadoTickInterval = 0.5f; //Seconds between tornado damage ticks
	private const int tornadoTickDamage = 6; //Tornado damage per tick
	private const float tornadoKnockbackY = 2f; //Upward knockback of a tornado tick
	private const float stunTime = 5f; //Stun after a crash
	private const float fallMaxTime = 3f; //Longest time spent falling
	private const float swordStunMultiplier = 1.5f; //Sword damage multiplier while stunned
	private const float stunnedKnockbackKept = 0.3f; //Share of knockback that moves him while stunned
	private const float crashShakeMagnitude = 0.15f; //Camera shake on the crash
	private const float crashShakeDuration = 0.3f; //Camera shake length on the crash
	private const float markerHeight = 0.6f; //Thickness of the lane marker
	private const float takeoffMaxTime = 1f; //Time he needs to rise after the stun

	[Header("Health")]
	[Tooltip("Max health. The Plateau variant uses 120, the Suburbs variant 200.")]
	[SerializeField] private int maxHealthValue = 120;

	[Header("Lanes")]
	[Tooltip("Lane heights above the player's ground: low (jump it), middle (dash it), high (safe on the ground).")]
	[SerializeField] private float[] laneHeights = { 0.5f, 1.8f, 3.6f };

	[Header("Suburbs extra")]
	[Tooltip("Adds a second, mirrored tornado that sweeps the other way on a different lane. It has no integrity.")]
	[SerializeField] private bool useEchoTornado;
	[Tooltip("Echo tornado object (disabled by default). Needs a trigger collider that hurts the player.")]
	[SerializeField] private Transform echoTornado;
	[SerializeField] private Collider2D echoDamage;

	[Header("Prefab children")]
	[Tooltip("The riding tornado (disabled by default). Moves with Blazard.")]
	[SerializeField] private GameObject tornado;
	[Tooltip("Breakable component on the TornadoHurtbox.")]
	[SerializeField] private BlazardTornado tornadoHurtbox;
	[Tooltip("Trigger collider that hurts the player.")]
	[SerializeField] private Collider2D tornadoDamage;
	[Tooltip("Translucent red wide square shown during the lane warning.")]
	[SerializeField] private Transform laneMarker;
	[Tooltip("Plays when the tornado breaks.")]
	[SerializeField] private ParticleSystem crashFx;

	private Collider2D m_bodyCollider;
	private bool m_tornadoBroken;
	private bool m_stunned;
	private float m_nextTickTime;

	protected override int MaxHP => maxHealthValue;

	/// <summary>Super-armor: hits never interrupt the pattern routine.</summary>
	protected override bool HitStaggers(DamageInfo info) => false;

	protected override int ModifyDamage(DamageInfo info)
	{
		// Immune unless he is lying on the ground stunned.
		if (!m_stunned) return 0;

		float multiplier = info.source == DamageSource.Sword ? swordStunMultiplier : 1f;
		return Mathf.RoundToInt(info.amount * multiplier);
	}

	protected override Vector2 ModifyKnockback(DamageInfo info) => info.knockback * stunnedKnockbackKept;

	private bool InPhaseTwo => CurrentHealth < MaxHealth * phaseTwoHealthShare;
	private float SweepSpeedNow => sweepSpeed * (InPhaseTwo ? phaseTwoSpeedMultiplier : 1f);
	private float RechargeNow => edgeRechargeTime * (InPhaseTwo ? phaseTwoRechargeMultiplier : 1f);

	protected override void Awake()
	{
		base.Awake();

		m_bodyCollider = GetComponent<Collider2D>();
		SetRiding();

		if (tornadoHurtbox != null) tornadoHurtbox.Broken += OnTornadoBroken;
	}

	protected override void OnDestroy()
	{
		if (tornadoHurtbox != null) tornadoHurtbox.Broken -= OnTornadoBroken;
		base.OnDestroy();
	}

	private void OnTornadoBroken()
	{
		m_tornadoBroken = true;
	}

	protected override void Think()
	{
		StartAttack(PatternLoop());
	}

	// ------------------------------------------------------------------ states

	/// <summary>Immune and flying: own collider off, no gravity, tornado and markers off.</summary>
	private void SetRiding()
	{
		if (m_bodyCollider != null) m_bodyCollider.enabled = false;
		Rb.gravityScale = 0f;
		SetTornado(false);
		if (laneMarker != null) laneMarker.gameObject.SetActive(false);
	}

	private void SetTornado(bool on)
	{
		if (tornado != null) tornado.SetActive(on);
		if (echoTornado != null && !on) echoTornado.gameObject.SetActive(false);
	}

	// ------------------------------------------------------------------ pattern

	private IEnumerator PatternLoop()
	{
		while (!IsDead)
		{
			yield return RunPattern();

			if (m_tornadoBroken)
				yield return CrashRoutine();
		}
	}

	private IEnumerator RunPattern()
	{
		SetRiding();
		int firstLane = PickLane(-1);

		// 1) Hover at the camera centre at a lane height. Immune and harmless.
		yield return FlyToCentre(firstLane);
		float hoverTimer = 0f;
		while (hoverTimer < hoverPause)
		{
			StopFlying();
			hoverTimer += Time.deltaTime;
			yield return null;
		}

		// 2-4) First sweep to a random edge, then a second sweep on another lane to the opposite edge.
		float direction = Random.value < 0.5f ? -1f : 1f;
		yield return Sweep(firstLane, direction);
		if (m_tornadoBroken) yield break;

		int secondLane = PickLane(firstLane);
		yield return Sweep(secondLane, -direction);
	}

	private IEnumerator FlyToCentre(int lane)
	{
		Vector2 target = new Vector2(CameraCentre.x, GroundY + LaneHeight(lane));
		float timer = 0f;
		while (timer < hoverFlyMaxTime && Vector2.Distance(transform.position, target) > 0.3f)
		{
			FlyTo(target, hoverFlySpeed, hoverFlyAcceleration);
			timer += Time.fixedDeltaTime;
			yield return new WaitForFixedUpdate();
		}
		StopFlying();
	}

	/// <summary>One lane pass: warning, sweep to the screen edge, then the edge recharge.</summary>
	private IEnumerator Sweep(int lane, float direction)
	{
		GetEdges(out float leftEdge, out float rightEdge);
		float laneY = GroundY + LaneHeight(lane);
		float targetX = direction > 0f ? rightEdge : leftEdge;
		float startX = direction > 0f ? leftEdge : rightEdge;

		// Warning: the lane marker spans the camera, he drifts to the lane height.
		ShowLaneMarker(laneY, rightEdge - leftEdge);
		FaceDirection(direction);
		float climb = (laneY - transform.position.y) / warningTime;
		Rb.linearVelocity = new Vector2(0f, climb);
		yield return Windup(warningTime);
		StopFlying();
		Rb.position = new Vector2(Rb.position.x, laneY);
		if (laneMarker != null) laneMarker.gameObject.SetActive(false);

		// Sweep: tornado on, same height for the whole pass.
		if (tornado != null) tornado.SetActive(true);
		int echoLane = PickLane(lane);
		bool echoOn = useEchoTornado && echoTornado != null;
		if (echoOn) echoTornado.gameObject.SetActive(true);
		float echoY = GroundY + LaneHeight(echoLane);
		float beginX = transform.position.x;

		while (direction * (targetX - transform.position.x) > 0.05f)
		{
			Rb.linearVelocity = new Vector2(direction * SweepSpeedNow, 0f);
			Rb.position = new Vector2(Rb.position.x, laneY);

			if (echoOn)
			{
				// The echo mirrors Blazard: it starts at the edge he is flying to and flies the other way.
				float progress = Mathf.Clamp01((transform.position.x - beginX) / (targetX - beginX));
				float echoX = Mathf.Lerp(targetX, startX, progress);
				echoTornado.position = new Vector3(echoX, echoY, echoTornado.position.z);
			}

			TickTornadoDamage();
			if (m_tornadoBroken) yield break;
			yield return new WaitForFixedUpdate();
		}

		// Edge recharge: he waits, tornado still on and immune. The player builds integrity damage now.
		StopFlying();
		float timer = 0f;
		float recharge = RechargeNow;
		while (timer < recharge)
		{
			timer += Time.fixedDeltaTime;
			TickTornadoDamage();
			if (m_tornadoBroken) yield break;
			yield return new WaitForFixedUpdate();
		}

		if (echoOn) echoTornado.gameObject.SetActive(false);
	}

	/// <summary>Every 0.5 s: if the player overlaps a tornado, hit them for 6. PlayerHealth's invincibility keeps it from stacking.</summary>
	private void TickTornadoDamage()
	{
		if (Time.time < m_nextTickTime) return;

		bool hit = TryDamagePlayer(tornadoDamage);
		if (!hit && echoTornado != null && echoTornado.gameObject.activeSelf)
			hit = TryDamagePlayer(echoDamage);

		if (hit) m_nextTickTime = Time.time + tornadoTickInterval;
	}

	private bool TryDamagePlayer(Collider2D damageArea)
	{
		if (damageArea == null || !damageArea.gameObject.activeInHierarchy) return false;

		Bounds bounds = damageArea.bounds;
		foreach (var other in Physics2D.OverlapBoxAll(bounds.center, bounds.size, 0f))
		{
			if (!other.CompareTag("Player")) continue;

			var damageable = other.GetComponentInParent<IDamageable>();
			if (damageable == null) continue;

			damageable.TakeDamage(new DamageInfo(tornadoTickDamage, new Vector2(0f, tornadoKnockbackY), isProjectile: false));
			return true;
		}

		return false;
	}

	// ------------------------------------------------------------------ crash

	private IEnumerator CrashRoutine()
	{
		m_tornadoBroken = false;
		SetTornado(false);
		if (laneMarker != null) laneMarker.gameObject.SetActive(false);
		if (crashFx != null) crashFx.Play();
		if (CameraFollow.Current != null) CameraFollow.Current.Shake(crashShakeMagnitude, crashShakeDuration);

		// His own collider turns on, gravity turns on, he falls and is stunned.
		m_stunned = true;
		if (m_bodyCollider != null) m_bodyCollider.enabled = true;
		Rb.gravityScale = 1f;
		Rb.linearVelocity = Vector2.zero;

		float fallTimer = 0f;
		while (!OnGround && fallTimer < fallMaxTime)
		{
			fallTimer += Time.deltaTime;
			yield return null;
		}

		yield return new WaitForSeconds(stunTime);

		// Take off again and refill the storm.
		m_stunned = false;
		if (m_bodyCollider != null) m_bodyCollider.enabled = false;
		Rb.gravityScale = 0f;
		if (tornadoHurtbox != null) tornadoHurtbox.ResetIntegrity();

		float takeoff = 0f;
		Vector2 up = new Vector2(transform.position.x, transform.position.y + 3f);
		while (takeoff < takeoffMaxTime)
		{
			FlyTo(up, hoverFlySpeed, hoverFlyAcceleration);
			takeoff += Time.fixedDeltaTime;
			yield return new WaitForFixedUpdate();
		}
		StopFlying();
	}

	// ------------------------------------------------------------------ helpers

	private float GroundY => Player != null ? PlayerGroundFeet.y : transform.position.y;

	private Vector2 CameraCentre
	{
		get
		{
			Camera cam = Camera.main;
			return cam != null ? (Vector2)cam.transform.position : (Vector2)transform.position;
		}
	}

	/// <summary>Left and right edges of the camera view (minus a margin). Divisions lock the camera, so these are stable during a fight.</summary>
	private void GetEdges(out float left, out float right)
	{
		Camera cam = Camera.main;
		if (cam == null || !cam.orthographic)
		{
			left = transform.position.x - 8f;
			right = transform.position.x + 8f;
			return;
		}

		float halfWidth = cam.orthographicSize * cam.aspect;
		left = cam.transform.position.x - halfWidth + edgeMargin;
		right = cam.transform.position.x + halfWidth - edgeMargin;
	}

	private float LaneHeight(int lane)
	{
		if (laneHeights == null || laneHeights.Length == 0) return 1.8f;
		return laneHeights[Mathf.Clamp(lane, 0, laneHeights.Length - 1)];
	}

	/// <summary>Picks a random lane index, never the one given (use -1 for no restriction).</summary>
	private int PickLane(int exclude)
	{
		int count = laneHeights != null ? laneHeights.Length : 0;
		if (count <= 1) return 0;

		int lane;
		do { lane = Random.Range(0, count); } while (lane == exclude);
		return lane;
	}

	private void ShowLaneMarker(float laneY, float width)
	{
		if (laneMarker == null) return;

		laneMarker.gameObject.SetActive(true);

		// The marker is a child of the flipping root, so size it against the parent's scale to get a world-space strip.
		float parentScaleX = Mathf.Max(0.01f, Mathf.Abs(laneMarker.parent.lossyScale.x));
		float parentScaleY = Mathf.Max(0.01f, Mathf.Abs(laneMarker.parent.lossyScale.y));
		laneMarker.localScale = new Vector3(width / parentScaleX, markerHeight / parentScaleY, 1f);
		laneMarker.position = new Vector3(CameraCentre.x, laneY, laneMarker.position.z);
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		GetEdges(out float left, out float right);
		float ground = Application.isPlaying && Player != null ? PlayerGroundFeet.y : transform.position.y;

		// Lane heights and the camera edge points.
		Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.8f);
		if (laneHeights != null)
		{
			foreach (float height in laneHeights)
				Gizmos.DrawLine(new Vector3(left, ground + height, 0f), new Vector3(right, ground + height, 0f));
		}

		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(new Vector3(left, ground, 0f), 0.4f);
		Gizmos.DrawWireSphere(new Vector3(right, ground, 0f), 0.4f);

		// Tornado hitbox.
		if (tornadoDamage != null)
		{
			Gizmos.color = Color.red;
			Gizmos.DrawWireCube(tornadoDamage.bounds.center, tornadoDamage.bounds.size);
		}
	}
}
