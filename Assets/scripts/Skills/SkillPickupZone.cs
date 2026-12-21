using UnityEngine;

public class SkillPickupZone : MonoBehaviour
{
	[SerializeField] private SkillId skill;
	[Tooltip("On: the skill is acquired as soon as the level starts. Off: it is acquired when the player walks into this zone (needs a trigger Collider2D).")]
	[SerializeField] private bool acquireAtLevelStart;
	[SerializeField] private string playerTag = "Player";

	[Header("Window shown when found (leave the text empty for none)")]
	[SerializeField] private string popupTitle;
	[TextArea(3, 8)]
	[SerializeField] private string popupBody;

	private bool m_collected;

	private void Reset()
	{
		var col = GetComponent<Collider2D>();
		if (col != null) col.isTrigger = true;
	}

	private void Start()
	{
		if (acquireAtLevelStart) Collect();
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (acquireAtLevelStart || !other.CompareTag(playerTag)) return;
		Collect();
	}

	private void Collect()
	{
		if (m_collected) return;

		m_collected = true;
		bool firstSpell = !SkillTreeManager.SpellcastingUnlocked;
		SkillTreeManager.Acquire(skill);
		if (!string.IsNullOrEmpty(popupBody)) SkillPopup.Show(popupTitle, popupBody);
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.25f);
		Gizmos.DrawCube(col.bounds.center, col.bounds.size);
		Gizmos.color = new Color(0.4f, 0.8f, 1f, 1f);
		Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
	}
}
