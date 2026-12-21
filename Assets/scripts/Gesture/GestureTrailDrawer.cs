using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class GestureTrailDrawer : MonoBehaviour
{
	public const float minPointDistance = 0.05f; //Min point distance

	[Header("Rendering")]
	[Tooltip("Must match (or sit above, in the Sorting Layers list under Project Settings) your tilemap's sorting layer, or the trail will render behind tiles regardless of Order In Layer.")]
	[SerializeField] private string sortingLayerName = "UI";
	[SerializeField] private int sortingOrder = 100;
	[SerializeField] private Material trailMaterial;
	[SerializeField] private Sprite glowSprite;

	[Header("Ribbon Look")]
	[SerializeField] private float outerWidth = 0.78f;
	[SerializeField] private float coreWidth = 0.18f;
	[SerializeField] private Color outerHeadColor = new Color(1f, 0.25f, 0.88f, 0.95f);
	[SerializeField] private Color outerTailColor = new Color(0.55f, 0.18f, 1f, 0.20f);
	[SerializeField] private Color coreHeadColor = new Color(1f, 0.98f, 0.92f, 1f);
	[SerializeField] private Color coreTailColor = new Color(1f, 0.72f, 0.96f, 0.45f);
	[SerializeField] private float releaseFadeDuration = 0.30f;
	[SerializeField] private float tipOrbSize = 0.90f;

	private LineRenderer m_line; // Outer glow ribbon (also readable by WeldTipFollower)
	private LineRenderer m_coreLine;
	private Transform m_tipOrb;
	private SpriteRenderer m_tipOrbSr;
	private ParticleSystem m_trailSparks;
	private readonly List<Vector2> m_points = new List<Vector2>();
	private readonly List<Vector3> m_smoothBuffer = new List<Vector3>();
	private bool m_startSettled;
	private bool m_isDrawing;

	private static Material s_fallbackMat;
	private static Material s_ribbonMat;
	private static Sprite s_fallbackGlow;

	private void Awake()
	{
		m_line = GetComponent<LineRenderer>();
		ConfigureLineRenderer(m_line, outerWidth, sortingOrder, BuildGradient(outerTailColor, outerHeadColor), GetRibbonMaterial());
		m_line.positionCount = 0;

		EnsureVisualChildren();
	}

	private void EnsureVisualChildren()
	{
		Material mat = GetTrailMaterial();
		Material ribbonMat = GetRibbonMaterial();
		Sprite disc = GetGlowSprite();

		// Inner white-gold core ribbon.
		var coreTf = transform.Find("GestureCoreLine");
		if (coreTf == null)
		{
			var coreGo = new GameObject("GestureCoreLine");
			coreGo.transform.SetParent(transform, false);
			coreTf = coreGo.transform;
		}
		m_coreLine = coreTf.GetComponent<LineRenderer>();
		if (m_coreLine == null) m_coreLine = coreTf.gameObject.AddComponent<LineRenderer>();
		ConfigureLineRenderer(m_coreLine, coreWidth, sortingOrder + 1, BuildGradient(coreTailColor, coreHeadColor), ribbonMat);
		m_coreLine.positionCount = 0;

		// Glowing drawing tip orb.
		var orbTf = transform.Find("GestureTipOrb");
		if (orbTf == null)
		{
			var orbGo = new GameObject("GestureTipOrb");
			orbGo.transform.SetParent(transform, false);
			orbTf = orbGo.transform;
		}
		m_tipOrb = orbTf;
		m_tipOrbSr = orbTf.GetComponent<SpriteRenderer>();
		if (m_tipOrbSr == null) m_tipOrbSr = orbTf.gameObject.AddComponent<SpriteRenderer>();
		m_tipOrbSr.sprite = disc;
		m_tipOrbSr.sharedMaterial = mat;
		m_tipOrbSr.color = new Color(1f, 0.94f, 0.85f, 0.95f);
		m_tipOrbSr.sortingLayerName = sortingLayerName;
		m_tipOrbSr.sortingOrder = sortingOrder + 2;
		m_tipOrb.localScale = Vector3.one * tipOrbSize;
		m_tipOrb.gameObject.SetActive(false);

		// Subtle sparkling dust trailing behind the nib (unscaled so it animates smoothly during cast slow-mo).
		var sparkTf = transform.Find("GestureSparks");
		if (sparkTf == null)
		{
			var sparkGo = new GameObject("GestureSparks");
			sparkGo.transform.SetParent(transform, false);
			sparkTf = sparkGo.transform;
		}
		m_trailSparks = sparkTf.GetComponent<ParticleSystem>();
		if (m_trailSparks == null)
		{
			m_trailSparks = sparkTf.gameObject.AddComponent<ParticleSystem>();
			m_trailSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			var main = m_trailSparks.main;
			main.loop = true;
			main.useUnscaledTime = true;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
			main.startColor = new Color(1f, 0.82f, 0.98f, 0.95f);
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			var emission = m_trailSparks.emission;
			emission.rateOverTime = 45f;
			var shape = m_trailSparks.shape;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.08f;
			var size = m_trailSparks.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
			var col = m_trailSparks.colorOverLifetime;
			col.enabled = true;
			col.color = BuildGradient(new Color(1f, 0.95f, 0.78f, 1f), new Color(1f, 0.22f, 0.85f, 0f));
			var psr = m_trailSparks.GetComponent<ParticleSystemRenderer>();
			psr.sharedMaterial = mat;
			psr.sortingLayerName = sortingLayerName;
			psr.sortingOrder = sortingOrder + 2;
		}
	}

	private void ConfigureLineRenderer(LineRenderer lr, float width, int order, Gradient grad, Material mat)
	{
		lr.useWorldSpace = true;
		lr.sortingLayerName = sortingLayerName;
		lr.sortingOrder = order;
		lr.sharedMaterial = mat;
		lr.textureMode = LineTextureMode.Stretch;
		lr.alignment = LineAlignment.View;
		lr.numCapVertices = 6;
		lr.numCornerVertices = 4;
		lr.widthMultiplier = width;
		lr.widthCurve = new AnimationCurve(
			new Keyframe(0f, 0.25f),
			new Keyframe(0.75f, 1.0f),
			new Keyframe(1f, 0.55f));
		lr.colorGradient = grad;
	}

	private void Update()
	{
		if (!m_isDrawing || m_tipOrb == null || !m_tipOrb.gameObject.activeSelf) return;

		float pulse = 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 22f);
		m_tipOrb.localScale = Vector3.one * (tipOrbSize * pulse);
	}

	public void BeginTrail(PenAimController aim)
	{
		if (m_coreLine == null) EnsureVisualChildren();

		m_points.Clear();
		m_line.positionCount = 0;
		m_coreLine.positionCount = 0;
		gameObject.SetActive(true);
		m_startSettled = false;
		m_isDrawing = true;

		if (m_tipOrb != null) m_tipOrb.gameObject.SetActive(true);
		if (m_trailSparks != null)
		{
			m_trailSparks.Clear(true);
			m_trailSparks.Play(true);
		}

		AddPoint(aim.AimWorldPosition);
	}

	public void AddPoint(Vector2 worldPos)
	{
		if (m_points.Count == 1 && !m_startSettled)
		{
			m_points[0] = worldPos;
			m_startSettled = true;
			RefreshVisualRibbon();
			UpdateTipEffects(worldPos);
			return;
		}

		if (m_points.Count > 0)
		{
			float dist = Vector2.Distance(m_points[m_points.Count - 1], worldPos);
			if (dist < minPointDistance) return;
		}

		m_points.Add(worldPos);
		RefreshVisualRibbon();
		UpdateTipEffects(worldPos);
	}

	private void UpdateTipEffects(Vector2 worldPos)
	{
		Vector3 pos = new Vector3(worldPos.x, worldPos.y, 0f);
		if (m_tipOrb != null) m_tipOrb.position = pos;
		if (m_trailSparks != null) m_trailSparks.transform.position = pos;
	}

	private void RefreshVisualRibbon()
	{
		int count = m_points.Count;
		if (count == 0)
		{
			m_line.positionCount = 0;
			m_coreLine.positionCount = 0;
			return;
		}

		// Lightly smooth the visual polyline so fast strokes look like silky calligraphy.
		// Raw m_points stays untouched for exact GestureRecognizer accuracy.
		m_smoothBuffer.Clear();
		if (count <= 2)
		{
			for (int i = 0; i < count; i++)
				m_smoothBuffer.Add(m_points[i]);
		}
		else
		{
			m_smoothBuffer.Add(m_points[0]);
			for (int i = 1; i < count - 1; i++)
			{
				Vector2 prev = m_points[i - 1];
				Vector2 curr = m_points[i];
				Vector2 next = m_points[i + 1];
				m_smoothBuffer.Add(Vector2.Lerp(prev, curr, 0.72f));
				m_smoothBuffer.Add(curr);
				m_smoothBuffer.Add(Vector2.Lerp(curr, next, 0.28f));
			}
			m_smoothBuffer.Add(m_points[count - 1]);
		}

		m_line.positionCount = m_smoothBuffer.Count;
		m_coreLine.positionCount = m_smoothBuffer.Count;
		for (int i = 0; i < m_smoothBuffer.Count; i++)
		{
			m_line.SetPosition(i, m_smoothBuffer[i]);
			m_coreLine.SetPosition(i, m_smoothBuffer[i]);
		}
	}

	public List<Vector2> EndTrail()
	{
		var result = new List<Vector2>(m_points);
		m_isDrawing = false;

		if (m_smoothBuffer.Count >= 2)
			SpawnReleaseAfterglow(new List<Vector3>(m_smoothBuffer));

		m_line.positionCount = 0;
		if (m_coreLine != null) m_coreLine.positionCount = 0;
		m_points.Clear();
		m_smoothBuffer.Clear();

		if (m_tipOrb != null) m_tipOrb.gameObject.SetActive(false);
		if (m_trailSparks != null) m_trailSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);

		return result;
	}

	private void SpawnReleaseAfterglow(List<Vector3> pts)
	{
		var go = new GameObject("GestureAfterglow");
		var fadeOuter = go.AddComponent<LineRenderer>();
		Material mat = GetTrailMaterial();
		Material ribbonMat = GetRibbonMaterial();
		ConfigureLineRenderer(fadeOuter, outerWidth * 1.15f, sortingOrder, BuildGradient(outerTailColor, Color.white), ribbonMat);
		fadeOuter.positionCount = pts.Count;
		fadeOuter.SetPositions(pts.ToArray());

		var coreGo = new GameObject("Core");
		coreGo.transform.SetParent(go.transform, false);
		var fadeCore = coreGo.AddComponent<LineRenderer>();
		ConfigureLineRenderer(fadeCore, coreWidth * 1.35f, sortingOrder + 1, BuildGradient(coreHeadColor, Color.white), ribbonMat);
		fadeCore.positionCount = pts.Count;
		fadeCore.SetPositions(pts.ToArray());

		// Burst of release sparkles at the final tip.
		var burstGo = new GameObject("ReleaseBurst");
		burstGo.transform.position = pts[pts.Count - 1];
		var ps = burstGo.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.25f;
		main.loop = false;
		main.useUnscaledTime = true;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 6.5f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
		main.startColor = new Color(1f, 0.92f, 0.85f, 1f);
		main.stopAction = ParticleSystemStopAction.Destroy;
		var emission = ps.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Circle;
		shape.radius = 0.1f;
		var col = ps.colorOverLifetime;
		col.enabled = true;
		col.color = BuildGradient(new Color(1f, 0.96f, 0.82f, 1f), new Color(1f, 0.2f, 0.82f, 0f));
		var psr = ps.GetComponent<ParticleSystemRenderer>();
		psr.sharedMaterial = mat;
		psr.sortingLayerName = sortingLayerName;
		psr.sortingOrder = sortingOrder + 3;
		ps.Play();

		var runner = go.AddComponent<AfterglowFade>();
		runner.Init(fadeOuter, fadeCore, outerWidth * 1.15f, coreWidth * 1.35f, releaseFadeDuration);
	}

	private class AfterglowFade : MonoBehaviour
	{
		private LineRenderer m_outer, m_core;
		private float m_outerW, m_coreW, m_duration, m_elapsed;

		public void Init(LineRenderer outer, LineRenderer core, float outerW, float coreW, float duration)
		{
			m_outer = outer;
			m_core = core;
			m_outerW = outerW;
			m_coreW = coreW;
			m_duration = Mathf.Max(0.05f, duration);
		}

		private void Update()
		{
			m_elapsed += Time.unscaledDeltaTime;
			float t = Mathf.Clamp01(m_elapsed / m_duration);
			float inv = 1f - t;
			float expand = 1f + t * 0.65f;

			if (m_outer != null)
			{
				m_outer.widthMultiplier = m_outerW * expand * (0.4f + 0.6f * inv);
				m_outer.colorGradient = BuildGradient(new Color(1f, 0.18f, 0.85f, 0f), new Color(1f, 0.72f, 0.98f, inv * 0.9f));
			}
			if (m_core != null)
			{
				m_core.widthMultiplier = m_coreW * (1f + t * 0.35f) * inv;
				m_core.colorGradient = BuildGradient(new Color(1f, 0.85f, 0.98f, inv * 0.5f), new Color(1f, 1f, 1f, inv));
			}

			if (t >= 1f) Destroy(gameObject);
		}
	}

	private static Gradient BuildGradient(Color start, Color end)
	{
		var g = new Gradient();
		g.SetKeys(
			new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
			new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(end.a, 1f) });
		return g;
	}

	private static Material GetRibbonMaterial()
	{
		if (s_ribbonMat != null) return s_ribbonMat;
		const int w = 4;
		const int h = 64;
		var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		for (int y = 0; y < h; y++)
		{
			float v = (y / (float)(h - 1)) * 2f - 1f;
			float falloff = Mathf.Clamp01(1f - Mathf.Abs(v));
			falloff = falloff * falloff;
			for (int x = 0; x < w; x++)
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, falloff));
		}
		tex.Apply();
		Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
		if (s == null) s = Shader.Find("Sprites/Default");
		s_ribbonMat = new Material(s);
		s_ribbonMat.mainTexture = tex;
		return s_ribbonMat;
	}

	private Material GetTrailMaterial()
	{
		if (trailMaterial != null) return trailMaterial;
		if (s_fallbackMat == null)
		{
			Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
			if (s == null) s = Shader.Find("Sprites/Default");
			s_fallbackMat = new Material(s);
		}
		return s_fallbackMat;
	}

	private Sprite GetGlowSprite()
	{
		if (glowSprite != null) return glowSprite;
		if (s_fallbackGlow == null)
		{
			const int size = 32;
			var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
			tex.wrapMode = TextureWrapMode.Clamp;
			float r = (size - 1) * 0.5f;
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
					float a = Mathf.Clamp01(1f - d);
					a = a * a;
					tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
				}
			}
			tex.Apply();
			s_fallbackGlow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		}
		return s_fallbackGlow;
	}
}
