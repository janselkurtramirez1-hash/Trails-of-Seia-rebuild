using UnityEngine;

[DefaultExecutionOrder(200)] // after SeiaRigAim, so the beam sits on the wand tip of the current frame
public class BeamSkill : MonoBehaviour, ISkillCooldown
{
	private enum State
	{
		Idle,
		Charging,
		Firing
	}

	[Header("References")]
	[SerializeField] private Transform player;
	[SerializeField] private Transform pivot;
	[SerializeField] private CameraFollow cam;

	private const float length = 30f; //Length
	private const float baseWidth = 0.5f; //Width
	private const float wideBeamScale = 1.8f; //Beam width multiplier from upgrade 2
	private const float enemyStopOvershoot = 0.3f; //How far the beam reaches into the enemy that stops it
	private const float enemyProbeLength = 0.05f; //Length of the thin probe box that finds the enemies along the beam
	private const int maxProbeHits = 16; //Probe buffer size
	private const float originDistance = 0.6f; //Origin distance
	[Header("Beam")]
	[SerializeField] private LayerMask enemyLayer;
	[SerializeField] private LayerMask obstacleLayer;
	[SerializeField] private int damagePerTick = 10; //Damage per tick (40 DPS at 0.25s interval)
	[SerializeField] private float knockbackForce = 6.5f; //Knockback force
	private const float tickInterval = 0.25f; //Tick interval
	private const float activeDuration = 10f; //Active duration

	[Header("Heavy Beam Aim Inertia")]
	[Tooltip("Max angular speed (deg/s) while charging the beam.")]
	[SerializeField] private float chargeMaxTurnSpeed = 135f;
	[Tooltip("How quickly the beam accelerates toward the cursor while charging (deg/s^2).")]
	[SerializeField] private float chargeTurnAccel = 420f;
	[Tooltip("Max angular speed (deg/s) while blasting the beam (lower = heavier cannon).")]
	[SerializeField] private float beamMaxTurnSpeed = 62f;
	[Tooltip("Angular acceleration (deg/s^2) while blasting the beam.")]
	[SerializeField] private float beamTurnAccel = 185f;
	[Tooltip("Angular damping while decelerating onto the target angle (higher = less overshoot).")]
	[SerializeField] private float beamTurnDamping = 7.5f;

	private const float chargeDuration = 0.9f; //Charge duration
	private const float chargeZoom = 0.8f; //Charge zoom
	private const float zoomInTime = 0.15f; //Zoom in time
	[Header("Charge")]
	[SerializeField] private Transform chargeOrb;
	private const float chargeOrbScale = 1.25f; //Charge orb scale
	[SerializeField] private ParticleSystem chargeFx;

	[Header("Fire & Screen Shake")]
	[SerializeField] private float fireShakeMagnitude = 0.42f; //Punch shake right when firing
	[SerializeField] private float fireShakeDuration = 0.32f;
	[SerializeField] private float sustainShakeMagnitude = 0.14f; //Continuous heavy rumble while firing
	[SerializeField] private float hitExtraShake = 0.06f; //Extra shake while scorching an enemy or wall
	private const float fireInTime = 0.07f; //Fire in time
	private const float fadeOutTime = 0.28f; //Fade out time
	[SerializeField] private ParticleSystem muzzleFx;

	[Header("Visuals")]
	[SerializeField] private LineRenderer coreLine;
	[SerializeField] private LineRenderer glowLine;
	[SerializeField] private ParticleSystem hitFx;
	[SerializeField] private Sprite glowSprite;
	[SerializeField] private Material fxMaterial;
	[SerializeField] private string beamSortingLayer = "Player";
	[SerializeField] private int beamBaseOrder = 2;
	private const float scrollSpeed = 4.2f; //Scroll speed
	private const float pulseAmount = 0.10f; //Pulse amount
	private const float pulseSpeed = 44f; //Pulse speed
	private const int arcSegments = 24;

	public bool IsActive => m_state != State.Idle;
	public bool IsCharging => m_state == State.Charging;
	public bool IsFiring => m_state == State.Firing;
	public float ChargeProgress => m_state == State.Charging ? 1f - Mathf.Clamp01(m_stateTimer / chargeDuration) : 0f;
	public float FiringElapsed => m_firingElapsed;
	public Vector2 AimDirection => m_direction;

	/// <summary>Raised on the exact frame the beam erupts (used by SeiaRigAim for the heavy kickback impulse).</summary>
	public System.Action OnFired;

	public float CooldownRemaining
	{
		get
		{
			if (m_state == State.Idle) return 0f;
			if (m_state == State.Charging) return Mathf.Max(0f, m_stateTimer) + activeDuration;
			return Mathf.Max(0f, m_stateTimer);
		}
	}

	public float CooldownDuration => chargeDuration + activeDuration;

	private State m_state = State.Idle;
	private float m_stateTimer;
	private float m_tickTimer;
	private float m_firingElapsed;
	private float m_currentLength;
	private Vector2 m_direction = Vector2.right;
	private Vector2 m_targetDirection = Vector2.right;
	private float m_angularVelocity;

	private ContactFilter2D m_enemyFilter;
	private readonly RaycastHit2D[] m_probeHits = new RaycastHit2D[maxProbeHits];
	private readonly float[] m_probeDistances = new float[maxProbeHits];
	private readonly IDamageable[] m_probeTargets = new IDamageable[maxProbeHits];

	private int BeamLevel => SkillTreeManager.Level(SkillId.Beam);
	private float WidthScale => BeamLevel >= 2 ? wideBeamScale : 1f;
	private float Width => baseWidth * WidthScale;

	//Enemies the beam passes through before the next one stops it: none at first, one with upgrade 1, all with upgrade 3.
	private int PierceCount => BeamLevel >= 3 ? int.MaxValue : (BeamLevel >= 1 ? 1 : 0);

	private LineRenderer[] m_lines;
	private float[] m_baseWidths;
	private Material[] m_materials;

	// Enhanced runtime visual layers
	private LineRenderer m_outerAuraLine;
	private LineRenderer m_arcLineA;
	private LineRenderer m_arcLineB;
	private Transform m_chargeRing;
	private SpriteRenderer m_chargeRingSr;
	private Transform m_chargeCore;
	private SpriteRenderer m_chargeCoreSr;
	private Transform m_muzzleFlare;
	private SpriteRenderer m_muzzleFlareSr;
	private Transform m_muzzleFlareWide;
	private SpriteRenderer m_muzzleFlareWideSr;
	private Transform m_endFlare;
	private SpriteRenderer m_endFlareSr;
	private ParticleSystem m_autoMuzzleSparks;
	private ParticleSystem m_chargeSuction;
	private readonly Vector3[] m_arcBuffer = new Vector3[arcSegments];

	private Transform m_tip;
	private AudioSource m_loopSource;
	private static Sprite s_fallbackDisc;
	private static Sprite s_fallbackRing;
	private static Material s_fallbackMat;
	private static Material s_ribbonMat;

	/// <summary>Beam starts at the tip of the wand; falls back to a point in front of the player if the rig is missing.</summary>
	private Vector2 Origin
	{
		get
		{
			Transform tip = StaffTip;
			return tip != null ? (Vector2)tip.position : (Vector2)player.position + m_direction * originDistance;
		}
	}

	private Transform StaffTip
	{
		get
		{
			if (m_tip == null)
			{
				var rig = player != null ? player.GetComponentInChildren<SeiaRigAim>(true) : null;
				if (rig == null) rig = FindAnyObjectByType<SeiaRigAim>();
				if (rig != null) m_tip = rig.StaffTip;
			}
			return m_tip;
		}
	}

	private void Awake()
	{
		if (pivot != null)
			pivot.SetParent(null, true);

		m_enemyFilter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayer, useTriggers = true };

		int count = (coreLine != null ? 1 : 0) + (glowLine != null ? 1 : 0);
		m_lines = new LineRenderer[count];
		m_baseWidths = new float[count];
		m_materials = new Material[count];

		int index = 0;
		AddLine(coreLine, ref index);
		AddLine(glowLine, ref index);

		// Crisp layering so white core sits cleanly on top of magenta glow.
		if (glowLine != null)
		{
			glowLine.sortingLayerName = beamSortingLayer;
			glowLine.sortingOrder = beamBaseOrder + 1;
			glowLine.numCapVertices = 8;
		}
		if (coreLine != null)
		{
			coreLine.sortingLayerName = beamSortingLayer;
			coreLine.sortingOrder = beamBaseOrder + 3;
			coreLine.numCapVertices = 8;
		}

		BuildEnhancedVisuals();
		BuildAudio();
		HideAll();
	}

	private void BuildAudio()
	{
		m_loopSource = gameObject.AddComponent<AudioSource>();
		m_loopSource.playOnAwake = false;
		m_loopSource.loop = true;
		m_loopSource.spatialBlend = 0f;
		m_loopSource.volume = 0f;
	}

	private void StartBeamLoop()
	{
		if (m_loopSource == null || !Sfx.Enabled) return;
		AudioClip clip = Sfx.Get("beam_loop");
		if (clip == null) return;
		m_loopSource.clip = clip;
		m_loopSource.volume = 0f;
		m_loopSource.pitch = 1f;
		m_loopSource.Play();
	}

	private void StopBeamLoop()
	{
		if (m_loopSource != null && m_loopSource.isPlaying)
			m_loopSource.Stop();
	}

	private void AddLine(LineRenderer line, ref int index)
	{
		if (line == null) return;

		line.useWorldSpace = true;
		line.positionCount = 2;
		m_lines[index] = line;
		m_baseWidths[index] = line.widthMultiplier;
		m_materials[index] = line.material;
		index++;
	}

	private void BuildEnhancedVisuals()
	{
		Transform host = pivot != null ? pivot : transform;
		Material mat = GetFxMaterial();
		Sprite disc = GetGlowSprite();
		Sprite ring = GetRingSprite();

		// 1. Wide violet-magenta outer plasma aura ribbon (feathered vertically so edges look silky, never boxy).
		var auraGo = new GameObject("BeamOuterAura");
		auraGo.transform.SetParent(host, false);
		m_outerAuraLine = auraGo.AddComponent<LineRenderer>();
		m_outerAuraLine.useWorldSpace = true;
		m_outerAuraLine.positionCount = 2;
		m_outerAuraLine.sharedMaterial = GetRibbonMaterial();
		m_outerAuraLine.textureMode = LineTextureMode.Stretch;
		m_outerAuraLine.sortingLayerName = beamSortingLayer;
		m_outerAuraLine.sortingOrder = beamBaseOrder;
		m_outerAuraLine.numCapVertices = 8;
		m_outerAuraLine.widthCurve = new AnimationCurve(
			new Keyframe(0f, 0.38f),
			new Keyframe(0.08f, 1.0f),
			new Keyframe(0.92f, 0.96f),
			new Keyframe(1f, 1.22f));
		m_outerAuraLine.colorGradient = BuildGradient(new Color(1f, 0.20f, 0.88f, 0.82f), new Color(0.86f, 0.14f, 1f, 0.62f));

		// 2. Two crackling helical energy arcs wrapping around the core.
		m_arcLineA = CreateArcLine(host, "BeamEnergyArcA", GetRibbonMaterial(), beamSortingLayer, beamBaseOrder + 2,
			new Color(1f, 0.92f, 0.72f, 0.95f), new Color(1f, 0.35f, 0.92f, 0.72f));
		m_arcLineB = CreateArcLine(host, "BeamEnergyArcB", GetRibbonMaterial(), beamSortingLayer, beamBaseOrder + 2,
			new Color(0.75f, 0.92f, 1f, 0.90f), new Color(0.82f, 0.25f, 1f, 0.68f));

		// 3. Charge-up collapsing ring + hot white core inside chargeOrb.
		var ringGo = new GameObject("ChargeRing");
		ringGo.transform.SetParent(host, false);
		m_chargeRing = ringGo.transform;
		m_chargeRingSr = ringGo.AddComponent<SpriteRenderer>();
		m_chargeRingSr.sprite = ring;
		m_chargeRingSr.sharedMaterial = mat;
		m_chargeRingSr.color = new Color(1f, 0.55f, 0.96f, 0.85f);
		m_chargeRingSr.sortingLayerName = beamSortingLayer;
		m_chargeRingSr.sortingOrder = beamBaseOrder + 4;

		var cCoreGo = new GameObject("ChargeCore");
		cCoreGo.transform.SetParent(host, false);
		m_chargeCore = cCoreGo.transform;
		m_chargeCoreSr = cCoreGo.AddComponent<SpriteRenderer>();
		m_chargeCoreSr.sprite = disc;
		m_chargeCoreSr.sharedMaterial = mat;
		m_chargeCoreSr.color = Color.white;
		m_chargeCoreSr.sortingLayerName = beamSortingLayer;
		m_chargeCoreSr.sortingOrder = beamBaseOrder + 5;

		// 4. Suction energy motes rushing into the wand tip during charge.
		var sucGo = new GameObject("ChargeSuctionFX");
		sucGo.transform.SetParent(host, false);
		m_chargeSuction = sucGo.AddComponent<ParticleSystem>();
		m_chargeSuction.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var sm = m_chargeSuction.main;
		sm.loop = true;
		sm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
		sm.startSpeed = -6.5f; // pulled inward toward wand tip!
		sm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
		sm.startColor = new Color(1f, 0.72f, 0.98f, 0.95f);
		sm.simulationSpace = ParticleSystemSimulationSpace.Local;
		var se = m_chargeSuction.emission;
		se.rateOverTime = 42f;
		var ss = m_chargeSuction.shape;
		ss.shapeType = ParticleSystemShapeType.Circle;
		ss.radius = 2.4f;
		ss.radiusThickness = 0.08f;
		var sSize = m_chargeSuction.sizeOverLifetime;
		sSize.enabled = true;
		sSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));
		var sCol = m_chargeSuction.colorOverLifetime;
		sCol.enabled = true;
		sCol.color = BuildGradient(new Color(1f, 0.25f, 0.9f, 0f), new Color(1f, 0.98f, 0.92f, 1f));
		var sRend = m_chargeSuction.GetComponent<ParticleSystemRenderer>();
		sRend.sharedMaterial = mat;
		sRend.sortingLayerName = beamSortingLayer;
		sRend.sortingOrder = beamBaseOrder + 4;

		// 5. Muzzle flare bloom + wide horizontal lens streak.
		var flareGo = new GameObject("MuzzleFlare");
		flareGo.transform.SetParent(host, false);
		m_muzzleFlare = flareGo.transform;
		m_muzzleFlareSr = flareGo.AddComponent<SpriteRenderer>();
		m_muzzleFlareSr.sprite = disc;
		m_muzzleFlareSr.sharedMaterial = mat;
		m_muzzleFlareSr.color = new Color(1f, 0.94f, 0.98f, 0.95f);
		m_muzzleFlareSr.sortingLayerName = beamSortingLayer;
		m_muzzleFlareSr.sortingOrder = beamBaseOrder + 5;

		var wideGo = new GameObject("MuzzleFlareStreak");
		wideGo.transform.SetParent(host, false);
		m_muzzleFlareWide = wideGo.transform;
		m_muzzleFlareWideSr = wideGo.AddComponent<SpriteRenderer>();
		m_muzzleFlareWideSr.sprite = disc;
		m_muzzleFlareWideSr.sharedMaterial = mat;
		m_muzzleFlareWideSr.color = new Color(1f, 0.28f, 0.88f, 0.82f);
		m_muzzleFlareWideSr.sortingLayerName = beamSortingLayer;
		m_muzzleFlareWideSr.sortingOrder = beamBaseOrder + 4;

		// 6. End-cap impact flare.
		var endGo = new GameObject("BeamEndFlare");
		endGo.transform.SetParent(host, false);
		m_endFlare = endGo.transform;
		m_endFlareSr = endGo.AddComponent<SpriteRenderer>();
		m_endFlareSr.sprite = disc;
		m_endFlareSr.sharedMaterial = mat;
		m_endFlareSr.color = new Color(1f, 0.88f, 0.98f, 0.95f);
		m_endFlareSr.sortingLayerName = beamSortingLayer;
		m_endFlareSr.sortingOrder = beamBaseOrder + 5;

		// 7. Continuous muzzle recoil sparks shooting forward/sideways.
		var spGo = new GameObject("AutoMuzzleSparks");
		spGo.transform.SetParent(host, false);
		m_autoMuzzleSparks = spGo.AddComponent<ParticleSystem>();
		m_autoMuzzleSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var mm = m_autoMuzzleSparks.main;
		mm.loop = true;
		mm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
		mm.startSpeed = new ParticleSystem.MinMaxCurve(5f, 16f);
		mm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
		mm.startColor = new Color(1f, 0.82f, 0.96f, 1f);
		mm.simulationSpace = ParticleSystemSimulationSpace.World;
		var me = m_autoMuzzleSparks.emission;
		me.rateOverTime = 48f;
		var ms = m_autoMuzzleSparks.shape;
		ms.shapeType = ParticleSystemShapeType.Cone;
		ms.angle = 32f;
		ms.radius = 0.2f;
		ms.rotation = new Vector3(0f, 90f, 0f);
		var mSize = m_autoMuzzleSparks.sizeOverLifetime;
		mSize.enabled = true;
		mSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
		var mCol = m_autoMuzzleSparks.colorOverLifetime;
		mCol.enabled = true;
		mCol.color = BuildGradient(new Color(1f, 0.98f, 0.9f, 1f), new Color(1f, 0.16f, 0.82f, 0f));
		var mRend = m_autoMuzzleSparks.GetComponent<ParticleSystemRenderer>();
		mRend.sharedMaterial = mat;
		mRend.sortingLayerName = beamSortingLayer;
		mRend.sortingOrder = beamBaseOrder + 4;
	}

	private LineRenderer CreateArcLine(Transform host, string goName, Material mat, string layer, int order, Color c0, Color c1)
	{
		var go = new GameObject(goName);
		go.transform.SetParent(host, false);
		var lr = go.AddComponent<LineRenderer>();
		lr.useWorldSpace = true;
		lr.positionCount = arcSegments;
		lr.sharedMaterial = mat;
		lr.sortingLayerName = layer;
		lr.sortingOrder = order;
		lr.numCapVertices = 4;
		lr.numCornerVertices = 2;
		lr.widthCurve = new AnimationCurve(
			new Keyframe(0f, 0.45f),
			new Keyframe(0.5f, 1.0f),
			new Keyframe(1f, 0.35f));
		lr.colorGradient = BuildGradient(c0, c1);
		return lr;
	}

	public void Activate(Vector2 aimDirection)
	{
		if (aimDirection.sqrMagnitude > 0.0001f)
			m_targetDirection = aimDirection.normalized;

		if (m_state == State.Firing)
		{
			m_stateTimer = activeDuration;
			return;
		}

		if (m_state == State.Charging) return;

		m_direction = m_targetDirection;
		m_angularVelocity = 0f;
		m_state = State.Charging;
		m_stateTimer = chargeDuration;
		Sfx.Play("beam_charge", 0.85f);

		if (pivot != null) pivot.gameObject.SetActive(true);
		SetLinesEnabled(false);
		UpdatePivot();

		if (chargeFx != null)
		{
			chargeFx.Clear(true);
			chargeFx.Play(true);
		}
		if (m_chargeSuction != null)
		{
			m_chargeSuction.Clear(true);
			m_chargeSuction.Play(true);
		}

		if (chargeOrb != null)
		{
			chargeOrb.gameObject.SetActive(true);
			chargeOrb.localScale = Vector3.zero;
		}
		if (m_chargeRing != null) m_chargeRing.gameObject.SetActive(true);
		if (m_chargeCore != null) m_chargeCore.gameObject.SetActive(true);

		if (cam == null && Camera.main != null)
			cam = Camera.main.GetComponent<CameraFollow>();

		if (cam != null)
			cam.ZoomPulse(chargeZoom, zoomInTime, Mathf.Max(0.01f, chargeDuration - zoomInTime));
	}

	public void Deactivate()
	{
		bool wasFiring = m_state == State.Firing;
		StopBeamLoop();
		if (wasFiring) Sfx.Play("beam_end", 0.72f);
		m_state = State.Idle;
		HideAll();
	}

	public void SetAim(Vector2 aimDirection)
	{
		if (!IsActive) return;
		if (aimDirection.sqrMagnitude > 0.0001f)
			m_targetDirection = aimDirection.normalized;
	}

	private void UpdateBeamDirection(float dt, bool firing)
	{
		if (dt <= 0f) return;

		float currentAngle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		float targetAngle = Mathf.Atan2(m_targetDirection.y, m_targetDirection.x) * Mathf.Rad2Deg;
		float delta = Mathf.DeltaAngle(currentAngle, targetAngle);

		float maxSpeed = firing ? beamMaxTurnSpeed : chargeMaxTurnSpeed;
		float accel = firing ? beamTurnAccel : chargeTurnAccel;
		float damping = firing ? beamTurnDamping : 11f;

		// Desired velocity tapers smoothly as we approach the cursor, preventing jitter while keeping massive momentum.
		float desiredSpeed = Mathf.Clamp(delta * (firing ? 2.4f : 5.0f), -maxSpeed, maxSpeed);

		// Accelerate toward desired speed, then brake smoothly when flipping direction or arriving.
		float rate = (Mathf.Sign(desiredSpeed) == Mathf.Sign(m_angularVelocity) && Mathf.Abs(desiredSpeed) > Mathf.Abs(m_angularVelocity))
			? accel
			: accel + Mathf.Abs(m_angularVelocity) * damping;

		m_angularVelocity = Mathf.MoveTowards(m_angularVelocity, desiredSpeed, rate * dt);
		float nextAngle = currentAngle + m_angularVelocity * dt;

		// Snap cleanly only when virtually aligned and nearly stopped.
		if (Mathf.Abs(Mathf.DeltaAngle(nextAngle, targetAngle)) < 0.08f && Mathf.Abs(m_angularVelocity) < 1f)
		{
			nextAngle = targetAngle;
			m_angularVelocity = 0f;
		}

		float rad = nextAngle * Mathf.Deg2Rad;
		m_direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
	}

	private void LateUpdate()
	{
		if (m_state == State.Idle) return;

		float dt = Time.deltaTime;
		m_stateTimer -= dt;

		if (m_state == State.Charging)
		{
			UpdateBeamDirection(dt, false);
			UpdatePivot();
			UpdateChargeOrb();

			if (m_stateTimer <= 0f)
				Fire();

			return;
		}

		if (m_stateTimer <= 0f)
		{
			Deactivate();
			return;
		}

		m_firingElapsed += dt;
		UpdateBeamDirection(dt, true);
		UpdatePivot();
		bool hitSomething = UpdateBeam();

		// Sustained heavy screen shake while shooting the beam!
		float fade = Mathf.Clamp01(m_stateTimer / Mathf.Max(0.01f, fadeOutTime));
		if (cam != null)
		{
			float shakeMag = (sustainShakeMagnitude + (hitSomething ? hitExtraShake : 0f)) * fade;
			cam.MaintainShake(shakeMag, 0.14f);
		}
		if (m_loopSource != null && m_loopSource.isPlaying)
		{
			float enter = Mathf.Clamp01(m_firingElapsed / 0.10f);
			float targetVol = Sfx.Enabled ? (hitSomething ? 0.62f : 0.48f) * enter * fade : 0f;
			float targetPitch = hitSomething ? 1.05f : 1.0f;
			m_loopSource.volume = Mathf.MoveTowards(m_loopSource.volume, targetVol, dt * 6f);
			m_loopSource.pitch = Mathf.MoveTowards(m_loopSource.pitch, targetPitch, dt * 4f);
		}

		m_tickTimer -= Time.deltaTime;
		if (m_tickTimer <= 0f)
		{
			m_tickTimer = tickInterval;
			DamageEnemiesInBeam();
		}
	}

	private void Fire()
	{
		m_state = State.Firing;
		m_stateTimer = activeDuration;
		m_firingElapsed = 0f;
		m_tickTimer = 0f;

		if (chargeFx != null)
			chargeFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		if (m_chargeSuction != null)
			m_chargeSuction.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		if (chargeOrb != null) chargeOrb.gameObject.SetActive(false);
		if (m_chargeRing != null) m_chargeRing.gameObject.SetActive(false);
		if (m_chargeCore != null) m_chargeCore.gameObject.SetActive(false);

		if (muzzleFx != null)
			muzzleFx.Play(true);
		if (m_autoMuzzleSparks != null)
		{
			m_autoMuzzleSparks.Clear(true);
			m_autoMuzzleSparks.Play(true);
		}
		if (m_muzzleFlare != null) m_muzzleFlare.gameObject.SetActive(true);
		if (m_muzzleFlareWide != null) m_muzzleFlareWide.gameObject.SetActive(true);
		if (m_endFlare != null) m_endFlare.gameObject.SetActive(true);

		// Slightly dampen the velocity at ignition so the beam locks straight out with kickback weight.
		m_angularVelocity *= 0.25f;

		SetLinesEnabled(true);
		UpdatePivot();
		UpdateBeam();
		SpawnBlastRing();

		OnFired?.Invoke();
		Sfx.Play("beam_fire", 0.92f);
		StartBeamLoop();
		Hitstop.Trigger(0.045f, 0.04f);

		if (cam != null)
		{
			cam.Shake(fireShakeMagnitude, fireShakeDuration);
			cam.ZoomPulse(0.92f, 0.05f, 0.25f);
		}
	}

	private void SpawnBlastRing()
	{
		var go = new GameObject("BeamBlastRing");
		go.transform.position = Origin;
		float angle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
		go.transform.localScale = new Vector3(0.4f, 0.6f, 1f);

		var sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = GetRingSprite();
		sr.sharedMaterial = GetFxMaterial();
		sr.sortingLayerName = beamSortingLayer;
		sr.sortingOrder = beamBaseOrder + 5;
		sr.color = new Color(1f, 0.90f, 0.98f, 0.95f);
		go.AddComponent<BlastRingFade>().Init(0.28f, new Vector3(1.8f, 4.6f * WidthScale, 1f));
	}

	private class BlastRingFade : MonoBehaviour
	{
		private float m_dur, m_t;
		private Vector3 m_s0, m_s1;
		private SpriteRenderer m_sr;
		private Color m_c0;

		public void Init(float duration, Vector3 endScale)
		{
			m_dur = duration;
			m_s0 = transform.localScale;
			m_s1 = endScale;
			m_sr = GetComponent<SpriteRenderer>();
			m_c0 = m_sr.color;
		}

		private void Update()
		{
			m_t += Time.deltaTime;
			float u = Mathf.Clamp01(m_t / m_dur);
			float ease = 1f - (1f - u) * (1f - u);
			transform.localScale = Vector3.Lerp(m_s0, m_s1, ease);
			Color c = m_c0;
			c.a = (1f - u) * m_c0.a;
			m_sr.color = c;
			if (u >= 1f) Destroy(gameObject);
		}
	}

	private void UpdatePivot()
	{
		if (pivot == null || player == null) return;

		float angle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		pivot.position = Origin;
		pivot.rotation = Quaternion.Euler(0f, 0f, angle);
	}

	private void UpdateChargeOrb()
	{
		float progress = 1f - Mathf.Clamp01(m_stateTimer / chargeDuration);
		// Anticipation pinch right before firing for explosive launch contrast!
		float pinch = progress > 0.90f ? Mathf.Lerp(1f, 0.55f, (progress - 0.90f) / 0.10f) : 1f;
		float pulse = 1f + Mathf.Sin(Time.time * (pulseSpeed * 0.9f)) * 0.16f * progress;
		float s = chargeOrbScale * progress * pulse * pinch;

		if (chargeOrb != null)
		{
			chargeOrb.position = Origin;
			chargeOrb.localScale = Vector3.one * s;
		}
		if (m_chargeCore != null)
		{
			m_chargeCore.position = Origin;
			m_chargeCore.localScale = Vector3.one * (s * 1.15f);
			m_chargeCoreSr.color = Color.Lerp(new Color(1f, 0.65f, 0.98f, 0.9f), Color.white, progress);
		}
		if (m_chargeRing != null)
		{
			m_chargeRing.position = Origin;
			float ringScale = Mathf.Lerp(3.2f, 0.45f, progress * progress);
			m_chargeRing.localScale = Vector3.one * ringScale;
			m_chargeRing.Rotate(0f, 0f, -260f * Time.deltaTime);
			m_chargeRingSr.color = new Color(1f, 0.48f, 0.94f, Mathf.Clamp01(progress * 1.6f));
		}
	}

	private bool UpdateBeam()
	{
		Vector2 origin = Origin;
		RaycastHit2D hit = Physics2D.Raycast(origin, m_direction, length, obstacleLayer);
		bool hitSomething = hit.collider != null;

		m_currentLength = hitSomething ? hit.distance : length;

		Vector2 hitNormal = hitSomething ? hit.normal : -m_direction;
		float enemyDistance = DistanceToStoppingEnemy(origin, m_currentLength);
		if (enemyDistance >= 0f && enemyDistance + enemyStopOvershoot < m_currentLength)
		{
			m_currentLength = enemyDistance + enemyStopOvershoot;
			hitSomething = true;
			hitNormal = -m_direction;
		}
		Vector3 start = origin;
		Vector3 end = origin + m_direction * m_currentLength;
		Vector2 perp = new Vector2(-m_direction.y, m_direction.x);

		// Ignition overshoot punch: blooms huge on frame 0 then settles into pulsing power!
		float enterU = Mathf.Clamp01(m_firingElapsed / Mathf.Max(0.0001f, fireInTime));
		float exitU = Mathf.Clamp01(m_stateTimer / Mathf.Max(0.0001f, fadeOutTime));
		float ignitionPunch = m_firingElapsed < 0.22f ? 1f + 0.48f * Mathf.Exp(-m_firingElapsed * 18f) : 1f;
		float widthFactor = Mathf.Min(enterU, exitU) * ignitionPunch;
		widthFactor *= 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;

		float offset = -Time.time * scrollSpeed;

		for (int i = 0; i < m_lines.Length; i++)
		{
			m_lines[i].SetPosition(0, start);
			m_lines[i].SetPosition(1, end);
			m_lines[i].widthMultiplier = m_baseWidths[i] * widthFactor * WidthScale * (i == 0 ? 1.15f : 1.38f);
			m_materials[i].mainTextureOffset = new Vector2(offset * (i == 0 ? 1.15f : 0.65f), 0f);
		}

		// Wide outer magenta-violet aura ribbon.
		if (m_outerAuraLine != null)
		{
			m_outerAuraLine.SetPosition(0, start);
			m_outerAuraLine.SetPosition(1, end);
			m_outerAuraLine.widthMultiplier = Width * 4.4f * widthFactor * (1f + 0.08f * Mathf.Sin(Time.time * 28f));
		}

		// Crackling helical lightning arcs + subtle heavy-drag bow along the beam when sweeping!
		UpdateEnergyArc(m_arcLineA, origin, m_direction, perp, m_currentLength, widthFactor, 0f, 1.0f, 17f);
		UpdateEnergyArc(m_arcLineB, origin, m_direction, perp, m_currentLength, widthFactor, Mathf.PI * 0.85f, 1.35f, -21f);

		// Pulsing muzzle bloom + lens streak.
		if (m_muzzleFlare != null)
		{
			float mp = 1f + 0.22f * Mathf.Sin(Time.time * 52f);
			m_muzzleFlare.position = start;
			m_muzzleFlare.localScale = Vector3.one * (2.15f * WidthScale * widthFactor * mp);
		}
		if (m_muzzleFlareWide != null)
		{
			float mp = 1f + 0.18f * Mathf.Sin(Time.time * 38f);
			m_muzzleFlareWide.position = start;
			m_muzzleFlareWide.localScale = new Vector3(4.2f * WidthScale * widthFactor * mp, 0.95f * WidthScale * widthFactor, 1f);
		}

		// Bright end-cap flare.
		if (m_endFlare != null)
		{
			float ep = 1f + 0.24f * Mathf.Sin(Time.time * 47f + 1.2f);
			m_endFlare.position = end;
			m_endFlare.localScale = Vector3.one * ((hitSomething ? 2.5f : 1.35f) * WidthScale * widthFactor * ep);
		}

		if (hitFx != null)
		{
			if (hitSomething)
			{
				float normalAngle = Mathf.Atan2(hitNormal.y, hitNormal.x) * Mathf.Rad2Deg;
				hitFx.transform.position = end;
				hitFx.transform.rotation = Quaternion.Euler(0f, 0f, normalAngle);

				if (!hitFx.isPlaying)
					hitFx.Play(true);
			}
			else if (hitFx.isPlaying)
			{
				hitFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
			}
		}

		return hitSomething;
	}

	private void UpdateEnergyArc(LineRenderer arc, Vector2 origin, Vector2 dir, Vector2 perp, float len, float widthFactor, float phaseOffset, float freqScale, float speed)
	{
		if (arc == null) return;

		float amp = Width * 0.72f * widthFactor;
		float time = Time.time * speed;
		// Subtle inertial bow opposing angular sweep so fast turning makes the energy trail lag slightly behind!
		float dragLag = Mathf.Clamp(-m_angularVelocity * 0.014f, -1.1f, 1.1f) * widthFactor;
		for (int i = 0; i < arcSegments; i++)
		{
			float t = i / (float)(arcSegments - 1);
			float envelope = Mathf.Sin(t * Mathf.PI); // pin cleanly at muzzle and end!
			float wave = Mathf.Sin(t * len * 0.55f * freqScale + time + phaseOffset)
				+ 0.45f * Mathf.Sin(t * len * 1.3f - time * 1.6f + phaseOffset * 2f);
			float lagOffset = dragLag * t * t;
			Vector2 p = origin + dir * (t * len) + perp * (wave * amp * envelope + lagOffset);
			m_arcBuffer[i] = new Vector3(p.x, p.y, 0f);
		}
		arc.SetPositions(m_arcBuffer);
		arc.widthMultiplier = 0.13f * WidthScale * widthFactor;
	}

	//Distance to the enemy that ends the beam, or -1 when nothing stops it before maxLength. The beam passes through PierceCount enemies and stops at the next.
	private float DistanceToStoppingEnemy(Vector2 origin, float maxLength)
	{
		int pierce = PierceCount;
		if (pierce == int.MaxValue) return -1f;

		float angle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		int count = Physics2D.BoxCast(origin, new Vector2(enemyProbeLength, Width), angle, m_direction, m_enemyFilter, m_probeHits, maxLength);

		int targets = 0;
		for (int i = 0; i < count && targets < maxProbeHits; i++)
		{
			var damageable = m_probeHits[i].collider.GetComponent<IDamageable>();
			if (damageable == null) continue;

			float distance = m_probeHits[i].distance;
			int existing = System.Array.IndexOf(m_probeTargets, damageable, 0, targets);
			if (existing >= 0)
			{
				if (distance < m_probeDistances[existing]) m_probeDistances[existing] = distance;
				continue;
			}

			m_probeTargets[targets] = damageable;
			m_probeDistances[targets] = distance;
			targets++;
		}

		if (targets <= pierce) return -1f;

		System.Array.Sort(m_probeDistances, 0, targets);
		return m_probeDistances[pierce];
	}

	private void DamageEnemiesInBeam()
	{
		float angle = Mathf.Atan2(m_direction.y, m_direction.x) * Mathf.Rad2Deg;
		Vector2 center = Origin + m_direction * (m_currentLength * 0.5f);

		Collider2D[] hits = Physics2D.OverlapBoxAll(center, new Vector2(m_currentLength, Width), angle, enemyLayer);
		foreach (var hit in hits)
		{
			var damageable = hit.GetComponent<IDamageable>();
			damageable?.TakeDamage(new DamageInfo(damagePerTick, m_direction * knockbackForce, isProjectile: false, source: DamageSource.Beam));
		}
	}

	private void SetLinesEnabled(bool value)
	{
		if (m_lines != null)
		{
			for (int i = 0; i < m_lines.Length; i++)
				m_lines[i].enabled = value;
		}
		if (m_outerAuraLine != null) m_outerAuraLine.enabled = value;
		if (m_arcLineA != null) m_arcLineA.enabled = value;
		if (m_arcLineB != null) m_arcLineB.enabled = value;
	}

	private void HideAll()
	{
		SetLinesEnabled(false);

		if (chargeFx != null)
			chargeFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		if (m_chargeSuction != null)
			m_chargeSuction.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		if (muzzleFx != null)
			muzzleFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		if (m_autoMuzzleSparks != null)
			m_autoMuzzleSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		if (hitFx != null)
			hitFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		if (chargeOrb != null) chargeOrb.gameObject.SetActive(false);
		if (m_chargeRing != null) m_chargeRing.gameObject.SetActive(false);
		if (m_chargeCore != null) m_chargeCore.gameObject.SetActive(false);
		if (m_muzzleFlare != null) m_muzzleFlare.gameObject.SetActive(false);
		if (m_muzzleFlareWide != null) m_muzzleFlareWide.gameObject.SetActive(false);
		if (m_endFlare != null) m_endFlare.gameObject.SetActive(false);

		if (pivot != null)
			pivot.gameObject.SetActive(false);
	}

	private static Gradient BuildGradient(Color c0, Color c1)
	{
		var g = new Gradient();
		g.SetKeys(
			new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 1f) },
			new[] { new GradientAlphaKey(c0.a, 0f), new GradientAlphaKey(c1.a, 1f) });
		return g;
	}

	private Material GetFxMaterial()
	{
		if (fxMaterial != null) return fxMaterial;
		if (s_fallbackMat == null)
		{
			Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
			if (s == null) s = Shader.Find("Sprites/Default");
			s_fallbackMat = new Material(s);
		}
		return s_fallbackMat;
	}

	private Sprite GetGlowSprite()
	{
		if (glowSprite != null) return glowSprite;
		if (s_fallbackDisc == null)
		{
			const int size = 32;
			var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
			tex.wrapMode = TextureWrapMode.Clamp;
			float r = (size - 1) * 0.5f;
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
					float a = Mathf.Clamp01(1f - d);
					a = a * a;
					tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
				}
			}
			tex.Apply();
			s_fallbackDisc = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		}
		return s_fallbackDisc;
	}

	private static Material GetRibbonMaterial()
	{
		if (s_ribbonMat != null) return s_ribbonMat;
		const int w = 4;
		const int h = 64;
		var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		for (int y = 0; y < h; y++)
		{
			float v = (y / (float)(h - 1)) * 2f - 1f; // -1..1 across ribbon width
			float falloff = Mathf.Clamp01(1f - Mathf.Abs(v));
			falloff = falloff * falloff * (3f - 2f * falloff);
			for (int x = 0; x < w; x++)
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, falloff));
		}
		tex.Apply();
		Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
		if (s == null) s = Shader.Find("Sprites/Default");
		s_ribbonMat = new Material(s);
		s_ribbonMat.mainTexture = tex;
		return s_ribbonMat;
	}

	private static Sprite GetRingSprite()
	{
		if (s_fallbackRing != null) return s_fallbackRing;
		const int size = 64;
		var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		float r = (size - 1) * 0.5f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
				float band = 1f - Mathf.Clamp01(Mathf.Abs(d - 0.78f) / 0.16f);
				float a = band * band;
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
			}
		}
		tex.Apply();
		s_fallbackRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		return s_fallbackRing;
	}
}
