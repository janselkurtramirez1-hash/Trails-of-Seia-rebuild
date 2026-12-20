using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Character-select screen (Muse Dash style). One big close-up portrait of the selected skin, name / subtitle / HP at the
/// left, side arrows, and a bottom bar with the description and a SELECT button. Every skin with a prefab is spawned
/// off-screen, plays its idle animation and is drawn through a RenderTexture.
/// </summary>
public class SkinCarousel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
	public List<SkinEntry> skins = new List<SkinEntry>
	{
		new SkinEntry { id = "Seia", displayName = "Seia", subtitle = "Default Skin", description = "", hp = 200 },
		new SkinEntry { id = "Skin02", displayName = "Skin 02", subtitle = "???", description = "Coming soon", locked = true },
		new SkinEntry { id = "Skin03", displayName = "Skin 03", subtitle = "???", description = "Coming soon", locked = true },
	};

	[Header("UI")]
	public Button prevButton;
	public Button nextButton;
	public Button selectButton;
	public Text selectLabel;
	public Text nameLabel;
	public Text subtitleLabel;
	public Text infoLabel;
	public Text indexLabel;
	public Font labelFont;

	[Header("Portrait")]
	[Tooltip("Fraction of the character's height shown, from the head down. Smaller = closer up.")]
	[Range(0.3f, 1f)] public float closeUp = 0.62f;
	[Tooltip("Portrait height as a fraction of the screen height.")]
	[Range(0.5f, 1.2f)] public float portraitHeight = 0.9f;
	[Tooltip("Where the portrait's top edge sits, as a fraction of the screen height. Keeps the head under the top border; lower = character sits lower.")]
	[Range(0.5f, 1f)] public float portraitTop = 0.885f;
	public float swipeDistance = 70f;

	[Header("Spring")]
	public float stiffness = 170f;
	public float damping = 10f;

	[Header("Preview")]
	public Vector2 stageOrigin = new Vector2(5000f, 5000f);
	public float stageSpacing = 100f;

	public event Action<SkinEntry> SkinConfirmed;


	// Same palette as the map / mode pages (MapCarousel.accentColor and the menu label colour).
	private static readonly Color Accent = new Color(1f, 0.27f, 0.85f, 1f);
	private static readonly Color Soft = new Color(1f, 0.89f, 1f, 1f);

	private const int TextureSize = 2048;

	private readonly List<RenderTexture> m_textures = new List<RenderTexture>();
	private readonly List<Camera> m_cameras = new List<Camera>();
	private readonly List<Animator> m_animators = new List<Animator>();
	private GameObject m_stage;
	private RectTransform m_page;
	private RawImage m_portrait;
	private Text m_glyph;
	private Text m_stats;
	private Vector2 m_laidOutFor;
	private int m_selected;
	private float m_pos;
	private float m_vel;
	private float m_infoClock = 1f;
	private float m_downX;
	private bool m_built;

	public SkinEntry Selected
	{
		get { return skins != null && m_selected >= 0 && m_selected < skins.Count ? skins[m_selected] : null; }
	}

	private void Awake()
	{
		if (prevButton != null) prevButton.onClick.AddListener(Prev);
		if (nextButton != null) nextButton.onClick.AddListener(Next);
		if (selectButton != null) selectButton.onClick.AddListener(Confirm);
		Build();
	}

	private void OnEnable()
	{
		Build();
		if (m_stage != null) m_stage.SetActive(true);

		string saved = SkinSelection.Id;
		for (int i = 0; i < skins.Count; i++)
		{
			if (skins[i].id == saved && !skins[i].locked) { m_selected = i; break; }
		}

		for (int i = 0; i < m_animators.Count; i++) RestartIdle(i);

		m_pos = m_selected;
		m_vel = 0f;
		m_laidOutFor = Vector2.zero;
		RefreshInfo();
	}

	private void OnDisable()
	{
		if (m_stage != null) m_stage.SetActive(false);
	}

	private void OnDestroy()
	{
		if (m_stage != null) Destroy(m_stage);
		foreach (var texture in m_textures)
		{
			if (texture == null) continue;
			texture.Release();
			Destroy(texture);
		}
		m_textures.Clear();
	}

	public void Prev() { Step(-1); }
	public void Next() { Step(1); }

	private void Step(int dir)
	{
		if (skins == null || skins.Count == 0) return;

		int target = Mathf.Clamp(m_selected + dir, 0, skins.Count - 1);
		if (target == m_selected)
		{
			m_vel += dir * 2.2f;
			return;
		}

		m_selected = target;
		m_vel += dir * 1.2f;
		m_infoClock = 0f;
		RefreshInfo();
	}

	public void Confirm()
	{
		SkinEntry skin = Selected;
		if (skin == null || skin.locked) return;
		SkinSelection.Id = skin.id;
		if (SkinConfirmed != null) SkinConfirmed(skin);
	}

	public void OnPointerDown(PointerEventData eventData)
	{
		m_downX = eventData.position.x;
	}

	public void OnPointerUp(PointerEventData eventData)
	{
		float dx = eventData.position.x - m_downX;
		if (Mathf.Abs(dx) >= swipeDistance) Step(dx < 0f ? 1 : -1);
	}

	private void Update()
	{
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_infoClock += dt;

		if (MenuInput.Left()) Prev();
		if (MenuInput.Right()) Next();
		if (MenuInput.Confirm()) Confirm();

		if (m_page != null && m_page.rect.size != m_laidOutFor) ApplyLayout();

		m_vel += (m_selected - m_pos) * stiffness * dt;
		m_vel *= Mathf.Exp(-damping * dt);
		m_pos += m_vel * dt;

		UpdatePortrait();
		AnimateInfo();
	}

	private void UpdatePortrait()
	{
		if (m_portrait == null || m_page == null) return;

		int shown = Mathf.Clamp(Mathf.RoundToInt(m_pos), 0, skins.Count - 1);
		float off = m_pos - shown; // -0.5 .. 0.5

		bool hasTexture = shown < m_textures.Count && m_textures[shown] != null;
		m_portrait.enabled = hasTexture;
		if (hasTexture) m_portrait.texture = m_textures[shown];

		float alpha = Mathf.Clamp01(1f - Mathf.Abs(off) * 2f);
		SkinEntry entry = skins[shown];
		Color tint = entry.locked ? new Color(0.2f, 0.12f, 0.25f, 1f) : Color.white;
		tint.a = alpha;
		m_portrait.color = tint;

		RectTransform rect = m_portrait.rectTransform;
		rect.anchoredPosition = new Vector2(-off * m_page.rect.width * 0.35f, rect.anchoredPosition.y);

		if (m_glyph != null)
		{
			m_glyph.enabled = !hasTexture;
			m_glyph.text = entry.locked ? "?" : (shown + 1).ToString("00");
			Color g = Accent; g.a = alpha * 0.5f;
			m_glyph.color = g;
			m_glyph.rectTransform.anchoredPosition = rect.anchoredPosition + new Vector2(0f, rect.sizeDelta.y * 0.45f);
		}

		for (int i = 0; i < m_cameras.Count; i++)
		{
			if (m_cameras[i] != null) m_cameras[i].enabled = Mathf.Abs(i - m_pos) < 1.2f;
		}
	}

	private void AnimateInfo()
	{
		float k = Mathf.Clamp01(m_infoClock / 0.4f);
		float s = 1f + 0.08f * Mathf.Sin(k * Mathf.PI * 2.5f) * (1f - k);
		if (nameLabel != null) nameLabel.rectTransform.localScale = Vector3.one * s;
	}

	private void RefreshInfo()
	{
		SkinEntry skin = Selected;

		if (nameLabel != null) nameLabel.text = skin != null ? skin.displayName : "No skins yet";
		if (subtitleLabel != null) subtitleLabel.text = skin != null ? skin.subtitle : "";
		if (infoLabel != null) infoLabel.text = skin != null ? skin.description : "";
		if (indexLabel != null) indexLabel.text = skins != null && skins.Count > 0 ? (m_selected + 1) + " / " + skins.Count : "";
		if (m_stats != null) m_stats.text = "";
		if (selectLabel != null) selectLabel.text = skin != null && skin.locked ? "LOCKED" : "SELECT";
		if (selectButton != null) selectButton.interactable = skin != null && !skin.locked;
		if (prevButton != null) prevButton.interactable = m_selected > 0;
		if (nextButton != null) nextButton.interactable = skins != null && m_selected < skins.Count - 1;
		if (prevButton != null) prevButton.gameObject.SetActive(m_selected > 0);
		if (nextButton != null) nextButton.gameObject.SetActive(skins != null && m_selected < skins.Count - 1);
	}

	private void RestartIdle(int index)
	{
		if (index < 0 || index >= m_animators.Count || m_animators[index] == null) return;
		Animator animator = m_animators[index];
		animator.Play(skins[index].idleState, 0, 0f);
		animator.Update(0f);
	}

	// ------------------------------------------------------------------ layout

	private void Build()
	{
		if (m_built) return;
		m_built = true;

		m_page = transform.parent as RectTransform;
		if (m_page == null) m_page = transform as RectTransform;

		BuildChrome();

		if (skins == null) return;

		m_stage = new GameObject("SkinPreviewStage");

		// Rigs are created under an inactive parent so their gameplay scripts never run in the menu.
		var parking = new GameObject("Parking");
		parking.SetActive(false);
		parking.transform.SetParent(m_stage.transform, false);

		for (int i = 0; i < skins.Count; i++)
		{
			m_animators.Add(null);
			m_cameras.Add(null);
			m_textures.Add(null);
			BuildPreview(skins[i], i, parking.transform);
		}

		Destroy(parking);
		ApplyLayout();
	}

private void BuildChrome()
	{
		// This object is the full-screen swipe area. No background, bar or button art is created here:
		// the page sits on the shared menu background and keeps the scene's own buttons, like the map page.
		var self = (RectTransform)transform;
		Stretch(self, Vector2.zero, Vector2.zero);
		var swipe = gameObject.GetComponent<Image>();
		if (swipe == null) swipe = gameObject.AddComponent<Image>();
		swipe.color = new Color(0f, 0f, 0f, 0f);
		swipe.raycastTarget = true;

		// The swipe area only catches drags, so a press on it must still make the zigzag border chomp.
		if (gameObject.GetComponent<ChompPassthrough>() == null) gameObject.AddComponent<ChompPassthrough>();

		m_portrait = MakeRaw(self, "Portrait");
		m_glyph = MakeText(self, "Glyph", "", 200, FontStyle.BoldAndItalic, Accent, TextAnchor.MiddleCenter);
		m_stats = MakeText(m_page, "SkinStats", "", 24, FontStyle.BoldAndItalic, Accent, TextAnchor.UpperLeft);
	}

private void ApplyLayout()
	{
		if (m_page == null) return;
		Rect r = m_page.rect;
		m_laidOutFor = r.size;
		float W = r.width, H = r.height;
		if (W < 1f || H < 1f) return;

		// Sizes are the same fixed values the map page uses (arrows 56x110, buttons 200/220 x 54, font 28 / 20 / 18);
		// only the margins follow the screen. 'safe' keeps everything clear of the zigzag borders.
		float edge = W * 0.045f;
		float safe = H * 0.125f;

		// Big close-up portrait, centred, hanging from just under the top border so the character sits lower.
		float ph = H * portraitHeight;
		var pr = m_portrait.rectTransform;
		SetAnchors(pr, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
		pr.pivot = new Vector2(0.5f, 0f);
		pr.sizeDelta = new Vector2(ph, ph);
		pr.anchoredPosition = new Vector2(0f, H * portraitTop - ph);

		var gr = m_glyph.rectTransform;
		SetAnchors(gr, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
		gr.pivot = new Vector2(0.5f, 0.5f);
		gr.sizeDelta = new Vector2(ph, ph * 0.5f);
		m_glyph.fontSize = Mathf.RoundToInt(H * 0.3f);

		// Name block, top-left, under the border.
		Vector2 topLeft = new Vector2(0f, 1f);
		Style(nameLabel, topLeft, new Vector2(edge, -safe), new Vector2(W * 0.4f, 90f), 72, Soft, TextAnchor.UpperLeft, FontStyle.BoldAndItalic);
		Style(subtitleLabel, topLeft, new Vector2(edge, -safe - 84f), new Vector2(W * 0.4f, 44f), 34, Accent, TextAnchor.UpperLeft, FontStyle.BoldAndItalic);
		Style(m_stats, topLeft, new Vector2(edge, -safe - 140f), new Vector2(W * 0.4f, 36f), 24, Accent, TextAnchor.UpperLeft, FontStyle.BoldAndItalic);
		if (infoLabel != null)
		{
			Style(infoLabel, topLeft, new Vector2(edge, -safe - 140f), new Vector2(W * 0.28f, 60f), 20, Soft, TextAnchor.UpperLeft, FontStyle.Bold);
			infoLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
			infoLabel.verticalOverflow = VerticalWrapMode.Truncate;
		}
		Style(indexLabel, new Vector2(1f, 1f), new Vector2(-edge, -safe), new Vector2(200f, 36f), 18, new Color(Soft.r, Soft.g, Soft.b, 0.6f), TextAnchor.UpperRight, FontStyle.Bold);

		// SELECT, bottom-right (same 220 x 54 as the map page's PLAY).
		if (selectButton != null)
		{
			var sr = (RectTransform)selectButton.transform;
			SetAnchors(sr, new Vector2(1f, 0f), new Vector2(1f, 0f));
			sr.pivot = new Vector2(1f, 0f);
			sr.anchoredPosition = new Vector2(-edge, safe);
			sr.sizeDelta = new Vector2(220f, 54f);
			if (selectLabel != null) selectLabel.fontSize = 28;
		}

		// BACK, bottom-left (same 200 x 54 as the map page's BACK).
		var back = FindBack();
		if (back != null)
		{
			var br = (RectTransform)back.transform;
			SetAnchors(br, new Vector2(0f, 0f), new Vector2(0f, 0f));
			br.pivot = new Vector2(0f, 0f);
			br.anchoredPosition = new Vector2(edge, safe);
			br.sizeDelta = new Vector2(200f, 54f);
			var bl = back.GetComponentInChildren<Text>();
			if (bl != null) bl.fontSize = 28;
		}

		// Side arrows, same 56 x 110 as the map page.
		StyleArrow(prevButton, 0f, W * 0.075f, H);
		StyleArrow(nextButton, 1f, -W * 0.075f, H);

		RefreshInfo();
	}

	private Button FindBack()
	{
		foreach (var b in m_page.GetComponentsInChildren<Button>(true))
			if (b.name == "SkinBackButton") return b;
		return null;
	}

private void StyleArrow(Button button, float anchorX, float offsetX, float H)
	{
		if (button == null) return;
		var rect = (RectTransform)button.transform;
		SetAnchors(rect, new Vector2(anchorX, 0.5f), new Vector2(anchorX, 0.5f));
		rect.pivot = new Vector2(0.5f, 0.5f);
		rect.anchoredPosition = new Vector2(offsetX, 0f);
		rect.sizeDelta = new Vector2(56f, 110f);
		var label = button.GetComponentInChildren<Text>();
		if (label != null) label.fontSize = 28;
	}

	private void Style(Text text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align, FontStyle style)
	{
		if (text == null) return;
		var rect = text.rectTransform;
		SetAnchors(rect, anchor, anchor);
		rect.pivot = anchor;
		rect.anchoredPosition = pos;
		rect.sizeDelta = size;
		text.fontSize = fontSize;
		text.fontStyle = style;
		text.color = color;
		text.alignment = align;
		text.horizontalOverflow = HorizontalWrapMode.Overflow;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		text.raycastTarget = false;
		if (labelFont != null) text.font = labelFont;
	}

	private void BuildPreview(SkinEntry skin, int index, Transform parking)
	{
		if (skin.prefab == null) return;

		var holder = new GameObject("Preview_" + skin.id);
		holder.transform.SetParent(m_stage.transform, false);
		holder.transform.position = new Vector3(stageOrigin.x + index * stageSpacing, stageOrigin.y, 0f);

		GameObject rig = Instantiate(skin.prefab, parking);
		foreach (var behaviour in rig.GetComponentsInChildren<MonoBehaviour>(true))
		{
			// SeiaRigPoses only swaps sprites (blink), so it stays; it needs nothing from the game.
			if (behaviour is SeiaRigPoses) continue;
			DestroyImmediate(behaviour);
		}
		rig.transform.SetParent(holder.transform, false);
		rig.transform.localPosition = Vector3.zero;
		rig.transform.localRotation = Quaternion.identity;

		var animator = rig.GetComponent<Animator>();
		if (animator != null)
		{
			animator.updateMode = AnimatorUpdateMode.UnscaledTime;
			animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			animator.Play(skin.idleState, 0, 0f);
			animator.Update(0f);
			m_animators[index] = animator;
		}

		Bounds bounds = new Bounds(holder.transform.position, Vector3.one);
		bool any = false;
		foreach (var sprite in rig.GetComponentsInChildren<SpriteRenderer>())
		{
			if (!any) { bounds = sprite.bounds; any = true; }
			else bounds.Encapsulate(sprite.bounds);
		}

		// Close-up: frame the top part of the character (head and torso), square view.
		float half = any ? Mathf.Max(bounds.size.y * closeUp * 0.5f, bounds.extents.x * 1.05f) : 3f;
		float top = any ? bounds.max.y + bounds.size.y * 0.04f : holder.transform.position.y + half;
		float centerX = any ? bounds.center.x : holder.transform.position.x;

		var texture = new RenderTexture(TextureSize, TextureSize, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4, filterMode = FilterMode.Bilinear, useMipMap = false };
		texture.name = "SkinPreview_" + skin.id;
		texture.Create();
		m_textures[index] = texture;

		var camGo = new GameObject("PreviewCamera");
		camGo.transform.SetParent(holder.transform, false);
		camGo.transform.position = new Vector3(centerX, top - half, -20f);

		var cam = camGo.AddComponent<Camera>();
		cam.orthographic = true;
		cam.orthographicSize = half;
		cam.clearFlags = CameraClearFlags.SolidColor;
		cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
		cam.nearClipPlane = 0.1f;
		cam.farClipPlane = 60f;
		cam.allowHDR = false;
		cam.allowMSAA = true;
		cam.targetTexture = texture;
		m_cameras[index] = cam;
	}

	// ------------------------------------------------------------------ helpers

	private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
	{
		rect.anchorMin = min;
		rect.anchorMax = max;
	}

	private static void Stretch(RectTransform rect, Vector2 offMin, Vector2 offMax)
	{
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = offMin;
		rect.offsetMax = offMax;
	}

	private static Image MakeImage(Transform parent, string name, Color color)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		go.transform.SetParent(parent, false);
		var image = go.GetComponent<Image>();
		image.color = color;
		image.raycastTarget = false;
		return image;
	}

	private static RawImage MakeRaw(Transform parent, string name)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
		go.transform.SetParent(parent, false);
		var raw = go.GetComponent<RawImage>();
		raw.raycastTarget = false;
		return raw;
	}

	private Text MakeText(Transform parent, string name, string value, int size, FontStyle style, Color color, TextAnchor anchor)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
		go.transform.SetParent(parent, false);

		var text = go.GetComponent<Text>();
		text.font = labelFont != null ? labelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		text.text = value;
		text.fontSize = size;
		text.fontStyle = style;
		text.color = color;
		text.alignment = anchor;
		text.horizontalOverflow = HorizontalWrapMode.Overflow;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		text.raycastTarget = false;
		return text;
	}
}
