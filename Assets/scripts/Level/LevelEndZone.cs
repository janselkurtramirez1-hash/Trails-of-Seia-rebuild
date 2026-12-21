using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The ending area of a map: a glowing pad with a column of light and a trigger. When the player steps in, the run stops, the
/// player is locked, time is frozen and the results screen opens. The run is submitted to the offline leaderboard exactly once.
/// It can stay locked until a CameraDivisionZone is cleared.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class LevelEndZone : MonoBehaviour
{
	[Header("Ending")]
	[Tooltip("On: the title becomes GAME COMPLETE and the Next Map button is hidden. Default is on for the Tower only.")]
	[SerializeField] private bool isFinalArea;
	[SerializeField] private string nextSceneName;
	[SerializeField] private string mainMenuSceneName;
	[Tooltip("Scene shown after the map is cleared, through the black zigzag swipe. It must be in Build Settings. Leave empty to use the in-level results screen.")]
	[SerializeField] private string resultsSceneName = "Results";

	private bool UsesResultsScene => !string.IsNullOrEmpty(resultsSceneName) && Application.CanStreamedLevelBeLoaded(resultsSceneName);

	[Header("References")]
	[Tooltip("The ResultsScreen prefab instance in this scene.")]
	[SerializeField] private ResultsScreen resultsScreen;
	[Tooltip("The RunStatsTracker in this scene. Auto-found when empty.")]
	[SerializeField] private RunStatsTracker tracker;

	[Header("Lock")]
	[Tooltip("Optional. The zone does nothing until this division is cleared.")]
	[SerializeField] private CameraDivisionZone requiredClearedZone;
	[SerializeField] private string playerTag = "Player";

	private bool m_unlocked;
	private bool m_triggered;

	/// <summary>True while the required division has not been cleared (and Unlock was not called).</summary>
	public bool IsLocked => requiredClearedZone != null && !requiredClearedZone.IsCleared && !m_unlocked;

	/// <summary>Opens the zone. Wire this to a CameraDivisionZone's onCleared event.</summary>
	public void Unlock()
	{
		m_unlocked = true;
	}

	/// <summary>Scene names this zone needs in Build Settings.</summary>
	public void CollectSceneNames(List<string> names)
	{
		if (!isFinalArea && !string.IsNullOrEmpty(nextSceneName)) names.Add(nextSceneName);
		if (!string.IsNullOrEmpty(mainMenuSceneName)) names.Add(mainMenuSceneName);
	}

	private void Reset()
	{
		GetComponent<Collider2D>().isTrigger = true;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		TryFinish(other);
	}

	private void OnTriggerStay2D(Collider2D other)
	{
		// Covers "the zone was locked when he entered".
		TryFinish(other);
	}

	private void TryFinish(Collider2D other)
	{
		if (m_triggered || !other.CompareTag(playerTag) || IsLocked) return;

		var controller = other.GetComponentInParent<PlayerController>();
		if (controller == null) return;

		if (tracker == null) tracker = FindAnyObjectByType<RunStatsTracker>();
		if (tracker == null || (resultsScreen == null && !UsesResultsScene))
		{
			Debug.LogWarning("LevelEndZone: needs a RunStatsTracker and a ResultsScreen in the scene.", this);
			return;
		}

		m_triggered = true;
		FinishRun(controller);
	}

	private void FinishRun(PlayerController controller)
	{
		tracker.StopTimer();
		SkillTreeManager.AwardLevelComplete();

		// Lock the player and cancel any cast before time stops.
		controller.canMove = false;
		controller.isCurrentlyPlayable = false;
		if (controller.spellCast != null) controller.spellCast.CancelActiveCast();

		var body = controller.GetComponent<Rigidbody2D>();
		if (body != null) body.linearVelocity = Vector2.zero;

		RunSummary run = tracker.BuildSummary();
		ScoreBreakdown score = ScoreCalculator.Calculate(run);

		string date = DateTime.UtcNow.ToString("o");
		var entry = new LeaderboardEntry
		{
			mapId = run.mapId,
			score = score.totalScore,
			rank = score.rank,
			timeSeconds = run.timeSeconds,
			hitsTaken = run.hitsTaken,
			deaths = run.deaths,
			spellsCast = run.spellsCast,
			accuracyPercent = run.accuracyPercent,
			dateIso = date
		};

		LeaderboardSubmitResult submitted = LeaderboardStore.Submit(entry);
		AchievementStore.RecordRunComplete(run, score);

		Time.timeScale = 0f;
		var data = new ResultsData
		{
			run = run,
			score = score,
			isNewRecord = submitted.isNewBest,
			dateIso = date,
			isFinalArea = isFinalArea,
			nextSceneName = nextSceneName,
			mainMenuSceneName = mainMenuSceneName,
			mapSceneName = SceneManager.GetActiveScene().name
		};

		if (UsesResultsScene)
		{
			// Same black zigzag swipe as entering a level, then the offline results scene.
			ResultsHandoff.Data = data;
			ZigzagSwipe.LoadScene(resultsSceneName, () =>
			{
				if (resultsScreen != null) resultsScreen.Show(data);
			});
			return;
		}

		resultsScreen.Show(data);
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Color zoneColor = requiredClearedZone != null && !m_unlocked ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.85f, 0.3f);
		Gizmos.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b, 0.25f);
		Gizmos.DrawCube(col.bounds.center, col.bounds.size);
		Gizmos.color = zoneColor;
		Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
	}
}
