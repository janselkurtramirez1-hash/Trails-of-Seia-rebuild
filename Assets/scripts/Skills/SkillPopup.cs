using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The window that opens when a skill is found: a title and a short how-to. The game is paused and player input is
/// blocked until it is closed with the OK button or Enter. Built at runtime, so no prefab or scene setup is needed.
/// </summary>
public class SkillPopup : MonoBehaviour
{
	private const float closeLockSeconds = 0.4f; //Ignore Enter right after opening, so a held key can't close it by accident

	private static SkillPopup s_instance;

	private GameObject m_window;
	private Text m_title;
	private Text m_body;
	private bool m_open;
	private float m_previousTimeScale = 1f;
	private float m_openedAt;

	public static bool IsOpen => s_instance != null && s_instance.m_open;

	public static void Show(string title, string body)
	{
		if (s_instance == null) Build();

		s_instance.Open(title, body);
	}

	private void Open(string title, string body)
	{
		m_title.text = title;
		m_body.text = body;
		m_window.SetActive(true);
		m_openedAt = Time.unscaledTime;

		if (m_open) return;

		m_open = true;
		m_previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
		Time.timeScale = 0f;
		InputSystem.Blocked = true;
	}

	private void Close()
	{
		if (!m_open) return;

		m_open = false;
		m_window.SetActive(false);
		Time.timeScale = m_previousTimeScale;
		InputSystem.Blocked = false;
	}

	private void Update()
	{
		if (!m_open || Time.unscaledTime - m_openedAt < closeLockSeconds) return;

		if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Close();
	}

	private void OnDestroy()
	{
		if (!m_open) return;

		Time.timeScale = m_previousTimeScale;
		InputSystem.Blocked = false;
	}

	private static void Build()
	{
		var root = new GameObject("SkillPopup");
		DontDestroyOnLoad(root);

		var canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 120;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;
		root.AddComponent<GraphicRaycaster>();

		var popup = root.AddComponent<SkillPopup>();
		Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		popup.m_window = MakeImage("Window", root.transform, new Color(0f, 0f, 0f, 0.65f), true);
		Stretch((RectTransform)popup.m_window.transform);

		GameObject panel = MakeImage("Panel", popup.m_window.transform, new Color(0.1f, 0.12f, 0.2f, 0.97f), true);
		var panelRect = (RectTransform)panel.transform;
		panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
		panelRect.sizeDelta = new Vector2(1000f, 560f);

		popup.m_title = MakeText("Title", panel.transform, font, 60, new Color(1f, 0.85f, 0.3f), new Vector2(0f, 210f), new Vector2(900f, 90f));
		popup.m_body = MakeText("Body", panel.transform, font, 36, Color.white, new Vector2(0f, 20f), new Vector2(880f, 300f));

		GameObject button = MakeImage("OkButton", panel.transform, new Color(0.25f, 0.55f, 0.9f, 1f), true);
		var buttonRect = (RectTransform)button.transform;
		buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
		buttonRect.anchoredPosition = new Vector2(0f, -210f);
		buttonRect.sizeDelta = new Vector2(320f, 80f);
		button.AddComponent<Button>().onClick.AddListener(popup.Close);
		MakeText("Label", button.transform, font, 36, Color.white, Vector2.zero, new Vector2(320f, 80f)).text = "OK  (Enter)";

		popup.m_window.SetActive(false);
		s_instance = popup;
	}

	private static GameObject MakeImage(string name, Transform parent, Color color, bool raycast)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(Image));
		go.transform.SetParent(parent, false);
		var image = go.GetComponent<Image>();
		image.color = color;
		image.raycastTarget = raycast;
		return go;
	}

	private static Text MakeText(string name, Transform parent, Font font, int size, Color color, Vector2 position, Vector2 boxSize)
	{
		var go = new GameObject(name, typeof(RectTransform), typeof(Text));
		go.transform.SetParent(parent, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
		rect.anchoredPosition = position;
		rect.sizeDelta = boxSize;

		var text = go.GetComponent<Text>();
		text.font = font;
		text.fontSize = size;
		text.color = color;
		text.alignment = TextAnchor.MiddleCenter;
		text.supportRichText = true;
		text.raycastTarget = false;
		return text;
	}

	private static void Stretch(RectTransform rect)
	{
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
	}
}
