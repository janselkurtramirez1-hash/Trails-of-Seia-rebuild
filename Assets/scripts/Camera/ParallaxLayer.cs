using UnityEngine;

// Runs AFTER CameraFollow / CameraDivisionZone have moved the camera this frame.
[DefaultExecutionOrder(100)]
public class ParallaxLayer : MonoBehaviour
{
    [Header("Parallax (0 = stays in world, 1 = glued to camera, negative = foreground)")]
    [Range(-1f, 1f)] public float parallaxX = 0.5f;
    [Range(-1f, 1f)] public float parallaxY = 0.2f;

    [Header("Where this layer is allowed to show")]
    [Tooltip("Drag empty objects with a BoxCollider2D (tick Is Trigger) here. The layer is only visible while the CAMERA is inside one of them. Leave empty = visible everywhere.")]
    public Collider2D[] activeZones;
    public const float fadeTime = 0.35f; //Fade time

    [Header("Infinite horizontal tiling (optional)")]
    public bool infiniteHorizontal = false;
    [Tooltip("Width of one repeating strip, in world units. 0 = auto (first child sprite width).")]
    public float tileWidthOverride = 0f; //Tile width override

    Transform cam;
    Vector3 startPos;
    Vector3 camStartPos;
    float tileWidth;
    bool initialised;

    SpriteRenderer[] renderers;
    float[] baseAlpha;
    float visibility = 1f;

    void LateUpdate()
    {
        if (cam == null)
        {
            if (Camera.main == null) return;
            cam = Camera.main.transform;
        }

        // Capture on the first LateUpdate, AFTER every Start() (incl. CameraFollow.SnapToDivision).
        if (!initialised)
        {
            startPos = transform.position;
            camStartPos = cam.position;
            tileWidth = ResolveTileWidth();

            renderers = GetComponentsInChildren<SpriteRenderer>(true);
            baseAlpha = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) baseAlpha[i] = renderers[i].color.a;

            visibility = CameraInsideZones() ? 1f : 0f;
            ApplyVisibility();
            initialised = true;
        }

        // ---- position (pure function of camera position) ----
        Vector3 camDelta = cam.position - camStartPos;
        float x = startPos.x + camDelta.x * parallaxX;
        float y = startPos.y + camDelta.y * parallaxY;

        if (infiniteHorizontal && tileWidth > 0f)
        {
            // Snap to the nearest whole tile. The strip must hold two copies of the
            // pattern (+-tileWidth) so the view stays covered at every snap phase.
            float offset = cam.position.x - x;
            x += Mathf.Round(offset / tileWidth) * tileWidth;
        }

        // Absolute position: overrides anything inherited from a parent (e.g. the Main Camera).
        transform.position = new Vector3(x, y, startPos.z);

        // ---- visibility ----
        float target = CameraInsideZones() ? 1f : 0f;
        visibility = fadeTime <= 0f
            ? target
            : Mathf.MoveTowards(visibility, target, Time.unscaledDeltaTime / fadeTime);
        ApplyVisibility();
    }

    bool CameraInsideZones()
    {
        if (activeZones == null || activeZones.Length == 0) return true;

        Vector3 p = cam.position;
        foreach (var z in activeZones)
        {
            if (z == null) continue;
            Bounds b = z.bounds;
            if (b.Contains(new Vector3(p.x, p.y, b.center.z))) return true;
        }
        return false;
    }

    void ApplyVisibility()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;

            r.enabled = visibility > 0.001f;
            Color c = r.color;
            c.a = baseAlpha[i] * visibility;
            r.color = c;
        }
    }

    float ResolveTileWidth()
    {
        if (!infiniteHorizontal) return 0f;
        if (tileWidthOverride > 0f) return tileWidthOverride;

        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null)
        {
            Debug.LogWarning("ParallaxLayer on '" + name + "': infiniteHorizontal is on but no SpriteRenderer was found. Put the script on the sprite objects, or set Tile Width Override. Tiling disabled.", this);
            return 0f;
        }
        return sr.sprite.bounds.size.x * sr.transform.lossyScale.x;
    }
}