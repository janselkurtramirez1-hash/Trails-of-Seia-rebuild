using UnityEngine;

/// <summary>
/// Put this in the first level only. It starts the run with a clean Skill Tree (nothing found, nothing bought),
/// so Heal has to be found again. Later levels don't have it, so the player keeps their skills and upgrades.
/// </summary>
[DefaultExecutionOrder(-100)]
public class LevelStartSkillReset : MonoBehaviour
{
	private void Awake()
	{
		SkillTreeManager.ResetProgress();
	}
}
