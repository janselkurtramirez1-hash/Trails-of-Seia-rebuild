using System.Collections;
using UnityEngine;

/// <summary>
/// Dead Cells-style elevator/summon animation for floating and moving platforms.
/// Starts hidden below the gap, launches upward with accelerating momentum, overshoots slightly,
/// springs into place with squash-and-stretch, impact flash, shockwave ring, sideways dust/spark burst,
/// and camera shake. If paired with a MovingPlatform, hands off seamlessly once settled.
/// </summary>
public class PlatformSummonPlatform : MonoBehaviour
{
	public enum SummonState
	{
		Dormant,
		Anticipating,
		Rising,
		Settling,
		Active
	}

	[Header("Dormant & Launch")]
	[Tooltip("If true, the platform starts hidden below the gap until Summon() is called.")]
	[SerializeField] private bool startsDormant = true;
	[Tooltip("Distance below the target position the platform rockets up from.")]
	[SerializeField] private float sinkDistance = 14f;
	[SerializeField] private float anticipationDuration = 0.14f;
	[SerializeField] private float initialSpeed = 4f;
	[Tooltip("Upward acceleration in units/sec^2 (Dead Cells elevator punch).")]
	[SerializeField] private float acceleration = 105f;
	[SerializeField] private float maxSpeed = 54f;

	[Header("Arrival Impact")]
	[Tooltip("How far past the target Y the platform overshoots on arrival before springing back.")]
	[SerializeField] private float overshootAmount = 0.65f;
	[SerializeField] private float settleDuration = 0.36f;
	[SerializeField] private Vector2 impactSquash = new Vector2(1.16f, 0.76f);
	[SerializeField] private Color impactFlashColor = new Color(1f, 0.94f, 0.78f, 1f);
	[SerializeField] private float flashDuration = 0.24f;
	[SerializeField] private float shakeMagnitude = 0.18f;
	[SerializeField] private float shakeDuration = 0.16f;

	[Header("Post-Arrival Hover (static platforms only)")]
	[SerializeField] private bool hoverAfterArrival = true;
	[SerializeField] private float hoverAmplitude = 0.06f;
	[SerializeField] private float hoverSpeed = 2.1f;

	[Header("Visual / VFX Assets (optional)")]
	[SerializeField] private Sprite glowSprite;
	[SerializeField] private Material glowMaterial;
	[SerializeField] private Color runeAccentColor = new Color(0.98f, 0.76f, 0.92f, 1f);
	[SerializeField] private float movingPlatformStartPause = 0.45f;

	public SummonState State { get; private set; } = SummonState.Active;
	public Vector3 TargetPosition => m_hasInitialized ? m_targetPos : transform.position;
	public bool IsSummonedOrMoving => State != SummonState.Dormant;

	private Vector3 m_targetPos;
	private Transform m_visual;
	private Vector3 m_visualHomeLocalPos;
	private Vector3 m_visualHomeLocalScale = Vector3.one;
	private SpriteRenderer[] m_sprites;
	private Color[] m_baseColors;
	private Collider2D[] m_colliders;
	private MovingPlatform m_movingPlatform;
	private TimedPlatform m_timedPlatform;
	private CrumblingPlatform m_crumblingPlatform;
	private BouncePad m_bouncePad;
	private Rigidbody2D m_rb;
	private bool m_hasInitialized;
	private Coroutine m_summonRoutine;
	private float m_hoverPhase;
	private float m_hoverBlend;
	private float m_platformWidth = 3.2f;
	private float m_platformTopOffset = 0f;
	private float m_platformBottomOffset = -0.5f;

	private static Sprite s_fallbackDiscSprite;
	private static Material s_fallbackParticleMat;

	private void Awake()
	{
		InitializeIfNeeded();

		if (startsDormant)
			SetDormantState();
		else
			State = SummonState.Active;
	}

	private void InitializeIfNeeded()
	{
		if (m_hasInitialized) return;
		m_hasInitialized = true;

		m_targetPos = transform.position;
		m_hoverPhase = Random.Range(0f, Mathf.PI * 2f);
		m_movingPlatform = GetComponent<MovingPlatform>();
		m_timedPlatform = GetComponent<TimedPlatform>();
		m_crumblingPlatform = GetComponent<CrumblingPlatform>();
		m_bouncePad = GetComponent<BouncePad>();
		m_rb = GetComponent<Rigidbody2D>();
		m_colliders = GetComponentsInChildren<Collider2D>(true);
		m_sprites = GetComponentsInChildren<SpriteRenderer>(true);

		m_baseColors = new Color[m_sprites.Length];
		for (int i = 0; i < m_sprites.Length; i++)
			m_baseColors[i] = m_sprites[i].color;

		m_visual = transform.Find("Visual");
		if (m_visual == null && m_sprites.Length > 0)
			m_visual = m_sprites[0].transform;
		if (m_visual != null)
		{
			m_visualHomeLocalPos = m_visual.localPosition;
			m_visualHomeLocalScale = m_visual.localScale;
		}

		if (m_colliders.Length > 0)
		{
			Bounds b = m_colliders[0].bounds;
			m_platformWidth = Mathf.Max(1.5f, b.size.x);
			m_platformTopOffset = b.max.y - m_targetPos.y;
			m_platformBottomOffset = b.min.y - m_targetPos.y;
		}

		if (m_movingPlatform != null && startsDormant)
		{
			m_movingPlatform.SetOriginPosition(m_targetPos);
			m_movingPlatform.SetDormant(true);
		}
		if (m_timedPlatform != null && startsDormant)
		{
			m_timedPlatform.SetDormant(true);
		}
		if (m_crumblingPlatform != null)
		{
			m_crumblingPlatform.SetHomePosition(m_targetPos);
		}
	}

	private void SetDormantState()
	{
		State = SummonState.Dormant;
		m_hoverBlend = 0f;

		if (m_movingPlatform != null)
		{
			m_movingPlatform.SetOriginPosition(m_targetPos);
			m_movingPlatform.SetDormant(true);
		}
		if (m_timedPlatform != null)
		{
			m_timedPlatform.SetDormant(true);
		}
		if (m_crumblingPlatform != null)
		{
			m_crumblingPlatform.SetHomePosition(m_targetPos);
		}

		SetCollidersEnabled(false);
		SetSpritesVisible(false);
		SetPositionImmediate(m_targetPos + Vector3.down * sinkDistance);
	}

	public void Summon(float delay = 0f)
	{
		InitializeIfNeeded();
		if (State != SummonState.Dormant) return;

		if (m_summonRoutine != null)
			StopCoroutine(m_summonRoutine);
		m_summonRoutine = StartCoroutine(SummonSequence(Mathf.Max(0f, delay)));
	}

	private IEnumerator SummonSequence(float delay)
	{
		if (delay > 0f)
			yield return new WaitForSeconds(delay);

		// 1. Anticipation: rising energy plume signals where the platform will slam up.
		State = SummonState.Anticipating;
		SpawnTelegraphBurst();
		Sfx.Play("magic_cast", 0.35f, 0.1f);

		if (anticipationDuration > 0f)
			yield return new WaitForSeconds(anticipationDuration);

		// 2. Dead Cells elevator launch: accelerates sharply from deep below.
		State = SummonState.Rising;
		Vector3 startPos = m_targetPos + Vector3.down * sinkDistance;
		SetPositionImmediate(startPos);
		SetSpritesVisible(true);
		SetSpriteTint(impactFlashColor, 0.65f);

		// Slight vertical stretch while rocketing upward.
		if (m_visual != null && m_visual != transform)
			m_visual.localScale = new Vector3(m_visualHomeLocalScale.x * 0.90f, m_visualHomeLocalScale.y * 1.18f, m_visualHomeLocalScale.z);

		GameObject trailObj = SpawnRisingTrail();

		float currentY = startPos.y;
		float targetY = m_targetPos.y;
		float speed = initialSpeed;
		bool colliderTurnedOn = false;

		while (currentY < targetY)
		{
			float dt = Time.deltaTime;
			speed = Mathf.Min(maxSpeed, speed + acceleration * dt);
			currentY += speed * dt;

			if (!colliderTurnedOn && currentY >= targetY - 1.2f)
			{
				colliderTurnedOn = true;
				SetCollidersEnabled(true);
			}

			if (currentY >= targetY)
			{
				currentY = targetY;
				SetPositionImmediate(m_targetPos);
				break;
			}

			SetPositionImmediate(new Vector3(m_targetPos.x, currentY, m_targetPos.z));

			// Gradually shift from bright rising glow to crisp color as it rockets up.
			float p = Mathf.Clamp01((currentY - startPos.y) / Mathf.Max(0.01f, sinkDistance));
			SetSpriteTint(impactFlashColor, Mathf.Lerp(0.5f, 0.18f, p));
			yield return null;
		}

		if (!colliderTurnedOn)
			SetCollidersEnabled(true);

		StopAndCleanupTrail(trailObj);

		// 3. Heavy arrival impact!
		State = SummonState.Settling;
		SpawnImpactVfx();
		if (CameraFollow.Current != null && shakeMagnitude > 0f && shakeDuration > 0f)
			CameraFollow.Current.Shake(shakeMagnitude, shakeDuration);
		Sfx.Play("shockwave_slam", 0.45f, 0.08f);

		// Overshoot + damped spring settle + squash-and-stretch + flash fade.
		float elapsed = 0f;
		float total = Mathf.Max(0.05f, settleDuration);
		while (elapsed < total)
		{
			elapsed += Time.deltaTime;
			float u = Mathf.Clamp01(elapsed / total);

			// Damped bounce: slams past target upward, rebounds slightly below, then locks cleanly to 0.
			float yOffset = Mathf.Sin(u * Mathf.PI * 2.5f) * Mathf.Exp(-u * 3.0f) * (1f - u) * overshootAmount * 1.9f;
			SetPositionImmediate(new Vector3(m_targetPos.x, m_targetPos.y + yOffset, m_targetPos.z));

			// Squash & stretch recovery on Visual child only (keeps physics bounds stable).
			if (m_visual != null && m_visual != transform)
			{
				float sq = Mathf.Cos(u * Mathf.PI * 1.8f) * Mathf.Exp(-u * 3.6f) * (1f - u);
				float sx = Mathf.Lerp(1f, impactSquash.x, sq);
				float sy = Mathf.Lerp(1f, impactSquash.y, sq);
				if (sq < 0f)
				{
					float stretch = -sq;
					sx = Mathf.Lerp(1f, 0.94f, stretch);
					sy = Mathf.Lerp(1f, 1.09f, stretch);
				}
				m_visual.localScale = new Vector3(m_visualHomeLocalScale.x * sx, m_visualHomeLocalScale.y * sy, m_visualHomeLocalScale.z);
			}

			// Flash fade.
			float flashT = flashDuration > 0f ? Mathf.Clamp01(1f - elapsed / flashDuration) : 0f;
			SetSpriteTint(impactFlashColor, flashT * flashT);

			yield return null;
		}

		// Lock exact resting transform and visuals.
		SetPositionImmediate(m_targetPos);
		RestoreBaseColors();
		if (m_visual != null && m_visual != transform)
			m_visual.localScale = m_visualHomeLocalScale;

		State = SummonState.Active;
		m_summonRoutine = null;

		if (m_movingPlatform != null)
		{
			m_movingPlatform.SetOriginPosition(m_targetPos);
			m_movingPlatform.ActivateMovement(movingPlatformStartPause);
		}
		if (m_timedPlatform != null)
		{
			m_timedPlatform.Activate();
		}
		if (m_crumblingPlatform != null)
		{
			m_crumblingPlatform.SetHomePosition(m_targetPos);
		}
	}

	private void Update()
	{
		if (State != SummonState.Active || !hoverAfterArrival || m_movingPlatform != null || m_crumblingPlatform != null || m_bouncePad != null) return;
		if (m_visual == null || m_visual == transform) return;

		m_hoverBlend = Mathf.MoveTowards(m_hoverBlend, 1f, Time.deltaTime * 2f);
		float offset = Mathf.Sin(Time.time * hoverSpeed + m_hoverPhase) * hoverAmplitude * m_hoverBlend;
		m_visual.localPosition = m_visualHomeLocalPos + Vector3.up * offset;
	}

	private void SetPositionImmediate(Vector3 pos)
	{
		transform.position = pos;
		if (m_rb != null)
			m_rb.position = pos;
	}

	private void SetCollidersEnabled(bool enabledState)
	{
		if (m_colliders == null) return;
		for (int i = 0; i < m_colliders.Length; i++)
			if (m_colliders[i] != null) m_colliders[i].enabled = enabledState;
	}

	private void SetSpritesVisible(bool visible)
	{
		if (m_sprites == null) return;
		for (int i = 0; i < m_sprites.Length; i++)
			if (m_sprites[i] != null) m_sprites[i].enabled = visible;
	}

	private void SetSpriteTint(Color targetTint, float amount)
	{
		if (m_sprites == null) return;
		amount = Mathf.Clamp01(amount);
		for (int i = 0; i < m_sprites.Length; i++)
		{
			if (m_sprites[i] == null) continue;
			Color c = Color.Lerp(m_baseColors[i], targetTint, amount);
			c.a = m_baseColors[i].a;
			m_sprites[i].color = c;
		}
	}

	private void RestoreBaseColors()
	{
		if (m_sprites == null) return;
		for (int i = 0; i < m_sprites.Length; i++)
			if (m_sprites[i] != null) m_sprites[i].color = m_baseColors[i];
	}

	private Material GetParticleMaterial()
	{
		if (glowMaterial != null) return glowMaterial;
		if (s_fallbackParticleMat == null)
		{
			Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
			if (s == null) s = Shader.Find("Sprites/Default");
			s_fallbackParticleMat = new Material(s);
		}
		return s_fallbackParticleMat;
	}

	private Sprite GetGlowSprite()
	{
		if (glowSprite != null) return glowSprite;
		if (s_fallbackDiscSprite == null)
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
			s_fallbackDiscSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		}
		return s_fallbackDiscSprite;
	}

	private void SpawnTelegraphBurst()
	{
		Vector3 basePos = new Vector3(m_targetPos.x, m_targetPos.y - 4.5f, m_targetPos.z);

		// Rising shimmer beam / vertical rune streak where the platform emerges.
		var beamGo = new GameObject("SummonTelegraph");
		beamGo.transform.position = new Vector3(m_targetPos.x, m_targetPos.y - 3.5f, 0f);
		var sr = beamGo.AddComponent<SpriteRenderer>();
		sr.sprite = GetGlowSprite();
		sr.sharedMaterial = GetParticleMaterial();
		sr.sortingLayerName = "Closer Objects";
		sr.sortingOrder = 1;
		sr.color = new Color(runeAccentColor.r, runeAccentColor.g, runeAccentColor.b, 0.45f);
		beamGo.transform.localScale = new Vector3(m_platformWidth * 0.7f, 10f, 1f);
		beamGo.AddComponent<QuickFadeScale>().Init(0.42f, new Vector3(m_platformWidth * 0.25f, 13f, 1f), new Color(runeAccentColor.r, runeAccentColor.g, runeAccentColor.b, 0f));

		// Upward rising motes.
		var psGo = new GameObject("SummonTelegraphMotes");
		psGo.transform.position = basePos;
		var ps = psGo.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.35f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.5f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 18f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
		main.startColor = new Color(runeAccentColor.r, runeAccentColor.g, runeAccentColor.b, 0.9f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;

		var emission = ps.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.scale = new Vector3(m_platformWidth * 0.85f, 0.5f, 0.1f);
		shape.rotation = new Vector3(-90f, 0f, 0f);

		var col = ps.colorOverLifetime;
		col.enabled = true;
		var grad = new Gradient();
		grad.SetKeys(
			new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(runeAccentColor, 1f) },
			new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = grad;

		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetParticleMaterial();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 2;

		ps.Play();
	}

	private GameObject SpawnRisingTrail()
	{
		var go = new GameObject("SummonRiseTrail");
		go.transform.SetParent(transform, false);
		go.transform.localPosition = new Vector3(0f, m_platformBottomOffset, 0f);

		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.loop = true;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
		main.startColor = new Color(1f, 0.88f, 0.96f, 0.8f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;

		var emission = ps.emission;
		emission.rateOverTime = 55f;

		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.scale = new Vector3(m_platformWidth * 0.9f, 0.15f, 0.1f);

		var size = ps.sizeOverLifetime;
		size.enabled = true;
		size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

		var col = ps.colorOverLifetime;
		col.enabled = true;
		var grad = new Gradient();
		grad.SetKeys(
			new[] { new GradientColorKey(impactFlashColor, 0f), new GradientColorKey(runeAccentColor, 1f) },
			new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = grad;

		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetParticleMaterial();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 1;

		ps.Play();
		return go;
	}

	private void StopAndCleanupTrail(GameObject trailObj)
	{
		if (trailObj == null) return;
		trailObj.transform.SetParent(null, true);
		var ps = trailObj.GetComponent<ParticleSystem>();
		if (ps != null)
		{
			ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
			Destroy(trailObj, 0.7f);
		}
		else
		{
			Destroy(trailObj);
		}
	}

	private void SpawnImpactVfx()
	{
		// 1. Expanding horizontal shockwave ring across the arrival position.
		var ring = new GameObject("SummonImpactRing");
		ring.transform.position = new Vector3(m_targetPos.x, m_targetPos.y + m_platformTopOffset * 0.5f, 0f);
		var sr = ring.AddComponent<SpriteRenderer>();
		sr.sprite = GetGlowSprite();
		sr.sharedMaterial = GetParticleMaterial();
		sr.sortingLayerName = "Closer Objects";
		sr.sortingOrder = 4;
		sr.color = new Color(impactFlashColor.r, impactFlashColor.g, impactFlashColor.b, 0.9f);
		ring.transform.localScale = new Vector3(m_platformWidth * 1.15f, 0.7f, 1f);
		ring.AddComponent<QuickFadeScale>().Init(0.30f, new Vector3(m_platformWidth * 3.1f, 1.9f, 1f), new Color(runeAccentColor.r, runeAccentColor.g, runeAccentColor.b, 0f));

		// 2. Sideways dust & spark blast (left and right from both edges of the platform).
		SpawnSideBurst(-1f);
		SpawnSideBurst(1f);

		// 3. Upward golden spark scatter.
		var spGo = new GameObject("SummonImpactSparks");
		spGo.transform.position = new Vector3(m_targetPos.x, m_targetPos.y + m_platformTopOffset, 0f);
		var ps = spGo.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.25f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
		main.gravityModifier = 0.8f;
		main.startColor = impactFlashColor;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;

		var emission = ps.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.scale = new Vector3(m_platformWidth * 0.95f, 0.2f, 0.1f);
		shape.rotation = new Vector3(-90f, 0f, 0f);

		var col = ps.colorOverLifetime;
		col.enabled = true;
		var grad = new Gradient();
		grad.SetKeys(
			new[] { new GradientColorKey(impactFlashColor, 0f), new GradientColorKey(runeAccentColor, 1f) },
			new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = grad;

		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetParticleMaterial();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 5;

		ps.Play();
	}

	private void SpawnSideBurst(float dirX)
	{
		var go = new GameObject(dirX < 0f ? "SummonDustLeft" : "SummonDustRight");
		go.transform.position = new Vector3(m_targetPos.x + dirX * (m_platformWidth * 0.45f), m_targetPos.y + m_platformBottomOffset * 0.4f, 0f);
		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.25f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10.5f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
		main.gravityModifier = 0.12f;
		main.startColor = new Color(0.95f, 0.86f, 0.92f, 0.72f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;

		var emission = ps.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Cone;
		shape.angle = 26f;
		shape.radius = 0.15f;
		shape.rotation = new Vector3(0f, dirX > 0f ? 90f : -90f, 0f);

		var size = ps.sizeOverLifetime;
		size.enabled = true;
		size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.9f, 1f, 0f));

		var col = ps.colorOverLifetime;
		col.enabled = true;
		var grad = new Gradient();
		grad.SetKeys(
			new[] { new GradientColorKey(impactFlashColor, 0f), new GradientColorKey(new Color(0.75f, 0.55f, 0.82f), 1f) },
			new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = grad;

		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetParticleMaterial();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 4;

		ps.Play();
	}

	private class QuickFadeScale : MonoBehaviour
	{
		private float m_duration;
		private float m_elapsed;
		private Vector3 m_startScale;
		private Vector3 m_endScale;
		private Color m_startColor;
		private Color m_endColor;
		private SpriteRenderer m_sr;

		public void Init(float duration, Vector3 endScale, Color endColor)
		{
			m_duration = Mathf.Max(0.05f, duration);
			m_startScale = transform.localScale;
			m_endScale = endScale;
			m_sr = GetComponent<SpriteRenderer>();
			m_startColor = m_sr != null ? m_sr.color : Color.white;
			m_endColor = endColor;
		}

		private void Update()
		{
			m_elapsed += Time.deltaTime;
			float t = Mathf.Clamp01(m_elapsed / m_duration);
			float ease = 1f - (1f - t) * (1f - t);
			transform.localScale = Vector3.Lerp(m_startScale, m_endScale, ease);
			if (m_sr != null)
				m_sr.color = Color.Lerp(m_startColor, m_endColor, t);
			if (t >= 1f) Destroy(gameObject);
		}
	}
}
