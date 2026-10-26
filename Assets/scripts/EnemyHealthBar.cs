using UnityEngine;

/// <summary>
/// Floating health bar above an enemy. Needs no prefab or UI: it builds itself from sprites
/// and is NOT parented to the enemy, so it never flips when the enemy turns around.
/// EnemyBase adds it automatically (see "Show Health Bar" on EnemyBase).
/// </summary>
[RequireComponent(typeof(EnemyBase))]
public class EnemyHealthBar : MonoBehaviour
{
	[Header("Layout")]
	[Tooltip("Bar width and height in world units.")]
	[SerializeField] private Vector2 size = new Vector2(1f, 0.12f);
	[Tooltip("Gap between the top of the enemy's collider and the bar.")]
	[SerializeField] private float heightAbove = 0.25f;

	[Header("Visibility")]
	[Tooltip("Hidden until the enemy has taken damage.")]
	[SerializeField] private bool showOnlyAfterDamage = true;
	[Tooltip("Hide again this many seconds after the last hit. 0 = stay visible.")]
	[SerializeField] private float hideAfterSeconds = 0f;

	[Header("Colors")]
	[SerializeField] private Color backColor = new Color(0f, 0f, 0f, 0.8f);
	[SerializeField] private Color fullColor = new Color(0.35f, 0.9f, 0.3f, 1f);
	[SerializeField] private Color lowColor = new Color(0.95f, 0.2f, 0.15f, 1f);
	[Tooltip("The white trail that shrinks after a hit.")]
	[SerializeField] private Color trailColor = new Color(1f, 1f, 1f, 0.9f);

	[Header("Trail")]
	[SerializeField] private float trailDelay = 0.35f;
	[Tooltip("How fast the trail catches up (fraction of the bar per second).")]
	[SerializeField] private float trailSpeed = 1.5f;

	private const float Border = 0.03f;

	private static Sprite s_sprite;

	private EnemyBase m_enemy;
	private Collider2D m_col;
	private SpriteRenderer m_refSprite;

	private GameObject m_root;
	private Transform m_fill;
	private Transform m_trail;
	private SpriteRenderer m_fillSr;

	private int m_lastHealth;
	private bool m_everHurt;
	private float m_lastHurtTime;
	private float m_trailPct = 1f;
	private float m_trailHoldUntil;

	private void Awake()
	{
		m_enemy = GetComponent<EnemyBase>();
		m_col = GetComponent<Collider2D>();
		if (m_col == null) m_col = GetComponentInChildren<Collider2D>();
		m_refSprite = GetComponentInChildren<SpriteRenderer>();

		m_lastHealth = m_enemy.CurrentHealth;
		Build();
		m_root.SetActive(!showOnlyAfterDamage);
	}

	private void Build()
	{
		m_root = new GameObject(name + "_HealthBar");

		float w = size.x;
		float h = size.y;

		CreateBar("Back", new Vector2(w + Border * 2f, h + Border * 2f), backColor, 0, out _);
		m_trail = CreateBar("Trail", new Vector2(w, h), trailColor, 1, out _);
		m_fill = CreateBar("Fill", new Vector2(w, h), fullColor, 2, out m_fillSr);
	}

	// Sprites have their pivot on the left edge, so scaling X shrinks the bar toward the left.
	private Transform CreateBar(string barName, Vector2 barSize, Color color, int orderOffset, out SpriteRenderer sr)
	{
		var go = new GameObject(barName);
		go.transform.SetParent(m_root.transform, false);
		go.transform.localPosition = new Vector3(-barSize.x * 0.5f, 0f, 0f);
		go.transform.localScale = new Vector3(barSize.x, barSize.y, 1f);

		sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = GetSprite();
		sr.color = color;

		if (m_refSprite != null)
		{
			sr.sortingLayerID = m_refSprite.sortingLayerID;
			sr.sortingOrder = m_refSprite.sortingOrder + 20 + orderOffset;
		}
		else
		{
			sr.sortingOrder = 120 + orderOffset;
		}

		return go.transform;
	}

	private static Sprite GetSprite()
	{
		if (s_sprite != null) return s_sprite;

		var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
		tex.SetPixel(0, 0, Color.white);
		tex.Apply();
		tex.filterMode = FilterMode.Point;

		// 1 pixel = 1 unit, pivot on the left-middle.
		s_sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
		return s_sprite;
	}

	private void LateUpdate()
	{
		if (m_root == null) return;

		if (m_enemy.IsDead)
		{
			m_root.SetActive(false);
			return;
		}

		int hp = m_enemy.CurrentHealth;
		float pct = m_enemy.MaxHealth > 0 ? Mathf.Clamp01((float)hp / m_enemy.MaxHealth) : 0f;

		if (hp < m_lastHealth)
		{
			m_everHurt = true;
			m_lastHurtTime = Time.time;
			m_trailHoldUntil = Time.time + trailDelay;
		}
		m_lastHealth = hp;

		bool visible = !showOnlyAfterDamage || m_everHurt;
		if (visible && hideAfterSeconds > 0f && m_everHurt && Time.time - m_lastHurtTime > hideAfterSeconds)
			visible = false;

		if (m_root.activeSelf != visible) m_root.SetActive(visible);
		if (!visible) return;

		// Fill + colour.
		Vector3 s = m_fill.localScale;
		s.x = size.x * pct;
		m_fill.localScale = s;
		m_fillSr.color = Color.Lerp(lowColor, fullColor, pct);

		// White trail that lingers, then drains down to the real value.
		if (pct >= m_trailPct)
		{
			m_trailPct = pct;
		}
		else if (Time.time >= m_trailHoldUntil)
		{
			m_trailPct = Mathf.Max(pct, m_trailPct - trailSpeed * Time.deltaTime);
		}
		Vector3 ts = m_trail.localScale;
		ts.x = size.x * m_trailPct;
		m_trail.localScale = ts;

		// Follow the top of the enemy.
		Vector3 pos = transform.position + Vector3.up * (1f + heightAbove);
		if (m_col != null)
		{
			Bounds b = m_col.bounds;
			pos = new Vector3(b.center.x, b.max.y + heightAbove, transform.position.z);
		}
		m_root.transform.position = pos;
	}

	private void OnDestroy()
	{
		if (m_root != null) Destroy(m_root);
	}
}
