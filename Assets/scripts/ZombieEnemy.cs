using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class ZombieEnemy : MonoBehaviour, IDamageable
{
	[Header("Stats")]
	[SerializeField] private int maxHealth = 30;
	[SerializeField] private int contactDamage = 10;
	[Tooltip("Knockback applied to the PLAYER on contact.")]
	[SerializeField] private float contactKnockbackForce = 8f;
	[Tooltip("Seconds between contact-damage ticks while touching the player, so it doesn't melt their health every physics frame.")]
	[SerializeField] private float contactDamageCooldown = 0.5f;

	[Header("Movement")]
	[SerializeField] private float moveSpeed = 2f;
	[Tooltip("Horizontal distance within which this zombie notices and chases the player.")]
	[SerializeField] private float detectRange = 6f;
	[Tooltip("Leave empty to auto-find by the 'Player' tag at Awake.")]
	[SerializeField] private Transform player;

	[Header("Ledge detection")]
	[Tooltip("Checked one step ahead, in whichever direction the zombie is currently facing, before it advances — stops it from walking off ledges. X = how far ahead, Y = how far below (negative).")]
	[SerializeField] private Vector2 ledgeCheckOffset = new Vector2(0.5f, -0.6f);
	[SerializeField] private float ledgeCheckRadius = 0.15f;
	[SerializeField] private LayerMask whatIsGround;

	[Header("Hit feedback")]
	[SerializeField] private Color flashColor = Color.white;
	[SerializeField] private float flashDuration = 0.08f;
	[Tooltip("How long this zombie's own movement AI pauses after taking a hit, so the knockback it receives doesn't get instantly overwritten by its own chase movement.")]
	[SerializeField] private float knockbackLockDuration = 0.15f;

	private int m_currentHealth;
	private Rigidbody2D m_rb;
	private SpriteRenderer m_sprite;
	private Color m_originalColor;
	private bool m_facingRight = true;
	private bool m_isKnockedBack;
	private float m_contactCooldownTimer;
	private Coroutine m_flashRoutine;
	private Coroutine m_knockbackRoutine;

	private void Awake()
	{
		m_rb = GetComponent<Rigidbody2D>();
		m_sprite = GetComponent<SpriteRenderer>();
		m_originalColor = m_sprite.color;
		m_currentHealth = maxHealth;

		if (player == null)
		{
			var playerObj = GameObject.FindGameObjectWithTag("Player");
			if (playerObj != null) player = playerObj.transform;
		}
	}

	private void Update()
	{
		if (m_contactCooldownTimer > 0f)
			m_contactCooldownTimer -= Time.deltaTime;
	}

	private void FixedUpdate()
	{
		if (m_isKnockedBack || player == null) return;

		float toPlayerX = player.position.x - transform.position.x;

		if (Mathf.Abs(toPlayerX) > detectRange)
		{
			m_rb.linearVelocity = new Vector2(0f, m_rb.linearVelocity.y);
			return;
		}

		float dir = Mathf.Sign(toPlayerX);
		if ((dir > 0f && !m_facingRight) || (dir < 0f && m_facingRight))
			Flip();

		Vector2 aheadOffset = new Vector2(ledgeCheckOffset.x * (m_facingRight ? 1f : -1f), ledgeCheckOffset.y);
		bool groundAhead = Physics2D.OverlapCircle((Vector2)transform.position + aheadOffset, ledgeCheckRadius, whatIsGround);

		if (!groundAhead)
		{
			m_rb.linearVelocity = new Vector2(0f, m_rb.linearVelocity.y);
			return;
		}

		m_rb.linearVelocity = new Vector2(dir * moveSpeed, m_rb.linearVelocity.y);
	}

	private void Flip()
	{
		m_facingRight = !m_facingRight;
		Vector3 scale = transform.localScale;
		scale.x *= -1f;
		transform.localScale = scale;
	}

	public void TakeDamage(DamageInfo info)
	{
		if (m_currentHealth <= 0) return;

		m_currentHealth -= info.amount;

		m_rb.linearVelocity = info.knockback;

		if (m_knockbackRoutine != null) StopCoroutine(m_knockbackRoutine);
		m_knockbackRoutine = StartCoroutine(KnockbackLockRoutine());

		if (m_flashRoutine != null) StopCoroutine(m_flashRoutine);
		m_flashRoutine = StartCoroutine(FlashRoutine());

		if (m_currentHealth <= 0)
			Die();
	}

	private IEnumerator KnockbackLockRoutine()
	{
		m_isKnockedBack = true;
		yield return new WaitForSeconds(knockbackLockDuration);
		m_isKnockedBack = false;
		m_knockbackRoutine = null;
	}

	private IEnumerator FlashRoutine()
	{
		m_sprite.color = flashColor;
		yield return new WaitForSeconds(flashDuration);
		m_sprite.color = m_originalColor;
		m_flashRoutine = null;
	}

	private void Die()
	{

		Destroy(gameObject);
	}

	private void OnCollisionStay2D(Collision2D collision)
	{
		TryHitPlayer(collision.collider);
	}

	private void OnTriggerStay2D(Collider2D other)
	{
		TryHitPlayer(other);
	}

	private void TryHitPlayer(Collider2D other)
	{
		if (m_contactCooldownTimer > 0f) return;
		if (!other.CompareTag("Player")) return;

		var damageable = other.GetComponent<IDamageable>();
		if (damageable == null) return;

		m_contactCooldownTimer = contactDamageCooldown;

		Vector2 knockDir = (Vector2)other.transform.position - (Vector2)transform.position;
		if (knockDir.sqrMagnitude < 0.0001f) knockDir = Vector2.up;
		knockDir.Normalize();

		damageable.TakeDamage(new DamageInfo(contactDamage, knockDir * contactKnockbackForce, isProjectile: false));
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(transform.position, detectRange);

		Gizmos.color = Color.cyan;
		Vector2 aheadOffset = new Vector2(ledgeCheckOffset.x * (m_facingRight ? 1f : -1f), ledgeCheckOffset.y);
		Gizmos.DrawWireSphere((Vector2)transform.position + aheadOffset, ledgeCheckRadius);
	}
}
