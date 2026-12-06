using System.Collections.Generic;
using UnityEngine;

public class GestureRecognizer : MonoBehaviour
{
	private class Template
	{
		public string name;
		public List<Vector2> points;
	}

	private const int ResamplePoints = 64; //Resample points
	private const int StartTurns = 4; //Quarter turns tried per template, so the start point does not matter
	private const float SquareSize = 250f; //Square size
	private static readonly Vector2 Origin = Vector2.zero;
	private static readonly float AngleRange = 45f * Mathf.Deg2Rad;
	private static readonly float AnglePrecision = 2f * Mathf.Deg2Rad;
	private static readonly float Phi = 0.5f * (-1f + Mathf.Sqrt(5f));

	public const float matchThreshold = 0.7f; //Match threshold

	private readonly List<Template> m_templates = new List<Template>();

	private void Awake()
	{
		RegisterBuiltInTemplates();
	}

	public void AddTemplate(string name, List<Vector2> rawPoints)
	{
		m_templates.Add(new Template { name = name, points = Process(rawPoints) });
	}

	public string Recognize(List<Vector2> rawPoints, out float bestScore)
	{
		bestScore = 0f;
		string bestName = null;

		if (rawPoints == null || rawPoints.Count < 2 || m_templates.Count == 0)
			return null;

		//A stroke can be drawn from either end, so the reversed path is scored as well.
		var candidates = new List<List<Vector2>>(2)
		{
			Process(rawPoints),
			Process(Reverse(rawPoints))
		};

		foreach (var template in m_templates)
		{
			foreach (var candidate in candidates)
			{
				//$1 only compares against the template in the orientation implied by where the stroke
				//began. Quarter turns make the shape match wherever the player started drawing.
				for (int turn = 0; turn < StartTurns; turn++)
				{
					var turned = turn == 0 ? candidate : RotateBy(candidate, turn * Mathf.PI * 0.5f);
					float distance = DistanceAtBestAngle(turned, template.points, -AngleRange, AngleRange, AnglePrecision);
					float score = 1f - distance / (0.5f * Mathf.Sqrt(SquareSize * SquareSize * 2f));
					if (score > bestScore)
					{
						bestScore = score;
						bestName = template.name;
					}
				}
			}
		}

		return bestScore >= matchThreshold ? bestName : null;
	}

	private static List<Vector2> Reverse(List<Vector2> points)
	{
		var result = new List<Vector2>(points.Count);
		for (int i = points.Count - 1; i >= 0; i--)
			result.Add(points[i]);
		return result;
	}

	private List<Vector2> Process(List<Vector2> rawPoints)
	{
		var pts = Resample(rawPoints, ResamplePoints);
		float radians = IndicativeAngle(pts);
		pts = RotateBy(pts, -radians);
		pts = ScaleToSquare(pts, SquareSize);
		pts = TranslateTo(pts, Origin);
		return pts;
	}

	private List<Vector2> Resample(List<Vector2> points, int n)
	{
		float interval = PathLength(points) / (n - 1);
		if (interval <= 0f) interval = 1f;

		float d = 0f;
		var srcPts = new List<Vector2>(points);
		var newPts = new List<Vector2> { srcPts[0] };

		for (int i = 1; i < srcPts.Count; i++)
		{
			float dist = Vector2.Distance(srcPts[i - 1], srcPts[i]);
			if (dist <= 0f) continue;

			if (d + dist >= interval)
			{
				float t = (interval - d) / dist;
				t = Mathf.Clamp01(t);
				Vector2 q = Vector2.Lerp(srcPts[i - 1], srcPts[i], t);
				newPts.Add(q);
				srcPts.Insert(i, q);
				d = 0f;
			}
			else
			{
				d += dist;
			}
		}

		while (newPts.Count < n)
			newPts.Add(srcPts[srcPts.Count - 1]);

		return newPts;
	}

	private float PathLength(List<Vector2> points)
	{
		float length = 0f;
		for (int i = 1; i < points.Count; i++)
			length += Vector2.Distance(points[i - 1], points[i]);
		return length;
	}

	private float IndicativeAngle(List<Vector2> points)
	{
		Vector2 c = Centroid(points);
		return Mathf.Atan2(points[0].y - c.y, points[0].x - c.x);
	}

	private Vector2 Centroid(List<Vector2> points)
	{
		float x = 0f, y = 0f;
		foreach (var p in points) { x += p.x; y += p.y; }
		return new Vector2(x / points.Count, y / points.Count);
	}

	private List<Vector2> RotateBy(List<Vector2> points, float radians)
	{
		Vector2 c = Centroid(points);
		float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
		var result = new List<Vector2>(points.Count);
		foreach (var p in points)
		{
			float qx = (p.x - c.x) * cos - (p.y - c.y) * sin + c.x;
			float qy = (p.x - c.x) * sin + (p.y - c.y) * cos + c.y;
			result.Add(new Vector2(qx, qy));
		}
		return result;
	}

	private List<Vector2> ScaleToSquare(List<Vector2> points, float size)
	{
		float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
		foreach (var p in points)
		{
			minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
			minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
		}
		float w = Mathf.Max(maxX - minX, 0.0001f);
		float h = Mathf.Max(maxY - minY, 0.0001f);

		var result = new List<Vector2>(points.Count);
		foreach (var p in points)
			result.Add(new Vector2((p.x - minX) * (size / w), (p.y - minY) * (size / h)));
		return result;
	}

	private List<Vector2> TranslateTo(List<Vector2> points, Vector2 target)
	{
		Vector2 c = Centroid(points);
		var result = new List<Vector2>(points.Count);
		foreach (var p in points)
			result.Add(new Vector2(p.x + target.x - c.x, p.y + target.y - c.y));
		return result;
	}

	private float PathDistance(List<Vector2> a, List<Vector2> b)
	{
		float d = 0f;
		int n = Mathf.Min(a.Count, b.Count);
		for (int i = 0; i < n; i++)
			d += Vector2.Distance(a[i], b[i]);
		return d / n;
	}

	private float DistanceAtBestAngle(List<Vector2> points, List<Vector2> template, float a, float b, float threshold)
	{
		float x1 = Phi * a + (1f - Phi) * b;
		float f1 = DistanceAtAngle(points, template, x1);
		float x2 = (1f - Phi) * a + Phi * b;
		float f2 = DistanceAtAngle(points, template, x2);

		while (Mathf.Abs(b - a) > threshold)
		{
			if (f1 < f2)
			{
				b = x2; x2 = x1; f2 = f1;
				x1 = Phi * a + (1f - Phi) * b;
				f1 = DistanceAtAngle(points, template, x1);
			}
			else
			{
				a = x1; x1 = x2; f1 = f2;
				x2 = (1f - Phi) * a + Phi * b;
				f2 = DistanceAtAngle(points, template, x2);
			}
		}
		return Mathf.Min(f1, f2);
	}

	private float DistanceAtAngle(List<Vector2> points, List<Vector2> template, float radians)
	{
		var rotated = RotateBy(points, radians);
		return PathDistance(rotated, template);
	}

	private void RegisterBuiltInTemplates()
	{

		AddTemplate("sword", new List<Vector2>
		{
			new Vector2(100f, 105f),
			new Vector2(900f, 895f),
			new Vector2(305f, 142f),
			new Vector2(125f, 310f)
		});

		AddTemplate("shield", new List<Vector2>
		{
			new Vector2(500f, 905f),
			new Vector2(880f, 795f),
			new Vector2(930f, 600f),
			new Vector2(500f, 15f),
			new Vector2(75f, 600f),
			new Vector2(125f, 795f),
			new Vector2(500f, 905f)
		});

		//Shield drawn as an open "U": down one side, round the bottom, up the other.
		AddTemplate("shield", BuildUShieldTemplate(24));

		AddTemplate("shield", BuildHeraldicShieldTemplate(16));

		AddTemplate("beam", BuildCircleTemplate(16));

		//Heal: a square, registered in both directions so it can be drawn either way
		AddTemplate("heal", BuildSquareTemplate(16, true));
		AddTemplate("heal", BuildSquareTemplate(16, false));
	}

	private List<Vector2> BuildHeraldicShieldTemplate(int perEdge)
	{
		//Flat top, straight sides, pointed bottom: a shield as most players draw it.
		var corners = new[]
		{
			new Vector2(-100f, 100f), new Vector2(100f, 100f), new Vector2(100f, 0f),
			new Vector2(0f, -130f), new Vector2(-100f, 0f), new Vector2(-100f, 100f)
		};

		var pts = new List<Vector2>(perEdge * (corners.Length - 1) + 1);
		for (int i = 0; i < corners.Length - 1; i++)
			for (int s = 0; s < perEdge; s++)
				pts.Add(Vector2.Lerp(corners[i], corners[i + 1], (float)s / perEdge));
		pts.Add(corners[corners.Length - 1]);

		return pts;
	}

	private List<Vector2> BuildUShieldTemplate(int perSide)
	{
		var pts = new List<Vector2>(perSide * 4 + 1);
		int n = perSide * 4;

		for (int i = 0; i <= n; i++)
		{
			float t = (float)i / n;
			Vector2 p;

			if (t < 0.35f)
				p = new Vector2(-100f, Mathf.Lerp(100f, -40f, t / 0.35f));
			else if (t < 0.65f)
			{
				float a = Mathf.Lerp(180f, 360f, (t - 0.35f) / 0.3f) * Mathf.Deg2Rad;
				p = new Vector2(Mathf.Cos(a) * 100f, -40f + Mathf.Sin(a) * 100f);
			}
			else
				p = new Vector2(100f, Mathf.Lerp(-40f, 100f, (t - 0.65f) / 0.35f));

			pts.Add(p);
		}

		return pts;
	}

	private List<Vector2> BuildSquareTemplate(int perEdge, bool clockwise)
	{
		//Corners walked in order; each edge is then sampled so point spacing matches a drawn stroke.
		//Both directions are registered, so which one is "clockwise" does not matter.
		var corners = clockwise
			? new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f) }
			: new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };

		var pts = new List<Vector2>(perEdge * (corners.Length - 1) + 1);

		for (int i = 0; i < corners.Length - 1; i++)
		{
			for (int s = 0; s < perEdge; s++)
				pts.Add(Vector2.Lerp(corners[i], corners[i + 1], (float)s / perEdge));
		}
		pts.Add(corners[corners.Length - 1]);

		return pts;
	}

	private List<Vector2> BuildCircleTemplate(int segments)
	{
		var pts = new List<Vector2>(segments + 1);
		for (int i = 0; i <= segments; i++)
		{
			float t = (float)i / segments * Mathf.PI * 2f;
			pts.Add(new Vector2(Mathf.Cos(t), Mathf.Sin(t)));
		}
		return pts;
	}
}
