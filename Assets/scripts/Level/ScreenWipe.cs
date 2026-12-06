using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Look of a screen wipe.</summary>
public enum WipeStyle
{
	/// <summary>Two panels slide in from the left and right and meet in the middle.</summary>
	Curtain,
	/// <summary>One panel sweeps across from the left.</summary>
	Slide,
	/// <summary>A circle closes onto the player's screen position, like a Mario-style wipe.</summary>
	Iris,
	/// <summary>Plain fade to black.</summary>
	Fade
}

/// <summary>
/// Full-screen transition drawn with UI Images only (the ScreenWipe prefab). Close() covers the screen, Open() uncovers it.
/// It runs on unscaled time, so it works during slow-mo and pause. Across scene loads, use LoadSceneWithWipe(): the next scene's
/// ScreenWipe starts closed and opens by itself. Put one instance of the prefab in every level scene.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ScreenWipe : MonoBehaviour
{
	private const float defaultDuration = 0.6f; //Default wipe time in seconds
	private const float irisOpenScale = 4f; //Iris root scale when the hole is bigger than the screen
	private const float irisClosedScale = 0.02f; //Iris root scale when the hole is a 20 pixel dot (the black edges then still reach past the screen)
	private const float closedFadeStart = 0.9f; //Iris progress where the last dot is faded to black

	[Header("Behaviour")]
	[Tooltip("Style used when a caller does not ask for a specific one. Iris is the intended default.")]
	[SerializeField] private WipeStyle defaultStyle = WipeStyle.Iris;
	[Tooltip("Start fully closed and open when the scene starts. Scenes that always wipe in can turn this on.")]
	[SerializeField] private bool playOpenOnStart;
	[Tooltip("Seconds for the open that plays at scene start.")]
	[SerializeField] private float startOpenDuration = defaultDuration;

	[Header("Canvas parts (built into the prefab)")]
	[SerializeField] private CanvasGroup group;
	[SerializeField] private RectTransform panelLeft;
	[SerializeField] private RectTransform panelRight;
	[SerializeField] private RectTransform panelSlide;
	[SerializeField] private Image fadeImage;
	[SerializeField] private RectTransform irisRoot;

	/// <summary>The wipe registered by the current scene (a registration of a scene object, nothing is created).</summary>
	public static ScreenWipe Current { get; private set; }

	/// <summary>True while a wipe is moving and also while the screen stays closed, so timers stay paused for the whole transition.</summary>
	public bool IsBusy => m_routine != null || m_isClosed;

	/// <summary>True when the screen is fully covered.</summary>
	public bool IsClosed => m_isClosed;

	/// <summary>The style chosen in the Inspector.</summary>
	public WipeStyle DefaultStyle => defaultStyle;

	private static bool s_openOnStart;
	private static WipeStyle s_style;
	private static float s_openDuration = defaultDuration;

	private Coroutine m_routine;
	private bool m_isClosed;
	private RectTransform m_canvasRect;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		s_openOnStart = false;
		Current = null;
	}

	private void Awake()
	{
		Current = this;
		if (group == null) group = GetComponent<CanvasGroup>();
		m_canvasRect = transform as RectTransform;
		SetProgress(defaultStyle, 0f, false);
	}

	private void OnDestroy()
	{
		if (Current == this) Current = null;
	}

	private void Start()
	{
		if (s_openOnStart)
		{
			s_openOnStart = false;
			StartClosedThenOpen(s_style, s_openDuration);
		}
		else if (playOpenOnStart)
		{
			StartClosedThenOpen(defaultStyle, startOpenDuration);
		}
	}

	private void StartClosedThenOpen(WipeStyle style, float duration)
	{
		m_isClosed = true;
		SetProgress(style, 1f, false);
		Open(style, duration, null);
	}

	/// <summary>Covers the screen. onClosed is called when it is fully covered.</summary>
	public void Close(WipeStyle style, float duration, Action onClosed)
	{
		StartWipe(style, duration, true, onClosed);
	}

	/// <summary>Uncovers the screen. onOpened is called when it is fully clear.</summary>
	public void Open(WipeStyle style, float duration, Action onOpened)
	{
		StartWipe(style, duration, false, onOpened);
	}

	/// <summary>Closes with the given style, then loads the scene. The new scene's ScreenWipe opens by itself.</summary>
	public void LoadSceneWithWipe(string sceneName, WipeStyle style, float closeDuration, float openDuration)
	{
		Close(style, closeDuration, () =>
		{
			PrepareOpenInNextScene(style, openDuration);
			SceneManager.LoadSceneAsync(sceneName);
		});
	}

	/// <summary>Makes the next loaded scene start closed and wipe open with this style. Call it when the screen is already closed, right before loading.</summary>
	public static void PrepareOpenInNextScene(WipeStyle style, float openDuration)
	{
		s_openOnStart = true;
		s_style = style;
		s_openDuration = openDuration;
	}

	/// <summary>Closes with the default style, then loads the scene (or loads straight away when the scene has no wipe).</summary>
	public static void LoadScene(string sceneName)
	{
		if (Current != null)
		{
			Current.LoadSceneWithWipe(sceneName, Current.defaultStyle, defaultDuration, defaultDuration);
			return;
		}

		SceneManager.LoadScene(sceneName);
	}

	private void StartWipe(WipeStyle style, float duration, bool closing, Action onDone)
	{
		if (m_routine != null) StopCoroutine(m_routine);
		m_routine = StartCoroutine(WipeRoutine(style, Mathf.Max(0.01f, duration), closing, onDone));
	}

	private IEnumerator WipeRoutine(WipeStyle style, float duration, bool closing, Action onDone)
	{
		Vector2 irisCenter = FindIrisCenter();
		if (closing) m_isClosed = false;

		float t = 0f;
		while (t < 1f)
		{
			t += Time.unscaledDeltaTime / duration;
			float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
			SetProgress(style, closing ? eased : 1f - eased, !closing, irisCenter);
			yield return null;
		}

		m_routine = null;
		m_isClosed = closing;
		SetProgress(style, closing ? 1f : 0f, !closing, irisCenter);
		onDone?.Invoke();
	}

	/// <summary>Position the iris should close onto: the player's screen position, or the screen centre.</summary>
	private Vector2 FindIrisCenter()
	{
		Camera cam = Camera.main;
		GameObject player = GameObject.FindGameObjectWithTag("Player");
		if (cam == null || player == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

		return cam.WorldToScreenPoint(player.transform.position);
	}

	/// <summary>
	/// Applies how closed the screen is (0 open, 1 fully covered). When opening, the Slide panel keeps travelling to the right
	/// so it leaves the way it came instead of going back.
	/// </summary>
	private void SetProgress(WipeStyle style, float closed, bool opening, Vector2? irisScreenCenter = null)
	{
		bool anything = closed > 0.0001f || m_routine != null;
		if (group != null)
		{
			group.alpha = anything ? 1f : 0f;
			group.blocksRaycasts = anything;
		}

		float width = m_canvasRect != null && m_canvasRect.rect.width > 1f ? m_canvasRect.rect.width : 1920f;

		SetActive(panelLeft, style == WipeStyle.Curtain);
		SetActive(panelRight, style == WipeStyle.Curtain);
		SetActive(panelSlide, style == WipeStyle.Slide);
		SetActive(fadeImage != null ? fadeImage.rectTransform : null, style == WipeStyle.Fade || style == WipeStyle.Iris);
		SetActive(irisRoot, style == WipeStyle.Iris);

		switch (style)
		{
			case WipeStyle.Curtain:
				if (panelLeft != null) panelLeft.anchoredPosition = new Vector2(-width * 0.5f * (1f - closed), 0f);
				if (panelRight != null) panelRight.anchoredPosition = new Vector2(width * 0.5f * (1f - closed), 0f);
				break;

			case WipeStyle.Slide:
				if (panelSlide != null)
				{
					float x = opening ? width * (1f - closed) : -width * (1f - closed);
					panelSlide.anchoredPosition = new Vector2(x, 0f);
				}
				break;

			case WipeStyle.Fade:
				SetFade(closed);
				break;

			case WipeStyle.Iris:
				ApplyIris(closed, irisScreenCenter);
				break;
		}
	}

	private void ApplyIris(float closed, Vector2? screenCenter)
	{
		if (irisRoot == null) return;

		float logScale = Mathf.Lerp(Mathf.Log(irisOpenScale), Mathf.Log(irisClosedScale), closed);
		float scale = Mathf.Exp(logScale);
		irisRoot.localScale = new Vector3(scale, scale, 1f);

		if (screenCenter.HasValue && m_canvasRect != null)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(m_canvasRect, screenCenter.Value, null, out Vector2 local);
			irisRoot.anchoredPosition = local;
		}

		// The last pixel of the hole fades to black so the screen ends fully covered.
		SetFade(Mathf.InverseLerp(closedFadeStart, 1f, closed));
	}

	private void SetFade(float alpha)
	{
		if (fadeImage == null) return;

		Color c = fadeImage.color;
		c.a = Mathf.Clamp01(alpha);
		fadeImage.color = c;
	}

	private static void SetActive(RectTransform target, bool active)
	{
		if (target != null && target.gameObject.activeSelf != active) target.gameObject.SetActive(active);
	}
}
