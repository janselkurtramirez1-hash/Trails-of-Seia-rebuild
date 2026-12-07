using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared brain for every common enemy: health, white hit-flash, knockback stun,
/// "do I see the player?" logic, ledge-safe walking and the charge-up telegraph.
/// ZombieEnemy and RangerEnemy only implement Think() (movement + when to attack).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour, IDamageable
{
	private const int defaultMaxHealth = 30; //Default max health

	private const float detectRange = 6f; //Detect range
	[Header("Awareness")]
	[Tooltip("...AND they are inside the camera view, so nothing walks up to you from off-screen. Enemies spawned by a division wave ignore both checks and always chase.")]
	[SerializeField] private bool onlyActWhenOnScreen = true;
	private const float screenMargin = 0.05f; //Screen margin
	[Tooltip("Leave empty to auto-find by the 'Player' tag at Awake.")]
	[SerializeField] private Transform player;

	[Header("Ledge detection")]
	[Tooltip("Where the ledge probe sits, measured from the collider: X = how far beyond the front edge, Y = how far below the feet (negative). Leave Ground empty to disable (it then falls back to the 'Ground' layer).")]
	[SerializeField] private Vector2 ledgeCheckOffset = new Vector2(0.05f, -0.25f);
	private const float ledgeCheckRadius = 0.15f; //Ledge check radius
	private const float wallProbeDistance = 0.08f; //How far past the collider face a wall probe reaches
	private const int wallProbeRays = 6; //Horizontal rays used to catch tile corners
	private const float wallProbeMinNormalX = 0.6f; //Only faces this vertical count as a wall
	[SerializeField] private LayerMask whatIsGround;

	[Header("Jumping (Terraria-style)")]
	[Tooltip("Needs Ground set above and a Collider2D on the enemy. Jumps over steps/walls in its way and across small gaps.")]
	[SerializeField] private bool canJump = true;
	private const float defaultJumpForce = 9f; //Default jump force
	private const float maxJumpObstacleHeight = 2f; //Max jump obstacle height
	private const float obstacleCheckDistance = 0.2f; //Obstacle check distance
	private const float defaultJumpCooldown = 0.5f; //Default jump cooldown
	[Tooltip("Instead of stopping at a ledge, jump across the gap if there is ground to land on.")]
	[SerializeField] private bool jumpGaps = true;
	private const float maxGapWidth = 3f; //Max gap width
	[Tooltip("If the player is above and close in X, hop up toward them (works great with one-way platforms; solid platforms will bonk its head).")]
	[SerializeField] private bool jumpTowardHigherPlayer = true;
	private const float higherPlayerHeight = 1.2f; //Higher player height
	private const float higherPlayerMaxXDistance = 3f; //Higher player max X distance
	private const float ceilingClearance = 0.8f; //Ceiling clearance

	[Header("Pathfinding")]
	[Tooltip("Enemies plan a route to the player (walk / jump / drop) instead of walking blindly in a straight line. Needs Ground set above. Draw it with the enemy selected in the Scene view.")]
	[SerializeField] private bool usePathfinding = true;
	private const float repathInterval = 0.35f; //Repath interval
	private const float maxDropHeight = 30f; //Max drop height
	private const float airborneChaseHeight = 4f; //Airborne chase height

	[Header("Variety (so enemies don't all move the same)")]
	[Tooltip("Each enemy gets its own walking speed, up to this fraction slower/faster (0.15 = +-15%).")]
	[Range(0f, 0.4f)]
	[SerializeField] private float speedVariation = 0.15f;
	private const float maxReactionDelay = 0.4f; //Max reaction delay
	private const float approachSpread = 1.5f; //Approach spread
	private const float separationRadius = 1.2f; //Separation radius
	private const float separationStrength = 1.5f; //Separation strength
	[Tooltip("Random +- on attack cooldowns so a group doesn't attack in sync (0.25 = +-25%).")]
	[Range(0f, 0.5f)]
	[SerializeField] private float cooldownVariation = 0.25f;

	[Header("Attack charge-up indicator")]
	[SerializeField] private Color telegraphColor = new Color(1f, 0.25f, 0.25f, 1f);
	private const float telegraphStartRadius = 1.3f; //Telegraph start radius
	private const float telegraphEndRadius = 0.2f; //Telegraph end radius
	private const float telegraphLineWidth = 0.06f; //Telegraph line width
	[Tooltip("Ring centre relative to the enemy.")]
	[SerializeField] private Vector2 telegraphOffset = Vector2.zero;
	[Tooltip("Optional. Drag in a Telegraph child that already exists in the prefab (a LineRenderer + AttackTelegraph). When empty, the ring is created at Awake exactly like before.")]
	[SerializeField] private AttackTelegraph telegraphChild;

	[Header("Hit feedback")]
	[Tooltip("Sprites turn this colour (white) as a solid silhouette when hit.")]
	[SerializeField] private Color flashColor = Color.white;
	private const float flashDuration = 0.08f; //Flash duration
	[Tooltip("Optional. Assign your own 'sprite flash' material/shader-graph material for a perfect white flash. Leave empty to use Unity's built-in 'GUI/Text Shader' as a solid-colour silhouette.")]
	[SerializeField] private Material flashMaterial;
	private const float knockbackLockDuration = 0.15f; //Knockback lock duration
	[Tooltip("If true, getting hit during a charge-up cancels the attack.")]
	[SerializeField] private bool hitInterruptsAttack = true;

	[Header("Health bar & damage numbers")]
	[Tooltip("Adds an EnemyHealthBar (floating bar above the enemy) automatically at Awake. Turn off if you add/tune the component by hand.")]
	[SerializeField] private bool showHealthBar = true;
	[SerializeField] private bool showDamageNumbers = true;
	[SerializeField] private Color damageNumberColor = new Color(1f, 0.85f, 0.25f, 1f);
	private const float damageNumberSize = 1f; //Damage number size

	/// <summary>Raised once when this enemy is destroyed (died or removed). Division waves listen to this.</summary>
	public event Action<EnemyBase> Removed;
	public event Action Hit;
	public event Action Died;
	public event Action AttackWindupStarted;
	public event Action AttackStruck;

	private const float deathDelay = 1f; //Death delay
	private bool m_removedRaised;

	public bool IsDead { get; private set; }
	public int MaxHealth => MaxHP;
	public int CurrentHealth => Mathf.Max(0, m_currentHealth);

	protected Rigidbody2D Rb => m_rb;
	protected Transform Player => player;
	public bool FacingRight => m_facingRight;
	public bool IsAttacking => m_attackRoutine != null;
	public bool OnGround => IsGrounded();
	protected bool AttackReady => Time.time >= m_nextAttackTime;

	private int m_currentHealth;
	private Rigidbody2D m_rb;
	private SpriteRenderer[] m_sprites;
	private Color[] m_originalColors;
	private Material[] m_originalMaterials;
	private bool m_facingRight = true;
	private bool m_isStunned;
	private bool m_alwaysAggro;
	private float m_nextAttackTime;
	private AttackTelegraph m_telegraph;
	private Coroutine m_attackRoutine;
	private Coroutine m_flashRoutine;
	private Coroutine m_stunRoutine;
	private Camera m_cam;
	private Collider2D m_col;
	private float m_nextJumpTime;
	private bool m_wasGrounded;
	private bool m_airTracking;
	private float m_leftGroundY;

	private float m_speedMul = 1f;
	private float m_personality;      // -1..1, fixed per enemy
	private float m_approachOffset;
	private bool m_wasAware;
	private float m_wakeTime;
	private static readonly List<EnemyBase> s_all = new List<EnemyBase>();

	private Collider2D m_playerCol;
	private readonly List<PathStep> m_path = new List<PathStep>();
	private int m_pathIndex;
	private bool m_pathValid;
	private bool m_pathReached;
	private Vector2 m_lastPlayerGround;
	private bool m_hasPlayerGround;
	private float m_nextRepathTime;
	private float m_pathActiveUntil;
	private float m_stuckTimer;
	private float m_stuckRefX;
	private bool m_routeUnreachable;
	private float m_nextPlayerLookup;

	private static Material s_defaultFlashMaterial;
	private static PhysicsMaterial2D s_noFriction;

	/// <summary>Fixed random value between -1 and 1 for this enemy. Subclasses use it to vary their own distances etc.</summary>
	protected float Personality => m_personality;

	/// <summary>Where this enemy heads when chasing: the player's feet, shifted sideways by this enemy's own random offset (fades out when close).</summary>
	protected Vector2 ChaseGoal
	{
		get
		{
			Vector2 goal = PlayerGroundFeet;
			float dist = Mathf.Abs(goal.x - FeetPos.x);
			float fade = Mathf.Clamp((dist - 2f) / 3f, 0f, 1f);
			return goal + new Vector2(m_approachOffset * fade, 0f);
		}
	}

	private void OnEnable()
	{
		if (!s_all.Contains(this)) s_all.Add(this);
	}

	private void OnDisable()
	{
		s_all.Remove(this);
	}

	/// <summary>Max health of this enemy. Override to give a type its own health pool.</summary>
	protected virtual int MaxHP => defaultMaxHealth;

	/// <summary>Takes the incoming hit and returns the damage that is really applied. Return 0 to block the hit.</summary>
	protected virtual int ModifyDamage(DamageInfo info) => info.amount;

	/// <summary>Returns the knockback velocity that is really applied for this hit.</summary>
	protected virtual Vector2 ModifyKnockback(DamageInfo info) => info.knockback;

	/// <summary>Return false for super-armor: the hit then neither stuns nor cancels the current attack.</summary>
	protected virtual bool HitStaggers(DamageInfo info) => true;

	/// <summary>Called when ModifyDamage returned 0 (a blocked hit), for sparks and similar feedback.</summary>
	protected virtual void OnHitBlocked(DamageInfo info) { }

	/// <summary>Jump speed used by every jump and by the path planner.</summary>
	protected virtual float JumpForceValue => defaultJumpForce;

	/// <summary>Seconds between jumps.</summary>
	protected virtual float JumpCooldownValue => defaultJumpCooldown;

	/// <summary>Raised from FixedUpdate when the enemy goes from airborne to grounded. fallHeight is how far it dropped.</summary>
	protected virtual void OnLanded(float fallHeight) { }

	/// <summary>When true (default) horizontal velocity is zeroed every step while an attack runs. Moving attacks return false and drive the velocity themselves.</summary>
	protected virtual bool FreezeDuringAttack => true;

	protected virtual void Awake()
	{
		m_rb = GetComponent<Rigidbody2D>();
		m_col = GetComponent<Collider2D>();
		if (m_col == null) m_col = GetComponentInChildren<Collider2D>();
		UseFrictionlessMaterial();
		m_currentHealth = MaxHP;

		// Hand-placed enemies often have this left empty. Fall back to the standard ground layer so
		// grounding, ledge checks and pathfinding keep working instead of silently switching off.
		if (whatIsGround.value == 0)
		{
			whatIsGround = LayerMask.GetMask("Ground");
			if (whatIsGround.value == 0)
				Debug.LogWarning("EnemyBase: 'What Is Ground' is empty on " + name + " and there is no 'Ground' layer. Grounding, ledge checks and pathfinding are disabled.", this);
		}

		m_speedMul = 1f + UnityEngine.Random.Range(-speedVariation, speedVariation);
		m_personality = UnityEngine.Random.Range(-1f, 1f);
		m_approachOffset = UnityEngine.Random.Range(-approachSpread, approachSpread);

		m_sprites = GetComponentsInChildren<SpriteRenderer>();
		m_originalColors = new Color[m_sprites.Length];
		m_originalMaterials = new Material[m_sprites.Length];
		for (int i = 0; i < m_sprites.Length; i++)
		{
			m_originalColors[i] = m_sprites[i].color;
			m_originalMaterials[i] = m_sprites[i].sharedMaterial;
		}

		EnsurePlayerReference();

		if (telegraphChild != null)
		{
			m_telegraph = telegraphChild;
			m_telegraph.Init(telegraphColor, telegraphLineWidth, true);
		}
		else
		{
			m_telegraph = AttackTelegraph.Create(transform, telegraphOffset, telegraphColor, telegraphLineWidth);
		}

		if (showHealthBar && GetComponent<EnemyHealthBar>() == null)
			gameObject.AddComponent<EnemyHealthBar>();
	}

	/// <summary>
	/// Gives the body collider a frictionless material. Ground tiles use the project default (friction 0.4), and with a
	/// frictiony contact the body drags slowly down a ledge face instead of pressing flat against it. Combine is set to
	/// Minimum so the tile's own friction never wins. Applied at runtime, so hand-placed enemies are fixed too.
	/// </summary>
	private void UseFrictionlessMaterial()
	{
		if (m_col == null || m_col.isTrigger) return;

		if (s_noFriction == null)
		{
			s_noFriction = new PhysicsMaterial2D("EnemyNoFriction") { friction = 0f, bounciness = 0f };
			s_noFriction.frictionCombine = PhysicsMaterialCombine2D.Minimum;
		}

		m_col.sharedMaterial = s_noFriction;
	}

	/// <summary>
	/// Finds the player by tag when none is assigned. Retried on a short timer, so enemies placed in a level
	/// before the player exists (or spawned by a wave later) still get a target instead of standing still forever.
	/// </summary>
	private void EnsurePlayerReference()
	{
		if (player != null) return;
		if (Time.time < m_nextPlayerLookup) return;

		m_nextPlayerLookup = Time.time + 0.5f;

		GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
		if (playerObj == null) return;

		player = playerObj.transform;
		m_playerCol = player.GetComponent<Collider2D>();
		if (m_playerCol == null) m_playerCol = player.GetComponentInChildren<Collider2D>();
	}

	private void FixedUpdate()
	{
		CheckLanding();

		if (IsDead || m_isStunned) return;

		// Mid-attack the enemy stands still (the windup is the player's chance to dodge).
		if (IsAttacking)
		{
			if (FreezeDuringAttack) StopHorizontal();
			return;
		}

		if (!HasTarget())
		{
			StopHorizontal();
			m_wasAware = false;
			return;
		}

		// Not every enemy reacts the instant it notices you.
		if (!m_wasAware)
		{
			m_wasAware = true;
			m_wakeTime = Time.time + UnityEngine.Random.Range(0f, maxReactionDelay);
		}

		if (Time.time < m_wakeTime)
		{
			StopHorizontal();
			return;
		}

		if (ShouldHopToHigherPlayer && Time.time > m_pathActiveUntil) TryHopToHigherPlayer();

		Think();
		ApplySeparation();
	}

	/// <summary>Tracks the Y where the enemy left the ground and raises OnLanded when it touches down again.</summary>
	private void CheckLanding()
	{
		if (whatIsGround.value == 0 || m_col == null) return;

		bool grounded = IsGrounded();
		if (!grounded && (m_wasGrounded || !m_airTracking))
		{
			// Left the ground (or spawned in the air): remember where.
			m_leftGroundY = FeetPos.y;
			m_airTracking = true;
		}
		else if (grounded && m_airTracking)
		{
			m_airTracking = false;
			if (!IsDead) OnLanded(Mathf.Max(0f, m_leftGroundY - FeetPos.y));
		}

		m_wasGrounded = grounded;
	}

	/// <summary>Nudges this enemy away from close neighbours so a group doesn't stack on one pixel.</summary>
	private void ApplySeparation()
	{
		if (separationRadius <= 0f || separationStrength <= 0f || !IsGrounded()) return;

		float push = 0f;
		for (int i = 0; i < s_all.Count; i++)
		{
			EnemyBase other = s_all[i];
			if (other == this || other == null || other.IsDead) continue;

			Vector2 d = transform.position - other.transform.position;
			float ax = Mathf.Abs(d.x);
			if (Mathf.Abs(d.y) > 1f || ax >= separationRadius) continue;

			float dir = ax < 0.01f ? (GetHashCode() > other.GetHashCode() ? 1f : -1f) : (d.x >= 0f ? 1f : -1f);
			push += dir * (1f - ax / separationRadius);
		}

		if (push == 0f) return;
		push = Mathf.Clamp(push, -1f, 1f);

		// Never shove itself off a ledge.
		if (!GroundAhead(push >= 0f ? 1f : -1f)) return;

		Vector2 v = m_rb.linearVelocity;
		v.x += push * separationStrength;
		m_rb.linearVelocity = v;
	}

	/// <summary>Called every physics step while the enemy can see the player, isn't stunned and isn't mid-attack.</summary>
	protected abstract void Think();

	// ------------------------------------------------------------------ awareness

	/// <summary>
	/// Division waves call this on the enemies they spawn: "no range" enemies that
	/// simply chase/attack the player wherever they are in the division.
	/// </summary>
	public void SetAlwaysAggro(bool value)
	{
		m_alwaysAggro = value;
	}

	protected bool HasTarget()
	{
		EnsurePlayerReference();
		if (player == null) return false;
		if (m_alwaysAggro) return true;

		if (Vector2.Distance(transform.position, player.position) > detectRange) return false;
		if (onlyActWhenOnScreen && !IsOnScreen()) return false;
		return true;
	}

	private bool IsOnScreen()
	{
		if (m_cam == null) m_cam = Camera.main;
		if (m_cam == null) return true;

		Vector3 v = m_cam.WorldToViewportPoint(transform.position);
		return v.x > -screenMargin && v.x < 1f + screenMargin
			&& v.y > -screenMargin && v.y < 1f + screenMargin;
	}

	// ------------------------------------------------------------------ movement helpers

	protected void FaceDirection(float dir)
	{
		if ((dir > 0f && !m_facingRight) || (dir < 0f && m_facingRight))
		{
			m_facingRight = !m_facingRight;
			Vector3 scale = transform.localScale;
			scale.x *= -1f;
			transform.localScale = scale;
		}
	}

	/// <summary>
	/// Walks along X. On the ground it checks for walls/steps (jumps them if it can) and ledges
	/// (jumps small gaps or stops). In the air it just keeps drifting toward dir.
	/// Pass allowJump:false for idle pacing so it turns around at walls instead of hopping them.
	/// Returns false if it couldn't move (blocked / stopped), true otherwise. Does NOT change facing.
	/// </summary>
	protected bool MoveHorizontal(float dir, float speed, bool allowJump = true)
	{
		if (Mathf.Abs(dir) < 0.01f)
		{
			StopHorizontal();
			return false;
		}

		float sign = Mathf.Sign(dir);
		float vy = m_rb.linearVelocity.y;
		speed *= m_speedMul;

		// No ground mask set, or mid-air (jumping / falling): just keep moving toward the target.
		if (whatIsGround.value == 0 || !IsGrounded())
		{
			// Airborne and against a wall: stop pushing into it so gravity can pull it down (no wall sticking).
			float airX = IsTouchingWall(sign) ? 0f : sign * speed;
			m_rb.linearVelocity = new Vector2(airX, vy);
			return true;
		}

		Bounds b = GetBounds();
		Vector2 dirVec = new Vector2(sign, 0f);
		float edgeX = b.center.x + sign * b.extents.x;
		float feetY = b.min.y;
		bool jumpAllowed = canJump && allowJump;

		// 1) Something in the way at foot level? Jump it if it isn't too tall.
		bool lowBlocked = Physics2D.Raycast(new Vector2(edgeX, feetY + 0.1f), dirVec, obstacleCheckDistance, whatIsGround);
		if (lowBlocked)
		{
			float limit = Mathf.Min(maxJumpObstacleHeight, JumpApex() * 0.9f);
			bool tooTall = Physics2D.Raycast(new Vector2(edgeX, feetY + limit), dirVec, obstacleCheckDistance, whatIsGround);

			if (jumpAllowed && !tooTall && TryJump(sign * speed))
				return true;

			StopHorizontal();
			return false;
		}

		// 2) No ground ahead? Jump across if there's somewhere to land, otherwise stop at the ledge.
		if (!GroundAhead(sign))
		{
			if (jumpAllowed && jumpGaps && GapIsJumpable(sign, b, speed) && TryJump(sign * speed))
				return true;

			StopHorizontal();
			return false;
		}

		m_rb.linearVelocity = new Vector2(sign * speed, vy);
		return true;
	}

	/// <summary>Zeroes horizontal velocity. Flying enemies override this to stop completely.</summary>
	protected virtual void StopHorizontal()
	{
		m_rb.linearVelocity = new Vector2(0f, m_rb.linearVelocity.y);
	}

	// ------------------------------------------------------------------ jumping helpers

	/// <summary>Subclasses can turn off the "hop up toward a higher player" behaviour.</summary>
	protected virtual bool ShouldHopToHigherPlayer => jumpTowardHigherPlayer;

	protected bool IsGrounded()
	{
		if (whatIsGround.value == 0 || m_col == null) return false;

		Bounds b = m_col.bounds;
		Vector2 center = new Vector2(b.center.x, b.min.y - 0.05f);
		return Physics2D.OverlapBox(center, new Vector2(b.size.x * 0.8f, 0.1f), 0f, whatIsGround) != null;
	}

	/// <summary>
	/// Centre of the ledge probe in front of the body on the given side (-1 / +1). X is measured out from the
	/// collider edge and Y down from the feet, so the probe follows the real body instead of the pivot.
	/// </summary>
	private Vector2 LedgeProbe(float sign)
	{
		Bounds b = GetBounds();
		return new Vector2(b.center.x + sign * (b.extents.x + ledgeCheckOffset.x), b.min.y + ledgeCheckOffset.y);
	}

	/// <summary>True when there is ground under the probe in front of the body (i.e. no ledge that way).</summary>
	protected bool GroundAhead(float sign)
	{
		if (whatIsGround.value == 0 || m_col == null) return true;
		return Physics2D.OverlapCircle(LedgeProbe(sign), ledgeCheckRadius, whatIsGround) != null;
	}

	/// <summary>
	/// True if the body is touching a wall on the given side (-1 / +1). The box is shortened vertically so the
	/// floor and ceiling don't count. Used so enemies in the air never press into a wall (which makes them stick).
	/// A box alone can slip past a single tile corner, so the face is also sampled with horizontal rays.
	/// </summary>
	protected bool IsTouchingWall(float sign)
	{
		if (whatIsGround.value == 0 || m_col == null) return false;

		Bounds b = m_col.bounds;
		Vector2 size = new Vector2(b.size.x, Mathf.Max(0.1f, b.size.y - 0.2f));
		if (Physics2D.BoxCast(b.center, size, 0f, new Vector2(sign, 0f), wallProbeDistance, whatIsGround).collider != null)
			return true;

		// Corner / ledge-face case: shoot rays along the whole side and keep only near-vertical hits,
		// so the tile top under the feet never reads as a wall.
		float reach = b.extents.x + wallProbeDistance;
		float top = b.max.y - 0.06f;
		float bottom = b.min.y + 0.06f;
		for (int i = 0; i < wallProbeRays; i++)
		{
			float t = wallProbeRays <= 1 ? 0.5f : (float)i / (wallProbeRays - 1);
			Vector2 origin = new Vector2(b.center.x, Mathf.Lerp(top, bottom, t));
			RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(sign, 0f), Mathf.Max(0.02f, reach), whatIsGround);
			if (hit.collider != null && hit.distance > 0.01f && Mathf.Abs(hit.normal.x) >= wallProbeMinNormalX) return true;
		}

		return false;
	}

	private Bounds GetBounds()
	{
		return m_col != null ? m_col.bounds : new Bounds(transform.position, Vector3.one);
	}

	private float Gravity()
	{
		return Mathf.Abs(Physics2D.gravity.y * m_rb.gravityScale);
	}

	private float JumpApex()
	{
		float g = Gravity();
		return g < 0.01f ? 0f : (JumpForceValue * JumpForceValue) / (2f * g);
	}

	private bool TryJump(float horizontalVelocity)
	{
		if (!canJump || Time.time < m_nextJumpTime) return false;

		m_nextJumpTime = Time.time + JumpCooldownValue;
		m_rb.linearVelocity = new Vector2(horizontalVelocity, JumpForceValue);
		return true;
	}

	private bool GapIsJumpable(float sign, Bounds b, float speed)
	{
		float g = Gravity();
		if (g < 0.01f) return false;

		// How far it can actually travel horizontally during one jump.
		float reach = speed * (2f * JumpForceValue / g) * 0.8f;
		float maxDist = Mathf.Min(maxGapWidth, reach);

		for (float d = b.extents.x + 0.5f; d <= maxDist; d += 0.5f)
		{
			Vector2 origin = new Vector2(b.center.x + sign * d, b.min.y + 0.5f);
			if (Physics2D.Raycast(origin, Vector2.down, 1.5f, whatIsGround))
				return true;
		}

		return false;
	}

	private void TryHopToHigherPlayer()
	{
		if (!canJump || player == null) return;
		if (Time.time < m_nextJumpTime || !IsGrounded()) return;

		// No route to the player means no hop either: this is what turned into jump spam at a ledge.
		if (PlayerUnreachable) return;

		// Compare against the floor the player stands on, not his height in the air, so a jumping player doesn't make us hop.
		Vector2 to = PlayerGroundFeet - FeetPos;
		if (to.y < higherPlayerHeight || Mathf.Abs(to.x) > higherPlayerMaxXDistance) return;
		if (to.y > JumpApex() * 0.9f) return; // higher than we can possibly reach

		Bounds b = GetBounds();
		if (Physics2D.Raycast(new Vector2(b.center.x, b.max.y), Vector2.up, ceilingClearance, whatIsGround)) return;

		TryJump(m_rb.linearVelocity.x);
	}

	// ------------------------------------------------------------------ positions

	protected LayerMask GroundMask => whatIsGround;

	/// <summary>Where this enemy's feet are (bottom-centre of its collider).</summary>
	protected Vector2 FeetPos
	{
		get
		{
			Bounds b = GetBounds();
			return new Vector2(b.center.x, b.min.y);
		}
	}

	/// <summary>Centre of this enemy's collider (a good "chest" height to shoot from).</summary>
	protected Vector2 BodyCenter => GetBounds().center;

	protected Vector2 PlayerFeet
	{
		get
		{
			if (m_playerCol != null)
			{
				Bounds b = m_playerCol.bounds;
				return new Vector2(b.center.x, b.min.y);
			}
			return (Vector2)player.position + Vector2.down * 0.5f;
		}
	}

	/// <summary>
	/// Where the player is (or is about to be) STANDING: his feet if he is on the ground, the floor right under him
	/// while he jumps, and the last place he stood if he is high over a pit. Enemies chase this instead of his
	/// airborne position, so they don't jump every time the player does.
	/// </summary>
	protected Vector2 PlayerGroundFeet
	{
		get
		{
			Vector2 f = PlayerFeet;
			if (player == null || whatIsGround.value == 0) return f;

			RaycastHit2D hit = Physics2D.Raycast(f + Vector2.up * 0.15f, Vector2.down, 40f, whatIsGround);
			if (hit.collider != null)
			{
				float airHeight = f.y - hit.point.y;
				Vector2 floor = new Vector2(f.x, hit.point.y);

				if (airHeight <= 0.3f)
				{
					m_lastPlayerGround = floor;
					m_hasPlayerGround = true;
					return floor; // standing
				}

				if (airHeight <= airborneChaseHeight) return floor; // jumping: where he will land
			}

			return m_hasPlayerGround ? m_lastPlayerGround : f;
		}
	}

	protected Vector2 PlayerCenter
	{
		get { return m_playerCol != null ? (Vector2)m_playerCol.bounds.center : (Vector2)player.position; }
	}

	// ------------------------------------------------------------------ pathfinding

	protected PathAgentProfile BuildPathProfile(float speed)
	{
		return new PathAgentProfile
		{
			ground = whatIsGround,
			bodySize = GetBounds().size,
			speed = speed,
			jumpForce = canJump ? JumpForceValue : 0f,
			gravity = Gravity(),
			maxFallHeight = maxDropHeight
		};
	}

	/// <summary>
	/// Plans a route to a feet position right now. Returns true if the goal itself is reachable
	/// (if not, the route leads to the closest point it can get to). Follow it with FollowPathTo.
	/// </summary>
	protected bool PlanPathTo(Vector2 goalFeet, float speed)
	{
		if (!usePathfinding || whatIsGround.value == 0)
		{
			m_pathValid = false;
			m_pathReached = false;
			m_routeUnreachable = false;
			return false;
		}

		m_pathValid = PlatformerPathfinder.FindPath(BuildPathProfile(speed * (1f - speedVariation)), FeetPos, goalFeet, m_path, out m_pathReached);
		m_routeUnreachable = !m_pathValid || !m_pathReached;
		m_pathIndex = 1; // index 0 is where it already stands
		m_nextRepathTime = Time.time + repathInterval * UnityEngine.Random.Range(0.8f, 1.25f);
		return m_pathValid && m_pathReached;
	}

	/// <summary>
	/// Chases a feet position along a planned route: walks, jumps gaps/ledges and drops down as the route says.
	/// Returns true while it is en route; false when it has arrived, there is no route, or pathfinding is off
	/// (callers then fall back to simple MoveHorizontal movement).
	/// </summary>
	protected bool FollowPathTo(Vector2 goalFeet, float speed)
	{
		if (!usePathfinding || whatIsGround.value == 0) return false;

		// Rising (just jumped) counts as airborne even though the feet are still touching the floor for a tick.
		bool grounded = IsGrounded() && m_rb.linearVelocity.y < 0.5f;

		// Re-plan on a timer (only on the ground, so the start node is meaningful), or immediately if there's no route.
		if (grounded && (Time.time >= m_nextRepathTime || !m_pathValid))
		{
			PlanPathTo(goalFeet, speed);
			if (!m_pathValid) return false;
		}
		else if (!m_pathValid)
		{
			if (Time.time < m_nextRepathTime) return false; // failed recently; don't spam searches
			PlanPathTo(goalFeet, speed);
			if (!m_pathValid) return false;
		}

		speed *= m_speedMul;

		Vector2 feet = FeetPos;

		// Advance past waypoints we've reached.
		while (m_pathIndex < m_path.Count)
		{
			PathStep reached = m_path[m_pathIndex];
			bool near = Mathf.Abs(feet.x - reached.feet.x) < 0.12f && Mathf.Abs(feet.y - reached.feet.y) < 0.45f;
			if (near && grounded) m_pathIndex++;
			else break;
		}

		if (m_pathIndex >= m_path.Count)
		{
			// The route ended. If it never reached the player, hold still on the closest reachable spot
			// instead of falling back to walking straight at the ledge.
			if (!m_pathReached)
			{
				StopHorizontal();
				m_nextRepathTime = Time.time + 0.15f; // look again soon: a route may open any moment
				return true;
			}

			return false; // arrived
		}

		m_pathActiveUntil = Time.time + 0.25f;

		PathStep step = m_path[m_pathIndex];
		float dx = step.feet.x - feet.x;
		float dirX = dx >= 0f ? 1f : -1f;
		float vy = m_rb.linearVelocity.y;

		if (grounded)
		{
			// Only a planned drop may leave a ledge. A Walk step that has run out of floor holds still
			// until the next plan says otherwise, so the enemy never drifts over the lip.
			bool plannedDrop = m_pathIndex + 1 < m_path.Count && m_path[m_pathIndex + 1].move == PathMove.Fall;
			if (step.move == PathMove.Walk && !plannedDrop && !GroundAhead(dirX))
			{
				StopHorizontal();
				m_nextRepathTime = Time.time + 0.1f;
				return true;
			}

			if (step.move == PathMove.Jump)
			{
				// Launch toward the landing spot; the in-air branch below steers it down onto the platform.
				if (!TryJump(dirX * speed)) StopHorizontal();
			}
			else
			{
				m_rb.linearVelocity = new Vector2(dirX * speed, vy);
			}

			// Stuck detection (blocked by something the graph didn't know about): force a re-plan and a hop.
			if (Mathf.Abs(feet.x - m_stuckRefX) > 0.05f)
			{
				m_stuckRefX = feet.x;
				m_stuckTimer = 0f;
			}
			else
			{
				m_stuckTimer += Time.fixedDeltaTime;
				if (m_stuckTimer > 0.6f)
				{
					m_stuckTimer = 0f;
					m_nextRepathTime = 0f;
					if (!m_routeUnreachable) TryJump(dirX * speed); // no hop spam where the player can't be reached
				}
			}
		}
		else
		{
			// In the air: steer toward the waypoint, easing off when close so it doesn't overshoot the platform.
			float vx = Mathf.Clamp(dx * 6f, -speed, speed);
			if (vx != 0f && IsTouchingWall(Mathf.Sign(vx))) vx = 0f; // don't glue itself to the wall
			m_rb.linearVelocity = new Vector2(vx, vy);
		}

		return true;
	}

	/// <summary>True if the last planned route actually reaches its goal.</summary>
	protected bool PathReachesGoal => m_pathValid && m_pathReached;

	/// <summary>True when pathfinding is on and the last planned route could not get to the player.</summary>
	protected bool PlayerUnreachable => usePathfinding && whatIsGround.value != 0 && m_routeUnreachable;

	// ------------------------------------------------------------------ attacks

	/// <summary>Starts an attack coroutine (ignored if one is already running).</summary>
	protected void StartAttack(IEnumerator attack)
	{
		if (m_attackRoutine != null) return;
		m_attackRoutine = StartCoroutine(RunAttack(attack));
	}

	private IEnumerator RunAttack(IEnumerator attack)
	{
		yield return attack;
		m_attackRoutine = null;
	}

	/// <summary>Use inside an attack routine: yield return Windup(0.6f); — shows the shrinking ring then waits.</summary>
	protected IEnumerator Windup(float duration)
	{
		AttackWindupStarted?.Invoke();
		m_telegraph.Play(duration, telegraphStartRadius, telegraphEndRadius);
		yield return new WaitForSeconds(duration);
	}

	protected void SetAttackCooldown(float seconds)
	{
		m_nextAttackTime = Time.time + seconds * UnityEngine.Random.Range(1f - cooldownVariation, 1f + cooldownVariation);
	}

	/// <summary>Call at the moment the attack actually lands / the projectile is released.</summary>
	protected void RaiseAttackStruck()
	{
		AttackStruck?.Invoke();
	}

	protected void CancelAttack()
	{
		if (m_attackRoutine != null)
		{
			StopCoroutine(m_attackRoutine);
			m_attackRoutine = null;
		}

		if (m_telegraph != null) m_telegraph.Cancel();
	}

	// ------------------------------------------------------------------ damage

	public void TakeDamage(DamageInfo info)
	{
		if (IsDead) return;

		int damage = ModifyDamage(info);
		if (damage <= 0)
		{
			OnHitBlocked(info);
			return;
		}

		bool staggers = HitStaggers(info);

		m_currentHealth -= damage;
		m_rb.linearVelocity = ModifyKnockback(info);

		if (showDamageNumbers)
			DamageNumber.Spawn(new Vector3(GetBounds().center.x, GetBounds().max.y + 0.2f, 0f), damage, damageNumberColor, damageNumberSize);
		Hit?.Invoke();

		if (staggers)
		{
			if (hitInterruptsAttack && IsAttacking)
			{
				CancelAttack();
				SetAttackCooldown(0.5f);
			}

			if (m_stunRoutine != null) StopCoroutine(m_stunRoutine);
			m_stunRoutine = StartCoroutine(StunRoutine());
		}

		if (m_flashRoutine != null) StopCoroutine(m_flashRoutine);
		m_flashRoutine = StartCoroutine(FlashRoutine());

		if (m_currentHealth <= 0)
			Die();
	}

	private IEnumerator StunRoutine()
	{
		m_isStunned = true;
		yield return new WaitForSeconds(knockbackLockDuration);
		m_isStunned = false;
		m_stunRoutine = null;
	}

	private IEnumerator FlashRoutine()
	{
		SetFlash(true);
		yield return new WaitForSeconds(flashDuration);
		SetFlash(false);
		m_flashRoutine = null;
	}

	private void SetFlash(bool on)
	{
		Material mat = flashMaterial != null ? flashMaterial : GetDefaultFlashMaterial();

		for (int i = 0; i < m_sprites.Length; i++)
		{
			if (m_sprites[i] == null) continue;

			if (on)
			{
				if (mat != null) m_sprites[i].sharedMaterial = mat;
				m_sprites[i].color = flashColor;
			}
			else
			{
				m_sprites[i].sharedMaterial = m_originalMaterials[i];
				m_sprites[i].color = m_originalColors[i];
			}
		}
	}

	private static Material GetDefaultFlashMaterial()
	{
		if (s_defaultFlashMaterial != null) return s_defaultFlashMaterial;

		// Renders the sprite's alpha as a solid colour = white silhouette.
		var shader = Shader.Find("GUI/Text Shader");
		if (shader == null)
		{
			Debug.LogWarning("EnemyBase: couldn't find 'GUI/Text Shader' for the white flash. Assign a Flash Material on the enemy.");
			return null;
		}

		s_defaultFlashMaterial = new Material(shader);
		return s_defaultFlashMaterial;
	}

	/// <summary>Instantly kills this enemy (pits, scripted events).</summary>
	public void Kill()
	{
		if (IsDead) return;
		m_currentHealth = 0;
		Die();
	}

	private void Die()
	{
		IsDead = true;
		CancelAttack();
		OnDeath();
		Died?.Invoke();

		// Corpse stops blocking / being hit but stays on screen for the Death animation.
		m_rb.linearVelocity = Vector2.zero;
		m_rb.simulated = false;

		// Wave counters clear immediately, even while the corpse is still animating.
		RaiseRemoved();
		Destroy(gameObject, deathDelay);
	}

	private void RaiseRemoved()
	{
		if (m_removedRaised) return;
		m_removedRaised = true;
		Removed?.Invoke(this);
	}

	/// <summary>Hook for death effects / drops later.</summary>
	protected virtual void OnDeath() { }

	protected virtual void OnDestroy()
	{
		RaiseRemoved();
	}

	/// <summary>Toggled by Tools/Enemy Navigation/Show Planned Paths: draws every enemy's route without selecting it.</summary>
	public static bool ShowPathGizmos;

	protected virtual void OnDrawGizmosSelected()
	{
		DrawPathGizmos();
	}

	private void OnDrawGizmos()
	{
		if (ShowPathGizmos) DrawPathGizmos();
	}

	private void DrawPathGizmos()
	{
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(transform.position, detectRange);

		float s = m_facingRight ? 1f : -1f;
		Gizmos.color = Color.cyan;
		Gizmos.DrawWireSphere(LedgeProbe(s), ledgeCheckRadius);
		Gizmos.DrawWireSphere(LedgeProbe(-s), ledgeCheckRadius);

		Gizmos.color = telegraphColor;
		Gizmos.DrawWireSphere((Vector2)transform.position + telegraphOffset, telegraphStartRadius);

		// Current route: white = walk, green = jump, orange = drop.
		for (int i = Mathf.Max(1, m_pathIndex); i < m_path.Count; i++)
		{
			PathStep from = m_path[i - 1];
			PathStep to = m_path[i];
			Gizmos.color = to.move == PathMove.Jump ? Color.green : (to.move == PathMove.Fall ? new Color(1f, 0.5f, 0f) : Color.white);
			Gizmos.DrawLine(from.feet, to.feet);
			Gizmos.DrawWireSphere(to.feet, 0.1f);
		}

		// End of the route: cyan when it reaches the player, red when the player is unreachable from here.
		if (m_pathValid && m_path.Count > 0)
		{
			Gizmos.color = m_pathReached ? Color.cyan : Color.red;
			Gizmos.DrawWireSphere(m_path[m_path.Count - 1].feet, 0.25f);
		}
	}
}
