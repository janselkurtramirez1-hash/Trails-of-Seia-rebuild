using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Recognizes the four spell shapes (heart = beam, narrow wedge = sword, shield, square = heal).
/// Strokes are resampled, scaled to a unit box and compared point by point (position + line direction)
/// against templates traced from the reference drawings. Start point, drawing direction and drawing
/// speed do not matter. Hearts, shields and squares may be tilted a little; the sword wedge may point any way.
/// Feed it screen-space points so camera movement while drawing cannot bend the shape.
/// </summary>
public class GestureRecognizer : MonoBehaviour
{
	private class Template
	{
		public string name;
		public Vector2[] points;
		public float[] angles;
	}

	private const int ResamplePoints = 64; //Points per stroke/template
	private const int TangentSpan = 3; //Neighbours each side used for the local line direction
	private const float AngleWeight = 0.4f; //How much a mismatched line direction costs, next to distance
	private const float WorstPointWeight = 0.25f; //Extra weight on the single worst-matching point (catches missing corners)
	private const float SwordStepDegrees = 12f; //Sword wedge is stored at every this many degrees
	private const float TiltDegrees = 10f; //Heart/shield/square tolerance either side of upright
	private const float DefaultAcceptDistance = 0.15f; //For templates added through AddTemplate

	public const float matchThreshold = 0.7f; //Match threshold

	//Largest match distance (unit-box units) still accepted per shape. At that distance the score equals matchThreshold.
	private static readonly Dictionary<string, float> AcceptDistance = new Dictionary<string, float>
	{
		{ "beam", 0.17f }, { "shield", 0.15f }, { "heal", 0.18f }, { "sword", 0.135f }
	};

	private readonly List<Template> m_templates = new List<Template>();
	private bool m_builtInsRegistered;

	private void Awake()
	{
		EnsureTemplates();
	}

	/// <summary>Adds an open-stroke template. The stroke is normalized the same way drawn gestures are.</summary>
	public void AddTemplate(string name, List<Vector2> rawPoints)
	{
		EnsureTemplates();
		AddProcessed(name, rawPoints.ToArray(), false);
	}

	public string Recognize(List<Vector2> rawPoints, out float bestScore)
	{
		bestScore = 0f;
		if (rawPoints == null || rawPoints.Count < 2) return null;

		EnsureTemplates();
		if (m_templates.Count == 0) return null;

		if (!Normalize(rawPoints, false, out Vector2[] pts, out float[] angles)) return null;

		string bestName = null;
		float bestRatio = float.MaxValue;
		foreach (var template in m_templates)
		{
			float ratio = Distance(pts, angles, template) / AcceptFor(template.name);
			if (ratio < bestRatio)
			{
				bestRatio = ratio;
				bestName = template.name;
			}
		}

		bestScore = Mathf.Max(0f, 1f - (1f - matchThreshold) * bestRatio);
		return bestScore >= matchThreshold ? bestName : null;
	}

	private static float AcceptFor(string name)
	{
		return AcceptDistance.TryGetValue(name, out float accept) ? accept : DefaultAcceptDistance;
	}

	private void EnsureTemplates()
	{
		if (m_builtInsRegistered) return;
		m_builtInsRegistered = true;
		RegisterBuiltInTemplates();
	}

	private void RegisterBuiltInTemplates()
	{
		foreach (float tilt in new[] { -TiltDegrees, 0f, TiltDegrees })
		{
			AddProcessed("beam", Rotated(HeartData, tilt), true);
			AddProcessed("shield", Rotated(ShieldData, tilt), false);
			AddProcessed("heal", Rotated(SquareData, tilt), true);
		}

		//A square drawn as a diamond still heals.
		AddProcessed("heal", Rotated(SquareData, 45f), true);

		//The sword wedge can be drawn pointing any way, so it is stored all the way round.
		for (float degrees = 0f; degrees < 360f; degrees += SwordStepDegrees)
			AddProcessed("sword", Rotated(SwordData, degrees), false);
	}

	private void AddProcessed(string name, Vector2[] shape, bool closed)
	{
		if (!Normalize(new List<Vector2>(shape), closed, out Vector2[] pts, out float[] angles))
		{
			Debug.LogWarning("GestureRecognizer: template '" + name + "' has no size and was skipped.");
			return;
		}
		m_templates.Add(new Template { name = name, points = pts, angles = angles });
	}

	private static Vector2[] Rotated(float[] data, float degrees)
	{
		float rad = degrees * Mathf.Deg2Rad;
		float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
		var result = new Vector2[data.Length / 2];
		for (int i = 0; i < result.Length; i++)
		{
			float x = data[i * 2], y = data[i * 2 + 1];
			result[i] = new Vector2(x * cos - y * sin, x * sin + y * cos);
		}
		return result;
	}

	//Resample evenly along the path, scale the longest side to 1, centre on the centroid, then store the line direction at each point.
	private static bool Normalize(List<Vector2> raw, bool closed, out Vector2[] points, out float[] angles)
	{
		points = null;
		angles = null;

		var src = new List<Vector2>(raw);
		if (closed) src.Add(src[0]);

		var cumulative = new float[src.Count];
		for (int i = 1; i < src.Count; i++)
			cumulative[i] = cumulative[i - 1] + Vector2.Distance(src[i - 1], src[i]);

		float length = cumulative[src.Count - 1];
		if (length <= 1e-6f) return false;

		float interval = length / (closed ? ResamplePoints : ResamplePoints - 1);
		var pts = new Vector2[ResamplePoints];
		int seg = 1;
		for (int k = 0; k < ResamplePoints; k++)
		{
			float target = Mathf.Min(k * interval, length);
			while (seg < src.Count - 1 && cumulative[seg] < target) seg++;
			float segLength = cumulative[seg] - cumulative[seg - 1];
			float t = segLength > 1e-9f ? (target - cumulative[seg - 1]) / segLength : 0f;
			pts[k] = Vector2.Lerp(src[seg - 1], src[seg], Mathf.Clamp01(t));
		}

		Vector2 min = pts[0], max = pts[0], sum = Vector2.zero;
		foreach (var p in pts)
		{
			min = Vector2.Min(min, p);
			max = Vector2.Max(max, p);
			sum += p;
		}

		float size = Mathf.Max(max.x - min.x, max.y - min.y);
		if (size <= 1e-6f) return false;

		Vector2 centre = sum / ResamplePoints;
		for (int i = 0; i < ResamplePoints; i++)
			pts[i] = (pts[i] - centre) / size;

		var ang = new float[ResamplePoints];
		for (int i = 0; i < ResamplePoints; i++)
		{
			Vector2 d = pts[Mathf.Min(i + TangentSpan, ResamplePoints - 1)] - pts[Mathf.Max(i - TangentSpan, 0)];
			float a = Mathf.Atan2(d.y, d.x) % Mathf.PI;
			ang[i] = a < 0f ? a + Mathf.PI : a;
		}

		points = pts;
		angles = ang;
		return true;
	}

	//Two-way nearest-point distance where a point also pays for pointing a different way than its neighbour.
	private static float Distance(Vector2[] pts, float[] angles, Template template)
	{
		const float HalfPi = Mathf.PI * 0.5f;
		int n = ResamplePoints;

		float sumAB = 0f, maxAB = 0f, sumBA = 0f, maxBA = 0f;
		var colMin = new float[n];
		for (int j = 0; j < n; j++) colMin[j] = float.MaxValue;

		for (int i = 0; i < n; i++)
		{
			float rowMin = float.MaxValue;
			for (int j = 0; j < n; j++)
			{
				float da = Mathf.Abs(angles[i] - template.angles[j]);
				da = Mathf.Min(da, Mathf.PI - da);
				float cost = Vector2.Distance(pts[i], template.points[j]) + AngleWeight * da / HalfPi;
				if (cost < rowMin) rowMin = cost;
				if (cost < colMin[j]) colMin[j] = cost;
			}
			sumAB += rowMin;
			if (rowMin > maxAB) maxAB = rowMin;
		}

		for (int j = 0; j < n; j++)
		{
			sumBA += colMin[j];
			if (colMin[j] > maxBA) maxBA = colMin[j];
		}

		return 0.5f * (sumAB / n + sumBA / n) + WorstPointWeight * Mathf.Max(maxAB, maxBA);
	}

	//Template shapes traced from the reference drawings (y up, centred, unit-ish size). Order and start point do not matter.
	private static readonly float[] HeartData = {
		-0.2726f, 0.0079f, -0.2767f, 0.0221f, -0.2793f, 0.0369f, -0.2802f, 0.0519f, -0.2794f, 0.0667f, -0.2769f, 0.0812f, -0.2729f, 0.0952f, -0.2673f, 0.1085f, -0.2604f, 0.1213f, -0.2522f, 0.1336f, -0.2425f, 0.1452f, -0.2316f, 0.1560f, -0.2196f, 0.1658f, -0.2067f, 0.1743f, -0.1931f, 0.1812f, -0.1792f, 0.1865f, -0.1652f, 0.1902f, -0.1516f, 0.1925f, -0.1385f, 0.1934f, -0.1261f, 0.1932f, -0.1146f, 0.1921f, -0.1039f, 0.1902f, -0.0939f, 0.1877f, -0.0846f, 0.1847f, -0.0759f, 0.1812f, -0.0677f, 0.1773f, -0.0601f, 0.1731f, -0.0529f, 0.1686f, -0.0460f, 0.1638f, -0.0395f, 0.1586f, -0.0332f, 0.1530f, -0.0272f, 0.1469f, -0.0211f, 0.1436f, -0.0148f, 0.1429f, -0.0081f, 0.1450f, -0.0008f, 0.1499f, 0.0071f, 0.1575f, 0.0158f, 0.1646f, 0.0253f, 0.1710f, 0.0353f, 0.1767f, 0.0458f, 0.1816f, 0.0565f, 0.1855f, 0.0673f, 0.1886f, 0.0781f, 0.1907f, 0.0890f, 0.1920f, 0.1001f, 0.1924f, 0.1115f, 0.1919f, 0.1231f, 0.1904f, 0.1349f, 0.1880f, 0.1469f, 0.1844f, 0.1587f, 0.1798f, 0.1703f, 0.1739f, 0.1815f, 0.1669f, 0.1923f, 0.1587f, 0.2022f, 0.1496f, 0.2112f, 0.1396f, 0.2192f, 0.1290f, 0.2260f, 0.1181f, 0.2315f, 0.1068f, 0.2360f, 0.0952f, 0.2393f, 0.0836f, 0.2416f, 0.0719f, 0.2430f, 0.0604f, 0.2435f, 0.0494f, 0.2431f, 0.0389f, 0.2420f, 0.0290f, 0.2402f, 0.0196f, 0.2378f, 0.0107f, 0.2348f, 0.0021f, 0.2314f, -0.0062f, 0.2274f, -0.0142f, 0.2230f, -0.0220f, 0.2180f, -0.0297f, 0.2125f, -0.0373f, 0.2064f, -0.0449f, 0.2000f, -0.0521f, 0.1935f, -0.0590f, 0.1872f, -0.0655f, 0.1805f, -0.0713f, 0.1761f, -0.0762f, 0.1713f, -0.0809f, 0.1664f, -0.0855f, 0.1615f, -0.0903f, 0.1570f, -0.0955f, 0.1501f, -0.1016f, 0.1432f, -0.1084f, 0.1358f, -0.1156f, 0.1281f, -0.1231f, 0.1202f, -0.1308f, 0.1125f, -0.1383f, 0.1053f, -0.1454f, 0.0988f, -0.1519f, 0.0926f, -0.1577f, 0.0873f, -0.1636f, 0.0823f, -0.1677f, 0.0778f, -0.1721f, 0.0733f, -0.1764f, 0.0689f, -0.1809f, 0.0639f, -0.1851f, 0.0585f, -0.1912f, 0.0523f, -0.1972f, 0.0456f, -0.2037f, 0.0384f, -0.2107f, 0.0307f, -0.2182f, 0.0225f, -0.2262f, 0.0139f, -0.2345f, 0.0050f, -0.2433f, -0.0040f, -0.2494f, -0.0128f, -0.2523f, -0.0216f, -0.2518f, -0.0300f, -0.2480f, -0.0381f, -0.2408f, -0.0460f, -0.2331f, -0.0540f, -0.2255f, -0.0619f, -0.2180f, -0.0697f, -0.2104f, -0.0779f, -0.2026f, -0.0864f, -0.1945f, -0.0952f, -0.1859f, -0.1045f, -0.1771f, -0.1139f, -0.1681f, -0.1233f, -0.1590f, -0.1325f, -0.1502f, -0.1413f, -0.1417f, -0.1497f, -0.1337f, -0.1577f, -0.1261f, -0.1652f, -0.1188f, -0.1726f, -0.1117f, -0.1799f, -0.1048f, -0.1873f, -0.0977f, -0.1946f, -0.0905f, -0.2021f, -0.0834f, -0.2098f, -0.0761f, -0.2177f, -0.0683f, -0.2261f, -0.0601f, -0.2349f, -0.0512f, -0.2436f, -0.0413f, -0.2521f, -0.0304f, -0.2601f, -0.0186f, -0.2669f, -0.0057f
	};
	private static readonly float[] ShieldData = {
		-0.2549f, 0.5078f, 0.2671f, 0.5078f, 0.2671f, 0.1238f, 0.2662f, 0.1028f, 0.2637f, 0.0820f, 0.2595f, 0.0614f, 0.2536f, 0.0412f, 0.2462f, 0.0215f, 0.2372f, 0.0025f, 0.2267f, -0.0157f, 0.2147f, -0.0330f, 0.2014f, -0.0492f, 0.1869f, -0.0644f, 0.1711f, -0.0783f, 0.1543f, -0.0910f, 0.1366f, -0.1022f, 0.1180f, -0.1120f, 0.0986f, -0.1202f, 0.0787f, -0.1269f, 0.0583f, -0.1319f, 0.0375f, -0.1353f, 0.0166f, -0.1370f, -0.0044f, -0.1370f, -0.0254f, -0.1353f, -0.0461f, -0.1319f, -0.0665f, -0.1269f, -0.0865f, -0.1202f, -0.1058f, -0.1120f, -0.1244f, -0.1022f, -0.1422f, -0.0910f, -0.1590f, -0.0783f, -0.1747f, -0.0644f, -0.1893f, -0.0492f, -0.2026f, -0.0330f, -0.2145f, -0.0157f, -0.2250f, 0.0025f, -0.2340f, 0.0215f, -0.2415f, 0.0412f, -0.2473f, 0.0614f, -0.2516f, 0.0820f, -0.2541f, 0.1028f, -0.2549f, 0.1238f, -0.2549f, 0.5078f
	};
	private static readonly float[] SquareData = {
		-0.3100f, 0.3100f, 0.3100f, 0.3100f, 0.3100f, -0.3100f, -0.3100f, -0.3100f
	};
	private static readonly float[] SwordData = {
		-0.3117f, -0.1400f, 0.4483f, 0.4460f, -0.1367f, -0.3060f
	};
}
