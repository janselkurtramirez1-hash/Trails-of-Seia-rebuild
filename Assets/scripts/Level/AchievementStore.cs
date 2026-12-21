using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public enum AchievementTier
{
	Bronze,
	Silver,
	Gold
}

[Serializable]
public class AchievementDefinition
{
	public string id;
	public string title;
	public string description;
	public string category;
	public AchievementTier tier;
	public int goal; // >1 shows live progress bar (e.g. 6 / 15)
}

[Serializable]
public class AchievementState
{
	public string id;
	public bool unlocked;
	public int progress;
	public string dateIso;
}

/// <summary>
/// Offline Stage 1 achievement store saved to Application.persistentDataPath/achievements.json.
/// Focused strictly on Stage 1 exploration, platforming, speed, score, and combat — no skill achievements.
/// Includes a self-spawning slanted unlock toast matching the SkillTree / PauseMenu look.
/// </summary>
public static class AchievementStore
{
	private const string FileName = "achievements.json";
	public const int Stage1TotalAltars = 15;

	public static readonly AchievementDefinition[] Definitions =
	{
		new AchievementDefinition { id = "s1_first_clear",  title = "TWILIGHT STRIDER",   description = "Clear Stage 1.",                                    category = "STAGE CLEAR", tier = AchievementTier.Bronze, goal = 1 },
		new AchievementDefinition { id = "s1_first_rune",   title = "RUNE ARCHITECT",     description = "Awaken a floating platform altar in Stage 1.",      category = "EXPLORATION", tier = AchievementTier.Bronze, goal = 1 },
		new AchievementDefinition { id = "s1_all_runes",    title = "MASTER OF BRIDGES",  description = "Awaken all 15 platform altars in a Stage 1 run.",   category = "EXPLORATION", tier = AchievementTier.Gold,   goal = Stage1TotalAltars },
		new AchievementDefinition { id = "s1_no_deaths",    title = "STILL STANDING",     description = "Clear Stage 1 with 0 deaths.",                      category = "CHALLENGE",   tier = AchievementTier.Silver, goal = 1 },
		new AchievementDefinition { id = "s1_untouched",    title = "FLAWLESS CROSSING",  description = "Clear Stage 1 without taking a single hit.",        category = "CHALLENGE",   tier = AchievementTier.Gold,   goal = 1 },
		new AchievementDefinition { id = "s1_speedrun",     title = "SWIFT AS PETALS",    description = "Clear Stage 1 under par time (03:00).",             category = "SPEED",       tier = AchievementTier.Silver, goal = 1 },
		new AchievementDefinition { id = "s1_blitz",        title = "AGAINST THE DUSK",   description = "Clear Stage 1 in under 02:00.",                     category = "SPEED",       tier = AchievementTier.Gold,   goal = 1 },
		new AchievementDefinition { id = "s1_score_a",      title = "HIGH MARK",          description = "Earn Rank A or higher in Stage 1.",                 category = "SCORE",       tier = AchievementTier.Silver, goal = 1 },
		new AchievementDefinition { id = "s1_score_s",      title = "PERFECT TWILIGHT",   description = "Earn Rank S in Stage 1.",                           category = "SCORE",       tier = AchievementTier.Gold,   goal = 1 },
		new AchievementDefinition { id = "s1_no_pit",       title = "SURE-FOOTED",        description = "Clear Stage 1 without falling into a pit.",         category = "PLATFORMING", tier = AchievementTier.Silver, goal = 1 },
		new AchievementDefinition { id = "s1_enemy_hunter", title = "SHADOW SWEEPER",     description = "Defeat 15 enemies in a single Stage 1 run.",        category = "COMBAT",      tier = AchievementTier.Bronze, goal = 15 },
		new AchievementDefinition { id = "s1_bounce_joy",   title = "SKYWARD SPRING",     description = "Ride a bounce pad 5 times in a single run.",        category = "PLATFORMING", tier = AchievementTier.Bronze, goal = 5 },
	};

	[Serializable]
	private class SaveFile
	{
		public List<AchievementState> states = new List<AchievementState>();
	}

	private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);
	private static SaveFile s_cache;
	private static string s_currentMapId;
	private static int s_runAltars;
	private static int s_runPitFalls;
	private static int s_runKills;
	private static int s_runBounces;

	public static event Action<AchievementDefinition> OnUnlocked;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		s_cache = null;
		s_currentMapId = null;
		s_runAltars = 0;
		s_runPitFalls = 0;
		s_runKills = 0;
		s_runBounces = 0;
	}

	public static void BeginRun(string mapId)
	{
		if (s_currentMapId == mapId) return;
		s_currentMapId = mapId;
		s_runAltars = 0;
		s_runPitFalls = 0;
		s_runKills = 0;
		s_runBounces = 0;
	}

	public static void ResetCurrentRun()
	{
		s_runAltars = 0;
		s_runPitFalls = 0;
		s_runKills = 0;
		s_runBounces = 0;
	}

	public static void RecordAltarAwakened()
	{
		s_runAltars++;
		SetBestProgress("s1_first_rune", s_runAltars);
		SetBestProgress("s1_all_runes", s_runAltars);
	}

	public static void RecordPitFall()
	{
		s_runPitFalls++;
	}

	public static void RecordEnemyKill()
	{
		s_runKills++;
		SetBestProgress("s1_enemy_hunter", s_runKills);
	}

	public static void RecordBounce()
	{
		s_runBounces++;
		SetBestProgress("s1_bounce_joy", s_runBounces);
	}

	public static void RecordRunComplete(RunSummary run, ScoreBreakdown score)
	{
		Unlock("s1_first_clear");
		if (run.deaths == 0) Unlock("s1_no_deaths");
		if (run.hitsTaken == 0) Unlock("s1_untouched");
		if (run.timeSeconds <= run.parTimeSeconds) Unlock("s1_speedrun");
		if (run.timeSeconds <= 120f) Unlock("s1_blitz");
		if (score.rank == "A" || score.rank == "S") Unlock("s1_score_a");
		if (score.rank == "S") Unlock("s1_score_s");
		if (s_runPitFalls == 0) Unlock("s1_no_pit");
	}

	public static AchievementState GetState(string id)
	{
		var file = EnsureLoaded();
		for (int i = 0; i < file.states.Count; i++)
			if (file.states[i].id == id) return file.states[i];

		var created = new AchievementState { id = id };
		file.states.Add(created);
		return created;
	}

	public static int UnlockedCount
	{
		get
		{
			int c = 0;
			for (int i = 0; i < Definitions.Length; i++)
				if (GetState(Definitions[i].id).unlocked) c++;
			return c;
		}
	}

	private static void SetBestProgress(string id, int value)
	{
		var def = FindDef(id);
		if (def == null) return;
		var state = GetState(id);
		int clamped = Mathf.Clamp(value, 0, def.goal);
		bool dirty = false;
		if (clamped > state.progress)
		{
			state.progress = clamped;
			dirty = true;
		}
		if (!state.unlocked && state.progress >= def.goal)
		{
			state.unlocked = true;
			state.dateIso = DateTime.UtcNow.ToString("o");
			Save();
			OnUnlocked?.Invoke(def);
			AchievementToastUI.Show(def);
			return;
		}
		if (dirty) Save();
	}

	private static void Unlock(string id)
	{
		var def = FindDef(id);
		if (def == null) return;
		var state = GetState(id);
		if (state.unlocked) return;

		state.unlocked = true;
		state.progress = def.goal;
		state.dateIso = DateTime.UtcNow.ToString("o");
		Save();
		OnUnlocked?.Invoke(def);
		AchievementToastUI.Show(def);
	}

	public static AchievementDefinition FindDef(string id)
	{
		for (int i = 0; i < Definitions.Length; i++)
			if (Definitions[i].id == id) return Definitions[i];
		return null;
	}

	private static SaveFile EnsureLoaded()
	{
		if (s_cache != null) return s_cache;
		try
		{
			if (File.Exists(FilePath))
			{
				var loaded = JsonUtility.FromJson<SaveFile>(File.ReadAllText(FilePath));
				if (loaded != null && loaded.states != null)
				{
					s_cache = loaded;
					return s_cache;
				}
			}
		}
		catch (Exception) { }

		s_cache = new SaveFile();
		return s_cache;
	}

	private static void Save()
	{
		try
		{
			File.WriteAllText(FilePath, JsonUtility.ToJson(EnsureLoaded(), true));
		}
		catch (Exception) { }
	}
}

/// <summary>Self-spawning slanted unlock banner matching PauseMenu & SkillTreeUI.</summary>
public class AchievementToastUI : MonoBehaviour
{
	private static AchievementToastUI s_instance;

	private RectTransform m_group;
	private CanvasGroup m_canvasGroup;
	private Text m_badge;
	private Text m_title;
	private Text m_desc;
	private SlantGraphic m_gem;
	private readonly Queue<AchievementDefinition> m_queue = new Queue<AchievementDefinition>();
	private Coroutine m_runner;

	public static void Show(AchievementDefinition def)
	{
		if (def == null) return;
		if (s_instance == null) Build();
		s_instance.m_queue.Enqueue(def);
		if (s_instance.m_runner == null)
			s_instance.m_runner = s_instance.StartCoroutine(s_instance.ProcessQueue());
	}

	private IEnumerator ProcessQueue()
	{
		while (m_queue.Count > 0)
		{
			var def = m_queue.Dequeue();
			m_title.text = def.title;
			m_desc.text = def.description;
			Color tierCol = TierColor(def.tier);
			m_gem.color = tierCol;
			m_badge.text = "ACHIEVEMENT UNLOCKED  •  " + def.tier.ToString().ToUpperInvariant();
			m_badge.color = tierCol;

			float t = 0f;
			while (t < 0.32f)
			{
				t += Time.unscaledDeltaTime;
				float k = UITween.EaseOutBack(t / 0.32f, 1.5f);
				m_group.anchoredPosition = new Vector2(Mathf.LerpUnclamped(560f, -38f, k), -42f);
				m_canvasGroup.alpha = Mathf.Clamp01(t / 0.12f);
				yield return null;
			}

			m_group.anchoredPosition = new Vector2(-38f, -42f);
			m_canvasGroup.alpha = 1f;

			float hold = 0f;
			while (hold < 3.0f) { hold += Time.unscaledDeltaTime; yield return null; }

			float fade = 0f;
			while (fade < 0.45f)
			{
				fade += Time.unscaledDeltaTime;
				m_canvasGroup.alpha = 1f - Mathf.Clamp01(fade / 0.45f);
				m_group.anchoredPosition = new Vector2(Mathf.Lerp(-38f, 160f, fade / 0.45f), -42f);
				yield return null;
			}
			m_canvasGroup.alpha = 0f;
		}
		m_runner = null;
	}

	public static Color TierColor(AchievementTier tier)
	{
		switch (tier)
		{
			case AchievementTier.Gold: return new Color(1f, 0.85f, 0.35f, 1f);
			case AchievementTier.Silver: return new Color(0.75f, 0.86f, 1f, 1f);
			default: return new Color(0.90f, 0.56f, 0.34f, 1f);
		}
	}

	private static void Build()
	{
		var root = new GameObject("AchievementToastCanvas");
		DontDestroyOnLoad(root);

		var canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 750;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		var ui = root.AddComponent<AchievementToastUI>();
		Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		var box = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup));
		box.transform.SetParent(root.transform, false);
		ui.m_group = (RectTransform)box.transform;
		ui.m_group.anchorMin = ui.m_group.anchorMax = new Vector2(1f, 1f);
		ui.m_group.pivot = new Vector2(1f, 1f);
		ui.m_group.sizeDelta = new Vector2(560f, 112f);
		ui.m_group.anchoredPosition = new Vector2(560f, -42f);
		ui.m_canvasGroup = box.GetComponent<CanvasGroup>();
		ui.m_canvasGroup.alpha = 0f;
		ui.m_canvasGroup.blocksRaycasts = false;

		var frame = MakeSlant("Frame", ui.m_group, Vector2.zero, Vector2.one, new Color(1f, 0.27f, 0.85f, 1f), 26f);
		frame.rectTransform.offsetMin = new Vector2(-6f, -6f);
		frame.rectTransform.offsetMax = new Vector2(6f, 6f);
		MakeSlant("Bg", ui.m_group, Vector2.zero, Vector2.one, new Color(0.10f, 0.04f, 0.15f, 0.97f), 26f);

		ui.m_gem = MakeSlant("Gem", ui.m_group, new Vector2(0.06f, 0.28f), new Vector2(0.06f, 0.72f), Color.yellow, 0f);
		ui.m_gem.rectTransform.sizeDelta = new Vector2(46f, 0f);
		ui.m_gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

		ui.m_badge = MakeText("Badge", ui.m_group, font, new Vector2(0.17f, 0.66f), new Vector2(0.95f, 0.92f), 16, Color.yellow);
		ui.m_title = MakeText("Title", ui.m_group, font, new Vector2(0.17f, 0.36f), new Vector2(0.95f, 0.68f), 26, Color.white);
		ui.m_desc = MakeText("Desc", ui.m_group, font, new Vector2(0.17f, 0.10f), new Vector2(0.95f, 0.38f), 17, new Color(1f, 0.89f, 1f, 0.82f));
		ui.m_desc.fontStyle = FontStyle.Normal;

		s_instance = ui;
	}

	private static SlantGraphic MakeSlant(string name, Transform parent, Vector2 aMin, Vector2 aMax, Color col, float skew)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SlantGraphic));
		go.transform.SetParent(parent, false);
		var rt = (RectTransform)go.transform;
		rt.anchorMin = aMin;
		rt.anchorMax = aMax;
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;
		var sg = go.GetComponent<SlantGraphic>();
		sg.color = col;
		sg.skew = skew;
		sg.raycastTarget = false;
		return sg;
	}

	private static Text MakeText(string name, Transform parent, Font font, Vector2 aMin, Vector2 aMax, int size, Color col)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(Text));
		go.transform.SetParent(parent, false);
		var rt = (RectTransform)go.transform;
		rt.anchorMin = aMin;
		rt.anchorMax = aMax;
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;
		var t = go.GetComponent<Text>();
		t.font = font;
		t.fontStyle = FontStyle.Bold;
		t.fontSize = size;
		t.color = col;
		t.alignment = TextAnchor.MiddleLeft;
		t.raycastTarget = false;
		return t;
	}
}
