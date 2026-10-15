using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CameraDivisionZone : MonoBehaviour
{
	[Tooltip("Leave empty to use this object's own position as the camera's fixed viewpoint. Assign a separate child Transform instead if you want to frame the shot differently than where the trigger volume itself sits.")]
	[SerializeField] private Transform viewpointOverride;

	[Tooltip("Drag your Main Camera's CameraFollow component here.")]
	[SerializeField] private CameraFollow cam;
	[SerializeField] private string playerTag = "Player";

	private Collider2D m_collider;

	public Vector3 ViewpointPosition
	{
		get
		{
			if (viewpointOverride != null) return viewpointOverride.position;
			if (m_collider == null) m_collider = GetComponent<Collider2D>();
			return m_collider.bounds.center;
		}
	}

	private void Reset()
	{
		var col = GetComponent<Collider2D>();
		col.isTrigger = true;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (!other.CompareTag(playerTag)) return;
		if (cam == null) cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
		cam?.SnapToDivision(this);
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.25f);
		Gizmos.DrawCube(col.bounds.center, col.bounds.size);
		Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
		Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);

#if UNITY_EDITOR
		UnityEditor.Handles.Label(col.bounds.center, "Division: " + name);
#endif
	}
}
