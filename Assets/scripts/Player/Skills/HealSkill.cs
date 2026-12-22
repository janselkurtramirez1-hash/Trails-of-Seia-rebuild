using System.Collections;
using UnityEngine;

public class HealSkill : MonoBehaviour, ISkillCooldown
{
	[Header("References")]
	[Tooltip("Leave empty to find the PlayerHealth on this object or its parents.")]
	[SerializeField] private PlayerHealth health;
	[Tooltip("Optional — spawned at the player when the spell resolves. Leave empty to skip the visual.")]
	[SerializeField] private GameObject healEffect;

	private const int baseHealAmount = 20; //Heal amount
	private const int upgradedHealAmount = 30; //Heal amount from upgrade 1
	private const float baseCooldown = 15f; //Cooldown between casts
	private const float shortCooldown = 10f; //Cooldown between casts from upgrade 2
	private const int regenTicks = 5; //Regen ticks after a cast (upgrade 3)
	private const float regenTickInterval = 1f; //Seconds between regen ticks
	private const int regenPerTick = 2; //Health restored per regen tick

	private int HealAmount => SkillTreeManager.Level(SkillId.Heal) >= 1 ? upgradedHealAmount : baseHealAmount;
	private float CooldownLength => SkillTreeManager.Level(SkillId.Heal) >= 2 ? shortCooldown : baseCooldown;

	public bool IsReady => Time.time >= m_readyTime;
	public float CooldownRemaining => Mathf.Max(0f, m_readyTime - Time.time);
	public float CooldownDuration => CooldownLength;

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

		health.Heal(HealAmount);
		m_readyTime = Time.time + CooldownLength;

		SpawnEffect();
		Sfx.Play("heal_skill", 0.8f, 0.04f);
		if (SkillTreeManager.Level(SkillId.Heal) >= 3) StartRegen();
		return true;
	}

	private Coroutine m_regenRoutine;

	//Upgrade 3: a few more points of health trickle in after the cast. A new cast restarts it.
	private void StartRegen()
	{
		if (m_regenRoutine != null) StopCoroutine(m_regenRoutine);
		m_regenRoutine = StartCoroutine(RegenRoutine());
	}

	private IEnumerator RegenRoutine()
	{
		var wait = new WaitForSeconds(regenTickInterval);
		for (int i = 0; i < regenTicks; i++)
		{
			yield return wait;
			if (health == null || health.IsDead) break;
			health.Heal(regenPerTick);
			Sfx.Play("heal_regen_tick", 0.36f, 0.06f);
		}
		m_regenRoutine = null;
	}

	private void SpawnEffect()
	{
		if (healEffect == null || PoolManager.instance == null) return;

		Vector3 point = health != null ? health.transform.position : transform.position;
		PoolManager.instance.ReuseObject(healEffect, point, Quaternion.identity);
	}
}
