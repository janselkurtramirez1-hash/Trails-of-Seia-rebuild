using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One square in the skill bar. Shows the skill icon while it is ready, and a dark
/// curtain on top that drains downwards while the skill is recharging
/// (Plants vs. Zombies seed packet style).
/// </summary>
public class SkillCooldownUI : MonoBehaviour
{
	[Header("Source")]
	[Tooltip("Skill component on the player. It must implement ISkillCooldown.")]
	[SerializeField] private MonoBehaviour skill;

	[Header("Visuals")]
	[Tooltip("The filled image that covers the icon while the skill is on cooldown.")]
	[SerializeField] private Image cooldownOverlay;
	[SerializeField] private Image icon;
	[SerializeField] private Image frame;

	[Header("Colours")]
	[SerializeField] private Color readyIconColor = Color.white;
	[SerializeField] private Color coolingIconColor = new Color(0.34f, 0.27f, 0.42f, 1f);
	[SerializeField] private Color readyFrameColor = new Color(1f, 0.45f, 0.9f, 1f);
	[SerializeField] private Color coolingFrameColor = new Color(0.24f, 0.11f, 0.31f, 1f);

	private ISkillCooldown m_source;
	private CanvasGroup m_group;
	private bool m_hasSkillId;
	private SkillId m_skillId;

	private void Awake()
	{
		m_source = skill as ISkillCooldown;

		//The slot stays hidden until its skill has been found.
		m_group = GetComponent<CanvasGroup>();
		if (m_group == null) m_group = gameObject.AddComponent<CanvasGroup>();
		if (skill is HealSkill) { m_skillId = SkillId.Heal; m_hasSkillId = true; }
		else if (skill is SwordSkill) { m_skillId = SkillId.Sword; m_hasSkillId = true; }
		else if (skill is BeamSkill) { m_skillId = SkillId.Beam; m_hasSkillId = true; }
		else if (skill is ShieldSkill) { m_skillId = SkillId.Shield; m_hasSkillId = true; }
	}

	private void OnEnable()
	{
		Refresh();
	}

	private void Update()
	{
		Refresh();
	}

	private void Refresh()
	{
		if (m_group != null && m_hasSkillId) m_group.alpha = SkillTreeManager.IsAcquired(m_skillId) ? 1f : 0f;
		if (m_source == null) return;

		float duration = m_source.CooldownDuration;
		float remaining = m_source.CooldownRemaining;
		float fraction = duration > 0.0001f ? Mathf.Clamp01(remaining / duration) : 0f;
		bool cooling = fraction > 0.001f;

		if (cooldownOverlay != null)
		{
			cooldownOverlay.enabled = cooling;
			cooldownOverlay.fillAmount = fraction;
		}

		if (icon != null)
			icon.color = cooling ? coolingIconColor : readyIconColor;

		if (frame != null)
			frame.color = cooling ? coolingFrameColor : readyFrameColor;
	}
}
