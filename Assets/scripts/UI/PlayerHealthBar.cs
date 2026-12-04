using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the health bar that lives in the scene's HUD canvas (HUD Canvas/HealthBar).
/// The look, size and position of the bar are authored in the scene, so they can be edited in the
/// Editor like any other UI object; this component only drains the pink fill from the right as
/// health drops. Put it on the HealthBar object and point Fill at the pink image inside it.
/// </summary>
public class PlayerHealthBar : MonoBehaviour
{
	[Header("References")]
	[Tooltip("The player's health. Auto-found in the scene if left empty.")]
	[SerializeField] private PlayerHealth health;
	[Tooltip("The pink fill image. Its width is scaled by the health percentage, so the width authored in the scene is the full-health width.")]
	[SerializeField] private RectTransform fill;

	private float m_fillWidth;

	private void Awake()
	{
		if (health == null) health = FindFirstObjectByType<PlayerHealth>();

		// Capture the width set in the scene once, so full health is exactly the width you authored.
		if (fill != null) m_fillWidth = fill.sizeDelta.x;
	}

	private void OnEnable()
	{
		if (health != null) health.OnHealthChanged += HandleHealthChanged;
	}

	private void OnDisable()
	{
		if (health != null) health.OnHealthChanged -= HandleHealthChanged;
	}

	private void Start()
	{
		if (health == null)
		{
			Debug.LogWarning("PlayerHealthBar: no PlayerHealth found — the bar will not update.", this);
			return;
		}

		HandleHealthChanged(health.CurrentHealth, health.MaxHealth);
	}

	private void HandleHealthChanged(int current, int max)
	{
		if (fill == null) return;

		float pct = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

		Vector2 size = fill.sizeDelta;
		size.x = m_fillWidth * pct;
		fill.sizeDelta = size;
	}
}
