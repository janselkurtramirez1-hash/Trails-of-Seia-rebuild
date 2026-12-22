using UnityEngine;

public class PlayerController : MonoBehaviour
{
	private const float speed = 7f; //Speed
	private const float highJumpMultiplier = 1.08f; //Jump force multiplier from the higher-jump upgrade (apex height grows with its square, so about +17%)
	private const float extraJumpMultiplier = 1.2f; //Double jump force relative to a normal jump
	private const float jumpForce = 11.5f; //Jump force (raised together with riseMultiplier, so the apex height is unchanged and only the hang is gone)
	private const float riseMultiplier = 2.2f; //Extra gravity while rising
	private const float fallMultiplier = 2.5f; //Fall multiplier
	private const float lowJumpCut = 0.45f; //Vertical velocity kept when the jump button is released early
	[Header("Jumping")]
	[SerializeField] private Transform groundCheck;
	private const float groundCheckRadius = 0.2f; //Ground check radius
	[SerializeField] private LayerMask whatIsGround;
	private const int extraJumpCount = 1; //Extra jump count
	[SerializeField] private GameObject jumpEffect;
	private const float dashSpeed = 30f; //Dash speed
	private const float startDashTime = 0.1f; //Start dash time
	private const float dashCooldown = 0.2f; //Dash cooldown
	[Header("Dashing")]
	[SerializeField] private GameObject dashEffect;
	[Tooltip("The player can't be hurt while dashing (I-frames).")]
	[SerializeField] private bool dashGivesIFrames = true;
	private const float dashIFrameLinger = 0.05f; //Dash i-frame linger
	[Header("Aiming & Skills (pentab)")]
	public PenAimController aim;
	public BasicAttackSkill basicAttack;
	public SwordSkill sword;
	public BeamSkill beam;
	public ShieldSkill shield;
	public SpellCastController spellCast;

	[HideInInspector] public bool isGrounded;
	[HideInInspector] public float moveInput;
	[HideInInspector] public bool canMove = true;
	[HideInInspector] public bool isDashing = false;
	[HideInInspector] public bool isCasting = false;
	[Tooltip("Set true by PlayerHealth for a brief moment after taking a hit, so this script's own movement code doesn't instantly overwrite the knockback velocity that was just applied.")]
	[HideInInspector] public bool isKnockedBack = false;
	[Tooltip("Set true by PlayerHealth while a hit with a stun duration is in effect. Unlike isKnockedBack it also blocks jumping, dashing and starting a spell cast.")]
	[HideInInspector] public bool isStunned = false;
	[HideInInspector] public bool actuallyWallGrabbing = false;

	[HideInInspector] public bool isCurrentlyPlayable = false;

	[Header("Wall grab & jump")]
	[Tooltip("Right offset of the wall detection sphere")]
	public Vector2 grabRightOffset = new Vector2(0.16f, 0f);
	public Vector2 grabLeftOffset = new Vector2(-0.16f, 0f);
	public const float grabCheckRadius = 0.24f; //Grab check radius
	public const float slideSpeed = 2.5f; //Slide speed
	[Tooltip("Wall jump: x = launch speed away from the wall, y = launch height.")]
	public Vector2 wallJumpForce = new Vector2(8f, 12f); //Wall jump force
	[Tooltip("Wall climb: used when jump is pressed while steering into the wall.")]
	public Vector2 wallClimbForce = new Vector2(4f, 12f); //Wall climb force
	[Tooltip("Seconds after a wall jump during which steering is ignored, so the launch arc reads clearly.")]
	public float wallJumpControlLock = 0.14f;
	[Tooltip("Seconds over which steering eases back in once the lock ends. 0 = snap straight back to full control.")]
	public float wallJumpControlBlend = 0.2f;
	[Tooltip("How hard steering pulls the horizontal velocity during the ease-in, in units per second squared.")]
	public float wallJumpAirAcceleration = 45f;

	private Rigidbody2D m_rb;
	private ParticleSystem m_dustParticle;
	private bool m_facingRight = true;
	private readonly float m_groundedRememberTime = 0.25f; //Grounded remember time
	private float m_groundedRemember = 0f;
	private int m_extraJumps;
	private float m_dashTime;
	private bool m_hasDashedInAir = false;
	private bool m_onWall = false;
	private bool m_onRightWall = false;
	private bool m_onLeftWall = false;
	private bool m_wallGrabbing = false;
	private readonly float m_wallStickTime = 0.25f; //Wall stick time
	private float m_wallStick = 0f;
	private bool m_wallJumping = false;
	private float m_wallJumpTimer = 0f;
	private bool m_jumpCutArmed = false;
	private float m_dashCooldown;
	private float m_iFrameUntil;
	private float m_slowMultiplier = 1f;
	private float m_slowUntil;

	/// <summary>
	/// Slows walking speed to the given multiplier (0.5 = half speed) for the given time. Hazards such as the goo puddle
	/// call this every physics step while the player overlaps them; the strongest slow wins and the timer is refreshed.
	/// </summary>
	public void ApplySlow(float multiplier, float duration)
	{
		multiplier = Mathf.Clamp(multiplier, 0.05f, 1f);
		if (Time.time >= m_slowUntil || multiplier <= m_slowMultiplier)
			m_slowMultiplier = multiplier;
		m_slowUntil = Mathf.Max(m_slowUntil, Time.time + duration);
	}

	private float JumpForce => SkillTreeManager.Level(SkillId.Jump) >= 1 ? jumpForce * highJumpMultiplier : jumpForce;

	private float CurrentSpeed => Time.time < m_slowUntil ? speed * m_slowMultiplier : speed;

	/// <summary>True while the dash I-frames are active. PlayerHealth ignores all damage during this.</summary>
	public bool HasDashIFrames => dashGivesIFrames && (isDashing || Time.time < m_iFrameUntil);

	/// <summary>Exposed so PitRespawn can probe for solid ground using the same settings.</summary>
	public LayerMask GroundMask => whatIsGround;
	public Transform GroundCheck => groundCheck;

	private int m_onWallSide = 0;
	private int m_playerSide = 1;

	void Start()
	{

		PoolManager.instance.CreatePool(dashEffect, 2);
		// Jump puff removed.

		if (transform.CompareTag("Player"))
			isCurrentlyPlayable = true;

		m_extraJumps = extraJumpCount;
		m_dashTime = startDashTime;
		m_dashCooldown = dashCooldown;

		m_rb = GetComponent<Rigidbody2D>();
		m_dustParticle = GetComponentInChildren<ParticleSystem>();
	}

	private bool m_sfxWasGrounded; private float m_sfxLastVy; private float m_sfxStepTimer;
	private void FixedUpdate()
	{

		//Physics step length — used for every per-step timer below so behaviour does not drift with framerate.
		float step = Time.fixedDeltaTime;
		Vector2 position = transform.position;

		//Wall flags are probed once each, then combined, so a step costs 3 overlap queries instead of up to 5.
		isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, whatIsGround);
		 m_sfxWasGrounded = isGrounded; m_sfxLastVy = m_rb.linearVelocity.y; if (isGrounded && Mathf.Abs(m_rb.linearVelocity.x) > 0.5f) { m_sfxStepTimer -= step; if (m_sfxStepTimer <= 0f) { m_sfxStepTimer = 0.34f;  } } else { m_sfxStepTimer = 0f; }
		m_onRightWall = Physics2D.OverlapCircle(position + grabRightOffset, grabCheckRadius, whatIsGround);
		m_onLeftWall = Physics2D.OverlapCircle(position + grabLeftOffset, grabCheckRadius, whatIsGround);
		m_onWall = m_onRightWall || m_onLeftWall;

		CalculateSides();

		if((m_wallGrabbing || isGrounded) && m_wallJumping)
		{
			m_wallJumping = false;
		}

		if (isCurrentlyPlayable)
		{

			if (!isKnockedBack)
			{
				if(m_wallJumping)
				{
					//Steering is held off for a moment so the launch arc reads, then eased back in across the blend window.
					m_wallJumpTimer -= step;
					if (m_wallJumpTimer <= 0f)
					{
						m_wallJumping = false;
					}
					else
					{
						float control = wallJumpControlBlend > 0f
							? Mathf.Clamp01(1f - m_wallJumpTimer / wallJumpControlBlend)
							: 1f;

						Vector2 jumpVelocity = m_rb.linearVelocity;
						jumpVelocity.x = Mathf.MoveTowards(jumpVelocity.x, moveInput * CurrentSpeed, wallJumpAirAcceleration * control * step);
						m_rb.linearVelocity = jumpVelocity;
					}
				}
				else
				{
					if(canMove && !actuallyWallGrabbing)
						m_rb.linearVelocity = new Vector2(moveInput * CurrentSpeed, m_rb.linearVelocity.y);
					else if(!canMove)
						m_rb.linearVelocity = new Vector2(0f, m_rb.linearVelocity.y);
				}
			}

			if (m_rb.linearVelocity.y < 0f)
			{
				m_rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1) * step;
			}
			else if (m_rb.linearVelocity.y > 0f)
			{
				//Extra gravity on the way up kills the long hang; jumpForce is sized to keep the same apex.
				m_rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (riseMultiplier - 1) * step;
			}

			if (!isKnockedBack)
			{
				if (!m_facingRight && moveInput > 0f)
					Flip();
				else if (m_facingRight && moveInput < 0f)
					Flip();
			}

			if (isDashing)
			{
				if (m_dashTime <= 0f)
				{
					isDashing = false;
					m_iFrameUntil = Time.time + dashIFrameLinger;
					m_dashCooldown = dashCooldown;
					m_dashTime = startDashTime;
					m_rb.linearVelocity = Vector2.zero;
				}
				else
				{
					m_dashTime -= step;
					if(m_facingRight)
						m_rb.linearVelocity = Vector2.right * dashSpeed;
					else
						m_rb.linearVelocity = Vector2.left * dashSpeed;
				}
			}

			if(m_onWall && !isGrounded && m_rb.linearVelocity.y <= 0f && m_playerSide == m_onWallSide)
			{
				actuallyWallGrabbing = true;
				m_wallGrabbing = true;
				m_rb.linearVelocity = new Vector2(moveInput * CurrentSpeed, -slideSpeed);
				m_wallStick = m_wallStickTime;
			} else
			{
				m_wallStick -= step;
				actuallyWallGrabbing = false;
				if (m_wallStick <= 0f)
					m_wallGrabbing = false;
			}
			if (m_wallGrabbing && isGrounded)
				m_wallGrabbing = false;

			float playerVelocityMag = m_rb.linearVelocity.sqrMagnitude;
			if(m_dustParticle.isPlaying && playerVelocityMag == 0f)
			{
				m_dustParticle.Stop();
			}
			else if(!m_dustParticle.isPlaying && playerVelocityMag > 0f)
			{
				m_dustParticle.Play();
			}

		}
	}

	private void Update()
	{

		moveInput = isStunned ? 0f : InputSystem.HorizontalRaw();

		if (isGrounded)
		{
			m_extraJumps = extraJumpCount;
		}

		m_groundedRemember -= Time.deltaTime;
		if (isGrounded)
			m_groundedRemember = m_groundedRememberTime;

		if (!isCurrentlyPlayable) return;

		HandleSkillInput();

		if (!isDashing && !m_hasDashedInAir && m_dashCooldown <= 0f && !isStunned && SkillTreeManager.IsActive(SkillId.Dash))
		{

			if (InputSystem.Dash())
			{
				isDashing = true;
				Sfx.Play("dash_skill", 0.72f, 0.06f);

				PoolManager.instance.ReuseObject(dashEffect, transform.position, Quaternion.identity);

				if(!isGrounded)
				{
					m_hasDashedInAir = true;
				}

			}
		}
		m_dashCooldown -= Time.deltaTime;

		if (m_hasDashedInAir && isGrounded)
			m_hasDashedInAir = false;

		//Releasing the jump button early trims the rise, so a tap is a short hop instead of a full floaty arc.
		if (m_jumpCutArmed && !InputSystem.JumpHeld())
		{
			m_jumpCutArmed = false;
			if (m_rb.linearVelocity.y > 0f)
				m_rb.linearVelocity = new Vector2(m_rb.linearVelocity.x, m_rb.linearVelocity.y * lowJumpCut);
		}

		//Read the jump button once per frame instead of once per branch.
		bool jumpPressed = InputSystem.Jump() && !isStunned;

		if(jumpPressed && isGrounded)
		{
			m_rb.linearVelocity = new Vector2(m_rb.linearVelocity.x, JumpForce);
			Sfx.Play("jump", 0.7f, 0.05f);
			m_jumpCutArmed = true;

			// Jump puff removed.
		}
		//A wall jump works off any wall contact — not just an active grab — and outranks the extra jump, so the
		//second and third jumps of a chain fire the moment the player reaches the next wall instead of a double jump.
		else if(jumpPressed && !isGrounded && (m_wallGrabbing || m_onWall))
		{
			m_wallGrabbing = false;
			m_wallJumping = true;
			m_wallJumpTimer = wallJumpControlLock + wallJumpControlBlend;
			m_jumpCutArmed = false; //Wall jumps keep their full arc — the chain depends on it.
			if (m_playerSide == m_onWallSide)
				Flip();

			if (moveInput != 0 && moveInput == m_onWallSide)
				m_rb.linearVelocity = new Vector2(-m_onWallSide * wallClimbForce.x, wallClimbForce.y);
			else
				m_rb.linearVelocity = new Vector2(-m_onWallSide * wallJumpForce.x, wallJumpForce.y);
			Sfx.Play("wall_kick_skill", 0.62f, 0.07f);
		}
		else if(jumpPressed && !isGrounded && m_extraJumps > 0 && SkillTreeManager.IsActive(SkillId.DoubleJump))
		{
			m_rb.linearVelocity = new Vector2(m_rb.linearVelocity.x, JumpForce * extraJumpMultiplier);
			m_extraJumps--;
			m_jumpCutArmed = true;
			Sfx.Play("double_jump_skill", 0.68f, 0.06f);

			// Jump puff removed.
		}
		else if(jumpPressed && m_groundedRemember > 0f)
		{
			m_rb.linearVelocity = new Vector2(m_rb.linearVelocity.x, JumpForce);
			Sfx.Play("jump", 0.7f, 0.05f);
			m_jumpCutArmed = true;

			// Jump puff removed.
		}

	}

	void HandleSkillInput()
	{
		if (isCasting)
		{
			return;
		}

		if (basicAttack != null && aim != null && InputSystem.BasicAttackHeld() && (sword == null || !sword.ConsumesAttackInput))
		{
			basicAttack.TryFire(aim.AimDirection, aim.AimAngleDegrees);
		}

		if (sword != null && sword.IsActive && aim != null)
		{
			sword.SetAim(aim.AimAngleDegrees);
		}

		if (beam != null && beam.IsActive && aim != null)
		{
			beam.SetAim(aim.AimDirection);
		}

		if (shield != null && shield.IsActive && aim != null)
		{
			shield.SetAim(aim.AimAngleDegrees);
		}

		if (spellCast != null && !isStunned && InputSystem.CastSpell())
		{
			if (SkillTreeManager.SpellcastingUnlocked) spellCast.BeginCast();
			else SkillTreeUI.Toast("Spellcasting is locked: find your first spell");
		}
	}

	void Flip()
	{
		m_facingRight = !m_facingRight;
		Vector3 scale = transform.localScale;
		scale.x *= -1;
		transform.localScale = scale;
	}

	void CalculateSides()
	{
		if (m_onRightWall)
			m_onWallSide = 1;
		else if (m_onLeftWall)
			m_onWallSide = -1;
		else if (!m_wallGrabbing)
			m_onWallSide = 0; //Keep the remembered side through the grab window so a late jump still launches off the wall.

		if (m_facingRight)
			m_playerSide = 1;
		else
			m_playerSide = -1;
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.red;
		Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
		Gizmos.DrawWireSphere((Vector2)transform.position + grabRightOffset, grabCheckRadius);
		Gizmos.DrawWireSphere((Vector2)transform.position + grabLeftOffset, grabCheckRadius);
	}
}
