using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the top runs of one map as a list of pre-built rows (rank, score, time, date). There is no player name column: the
/// character is always Seia. The row of the run that just finished is highlighted. Used inside the ResultsScreen prefab.
/// </summary>
public class LeaderboardPanel : MonoBehaviour
{
	[Serializable]
	private class LeaderboardRowUI
	{
		[Tooltip("The whole row object. Switched off when there is no run for it.")]
		public GameObject root;
		public Text rankText;
		public Text scoreText;
		public Text timeText;
		public Text dateText;
		[Tooltip("Background image that is tinted for the highlighted row.")]
		public Image background;
	}

	[Header("Rows (top to bottom)")]
	[SerializeField] private LeaderboardRowUI[] rows;

	[Header("Colors")]
	[SerializeField] private Color normalRowColor = new Color(1f, 1f, 1f, 0.06f);
	[SerializeField] private Color highlightRowColor = new Color(1f, 0.55f, 0.75f, 0.45f);

	/// <summary>Fills the rows with the best runs of a map. highlightDateIso marks the run that just finished.</summary>
	public void Refresh(string mapId, string highlightDateIso)
	{
		if (rows == null || rows.Length == 0) return;

		int count = rows.Length;
		List<LeaderboardEntry> top = LeaderboardStore.GetTop(mapId, count);

		for (int i = 0; i < count; i++)
		{
			LeaderboardRowUI row = rows[i];
			if (row == null || row.root == null) continue;

			bool hasEntry = i < top.Count;
			row.root.SetActive(hasEntry);
			if (!hasEntry) continue;

			LeaderboardEntry entry = top[i];
			SetText(row.rankText, (i + 1).ToString());
			SetText(row.scoreText, entry.score.ToString("N0"));
			SetText(row.timeText, FormatTime(entry.timeSeconds));
			SetText(row.dateText, FormatDate(entry.dateIso));

			bool highlight = !string.IsNullOrEmpty(highlightDateIso) && entry.dateIso == highlightDateIso;
			if (row.background != null) row.background.color = highlight ? highlightRowColor : normalRowColor;
		}
	}

	/// <summary>Formats seconds as mm:ss.ff.</summary>
	public static string FormatTime(float seconds)
	{
		int minutes = Mathf.FloorToInt(seconds / 60f);
		float rest = seconds - minutes * 60f;
		return minutes.ToString("00") + ":" + rest.ToString("00.00");
	}

	private static string FormatDate(string dateIso)
	{
		if (DateTime.TryParse(dateIso, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime date))
			return date.ToLocalTime().ToString("yyyy-MM-dd");
		return "";
	}

	private static void SetText(Text target, string value)
	{
		if (target != null) target.text = value;
	}
}
