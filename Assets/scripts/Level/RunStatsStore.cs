using UnityEngine;

/// <summary>
/// Static numbers of the current run. It has no scene object on purpose: PlayerDeath.Retry() reloads the scene, so the run's
/// numbers must survive a reload. BeginMap() only resets when the map id changes; ResetRun() resets on request.
/// </summary>
public static class RunStatsStore
{
	/// <summary>Id of the map this run belongs to.</summary>
	public static string MapId { get; private set; }

	/// <summary>Run time in seconds (unscaled).</summary>
	public static float TimeSeconds;

	/// <summary>Hits the player took.</summary>
	public static int HitsTaken;

	/// <summary>Times the player died.</summary>
	public static int Deaths;

	/// <summary>Spells the player cast (recognized gestures).</summary>
	public static int SpellsCast;

	/// <summary>All gestures the player drew (recognized or not).</summary>
	public static int GesturesAttempted;

	/// <summary>Sum of the recognizer scores (0 to 1) of every attempt.</summary>
	public static float GestureScoreSum;

	/// <summary>Average gesture score of all attempts times 100. Sloppy gestures lower it even when they were recognized.</summary>
	public static float AccuracyPercent => GesturesAttempted > 0 ? GestureScoreSum / GesturesAttempted * 100f : 0f;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetOnPlay()
	{
		MapId = null;
		ResetRun();
	}

	/// <summary>Starts tracking a map. The numbers only reset when the id differs from the current one.</summary>
	public static void BeginMap(string mapId)
	{
		if (MapId == mapId) return;

		ResetRun();
		MapId = mapId;
	}

	/// <summary>Clears all numbers (keeps the map id, so the same map starts a fresh run).</summary>
	public static void ResetRun()
	{
		TimeSeconds = 0f;
		HitsTaken = 0;
		Deaths = 0;
		SpellsCast = 0;
		GesturesAttempted = 0;
		GestureScoreSum = 0f;
	}
}
