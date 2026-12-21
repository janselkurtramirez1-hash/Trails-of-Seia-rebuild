using System.Collections;
using UnityEngine;

/// <summary>Launches the player upward when they land on it from above, with elastic squash, spring ring VFX, and tiny camera kick.</summary>
public class BouncePad : MonoBehaviour
{
	[SerializeField] private float bounceSpeed = 24f; //Upward speed given to the player
	[SerializeField] private string playerTag = "Player";

	private const float standingTolerance = 0.3f; //How far below the top edge the player's feet may be and still count as landing on it
	private const float squashDuration = 0.24f;
	private const float squashScale = 0.62f;

	private Collider2D m_col;
	private Vector3 m_baseScale;
	private Coroutine m_squash;

	private static Sprite s_ringSprite;
	private static Material s_fxMat;

	private void Awake()
	{
		m_col = GetComponentInChildren<Collider2D>();
		m_baseScale = transform.localScale;
	}

	private void OnDisable()
	{
		transform.localScale = m_baseScale;
		m_squash = null;
	}

	private void OnCollisionEnter2D(Collision2D collision)
	{
		Rigidbody2D body = collision.rigidbody;
		if (body == null || !body.CompareTag(playerTag) || m_col == null) return;
		if (collision.collider.bounds.min.y < m_col.bounds.max.y - standingTolerance) return;

		Vector2 velocity = body.linearVelocity;
		velocity.y = bounceSpeed;
		body.linearVelocity = velocity;

		if (SeiaMovementJuice.Current != null)
			SeiaMovementJuice.Current.TriggerBounceStretch();
		AchievementStore.RecordBounce();
		if (CameraFollow.Current != null)
			CameraFollow.Current.Shake(0.11f, 0.11f);
		Sfx.Play("bounce_pad", 0.55f, 0.08f);
		SpawnBounceRing();

		if (m_squash != null) StopCoroutine(m_squash);
		m_squash = StartCoroutine(Squash());
	}

	private IEnumerator Squash()
	{
		for (float t = 0f; t < squashDuration; t += Time.deltaTime)
		{
			float u = t / squashDuration;
			// Squash down fast, then rebound upward slightly before settling!
			float wave = Mathf.Sin(u * Mathf.PI * 1.8f) * (1f - u);
			float sy = 1f - wave * (1f - squashScale);
			float sx = 1f + wave * 0.18f;
			transform.localScale = new Vector3(m_baseScale.x * sx, m_baseScale.y * sy, m_baseScale.z);
			yield return null;
		}

		transform.localScale = m_baseScale;
		m_squash = null;
	}

	private void SpawnBounceRing()
	{
		Vector3 pos = m_col != null ? new Vector3(m_col.bounds.center.x, m_col.bounds.max.y + 0.1f, 0f) : transform.position;
		var go = new GameObject("BounceRingFX");
		go.transform.position = pos;
		go.transform.localScale = new Vector3(1.2f, 0.35f, 1f);
		var sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = GetRingSprite();
		if (s_fxMat == null)
		{
			Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
			if (s == null) s = Shader.Find("Sprites/Default");
			s_fxMat = new Material(s);
		}
		sr.sharedMaterial = s_fxMat;
		sr.sortingLayerName = "Closer Objects";
		sr.sortingOrder = 4;
		sr.color = new Color(1f, 0.52f, 0.78f, 0.92f);
		go.AddComponent<BounceRingAnim>().Init(0.28f, new Vector3(3.6f, 1.15f, 1f));
	}

	private class BounceRingAnim : MonoBehaviour
	{
		private float m_dur, m_t;
		private Vector3 m_s0, m_s1, m_p0;
		private SpriteRenderer m_sr;
		private Color m_c0;
		public void Init(float dur, Vector3 s1) { m_dur = dur; m_s0 = transform.localScale; m_s1 = s1; m_p0 = transform.position; m_sr = GetComponent<SpriteRenderer>(); m_c0 = m_sr.color; }
		private void Update()
		{
			m_t += Time.deltaTime;
			float u = Mathf.Clamp01(m_t / m_dur);
			float ease = 1f - (1f - u) * (1f - u);
			transform.localScale = Vector3.Lerp(m_s0, m_s1, ease);
			transform.position = m_p0 + Vector3.up * (ease * 0.65f);
			Color c = m_c0; c.a = m_c0.a * (1f - u); m_sr.color = c;
			if (u >= 1f) Destroy(gameObject);
		}
	}

	private static Sprite GetRingSprite()
	{
		if (s_ringSprite != null) return s_ringSprite;
		const int size = 64;
		var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		float r = (size - 1) * 0.5f;
		for (int y = 0; y < size; y++)
			for (int x = 0; x < size; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) / r;
				float band = 1f - Mathf.Clamp01(Mathf.Abs(d - 0.78f) / 0.16f);
				tex.SetPixel(x, y, new Color(1f, 1f, 1f, band * band));
			}
		tex.Apply();
		s_ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
		return s_ringSprite;
	}
}
