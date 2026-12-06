using UnityEngine;

/// <summary>
/// Health bar that is a real child of an enemy prefab (Back, Trail and Fill squares), so the designer can see and restyle it
/// in the Hierarchy. It replaces the runtime-built EnemyHealthBar on the new enemies (turn "Show Health Bar" off on them).
/// It cancels the parent's mirror flip so it never turns backwards, shows only after the first hit, and drains a white trail.
/// </summary>
public class EnemyHealthBarDisplay : MonoBehaviour
{
	private const float trailDelay = 0.35f; //Seconds the trail waits before draining
	private const float trailSpeed = 1.5f; //Trail drain speed (share of the bar per second)

	[Header("Parts (built into the prefab)")]
	[Tooltip("Left-pivoted object scaled in X to show the health.")]
	[SerializeField] private Transform fillPivot;
	[Tooltip("Left-pivoted object for the white trail that follows after a hit.")]
	[SerializeField] private Transform trailPivot;
	[SerializeField] private SpriteRenderer fillSprite;
	[SerializeField] private GameObject visualRoot;

	[Header("Behaviour")]
	[Tooltip("The enemy this bar belongs to. Auto-found on a parent when empty.")]
	[SerializeField] private EnemyBase enemy;
	[SerializeField] private bool showOnlyAfterDamage = true;
	[SerializeField] private float barWidth = 1f;
	[SerializeField] private Color fullColor = new Color(0.35f, 0.9f, 0.3f, 1f);
	[SerializeField] private Color lowColor = new Color(0.95f, 0.2f, 0.15f, 1f);

	private int m_lastHealth;
	private bool m_everHurt;
	private float m_trailShare = 1f;
	private float m_trailHoldUntil;

	private void Awake()
	{
		if (enemy == null) enemy = GetComponentInParent<EnemyBase>();
		if (enemy != null) m_lastHealth = enemy.CurrentHealth;
		if (visualRoot != null) visualRoot.SetActive(!showOnlyAfterDamage);
	}

	private void LateUpdate()
	{
		if (enemy == null) return;

		// Cancel the mirror flip of the parent so the bar never turns backwards.
		Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
		Vector3 local = transform.localScale;
		local.x = Mathf.Abs(local.x) * (parentScale.x < 0f ? -1f : 1f);
		transform.localScale = local;

		if (enemy.IsDead)
		{
			if (visualRoot != null) visualRoot.SetActive(false);
			return;
		}

		int health = enemy.CurrentHealth;
		float share = enemy.MaxHealth > 0 ? Mathf.Clamp01((float)health / enemy.MaxHealth) : 0f;

		if (health < m_lastHealth)
		{
			m_everHurt = true;
			m_trailHoldUntil = Time.time + trailDelay;
		}
		m_lastHealth = health;

		bool visible = !showOnlyAfterDamage || m_everHurt;
		if (visualRoot != null && visualRoot.activeSelf != visible) visualRoot.SetActive(visible);
		if (!visible) return;

		SetShare(fillPivot, share);
		if (fillSprite != null) fillSprite.color = Color.Lerp(lowColor, fullColor, share);

		if (share >= m_trailShare) m_trailShare = share;
		else if (Time.time >= m_trailHoldUntil) m_trailShare = Mathf.Max(share, m_trailShare - trailSpeed * Time.deltaTime);
		SetShare(trailPivot, m_trailShare);
	}

	private void SetShare(Transform pivot, float share)
	{
		if (pivot == null) return;

		Vector3 scale = pivot.localScale;
		scale.x = barWidth * share;
		pivot.localScale = scale;
	}
}
