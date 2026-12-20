using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum SkillId
{
	Heal,
	Sword,
	DoubleJump,
	Dash,
	Shield,
	Beam,
	BasicAttack,
	Jump
}

public static class SkillInfo
{
	public static string DisplayName(SkillId id)
	{
		switch (id)
		{
			case SkillId.Heal: return "Heal";
			case SkillId.Sword: return "Sword";
			case SkillId.DoubleJump: return "Double Jump";
			case SkillId.Dash: return "Dash";
			case SkillId.Shield: return "Shield";
			case SkillId.Beam: return "Beam";
			case SkillId.BasicAttack: return "Basic Attack";
			case SkillId.Jump: return "Jump";
			default: return id.ToString();
		}
	}

	public static string Description(SkillId id)
	{
		switch (id)
		{
			case SkillId.Heal: return "Restore health";
			case SkillId.Sword: return "Spin and throw a blade";
			case SkillId.DoubleJump: return "Jump once more in the air";
			case SkillId.Dash: return "Quick dash with I-frames";
			case SkillId.Shield: return "Block incoming projectiles";
			case SkillId.Beam: return "Fire a beam that stops at the first enemy";
			case SkillId.BasicAttack: return "Rapid magic bolts";
			case SkillId.Jump: return "Jump up and over";
			default: return string.Empty;
		}
	}

	public static string AcquireHint(SkillId id)
	{
		switch (id)
		{
			case SkillId.Heal: return "Found midway through Level 1";
			case SkillId.Sword: return "Found at the start of Level 2";
			case SkillId.DoubleJump: return "Found midway through Level 2";
			case SkillId.Dash: return "Found at the start of Level 3";
			case SkillId.Shield: return "Found midway through Level 3";
			case SkillId.Beam: return "Found near the end of Level 3";
			case SkillId.BasicAttack:
			case SkillId.Jump: return "Always available";
			default: return string.Empty;
		}
	}
}

public static class SkillUpgradeInfo
{
	private static readonly int[] spellUpgradeCosts = { 1, 1, 2 }; //Skill points for upgrade 1, 2 and 3 (tune here)
	private const int jumpUpgradeCost = 1; //Skill points for the higher-jump upgrade

	private static readonly string[] healNames = { "More heal", "Shorter cooldown", "Heal over time" };
	private static readonly string[] swordNames = { "Faster spin", "Bigger blade", "Twin blades" };
	private static readonly string[] shieldNames = { "Barrier health", "Longer duration", "Wider guard" };
	private static readonly string[] beamNames = { "Pierce 1 enemy", "Wider beam", "Pierce all enemies" };
	private static readonly string[] basicAttackNames = { "Fire rate I", "Fire rate II", "Fire rate III" };
	private static readonly string[] jumpNames = { "Higher jump" };

	private static string[] Names(SkillId id)
	{
		switch (id)
		{
			case SkillId.Heal: return healNames;
			case SkillId.Sword: return swordNames;
			case SkillId.Shield: return shieldNames;
			case SkillId.Beam: return beamNames;
			case SkillId.BasicAttack: return basicAttackNames;
			case SkillId.Jump: return jumpNames;
			default: return null;
		}
	}

	public static int MaxLevel(SkillId id)
	{
		string[] names = Names(id);
		return names != null ? names.Length : 0;
	}

	//Cost of buying the given upgrade level (1-based).
	public static int Cost(SkillId id, int level)
	{
		if (id == SkillId.Jump) return jumpUpgradeCost;
		return spellUpgradeCosts[Mathf.Clamp(level, 1, spellUpgradeCosts.Length) - 1];
	}

	public static string Name(SkillId id, int level)
	{
		string[] names = Names(id);
		return names != null && level >= 1 && level <= names.Length ? names[level - 1] : string.Empty;
	}
}

public class SkillTreeManager : MonoBehaviour
{
	private const int startingPoints = 1; //Starting points
	private const int pointsPerLevelComplete = 2; //Points per level complete
	private const int killsPerPoint = 10; //Kills per point
	private const int skillCost = 1; //Skill cost

#if UNITY_EDITOR
	private const string debugUnlockAllKey = "SkillTreeDebugUnlockAll";
#endif

	private static SkillTreeManager s_instance;

	private readonly HashSet<SkillId> m_acquired = new HashSet<SkillId>();
	private readonly HashSet<SkillId> m_active = new HashSet<SkillId>();
	private readonly Dictionary<SkillId, int> m_levels = new Dictionary<SkillId, int>();
	private int m_points;
	private int m_killProgress;

	public static event Action OnChanged;
	public static event Action<SkillId> OnSkillAcquired;
	public static event Action<int> OnPointsGained;

	public static bool DebugUnlockAll { get; private set; }

	public static int SkillCost => skillCost;
	public static int KillsPerPoint => killsPerPoint;
	public static int Points => Instance.m_points;
	public static int KillProgress => Instance.m_killProgress;

	/// <summary>The Skill Tree stays locked until the first skill has been found (the first one is Heal, midway through Level 1).</summary>
	public static bool TreeUnlocked => DebugUnlockAll || Instance.m_acquired.Count > 0;

	public static int AcquiredCount => Instance.m_acquired.Count;

	/// <summary>Starts a fresh run: nothing found, nothing bought, starting points only. Upgrades otherwise carry over between levels, so only the first level calls this.</summary>
	public static void ResetProgress()
	{
		var tree = Instance;
		tree.m_acquired.Clear();
		tree.m_active.Clear();
		tree.m_levels.Clear();
		tree.m_points = startingPoints;
		tree.m_killProgress = 0;
		OnChanged?.Invoke();
	}

	/// <summary>Spellcasting (Q) stays locked until the first spell skill has been found.</summary>
	public static bool SpellcastingUnlocked => DebugUnlockAll || IsAcquired(SkillId.Heal) || IsAcquired(SkillId.Sword) || IsAcquired(SkillId.Beam) || IsAcquired(SkillId.Shield);

	private static SkillTreeManager Instance
	{
		get
		{
			if (s_instance == null) Create();
			return s_instance;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Bootstrap()
	{
		if (s_instance == null) Create();
	}

	private static void Create()
	{
		var go = new GameObject("SkillTree");
		DontDestroyOnLoad(go);
		go.AddComponent<SkillTreeManager>();
		go.AddComponent<SkillTreeUI>();
	}

	private void Awake()
	{
		if (s_instance != null && s_instance != this)
		{
			Destroy(gameObject);
			return;
		}

		s_instance = this;
		m_points = startingPoints;

#if UNITY_EDITOR
		DebugUnlockAll = EditorPrefs.GetBool(debugUnlockAllKey, false);
#endif
	}

	public static bool IsAcquired(SkillId id)
	{
		return DebugUnlockAll || IsAlwaysActive(id) || Instance.m_acquired.Contains(id);
	}

	public static bool IsActive(SkillId id)
	{
		return DebugUnlockAll || IsAlwaysActive(id) || Instance.m_active.Contains(id);
	}

	public static void Acquire(SkillId id)
	{
		if (!Instance.m_acquired.Add(id)) return;
		if (IsFreeActivation(id)) Instance.m_active.Add(id);

		OnSkillAcquired?.Invoke(id);
		OnChanged?.Invoke();
	}

	public static bool TrySpend(SkillId id)
	{
		var tree = Instance;
		if (!tree.m_acquired.Contains(id) || tree.m_active.Contains(id)) return false;
		if (tree.m_points < skillCost) return false;

		tree.m_points -= skillCost;
		tree.m_active.Add(id);
		OnChanged?.Invoke();
		return true;
	}

	//Basic skills are owned from the start; only their upgrades are bought.
	private static bool IsAlwaysActive(SkillId id)
	{
		return id == SkillId.BasicAttack || id == SkillId.Jump;
	}

	//Movement skills and Heal need no skill points: they are usable as soon as they are found.
	private static bool IsFreeActivation(SkillId id)
	{
		return id == SkillId.Heal || id == SkillId.DoubleJump || id == SkillId.Dash;
	}

	/// <summary>Upgrade level bought for the skill (0 = none). The testing unlock-all switch counts as every upgrade bought.</summary>
	public static int Level(SkillId id)
	{
		if (DebugUnlockAll) return SkillUpgradeInfo.MaxLevel(id);
		return Instance.m_levels.TryGetValue(id, out int level) ? level : 0;
	}

	public static bool IsMaxLevel(SkillId id)
	{
		return Level(id) >= SkillUpgradeInfo.MaxLevel(id);
	}

	/// <summary>Skill points the next upgrade costs; 0 when there is none left to buy.</summary>
	public static int NextUpgradeCost(SkillId id)
	{
		return IsMaxLevel(id) ? 0 : SkillUpgradeInfo.Cost(id, Level(id) + 1);
	}

	public static bool TryUpgrade(SkillId id)
	{
		var tree = Instance;
		if (!IsActive(id) || IsMaxLevel(id)) return false;

		int cost = NextUpgradeCost(id);
		if (tree.m_points < cost) return false;

		tree.m_points -= cost;
		tree.m_levels[id] = Level(id) + 1;
		OnChanged?.Invoke();
		return true;
	}

	public static void RegisterKill()
	{
		var tree = Instance;
		tree.m_killProgress++;

		if (tree.m_killProgress >= killsPerPoint)
		{
			tree.m_killProgress = 0;
			AddPoints(1);
			return;
		}

		OnChanged?.Invoke();
	}

	public static void AwardLevelComplete()
	{
		AddPoints(pointsPerLevelComplete);
	}

	public static void AddPoints(int amount)
	{
		if (amount <= 0) return;

		Instance.m_points += amount;
		OnPointsGained?.Invoke(amount);
		OnChanged?.Invoke();
	}

#if UNITY_EDITOR
	[MenuItem("Tools/Skill Tree/Toggle Unlock All (Testing)")]
	private static void ToggleUnlockAll()
	{
		bool value = !EditorPrefs.GetBool(debugUnlockAllKey, false);
		EditorPrefs.SetBool(debugUnlockAllKey, value);
		DebugUnlockAll = value;
		Debug.Log("Skill Tree: unlock all (testing) is " + (value ? "ON" : "OFF"));
	}

	[MenuItem("Tools/Skill Tree/Add 5 Points (Play Mode)")]
	private static void AddFivePoints()
	{
		if (!Application.isPlaying) return;
		AddPoints(5);
	}
#endif
}
