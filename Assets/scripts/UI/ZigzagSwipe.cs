using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Black full-screen swipe with zigzag edges, used to enter a level.
// The front edge sweeps left to right and covers the screen, the level loads while it is black,
// then the back edge follows through and uncovers the level.
// It lives on its own overlay canvas (DontDestroyOnLoad) so it keeps running across the scene load.
public class ZigzagSwipe : MaskableGraphic
{
	private const int teethPerScreenHeight = 9;
	private const float depthOfWidth = 0.07f; // Tooth depth as a fraction of the screen width
	private const float defaultCoverTime = 0.45f;
	private const float defaultRevealTime = 0.5f;
	private const float maxWipeWait = 1.5f; // Longest we wait for a level's own ScreenWipe to finish opening

	private static ZigzagSwipe s_active;

	private float m_lead; // 0..1, how far the front edge has travelled
	private float m_tail; // 0..1, how far the back edge has travelled

	/// <summary>True while a swipe is running.</summary>
	public static bool IsRunning => s_active != null;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		s_active = null;
	}

	/// <summary>Covers the screen with the zigzag swipe, loads the scene, then swipes the new scene into view. onFailed is called if the scene cannot be loaded.</summary>
	public static void LoadScene(string sceneName, Action onFailed = null, float coverTime = defaultCoverTime, float revealTime = defaultRevealTime)
	{
		if (s_active != null) return;
		if (string.IsNullOrEmpty(sceneName))
		{
			Debug.LogError("ZigzagSwipe: no scene name given.");
			if (onFailed != null) onFailed();
			return;
		}

		ZigzagSwipe swipe = Create();
		s_active = swipe;
		swipe.StartCoroutine(swipe.Run(sceneName, onFailed, coverTime, revealTime));
	}

	/// <summary>Covers the screen with the zigzag swipe, calls onCovered while it is fully black (switch pages there), then swipes back out.</summary>
	public static void Play(Action onCovered, float coverTime = defaultCoverTime, float revealTime = defaultRevealTime)
	{
		if (s_active != null) return;

		ZigzagSwipe swipe = Create();
		s_active = swipe;
		swipe.StartCoroutine(swipe.RunCover(onCovered, coverTime, revealTime));
	}

	private static ZigzagSwipe Create()
	{
		var root = new GameObject("ZigzagSwipe", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		DontDestroyOnLoad(root);
		var canvas = root.GetComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = short.MaxValue;

		var go = new GameObject("Swipe", typeof(RectTransform), typeof(CanvasRenderer), typeof(ZigzagSwipe));
		go.transform.SetParent(root.transform, false);
		var rect = (RectTransform)go.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;

		var swipe = go.GetComponent<ZigzagSwipe>();
		swipe.color = Color.black;
		swipe.raycastTarget = true; // Blocks clicks while the swipe is running
		return swipe;
	}

	private IEnumerator Run(string sceneName, Action onFailed, float coverTime, float revealTime)
	{
		yield return Animate(coverTime, true);

		AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
		if (load == null)
		{
			Debug.LogError("ZigzagSwipe: cannot load scene '" + sceneName + "'. Is it in Build Settings?");
			if (onFailed != null) onFailed();
		}
		else
		{
			while (!load.isDone) yield return null;

			// Let the new scene run its Awake/Start (and its first heavy frame) while the screen is still black.
			yield return null;
			yield return null;

			// A level's own ScreenWipe may start closed and open by itself. Wait so the two never overlap.
			float waited = 0f;
			while (ScreenWipe.Current != null && ScreenWipe.Current.IsBusy && waited < maxWipeWait)
			{
				waited += Time.unscaledDeltaTime;
				yield return null;
			}
		}

		yield return Animate(revealTime, false);

		s_active = null;
		Destroy(transform.root.gameObject);
	}

	private IEnumerator RunCover(Action onCovered, float coverTime, float revealTime)
	{
		yield return Animate(coverTime, true);
		if (onCovered != null) onCovered();

		// One frame so whatever changed behind the black is drawn before it is uncovered.
		yield return null;
		yield return Animate(revealTime, false);

		s_active = null;
		Destroy(transform.root.gameObject);
	}

	private IEnumerator Animate(float duration, bool covering)
	{
		duration = Mathf.Max(0.01f, duration);
		for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
		{
			SetProgress(covering, Mathf.SmoothStep(0f, 1f, time / duration));
			yield return null;
		}
		SetProgress(covering, 1f);
	}

	private void SetProgress(bool covering, float k)
	{
		if (covering)
		{
			m_lead = k;
			m_tail = 0f;
		}
		else
		{
			m_lead = 1f;
			m_tail = k;
		}
		SetVerticesDirty();
	}

	// Edge position for progress 0..1. At 0 the whole zigzag is left of the screen, at 1 it is right of it.
	private static float PositionX(Rect r, float depth, float progress)
	{
		return Mathf.Lerp(r.xMin - depth * 2f, r.xMax + depth, progress);
	}

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();
		if (m_lead <= m_tail) return; // Nothing between the two edges

		Rect r = rectTransform.rect;
		if (r.width < 1f || r.height < 1f) r = new Rect(-Screen.width * 0.5f, -Screen.height * 0.5f, Screen.width, Screen.height);

		float depth = r.width * depthOfWidth;
		float toothHeight = r.height / teethPerScreenHeight;
		float lead = PositionX(r, depth, m_lead) - depth;
		float tail = PositionX(r, depth, m_tail) - depth;
		int segments = teethPerScreenHeight + 2; // One extra tooth above and below the screen

		var quad = new UIVertex[4];
		for (int i = 0; i < segments; i++)
		{
			float y0 = r.yMin - toothHeight + i * toothHeight;
			float y1 = y0 + toothHeight;
			float x0 = i % 2 == 0 ? 0f : depth;
			float x1 = i % 2 == 0 ? depth : 0f;

			quad[0] = Vertex(tail + x0, y0);
			quad[1] = Vertex(lead + x0, y0);
			quad[2] = Vertex(lead + x1, y1);
			quad[3] = Vertex(tail + x1, y1);
			vh.AddUIVertexQuad(quad);
		}
	}

	private UIVertex Vertex(float x, float y)
	{
		var v = UIVertex.simpleVert;
		v.position = new Vector3(x, y, 0f);
		v.color = color;
		return v;
	}
}
