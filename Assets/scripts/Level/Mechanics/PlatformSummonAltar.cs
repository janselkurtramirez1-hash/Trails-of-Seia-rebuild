using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Edge-of-gap rune altar. When the player stands nearby, shows a floating [E] prompt.
/// Pressing E opens PlatformSummonOverlay; completing the rune drawing summons all linked
/// PlatformSummonPlatform objects in a staggered Dead Cells-style cascade from below.
/// </summary>
public class PlatformSummonAltar : MonoBehaviour
{
	[Header("Linked Platforms")]
	[SerializeField] private PlatformSummonPlatform[] targets;
	[SerializeField] private float staggerDelay = 0.11f;

	[Header("Drawing Prompt")]
	[SerializeField] private SummonGuideShape guideShape = SummonGuideShape.BridgeArc;
	[SerializeField] private string overlayTitle = "DRAW THE BRIDGE RUNE";
	[SerializeField] private float interactRadius = 2.6f;
	[SerializeField] private KeyCode interactKey = KeyCode.E;
	[SerializeField] private string playerTag = "Player";

	[Header("Visuals")]
	[SerializeField] private Sprite glowSprite;
	[SerializeField] private Material glowMaterial;
	[SerializeField] private Color idleRuneColor = new Color(0.95f, 0.72f, 1f, 1f);
	[SerializeField] private Color activatedRuneColor = new Color(1f, 0.90f, 0.52f, 1f);
	[SerializeField] private bool showGhostAnchors = true;

	private bool m_activated;
	private bool m_playerInRange;
	private Transform m_player;
	private Transform m_crystal;
	private SpriteRenderer m_crystalSr;
	private SpriteRenderer m_auraSr;
	private Transform m_promptRoot;
	private TextMesh m_promptText;
	private SpriteRenderer m_promptBg;
	private float m_promptAlpha;
	private Vector3 m_crystalBaseLocalPos;
	private readonly List<SpriteRenderer> m_ghostAnchors = new List<SpriteRenderer>();

	private void Awake()
	{
		BuildVisualsIfMissing();
		if (showGhostAnchors)
			BuildGhostAnchors();
	}

	private void BuildVisualsIfMissing()
	{
		m_crystal = transform.Find("RuneCrystal");
		if (m_crystal == null)
		{
			Material mat = glowMaterial != null ? glowMaterial : GetFallbackUnlitMaterial();
			Sprite disc = glowSprite != null ? glowSprite : GetFallbackDisc();

			// Carved stone pedestal base.
			var baseObj = new GameObject("PedestalBase");
			baseObj.transform.SetParent(transform, false);
			baseObj.transform.localPosition = new Vector3(0f, 0.35f, 0f);
			baseObj.transform.localScale = new Vector3(0.9f, 0.7f, 1f);
			var baseSr = baseObj.AddComponent<SpriteRenderer>();
			baseSr.sprite = GetWhiteSquare();
			baseSr.sharedMaterial = mat;
			baseSr.color = new Color(0.24f, 0.16f, 0.30f, 1f);
			baseSr.sortingLayerName = "Closer Objects";
			baseSr.sortingOrder = 0;

			// Top stone cap.
			var capObj = new GameObject("PedestalCap");
			capObj.transform.SetParent(transform, false);
			capObj.transform.localPosition = new Vector3(0f, 0.78f, 0f);
			capObj.transform.localScale = new Vector3(1.18f, 0.22f, 1f);
			var capSr = capObj.AddComponent<SpriteRenderer>();
			capSr.sprite = GetWhiteSquare();
			capSr.sharedMaterial = mat;
			capSr.color = new Color(0.36f, 0.24f, 0.42f, 1f);
			capSr.sortingLayerName = "Closer Objects";
			capSr.sortingOrder = 1;

			// Soft glowing aura behind floating rune crystal.
			var auraObj = new GameObject("RuneAura");
			auraObj.transform.SetParent(transform, false);
			auraObj.transform.localPosition = new Vector3(0f, 1.55f, 0f);
			auraObj.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
			m_auraSr = auraObj.AddComponent<SpriteRenderer>();
			m_auraSr.sprite = disc;
			m_auraSr.sharedMaterial = mat;
			m_auraSr.color = new Color(idleRuneColor.r, idleRuneColor.g, idleRuneColor.b, 0.48f);
			m_auraSr.sortingLayerName = "Closer Objects";
			m_auraSr.sortingOrder = 2;

			// Floating glowing diamond crystal.
			var crystalObj = new GameObject("RuneCrystal");
			crystalObj.transform.SetParent(transform, false);
			crystalObj.transform.localPosition = new Vector3(0f, 1.55f, 0f);
			crystalObj.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
			crystalObj.transform.localScale = new Vector3(0.46f, 0.46f, 1f);
			m_crystalSr = crystalObj.AddComponent<SpriteRenderer>();
			m_crystalSr.sprite = GetWhiteSquare();
			m_crystalSr.sharedMaterial = mat;
			m_crystalSr.color = idleRuneColor;
			m_crystalSr.sortingLayerName = "Closer Objects";
			m_crystalSr.sortingOrder = 3;
			m_crystal = crystalObj.transform;
		}
		else
		{
			m_crystalSr = m_crystal.GetComponent<SpriteRenderer>();
			var aura = transform.Find("RuneAura");
			if (aura != null) m_auraSr = aura.GetComponent<SpriteRenderer>();
		}

		m_crystalBaseLocalPos = m_crystal != null ? m_crystal.localPosition : new Vector3(0f, 1.55f, 0f);

		// World-space floating [E] badge.
		var promptObj = new GameObject("InteractPrompt");
		promptObj.transform.SetParent(transform, false);
		promptObj.transform.localPosition = new Vector3(0f, 3.05f, 0f);
		m_promptRoot = promptObj.transform;

		var bgObj = new GameObject("Bg");
		bgObj.transform.SetParent(m_promptRoot, false);
		bgObj.transform.localScale = new Vector3(1.9f, 0.68f, 1f);
		m_promptBg = bgObj.AddComponent<SpriteRenderer>();
		m_promptBg.sprite = GetWhiteSquare();
		m_promptBg.sharedMaterial = GetFallbackUnlitMaterial();
		m_promptBg.color = new Color(0.08f, 0.04f, 0.16f, 0f);
		m_promptBg.sortingLayerName = "UI";
		m_promptBg.sortingOrder = 10;

		var txtObj = new GameObject("Label");
		txtObj.transform.SetParent(m_promptRoot, false);
		txtObj.transform.localPosition = new Vector3(0f, 0f, -0.01f);
		m_promptText = txtObj.AddComponent<TextMesh>();
		m_promptText.text = "[E] DRAW";
		m_promptText.anchor = TextAnchor.MiddleCenter;
		m_promptText.alignment = TextAlignment.Center;
		m_promptText.characterSize = 0.14f;
		m_promptText.fontSize = 32;
		m_promptText.color = new Color(1f, 0.92f, 0.60f, 0f);
		m_promptText.fontStyle = FontStyle.Bold;
		var txtRenderer = txtObj.GetComponent<MeshRenderer>();
		txtRenderer.sortingLayerName = "UI";
		txtRenderer.sortingOrder = 11;
	}

	private void BuildGhostAnchors()
	{
		if (targets == null) return;
		Material mat = glowMaterial != null ? glowMaterial : GetFallbackUnlitMaterial();
		Sprite disc = glowSprite != null ? glowSprite : GetFallbackDisc();

		for (int i = 0; i < targets.Length; i++)
		{
			if (targets[i] == null) continue;
			var dot = new GameObject("GhostAnchor_" + i);
			dot.transform.position = targets[i].TargetPosition + Vector3.down * 0.25f;
			dot.transform.localScale = new Vector3(1.55f, 0.52f, 1f);
			var sr = dot.AddComponent<SpriteRenderer>();
			sr.sprite = disc;
			sr.sharedMaterial = mat;
			sr.color = new Color(1f, 0.90f, 0.65f, 0.55f);
			sr.sortingLayerName = "Closer Objects";
			sr.sortingOrder = 0;
			m_ghostAnchors.Add(sr);
		}
	}

	private void Update()
	{
		// Gentle floating crystal & aura pulse.
		if (m_crystal != null)
		{
			float bob = Mathf.Sin(Time.time * (m_activated ? 3.2f : 2.2f)) * 0.12f;
			m_crystal.localPosition = m_crystalBaseLocalPos + Vector3.up * bob;
			if (!m_activated)
				m_crystal.localRotation = Quaternion.Euler(0f, 0f, 45f + Mathf.Sin(Time.time * 1.4f) * 8f);
		}

		if (m_auraSr != null)
		{
			Color baseCol = m_activated ? activatedRuneColor : idleRuneColor;
			float pulse = m_activated ? 0.55f + 0.15f * Mathf.Sin(Time.time * 4f) : 0.35f + 0.15f * Mathf.Sin(Time.time * 2.5f);
			m_auraSr.color = new Color(baseCol.r, baseCol.g, baseCol.b, pulse);
			m_auraSr.transform.localScale = Vector3.one * (m_activated ? 2.5f : 2.0f + 0.25f * Mathf.Sin(Time.time * 2.5f));
		}

		// Subtle shimmer on dormant ghost anchors in the gap.
		float ghostTarget = m_activated ? 0f : 0.45f + 0.22f * Mathf.Sin(Time.time * 3.0f);
		for (int i = 0; i < m_ghostAnchors.Count; i++)
		{
			var sr = m_ghostAnchors[i];
			if (sr == null) continue;
			Color c = sr.color;
			c.a = Mathf.MoveTowards(c.a, m_activated ? 0f : ghostTarget, Time.deltaTime * (m_activated ? 2.5f : 1.0f));
			sr.color = c;
			if (m_activated && c.a <= 0.005f)
				sr.gameObject.SetActive(false);
		}

		// Player proximity check.
		if (m_player == null)
		{
			var p = GameObject.FindGameObjectWithTag(playerTag);
			if (p != null) m_player = p.transform;
		}

		bool canInteract = !m_activated && !PlatformSummonOverlay.IsOpen && !InputSystem.Blocked && m_player != null &&
			Vector2.Distance(m_player.position, transform.position + Vector3.up * 0.8f) <= interactRadius;

		m_playerInRange = canInteract;

		// Smoothly fade floating [E] DRAW prompt.
		float targetAlpha = m_playerInRange ? 1f : 0f;
		m_promptAlpha = Mathf.MoveTowards(m_promptAlpha, targetAlpha, Time.unscaledDeltaTime * 7f);
		if (m_promptRoot != null)
		{
			float pBob = Mathf.Sin(Time.unscaledTime * 4f) * 0.08f;
			m_promptRoot.localPosition = new Vector3(0f, 3.05f + pBob, 0f);
			m_promptBg.color = new Color(0.08f, 0.04f, 0.16f, 0.82f * m_promptAlpha);
			m_promptText.color = new Color(1f, 0.92f, 0.58f, m_promptAlpha);
		}

		if (m_playerInRange && Input.GetKeyDown(interactKey))
		{
			PlatformSummonOverlay.Open(guideShape, overlayTitle, OnDrawingSucceeded);
		}
	}

	private void OnDrawingSucceeded()
	{
		if (m_activated) return;
		m_activated = true;

		if (m_crystalSr != null) m_crystalSr.color = activatedRuneColor;
		AchievementStore.RecordAltarAwakened();
		Sfx.Play("sigil_unlock", 0.65f, 0.04f);

		if (CameraFollow.Current != null)
			CameraFollow.Current.Shake(0.14f, 0.14f);

		if (targets == null) return;
		for (int i = 0; i < targets.Length; i++)
		{
			if (targets[i] != null)
				targets[i].Summon(i * staggerDelay);
		}
	}

	private static Sprite s_whiteSquare;
	private static Sprite GetWhiteSquare()
	{
		if (s_whiteSquare != null) return s_whiteSquare;
		var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
		var cols = new Color[16];
		for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
		tex.SetPixels(cols);
		tex.Apply();
		s_whiteSquare = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
		return s_whiteSquare;
	}

	private static Sprite s_fallbackDisc;
	private static Sprite GetFallbackDisc()
	{
		if (s_fallbackDisc != null) return s_fallbackDisc;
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
		return s_fallbackDisc;
	}

	private static Material s_fallbackUnlitMat;
	private static Material GetFallbackUnlitMaterial()
	{
		if (s_fallbackUnlitMat != null) return s_fallbackUnlitMat;
		Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
		if (s == null) s = Shader.Find("Sprites/Default");
		s_fallbackUnlitMat = new Material(s);
		return s_fallbackUnlitMat;
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.85f);
		Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.8f, interactRadius);
		if (targets != null)
		{
			Gizmos.color = new Color(0.95f, 0.72f, 1f, 0.85f);
			for (int i = 0; i < targets.Length; i++)
			{
				if (targets[i] != null)
					Gizmos.DrawLine(transform.position + Vector3.up * 1.5f, targets[i].transform.position);
			}
		}
	}
}
