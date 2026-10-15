using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CameraTransitionZone : MonoBehaviour
{
	[Header("Optional camera bounds while following through here")]
	[Tooltip("If enabled, clamps the following camera's position to this range while inside this transition — handy so it doesn't reveal past the edges of the corridor. Leave disabled to let it follow freely.")]
	[SerializeField] private bool clampToBounds;
	[SerializeField] private Vector3 minBounds;
	[SerializeField] private Vector3 maxBounds;

	[Tooltip("Drag your Main Camera's CameraFollow component here.")]
	[SerializeField] private CameraFollow cam;
	[SerializeField] private string playerTag = "Player";

	public bool HasBounds => clampToBounds;
	public Vector3 MinBounds => minBounds;
	public Vector3 MaxBounds => maxBounds;

	private void Reset()
	{
		var col = GetComponent<Collider2D>();
		col.isTrigger = true;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (!other.CompareTag(playerTag)) return;
		if (cam == null) cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
		cam?.EnterTransition(this);
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.25f);
		Gizmos.DrawCube(col.bounds.center, col.bounds.size);
		Gizmos.color = new Color(1f, 0.55f, 0.2f, 1f);
		Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);

#if UNITY_EDITOR
		UnityEditor.Handles.Label(col.bounds.center, "Transition: " + name);
#endif
	}
}
