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
	private const int damagePerTick = 4; //Damage per tick
	private const float knockbackForce = 4f; //Knockback force
	private const float tickInterval = 0.25f; //Tick interval
	private const float activeDuration = 10f; //Active duration

	private const float chargeDuration = 0.9f; //Charge duration
	private const float chargeZoom = 0.8f; //Charge zoom
	private const float zoomInTime = 0.15f; //Zoom in time
	[Header("Charge")]
	[SerializeField] private Transform chargeOrb;
	private const float chargeOrbScale = 1f; //Charge orb scale
	[SerializeField] private ParticleSystem chargeFx;

	private const float fireShakeMagnitude = 0.15f; //Fire shake magnitude
	private const float fireShakeDuration = 0.3f; //Fire shake duration
	private const float fireInTime = 0.08f; //Fire in time
	private const float fadeOutTime = 0.25f; //Fade out time
	[Header("Fire")]
	[SerializeField] private ParticleSystem muzzleFx;

	[Header("Visuals")]
	[SerializeField] private LineRenderer coreLine;
	[SerializeField] private LineRenderer glowLine;
	[SerializeField] private ParticleSystem hitFx;
	private const float scrollSpeed = 3f; //Scroll speed
	private const float pulseAmount = 0.06f; //Pulse amount
	private const float pulseSpeed = 40f; //Pulse speed

	public bool IsActive => m_state != State.Idle;
	public bool IsFiring => m_state == State.Firing;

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

	private Transform m_tip;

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

		HideAll();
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

	public void Activate(Vector2 aimDirection)
	{
		if (aimDirection.sqrMagnitude > 0.0001f)
			m_direction = aimDirection.normalized;

		if (m_state == State.Firing)
		{
			m_stateTimer = activeDuration;
			return;
		}

		if (m_state == State.Charging) return;

		m_state = State.Charging;
		m_stateTimer = chargeDuration;

		if (pivot != null) pivot.gameObject.SetActive(true);
		SetLinesEnabled(false);
		UpdatePivot();

		if (chargeFx != null)
		{
			chargeFx.Clear(true);
			chargeFx.Play(true);
		}

		if (chargeOrb != null)
		{
			chargeOrb.gameObject.SetActive(true);
			chargeOrb.localScale = Vector3.zero;
		}

		if (cam == null && Camera.main != null)
			cam = Camera.main.GetComponent<CameraFollow>();

		if (cam != null)
			cam.ZoomPulse(chargeZoom, zoomInTime, Mathf.Max(0.01f, chargeDuration - zoomInTime));
	}

	public void Deactivate()
	{
		m_state = State.Idle;
		HideAll();
	}

	public void SetAim(Vector2 aimDirection)
	{
		if (!IsActive) return;
		if (aimDirection.sqrMagnitude > 0.0001f)
			m_direction = aimDirection.normalized;
	}

	private void LateUpdate()
	{
		if (m_state == State.Idle) return;

		m_stateTimer -= Time.deltaTime;

		if (m_state == State.Charging)
		{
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

		m_firingElapsed += Time.deltaTime;
		UpdatePivot();
		UpdateBeam();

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

		if (chargeOrb != null)
			chargeOrb.gameObject.SetActive(false);

		if (muzzleFx != null)
			muzzleFx.Play(true);

		SetLinesEnabled(true);
		UpdatePivot();
		UpdateBeam();

		if (cam != null)
			cam.Shake(fireShakeMagnitude, fireShakeDuration);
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
		if (chargeOrb == null) return;

		float progress = 1f - Mathf.Clamp01(m_stateTimer / chargeDuration);
		float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * 0.1f * progress;
		chargeOrb.localScale = Vector3.one * (chargeOrbScale * progress * pulse);
	}

	private void UpdateBeam()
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

		float widthFactor = Mathf.Min(
			Mathf.Clamp01(m_firingElapsed / Mathf.Max(0.0001f, fireInTime)),
			Mathf.Clamp01(m_stateTimer / Mathf.Max(0.0001f, fadeOutTime)));
		widthFactor *= 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;

		float offset = -Time.time * scrollSpeed;

		for (int i = 0; i < m_lines.Length; i++)
		{
			m_lines[i].SetPosition(0, start);
			m_lines[i].SetPosition(1, end);
			m_lines[i].widthMultiplier = m_baseWidths[i] * widthFactor * WidthScale;
			m_materials[i].mainTextureOffset = new Vector2(offset * (i == 0 ? 1f : 0.5f), 0f);
		}

		if (hitFx == null) return;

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
		if (m_lines == null) return;

		for (int i = 0; i < m_lines.Length; i++)
			m_lines[i].enabled = value;
	}

	private void HideAll()
	{
		SetLinesEnabled(false);

		if (chargeFx != null)
			chargeFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		if (muzzleFx != null)
			muzzleFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		if (hitFx != null)
			hitFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		if (chargeOrb != null)
			chargeOrb.gameObject.SetActive(false);

		if (pivot != null)
			pivot.gameObject.SetActive(false);
	}
}
