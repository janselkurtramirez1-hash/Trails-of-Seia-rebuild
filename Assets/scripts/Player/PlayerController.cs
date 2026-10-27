using UnityEngine;

public class PlayerController : MonoBehaviour
{
	private const float speed = 7f; //Speed
	private const float jumpForce = 7.8f; //Jump force
	private const float fallMultiplier = 2.5f; //Fall multiplier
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
	[HideInInspector] public bool actuallyWallGrabbing = false;

	[HideInInspector] public bool isCurrentlyPlayable = false;

	[Header("Wall grab & jump")]
	[Tooltip("Right offset of the wall detection sphere")]
	public Vector2 grabRightOffset = new Vector2(0.16f, 0f);
	public Vector2 grabLeftOffset = new Vector2(-0.16f, 0f);
	public const float grabCheckRadius = 0.24f; //Grab check radius
	public const float slideSpeed = 2.5f; //Slide speed
	public static readonly Vector2 wallJumpForce = new Vector2(8f, 12f); //Wall jump force
	public static readonly Vector2 wallClimbForce = new Vector2(4f, 12f); //Wall climb force

	private Rigidbody2D m_rb;
	private ParticleSystem m_dustParticle;
	private bool m_facingRight = true;
	private readonly float m_groundedRememberTime = 0.25f; //Grounded remember time
	private float m_groundedRemember = 0f;
	private int m_extraJumps;
	private float m_extraJumpForce;
	private float m_dashTime;
	private bool m_hasDashedInAir = false;
	private bool m_onWall = false;
	private bool m_onRightWall = false;
	private bool m_onLeftWall = false;
	private bool m_wallGrabbing = false;
	private readonly float m_wallStickTime = 0.25f; //Wall stick time
	private float m_wallStick = 0f;
	private bool m_wallJumping = false;
	private float m_dashCooldown;
	private float m_iFrameUntil;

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
		PoolManager.instance.CreatePool(jumpEffect, 2);

		if (transform.CompareTag("Player"))
			isCurrentlyPlayable = true;

		m_extraJumps = extraJumpCount;
		m_dashTime = startDashTime;
		m_dashCooldown = dashCooldown;
		m_extraJumpForce = jumpForce * 1.2f;

		m_rb = GetComponent<Rigidbody2D>();
		m_dustParticle = GetComponentInChildren<ParticleSystem>();
	}

	private void FixedUpdate()
	{

		isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, whatIsGround);
		var position = transform.position;

		m_onWall = Physics2D.OverlapCircle((Vector2)position + grabRightOffset, grabCheckRadius, whatIsGround)
		          || Physics2D.OverlapCircle((Vector2)position + grabLeftOffset, grabCheckRadius, whatIsGround);
		m_onRightWall = Physics2D.OverlapCircle((Vector2)position + grabRightOffset, grabCheckRadius, whatIsGround);
		m_onLeftWall = Physics2D.OverlapCircle((Vector2)position + grabLeftOffset, grabCheckRadius, whatIsGround);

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
					m_rb.linearVelocity = Vector2.Lerp(m_rb.linearVelocity, (new Vector2(moveInput * speed, m_rb.linearVelocity.y)), 1.5f * Time.fixedDeltaTime);
				}
				else
				{
					if(canMove && !m_wallGrabbing)
						m_rb.linearVelocity = new Vector2(moveInput * speed, m_rb.linearVelocity.y);
					else if(!canMove)
						m_rb.linearVelocity = new Vector2(0f, m_rb.linearVelocity.y);
				}
			}

			if (m_rb.linearVelocity.y < 0f)
			{
				m_rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1) * Time.fixedDeltaTime;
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
					m_dashTime -= Time.deltaTime;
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
				m_rb.linearVelocity = new Vector2(moveInput * speed, -slideSpeed);
				m_wallStick = m_wallStickTime;
			} else
			{
				m_wallStick -= Time.deltaTime;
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

		moveInput = InputSystem.HorizontalRaw();

		if (isGrounded)
		{
			m_extraJumps = extraJumpCount;
		}

		m_groundedRemember -= Time.deltaTime;
		if (isGrounded)
			m_groundedRemember = m_groundedRememberTime;

		if (!isCurrentlyPlayable) return;

		HandleSkillInput();

		if (!isDashing && !m_hasDashedInAir && m_dashCooldown <= 0f)
		{

			if (InputSystem.Dash())
			{
				isDashing = true;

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

		if(InputSystem.Jump() && m_extraJumps > 0 && !isGrounded && !m_wallGrabbing)
		{
			m_rb.linearVelocity = new Vector2(m_rb.linearVelocity.x, m_extraJumpForce); ;
			m_extraJumps--;

			PoolManager.instance.ReuseObject(jumpEffect, groundCheck.position, Quaternion.identity);
		}
		else if(InputSystem.Jump() && (isGrounded || m_groundedRemember > 0f))
		{
			m_rb.linearVelocity = new Vector2(m_rb.linearVelocity.x, jumpForce);

			PoolManager.instance.ReuseObject(jumpEffect, groundCheck.position, Quaternion.identity);
		}
		else if(InputSystem.Jump() && m_wallGrabbing && moveInput!=m_onWallSide )
		{
			m_wallGrabbing = false;
			m_wallJumping = true;
			Debug.Log("Wall jumped");
			if (m_playerSide == m_onWallSide)
				Flip();
			m_rb.linearVelocity = new Vector2(-m_onWallSide * wallJumpForce.x, wallJumpForce.y);
		}
		else if(InputSystem.Jump() && m_wallGrabbing && moveInput != 0 && (moveInput == m_onWallSide))
		{
			m_wallGrabbing = false;
			m_wallJumping = true;
			Debug.Log("Wall climbed");
			if (m_playerSide == m_onWallSide)
				Flip();
			m_rb.linearVelocity = new Vector2(-m_onWallSide * wallClimbForce.x, wallClimbForce.y);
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

		if (spellCast != null && InputSystem.CastSpell())
		{
			spellCast.BeginCast();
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
		else
			m_onWallSide = 0;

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