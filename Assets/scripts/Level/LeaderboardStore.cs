using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>One saved run. Rows are identified by rank and date only: the character is always Seia, so there is no player name.</summary>
[Serializable]
public class LeaderboardEntry
{
	public string mapId;
	public int score;
	public string rank;
	public float timeSeconds;
	public int hitsTaken;
	public int deaths;
	public int spellsCast;
	public float accuracyPercent;
	public string dateIso;
}

/// <summary>Result of submitting a run.</summary>
public struct LeaderboardSubmitResult
{
	/// <summary>1-based position in the map's top 10, or 0 when the run did not make it.</summary>
	public int position;
	/// <summary>True when the run beat every earlier run of this map (or is the first one).</summary>
	public bool isNewBest;
}

/// <summary>
/// Offline leaderboard saved to Application.persistentDataPath/leaderboard.json with JsonUtility. Keeps the top 10 per map.
/// All file access is wrapped in try/catch and falls back to an empty list.
/// </summary>
public static class LeaderboardStore
{
	private const string fileName = "leaderboard.json"; //Save file name
	private const int maxEntriesPerMap = 10; //Entries kept per map

	[Serializable]
	private class LeaderboardFile
	{
		public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
	}

	private static string FilePath => Path.Combine(Application.persistentDataPath, fileName);

	/// <summary>Saves the run and returns where it ranks.</summary>
	public static LeaderboardSubmitResult Submit(LeaderboardEntry entry)
	{
		LeaderboardFile file = Load();

		bool isNewBest = true;
		foreach (var existing in file.entries)
		{
			if (existing.mapId == entry.mapId && existing.score >= entry.score)
			{
				isNewBest = false;
				break;
			}
		}

		file.entries.Add(entry);

		// Best score first; on equal score the older run stays higher.
		file.entries.Sort((a, b) =>
		{
			int byMap = string.CompareOrdinal(a.mapId, b.mapId);
			if (byMap != 0) return byMap;
			int byScore = b.score.CompareTo(a.score);
			return byScore != 0 ? byScore : string.CompareOrdinal(a.dateIso, b.dateIso);
		});

		// Keep the top 10 of this map.
		int seen = 0;
		int position = 0;
		var kept = new List<LeaderboardEntry>();
		foreach (var item in file.entries)
		{
			if (item.mapId != entry.mapId)
			{
				kept.Add(item);
				continue;
			}

			seen++;
			if (seen > maxEntriesPerMap) continue;

			kept.Add(item);
			if (ReferenceEquals(item, entry)) position = seen;
		}

		file.entries = kept;
		Save(file);

		return new LeaderboardSubmitResult { position = position, isNewBest = isNewBest };
	}

	/// <summary>Best runs of a map, best first.</summary>
	public static List<string> GetMapIds()
	{
		var ids = new List<string>();
		foreach (var item in Load().entries)
			if (!ids.Contains(item.mapId)) ids.Add(item.mapId);
		return ids;
	}

	public static List<LeaderboardEntry> GetTop(string mapId, int count)
	{
		var result = new List<LeaderboardEntry>();
		foreach (var item in Load().entries)
		{
			if (item.mapId != mapId) continue;
			result.Add(item);
			if (result.Count >= count) break;
		}

		return result;
	}

	private static LeaderboardFile Load()
	{
		try
		{
			if (!File.Exists(FilePath)) return new LeaderboardFile();

			var file = JsonUtility.FromJson<LeaderboardFile>(File.ReadAllText(FilePath));
			if (file == null || file.entries == null) return new LeaderboardFile();
			return file;
		}
		catch (Exception)
		{
			return new LeaderboardFile();
		}
	}

	private static void Save(LeaderboardFile file)
	{
		try
		{
			File.WriteAllText(FilePath, JsonUtility.ToJson(file, true));
		}
		catch (Exception)
		{
			// The leaderboard is a bonus: a failed save never breaks the game.
		}
	}
}
