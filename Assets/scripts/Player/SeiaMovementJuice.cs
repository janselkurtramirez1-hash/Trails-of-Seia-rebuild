using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural movement & magic juice layered onto Seia without needing extra Animator clips:
/// - Takeoff stretch & dust puff
/// - Fall-speed-scaled landing squash, dust burst & subtle camera thump
/// - Double-jump expanding air ring
/// - Subtle forward run lean & rhythmic stride bob + footstep puffs
/// - Translucent dash afterimage ghosts
/// - Soft radial glow at the wand tip when aiming, charging, firing, or casting
/// Runs after SeiaRigAim & SeiaRigPoses so it preserves facing flips cleanly.
/// </summary>
[DefaultExecutionOrder(250)]
public class SeiaMovementJuice : MonoBehaviour
{
	[Header("References (auto-found if empty)")]
	[SerializeField] private PlayerController controller;
	[SerializeField] private Rigidbody2D rb;
	[SerializeField] private Transform rigRoot;
	[SerializeField] private SeiaRigAim rigAim;
	[SerializeField] private BeamSkill beam;
	[SerializeField] private SpellCastController spellCast;
	[SerializeField] private Sprite glowSprite;
	[SerializeField] private Material fxMaterial;

	[Header("Squash & Stretch")]
	[SerializeField] private float springSpeed = 16f;
	[SerializeField] private float landShakeMinSpeed = 11f;

	[Header("Run Lean & Bob")]
	[SerializeField] private float runLeanDegrees = 6.5f;
	[SerializeField] private float runBobHeight = 0.06f;
	[SerializeField] private float runBobSpeed = 14f;
	[SerializeField] private float stepDustInterval = 0.22f;

	[Header("Dash Afterimages")]
	[SerializeField] private float ghostInterval = 0.026f;
	[SerializeField] private float ghostLifetime = 0.24f;
	[SerializeField] private Color ghostColor = new Color(0.95f, 0.42f, 0.92f, 0.52f);

	[Header("Staff-Tip Magic Glow")]
	[SerializeField] private Color staffGlowColor = new Color(1f, 0.55f, 0.95f, 0.65f);
	[SerializeField] private float staffGlowIdleScale = 0.35f;
	[SerializeField] private float staffGlowActiveScale = 1.65f;

	public static SeiaMovementJuice Current { get; private set; }

	private bool m_wasGrounded = true;
	private bool m_wasDashing;
	private float m_lastVy;
	private float m_prevAirVy;
	private float m_stepDustTimer;
	private float m_ghostTimer;

	private float m_squashX = 1f;
	private float m_squashY = 1f;
	private float m_leanAngle;
	private float m_bobOffset;

	private Vector3 m_rigBaseAbsScale = Vector3.one;
	private Vector3 m_rigBaseLocalPos;
	private bool m_hasRigBaseline;
	private SpriteRenderer[] m_rigSprites;

	private Transform m_staffGlow;
	private SpriteRenderer m_staffGlowSr;
	private float m_staffGlowBlend;
	private TrailRenderer m_playerTrail;
	private bool m_trailBaseEmitting;

	private static Sprite s_fallbackDisc;
	private static Sprite s_fallbackRing;
	private static Material s_fallbackMat;

	private void Awake()
	{
		Current = this;
		if (controller == null) controller = GetComponent<PlayerController>();
		if (rb == null) rb = GetComponent<Rigidbody2D>();
		if (rigAim == null) rigAim = GetComponentInChildren<SeiaRigAim>(true);
		if (rigRoot == null && rigAim != null) rigRoot = rigAim.transform;
		if (beam == null) beam = GetComponentInChildren<BeamSkill>(true);
		if (spellCast == null) spellCast = GetComponentInChildren<SpellCastController>(true);
		if (controller != null)
		{
			m_playerTrail = controller.GetComponent<TrailRenderer>();
			if (m_playerTrail != null) m_trailBaseEmitting = m_playerTrail.emitting;
		}

		if (rigRoot != null)
		{
			m_rigBaseAbsScale = new Vector3(Mathf.Abs(rigRoot.localScale.x), Mathf.Abs(rigRoot.localScale.y), Mathf.Abs(rigRoot.localScale.z));
			m_rigBaseLocalPos = rigRoot.localPosition;
			m_hasRigBaseline = true;
			m_rigSprites = rigRoot.GetComponentsInChildren<SpriteRenderer>(true);
		}
	}

	private void Start()
	{
		EnsureStaffGlow();
		m_wasGrounded = controller != null && controller.isGrounded;
	}

	private void OnDestroy()
	{
		if (Current == this) Current = null;
	}

	/// <summary>Allows external mechanics like BouncePad to trigger a crisp vertical launch stretch.</summary>
	public void TriggerBounceStretch()
	{
		m_squashX = 0.78f;
		m_squashY = 1.28f;
	}

	private void EnsureStaffGlow()
	{
		if (m_staffGlow != null || rigAim == null || rigAim.StaffTip == null) return;
		var go = new GameObject("StaffTipMagicGlow");
		go.transform.SetParent(rigAim.StaffTip, false);
		go.transform.localPosition = Vector3.zero;
		m_staffGlow = go.transform;
		m_staffGlowSr = go.AddComponent<SpriteRenderer>();
		m_staffGlowSr.sprite = GetGlowSprite();
		m_staffGlowSr.sharedMaterial = GetFxMaterial();
		m_staffGlowSr.sortingLayerName = "Closer Objects";
		m_staffGlowSr.sortingOrder = 2;
		m_staffGlowSr.color = new Color(staffGlowColor.r, staffGlowColor.g, staffGlowColor.b, 0f);
		m_staffGlow.localScale = Vector3.one * staffGlowIdleScale;
	}

	private void LateUpdate()
	{
		if (controller == null || rb == null) return;

		float dt = Time.deltaTime;
		float udt = Time.unscaledDeltaTime;
		bool grounded = controller.isGrounded;
		float vx = rb.linearVelocity.x;
		float vy = rb.linearVelocity.y;

		// 1. Takeoff & double-jump detection.
		if (m_wasGrounded && !grounded && vy > 2.5f)
		{
			m_squashX = 0.84f;
			m_squashY = 1.22f;
			SpawnDustPuff(GetFeetPos(), 6, 1.4f, 0.22f);
		}
		else if (!grounded && m_prevAirVy < 2.5f && vy > 9.5f && !controller.isDashing)
		{
			// Mid-air sudden upward boost (double jump / wall kick / bounce pad).
			m_squashX = 0.80f;
			m_squashY = 1.26f;
			SpawnAirRing(GetFeetPos(), new Color(1f, 0.78f, 0.96f, 0.85f), 0.32f, 2.4f);
		}

		// 2. Landing impact scaled by fall speed!
		if (!m_wasGrounded && grounded)
		{
			float impact = Mathf.Clamp01((-m_lastVy - 2.5f) / 14f);
			if (impact > 0.08f)
			{
				m_squashX = Mathf.Lerp(1.08f, 1.28f, impact);
				m_squashY = Mathf.Lerp(0.92f, 0.70f, impact);
				SpawnDustPuff(GetFeetPos(), Mathf.RoundToInt(Mathf.Lerp(5f, 13f, impact)), Mathf.Lerp(1.2f, 3.2f, impact), Mathf.Lerp(0.20f, 0.36f, impact));
				Sfx.Play("player_land", Mathf.Lerp(0.28f, 0.68f, impact), 0.08f);

				if (-m_lastVy >= landShakeMinSpeed && CameraFollow.Current != null)
					CameraFollow.Current.Shake(Mathf.Lerp(0.06f, 0.14f, impact), 0.10f);
			}
		}

		// 3. Running lean, soft bob & occasional footstep dust puffs.
		bool running = grounded && Mathf.Abs(vx) > 0.6f && !controller.isDashing;
		float targetLean = 0f;
		float targetBob = 0f;
		if (running)
		{
			// Flip-independent lean forward in movement direction (parent Player flips X already).
			targetLean = -runLeanDegrees;
			targetBob = Mathf.Abs(Mathf.Sin(Time.time * runBobSpeed)) * runBobHeight;

			m_stepDustTimer -= dt;
			if (m_stepDustTimer <= 0f)
			{
				m_stepDustTimer = stepDustInterval;
				SpawnDustPuff(GetFeetPos() + new Vector3(0f, 0.06f, 0f), 2, 0.9f, 0.16f);
				Sfx.Play(Sfx.StepSurface, 0.22f, 0.1f);
			}
		}
		else
		{
			m_stepDustTimer = 0.05f;
		}

		// 4. Dash stretch + translucent afterimage ghosts (suppress the Player TrailRenderer while dashing).
		if (controller.isDashing)
		{
			if (!m_wasDashing)
			{
				m_squashX = 1.26f;
				m_squashY = 0.78f;
				m_ghostTimer = 0f;
				if (m_playerTrail != null)
				{
					m_playerTrail.emitting = false;
					m_playerTrail.Clear();
				}
			}

			m_ghostTimer -= dt;
			if (m_ghostTimer <= 0f)
			{
				m_ghostTimer = ghostInterval;
				SpawnDashGhost();
			}
		}
		else if (m_wasDashing && m_playerTrail != null)
		{
			m_playerTrail.emitting = m_trailBaseEmitting;
		}

		// Spring back squash/stretch, lean & bob smoothly.
		float lerpK = 1f - Mathf.Exp(-springSpeed * udt);
		m_squashX = Mathf.Lerp(m_squashX, 1f, lerpK);
		m_squashY = Mathf.Lerp(m_squashY, 1f, lerpK);
		m_leanAngle = Mathf.Lerp(m_leanAngle, targetLean, 1f - Mathf.Exp(-12f * dt));
		m_bobOffset = Mathf.Lerp(m_bobOffset, targetBob, 1f - Mathf.Exp(-18f * dt));

		// Apply cleanly to rigRoot preserving SeiaRigAim flip sign!
		if (rigRoot != null && m_hasRigBaseline)
		{
			float signX = rigRoot.localScale.x < 0f ? -1f : 1f;
			rigRoot.localScale = new Vector3(
				signX * m_rigBaseAbsScale.x * m_squashX,
				m_rigBaseAbsScale.y * m_squashY,
				m_rigBaseAbsScale.z);

			Vector3 lp = rigRoot.localPosition;
			// Only offset bob vertically so SeiaRigAim's horizontal beam kickback isn't overwritten.
			lp.y = m_rigBaseLocalPos.y + m_bobOffset;
			rigRoot.localPosition = lp;
			rigRoot.localRotation = Quaternion.Euler(0f, 0f, m_leanAngle * signX);
		}

		// 5. Staff-tip magic glow halo.
		if (m_staffGlow == null) EnsureStaffGlow();
		if (m_staffGlow != null && m_staffGlowSr != null)
		{
			bool activeMagic = (rigAim != null && rigAim.IsAiming)
				|| (beam != null && beam.IsActive)
				|| (spellCast != null && spellCast.IsDrawing)
				|| controller.isCasting;
			float targetBlend = (beam != null && beam.IsFiring) ? 1.35f : (activeMagic ? 1f : 0f);
			m_staffGlowBlend = Mathf.MoveTowards(m_staffGlowBlend, targetBlend, udt * 6f);
			float pulse = 1f + 0.16f * Mathf.Sin(Time.unscaledTime * (activeMagic ? 14f : 4f));
			float s = Mathf.Lerp(staffGlowIdleScale, staffGlowActiveScale, Mathf.Clamp01(m_staffGlowBlend)) * pulse;
			if (m_staffGlowBlend > 1f) s *= 1.25f;
			m_staffGlow.localScale = Vector3.one * s;
			m_staffGlowSr.color = new Color(
				staffGlowColor.r, staffGlowColor.g, staffGlowColor.b,
				staffGlowColor.a * Mathf.Clamp01(m_staffGlowBlend * 0.9f + 0.18f));
		}

		m_prevAirVy = grounded ? 0f : vy;
		m_lastVy = vy;
		m_wasGrounded = grounded;
		m_wasDashing = controller.isDashing;
	}

	private Vector3 GetFeetPos()
	{
		if (controller != null && controller.GroundCheck != null)
			return controller.GroundCheck.position;
		return transform.position + Vector3.down * 0.8f;
	}

	private void SpawnDashGhost()
	{
		if (m_rigSprites == null || m_rigSprites.Length == 0) return;

		var root = new GameObject("SeiaDashGhost");
		root.transform.position = transform.position;
		var list = new List<SpriteRenderer>();

		for (int i = 0; i < m_rigSprites.Length; i++)
		{
			SpriteRenderer src = m_rigSprites[i];
			if (src == null || !src.enabled || src.sprite == null) continue;

			var go = new GameObject(src.name);
			go.transform.SetParent(root.transform, true);
			go.transform.position = src.transform.position;
			go.transform.rotation = src.transform.rotation;
			go.transform.localScale = src.transform.lossyScale;

			var sr = go.AddComponent<SpriteRenderer>();
			sr.sprite = src.sprite;
			sr.sharedMaterial = GetFxMaterial();
			sr.flipX = src.flipX;
			sr.flipY = src.flipY;
			sr.color = ghostColor;
			sr.sortingLayerName = src.sortingLayerName;
			sr.sortingOrder = Mathf.Max(-10, src.sortingOrder - 4);
			list.Add(sr);
		}

		root.AddComponent<GhostFade>().Init(list, ghostColor, ghostLifetime);
	}

	private void SpawnDustPuff(Vector3 pos, int count, float maxSpeed, float size)
	{
		var go = new GameObject("SeiaDustPuff");
		go.transform.position = pos;
		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.duration = 0.25f;
		main.loop = false;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(maxSpeed * 0.35f, maxSpeed);
		main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.25f);
		main.gravityModifier = -0.05f;
		main.startColor = new Color(0.95f, 0.86f, 0.94f, 0.65f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.stopAction = ParticleSystemStopAction.Destroy;

		var emission = ps.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.scale = new Vector3(0.55f, 0.08f, 0.05f);

		var sz = ps.sizeOverLifetime;
		sz.enabled = true;
		sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

		var col = ps.colorOverLifetime;
		col.enabled = true;
		var g = new Gradient();
		g.SetKeys(
			new[] { new GradientColorKey(new Color(1f, 0.92f, 0.98f), 0f), new GradientColorKey(new Color(0.75f, 0.56f, 0.85f), 1f) },
			new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
		col.color = g;

		var r = ps.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = GetFxMaterial();
		r.sortingLayerName = "Closer Objects";
		r.sortingOrder = 1;

		ps.Play();
	}

	private void SpawnAirRing(Vector3 pos, Color color, float duration, float endScaleX)
	{
		var go = new GameObject("DoubleJumpRing");
		go.transform.position = pos;
		go.transform.localScale = new Vector3(0.6f, 0.25f, 1f);
		var sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = GetRingSprite();
		sr.sharedMaterial = GetFxMaterial();
		sr.sortingLayerName = "Closer Objects";
		sr.sortingOrder = 3;
		sr.color = color;
		go.AddComponent<RingExpandFade>().Init(duration, new Vector3(endScaleX, endScaleX * 0.34f, 1f));
	}

	private class GhostFade : MonoBehaviour
	{
		private List<SpriteRenderer> m_srs;
		private Color m_start;
		private float m_dur, m_t;

		public void Init(List<SpriteRenderer> srs, Color c, float duration)
		{
			m_srs = srs;
			m_start = c;
			m_dur = Mathf.Max(0.05f, duration);
		}

		private void Update()
		{
			m_t += Time.deltaTime;
			float u = Mathf.Clamp01(m_t / m_dur);
			float a = m_start.a * (1f - u) * (1f - u);
			for (int i = 0; i < m_srs.Count; i++)
			{
				if (m_srs[i] == null) continue;
				Color c = m_start;
				c.a = a;
				m_srs[i].color = c;
			}
			if (u >= 1f) Destroy(gameObject);
		}
	}

	private class RingExpandFade : MonoBehaviour
	{
		private float m_dur, m_t;
		private Vector3 m_s0, m_s1;
		private SpriteRenderer m_sr;
		private Color m_c0;

		public void Init(float duration, Vector3 endScale)
		{
			m_dur = duration;
			m_s0 = transform.localScale;
			m_s1 = endScale;
			m_sr = GetComponent<SpriteRenderer>();
			m_c0 = m_sr.color;
		}

		private void Update()
		{
			m_t += Time.deltaTime;
			float u = Mathf.Clamp01(m_t / m_dur);
			float ease = 1f - (1f - u) * (1f - u);
			transform.localScale = Vector3.Lerp(m_s0, m_s1, ease);
			Color c = m_c0;
			c.a = m_c0.a * (1f - u);
			m_sr.color = c;
			if (u >= 1f) Destroy(gameObject);
		}
	}

	private Material GetFxMaterial()
	{
		if (fxMaterial != null) return fxMaterial;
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
		if (s_fallbackDisc == null)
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
			s_fallbackDisc = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		}
		return s_fallbackDisc;
	}

	private static Sprite GetRingSprite()
	{
		if (s_fallbackRing != null) return s_fallbackRing;
		const int size = 64;
		var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		float r = (size - 1) * 0.5f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
				float band = 1f - Mathf.Clamp01(Mathf.Abs(d - 0.78f) / 0.16f);
				float a = band * band;
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
			}
		}
		tex.Apply();
		s_fallbackRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		return s_fallbackRing;
	}
}
