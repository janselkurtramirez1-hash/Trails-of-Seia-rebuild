using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Health bar at the top centre of the screen for a boss. It waits for a BlazardEnemy to appear (waves spawn it at runtime),
/// then follows its Hit and Died events. Hidden while no boss is alive.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
	private const float findInterval = 0.5f; //Seconds between searches for a boss
	private const float fillSmoothing = 8f; //How fast the bar catches up with the health

	[Header("Layout (built into the prefab)")]
	[Tooltip("Everything that is shown while a boss is alive.")]
	[SerializeField] private GameObject root;
	[Tooltip("Image with Image Type = Filled (Horizontal).")]
	[SerializeField] private Image fill;
	[SerializeField] private Text bossNameText;
	[SerializeField] private string bossName = "BLAZARD";

	private EnemyBase m_boss;
	private float m_nextFindTime;
	private float m_shownFill = 1f;
	private float m_shownShield = 1f;
	private BoarBossEnemy m_boar;

	[Header("Shield bar (optional)")]
	[SerializeField] private GameObject shieldRoot;
	[SerializeField] private Image shieldFill;

	private void Start()
	{
		if (root != null) root.SetActive(false);
		m_boar = null;
		if (shieldRoot != null) shieldRoot.SetActive(false);
		if (bossNameText != null) bossNameText.text = bossName;
	}

	private void Update()
	{
		if (m_boss == null)
		{
			if (Time.unscaledTime >= m_nextFindTime)
			{
				m_nextFindTime = Time.unscaledTime + findInterval;
				EnemyBase found = FindAnyObjectByType<BlazardEnemy>();
				if (found == null) found = FindAnyObjectByType<BoarBossEnemy>();
				TryBind(found);
			}
			return;
		}

		float target = m_boss.MaxHealth > 0 ? (float)m_boss.CurrentHealth / m_boss.MaxHealth : 0f;
		m_shownFill = Mathf.Lerp(m_shownFill, target, fillSmoothing * Time.unscaledDeltaTime);
		if (fill != null) fill.fillAmount = m_shownFill;

		if (m_boar != null && shieldFill != null)
		{
			float shieldTarget = m_boar.MaxShieldHealth > 0 ? (float)m_boar.ShieldHealth / m_boar.MaxShieldHealth : 0f;
			m_shownShield = Mathf.Lerp(m_shownShield, shieldTarget, fillSmoothing * Time.unscaledDeltaTime);
			shieldFill.fillAmount = m_shownShield;
		}
	}

	private void TryBind(EnemyBase boss)
	{
		if (boss == null || boss.IsDead) return;

		m_boss = boss;
		m_boar = boss as BoarBossEnemy;
		m_shownShield = 1f;
		if (shieldRoot != null) shieldRoot.SetActive(m_boar != null);
		m_boss.Died += HandleBossDied;
		m_shownFill = 1f;
		if (bossNameText != null) bossNameText.text = boss is BoarBossEnemy ? "BOAR" : bossName;
		if (root != null) root.SetActive(true);
	}

	private void HandleBossDied()
	{
		if (m_boss != null) m_boss.Died -= HandleBossDied;
		m_boss = null;
		if (root != null) root.SetActive(false);
		m_boar = null;
		if (shieldRoot != null) shieldRoot.SetActive(false);
	}

	private void OnDestroy()
	{
		if (m_boss != null) m_boss.Died -= HandleBossDied;
	}
}
