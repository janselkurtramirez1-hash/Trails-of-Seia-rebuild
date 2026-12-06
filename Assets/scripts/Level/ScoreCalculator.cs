using UnityEngine;

/// <summary>Points each row of the results screen contributes, plus the total and the rank letter.</summary>
public struct ScoreBreakdown
{
	public int basePoints;
	public int timePoints;
	public int hitPoints;
	public int deathPoints;
	public int accuracyPoints;
	public int spellPoints;
	public int totalScore;
	public string rank;
}

/// <summary>
/// Turns a run into a score and a rank. The formula is provisional: the GDD has no scoring numbers, so every value is a
/// labelled constant for the designer to tune.
/// </summary>
public static class ScoreCalculator
{
	private const int baseScore = 10000; //Starting score
	private const int pointsPerSecondUnderPar = 20; //Bonus per second under the par time
	private const int pointsPerHit = -150; //Penalty per hit taken
	private const int pointsPerDeath = -1000; //Penalty per death
	private const int pointsPerAccuracyPercent = 30; //Bonus per accuracy percent (max +3000)
	private const int pointsPerSpell = 25; //Bonus per spell, only when spells affect the score

	private const int rankSThreshold = 14000; //Score for rank S
	private const int rankAThreshold = 11000; //Score for rank A
	private const int rankBThreshold = 8000; //Score for rank B
	private const int rankCThreshold = 5000; //Score for rank C

	/// <summary>Computes the per-row points, the total (never below 0) and the rank.</summary>
	public static ScoreBreakdown Calculate(RunSummary run)
	{
		var result = new ScoreBreakdown
		{
			basePoints = baseScore,
			timePoints = Mathf.RoundToInt(Mathf.Max(0f, run.parTimeSeconds - run.timeSeconds) * pointsPerSecondUnderPar),
			hitPoints = run.hitsTaken * pointsPerHit,
			deathPoints = run.deaths * pointsPerDeath,
			accuracyPoints = Mathf.RoundToInt(Mathf.Clamp(run.accuracyPercent, 0f, 100f) * pointsPerAccuracyPercent),
			spellPoints = run.spellsAffectScore ? run.spellsCast * pointsPerSpell : 0
		};

		int total = result.basePoints + result.timePoints + result.hitPoints + result.deathPoints + result.accuracyPoints + result.spellPoints;
		result.totalScore = Mathf.Max(0, total);
		result.rank = RankFor(result.totalScore);
		return result;
	}

	/// <summary>Rank letter for a score: S, A, B, C or D.</summary>
	public static string RankFor(int score)
	{
		if (score >= rankSThreshold) return "S";
		if (score >= rankAThreshold) return "A";
		if (score >= rankBThreshold) return "B";
		if (score >= rankCThreshold) return "C";
		return "D";
	}
}
