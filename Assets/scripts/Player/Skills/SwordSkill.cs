using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(150)] //Runs after SeiaRigAim (100) has posed the wand this frame, so the spin sticks to the wand tip with no lag
public class SwordSkill : MonoBehaviour, ISkillCooldown
{
	private enum State
	{
		Idle,
		Ready,
		Spinning,
		Throwing
	}

	private enum BladePhase
	{
		Held,
		Waiting,
		Thrown,
		Embedded,
		Returning,
		Done
	}

	//One physical blade. The first is the original sword object; the twin (upgrade 3) is a clone made the first time it is needed.
	private sealed class Blade
	{
		public Transform sword;
		public LineRenderer chain;
		public TrailRenderer trail;
		public SwordSweepTrail sweep;
		public float baseTrailWidth = 1f;
		public BladePhase phase = BladePhase.Done;
		public float timer;
		public float bladeDir;
		public float returnSpeed;
		public float sag;
		public Vector2 handle;
		public Vector2 velocity;
		public readonly Dictionary<IDamageable, float> nextHitTime = new Dictionary<IDamageable, float>();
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

	private const float fasterSpinMultiplier = 1.4f; //Spin speed multiplier from upgrade 1
	private const float biggerBladeScale = 1.4f; //Blade size multiplier from upgrade 2
	private const float twinThrowDelay = 0.2f; //Seconds between the first and the second blade being thrown (upgrade 3)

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
	private float m_cooldownEnd;
	private float m_cooldownLength = readyDuration + maxSpinTime + maxThrowTime + embedTime + 1.5f;

	private Vector2 m_handleOffset;
	private Vector2 m_trailTipOffset; //Rest-pose offset (from the sword origin) of the sprite's real tip, used only for the trail
	private float m_restRotation;
	private float m_restBladeAngle;
	private float m_bladeLength = 1f;
	private Vector3 m_baseScale = Vector3.one;

	private float m_spinSpeedMultiplier = 1f;
	private float m_bladeScale = 1f;
	private float m_mirrorBase;
	private int m_bladeCount = 1;

	private readonly List<Blade> m_blades = new List<Blade>(2);

	private Transform m_staffTip;
	private bool m_staffTipSearched;
	private AudioSource m_spinLoopSource;

	//The tip of the wand: the sword orbits, is thrown from and returns to this point. Falls back to the player's body when there is no rig.
	private Transform StaffTip
	{
		get
		{
			if (m_staffTip == null && !m_staffTipSearched)
			{
				m_staffTipSearched = true;
				var rig = controller != null ? controller.GetComponentInChildren<SeiaRigAim>(true) : null;
				if (rig == null) rig = FindAnyObjectByType<SeiaRigAim>();
				if (rig != null) m_staffTip = rig.StaffTip;
			}
			return m_staffTip;
		}
	}

	private Vector2 Center => StaffTip != null ? (Vector2)StaffTip.position : (Vector2)player.position;
	private Vector2 ChainStart => StaffTip != null ? Center : (chainOrigin != null ? (Vector2)chainOrigin.position : Center);
	private float SpinSign => spinClockwise ? -1f : 1f;
	private bool IsCasting => controller != null && controller.isCasting;
	private Vector2 HandleOffset => m_handleOffset * m_bladeScale;
	private float BladeLength => m_bladeLength * m_bladeScale;

	private void Awake()
	{
		if (player == null) player = transform;
		if (controller == null) controller = player.GetComponent<PlayerController>();

		var primary = new Blade { sword = sword, chain = chain, trail = trail };
		if (trail != null) primary.baseTrailWidth = trail.widthMultiplier;
		DisableLegacyTrail(trail);
		primary.sweep = CreateSweep(sword);
		m_blades.Add(primary);

		if (sword != null)
		{
			sword.SetParent(null, true);
			m_baseScale = sword.localScale;
			CaptureBladeShape();
		}

		if (chain != null)
		{
			chain.useWorldSpace = true;
			chain.positionCount = Mathf.Max(2, chainSegments);
		}

		BuildAudio();
		Deactivate();
	}

	private void BuildAudio()
	{
		m_spinLoopSource = gameObject.AddComponent<AudioSource>();
		m_spinLoopSource.playOnAwake = false;
		m_spinLoopSource.loop = true;
		m_spinLoopSource.spatialBlend = 0f;
		m_spinLoopSource.volume = 0f;
	}

	private void StartSpinLoop()
	{
		if (m_spinLoopSource == null || !Sfx.Enabled) return;
		AudioClip clip = Sfx.Get("sword_skill_spin_loop");
		if (clip == null) return;
		m_spinLoopSource.clip = clip;
		m_spinLoopSource.volume = 0.25f;
		m_spinLoopSource.pitch = 0.85f;
		m_spinLoopSource.Play();
	}

	private void StopSpinLoop()
	{
		if (m_spinLoopSource != null && m_spinLoopSource.isPlaying)
			m_spinLoopSource.Stop();
	}

	private void Start()
	{
		if (hitEffect != null && PoolManager.instance != null)
			PoolManager.instance.CreatePool(hitEffect, 8);
	}

	private static void DisableLegacyTrail(TrailRenderer legacy)
	{
		if (legacy == null) return;

		legacy.emitting = false;
		legacy.Clear();
		legacy.enabled = false;
	}

	private static SwordSweepTrail CreateSweep(Transform source)
	{
		var sweep = new GameObject("SwordSweepTrail").AddComponent<SwordSweepTrail>();

		var spriteRenderer = source != null ? source.GetComponent<SpriteRenderer>() : null;
		if (spriteRenderer != null) sweep.Configure(spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder - 5);

		return sweep;
	}

	private void PushSweep(Blade blade, float angleDegrees)
	{
		if (blade.sweep == null) return;

		float rad = angleDegrees * Mathf.Deg2Rad;
		Vector2 hilt = OrbitPoint(angleDegrees);
		Vector2 tip = hilt + Rotate((m_trailTipOffset - m_handleOffset) * m_bladeScale, angleDegrees - m_restBladeAngle);
		blade.sweep.Push(SwordSweepTrail.Mode.Sweep, hilt, tip);
	}

	private static void PushStreak(Blade blade, Vector2 point)
	{
		if (blade.sweep == null) return;

		blade.sweep.Push(SwordSweepTrail.Mode.Streak, point, point);
	}

	private void OnDestroy()
	{
		StopSpinLoop();
		for (int i = 0; i < m_blades.Count; i++)
		{
			if (m_blades[i].sweep != null) Destroy(m_blades[i].sweep.gameObject);
		}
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

		m_trailTipOffset = tipOffset;
		var spriteRenderer = sword.GetComponent<SpriteRenderer>();
		if (spriteRenderer != null && spriteRenderer.sprite != null && swordHandle != null && swordTip != null)
		{
			Vector2 handleLocal = sword.InverseTransformPoint(swordHandle.position);
			Vector2 axis = (Vector2)sword.InverseTransformPoint(swordTip.position) - handleLocal;
			if (axis.sqrMagnitude > 0.0001f)
			{
				axis.Normalize();
				float far = float.MinValue;
				foreach (Vector2 vertex in spriteRenderer.sprite.vertices) far = Mathf.Max(far, Vector2.Dot(vertex, axis));
				Vector2 tipLocal = handleLocal + axis * (far - Vector2.Dot(handleLocal, axis));
				m_trailTipOffset = (Vector2)sword.TransformPoint(tipLocal) - (Vector2)sword.position;
			}
		}

		Vector2 blade = tipOffset - m_handleOffset;
		m_bladeLength = Mathf.Max(0.01f, blade.magnitude);
		m_restBladeAngle = Mathf.Atan2(blade.y, blade.x) * Mathf.Rad2Deg;
	}

	//Upgrade 3: a second blade, cloned from the first one the first time it is needed.
	private Blade CreateTwin()
	{
		if (sword == null) return null;

		Transform twinSword = Instantiate(sword.gameObject).transform;
		twinSword.name = sword.name + " (Twin)";

		LineRenderer twinChain = null;
		if (chain != null)
		{
			twinChain = Instantiate(chain.gameObject, chain.transform.parent).GetComponent<LineRenderer>();
			twinChain.useWorldSpace = true;
			twinChain.positionCount = chain.positionCount;
		}

		TrailRenderer twinTrail = twinSword.GetComponentInChildren<TrailRenderer>(true);
		var twin = new Blade { sword = twinSword, chain = twinChain, trail = twinTrail };
		if (twinTrail != null) twin.baseTrailWidth = twinTrail.widthMultiplier;
		DisableLegacyTrail(twinTrail);
		twin.sweep = CreateSweep(twinSword);

		HideBlade(twin);
		m_blades.Add(twin);
		return twin;
	}

	//Reads the upgrades once per cast, so a cast in progress never changes shape.
	private void ConfigureForLevel()
	{
		int level = SkillTreeManager.Level(SkillId.Sword);
		m_spinSpeedMultiplier = level >= 1 ? fasterSpinMultiplier : 1f;
		m_bladeScale = level >= 2 ? biggerBladeScale : 1f;
		m_bladeCount = level >= 3 && (m_blades.Count > 1 || CreateTwin() != null) ? 2 : 1;

		for (int i = 0; i < m_blades.Count; i++)
		{
			Blade blade = m_blades[i];
			if (blade.sword != null) blade.sword.localScale = m_baseScale * m_bladeScale;
			if (blade.trail != null) blade.trail.widthMultiplier = blade.baseTrailWidth * m_bladeScale;
			if (blade.sweep != null) blade.sweep.widthScale = m_bladeScale;
		}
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

		ConfigureForLevel();

		m_state = State.Ready;
		m_stateTimer = readyDuration;
		m_aimAngle = startAngleDegrees;
		m_spinAngle = startAngleDegrees;
		m_mirrorBase = startAngleDegrees * 2f + 180f; //The twin starts opposite the first blade and turns the other way

		m_cooldownLength = readyDuration + maxSpinTime + maxThrowTime + embedTime + 1.5f + (m_bladeCount > 1 ? twinThrowDelay : 0f);
		m_cooldownEnd = Time.time + m_cooldownLength;

		for (int i = 0; i < m_bladeCount; i++)
		{
			Blade blade = m_blades[i];
			blade.phase = BladePhase.Held;
			blade.nextHitTime.Clear();
			if (blade.sword != null) blade.sword.gameObject.SetActive(true);
			if (blade.chain != null) blade.chain.enabled = false;
		}

		PlaceOnOrbit(false);
		ClearTrails();
		Sfx.Play("sword_skill_summon", 0.78f, 0.04f);
	}

	public void Deactivate()
	{
		StopSpinLoop();
		m_state = State.Idle;
		m_cooldownEnd = 0f;

		for (int i = 0; i < m_blades.Count; i++)
			HideBlade(m_blades[i]);
	}

	private static void HideBlade(Blade blade)
	{
		blade.phase = BladePhase.Done;
		blade.nextHitTime.Clear();

		if (blade.sword != null) blade.sword.gameObject.SetActive(false);
		if (blade.sweep != null) blade.sweep.Clear();
		if (blade.chain != null) blade.chain.enabled = false;
	}

	public void SetAim(float aimAngleDegrees)
	{
		if (m_state == State.Idle) return;
		m_aimAngle = aimAngleDegrees;
	}

	private void LateUpdate()
	{
		switch (m_state)
		{
			case State.Ready:
				UpdateReady();
				break;
			case State.Spinning:
				UpdateSpinning();
				break;
			case State.Throwing:
				UpdateThrowing();
				break;
			default:
				return;
		}

		UpdateChains();
	}

	private void UpdateReady()
	{
		m_stateTimer -= Time.deltaTime;
		if (m_stateTimer <= 0f)
		{
			Deactivate();
			return;
		}

		m_spinAngle += readySpinSpeed * m_spinSpeedMultiplier * SpinSign * Time.deltaTime;
		PlaceOnOrbit();

		if (!IsCasting && InputSystem.SwordDown())
			BeginSpin();
	}

	private void BeginSpin()
	{
		m_state = State.Spinning;
		m_stateTimer = maxSpinTime;
		m_spinElapsed = 0f;

		for (int i = 0; i < m_bladeCount; i++)
			m_blades[i].nextHitTime.Clear();

		StartSpinLoop();
	}

	private void UpdateSpinning()
	{
		m_stateTimer -= Time.deltaTime;
		m_spinElapsed += Time.deltaTime;

		float ramp = Mathf.Clamp01(m_spinElapsed / Mathf.Max(0.01f, spinRampTime));
		float speed = Mathf.Lerp(spinStartSpeed, spinMaxSpeed, ramp) * m_spinSpeedMultiplier;
		float delta = speed * SpinSign * Time.deltaTime;
		float previous = m_spinAngle;

		if (m_spinLoopSource != null && m_spinLoopSource.isPlaying)
		{
			float targetVol = Sfx.Enabled ? Mathf.Lerp(0.4f, 0.62f, ramp) : 0f;
			float targetPitch = Mathf.Lerp(0.85f, 1.25f, ramp) * (m_spinSpeedMultiplier > 1f ? 1.12f : 1f);
			m_spinLoopSource.volume = Mathf.MoveTowards(m_spinLoopSource.volume, targetVol, Time.deltaTime * 4f);
			m_spinLoopSource.pitch = Mathf.MoveTowards(m_spinLoopSource.pitch, targetPitch, Time.deltaTime * 3f);
		}

		m_spinAngle += delta;
		PlaceOnOrbit(false);

		int samples = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(delta) / 20f), 1, 12);
		for (int b = 0; b < m_bladeCount; b++)
		{
			for (int i = 1; i <= samples; i++)
			{
				float angle = BladeAngle(b, previous + delta * i / samples);
				PushSweep(m_blades[b], angle);
				DamageBlade(m_blades[b], OrbitPoint(angle), angle, spinDamage, spinKnockback, Vector2.zero, spinHitInterval, SwordHitPhase.Spin);
			}
		}

		if (!InputSystem.SwordHeld() || m_stateTimer <= 0f)
			Throw();
	}

	//The twin turns the opposite way to the first blade.
	private float BladeAngle(int bladeIndex, float spinAngle)
	{
		return bladeIndex == 0 ? spinAngle : m_mirrorBase - spinAngle;
	}

	private void Throw()
	{
		StopSpinLoop();
		m_state = State.Throwing;

		LaunchBlade(m_blades[0]);

		//The twin follows a moment later, like the chain guillotines in Terraria.
		for (int i = 1; i < m_bladeCount; i++)
		{
			Blade twin = m_blades[i];
			twin.phase = BladePhase.Waiting;
			twin.timer = twinThrowDelay;
		}
	}

	private void LaunchBlade(Blade blade)
	{
		float rad = m_aimAngle * Mathf.Deg2Rad;
		Vector2 direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

		blade.phase = BladePhase.Thrown;
		blade.timer = maxThrowTime;
		blade.handle = Center + direction * orbitRadius;
		blade.velocity = direction * throwSpeed;
		blade.bladeDir = m_aimAngle;
		blade.sag = 0f;
		blade.nextHitTime.Clear();

		if (blade.chain != null) blade.chain.enabled = true;

		ApplySword(blade);
		ClearTrail(blade);
		Sfx.Play("sword_skill_throw", 0.85f, 0.06f);
	}

	private void UpdateThrowing()
	{
		bool anyActive = false;

		for (int i = 0; i < m_bladeCount; i++)
		{
			Blade blade = m_blades[i];
			switch (blade.phase)
			{
				case BladePhase.Waiting:
					blade.timer -= Time.deltaTime;
					blade.handle = OrbitPoint(blade.bladeDir);
					ApplySword(blade);
					if (blade.timer <= 0f) LaunchBlade(blade);
					break;
				case BladePhase.Thrown:
					UpdateThrown(blade);
					break;
				case BladePhase.Embedded:
					UpdateEmbedded(blade);
					break;
				case BladePhase.Returning:
					UpdateReturning(blade);
					break;
			}

			if (blade.phase != BladePhase.Done) anyActive = true;
		}

		if (!anyActive) Deactivate();
	}

	private void UpdateThrown(Blade blade)
	{
		blade.timer -= Time.deltaTime;
		blade.velocity.y -= throwGravity * Time.deltaTime;

		Vector2 step = blade.velocity * Time.deltaTime;
		float distance = step.magnitude;

		if (distance > 0.0001f)
		{
			Vector2 bladeVector = BladeVector(blade);
			RaycastHit2D hit = Physics2D.CircleCast(blade.handle + bladeVector, tipCastRadius, step / distance, distance, obstacleLayer);
			if (hit.collider != null)
			{
				blade.handle = hit.centroid - bladeVector;
				Embed(blade, hit.point);
				return;
			}

			blade.handle += step;
		}

		ApplySword(blade);

		PushStreak(blade, TipPoint(blade));

		DamageBlade(blade, blade.handle, blade.bladeDir, throwDamage, throwKnockback, blade.velocity.normalized, float.MaxValue, SwordHitPhase.Throw);

		if (blade.timer <= 0f || Vector2.Distance(Center, blade.handle) >= maxThrowDistance)
			BeginReturn(blade);
	}

	private void Embed(Blade blade, Vector2 point)
	{
		blade.phase = BladePhase.Embedded;
		blade.timer = embedTime;
		blade.velocity = Vector2.zero;

		ApplySword(blade);
		SpawnHitEffect(point);
		Sfx.Play("sword_skill_embed", 0.82f, 0.05f);
	}

	private void UpdateEmbedded(Blade blade)
	{
		blade.timer -= Time.deltaTime;
		if (blade.timer <= 0f)
			BeginReturn(blade);
	}

	private void BeginReturn(Blade blade)
	{
		blade.phase = BladePhase.Returning;
		blade.returnSpeed = returnStartSpeed;
		if (blade.sweep != null) blade.sweep.Clear();
		blade.nextHitTime.Clear();
		Sfx.Play("sword_skill_return", 0.8f, 0.05f);
	}

	private void UpdateReturning(Blade blade)
	{
		blade.returnSpeed = Mathf.Min(blade.returnSpeed + returnAcceleration * Time.deltaTime, returnMaxSpeed);

		Vector2 toPlayer = Center - blade.handle;
		float distance = toPlayer.magnitude;

		if (distance <= catchDistance)
		{
			HideBlade(blade);
			Sfx.Play("sword_skill_catch", 0.75f, 0.05f);
			return;
		}

		Vector2 direction = toPlayer / distance;
		blade.handle += direction * Mathf.Min(blade.returnSpeed * Time.deltaTime, distance);

		Vector2 away = blade.handle - Center;
		float targetAngle = Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg;
		blade.bladeDir = Mathf.MoveTowardsAngle(blade.bladeDir, targetAngle, returnTurnSpeed * Time.deltaTime);

		ApplySword(blade);

		PushStreak(blade, TipPoint(blade));

		DamageBlade(blade, blade.handle, blade.bladeDir, returnDamage, returnKnockback, direction, float.MaxValue, SwordHitPhase.Return);
	}

	private Vector2 OrbitPoint(float angleDegrees)
	{
		float rad = angleDegrees * Mathf.Deg2Rad;
		return Center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitRadius;
	}

	//World position of the sprite's real tip for a blade, matching how ApplySword places the sprite.
	private Vector2 TipPoint(Blade blade)
	{
		return blade.handle + Rotate((m_trailTipOffset - m_handleOffset) * m_bladeScale, blade.bladeDir - m_restBladeAngle);
	}

	private Vector2 BladeVector(Blade blade)
	{
		float rad = blade.bladeDir * Mathf.Deg2Rad;
		return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * BladeLength;
	}

	private void PlaceOnOrbit(bool pushTrail = true)
	{
		for (int i = 0; i < m_bladeCount; i++)
		{
			Blade blade = m_blades[i];
			float angle = BladeAngle(i, m_spinAngle);
			blade.handle = OrbitPoint(angle);
			blade.bladeDir = angle;
			ApplySword(blade);
			if (pushTrail) PushSweep(blade, angle);
		}
	}

	private static Vector2 Rotate(Vector2 vector, float degrees)
	{
		float rad = degrees * Mathf.Deg2Rad;
		float cos = Mathf.Cos(rad);
		float sin = Mathf.Sin(rad);
		return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
	}

	private void ApplySword(Blade blade)
	{
		if (blade.sword == null) return;

		float delta = blade.bladeDir - m_restBladeAngle;
		Vector2 position = blade.handle - Rotate(HandleOffset, delta);

		blade.sword.SetPositionAndRotation(
			new Vector3(position.x, position.y, blade.sword.position.z),
			Quaternion.Euler(0f, 0f, m_restRotation + delta));
	}

	private void UpdateChains()
	{
		for (int i = 0; i < m_bladeCount; i++)
			UpdateChain(m_blades[i]);
	}

	private void UpdateChain(Blade blade)
	{
		if (blade.chain == null) return;
		if (blade.phase != BladePhase.Thrown && blade.phase != BladePhase.Embedded && blade.phase != BladePhase.Returning) return;

		Vector2 start = ChainStart;
		Vector2 end = blade.handle;

		float targetSag = 0f;
		if (blade.phase != BladePhase.Thrown)
			targetSag = maxChainSag * Mathf.Clamp01(1f - Vector2.Distance(start, end) / Mathf.Max(0.01f, maxThrowDistance));

		blade.sag = Mathf.MoveTowards(blade.sag, targetSag, sagSpeed * Time.deltaTime);

		int count = blade.chain.positionCount;
		for (int i = 0; i < count; i++)
		{
			float t = i / (float)(count - 1);
			Vector2 point = Vector2.Lerp(start, end, t) + Vector2.down * (blade.sag * 4f * t * (1f - t));
			blade.chain.SetPosition(i, point);
		}
	}

	private void DamageBlade(Blade blade, Vector2 handle, float angleDegrees, int damage, float knockback, Vector2 direction, float rehitDelay, SwordHitPhase phase)
	{
		float rad = angleDegrees * Mathf.Deg2Rad;
		Vector2 bladeCenter = handle + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (BladeLength * 0.5f);

		Collider2D[] hits = Physics2D.OverlapBoxAll(bladeCenter, new Vector2(BladeLength, bladeHitWidth * m_bladeScale), angleDegrees, enemyLayer);
		foreach (var hit in hits)
		{
			var damageable = hit.GetComponent<IDamageable>();
			if (damageable == null) continue;

			if (blade.nextHitTime.TryGetValue(damageable, out float nextTime) && Time.time < nextTime) continue;
			blade.nextHitTime[damageable] = Time.time + rehitDelay;

			Vector2 knockDir = direction;
			if (knockDir.sqrMagnitude < 0.0001f)
				knockDir = (Vector2)hit.transform.position - Center;
			if (knockDir.sqrMagnitude < 0.0001f)
				knockDir = Vector2.up;
			knockDir.Normalize();

			damageable.TakeDamage(new DamageInfo(damage, knockDir * knockback, isProjectile: false, source: DamageSource.Sword, swordPhase: phase));
			float hitVol = phase == SwordHitPhase.Throw ? 0.82f : (phase == SwordHitPhase.Return ? 0.72f : 0.62f);
			Sfx.Play("sword_skill_hit", hitVol, phase == SwordHitPhase.Spin ? 0.08f : 0.06f);
			SpawnHitEffect(hit.ClosestPoint(bladeCenter));
		}
	}

	private void SpawnHitEffect(Vector2 point)
	{
		if (hitEffect == null || PoolManager.instance == null) return;
		PoolManager.instance.ReuseObject(hitEffect, point, Quaternion.identity);
	}

	private void ClearTrails()
	{
		for (int i = 0; i < m_bladeCount; i++)
			ClearTrail(m_blades[i]);
	}

	private static void ClearTrail(Blade blade)
	{
		if (blade.trail != null) blade.trail.Clear();
		if (blade.sweep != null) blade.sweep.Clear();
	}
}
