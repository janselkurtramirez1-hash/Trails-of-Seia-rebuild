using UnityEngine;

public class BoarDebris : MonoBehaviour
{
	private const float gravityScale = 2.2f;
	private const float lifetime = 4f;
	private const float knockbackSpeed = 6f;
	private const float maxSpin = 540f;

	private static readonly Collider2D[] s_hits = new Collider2D[8];
	private static Sprite s_fallbackSprite;

	private Vector2 m_velocity;
	private int m_damage;
	private LayerMask m_ground;
	private float m_radius;
	private float m_spin;
	private float m_age;

	public static BoarDebris Spawn(Vector2 position, Vector2 velocity, int damage, LayerMask ground, Sprite sprite, Color color, float size)
	{
		var go = new GameObject("BoarDebris");
		go.transform.position = position;
		go.transform.localScale = Vector3.one * size;

		var renderer = go.AddComponent<SpriteRenderer>();
		renderer.sprite = sprite != null ? sprite : FallbackSprite();
		renderer.color = color;
		renderer.sortingOrder = 20;

		var debris = go.AddComponent<BoarDebris>();
		debris.m_velocity = velocity;
		debris.m_damage = damage;
		debris.m_ground = ground;
		debris.m_radius = Mathf.Max(0.15f, size * 0.5f);
		debris.m_spin = Random.Range(-maxSpin, maxSpin);
		return debris;
	}

	private static Sprite FallbackSprite()
	{
		if (s_fallbackSprite != null) return s_fallbackSprite;

		var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
		tex.SetPixel(0, 0, Color.white);
		tex.Apply();
		tex.filterMode = FilterMode.Point;
		s_fallbackSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
		return s_fallbackSprite;
	}

	private void FixedUpdate()
	{
		float dt = Time.fixedDeltaTime;
		m_age += dt;
		if (m_age >= lifetime)
		{
			Destroy(gameObject);
			return;
		}

		m_velocity += Physics2D.gravity * gravityScale * dt;
		Vector2 position = (Vector2)transform.position + m_velocity * dt;
		transform.position = position;
		transform.Rotate(0f, 0f, m_spin * dt);

		int count = Physics2D.OverlapCircleNonAlloc(position, m_radius, s_hits);
		for (int i = 0; i < count; i++)
		{
			Collider2D other = s_hits[i];
			if (other == null || !other.CompareTag("Player")) continue;

			var damageable = other.GetComponentInParent<IDamageable>();
			if (damageable != null)
				damageable.TakeDamage(new DamageInfo(m_damage, m_velocity.normalized * knockbackSpeed, isProjectile: true));

			Destroy(gameObject);
			return;
		}

		if (m_velocity.y < 0f && m_ground.value != 0 && Physics2D.OverlapCircle(position, m_radius, m_ground) != null)
			Destroy(gameObject);
	}
}
