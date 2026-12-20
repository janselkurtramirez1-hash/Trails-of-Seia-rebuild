using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Recognizes the four spell shapes (circle = beam, narrow wedge = sword, upside-down triangle = shield, square = heal).
/// Strokes are resampled, scaled to a unit box and compared point by point (position + line direction)
/// against templates traced from the reference drawings. Start point, drawing direction and drawing
/// speed do not matter. Triangles and squares may be tilted a little; the sword wedge may point any way.
/// Feed it screen-space points so camera movement while drawing cannot bend the shape.
/// </summary>
public class GestureRecognizer : MonoBehaviour
{
	private class Template
	{
		public string name;
		public Vector2[] points;
		public float[] angles;
		public Vector2[] stretchPoints;
		public float[] stretchAngles;
	}

	private const int ResamplePoints = 64; //Points per stroke/template
	private const int TangentSpan = 3; //Neighbours each side used for the local line direction
	private const float AngleWeight = 0.4f; //How much a mismatched line direction costs, next to distance
	private const float WorstPointWeight = 0.25f; //Extra weight on the single worst-matching point (catches missing corners)
	private const float SwordStepDegrees = 12f; //Sword wedge is stored at every this many degrees
	private const float TiltDegrees = 10f; //Triangle/square tolerance either side of upright
	private const float DefaultAcceptDistance = 0.15f; //For templates added through AddTemplate

	public const float matchThreshold = 0.7f; //Match threshold

	//Largest match distance (unit-box units) still accepted per shape. At that distance the score equals matchThreshold.
	private static readonly Dictionary<string, float> AcceptDistance = new Dictionary<string, float>
	{
		{ "beam", 0.21f }, { "shield", 0.19f }, { "heal", 0.22f }, { "sword", 0.165f }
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

		if (!Normalize(rawPoints, false, false, out Vector2[] pts, out float[] angles)) return null;
		Vector2[] stretchPts;
		float[] stretchAngles;
		if (!Normalize(rawPoints, false, true, out stretchPts, out stretchAngles))
		{
			stretchPts = null;
			stretchAngles = null;
		}

		string bestName = null;
		float bestRatio = float.MaxValue;
		foreach (var template in m_templates)
		{
			float dist = Distance(pts, angles, template.points, template.angles);
			if (template.stretchPoints != null && stretchPts != null)
				dist = Mathf.Min(dist, Distance(stretchPts, stretchAngles, template.stretchPoints, template.stretchAngles));
			float ratio = dist / AcceptFor(template.name);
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
		AddProcessed("beam", Rotated(CircleData, 0f), true);

		foreach (float tilt in new[] { -TiltDegrees, 0f, TiltDegrees })
		{
			AddProcessed("shield", Rotated(TriangleData, tilt), true);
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
		if (!Normalize(new List<Vector2>(shape), closed, false, out Vector2[] pts, out float[] angles))
		{
			Debug.LogWarning("GestureRecognizer: template '" + name + "' has no size and was skipped.");
			return;
		}
		var template = new Template { name = name, points = pts, angles = angles };
		if (name != "sword" && Normalize(new List<Vector2>(shape), closed, true, out Vector2[] sPts, out float[] sAngles))
		{
			template.stretchPoints = sPts;
			template.stretchAngles = sAngles;
		}
		m_templates.Add(template);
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
	private static bool Normalize(List<Vector2> raw, bool closed, bool stretch, out Vector2[] points, out float[] angles)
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
		float sizeX = size;
		float sizeY = size;
		if (stretch)
		{
			sizeX = Mathf.Max(max.x - min.x, size * 0.25f);
			sizeY = Mathf.Max(max.y - min.y, size * 0.25f);
		}
		if (size <= 1e-6f) return false;

		Vector2 centre = sum / ResamplePoints;
		for (int i = 0; i < ResamplePoints; i++)
			pts[i] = new Vector2((pts[i].x - centre.x) / sizeX, (pts[i].y - centre.y) / sizeY);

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
	private static float Distance(Vector2[] pts, float[] angles, Vector2[] tPoints, float[] tAngles)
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
				float da = Mathf.Abs(angles[i] - tAngles[j]);
				da = Mathf.Min(da, Mathf.PI - da);
				float cost = Vector2.Distance(pts[i], tPoints[j]) + AngleWeight * da / HalfPi;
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
	private static readonly float[] CircleData = BuildCircle(48);
	private static readonly float[] TriangleData = {
		-0.5f, 0.433f, 0.5f, 0.433f, 0.0f, -0.433f //Upside-down triangle (point down)
	};

	private static float[] BuildCircle(int count)
	{
		var data = new float[count * 2];
		for (int i = 0; i < count; i++)
		{
			float a = i * 2f * Mathf.PI / count;
			data[i * 2] = 0.5f * Mathf.Cos(a);
			data[i * 2 + 1] = 0.5f * Mathf.Sin(a);
		}
		return data;
	}
	private static readonly float[] SquareData = {
		-0.3100f, 0.3100f, 0.3100f, 0.3100f, 0.3100f, -0.3100f, -0.3100f, -0.3100f
	};
	private static readonly float[] SwordData = {
		-0.3117f, -0.1400f, 0.4483f, 0.4460f, -0.1367f, -0.3060f
	};
}
