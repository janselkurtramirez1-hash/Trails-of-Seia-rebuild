using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CameraTransitionZone : MonoBehaviour
{
	[Header("Optional camera bounds while following through here")]
	[Tooltip("If enabled, clamps the following camera's position to this range while inside this transition — handy so it doesn't reveal past the edges of the corridor. Leave disabled to let it follow freely.")]
	[SerializeField] private bool clampToBounds;
	[SerializeField] private Vector3 minBounds;
	[SerializeField] private Vector3 maxBounds;

	[Header("Zone shape")]
	[Tooltip("Fit this zone's rectangle to 16:9 so it matches the camera view. When Clamp To Bounds is on, the clamp range comes from this rectangle instead of Min/Max Bounds.")]
	[SerializeField] private bool use16x9Shape = true;

	[Tooltip("Drag your Main Camera's CameraFollow component here.")]
	[SerializeField] private CameraFollow cam;
	[SerializeField] private string playerTag = "Player";

	/// <summary>
	/// The rectangle this zone actually uses: the collider bounds, or the 16:9 rectangle fitted
	/// inside them when use16x9Shape is on. This is the orange square drawn in the scene view.
	/// </summary>
	public Bounds ShapeBounds
	{
		get
		{
			var col = GetComponent<Collider2D>();
			if (col == null) return new Bounds(transform.position, Vector3.zero);

			Bounds raw = col.bounds;
			return use16x9Shape ? CameraZoneShape.Fit16x9(raw) : raw;
		}
	}

	public bool HasBounds => clampToBounds;
	public Vector3 MinBounds => clampToBounds && use16x9Shape ? ShapeBounds.min : minBounds;
	public Vector3 MaxBounds => clampToBounds && use16x9Shape ? ShapeBounds.max : maxBounds;

	private void Reset()
	{
		var col = GetComponent<Collider2D>();
		col.isTrigger = true;
	}

	private bool m_entered;

	private void OnTriggerEnter2D(Collider2D other)
	{
		TryEnter(other);
	}

	// Retry while overlapping: if a division fight was still going when the player first touched this zone's edge,
	// the camera takes over here as soon as the fight is over.
	private void OnTriggerStay2D(Collider2D other)
	{
		if (!m_entered) TryEnter(other);
	}

	private void OnTriggerExit2D(Collider2D other)
	{
		if (other.CompareTag(playerTag)) m_entered = false;
	}

	private void TryEnter(Collider2D other)
	{
		if (!other.CompareTag(playerTag)) return;
		// A wave division is still being fought: keep the camera on it (touching this zone's edge must not release it).
		if (CameraDivisionZone.FightInProgress) return;

		if (cam == null) cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
		if (cam == null) return;

		m_entered = true;
		cam.EnterTransition(this);
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Bounds raw = col.bounds;
		Bounds shape = use16x9Shape ? CameraZoneShape.Fit16x9(raw) : raw;

		// Painted collider, faint — the shaped rectangle always stays inside it.
		Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.10f);
		Gizmos.DrawWireCube(raw.center, raw.size);

		// What the camera clamp actually uses.
		Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.25f);
		Gizmos.DrawCube(shape.center, shape.size);
		Gizmos.color = new Color(1f, 0.55f, 0.2f, 1f);
		Gizmos.DrawWireCube(shape.center, shape.size);

		if (clampToBounds && !use16x9Shape)
		{
			// Manual clamp range for the camera while it follows through this corridor.
			Vector3 min = Vector3.Min(minBounds, maxBounds);
			Vector3 max = Vector3.Max(minBounds, maxBounds);
			Gizmos.color = new Color(0.2f, 1f, 0.4f, 1f);
			Gizmos.DrawWireCube((min + max) * 0.5f, max - min);
		}

#if UNITY_EDITOR
		string label = "Transition: " + name;
		if (use16x9Shape) label += "  16:9";
		if (clampToBounds) label += "  (clamped)";
		UnityEditor.Handles.Label(col.bounds.center, label);
#endif
	}
}
