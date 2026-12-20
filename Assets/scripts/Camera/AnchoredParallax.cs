using UnityEngine;

/// <summary>
/// Scenery parallax that needs no re-layout: the object stays exactly where it was placed whenever the camera is
/// level with it, and drifts toward the camera the further away the camera is. 0 = fixed in the world,
/// 1 = glued to the camera. Pure function of the camera position, so it never accumulates error.
/// </summary>
[DefaultExecutionOrder(100)]
public class AnchoredParallax : MonoBehaviour
{
    [Range(0f, 1f)] [SerializeField] private float parallaxX = 0.5f;
    [Tooltip("Optional slow sideways drift in world units per second (clouds)."), SerializeField] private float driftSpeed;

    private Transform m_cam;
    private float m_anchorX;

    private void Awake()
    {
        m_anchorX = transform.position.x;
    }

    private void LateUpdate()
    {
        if (m_cam == null)
        {
            if (Camera.main == null) return;
            m_cam = Camera.main.transform;
        }

        float x = m_anchorX + (m_cam.position.x - m_anchorX) * parallaxX + driftSpeed * Time.time;
        Vector3 p = transform.position;
        p.x = x;
        transform.position = p;
    }
}
