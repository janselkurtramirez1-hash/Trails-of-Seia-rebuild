using UnityEngine;

/// <summary>
/// Collects the five run stats for a map scene (place the RunStatsTracker prefab in each map): time, hits taken, deaths,
/// spells cast and drawing accuracy. The numbers are written into RunStatsStore so they survive a scene reload.
/// The timer uses unscaled time (spell casting slows the game to 0.15 and must not cost time) and pauses while the game is
/// paused, a screen wipe is running, or the results screen is open.
/// </summary>
public class RunStatsTracker : MonoBehaviour
{
	[Header("Map")]
	[Tooltip("Unique id of this map. The leaderboard is kept per id.")]
	[SerializeField] private string mapId = "map01";
	[SerializeField] private string mapDisplayName = "Map";
	[Tooltip("Time in seconds that earns no bonus. Every second under it gives bonus points.")]
	[SerializeField] private float parTimeSeconds = 180f;
	[Tooltip("Spells cast are shown on the results screen. Turn on to also give points for them.")]
	[SerializeField] private bool spellsAffectScore;

	[Header("References (auto-found if empty)")]
	[SerializeField] private PlayerHealth playerHealth;
	[SerializeField] private SpellCastController spellCast;
	[Tooltip("Optional.")]
	[SerializeField] private PauseMenu pauseMenu;

	private bool m_stopped;

	public string MapId => mapId;
	public string MapDisplayName => mapDisplayName;
	public float ParTimeSeconds => parTimeSeconds;
	public bool SpellsAffectScore => spellsAffectScore;
	public bool IsStopped => m_stopped;

	private void Awake()
	{
		RunStatsStore.BeginMap(mapId);
		AchievementStore.BeginRun(mapId);

		if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
		if (spellCast == null) spellCast = FindAnyObjectByType<SpellCastController>();
		if (pauseMenu == null) pauseMenu = FindAnyObjectByType<PauseMenu>();
	}

	private void OnEnable()
	{
		if (playerHealth != null)
		{
			playerHealth.OnHit += HandleHit;
			playerHealth.OnDied += HandleDied;
		}

		if (spellCast != null)
		{
			spellCast.OnGestureComplete += HandleGestureComplete;
			spellCast.OnGestureScored += HandleGestureScored;
		}
	}

	private void OnDisable()
	{
		if (playerHealth != null)
		{
			playerHealth.OnHit -= HandleHit;
			playerHealth.OnDied -= HandleDied;
		}

		if (spellCast != null)
		{
			spellCast.OnGestureComplete -= HandleGestureComplete;
			spellCast.OnGestureScored -= HandleGestureScored;
		}
	}

	private void Update()
	{
		if (m_stopped) return;
		if (StageIntroCinematic.IsPlaying) return;
		if (pauseMenu != null && pauseMenu.IsPaused) return;
		if (ScreenWipe.Current != null && ScreenWipe.Current.IsBusy) return;

		RunStatsStore.TimeSeconds += Time.unscaledDeltaTime;
	}

	/// <summary>Stops the timer (the run is over).</summary>
	public void StopTimer()
	{
		m_stopped = true;
	}

	/// <summary>Builds the final numbers of this run.</summary>
	public RunSummary BuildSummary()
	{
		return new RunSummary
		{
			mapId = mapId,
			mapDisplayName = mapDisplayName,
			timeSeconds = RunStatsStore.TimeSeconds,
			hitsTaken = RunStatsStore.HitsTaken,
			deaths = RunStatsStore.Deaths,
			spellsCast = RunStatsStore.SpellsCast,
			accuracyPercent = RunStatsStore.AccuracyPercent,
			parTimeSeconds = parTimeSeconds,
			spellsAffectScore = spellsAffectScore
		};
	}

	private void HandleHit(int damage)
	{
		RunStatsStore.HitsTaken++;
	}

	private void HandleDied()
	{
		RunStatsStore.Deaths++;
	}

	private void HandleGestureComplete(string gestureName, System.Collections.Generic.List<Vector2> path)
	{
		if (gestureName != null) RunStatsStore.SpellsCast++;
	}

	private void HandleGestureScored(string gestureName, float score)
	{
		RunStatsStore.GesturesAttempted++;
		RunStatsStore.GestureScoreSum += Mathf.Clamp01(score);
	}
}

/// <summary>The final numbers of a run, passed to the score calculator and the results screen.</summary>
public struct RunSummary
{
	public string mapId;
	public string mapDisplayName;
	public float timeSeconds;
	public int hitsTaken;
	public int deaths;
	public int spellsCast;
	public float accuracyPercent;
	public float parTimeSeconds;
	public bool spellsAffectScore;
}
