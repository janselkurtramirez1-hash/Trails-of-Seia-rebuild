using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[Serializable]
public class MapEntry
{
	public string id = "map";
	public string displayName = "MAP";
	[TextArea] public string description = "";
	[Tooltip("Scene to load (must be in Build Settings). Leave empty for a placeholder.")]
	public string sceneName = "";
	[Tooltip("Optional preview image. Without one the card shows its number.")]
	public Sprite thumbnail;
	public bool locked;
}

public class MapCard : MonoBehaviour
{
	[NonSerialized] public int index;
	[NonSerialized] public RectTransform rect;
	[NonSerialized] public CanvasGroup group;
	[NonSerialized] public Image glow;
}

public class MapCarousel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
	public List<MapEntry> maps = new List<MapEntry>
	{
		new MapEntry { id = "TestArena", displayName = "TEST ARENA", description = "Prototype level", sceneName = "Enemy test" },
		new MapEntry { id = "Map02", displayName = "MAP 02", description = "Coming soon", locked = true },
		new MapEntry { id = "Map03", displayName = "MAP 03", description = "Coming soon", locked = true },
	};

	[Header("UI")]
	public Button prevButton;
	public Button nextButton;
	public Button selectButton;
	public Text selectLabel;
	public Text nameLabel;
	public Text infoLabel;
	public Text indexLabel;
	public Font labelFont;

	[Header("Layout")]
	public Vector2 cardSize = new Vector2(240f, 320f);
	public float spacing = 250f;
	public float sideScale = 0.72f;
	public float sideTilt = -4f;
	public float sideAlpha = 0.55f;
	public float swipeDistance = 70f;

	[Header("Spring")]
	public float stiffness = 170f;
	public float damping = 10f;

	[Header("Colours")]
	public Color cardColor = new Color(0.16f, 0.06f, 0.24f, 1f);
	public Color lockedColor = new Color(0.12f, 0.1f, 0.16f, 1f);
	public Color accentColor = new Color(1f, 0.27f, 0.85f, 1f);
	public Color glowColor = new Color(0.2f, 0.95f, 1f, 1f);

	public event Action<MapEntry> MapConfirmed;

	private readonly List<MapCard> m_cards = new List<MapCard>();
	private int m_selected;
	private float m_pos;
	private float m_vel;
	private float m_enterClock;
	private int m_lastNearest = -1;
	private float m_infoClock = 1f;
	private float m_downX;
	private bool m_swiped;
	private bool m_built;

	public MapEntry Selected
	{
		get { return maps != null && m_selected >= 0 && m_selected < maps.Count ? maps[m_selected] : null; }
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
		m_enterClock = -0.2f;
		m_pos = m_selected;
		m_vel = 0f;
		m_lastNearest = -1;
		RefreshInfo();
	}

	public void Prev() { Step(-1); }
	public void Next() { Step(1); }

	private void Step(int dir)
	{
		if (maps == null || maps.Count == 0) return;

		int target = Mathf.Clamp(m_selected + dir, 0, maps.Count - 1);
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
		MapEntry map = Selected;
		if (map == null || map.locked) return;
		if (MapConfirmed != null) MapConfirmed(map);
	}

	private void SelectIndex(int index)
	{
		if (index < 0 || index >= maps.Count || index == m_selected) return;
		m_selected = index;
		m_infoClock = 0f;
		RefreshInfo();
	}


	public void OnPointerDown(PointerEventData eventData)
	{
		m_downX = eventData.position.x;
		m_swiped = false;
	}

	public void OnPointerUp(PointerEventData eventData)
	{
		float dx = eventData.position.x - m_downX;
		if (Mathf.Abs(dx) >= swipeDistance)
		{
			m_swiped = true;
			Step(dx < 0f ? 1 : -1);
		}
	}

	public void OnPointerClick(PointerEventData eventData)
	{
		if (m_swiped) return;

		GameObject hit = eventData.pointerPressRaycast.gameObject;
		MapCard card = hit != null ? hit.GetComponentInParent<MapCard>() : null;
		if (card == null) return;

		if (card.index == m_selected) Confirm();
		else SelectIndex(card.index);
	}


	private void Update()
	{
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_enterClock += dt;
		m_infoClock += dt;

		if (MenuInput.Left()) Prev();
		if (MenuInput.Right()) Next();
		if (MenuInput.Confirm()) Confirm();

		m_vel += (m_selected - m_pos) * stiffness * dt;
		m_vel *= Mathf.Exp(-damping * dt);
		m_pos += m_vel * dt;

		Layout(dt);
		AnimateInfo();
	}

	private void Layout(float dt)
	{
		int nearest = Mathf.RoundToInt(m_pos);
		if (nearest != m_lastNearest)
		{
			m_lastNearest = nearest;
			ReorderSiblings(nearest);
		}

		for (int i = 0; i < m_cards.Count; i++)
		{
			MapCard card = m_cards[i];
			float d = i - m_pos;
			float ad = Mathf.Abs(d);

			float x = Mathf.Sign(d) * (spacing * Mathf.Min(ad, 1f) + spacing * 0.6f * Mathf.Max(0f, ad - 1f));
			float scale = Mathf.Lerp(1f, sideScale, Mathf.Clamp01(ad));
			float alpha = Mathf.Lerp(1f, sideAlpha, Mathf.Clamp01(ad)) * Mathf.Clamp01(2.2f - ad);
			float tilt = Mathf.Clamp(d, -1.5f, 1.5f) * sideTilt;

			float enter = UITween.EaseOutBack((m_enterClock - Mathf.Abs(i - m_selected) * 0.09f) / 0.5f);
			bool isSelected = i == m_selected;
			float bob = isSelected ? Mathf.Sin(Time.unscaledTime * 3f) * 5f : 0f;

			card.rect.anchoredPosition = new Vector2(x, bob + (1f - Mathf.Clamp01(enter)) * -60f);
			card.rect.localScale = Vector3.one * Mathf.Max(0f, scale * enter);
			card.rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
			card.group.alpha = alpha;
			card.group.blocksRaycasts = alpha > 0.2f;

			Color g = glowColor;
			float target = isSelected ? 1f : 0f;
			g.a = Mathf.MoveTowards(card.glow.color.a, target, dt * 6f);
			card.glow.color = g;
			card.glow.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(Time.unscaledTime * 2.1f + i) * 3f, Mathf.Sin(Time.unscaledTime * 4f + i) * 9f);
			card.glow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2.7f) * 1.2f);
		}

		if (prevButton != null) prevButton.interactable = m_selected > 0;
		if (nextButton != null) nextButton.interactable = maps != null && m_selected < maps.Count - 1;
	}

	private void ReorderSiblings(int nearest)
	{
		var order = new List<MapCard>(m_cards);
		order.Sort((a, b) => Mathf.Abs(b.index - nearest).CompareTo(Mathf.Abs(a.index - nearest)));
		for (int i = 0; i < order.Count; i++) order[i].rect.SetSiblingIndex(i);
	}

	private void AnimateInfo()
	{
		float k = Mathf.Clamp01(m_infoClock / 0.4f);
		float s = 1f + 0.2f * Mathf.Sin(k * Mathf.PI * 2.5f) * (1f - k);
		if (nameLabel != null) nameLabel.rectTransform.localScale = Vector3.one * s;
	}

	private void RefreshInfo()
	{
		MapEntry map = Selected;

		if (nameLabel != null) nameLabel.text = map != null ? map.displayName : "NO MAPS YET";
		if (infoLabel != null) infoLabel.text = map != null ? map.description : "";
		if (indexLabel != null) indexLabel.text = maps != null && maps.Count > 0 ? (m_selected + 1) + " / " + maps.Count : "";
		if (selectLabel != null) selectLabel.text = map != null && map.locked ? "LOCKED" : "PLAY";
		if (selectButton != null) selectButton.interactable = map != null && !map.locked;
	}


	private void Build()
	{
		if (m_built) return;
		m_built = true;

		if (maps == null) return;

		for (int i = 0; i < maps.Count; i++) m_cards.Add(BuildCard(maps[i], i));
	}

	private MapCard BuildCard(MapEntry map, int index)
	{
		var root = new GameObject("Card_" + index, typeof(RectTransform), typeof(CanvasGroup), typeof(MapCard));
		root.transform.SetParent(transform, false);

		var rect = (RectTransform)root.transform;
		rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
		rect.pivot = new Vector2(0.5f, 0.5f);
		rect.sizeDelta = cardSize;

		var card = root.GetComponent<MapCard>();
		card.index = index;
		card.rect = rect;
		card.group = root.GetComponent<CanvasGroup>();

		card.glow = MakeImage(root.transform, "Glow", new Color(glowColor.r, glowColor.g, glowColor.b, 0f), -12f);

		Image body = MakeImage(root.transform, "Body", map.locked ? lockedColor : cardColor, 0f);
		body.gameObject.AddComponent<RectMask2D>();
		body.raycastTarget = true;

		if (map.thumbnail != null)
		{
			Image thumb = MakeImage(body.transform, "Thumb", Color.white, 10f);
			thumb.sprite = map.thumbnail;
			thumb.preserveAspect = true;
			thumb.raycastTarget = false;
		}

		Image slash = MakeImage(body.transform, "Slash", new Color(accentColor.r, accentColor.g, accentColor.b, map.locked ? 0.15f : 0.4f), 0f);
		slash.raycastTarget = false;
		slash.rectTransform.anchorMin = slash.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
		slash.rectTransform.sizeDelta = new Vector2(cardSize.x * 1.8f, 34f);
		slash.rectTransform.anchoredPosition = new Vector2(0f, -70f);
		slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 24f);

		if (map.thumbnail == null)
		{
			Text big = MakeText(body.transform, "Number", map.locked ? "?" : (index + 1).ToString("00"), 120, FontStyle.BoldAndItalic,
				new Color(1f, 1f, 1f, map.locked ? 0.35f : 0.9f), TextAnchor.MiddleCenter);
			big.rectTransform.anchoredPosition = new Vector2(0f, 30f);
		}

		Text label = MakeText(body.transform, "Label", map.displayName, 22, FontStyle.Bold, Color.white, TextAnchor.LowerCenter);
		label.rectTransform.offsetMin = new Vector2(8f, 10f);

		if (map.locked)
		{
			Text lockLabel = MakeText(body.transform, "Lock", "COMING SOON", 20, FontStyle.Bold, new Color(1f, 0.85f, 0.2f, 1f), TextAnchor.MiddleCenter);
			lockLabel.rectTransform.anchoredPosition = new Vector2(0f, -70f);
			lockLabel.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 24f);
		}

		return card;
	}

	private static Image MakeImage(Transform parent, string name, Color color, float inset)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		go.transform.SetParent(parent, false);

		var rect = (RectTransform)go.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = new Vector2(inset, inset);
		rect.offsetMax = new Vector2(-inset, -inset);

		var image = go.GetComponent<Image>();
		image.color = color;
		image.raycastTarget = false;
		return image;
	}

	private Text MakeText(Transform parent, string name, string value, int size, FontStyle style, Color color, TextAnchor anchor)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
		go.transform.SetParent(parent, false);

		var rect = (RectTransform)go.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;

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
