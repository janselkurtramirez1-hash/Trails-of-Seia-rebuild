using UnityEngine;

/// <summary>
/// A picture that sits behind everything and always fills the camera view (like ThemeBackground, but with a sprite).
/// Put it on an object with a SpriteRenderer; it attaches itself to the main camera.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class CameraBackdrop : MonoBehaviour
{
	[SerializeField] private float depthFromCamera = 50f;
	[SerializeField] private float coverMargin = 1.06f;

	private const int sortingOrderValue = -32000;

	private Camera m_camera;
	private SpriteRenderer m_renderer;

	private void Awake()
	{
		m_renderer = GetComponent<SpriteRenderer>();
		m_renderer.sortingLayerID = SortingLayer.layers[0].id;
		m_renderer.sortingOrder = sortingOrderValue;
	}

	private void LateUpdate()
	{
		if (m_camera == null)
		{
			m_camera = Camera.main;
			if (m_camera == null) return;

			transform.SetParent(m_camera.transform, false);
			transform.localPosition = new Vector3(0f, 0f, depthFromCamera);
			transform.localRotation = Quaternion.identity;
		}

		float height = m_camera.orthographic ? m_camera.orthographicSize * 2f : 20f;
		float width = height * (m_camera.orthographic ? m_camera.aspect : 1.78f);

		Vector2 size = m_renderer.sprite.bounds.size;
		float scale = Mathf.Max(width / size.x, height / size.y) * coverMargin;
		transform.localScale = new Vector3(scale, scale, 1f);
	}
}
