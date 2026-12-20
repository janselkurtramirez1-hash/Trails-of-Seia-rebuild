using UnityEngine;

public class ArenaSkillUnlocker : MonoBehaviour
{
	private void Start()
	{
		if (SkillTreeManager.DebugUnlockAll) return;

		foreach (SkillId id in System.Enum.GetValues(typeof(SkillId)))
		{
			SkillTreeManager.Acquire(id);
			if (SkillTreeManager.IsActive(id)) continue;

			SkillTreeManager.AddPoints(SkillTreeManager.SkillCost);
			SkillTreeManager.TrySpend(id);
		}
	}
}
