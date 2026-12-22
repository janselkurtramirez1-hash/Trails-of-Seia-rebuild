using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerHealth : MonoBehaviour, IDamageable
{
	[Header("References")]
	[SerializeField] private PlayerController controller;
	[Tooltip("Optional — if assigned, incoming hits flagged as isProjectile are first checked against this shield's facing arc and fully ignored (no damage, no knockback, no invincibility spent) if blocked.")]
	[SerializeField] private ShieldSkill shield;
	[Tooltip("The player's visual sprite — flickered on/off during invincibility. Leave empty to skip the flicker visual.")]
	[SerializeField] private SpriteRenderer sprite;

	private const int maxHealth = 100; //Max health

	private const float invincibilityDuration = 0.67f; //Invincibility duration
	private const float knockbackLockDuration = 0.2f; //Knockback lock duration
	private const float minKnockbackSpeed = 7f; //Min knockback speed
	private const float minKnockbackLift = 4f; //Min knockback lift
	private const float invincibilityFlickerInterval = 0.08f; //Invincibility flicker interval
	[Header("Hit response")]
	[Tooltip("Sprite alpha while the dash I-frames are active (1 = no visual change).")]
	[Range(0.1f, 1f)]
	[SerializeField] private float dashGhostAlpha = 0.5f;

	public int MaxHealth => maxHealth;
	public int CurrentHealth { get; private set; }
	public bool IsInvincible { get; private set; }
	public bool IsDead => CurrentHealth <= 0;

	public System.Action<int, int> OnHealthChanged;
	public System.Action OnDied;
	/// <summary>Raised after a hit is accepted (not for shield blocks, i-frames or dash i-frames). Passes the damage dealt.</summary>
	public System.Action<int> OnHit;

	private Rigidbody2D m_rb;
	private Coroutine m_invincibilityRoutine;
	private Coroutine m_knockbackLockRoutine;
	private float m_lockDuration = knockbackLockDuration;

private void Awake()
	{
		m_rb = GetComponent<Rigidbody2D>();
		CurrentHealth = maxHealth;
		if (GetComponent<HurtEffect>() == null) gameObject.AddComponent<HurtEffect>();
	}

	private void Update()
	{
		if (sprite == null || controller == null) return;

		float target = controller.HasDashIFrames ? dashGhostAlpha : 1f;
		Color c = sprite.color;
		if (!Mathf.Approximately(c.a, target))
		{
			c.a = target;
			sprite.color = c;
		}
	}

	public void TakeDamage(DamageInfo info)
	{
		if (IsInvincible) return;
		if (CurrentHealth <= 0) return;

		// Dash I-frames: the hit passes straight through (no damage, no knockback, shield untouched).
		if (controller != null && controller.HasDashIFrames) return;

		if (info.isProjectile && shield != null && shield.IsActive)
		{

			Vector2 incomingDirection = info.knockback.sqrMagnitude > 0.0001f
				? info.knockback.normalized
				: Vector2.right;

			if (shield.TryBlock(incomingDirection))
				return;
		}

		int amount = info.amount;
		if (shield != null) amount = shield.AbsorbDamage(amount);
		if (amount <= 0 && info.amount > 0)
		{
			//The barrier took the whole hit: no damage or knockback, only the brief invincibility so one swing cannot drain it twice.
			if (m_invincibilityRoutine != null) StopCoroutine(m_invincibilityRoutine);
			m_invincibilityRoutine = StartCoroutine(InvincibilityRoutine());
			return;
		}

		CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
		OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

		m_rb.linearVelocity = ResolveKnockback(info.knockback);
		OnHit?.Invoke(amount);
		Sfx.Play("player_skill_hurt", 0.8f, 0.05f);

		if (controller != null)
		{
			m_lockDuration = Mathf.Max(knockbackLockDuration, info.stunDuration);
			if (m_knockbackLockRoutine != null) StopCoroutine(m_knockbackLockRoutine);
			m_knockbackLockRoutine = StartCoroutine(KnockbackLockRoutine(info.stunDuration > knockbackLockDuration));
		}

		if (m_invincibilityRoutine != null) StopCoroutine(m_invincibilityRoutine);
		m_invincibilityRoutine = StartCoroutine(InvincibilityRoutine());

		if (CurrentHealth <= 0)
			OnDied?.Invoke();
	}

	/// <summary>
	/// Damage from the environment (the void, hazards). Unlike TakeDamage it ignores invincibility,
	/// dash I-frames and the shield, and applies no knockback. Still fires OnHealthChanged / OnDied.
	/// </summary>
	public void TakeEnvironmentDamage(int amount)
	{
		if (CurrentHealth <= 0 || amount <= 0) return;

		CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
		OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

		if (CurrentHealth <= 0)
			OnDied?.Invoke();
	}

	/// <summary>
	/// Restores health, clamped to maxHealth. Ignores the call while dead or already at full health.
	/// Fires OnHealthChanged so the HUD updates; grants no invincibility.
	/// </summary>
	public void Heal(int amount)
	{
		if (CurrentHealth <= 0 || amount <= 0) return;
		if (CurrentHealth >= maxHealth) return;

		CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
		OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
	}

	private IEnumerator KnockbackLockRoutine(bool fullStun)
	{
		controller.isKnockedBack = true;
		controller.isStunned = fullStun;
		yield return new WaitForSeconds(m_lockDuration);
		controller.isKnockedBack = false;
		controller.isStunned = false;
		m_knockbackLockRoutine = null;
	}

	private IEnumerator InvincibilityRoutine()
	{
		IsInvincible = true;
		float elapsed = 0f;

		while (elapsed < invincibilityDuration)
		{
			if (sprite != null) sprite.enabled = !sprite.enabled;
			yield return new WaitForSeconds(invincibilityFlickerInterval);
			elapsed += invincibilityFlickerInterval;
		}

		if (sprite != null) sprite.enabled = true;
		IsInvincible = false;
		m_invincibilityRoutine = null;
	}


private Vector2 ResolveKnockback(Vector2 requested)
	{
		if (requested.magnitude >= minKnockbackSpeed) return requested;

		float direction = Mathf.Abs(requested.x) > 0.01f ? Mathf.Sign(requested.x) : -Mathf.Sign(transform.lossyScale.x);
		return new Vector2(direction * minKnockbackSpeed, Mathf.Max(requested.y, minKnockbackLift));
	}
}
