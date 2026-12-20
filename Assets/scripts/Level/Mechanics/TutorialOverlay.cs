using UnityEngine;
using UnityEngine.UI;

/// <summary>The hint bar behind TutorialPrompt. Built at runtime, so no prefab or scene setup is needed.</summary>
public class TutorialOverlay : MonoBehaviour
{
	private const float fadeSpeed = 6f; //Alpha units per second

	private static TutorialOverlay s_instance;

	private object m_owner;
	private CanvasGroup m_group;
	private Text m_text;
	private float m_targetAlpha;

	public static void Show(object owner, string message)
	{
		if (s_instance == null) Build();

		s_instance.m_owner = owner;
		s_instance.m_text.text = message;
		s_instance.m_targetAlpha = 1f;
	}

	public static void Hide(object owner)
	{
		if (s_instance == null || s_instance.m_owner != owner) return;

		s_instance.m_owner = null;
		s_instance.m_targetAlpha = 0f;
	}

	private static void Build()
	{
		var root = new GameObject("TutorialOverlay");
		DontDestroyOnLoad(root);

		var canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 80;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		var overlay = root.AddComponent<TutorialOverlay>();
		overlay.m_group = root.AddComponent<CanvasGroup>();
		overlay.m_group.alpha = 0f;
		overlay.m_group.interactable = false;
		overlay.m_group.blocksRaycasts = false;

		var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
		panel.transform.SetParent(root.transform, false);
		var panelRect = (RectTransform)panel.transform;
		panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
		panelRect.pivot = new Vector2(0.5f, 1f);
		panelRect.anchoredPosition = new Vector2(0f, -120f);
		panelRect.sizeDelta = new Vector2(1300f, 130f);
		var panelImage = panel.GetComponent<Image>();
		panelImage.color = new Color(0f, 0f, 0f, 0.6f);
		panelImage.raycastTarget = false;

		var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
		textObject.transform.SetParent(panel.transform, false);
		var textRect = (RectTransform)textObject.transform;
		textRect.anchorMin = Vector2.zero;
		textRect.anchorMax = Vector2.one;
		textRect.offsetMin = new Vector2(30f, 10f);
		textRect.offsetMax = new Vector2(-30f, -10f);

		var text = textObject.GetComponent<Text>();
		text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		text.fontSize = 38;
		text.alignment = TextAnchor.MiddleCenter;
		text.color = Color.white;
		text.supportRichText = true;
		text.raycastTarget = false;
		overlay.m_text = text;

		s_instance = overlay;
	}

	private void Update()
	{
		m_group.alpha = Mathf.MoveTowards(m_group.alpha, m_targetAlpha, fadeSpeed * Time.unscaledDeltaTime);
	}
}
