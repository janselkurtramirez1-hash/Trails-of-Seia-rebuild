using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Fakes 3D depth for the player against the lit background:
///  - house behind the player  -> player is backlit (darker, slightly cooler)
///  - lamp post near the player -> light comes from above (head brighter) and the ground shadow sits right under the feet
/// The player is lit by their own global light so window / lamp point lights never wash them out.
/// </summary>
public class PlayerDepthLighting : MonoBehaviour
{
    [Header("Backlight (house behind the player)")]
    public Light2D playerGlobalLight;
    [Range(0f, 0.9f)] public float backlitDarken = 0.45f;
    public Color backlitTint = new Color(0.78f, 0.74f, 1f);
    public float edgeFade = 1.5f;

    [Header("Lamp (light from above)")]
    public Light2D topLight;
    public float lampRange = 5.5f;
    public float topLightIntensity = 1.1f;

    [Header("Ground shadow")]
    public SpriteRenderer groundShadow;
    public Vector2 shadowSize = new Vector2(1.5f, 0.4f);
    [Range(0f, 1f)] public float baseShadowAlpha = 0.22f;
    [Range(0f, 1f)] public float lampShadowAlpha = 0.35f;
    public LayerMask groundMask;

    float _baseIntensity;
    Color _baseColor;
    float _back, _top;
    CapsuleCollider2D _col;

    void Awake()
    {
        if (playerGlobalLight != null) { _baseIntensity = playerGlobalLight.intensity; _baseColor = playerGlobalLight.color; }
        _col = GetComponent<CapsuleCollider2D>();
    }

    void LateUpdate()
    {
        float px = transform.position.x;
        float back = 0f, top = 0f;
        for (int i = 0; i < DepthLightSource.All.Count; i++)
        {
            var s = DepthLightSource.All[i];
            if (s.kind == DepthLightSource.Kind.House)
            {
                Bounds b = s.Bounds;
                float d = Mathf.Max(Mathf.Max(b.min.x - px, px - b.max.x), 0f);
                back = Mathf.Max(back, 1f - Mathf.Clamp01(d / edgeFade));
            }
            else
            {
                float dx = Mathf.Abs(px - s.LightPos.x);
                top = Mathf.Max(top, Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(dx / lampRange)));
            }
        }

        float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
        _back = Mathf.Lerp(_back, back, k);
        _top = Mathf.Lerp(_top, top, k);

        if (playerGlobalLight != null)
        {
            playerGlobalLight.intensity = _baseIntensity * Mathf.Lerp(1f, 1f - backlitDarken, _back);
            playerGlobalLight.color = Color.Lerp(_baseColor, backlitTint, _back);
        }

        if (topLight != null)
        {
            topLight.intensity = topLightIntensity * _top;
            topLight.enabled = _top > 0.01f;
        }

        UpdateShadow(px);
    }

    void UpdateShadow(float px)
    {
        if (groundShadow == null) return;
        float feetY = _col != null ? _col.bounds.min.y : transform.position.y - 0.9f;
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(px, feetY + 0.3f), Vector2.down, 14f, groundMask);
        if (hit.collider == null) { groundShadow.enabled = false; return; }

        float height = Mathf.Max(0f, feetY - hit.point.y);
        float fade = Mathf.Clamp01(1f - height / 5f);
        groundShadow.enabled = fade > 0.02f;

        // top-down light: shadow stays right under the feet and tightens
        float w = shadowSize.x * Mathf.Lerp(1f, 0.8f, _top) * Mathf.Lerp(1f, 0.6f, 1f - fade);
        float h = shadowSize.y * Mathf.Lerp(1f, 0.85f, _top) * Mathf.Lerp(1f, 0.6f, 1f - fade);
        groundShadow.transform.position = new Vector3(px, hit.point.y + 0.05f, transform.position.z);
        groundShadow.transform.localScale = new Vector3(w / 2f, h, 1f);
        Color c = groundShadow.color;
        c.a = Mathf.Lerp(baseShadowAlpha, baseShadowAlpha + lampShadowAlpha, _top) * fade;
        groundShadow.color = c;
    }
}
