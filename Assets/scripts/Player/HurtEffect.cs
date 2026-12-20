using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerHealth))]
public class HurtEffect : MonoBehaviour
{
	private const float vignetteMaxAlpha = 0.85f; //Vignette max alpha
	private const float vignetteFadeIn = 0.06f; //Vignette fade in
	private const float vignetteFadeOut = 0.55f; //Vignette fade out
	private const float cameraShakeMagnitude = 0.2f; //Camera shake magnitude
	private const float cameraShakeDuration = 0.3f; //Camera shake duration
	private const float cameraZoomFactor = 0.97f; //Camera zoom punch factor
	private const float spriteFlashDuration = 0.25f; //Sprite flash duration
	private const int fullStrengthDamage = 25; //Damage for full strength
	private const int vignetteTextureSize = 256; //Vignette texture size

	private static readonly Color hurtTint = new Color(1f, 0.25f, 0.25f, 1f);

	private PlayerHealth m_health;
	private SpriteRenderer m_sprite;
	private RawImage m_vignette;
	private Texture2D m_vignetteTexture;
	private GameObject m_overlayRoot;
	private Coroutine m_vignetteRoutine;
	private Coroutine m_flashRoutine;

	private void Awake()
	{
		m_health = GetComponent<PlayerHealth>();
		m_sprite = GetComponentInChildren<SpriteRenderer>();
		BuildOverlay();
	}

	private void OnEnable()
	{
		if (m_health != null) m_health.OnHit += HandleHit;
	}

	private void OnDisable()
	{
		if (m_health != null) m_health.OnHit -= HandleHit;
	}

	private void OnDestroy()
	{
		if (m_overlayRoot != null) Destroy(m_overlayRoot);
		if (m_vignetteTexture != null) Destroy(m_vignetteTexture);
	}

	private void HandleHit(int damage)
	{
		float strength = Mathf.Clamp01(0.5f + 0.5f * damage / fullStrengthDamage);

		if (m_vignetteRoutine != null) StopCoroutine(m_vignetteRoutine);
		m_vignetteRoutine = StartCoroutine(VignetteRoutine(strength));

		if (m_sprite != null)
		{
			if (m_flashRoutine != null) StopCoroutine(m_flashRoutine);
			m_flashRoutine = StartCoroutine(SpriteFlashRoutine());
		}

		if (CameraFollow.Current != null)
		{
			CameraFollow.Current.Shake(cameraShakeMagnitude * Mathf.Lerp(0.7f, 1.4f, strength), cameraShakeDuration);
			CameraFollow.Current.ZoomPulse(cameraZoomFactor, 0.05f, 0.2f);
		}
	}

	private IEnumerator VignetteRoutine(float strength)
	{
		float peak = vignetteMaxAlpha * strength;
		float start = m_vignette.color.a;
		float t = 0f;

		while (t < vignetteFadeIn)
		{
			t += Time.unscaledDeltaTime;
			SetVignetteAlpha(Mathf.Lerp(start, peak, Mathf.Clamp01(t / vignetteFadeIn)));
			yield return null;
		}

		t = 0f;
		while (t < vignetteFadeOut)
		{
			t += Time.unscaledDeltaTime;
			float k = Mathf.Clamp01(t / vignetteFadeOut);
			SetVignetteAlpha(peak * (1f - k * k));
			yield return null;
		}

		SetVignetteAlpha(0f);
		m_vignetteRoutine = null;
	}

	private IEnumerator SpriteFlashRoutine()
	{
		float t = 0f;

		while (t < spriteFlashDuration)
		{
			t += Time.unscaledDeltaTime;
			SetSpriteTint(Color.Lerp(hurtTint, Color.white, Mathf.Clamp01(t / spriteFlashDuration)));
			yield return null;
		}

		SetSpriteTint(Color.white);
		m_flashRoutine = null;
	}

	private void SetSpriteTint(Color tint)
	{
		if (m_sprite == null) return;
		Color c = m_sprite.color;
		c.r = tint.r;
		c.g = tint.g;
		c.b = tint.b;
		m_sprite.color = c;
	}

	private void SetVignetteAlpha(float alpha)
	{
		m_vignette.color = new Color(1f, 1f, 1f, alpha);
	}

	private void BuildOverlay()
	{
		m_overlayRoot = new GameObject("HurtOverlay");
		Canvas canvas = m_overlayRoot.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 500;

		GameObject imageObject = new GameObject("Vignette", typeof(RectTransform));
		imageObject.transform.SetParent(m_overlayRoot.transform, false);

		RectTransform rect = imageObject.GetComponent<RectTransform>();
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;

		m_vignetteTexture = BuildVignetteTexture();

		m_vignette = imageObject.AddComponent<RawImage>();
		m_vignette.texture = m_vignetteTexture;
		m_vignette.raycastTarget = false;
		m_vignette.color = new Color(1f, 1f, 1f, 0f);
	}

	private static Texture2D BuildVignetteTexture()
	{
		int size = vignetteTextureSize;
		Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		tex.filterMode = FilterMode.Bilinear;

		Color32[] pixels = new Color32[size * size];
		for (int y = 0; y < size; y++)
		{
			float ny = y / (size - 1f) * 2f - 1f;
			for (int x = 0; x < size; x++)
			{
				float nx = x / (size - 1f) * 2f - 1f;
				float d = Mathf.Sqrt(nx * nx + ny * ny) / 1.41421f;
				float a = Mathf.Clamp01((d - 0.3f) / 0.7f);
				a = a * a * (3f - 2f * a);
				a = Mathf.Pow(a, 1.3f);
				a = Mathf.Clamp01(a + 0.05f);
				pixels[y * size + x] = new Color(0.85f, 0.03f, 0.03f, a);
			}
		}

		tex.SetPixels32(pixels);
		tex.Apply(false, true);
		return tex;
	}
}
