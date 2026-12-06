using UnityEngine;

public class HealSkill : MonoBehaviour, ISkillCooldown
{
	[Header("References")]
	[Tooltip("Leave empty to find the PlayerHealth on this object or its parents.")]
	[SerializeField] private PlayerHealth health;
	[Tooltip("Optional — spawned at the player when the spell resolves. Leave empty to skip the visual.")]
	[SerializeField] private GameObject healEffect;

	private const int healAmount = 35; //Heal amount
	private const float cooldownDuration = 6f; //Cooldown between casts

	public bool IsReady => Time.time >= m_readyTime;
	public float CooldownRemaining => Mathf.Max(0f, m_readyTime - Time.time);
	public float CooldownDuration => cooldownDuration;

	private float m_readyTime;

	private void Awake()
	{
		if (health == null) health = GetComponent<PlayerHealth>();
		if (health == null) health = GetComponentInParent<PlayerHealth>();
	}

	private void Start()
	{
		if (healEffect != null && PoolManager.instance != null)
			PoolManager.instance.CreatePool(healEffect, 2);
	}

	/// <summary>
	/// Restores health instantly. Does nothing (and spends no cooldown) while the cast is on cooldown,
	/// while the player is dead, or at full health. Returns true when health was actually restored.
	/// </summary>
	public bool Activate()
	{
		if (!IsReady) return false;
		if (health == null) return false;
		if (health.IsDead || health.CurrentHealth >= health.MaxHealth) return false;

		health.Heal(healAmount);
		m_readyTime = Time.time + cooldownDuration;

		SpawnEffect();
		return true;
	}

	private void SpawnEffect()
	{
		if (healEffect == null || PoolManager.instance == null) return;

		Vector3 point = health != null ? health.transform.position : transform.position;
		PoolManager.instance.ReuseObject(healEffect, point, Quaternion.identity);
	}
}
