using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Put this on the Player (next to PlayerHealth). When health hits 0 it:
///   1. takes control away (movement, dash, skills, spell casting, aiming),
///   2. plays the "Death" state on the player's Animator,
///   3. after a short delay fades in a GAME OVER screen with a RETRY button
///      (the UI builds itself — no Canvas or prefab to set up). R / Enter / Space also retry.
/// Retry reloads the current scene.
///
/// Animator setup: add a state named "Death" (non-looping, no outgoing transitions).
/// </summary>
[RequireComponent(typeof(PlayerHealth))]
public class PlayerDeath : MonoBehaviour
{
	[Header("References (auto-found if empty)")]
	[SerializeField] private PlayerController controller;
	[Tooltip("The Animator on the player's sprite object.")]
	[SerializeField] private Animator animator;
	[SerializeField] private PlayerAnimator playerAnimator;

	[Header("Death")]
	[SerializeField] private string deathState = "Death";
	private const float gameOverDelay = 1.2f; //Game over delay
	private const float fadeInTime = 0.6f; //Fade in time

	[Header("Game over screen")]
	[SerializeField] private string title = "GAME OVER";
	[SerializeField] private string retryLabel = "RETRY";
	[SerializeField] private Color titleColor = new Color(0.9f, 0.15f, 0.15f, 1f);
	[SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.75f);

	[Header("Your own Game Over UI (optional)")]
	[Tooltip("Drag your own Game Over panel here (a GameObject under your Canvas, disabled in the scene). When set, the built-in screen above is NOT created. If the panel has a CanvasGroup it fades in.")]
	[SerializeField] private GameObject customPanel;
	[Tooltip("The Retry button inside your panel. Its click is hooked up automatically.")]
	[SerializeField] private Button customRetryButton;

	public bool IsDead { get; private set; }

	private PlayerHealth m_health;
	private Rigidbody2D m_rb;
	private CanvasGroup m_group;
	private GameObject m_retryButton;
	private bool m_uiShown;
	private bool m_retrying;

	private void Awake()
	{
		m_health = GetComponent<PlayerHealth>();
		m_rb = GetComponent<Rigidbody2D>();
		if (controller == null) controller = GetComponent<PlayerController>();
		if (playerAnimator == null) playerAnimator = GetComponent<PlayerAnimator>();
		if (animator == null) animator = GetComponentInChildren<Animator>();
	}

	private void OnEnable()
	{
		m_health.OnDied += HandleDied;
	}

	private void OnDisable()
	{
		m_health.OnDied -= HandleDied;
	}

	private void HandleDied()
	{
		if (IsDead) return;
		IsDead = true;
		Sfx.Play("player_skill_death", 0.85f);

DisableControl();
		PlayDeathAnimation();
		StartCoroutine(GameOverRoutine());
	}

	private void DisableControl()
	{
		if (controller != null)
		{
			controller.isDashing = false;
			controller.isCasting = false;
			controller.canMove = false;
			controller.isCurrentlyPlayable = false; // stops movement, dash, jump and skill input

			// Shut down anything that's mid-use, then switch the skills off.
			if (controller.sword != null && controller.sword.IsActive) controller.sword.Deactivate();
			if (controller.beam != null && controller.beam.IsActive) controller.beam.Deactivate();
			if (controller.shield != null && controller.shield.IsActive) controller.shield.Deactivate();

			// Disabling the spell controller also restores normal time if the player died mid slow-mo cast.
			if (controller.spellCast != null) controller.spellCast.enabled = false;
			if (controller.basicAttack != null) controller.basicAttack.enabled = false;
			if (controller.sword != null) controller.sword.enabled = false;
			if (controller.beam != null) controller.beam.enabled = false;
			if (controller.shield != null) controller.shield.enabled = false;
			if (controller.aim != null) controller.aim.enabled = false;
		}

		Time.timeScale = 1f;

		// Stop sliding sideways; gravity still drops the body to the floor.
		if (m_rb != null) m_rb.linearVelocity = new Vector2(0f, m_rb.linearVelocity.y);
	}

	private void PlayDeathAnimation()
	{
		// PlayerAnimator would keep pushing Move/Jump parameters every frame — switch it off.
		if (playerAnimator != null) playerAnimator.enabled = false;
		if (animator == null) return;

		int hash = Animator.StringToHash(deathState);
		if (animator.HasState(0, hash))
			animator.Play(hash, 0, 0f);
		else
			Debug.LogWarning("PlayerDeath: the player's Animator Controller has no state named \"" + deathState + "\".", this);
	}

	private IEnumerator GameOverRoutine()
	{
		yield return new WaitForSecondsRealtime(gameOverDelay);

		if (customPanel != null) ShowCustomUI();
		else BuildUI();
		m_uiShown = true;

		if (m_group != null)
		{
			float t = 0f;
			while (t < fadeInTime)
			{
				t += Time.unscaledDeltaTime;
				m_group.alpha = Mathf.Clamp01(t / fadeInTime);
				yield return null;
			}
			m_group.alpha = 1f;
			m_group.interactable = true;
			m_group.blocksRaycasts = true;
		}

		if (EventSystem.current != null && m_retryButton != null)
			EventSystem.current.SetSelectedGameObject(m_retryButton);
	}

	private void ShowCustomUI()
	{
		if (FindFirstObjectByType<EventSystem>() == null)
		{
			var es = new GameObject("EventSystem");
			es.AddComponent<EventSystem>();
			es.AddComponent<StandaloneInputModule>();
		}

		customPanel.SetActive(true);

		m_group = customPanel.GetComponent<CanvasGroup>();
		if (m_group != null)
		{
			m_group.alpha = 0f;
			m_group.interactable = false;
			m_group.blocksRaycasts = false;
		}

		if (customRetryButton != null)
		{
			customRetryButton.onClick.AddListener(Retry);
			m_retryButton = customRetryButton.gameObject;
		}
	}

	private void Update()
	{
		if (!m_uiShown || m_retrying) return;

		if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
			Retry();
	}

	public void Retry()
	{
		if (m_retrying) return;
		m_retrying = true;

		Time.timeScale = 1f;
		SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
	}

	// ------------------------------------------------------------------ UI (built from code)

	private void BuildUI()
	{
		if (FindFirstObjectByType<EventSystem>() == null)
		{
			var es = new GameObject("EventSystem");
			es.AddComponent<EventSystem>();
			es.AddComponent<StandaloneInputModule>();
		}

		Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

		var canvasGo = new GameObject("GameOverCanvas");
		var canvas = canvasGo.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 1000;

		var scaler = canvasGo.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;

		canvasGo.AddComponent<GraphicRaycaster>();

		m_group = canvasGo.AddComponent<CanvasGroup>();
		m_group.alpha = 0f;
		m_group.interactable = false;
		m_group.blocksRaycasts = false;

		// Dark overlay over the whole screen.
		var dim = NewRect("Dim", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		dim.gameObject.AddComponent<Image>().color = dimColor;

		// Title.
		var titleRect = NewRect("Title", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1200f, 200f), new Vector2(0f, 120f));
		var titleText = titleRect.gameObject.AddComponent<Text>();
		titleText.font = font;
		titleText.text = title;
		titleText.fontSize = 140;
		titleText.fontStyle = FontStyle.Bold;
		titleText.alignment = TextAnchor.MiddleCenter;
		titleText.color = titleColor;

		// Retry button.
		var btnRect = NewRect("RetryButton", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380f, 110f), new Vector2(0f, -70f));
		var btnImage = btnRect.gameObject.AddComponent<Image>();
		btnImage.color = new Color(0.15f, 0.15f, 0.15f, 1f);

		var button = btnRect.gameObject.AddComponent<Button>();
		button.targetGraphic = btnImage;
		var colors = button.colors;
		colors.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
		colors.highlightedColor = Color.white;
		colors.selectedColor = Color.white;
		colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
		button.colors = colors;
		button.onClick.AddListener(Retry);
		m_retryButton = btnRect.gameObject;

		var labelRect = NewRect("Label", btnRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		var label = labelRect.gameObject.AddComponent<Text>();
		label.font = font;
		label.text = retryLabel;
		label.fontSize = 56;
		label.fontStyle = FontStyle.Bold;
		label.alignment = TextAnchor.MiddleCenter;
		label.color = new Color(0.1f, 0.1f, 0.1f, 1f);
	}

	private static RectTransform NewRect(string objName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 anchoredPos)
	{
		var go = new GameObject(objName, typeof(RectTransform));
		var rt = (RectTransform)go.transform;
		rt.SetParent(parent, false);
		rt.anchorMin = anchorMin;
		rt.anchorMax = anchorMax;
		rt.anchoredPosition = anchoredPos;
		rt.sizeDelta = size;
		return rt;
	}
}
