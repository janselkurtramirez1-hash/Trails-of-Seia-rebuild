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
	private const float knockbackLockDuration = 0.15f; //Knockback lock duration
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

	private Rigidbody2D m_rb;
	private Coroutine m_invincibilityRoutine;
	private Coroutine m_knockbackLockRoutine;

	private void Awake()
	{
		m_rb = GetComponent<Rigidbody2D>();
		CurrentHealth = maxHealth;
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

		CurrentHealth = Mathf.Max(0, CurrentHealth - info.amount);
		OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

		m_rb.linearVelocity = info.knockback;

		if (controller != null)
		{
			if (m_knockbackLockRoutine != null) StopCoroutine(m_knockbackLockRoutine);
			m_knockbackLockRoutine = StartCoroutine(KnockbackLockRoutine());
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

	private IEnumerator KnockbackLockRoutine()
	{
		controller.isKnockedBack = true;
		yield return new WaitForSeconds(knockbackLockDuration);
		controller.isKnockedBack = false;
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
}
