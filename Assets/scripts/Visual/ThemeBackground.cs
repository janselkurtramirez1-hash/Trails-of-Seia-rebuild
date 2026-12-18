using UnityEngine;

public class ThemeBackground : MonoBehaviour
{
	private const int textureWidth = 64;
	private const int textureHeight = 36;
	private const float cycleSpeed = 0.06f;
	private const float diagonalMix = 0.5f;
	private const float brightness = 0.85f;
	private const float coverMargin = 1.06f;
	private const float depthFromCamera = 50f;
	private const int sortingOrderValue = -32000;

	[SerializeField] private Color purple = new Color(0.45f, 0.15f, 0.85f, 1f);
	[SerializeField] private Color pink = new Color(1f, 0.25f, 0.65f, 1f);
	[SerializeField] private Color cyan = new Color(0.1f, 0.85f, 0.95f, 1f);
	[SerializeField] private Color yellow = new Color(1f, 0.9f, 0.25f, 1f);

	private Camera m_camera;
	private Texture2D m_texture;
	private Color32[] m_pixels;
	private Transform m_quad;
	private Vector2 m_spriteSize;
	private Color[] m_palette;

	private void Awake()
	{
		m_camera = Camera.main;
		m_palette = new[] { purple, pink, cyan, yellow };

		m_texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false);
		m_texture.wrapMode = TextureWrapMode.Clamp;
		m_texture.filterMode = FilterMode.Bilinear;
		m_pixels = new Color32[textureWidth * textureHeight];

		Sprite sprite = Sprite.Create(m_texture, new Rect(0f, 0f, textureWidth, textureHeight), new Vector2(0.5f, 0.5f), textureWidth);
		m_spriteSize = sprite.bounds.size;

		var go = new GameObject("ThemeBackgroundSprite");
		m_quad = go.transform;
		var renderer = go.AddComponent<SpriteRenderer>();
		renderer.sprite = sprite;
		renderer.sortingLayerID = SortingLayer.layers[0].id;
		renderer.sortingOrder = sortingOrderValue;

		Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
		if (shader == null) shader = Shader.Find("Sprites/Default");
		if (shader != null) renderer.sharedMaterial = new Material(shader);

		if (m_camera != null) m_quad.SetParent(m_camera.transform, false);
		m_quad.localPosition = new Vector3(0f, 0f, depthFromCamera);
		m_quad.localRotation = Quaternion.identity;
	}

	private void LateUpdate()
	{
		if (m_camera == null)
		{
			m_camera = Camera.main;
			if (m_camera == null) return;
			m_quad.SetParent(m_camera.transform, false);
			m_quad.localPosition = new Vector3(0f, 0f, depthFromCamera);
		}

		float height = m_camera.orthographic ? m_camera.orthographicSize * 2f : 20f;
		float width = height * (m_camera.orthographic ? m_camera.aspect : 1.78f);
		m_quad.localScale = new Vector3(width * coverMargin / m_spriteSize.x, height * coverMargin / m_spriteSize.y, 1f);

		float time = Time.unscaledTime * cycleSpeed;
		for (int y = 0; y < textureHeight; y++)
		{
			float v = y / (float)(textureHeight - 1);
			for (int x = 0; x < textureWidth; x++)
			{
				float u = x / (float)(textureWidth - 1);
				m_pixels[y * textureWidth + x] = Sample(u * (1f - diagonalMix) + v * diagonalMix + time);
			}
		}

		m_texture.SetPixels32(m_pixels);
		m_texture.Apply(false);
	}

	private Color32 Sample(float phase)
	{
		float p = Mathf.Repeat(phase, 1f) * m_palette.Length;
		int i = Mathf.FloorToInt(p) % m_palette.Length;
		float f = Mathf.SmoothStep(0f, 1f, p - Mathf.Floor(p));
		Color c = Color.Lerp(m_palette[i], m_palette[(i + 1) % m_palette.Length], f) * brightness;
		c.a = 1f;
		return c;
	}

	private void OnDestroy()
	{
		if (m_quad != null) Destroy(m_quad.gameObject);
		if (m_texture != null) Destroy(m_texture);
	}
}
